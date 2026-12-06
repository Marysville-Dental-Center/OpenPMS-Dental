// The one scratch database of the FORKSET database tests. Synthetic data only: nothing here reads or copies an office database, and nothing
// connects to any host but 127.0.0.1:3306.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;
using UnitTestsCore;

namespace FORKSETTests {
	///<summary>A fresh 24.3.63 database (the seed dump and the frozen convert chain, as tools/New-DevDatabase.ps1 builds it) upgraded by the fork
	///migration runner to the current schema, SQL step 2026112911 included. Its name starts with forkset_ plus a per-run id (UTC start time,
	///process id and a random number), so parallel runs from other worktrees never collide and nothing else is ever dropped. Built by the first
	///database test (Begin) and dropped at the end of the run. Skipped (inconclusive) when no server answers at 127.0.0.1:3306 as root with a blank
	///password, when FORKSET_TEST_DB=skip, or when the database cannot be built.</summary>
	[TestClass]
	public class ForksetDb {
		private const string PREFIX="forkset_";
		private const string SERVER="127.0.0.1";
		private static readonly string _runId=DateTime.UtcNow.ToString("yyMMddHHmmss",CultureInfo.InvariantCulture)+"_"
			+System.Diagnostics.Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture)+"_"+new Random().Next(1000,10000).ToString(CultureInfo.InvariantCulture);
		public static readonly string DbName=PREFIX+_runId+"_db";
		private static readonly object _lock=new object();
		private static bool _isTried;
		private static bool _isBuilt;
		private static string _skipReason;

		[AssemblyCleanup]
		public static void AssemblyCleanup() {
			if(!_isBuilt || Environment.GetEnvironmentVariable("FORKSET_KEEP_DB")=="1") {
				return;
			}
			try {
				using(MySqlConnection connection=OpenServer()) {
					Exec(connection,"DROP DATABASE IF EXISTS `"+DbName+"`");
				}
			}
			catch(MySqlException) {
				//Harmless if left behind: the name is unique to this run.
			}
		}

		///<summary>Call from [TestInitialize] of every database test: builds the database the first time, skips the test when there is none, and
		///otherwise connects to it with a user who has Setup logged in.</summary>
		public static void Begin() {
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
			Thread.CurrentThread.CurrentUICulture=new CultureInfo("en-US");
			lock(_lock) {
				if(!_isTried) {
					_isTried=true;
					Build();
				}
			}
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			Connect();
			LogInWith(EnumPermType.Setup);
		}

		private static void Build() {
			_skipReason=GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			try {
				using(MySqlConnection connection=OpenServer()) {
					Exec(connection,"DROP DATABASE IF EXISTS `"+DbName+"`");
					Exec(connection,"CREATE DATABASE `"+DbName+"` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci");
				}
				_isBuilt=true;
				Connect();
				DataCore.NonQ(File.ReadAllText(FindRepoFile(Path.Combine("UnitTests","Resources","dump.txt")),new UTF8Encoding(false)));
				Security.CurUser=Security.CurUser??new Userod();
				Prefs.UpdateStringNoCache(PrefName.CorruptedDatabase,"1");
				ConvertDatabases.FromVersion=new Version(DataCore.GetScalar("SELECT ValueString FROM preference WHERE PrefName='DataBaseVersion'"));
				ConvertDatabases.InvokeConvertMethods();
				Prefs.UpdateStringNoCache(PrefName.CorruptedDatabase,"0");
				Cache.Refresh(InvalidType.Prefs);
				ForkMigrationRunner.Run();
				Cache.Refresh(InvalidType.AllLocal);
			}
			catch(Exception ex) {
				_skipReason="Could not build the scratch database: "+ex.GetBaseException().Message;
			}
		}

		private static string GetSkipReason() {
			if(Environment.GetEnvironmentVariable("FORKSET_TEST_DB")=="skip") {
				return "FORKSET_TEST_DB=skip";
			}
			try {
				using(MySqlConnection connection=OpenServer()) {
					return null;
				}
			}
			catch(MySqlException ex) {
				return "No local MariaDB at "+SERVER+":3306 as root with a blank password: "+ex.GetBaseException().Message;
			}
		}

		///<summary>Points the business layer at the scratch database.</summary>
		public static void Connect() {
			RemotingClient.MiddleTierRole=MiddleTierRole.ClientDirect;
			new DataConnection().SetDb(SERVER,DbName,"root","","","",DatabaseType.MySql,true,DevDbTls.GetSslCa(SERVER));
		}

		///<summary>Logs in a new user whose only group has exactly these permissions (none for a user without any). Returns the user.</summary>
		public static Userod LogInWith(params EnumPermType[] arrayPermTypes) {
			long userGroupNum=UserGroupT.CreateUserGroup("Forkset test group "+Guid.NewGuid().ToString("N").Substring(0,8));
			foreach(EnumPermType permType in arrayPermTypes) {
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=permType,NewerDate=DateTime.MinValue,NewerDays=0 });
			}
			GroupPermissions.RefreshCache();
			Userod userod=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
			Security.CurUser=userod;
			return userod;
		}

		///<summary>One value straight from the database (null when there is no row), bypassing the business layer.</summary>
		public static string Scalar(string command) {
			using(MySqlConnection connection=OpenServer()) {
				Exec(connection,"USE `"+DbName+"`");
				using(MySqlCommand mySqlCommand=new MySqlCommand(command,connection)) {
					object value=mySqlCommand.ExecuteScalar();
					if(value==null || value is DBNull) {
						return null;
					}
					return Convert.ToString(value,CultureInfo.InvariantCulture);
				}
			}
		}

		///<summary>A statement straight on the database, bypassing the business layer.</summary>
		public static void Execute(string command) {
			using(MySqlConnection connection=OpenServer()) {
				Exec(connection,"USE `"+DbName+"`");
				Exec(connection,command);
			}
		}

		///<summary>The security-log texts under permType that start with prefix, oldest first.</summary>
		public static List<string> GetLogTexts(EnumPermType permType,string prefix) {
			using(MySqlConnection connection=OpenServer()) {
				Exec(connection,"USE `"+DbName+"`");
				using(MySqlCommand mySqlCommand=new MySqlCommand("SELECT LogText FROM securitylog WHERE PermType=@permType AND LogText LIKE @prefix "
					+"ORDER BY SecurityLogNum",connection))
				{
					mySqlCommand.Parameters.Add(new MySqlParameter("@permType",(int)permType));
					mySqlCommand.Parameters.Add(new MySqlParameter("@prefix",prefix.Replace("%","\\%").Replace("_","\\_")+"%"));
					List<string> listTexts=new List<string>();
					using(MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader()) {
						while(mySqlDataReader.Read()) {
							listTexts.Add(mySqlDataReader.GetString(0));
						}
					}
					return listTexts;
				}
			}
		}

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

		private static MySqlConnection OpenServer() {
			MySqlConnection connection=new MySqlConnection(DevDbTls.Apply("Server="+SERVER+";Port=3306;User ID=root;Password=;Connection Timeout=15"));
			connection.Open();
			return connection;
		}

		private static void Exec(MySqlConnection connection,string command) {
			using(MySqlCommand mySqlCommand=new MySqlCommand(command,connection)) {
				mySqlCommand.ExecuteNonQuery();
			}
		}
	}
}
