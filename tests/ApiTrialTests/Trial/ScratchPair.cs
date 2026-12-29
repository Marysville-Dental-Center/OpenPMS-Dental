// The harness by itself: two databases of the tests' MariaDB from one start, both written direct. What differs then is no difference of the API: it is the time of the write, a
// random value, a key, or a fault of the harness. Every new row of the second database gets a number far from the first one's, so a key that Columns.tsv does not know
// comes out as well.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using MySqlConnector;

namespace ApiTrialTests {
	public sealed class ScratchPair:ITrialPair {
		///<summary>A dump of the trial's whole start, for a run with its made-up patients too.</summary>
		public const string VARIABLE_START="OPMS_API_TRIAL_START";
		private static readonly TimeSpan _timeSpanStale=TimeSpan.FromHours(12);
		///<summary>Of one database: nearly all of the time goes into making 474 tables, and several can be made at once.</summary>
		private const int CONNECTIONS=4;
		private readonly TrialDatabaseAddress _addressStart;
		private readonly List<string> _listTables=new List<string>();
		///<summary>Those whose keys the database makes.</summary>
		private readonly HashSet<string> _hashSetTablesNumbered=new HashSet<string>();
		///<summary>By table: how it is made, without its next number.</summary>
		private readonly Dictionary<string,string> _dictCreates=new Dictionary<string,string>(StringComparer.Ordinal);
		public TrialDatabaseAddress AddressA { get; }
		public TrialDatabaseAddress AddressB { get; }
		///<summary>The two of the pair, then the copies that were asked for.</summary>
		public IReadOnlyList<TrialDatabaseAddress> Addresses { get; }
		public string FolderA => GetFolder(AddressA);
		public string FolderB => GetFolder(AddressB);
		///<summary>The image folders are here, by the name of their database.</summary>
		private static string FolderOfAll => Path.Combine(Path.GetTempPath(),"opms-api-trial-images");

		///<summary>Null when the server answers as the program needs it; otherwise why the tests are skipped.</summary>
		public static string? GetSkipReason() {
			try {
				using MySqlConnection mySqlConnection=new TrialDatabaseAddress().Open(isDatabaseNamed:false);
				string sqlMode=GetColumn(mySqlConnection,"SELECT @@GLOBAL.sql_mode")[0];
				return sqlMode=="" || sqlMode=="NO_AUTO_CREATE_USER" ? null : "Global sql_mode is '"+sqlMode+"'; the program expects a blank one.";
			}
			catch(MySqlException ex) {
				return "No local MariaDB at 127.0.0.1:3306 as root with a blank password: "+ex.Message;
			}
		}

		///<summary>Of databases that a later run drops when this one is killed: the time, this process and a random number; "a", "b", "start" or the number of a copy follows.</summary>
		public static string MakePrefix() {
			using Process process=Process.GetCurrentProcess();
			return TrialGuard.PREFIX_SCRATCH+DateTime.UtcNow.ToString("yyMMddHHmmss",CultureInfo.InvariantCulture)+"_"+process.Id.ToString(CultureInfo.InvariantCulture)+"_"
				+Guid.NewGuid().ToString("N").Substring(0,4)+"_";
		}

		private readonly MailStandIn _mailStandIn=new MailStandIn();
		public TrialMail? Mail => new TrialMail(_mailStandIn.Folder,_mailStandIn.Folder);
		///<summary>Both sides are the program itself.</summary>
		public bool IsRouted => false;

		///<param name="countCopies">More databases with the same rows, for reads that run at the same time, each with what it writes for itself.</param>
		public ScratchPair(int countCopies=0) {
			using(MySqlConnection mySqlConnection=new TrialDatabaseAddress().Open(isDatabaseNamed:false)) {
				DropStale(mySqlConnection);
				DeleteStaleFolders();
			}
			string prefix=MakePrefix();
			_addressStart=new TrialDatabaseAddress { Name=prefix+"start",MailHost=TrialMail.HOST };
			AddressA=_addressStart.WithName(prefix+"a");
			AddressB=_addressStart.WithName(prefix+"b");
			Addresses=new[] { AddressA,AddressB }.Concat(Enumerable.Range(1,countCopies).Select(x => _addressStart.WithName(prefix+x.ToString(CultureInfo.InvariantCulture)))).ToArray();
			try {
				Create(_addressStart);
				using(MySqlConnection mySqlConnection=_addressStart.Open()) {
					ReadStart().ForEach(x => Execute(mySqlConnection,x));
					AddMailAddress(mySqlConnection);
					_listTables=GetColumn(mySqlConnection,"SHOW TABLES");
					_hashSetTablesNumbered=new HashSet<string>(GetColumn(mySqlConnection,"SELECT TABLE_NAME FROM information_schema.COLUMNS WHERE TABLE_SCHEMA='"+_addressStart.Name+"' "
						+"AND EXTRA LIKE '%auto_increment%'"),StringComparer.Ordinal);
					_listTables.ForEach(x => _dictCreates[x]=ReadCreate(mySqlConnection,x));
				}
				Addresses.ToList().ForEach(Create);
				CopyStart(_listTables);
			}
			catch(Exception) {
				Dispose();
				throw;
			}
		}

		///<summary>Both databases as they were at the start. Only the tables that changed since are copied again.</summary>
		public void Reset(IEnumerable<string> tablesChanged) {
			CopyStart(tablesChanged.ToList());
		}

		///<summary>The dump that VARIABLE_START names (tools/ApiTrial/New-TrialStart.ps1), or a new database with the trial's practice and its old rows, without the made-up
		///patients of the dump.</summary>
		private static List<string> ReadStart() {
			string? pathDump=Environment.GetEnvironmentVariable(VARIABLE_START);
			string[] arrayPaths=string.IsNullOrEmpty(pathDump)
				? new[] { RepoFile.Find("db","init","new-database.sql"),RepoFile.Find("tools","ApiTrial","practice.sql"),RepoFile.Find("tools","ApiTrial","old-rows.sql") }
				: new[] { pathDump! };
			return arrayPaths.Select(x => File.ReadAllText(x,new UTF8Encoding(false))).ToList();
		}

		///<summary>As the kit does: the practice's own e-mail address, with the stand-in as its servers.</summary>
		private void AddMailAddress(MySqlConnection mySqlConnection) {
			Execute(mySqlConnection,"INSERT INTO emailaddress (SMTPserver,EmailUsername,EmailPassword,ServerPort,UseSSL,SenderAddress,Pop3ServerIncoming,ServerPortIncoming,UserNum,AccessToken,RefreshToken,"
				+"DownloadInbox,QueryString,AuthenticationType) VALUES ('"+TrialMail.HOST+"','office@example.com','',"+_mailStandIn.PortSmtp+",0,'office@example.com','"+TrialMail.HOST+"',"+_mailStandIn.PortPop3
				+",0,'','',0,'',0);UPDATE preference SET ValueString=LAST_INSERT_ID() WHERE PrefName='EmailDefaultAddressNum'");
		}

		private void CopyStart(List<string> listTables) {
			Task.WaitAll(Addresses.SelectMany(address => Enumerable.Range(0,CONNECTIONS).Select(part => Task.Factory.StartNew(
				() => CopyStart(listTables.Where((x,index) => index%CONNECTIONS==part).ToList(),address,isRouted:address!=AddressA),TaskCreationOptions.LongRunning))).ToArray());
			foreach(TrialDatabaseAddress address in Addresses) {
				DeleteFolder(address);
				ImageFolders.Prepare(GetFolder(address));
				ExportSetting.Prepare(address);
				using MySqlConnection mySqlConnection=address.Open();
				using MySqlCommand mySqlCommand=new MySqlCommand("UPDATE preference SET ValueString=@folder WHERE PrefName='DocPath'",mySqlConnection);
				mySqlCommand.Parameters.AddWithValue("@folder",GetFolder(address));
				mySqlCommand.ExecuteNonQuery();
			}
		}

		private static string GetFolder(TrialDatabaseAddress address) {
			return Path.Combine(FolderOfAll,address.Name);
		}

		private static void DeleteFolder(TrialDatabaseAddress address) {
			if(!address.Name.StartsWith(TrialGuard.PREFIX_SCRATCH,StringComparison.Ordinal)) {
				throw new TrialRefusedException("The harness deletes only folders it made itself, not that of "+address.Name+".");
			}
			if(Directory.Exists(GetFolder(address))) {
				Directory.Delete(GetFolder(address),recursive:true);
			}
		}

		///<summary>Those of a run that was killed.</summary>
		private static void DeleteStaleFolders() {
			if(!Directory.Exists(FolderOfAll)) {
				return;
			}
			foreach(DirectoryInfo directoryInfo in new DirectoryInfo(FolderOfAll).GetDirectories(TrialGuard.PREFIX_SCRATCH+"*").Where(x => DateTime.UtcNow-x.CreationTimeUtc>_timeSpanStale)) {
				directoryInfo.Delete(recursive:true);
			}
		}

		private static string ReadCreate(MySqlConnection mySqlConnection,string table) {
			using MySqlCommand mySqlCommand=new MySqlCommand("SHOW CREATE TABLE `"+table+"`",mySqlConnection);
			using MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader();
			mySqlDataReader.Read();
			return Regex.Replace(mySqlDataReader.GetString(1),@"(?<=^\).*) AUTO_INCREMENT=\d+\b","",RegexOptions.Multiline);//of the options, in the last line
		}

		///<summary>isRouted: the second side, whose new rows all get numbers far from the first's (KeyNumbers). Each table is made with its number: an ALTER after it took twice as long as making it.</summary>
		private void CopyStart(List<string> listTables,TrialDatabaseAddress address,bool isRouted) {
			using MySqlConnection mySqlConnection=address.Open();
			Execute(mySqlConnection,"SET sql_mode='NO_AUTO_VALUE_ON_ZERO'");
			foreach(string table in listTables) {
				string name="`"+table+"`";
				string nameStart="`"+_addressStart.Name+"`."+name;
				string option=!_hashSetTablesNumbered.Contains(table) ? "" : isRouted ? KeyNumbers.GetOption(_listTables.IndexOf(table)) : KeyNumbers.GetOptionA(table);
				Execute(mySqlConnection,"DROP TABLE IF EXISTS "+name+";"+_dictCreates[table]+" "+option+";INSERT INTO "+name+" SELECT * FROM "+nameStart);
			}
		}

		public void Dispose() {
			_mailStandIn.Dispose();
			try {
				using MySqlConnection mySqlConnection=new TrialDatabaseAddress().Open(isDatabaseNamed:false);
				foreach(TrialDatabaseAddress address in Addresses.Prepend(_addressStart)) {
					Drop(mySqlConnection,address.Name);
				}
			}
			catch(MySqlException ex) {
				Console.WriteLine("The scratch databases were not dropped (a later run does it): "+ex.Message);
			}
			try {
				Addresses.ToList().ForEach(DeleteFolder);
			}
			catch(IOException ex) {
				Console.WriteLine("The image folders were not deleted (a later run does it): "+ex.Message);
			}
		}

		private static void Create(TrialDatabaseAddress address) {
			using MySqlConnection mySqlConnection=address.Open(isDatabaseNamed:false);
			Drop(mySqlConnection,address.Name);
			Execute(mySqlConnection,"CREATE DATABASE `"+address.Name+"` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci");
		}

		private static void Drop(MySqlConnection mySqlConnection,string name) {
			if(!name.StartsWith(TrialGuard.PREFIX_SCRATCH,StringComparison.Ordinal)) {
				throw new TrialRefusedException("The harness drops only databases it made itself, not "+name+".");
			}
			Execute(mySqlConnection,"DROP DATABASE IF EXISTS `"+name+"`");
		}

		///<summary>Those of a run that was killed; never those of one that may still be going.</summary>
		private static void DropStale(MySqlConnection mySqlConnection) {
			foreach(string name in GetColumn(mySqlConnection,"SHOW DATABASES LIKE '"+TrialGuard.PREFIX_SCRATCH.Replace("_","\\_")+"%'")) {
				Match match=Regex.Match(name,"^"+TrialGuard.PREFIX_SCRATCH+@"(\d{12})_\d+_[0-9a-f]{4}_(start|a|b|[0-9]+)$");
				if(match.Success && DateTime.TryParseExact(match.Groups[1].Value,"yyMMddHHmmss",CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,
					out DateTime dateTimeStarted) && DateTime.UtcNow-dateTimeStarted>_timeSpanStale)
				{
					Drop(mySqlConnection,name);
				}
			}
		}

		private static void Execute(MySqlConnection mySqlConnection,string command) {
			using MySqlCommand mySqlCommand=new MySqlCommand(command,mySqlConnection);
			mySqlCommand.ExecuteNonQuery();
		}

		private static List<string> GetColumn(MySqlConnection mySqlConnection,string command) {
			using MySqlCommand mySqlCommand=new MySqlCommand(command,mySqlConnection);
			using MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader();
			List<string> listValues=new List<string>();
			while(mySqlDataReader.Read()) {
				listValues.Add(Convert.ToString(mySqlDataReader.GetValue(0),CultureInfo.InvariantCulture)??"");
			}
			return listValues;
		}
	}
}
