// SPEED step 1 (docs/specs/speed.md, section 2) on the local test server: a question that leaves nothing in its session costs one trip, and what any
// other command leaves there, also one that failed, reaches no later command. Scratch databases test_dbsec_*.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using PerfTests;

namespace DbConnectionSecurityTests {
	[TestClass]
	public class PlainConnectionTests {
		private const string SERVER="127.0.0.1:3306";
		private string _dbName;

		[TestInitialize]
		public void SetUp() {
			_dbName="test_dbsec_"+Guid.NewGuid().ToString("N").Substring(0,12);
			Exec("CREATE DATABASE `"+_dbName+"`");
			Exec("CREATE TABLE `"+_dbName+"`.item (ItemNum BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,Note VARCHAR(255) NOT NULL) ENGINE=MyISAM");
		}

		[TestCleanup]
		public void CleanUp() {
			MySqlConnection.ClearAllPools();
			Exec("DROP DATABASE IF EXISTS `"+_dbName+"`");
		}

		[TestMethod]
		public void PlainQuestions_CostOneTripEach_OthersTwo() {
			using WireProxy wireProxy=NewProxy();
			string server="127.0.0.1:"+wireProxy.Port.ToString(CultureInfo.InvariantCulture);
			using(DataConnection dataConnection=NewConnection(server)) {
				dataConnection.GetScalar("SELECT 1");//opens the connection of each pool
				dataConnection.GetScalar("SET @x=1;SELECT @x");
			}
			int index=wireProxy.CountCommands;
			for(int i=0;i<10;i++) {//each with a connection from the pool, as DataCore takes one per question
				using DataConnection dataConnection=NewConnection(server);
				Assert.AreEqual(i.ToString(CultureInfo.InvariantCulture),dataConnection.GetScalar("SELECT "+i));
			}
			using(DataConnection dataConnection=NewConnection(server)) {
				dataConnection.NonQ("INSERT INTO item (Note) VALUES(@paramNote)",true,new MySqlParameter("@paramNote","a;b @c 'd'"));
				Assert.AreEqual(1,dataConnection.InsertID);
				Assert.AreEqual("a;b @c 'd'",dataConnection.GetTable("SELECT Note FROM item").Rows[0][0]);
				Assert.AreEqual("1",dataConnection.GetCount("SELECT COUNT(*) FROM item"));
				CollectionAssert.AreEqual(new[] { 1L },dataConnection.GetList("SELECT ItemNum FROM item",x => Convert.ToInt64(x[0])));
			}
			List<WireCommand> listCommands=wireProxy.GetFrom(index);
			Assert.AreEqual(14,listCommands.Sum(x => x.Turns),Describe(listCommands));
			Assert.IsTrue(listCommands.All(x => x.Kind=="Query"),Describe(listCommands));
			index=wireProxy.CountCommands;
			using(DataConnection dataConnection=NewConnection(server)) {
				Assert.AreEqual("2",dataConnection.GetScalar("SET @x=2;SELECT @x"));
			}
			listCommands=wireProxy.GetFrom(index);
			Assert.AreEqual(1,listCommands.Count(x => x.Kind=="Reset"),"The other pool keeps the reset. "+Describe(listCommands));
		}

		[TestMethod]
		public void OneConnectionObject_ChangesThePoolWithEachCommand() {
			using DataConnection dataConnection=NewConnection(SERVER);
			string idPlain=dataConnection.GetScalar("SELECT CONNECTION_ID()");
			string idReset=dataConnection.GetScalar("SET @x=1;SELECT CONNECTION_ID()");
			Assert.AreNotEqual(idPlain,idReset);
			Assert.AreEqual(idPlain,dataConnection.GetScalar("SELECT CONNECTION_ID()"));
			Assert.AreEqual(idReset,dataConnection.GetScalar("SET @x=1;SELECT CONNECTION_ID()"));
		}

		///<summary>Each way a command changes its session, once as it should be and once with an error in the middle: no later command finds it, plain or not.</summary>
		[TestMethod]
		public void WhatACommandLeaves_IsNeverMet_AlsoAfterAnError() {
			string sqlSession="SELECT CONCAT(@@session.sql_mode,'|',@@session.sql_log_bin,'|',@@session.group_concat_max_len,'|',@@session.time_zone,'|',@@session.character_set_client,'|',@@session.autocommit)";
			string before=GetScalar(sqlSession);
			foreach(string command in new[] {
				"SET SESSION sql_mode='ANSI_QUOTES'","SET SESSION sql_log_bin=0;INSERT INTO item (Note) VALUES('a')","SET group_concat_max_len=5","SET time_zone='+05:00'","SET NAMES latin1",
				"SET autocommit=0;INSERT INTO item (Note) VALUES('b')","SET @leftover=7","CREATE TEMPORARY TABLE leftover (a INT)","CREATE TEMPORARY TABLE item (a INT)","LOCK TABLES item READ","SELECT GET_LOCK('"+_dbName+"',1)",
				"START TRANSACTION;INSERT INTO item (Note) VALUES('c')",
			}) {
				foreach(string end in new[] { "",";SELECT * FROM no_such_table" }) {
					try {
						using DataConnection dataConnection=NewConnection(SERVER);
						dataConnection.NonQ(command+end);
						Assert.AreEqual("",end,command);
					}
					catch(MySqlException) when(end!="") { }
					for(int i=0;i<2;i++) {
						string prefix=i==0 ? "" : "SET @other=1;";//the plain pool, then the one with the reset
						Assert.AreEqual(before,GetScalar(prefix+sqlSession),prefix+" after "+command+end);
						Assert.AreEqual("",GetScalar(prefix+"SELECT "+(i==0 ? "NULL" : "@leftover")),command);
						TestHelpers.AssertThrows<MySqlException>(() => GetScalar(prefix+"SELECT COUNT(*) FROM leftover"));
						GetScalar(prefix+"SELECT COUNT(Note) FROM item");
					}
					using(DataConnection dataConnection=NewConnection(SERVER)) {
						dataConnection.NonQ("UPDATE item SET Note='d' WHERE Note='none'");//no table is locked by a connection that waits
					}
					Assert.AreEqual("1",GetScalar("SET @other=1;SELECT IS_FREE_LOCK('"+_dbName+"')"),command+end);
				}
			}
		}

		///<summary>The server closed the connections that waited (a restart, a time-out of the network's devices): the next question gets a new one, unseen.</summary>
		[TestMethod]
		public void ConnectionsTheServerClosed_AreReplacedUnseen() {
			string id=GetScalar("SELECT CONNECTION_ID()");
			Exec("KILL "+id);
			System.Threading.Thread.Sleep(PlainConnections.IdleBeforePing+TimeSpan.FromMilliseconds(200));
			string idNew=GetScalar("SELECT CONNECTION_ID()");
			Assert.AreNotEqual(id,idNew);
			Assert.AreEqual(idNew,GetScalar("SELECT CONNECTION_ID()"));
		}

		[TestMethod]
		public void AWaitingConnection_IsAskedOnce_NotForEachQuestion() {
			using WireProxy wireProxy=NewProxy();
			string server="127.0.0.1:"+wireProxy.Port.ToString(CultureInfo.InvariantCulture);
			using DataConnection dataConnection=NewConnection(server);
			dataConnection.GetScalar("SELECT 1");
			System.Threading.Thread.Sleep(PlainConnections.IdleBeforePing+TimeSpan.FromMilliseconds(200));
			int index=wireProxy.CountCommands;
			for(int i=0;i<5;i++) {
				dataConnection.GetScalar("SELECT 1");
			}
			List<WireCommand> listCommands=wireProxy.GetFrom(index);
			Assert.AreEqual(1,listCommands.Count(x => x.Kind=="Ping"),Describe(listCommands));
			Assert.AreEqual(6,listCommands.Sum(x => x.Turns),Describe(listCommands));
		}

		///<summary>The connection breaks after the server did a write and before its answer came: the error reaches the caller and nothing sends the write again, neither the
		///driver, nor PlainConnections, nor the program's own wait for a lost connection. So also over the pool with the reset.</summary>
		[TestMethod]
		public void AWriteWhoseAnswerNeverCame_IsNotSentAgain() {
			using WireProxy wireProxy=NewProxy();
			string server="127.0.0.1:"+wireProxy.Port.ToString(CultureInfo.InvariantCulture);
			int retrySecondsOld=DataConnection.ConnectionRetryTimeoutSeconds;
			DataConnection.ConnectionRetryTimeoutSeconds=5;//as in the running program, which waits for a lost connection and then asks again
			try {
				foreach(string command in new[] { "INSERT INTO item (Note) VALUES('once')","UPDATE item SET Note=CONCAT(Note,'+once')","INSERT INTO item (Note) VALUES('once');SET @x=1" }) {
					Exec("TRUNCATE TABLE `"+_dbName+"`.item");
					Exec("INSERT INTO `"+_dbName+"`.item (Note) VALUES('a')");
					GetScalarOf(server,"SELECT 1");//connections of both pools wait
					GetScalarOf(server,"SET @x=1;SELECT 1");
					wireProxy.BreakAnswerTo="once";
					int index=wireProxy.CountCommands;
					using(DataConnection dataConnection=NewConnection(server)) {
						TestHelpers.AssertThrows<MySqlException>(() => dataConnection.NonQ(command));
					}
					wireProxy.BreakAnswerTo=null;
					Assert.AreEqual(1,wireProxy.GetFrom(index).Count(x => x.Sql.Contains("once")),command);
					Assert.AreEqual(command.StartsWith("UPDATE",StringComparison.Ordinal) ? "a+once" : "a,once",GetScalar("SELECT GROUP_CONCAT(Note ORDER BY ItemNum) FROM item"),command);
					Assert.AreEqual("1",GetScalarOf(server,"SELECT 1"),"The next question gets a new connection.");
				}
			}
			finally {
				DataConnection.ConnectionRetryTimeoutSeconds=retrySecondsOld;
			}
		}

		///<summary>What tells a thread that waits for a lost connection that another one was connected again names the program's own string, also when this one was last on a plain
		///connection. The driver's string has lost its password by then.</summary>
		[TestMethod]
		public void ConnectionRestored_IsHeard_AfterEitherPool() {
			foreach(string command in new[] { "SELECT 1","SET @x=1;SELECT 1" }) {
				using DataConnection dataConnection=NewConnection(SERVER);
				string connectionString=DataConnection.BuildSimpleConnectionString(DatabaseType.MySql,SERVER,_dbName,"root","",DevDbTls.GetSslCa(SERVER));
				dataConnection.GetScalar(command);
				System.Reflection.BindingFlags bindingFlags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
				typeof(DataConnection).GetMethod("DataConnectionEvent_Fired",bindingFlags).Invoke(dataConnection,
					new object[] { new DataConnectionEventArgs(DataConnectionEventType.ConnectionRestored,true,connectionString) });
				Assert.AreEqual(true,typeof(DataConnection).GetField("_isConnectionRestored",bindingFlags).GetValue(dataConnection),command);
			}
		}

		///<summary>SET GLOBAL by the program: the next question already works with the new value, as after a reset. net_retry_count, which nothing here depends on; put back.</summary>
		[TestMethod]
		public void SetGlobal_ReachesTheNextQuestion() {
			string before=GetScalar("SELECT @@global.net_retry_count");
			Assert.AreEqual(before,GetScalar("SELECT @@session.net_retry_count"));
			string changed=(int.Parse(before,CultureInfo.InvariantCulture)+1).ToString(CultureInfo.InvariantCulture);
			try {
				using(DataConnection dataConnection=NewConnection(SERVER)) {
					dataConnection.NonQ("SET GLOBAL net_retry_count="+changed);
				}
				Assert.AreEqual(changed,GetScalar("SELECT @@session.net_retry_count"));
			}
			finally {
				Exec("SET GLOBAL net_retry_count="+before);
			}
		}

		///<summary>What seeds other connections (child threads, reports, the Connection Lost window) stays the program's string, whichever pool was used last.</summary>
		[TestMethod]
		public void PlainConnection_KeepsTheProgramsString_AndTheRule() {
			string connectionString=DataConnection.BuildSimpleConnectionString(DatabaseType.MySql,SERVER,_dbName,"root","",DevDbTls.GetSslCa(SERVER));
			string pool;
			using(MySqlConnection mySqlConnection=DbConnectionSecurity.NewPlainMySqlConnection(connectionString,out pool)) {
				Assert.AreEqual(connectionString,DbConnectionSecurity.GetConnectionString(mySqlConnection));
			}
			MySqlConnectionStringBuilder builder=new MySqlConnectionStringBuilder(pool);
			Assert.IsFalse(builder.ConnectionReset);
			Assert.AreEqual(PlainConnections.LIFETIME_SECONDS,builder.ConnectionLifeTime);
			//Everything else is as the driver's string of the pool with the reset.
			builder.ConnectionReset=true;
			builder.ConnectionLifeTime=0;
			MySqlConnectionStringBuilder builderReset=new MySqlConnectionStringBuilder(DbConnectionSecurity.GetDriverConnectionString(connectionString,out _));
			foreach(string key in builder.Keys.Cast<string>().Union(builderReset.Keys.Cast<string>())) {
				Assert.AreEqual(builderReset[key]?.ToString(),builder[key]?.ToString(),key);
			}
			//The rule for connections over the network refuses here as everywhere, before anything connects.
			TestHelpers.AssertThrows<DbConnectionRefusedException>(() => DbConnectionSecurity.NewPlainMySqlConnection("Server="+TestHelpers.NETWORK_ADDRESS+";User ID=opmsd;Password=synthetic",out _));
		}

		private string GetScalar(string command) {
			return GetScalarOf(SERVER,command);
		}

		private string GetScalarOf(string server,string command) {
			using DataConnection dataConnection=NewConnection(server);
			return dataConnection.GetScalar(command);
		}

		private DataConnection NewConnection(string server) {
			//The string itself: without one the constructor would take this computer's CA, and the relay could not read what passes.
			string connectionString=DataConnection.BuildSimpleConnectionString(DatabaseType.MySql,server,_dbName,"root","",server==SERVER ? DevDbTls.GetSslCa(SERVER) : "");
			return new DataConnection(connectionString,server,_dbName,"root","",DatabaseType.MySql);
		}

		///<summary>The relay reads what passes, so it needs a server that takes connections without TLS from this computer.</summary>
		private static WireProxy NewProxy() {
			using MySqlConnection mySqlConnection=Open();
			using MySqlCommand mySqlCommand=new MySqlCommand("SELECT @@require_secure_transport",mySqlConnection);
			if(Convert.ToString(mySqlCommand.ExecuteScalar(),CultureInfo.InvariantCulture)=="1") {
				Assert.Inconclusive("The local test server requires TLS.");
			}
			return new WireProxy();
		}

		private static MySqlConnection Open() {
			MySqlConnection mySqlConnection=DbConnectionSecurity.NewMySqlConnection(DataConnection.BuildSimpleConnectionString(DatabaseType.MySql,SERVER,"","root","",DevDbTls.GetSslCa(SERVER)));
			mySqlConnection.Open();
			return mySqlConnection;
		}

		private static void Exec(string command) {
			using MySqlConnection mySqlConnection=Open();
			using MySqlCommand mySqlCommand=new MySqlCommand(command,mySqlConnection);
			mySqlCommand.ExecuteNonQuery();
		}

		private static string Describe(List<WireCommand> listCommands) {
			return string.Join(", ",listCommands.Select(x => x.Kind+" "+x.Turns+" "+x.Sql));
		}
	}
}
