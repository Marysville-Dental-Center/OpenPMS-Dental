// v25_2-server-replication-delay with a stand-in replica: two scratch databases on the local MariaDB, the "main server" and a "replica" that holds
// older data. The read-only server connection is pointed at the replica, so the tests see which database a read actually went to.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BSERVERTests {
	[TestClass]
	public class ReplicationDelayDbTests {
		private const string PROBE="BServerProbe";
		private static string _dbPrimary;
		private static string _dbReplica;
		private static string _skipReason;
		private static Func<long> _funcGetNowMsOriginal;
		private static Func<bool> _funcHasReadOnlyServerOriginal;
		///<summary>The fake monotonic clock, in milliseconds.</summary>
		private static long _msNow;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ServerTestDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			_dbPrimary=ServerTestDb.ScratchName("main");
			_dbReplica=ServerTestDb.ScratchName("replica");
			//The write delay for signals and the Report Setup default are settings of the program's own (FORKSET-2): forksetting, and for their save
			//the permission check (Setup) and the security log.
			ServerTestDb.Create(_dbPrimary,"preference","replicationserver","signalod","securitylog","userod","usergroup","grouppermission","usergroupattach");
			ServerTestDb.Create(_dbReplica,"preference","userod","usergroup","grouppermission","usergroupattach");
			//The user with Setup, on both servers: with a read-only server the caches are filled from the replica, as replication copies these rows.
			foreach(string dbName in new[] { _dbPrimary,_dbReplica }) {
				ServerTestDb.Seed(dbName,OpenPmsDentalBusiness.ForkMigrations.FeatureSteps.ForkSettingTables.CREATE_FORK_SETTING,
					"INSERT INTO userod (UserNum,UserName) VALUES (1,'Synthetic')",
					"INSERT INTO usergroup (UserGroupNum,Description) VALUES (1,'Synthetic group')",
					"INSERT INTO usergroupattach (UserNum,UserGroupNum) VALUES (1,1)",
					"INSERT INTO grouppermission (NewerDate,NewerDays,UserGroupNum,PermType,FKey) VALUES ('0001-01-01',0,1,"+(int)EnumPermType.Setup+",0)");
			}
			ServerTestDb.Seed(_dbReplica,"INSERT INTO preference (PrefName,ValueString) VALUES ('"+PROBE+"','replica')");
			_funcGetNowMsOriginal=ReplicationDelay.FuncGetNowMs;
			_funcHasReadOnlyServerOriginal=PrefC.HasReadOnlyServer;
			ReplicationDelay.FuncGetNowMs=() => _msNow;
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason!=null) {
				return;
			}
			ReplicationDelay.FuncGetNowMs=_funcGetNowMsOriginal;
			PrefC.HasReadOnlyServer=_funcHasReadOnlyServerOriginal;
			ReplicationDelay.ClearLastWrite();
			ReplicationDelay.SignalLookback.Clear();
			ConnectionStoreBase.ClearConnectionDictionary();
			ServerTestDb.Drop(_dbPrimary);
			ServerTestDb.Drop(_dbReplica);
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ServerTestDb.Connect(_dbPrimary);
			PrefC.HasReadOnlyServer=_funcHasReadOnlyServerOriginal;
			//Every test starts from an office with no read-only server, no replication servers, no delays and no signals.
			ServerTestDb.Seed(_dbPrimary,
				"DELETE FROM preference",
				"INSERT INTO preference (PrefName,ValueString) VALUES ('"+PROBE+"','primary'),('ReadOnlyServerCompName',''),('ReadOnlyServerURI',''),"
					+"('ReadOnlyServerDbName',''),('ReadOnlyServerMySqlUser',''),('ReadOnlyServerMySqlPassHash',''),('ReadOnlyServerSslCa',''),"
					+"('RandomPrimaryKeys','0')",//A save of the program's settings inserts the preference signal and a security-log row.
				"DELETE FROM replicationserver",
				"DELETE FROM signalod",
				"DELETE FROM forksetting");
			Prefs.RefreshCache();
			ReplicationServers.RefreshCache();
			//User 1 has Setup, which saving the program's settings needs (FORKSET-2).
			Security.CurUser=new Userod { UserNum=1,UserName="Synthetic" };
			Cache.Refresh(InvalidType.Security);
			//ConnectionStoreBase directly: CentralConnection's conversion to CentralConnectionBase does not carry SslCA, and the local test
			//server's CA (DevDbTls) must reach ConnectionStoreBase.SetDbT.
			ConnectionStoreBase.OverrideConnection(ConnectionNames.DentalOfficeReadOnlyServer,
				new CentralConnectionBase { ServerName=ServerTestDb.SERVER,DatabaseName=_dbReplica,MySqlUser="root",MySqlPassword="",
					SslCa=DevDbTls.GetSslCa(ServerTestDb.SERVER) });
			_msNow=1000000;
			ReplicationDelay.ClearLastWrite();
			ReplicationDelay.SignalLookback.Clear();
		}

		///<summary>Which database a read meant for the read-only server went to.</summary>
		private static string ReadProbeThroughReadOnlyServer() {
			return ReportsComplex.RunFuncOnReadOnlyServer(() => DataCore.GetScalar("SELECT ValueString FROM preference WHERE PrefName='"+PROBE+"'"));
		}

		private static void SetReadOnlyServerConfigured() {
			ServerTestDb.Seed(_dbPrimary,"UPDATE preference SET ValueString='"+ServerTestDb.SERVER+"' WHERE PrefName='ReadOnlyServerCompName'");
			Prefs.RefreshCache();
		}

		[TestMethod]
		public void Settings_MissingRowsReadAsZero_SaveInsertsOnceThenUpdates() {
			Assert.AreEqual(0,ReplicationDelay.GetReadDelayMs());
			Assert.AreEqual(0,ReplicationDelay.GetSignalLookbackMs());
			Assert.IsFalse(ReplicationDelay.SaveSettings(0,0),"Saving the defaults changes nothing.");
			Assert.AreEqual("0",ServerTestDb.Scalar(_dbPrimary,"SELECT COUNT(*) FROM preference WHERE PrefName LIKE 'ForkReplication%' "
				+"OR PrefName LIKE 'ReplicationWriteReadDelay%'"),"An office that never sets the delays gets no rows.");
			Assert.AreEqual("0",ServerTestDb.Scalar(_dbPrimary,"SELECT COUNT(*) FROM forksetting"));
			Assert.IsTrue(ReplicationDelay.SaveSettings(1500,3000));
			Assert.AreEqual("1500",ServerTestDb.Scalar(_dbPrimary,"SELECT ValueString FROM preference WHERE PrefName='"+ReplicationDelay.PREF_READ_DELAY_MS+"'"));
			Assert.AreEqual("1",ServerTestDb.Scalar(_dbPrimary,"SELECT ValueString FROM preference WHERE PrefName='"+ReplicationDelay.PREF_READ_DELAY_ENABLED+"'"),
				"Open Dental's Enabled row is turned on with the delay.");
			Assert.AreEqual("3000",ServerTestDb.Scalar(_dbPrimary,"SELECT SettingValue FROM forksetting WHERE SettingKey='"+ReplicationDelay.KEY_SIGNAL_LOOKBACK_MS+"'"));
			Assert.AreEqual("0",ServerTestDb.Scalar(_dbPrimary,"SELECT COUNT(*) FROM preference WHERE PrefName LIKE 'ForkReplication%'"),
				"The write delay for signals is a setting of the program's own (FORKSET-2), not a preference row.");
			Assert.IsFalse(ReplicationDelay.SaveSettings(1500,3000),"Saving the same values changes nothing.");
			Assert.IsTrue(ReplicationDelay.SaveSettings(70000,-1));
			Prefs.RefreshCache();//What another workstation reads after the Prefs signal.
			Assert.AreEqual(ReplicationDelay.MAX_DELAY_MS,ReplicationDelay.GetReadDelayMs());
			Assert.AreEqual(0,ReplicationDelay.GetSignalLookbackMs());
			Assert.AreEqual("1",ServerTestDb.Scalar(_dbPrimary,"SELECT COUNT(*) FROM preference WHERE PrefName='"+ReplicationDelay.PREF_READ_DELAY_MS+"'"));
			//A delay of 0 turns Open Dental's Enabled row off and keeps the milliseconds.
			Assert.IsTrue(ReplicationDelay.SaveSettings(0,0));
			Assert.AreEqual("0",ServerTestDb.Scalar(_dbPrimary,"SELECT ValueString FROM preference WHERE PrefName='"+ReplicationDelay.PREF_READ_DELAY_ENABLED+"'"));
			Assert.AreEqual(ReplicationDelay.MAX_DELAY_MS.ToString(),
				ServerTestDb.Scalar(_dbPrimary,"SELECT ValueString FROM preference WHERE PrefName='"+ReplicationDelay.PREF_READ_DELAY_MS+"'"));
			Prefs.RefreshCache();
			Assert.AreEqual(0,ReplicationDelay.GetReadDelayMs());
		}

		[TestMethod]
		public void Settings_OpenDentalsRows_ReadAsTheOfficeSetThem() {
			//An adopted Open Dental 25.3.48 database: the office's own two rows (made-up values).
			ServerTestDb.Seed(_dbPrimary,"INSERT INTO preference (PrefName,ValueString) VALUES ('"+ReplicationDelay.PREF_READ_DELAY_ENABLED+"','1'),('"
				+ReplicationDelay.PREF_READ_DELAY_MS+"','1200')");
			Prefs.RefreshCache();
			Assert.AreEqual(1200,ReplicationDelay.GetReadDelayMs());
			ServerTestDb.Seed(_dbPrimary,"UPDATE preference SET ValueString='0' WHERE PrefName='"+ReplicationDelay.PREF_READ_DELAY_ENABLED+"'");
			Prefs.RefreshCache();
			Assert.AreEqual(0,ReplicationDelay.GetReadDelayMs(),"Enabled 0: no delay.");
		}

		///<summary>SILENT-READS: a setting is compared with what is stored, also when the preferences were just cleared; a database that does not answer is no default.</summary>
		[TestMethod]
		public void RawPrefs_WithTheCacheCleared_TheStoredValueIsReadFirst() {
			Assert.IsTrue(OdOptions.SetBool("ForkBServerTestPref2",false,defaultValue:true));
			Prefs.ClearCache();
			Assert.IsTrue(OdOptions.SetBool("ForkBServerTestPref2",true,defaultValue:true),"The default is not what is stored.");
			Assert.AreEqual("1",ServerTestDb.Scalar(_dbPrimary,"SELECT ValueString FROM preference WHERE PrefName='ForkBServerTestPref2'"));
			Assert.IsTrue(OdOptions.SetBool("ForkBServerTestPref2",false,defaultValue:true));
			Prefs.ClearCache();
			Assert.IsFalse(OdOptions.GetBool("ForkBServerTestPref2",defaultValue:true));
			ServerTestDb.Seed(_dbPrimary,"RENAME TABLE preference TO preference_away");
			try {
				Prefs.ClearCache();
				Assert.Throws<Exception>(() => OdOptions.GetBool("ForkBServerTestPref2",defaultValue:true));
				Assert.AreEqual("dflt",PrefC.GetRawOrDefault("ForkBServerTestPref2","dflt"),"This one never asks the database.");
			}
			finally {
				ServerTestDb.Seed(_dbPrimary,"RENAME TABLE preference_away TO preference");
				Prefs.RefreshCache();
			}
		}

		[TestMethod]
		public void RawPrefs_UpsertRawInsertsTheRowAndUpdatesTheCache() {
			Assert.AreEqual("dflt",PrefC.GetRawOrDefault("ForkBServerTestPref","dflt"));
			Assert.IsTrue(PrefC.UpsertRaw("ForkBServerTestPref","a"));
			Assert.AreEqual("a",PrefC.GetRawOrDefault("ForkBServerTestPref","dflt"));
			Assert.IsFalse(PrefC.UpsertRaw("ForkBServerTestPref","a"));
			Assert.IsTrue(PrefC.UpsertRaw("ForkBServerTestPref","b"));
			Assert.AreEqual("b",ServerTestDb.Scalar(_dbPrimary,"SELECT ValueString FROM preference WHERE PrefName='ForkBServerTestPref'"));
			Assert.AreEqual("1",ServerTestDb.Scalar(_dbPrimary,"SELECT COUNT(*) FROM preference WHERE PrefName='ForkBServerTestPref'"));
		}

		[TestMethod]
		public void AllNoNotesDefault_RoundTrip() {
			Assert.IsFalse(RpProcNote.GetAllNoNotesDefault(),"A database without the row reads as off.");
			Assert.IsFalse(RpProcNote.SetAllNoNotesDefault(false),"Saving the default changes nothing.");
			Assert.IsNull(ServerTestDb.Scalar(_dbPrimary,"SELECT SettingValue FROM forksetting WHERE SettingKey='"+RpProcNote.KEY_ALL_NO_NOTES+"'"));
			Assert.IsTrue(RpProcNote.SetAllNoNotesDefault(true));
			Prefs.RefreshCache();
			Assert.IsTrue(RpProcNote.GetAllNoNotesDefault());
			Assert.IsFalse(RpProcNote.SetAllNoNotesDefault(true));
		}

		[TestMethod]
		public void ReadDelayOff_ReadsGoToTheReplica() {
			SetReadOnlyServerConfigured();
			PrefC.UpsertRaw("ForkBServerTestPref","written");//A write, with the delay off.
			Assert.AreEqual("replica",ReadProbeThroughReadOnlyServer());
		}

		[TestMethod]
		public void ReadDelay_ReadsGoToTheMainServerForTheDelayAfterAWrite() {
			SetReadOnlyServerConfigured();
			Assert.AreEqual("replica",ReadProbeThroughReadOnlyServer());
			ReplicationDelay.SaveSettings(5000,0);//Saving is itself a write, at _msNow.
			Assert.AreEqual("primary",ReadProbeThroughReadOnlyServer(),"Right after the write the replica may not have it yet.");
			_msNow+=4999;
			Assert.AreEqual("primary",ReadProbeThroughReadOnlyServer());
			_msNow+=1;
			Assert.AreEqual("replica",ReadProbeThroughReadOnlyServer(),"After the delay, reads go back to the replica.");
			PrefC.UpsertRaw("ForkBServerTestPref","written");//Any write starts the delay again.
			Assert.AreEqual("primary",ReadProbeThroughReadOnlyServer());
		}

		[TestMethod]
		public void ReadDelay_IgnoredWithoutReadOnlyServer() {
			ReplicationDelay.SaveSettings(5000,0);
			Assert.IsFalse(ReplicationDelay.IsReadOnlyServerConfigured());
			Assert.IsFalse(ReplicationDelay.IsReadFromPrimaryRequired());
		}

		[TestMethod]
		public void ReadDelay_CacheFilledRightAfterAWriteComesFromTheMainServer() {
			SetReadOnlyServerConfigured();
			ReplicationDelay.SaveSettings(5000,0);
			PrefC.HasReadOnlyServer=() => true;//As the program sets it once the read-only server may be used for cache fills.
			try {
				Prefs.RefreshCache();
				Assert.AreEqual("primary",PrefC.GetRawOrDefault(PROBE,""),"The preference cache refilled right after a save must not be stale.");
				_msNow+=5000;
				Prefs.RefreshCache();
				Assert.AreEqual("replica",PrefC.GetRawOrDefault(PROBE,""),"After the delay, cache fills use the read-only server again.");
			}
			finally {
				PrefC.HasReadOnlyServer=_funcHasReadOnlyServerOriginal;
				Prefs.RefreshCache();
			}
		}

		///<summary>Inserts a signal straight into the main database with the given server time.</summary>
		private static void InsertSignal(long signalNum,DateTime dateTSig,InvalidType invalidType=InvalidType.Print) {
			ServerTestDb.Seed(_dbPrimary,"INSERT INTO signalod (SignalNum,IType,SigDateTime,FKeyType,DateViewing) VALUES ("+signalNum+","
				+(int)invalidType+",'"+dateTSig.ToString("yyyy-MM-dd HH:mm:ss")+"','Undefined','0001-01-01')");
		}

		private static DateTime GetServerNow() {
			return PIn.DateT(DataCore.GetScalar("SELECT NOW()"));
		}

		///<summary>A workstation checks at now-60s, then at now-5s. Between the checks a signal from now-15s reaches its database late.</summary>
		private static List<long> RunLateSignalScenario(out List<long> listThirdCheck) {
			List<InvalidType> listTypes=new List<InvalidType> { InvalidType.Print };
			DateTime dateTNow=GetServerNow();
			List<Signalod> listFirst=Signalods.RefreshTimed(dateTNow.AddSeconds(-60),listTypes);
			Assert.AreEqual(0,listFirst.Count);
			InsertSignal(1,dateTNow.AddSeconds(-15));//Late: older than the next check's starting point.
			List<Signalod> listSecond=Signalods.RefreshTimed(dateTNow.AddSeconds(-5),listTypes);
			listThirdCheck=Signalods.RefreshTimed(dateTNow.AddSeconds(-5),listTypes).Select(x => x.SignalNum).ToList();
			return listSecond.Select(x => x.SignalNum).ToList();
		}

		///<summary>SILENT-READS: a database that can't say whether this server may update is no yes. One that is too old for the question is.</summary>
		[TestMethod]
		public void ServerIsBlocked_OnlyAMissingTableMeansNo() {
			ServerTestDb.Seed(_dbPrimary,"INSERT INTO replicationserver (ReplicationServerNum,Descript,ServerId,UpdateBlocked) VALUES (1,'Synthetic server',"+ReplicationServers.GetServerId()+",1)");
			Assert.IsTrue(ReplicationServers.ServerIsBlocked());
			ServerTestDb.Seed(_dbPrimary,"RENAME TABLE replicationserver TO replicationserver_away");
			try {
				Assert.IsFalse(ReplicationServers.ServerIsBlocked());
				ServerTestDb.Seed(_dbPrimary,"CREATE TABLE replicationgone (ServerId INT,UpdateBlocked INT)","CREATE VIEW replicationserver AS SELECT * FROM replicationgone","DROP TABLE replicationgone");
				Exception exception=null;
				try {
					ReplicationServers.ServerIsBlocked();
				}
				catch(Exception ex) {
					exception=ex;
				}
				Assert.IsNotNull(exception);
			}
			finally {
				ServerTestDb.Seed(_dbPrimary,"DROP VIEW IF EXISTS replicationserver","RENAME TABLE replicationserver_away TO replicationserver");
			}
		}

		[TestMethod]
		public void SignalWriteDelayOff_LateSignalIsMissed() {
			ServerTestDb.Seed(_dbPrimary,"INSERT INTO replicationserver (ReplicationServerNum,Descript,ServerId) VALUES (1,'Synthetic server',1)");
			ReplicationServers.RefreshCache();
			List<long> listSecond=RunLateSignalScenario(out List<long> listThird);
			Assert.AreEqual(0,listSecond.Count,"24.3 behavior: the late signal is never seen.");
		}

		[TestMethod]
		public void SignalWriteDelay_LateSignalIsFoundOnce() {
			ServerTestDb.Seed(_dbPrimary,"INSERT INTO replicationserver (ReplicationServerNum,Descript,ServerId) VALUES (1,'Synthetic server',1)");
			ReplicationServers.RefreshCache();
			ReplicationDelay.SaveSettings(0,30000);
			Assert.AreEqual(30000,ReplicationDelay.GetEffectiveSignalLookbackMs());
			List<long> listSecond=RunLateSignalScenario(out List<long> listThird);
			CollectionAssert.AreEqual(new long[] { 1 },listSecond,"The look-back finds the late signal.");
			Assert.AreEqual(0,listThird.Count,"A signal already processed is not returned again.");
		}

		[TestMethod]
		public void SignalWriteDelay_IgnoredWithoutReplicationOrReadOnlyServer() {
			ReplicationDelay.SaveSettings(0,30000);
			Assert.AreEqual(0,ReplicationDelay.GetEffectiveSignalLookbackMs());
			List<long> listSecond=RunLateSignalScenario(out List<long> listThird);
			Assert.AreEqual(0,listSecond.Count);
		}

		[TestMethod]
		public void SignalWriteDelay_ShutdownAllWorkstations_SenderDoesNotShutItselfDown() {
			//RandomPrimaryKeys, which Signalods.Insert reads, is among every test's rows (TestInitialize).
			ServerTestDb.Seed(_dbPrimary,"INSERT INTO replicationserver (ReplicationServerNum,Descript,ServerId) VALUES (1,'Synthetic server',1)");
			Prefs.RefreshCache();
			ReplicationServers.RefreshCache();
			ReplicationDelay.SaveSettings(0,10000);
			Assert.AreEqual(10000,ReplicationDelay.GetEffectiveSignalLookbackMs());
			List<InvalidType> listTypesHigh=new List<InvalidType> { InvalidType.ShutDownNow,InvalidType.ActiveInstance,InvalidType.Print };
			DateTime dateTNow=GetServerNow();
			//The workstation has checked the high-priority signals since it started, a minute ago.
			Assert.AreEqual(0,Signalods.RefreshTimed(dateTNow.AddSeconds(-60),listTypesHigh).Count);
			//Shutdown all workstations, as FormOpenDental.menuItemShutdown_Click does it: skip the next 5 seconds, then insert the signal.
			DateTime dateTSkip=dateTNow.AddSeconds(5);
			long signalNumOwn=Signalods.Insert(new Signalod { IType=InvalidType.ShutDownNow });
			Assert.IsTrue(signalNumOwn>0);
			//RefreshTimed reads only signals older than the server's current second. Date the row a second back so this check can already see it.
			ServerTestDb.Seed(_dbPrimary,"UPDATE signalod SET SigDateTime='"+dateTNow.AddSeconds(-1).ToString("yyyy-MM-dd HH:mm:ss")+"' "
				+"WHERE SignalNum="+signalNumOwn);
			//Another workstation's signal from the same moment, to show that the look-back reaches back over the shutdown signal.
			long signalNumOther=signalNumOwn+1000;
			InsertSignal(signalNumOther,dateTNow.AddSeconds(-2));
			List<Signalod> listFirst=Signalods.RefreshTimed(dateTSkip,listTypesHigh);
			CollectionAssert.AreEqual(new long[] { signalNumOther },listFirst.Select(x => x.SignalNum).ToList(),
				"The look-back finds the other workstation's signal, but never this workstation's own shutdown signal.");
			//The next poll checks since the time the previous poll started.
			List<Signalod> listSecond=Signalods.RefreshTimed(dateTNow,listTypesHigh);
			Assert.IsFalse(listSecond.Exists(x => x.IType==InvalidType.ShutDownNow),"The workstation that sent the shutdown must not shut down.");
			Assert.AreEqual(0,listSecond.Count);
		}

		[TestMethod]
		public void SignalWriteDelay_OtherWorkstationsShutdownSignal_IsFoundOnce() {
			ServerTestDb.Seed(_dbPrimary,"INSERT INTO replicationserver (ReplicationServerNum,Descript,ServerId) VALUES (1,'Synthetic server',1)");
			ReplicationServers.RefreshCache();
			ReplicationDelay.SaveSettings(0,10000);
			List<InvalidType> listTypesHigh=new List<InvalidType> { InvalidType.ShutDownNow,InvalidType.ActiveInstance,InvalidType.Print };
			DateTime dateTNow=GetServerNow();
			Assert.AreEqual(0,Signalods.RefreshTimed(dateTNow.AddSeconds(-60),listTypesHigh).Count);
			InsertSignal(77,dateTNow.AddSeconds(-3),InvalidType.ShutDownNow);//Reached this database late.
			CollectionAssert.AreEqual(new long[] { 77 },Signalods.RefreshTimed(dateTNow,listTypesHigh).Select(x => x.SignalNum).ToList());
			Assert.AreEqual(0,Signalods.RefreshTimed(dateTNow.AddSeconds(1),listTypesHigh).Count);
		}

		[TestMethod]
		public void SignalWriteDelay_AppliesWithReadOnlyServerToo() {
			SetReadOnlyServerConfigured();
			ReplicationDelay.SaveSettings(0,30000);
			Assert.AreEqual(30000,ReplicationDelay.GetEffectiveSignalLookbackMs());
		}
	}
}
