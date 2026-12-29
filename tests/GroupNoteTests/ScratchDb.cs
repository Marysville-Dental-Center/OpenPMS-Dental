// A scratch database on the local MariaDB for the A-GN database tests: a fresh 24.3.63 database built like tools/New-DevDatabase.ps1, then
// upgraded to the Open Dental 25.3.48 schema by the fork migration runner. Synthetic rows only; nothing here reads an office database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DataConnectionBase;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;
using Task=System.Threading.Tasks.Task;

namespace GroupNoteTests {
	///<summary>Every database name starts with "gntest_" so the tests can never drop anything else.</summary>
	public static class ScratchDb {
		private const string SERVER="127.0.0.1";
		private const string USER="root";
		private const string PASSWORD="";
		private const string PREFIX="gntest_";
		///<summary>Of the kept databases: so many connections look at the tables and make them.</summary>
		private const int CONNECTIONS=4;
		///<summary>Making a database takes half a minute, most of it the upgrade. A suite with many classes that each want a new one sets this and calls DropKept when it ends: the upgrade is then done once,
		///Create gives out a database that was used before, with every table that is not as at the start made anew, and Drop only gives it back. GetDatabase has its name on the server.</summary>
		public static bool IsKept { get; set; }
		///<summary>What the kept ones are copied from; nobody connects to it. "" until the first Create.</summary>
		private static string _nameStart="";
		///<summary>Of the start, by table: how it is made, with its next number, and the checksum of its rows.</summary>
		private static Dictionary<string,string> _dictStates=new Dictionary<string,string>();
		private static readonly List<string> _listFree=new List<string>();
		///<summary>By the name that Create was called with.</summary>
		private static readonly Dictionary<string,string> _dictInUse=new Dictionary<string,string>();
		private static readonly object _lock=new object();

		///<summary>Unique to this run, so runs from other worktrees at the same time never share a database.</summary>
		public static string NewName() {
			return PREFIX+DateTime.UtcNow.ToString("yyMMddHHmmss")+"_"+System.Diagnostics.Process.GetCurrentProcess().Id+"_"+new Random().Next(1000,10000);
		}

		///<summary>Null when the server answers with a blank global sql_mode (the convert scripts need it, as OpenPmsDental.exe sets at startup);
		///otherwise why the database tests are skipped.</summary>
		public static string GetSkipReason() {
			if(Environment.GetEnvironmentVariable("GN_TEST_DB")=="skip") {
				return "GN_TEST_DB=skip";
			}
			try {
				using(MySqlConnection connection=OpenServer()) {
					using(MySqlCommand command=new MySqlCommand("SELECT @@GLOBAL.sql_mode",connection)) {
						string sqlMode=command.ExecuteScalar()?.ToString()??"";
						if(sqlMode!="" && sqlMode.ToUpperInvariant()!="NO_AUTO_CREATE_USER") {
							return "Global sql_mode is '"+sqlMode+"'; the convert scripts need a blank sql_mode.";
						}
					}
				}
				return null;
			}
			catch(Exception ex) {
				return "No local MariaDB at "+SERVER+":3306 as "+USER+" with a blank password: "+ex.GetBaseException().Message;
			}
		}

		private static MySqlConnection OpenServer() {
			MySqlConnection connection=new MySqlConnection(DevDbTls.Apply("Server="+SERVER+";Port=3306;User ID="+USER+";Password="+PASSWORD+";Connection Timeout=15"));
			connection.Open();
			return connection;
		}

		private static void Exec(string command) {
			using(MySqlConnection connection=OpenServer())
			using(MySqlCommand mySqlCommand=new MySqlCommand(command,connection)) {
				mySqlCommand.CommandTimeout=600;
				mySqlCommand.ExecuteNonQuery();
			}
		}

		///<summary>Builds the database and leaves the business layer connected to it with a made-up current user.</summary>
		public static void Create(string name) {
			if(!IsKept) {
				CreateNew(name);
				return;
			}
			lock(_lock) {
				Drop(name);
				if(_nameStart=="") {
					_nameStart=NewName()+"_start";//before it is made: DropKept drops half of one too
					CreateNew(_nameStart);
					_dictStates=ReadStates(_nameStart);
				}
				string database=_listFree.FirstOrDefault();
				if(database==null) {
					database=NewName()+"_kept";
					Exec("CREATE DATABASE `"+database+"` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci");
				}
				_listFree.Remove(database);
				_dictInUse[name]=database;
				Reset(database);
			}
			Connect(name);
			Security.CurUser=new Userod { UserNum=1,UserName="gntest" };
			Cache.Refresh(InvalidType.Prefs);
		}

		///<summary>To a database that is dropped at once: what asks for one fails quickly. For a suite most of whose tests have none; with no connection set at all the program would try for up to a minute.</summary>
		public static void ConnectToNone() {
			string name=NewName()+"_none";
			Exec("CREATE DATABASE `"+name+"`");//the program takes only a database that it can open
			try {
				SetDb(name);
			}
			finally {
				DropDatabase(name);
			}
		}

		///<summary>The database that stands for this name: the name itself, unless databases are kept (IsKept). For a connection of one's own; Connect does it by itself.</summary>
		public static string GetDatabase(string name) {
			lock(_lock) {
				return _dictInUse.TryGetValue(name,out string database) ? database : name;
			}
		}

		///<summary>At the end of a suite that sets IsKept.</summary>
		public static void DropKept() {
			lock(_lock) {
				foreach(string database in _listFree.Concat(_dictInUse.Values).Append(_nameStart).Where(x => x!="")) {
					DropDatabase(database);
				}
				_listFree.Clear();
				_dictInUse.Clear();
				_nameStart="";
			}
		}

		///<summary>By table: its CREATE TABLE and the checksum of its rows. Both together change with every row, column and key that does, and with the next number of a new row.</summary>
		private static Dictionary<string,string> ReadStates(string database) {
			ConcurrentDictionary<string,string> dictStates=new ConcurrentDictionary<string,string>();
			List<string> listTables=new List<string>();
			using(MySqlConnection connection=OpenServer())
			using(MySqlCommand command=new MySqlCommand("SHOW TABLES FROM `"+database+"`",connection))
			using(MySqlDataReader reader=command.ExecuteReader()) {
				while(reader.Read()) {
					listTables.Add(reader.GetString(0));
				}
			}
			ForParts(listTables,database,(connection,listPart) => {
				Dictionary<string,string> dictChecksums=new Dictionary<string,string>();
				using(MySqlCommand command=new MySqlCommand("CHECKSUM TABLE "+string.Join(",",listPart.Select(x => "`"+x+"`")),connection) { CommandTimeout=600 })
				using(MySqlDataReader reader=command.ExecuteReader()) {
					while(reader.Read()) {
						string table=reader.GetString(0);//"database.table"
						dictChecksums[table.Substring(table.IndexOf('.')+1)]=reader.GetValue(1).ToString();
					}
				}
				foreach(string table in listPart) {
					using(MySqlCommand command=new MySqlCommand("SHOW CREATE TABLE `"+table+"`",connection))
					using(MySqlDataReader reader=command.ExecuteReader()) {
						reader.Read();
						dictStates[table]=reader.GetString(1)+";"+dictChecksums[table];
					}
				}
			});
			return new Dictionary<string,string>(dictStates);
		}

		///<summary>As the start is: only the tables that differ from it are made anew.</summary>
		private static void Reset(string database) {
			Dictionary<string,string> dictStates=ReadStates(database);
			List<string> listTables=dictStates.Keys.Union(_dictStates.Keys).Where(x => !dictStates.TryGetValue(x,out string state) || !_dictStates.TryGetValue(x,out string stateStart) || state!=stateStart).ToList();
			ForParts(listTables,database,(connection,listPart) => {
				using(MySqlCommand command=new MySqlCommand("SET sql_mode='NO_AUTO_VALUE_ON_ZERO'",connection)) {
					command.ExecuteNonQuery();
				}
				foreach(string table in listPart) {
					string sql="DROP TABLE IF EXISTS `"+table+"`;";
					if(_dictStates.TryGetValue(table,out string stateStart)) {//otherwise a test made it
						sql+=stateStart.Substring(0,stateStart.LastIndexOf(';'))+";INSERT INTO `"+table+"` SELECT * FROM `"+_nameStart+"`.`"+table+"`";
					}
					using(MySqlCommand command=new MySqlCommand(sql,connection) { CommandTimeout=600 }) {
						command.ExecuteNonQuery();
					}
				}
				using(MySqlCommand command=new MySqlCommand("SET sql_mode=DEFAULT",connection)) {//the connection goes back to the pool
					command.ExecuteNonQuery();
				}
			});
		}

		private static void ForParts(List<string> listTables,string database,Action<MySqlConnection,List<string>> action) {
			Task[] arrayTasks=Enumerable.Range(0,CONNECTIONS).Select(part => listTables.Where((x,i) => i%CONNECTIONS==part).ToList()).Where(x => x.Count>0).Select(listPart => Task.Run(() => {
				using(MySqlConnection connection=OpenServer()) {
					connection.ChangeDatabase(database);
					action(connection,listPart);
				}
			})).ToArray();
			Task.WaitAll(arrayTasks);
		}

		private static void CreateNew(string name) {
			DropDatabase(name);
			Exec("CREATE DATABASE `"+name+"` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci");
			SetDb(name);
			DataCore.NonQ(File.ReadAllText(FindRepoFile(Path.Combine("UnitTests","Resources","dump.txt")),new UTF8Encoding(false)));
			Security.CurUser=new Userod { UserNum=1,UserName="gntest" };
			Prefs.UpdateStringNoCache(PrefName.CorruptedDatabase,"1");
			ConvertDatabases.FromVersion=new Version(DataCore.GetScalar("SELECT ValueString FROM preference WHERE PrefName='DataBaseVersion'"));
			ConvertDatabases.InvokeConvertMethods();
			Prefs.UpdateStringNoCache(PrefName.CorruptedDatabase,"0");
			ForkMigrationRunner.Run();
			Cache.Refresh(InvalidType.Prefs);
		}

		public static void Connect(string name) {
			SetDb(GetDatabase(name));
		}

		private static void SetDb(string name) {
			RemotingClient.MiddleTierRole=MiddleTierRole.ClientDirect;
			new DataConnection().SetDb(SERVER,name,USER,PASSWORD,"","",DatabaseType.MySql,true,DevDbTls.GetSslCa(SERVER));
		}

		public static void Drop(string name) {
			if(IsKept) {
				lock(_lock) {
					if(_dictInUse.TryGetValue(name,out string database)) {
						_dictInUse.Remove(name);
						_listFree.Add(database);
						if(DataConnection.GetDatabaseName()==database) {
							ConnectToNone();//as after a real drop: whoever still asks by this connection gets an error
						}
					}
				}
				return;
			}
			DropDatabase(name);
		}

		private static void DropDatabase(string name) {
			if(!name.StartsWith(PREFIX)) {
				throw new ArgumentException("Tests only drop databases whose name starts with "+PREFIX);
			}
			Exec("DROP DATABASE IF EXISTS `"+name+"`");
		}

		///<summary>Walks up from the test assembly's folder to the repository root and returns the path of a file in it.</summary>
		public static string FindRepoFile(string relativePath) {
			DirectoryInfo dir=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
			while(dir!=null) {
				string candidate=Path.Combine(dir.FullName,relativePath);
				if(File.Exists(candidate)) {
					return candidate;
				}
				dir=dir.Parent;
			}
			throw new FileNotFoundException("Not found above the test folder: "+relativePath);
		}
	}
}
