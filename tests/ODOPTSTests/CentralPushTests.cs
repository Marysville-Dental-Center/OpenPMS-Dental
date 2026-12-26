// BUGS-ACCESS (docs/port-notes/BUGS-ACCESS.md), The Central Manager's push: its own code (CentralManager/Db, compiled into this project) from this run's scratch database, the central one,
// into a second one that stands for a practice. What is the practice's own stays: badges, pins, clinics, task lists, groups; a grant that did not change is not written; a group that the
// Central Manager deleted leaves no membership behind, and a practice's user left without a group is named. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using CentralManager;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace CentralManager {
	///<summary>What CentralConnectionHelper asks of the Central Manager's main window: the key of a stored database password. The tests store none.</summary>
	internal static class FormCentralManager {
		internal static readonly byte[] EncryptionKey=new byte[16];
	}
}

namespace ODOPTSTests {
	[TestClass]
	public class CentralPushTests {
		private static readonly string _dbPractice=ScratchDb.DbName.Replace("_main","_practice");
		///<summary>What the push reads and writes in a practice's database.</summary>
		private static readonly string[] _arrayTablesFilled=new[] { "preference","forksetting","displayreport" };
		private static readonly string[] _arrayTablesEmpty=new[] { "userod","usergroup","usergroupattach","grouppermission","forkgrouppermission","securitylog","securityloghash","signalod" };
		private readonly List<CentralConnection> _listConns=new List<CentralConnection> { new CentralConnection { ServerName=ScratchDb.Server,DatabaseName=_dbPractice,MySqlUser=ScratchDb.User,
			MySqlPassword="",ServiceURI="" } };

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			if(ScratchDb.SkipReason!=null) {
				return;
			}
			ScratchDb.Begin();
			DataCore.NonQ("CREATE DATABASE `"+_dbPractice+"` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci");
			foreach(string table in _arrayTablesFilled.Concat(_arrayTablesEmpty)) {
				DataCore.NonQ("CREATE TABLE `"+_dbPractice+"`."+table+" LIKE "+table);
			}
			foreach(string table in _arrayTablesFilled) {
				DataCore.NonQ("INSERT INTO `"+_dbPractice+"`."+table+" SELECT * FROM "+table);
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(ScratchDb.SkipReason==null) {
				ScratchDb.Begin();
				DataCore.NonQ("DROP DATABASE IF EXISTS `"+_dbPractice+"`");
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			ForgetCentralUsers();
			foreach(string table in _arrayTablesEmpty) {
				DataCore.NonQ("DELETE FROM `"+_dbPractice+"`."+table);
			}
			SetPracticePref("CentralManagerSyncCode","");
			ScratchDb.SetPrefRaw("CentralManagerSyncCode","SYN-1");
			ScratchDb.SetPrefRaw("DomainLoginEnabled","0");
		}

		[TestCleanup]
		public void TestCleanup() {
			if(ScratchDb.SkipReason==null) {
				ScratchDb.Connect();
				ForgetCentralUsers();
				ScratchDb.SetPrefRaw("CentralManagerSyncCode","");
				ScratchDb.SetPrefRaw("DomainLoginEnabled","0");
				ScratchDb.SetPrefRaw("SecurityLockDate","0001-01-01");
				ScratchDb.SetPrefRaw("SecurityLockDays","0");
			}
		}

		#region Synthetic data
		private static void ForgetCentralUsers() {
			DataCore.NonQ("UPDATE userod SET UserNumCEMT=0");
			DataCore.NonQ("UPDATE usergroup SET UserGroupNumCEMT=0");
			RefreshCentral();
		}

		private static void RefreshCentral() {
			Cache.Refresh(InvalidType.Security);
		}

		private static void SetPracticePref(string prefName,string value) {
			DataCore.NonQ("UPDATE `"+_dbPractice+"`.preference SET ValueString='"+POut.String(value)+"' WHERE PrefName='"+POut.String(prefName)+"'");
		}

		private static string GetPracticePref(string prefName) {
			return DataCore.GetScalar("SELECT ValueString FROM `"+_dbPractice+"`.preference WHERE PrefName='"+POut.String(prefName)+"'");
		}

		private static DataRow PracticeUser(string where) {
			return DataCore.GetTable("SELECT * FROM `"+_dbPractice+"`.userod WHERE "+where).Rows.Cast<DataRow>().Single();
		}

		private static long CountPractice(string from) {
			return PIn.Long(DataCore.GetScalar("SELECT COUNT(*) FROM `"+_dbPractice+"`."+from));
		}

		///<summary>A user group of the Central Manager.</summary>
		private static long NewCentralGroup(string description,params EnumPermType[] arrayPermTypes) {
			long userGroupNum=AccessRig.NewGroup(arrayPermTypes);
			DataCore.NonQ("UPDATE usergroup SET UserGroupNumCEMT=UserGroupNum,Description='"+POut.String(description)+"' WHERE UserGroupNum="+POut.Long(userGroupNum));
			RefreshCentral();
			return userGroupNum;
		}

		private static Userod NewCentralUser(string userName,long userGroupNum,Action<Userod>? actionFill=null) {
			Userod userod=new Userod { UserName=userName };
			userod.SetPassword(Authentication.GenerateLoginDetailsSHA512("Synthetic-1"));
			actionFill?.Invoke(userod);
			//Made as if nobody were signed in: what a signed-in user may give a new one (UserRules) is not what this is for.
			Userod? userodSignedIn=Security.CurUser;
			Security.CurUser=null;
			try {
				userod.UserNum=Userods.Insert(userod,new List<long> { userGroupNum },isForCEMT:true);
			}
			finally {
				Security.CurUser=userodSignedIn;
			}
			RefreshCentral();
			return userod;
		}

		private static void InsertPracticeGroup(long userGroupNum,string description,long userGroupNumCemt=0) {
			DataCore.NonQ("INSERT INTO `"+_dbPractice+"`.usergroup (UserGroupNum,Description,UserGroupNumCEMT) VALUES ("+POut.Long(userGroupNum)+",'"+POut.String(description)+"',"
				+POut.Long(userGroupNumCemt)+")");
		}

		private static void InsertPracticeUser(long userNum,string userName,long userNumCemt,params long[] arrayUserGroupNums) {
			DataCore.NonQ("INSERT INTO `"+_dbPractice+"`.userod (UserNum,UserName,Password,UserNumCEMT,ClinicNum,ClinicIsRestricted,TaskListInBox,AnesthProvType,DefaultHidePopups,InboxHidePopups,"
				+"DomainUser,DateTLastLogin,EClipboardClinicalPin,BadgeId) VALUES ("+POut.Long(userNum)+",'"+POut.String(userName)+"','old',"+POut.Long(userNumCemt)
				+",3,1,12,2,1,1,'practice\\\\own','2026-12-01 08:15:00','pin','1807')");
			foreach(long userGroupNum in arrayUserGroupNums) {
				DataCore.NonQ("INSERT INTO `"+_dbPractice+"`.usergroupattach (UserNum,UserGroupNum) VALUES ("+POut.Long(userNum)+","+POut.Long(userGroupNum)+")");
			}
		}

		private static string GetKey(string table) {
			return table=="grouppermission" ? "GroupPermNum" : "ForkGroupPermNum";
		}

		private static void InsertPracticeGrant(string table,EnumPermType permType,long groupPermNum,long userGroupNum,int newerDays=0) {
			DataCore.NonQ("INSERT INTO `"+_dbPractice+"`."+table+" ("+GetKey(table)+",NewerDate,NewerDays,UserGroupNum,PermType,FKey) VALUES ("+POut.Long(groupPermNum)+",'0001-01-01',"
				+POut.Int(newerDays)+","+POut.Long(userGroupNum)+","+POut.Int((int)permType)+",0)");
		}

		private static List<string> PracticeGrants(string table) {
			return DataCore.GetTable("SELECT "+GetKey(table)+" GrantNum,PermType,NewerDays FROM `"+_dbPractice+"`."+table+" ORDER BY PermType").Rows.Cast<DataRow>()
				.Select(x => x["GrantNum"]+":"+(EnumPermType)PIn.Int(x["PermType"].ToString())+":"+x["NewerDays"]).ToList();
		}

		private static List<string> PracticeLog() {
			return DataCore.GetTable("SELECT LogText FROM `"+_dbPractice+"`.securitylog ORDER BY SecurityLogNum").Rows.Cast<DataRow>().Select(x => x["LogText"].ToString()!).ToList();
		}
		#endregion Synthetic data

		#region Users
		///<summary>The Central Manager owns a user's name, password, whether the password is strong and must be changed, and whether the user is hidden. The rest is set in the practice.</summary>
		[TestMethod]
		public void AUserThatIsThereAlready_KeepsWhatThePracticeSet() {
			long userGroupNum=NewCentralGroup("Central");
			Userod userod=NewCentralUser("synthetic-c1",userGroupNum,x => {
				x.IsHidden=true;
				x.PasswordIsStrong=true;
				x.IsPasswordResetRequired=true;
			});
			InsertPracticeGroup(70,"Central",userGroupNum);
			InsertPracticeUser(500,"synthetic-old",userod.UserNum,70);
			Assert.AreEqual("Done",CentralSyncHelper.PushUsers(_listConns));
			DataRow dataRow=PracticeUser("UserNum=500");
			Assert.AreEqual(("synthetic-c1",userod.Password,"1","1","1"),(dataRow["UserName"].ToString(),dataRow["Password"].ToString(),dataRow["IsHidden"].ToString(),
				dataRow["PasswordIsStrong"].ToString(),dataRow["IsPasswordResetRequired"].ToString()));
			Assert.AreEqual(("1807","pin","12","3","1"),(dataRow["BadgeId"].ToString(),dataRow["EClipboardClinicalPin"].ToString(),dataRow["TaskListInBox"].ToString(),
				dataRow["ClinicNum"].ToString(),dataRow["ClinicIsRestricted"].ToString()));
			Assert.AreEqual(("2","1","1","practice\\own"),(dataRow["AnesthProvType"].ToString(),dataRow["DefaultHidePopups"].ToString(),dataRow["InboxHidePopups"].ToString(),
				dataRow["DomainUser"].ToString()));
			Assert.AreEqual(new DateTime(2026,12,1,8,15,0),PIn.DateT(dataRow["DateTLastLogin"].ToString()));
			Assert.AreEqual(1L,CountPractice("userod"));
		}

		///<summary>The tool's Edit User has the domain user only while its domain login is on.</summary>
		[TestMethod]
		public void TheDomainUser_IsPushed_WhereTheToolSetsIt() {
			ScratchDb.SetPrefRaw("DomainLoginEnabled","1");
			long userGroupNum=NewCentralGroup("Central");
			Userod userod=NewCentralUser("synthetic-c'2",userGroupNum,x => x.DomainUser="central\\c2");
			InsertPracticeGroup(70,"Central",userGroupNum);
			InsertPracticeUser(500,"synthetic-c'2",userod.UserNum,70);
			Assert.AreEqual("Done",CentralSyncHelper.PushUsers(_listConns));
			Assert.AreEqual("central\\c2",PracticeUser("UserNum=500")["DomainUser"].ToString());
			Assert.AreEqual("synthetic-c'2",PracticeUser("UserNum=500")["UserName"].ToString());
		}

		///<summary>A user who is new in the practice does not bring what belongs to the central database.</summary>
		[TestMethod]
		public void ANewUser_StartsWithoutWhatIsSetInAPractice() {
			long userGroupNum=NewCentralGroup("Central");
			Userod userod=NewCentralUser("synthetic-c3",userGroupNum,x => {
				x.BadgeId="1900";
				x.TaskListInBox=44;
				x.ClinicNum=9;
				x.EClipboardClinicalPin="central";
				x.DateTLastLogin=new DateTime(2026,12,2);
				x.DomainUser="central\\c3";
			});
			Assert.AreEqual("Done",CentralSyncHelper.PushUsers(_listConns));
			DataRow dataRow=PracticeUser("UserName='synthetic-c3'");
			Assert.AreEqual((userod.UserNum.ToString(),userod.Password),(dataRow["UserNumCEMT"].ToString(),dataRow["Password"].ToString()));
			Assert.AreEqual(("","0","0","",""),(dataRow["BadgeId"].ToString(),dataRow["TaskListInBox"].ToString(),dataRow["ClinicNum"].ToString(),dataRow["EClipboardClinicalPin"].ToString(),
				dataRow["DomainUser"].ToString()));
			Assert.IsTrue(PIn.DateT(dataRow["DateTLastLogin"].ToString()).Year<1880);
			Assert.AreEqual(1L,CountPractice("usergroupattach"));
		}

		///<summary>Two users may not differ in capitals alone, here as in the program's own Edit User.</summary>
		[TestMethod]
		public void TheNameOfAPracticesOwnUser_InOtherCapitals_IsAConflict() {
			NewCentralUser("Synthetic-C4",NewCentralGroup("Central"));
			InsertPracticeUser(500,"synthetic-c4",0);
			StringAssert.Contains(CentralSyncHelper.PushUsers(_listConns),"Name Conflicts:");
			Assert.AreEqual(1L,CountPractice("userod"));
		}
		#endregion Users

		#region Grants
		///<summary>Only the difference is written, in the table of each grant, so that a stop in between leaves no group without its rights.</summary>
		[TestMethod]
		public void Grants_ThatDidNotChange_AreNotWritten() {
			long userGroupNum=NewCentralGroup("Central",EnumPermType.AppointmentCreate,EnumPermType.ClaimSend,EnumPermType.PredeterminationDecide,EnumPermType.PatientSSNView);
			DataCore.NonQ("UPDATE grouppermission SET NewerDays=5 WHERE UserGroupNum="+POut.Long(userGroupNum)+" AND PermType="+POut.Int((int)EnumPermType.ClaimSend));
			RefreshCentral();
			InsertPracticeGroup(70,"Central",userGroupNum);
			InsertPracticeGrant("grouppermission",EnumPermType.AppointmentCreate,901,70);
			InsertPracticeGrant("grouppermission",EnumPermType.ClaimSend,902,70,newerDays:2);
			InsertPracticeGrant("grouppermission",EnumPermType.AccountModule,903,70);
			InsertPracticeGrant("grouppermission",EnumPermType.AccountModule,904,71);//another group's
			InsertPracticeGrant("forkgrouppermission",EnumPermType.PredeterminationDecide,905,70);
			Assert.AreEqual("Done",CentralSyncHelper.PushUsers(_listConns));
			List<string> listGrants=PracticeGrants("grouppermission").Concat(PracticeGrants("forkgrouppermission")).ToList();
			string grants=string.Join(" ",listGrants);
			CollectionAssert.IsSubsetOf(new[] { "901:AppointmentCreate:0","904:AccountModule:0","905:PredeterminationDecide:0" },listGrants,grants);
			Assert.IsFalse(listGrants.Any(x => x.StartsWith("902:",StringComparison.Ordinal) || x.StartsWith("903:",StringComparison.Ordinal)),grants);
			Assert.AreEqual(1,listGrants.Count(x => x.EndsWith(":ClaimSend:5",StringComparison.Ordinal)),grants);
			Assert.AreEqual(1,listGrants.Count(x => x.Contains(":PatientSSNView:",StringComparison.Ordinal)),grants);
			Assert.AreEqual(5,listGrants.Count,grants);
		}
		#endregion Grants

		#region Groups
		///<summary>The practice put a central user in a group of its own as well: that stays. Out of a central group, they go as the tool says.</summary>
		[TestMethod]
		public void ACentralUserInThePracticesOwnGroup_StaysThere() {
			long userGroupNumOld=NewCentralGroup("Central old");
			long userGroupNumNew=NewCentralGroup("Central new");
			Userod userod=NewCentralUser("synthetic-c5",userGroupNumNew);
			InsertPracticeGroup(70,"Central old",userGroupNumOld);
			InsertPracticeGroup(72,"Practice's own");
			InsertPracticeUser(500,"synthetic-c5",userod.UserNum,70,72);
			Assert.AreEqual("Done",CentralSyncHelper.PushUsers(_listConns));
			List<string> listGroups=DataCore.GetTable("SELECT Description FROM `"+_dbPractice+"`.usergroupattach a INNER JOIN `"+_dbPractice+"`.usergroup g ON g.UserGroupNum=a.UserGroupNum "
				+"WHERE a.UserNum=500 ORDER BY Description").Rows.Cast<DataRow>().Select(x => x[0].ToString()!).ToList();
			CollectionAssert.AreEqual(new[] { "Central new","Practice's own" },listGroups);
			List<string> listLog=PracticeLog();
			Assert.AreEqual(1,listLog.Count(x => x.StartsWith("User: synthetic-c5 removed from user group: Central old",StringComparison.Ordinal)),string.Join("\r\n",listLog));
			Assert.IsFalse(listLog.Any(x => x.Contains("Practice's own",StringComparison.Ordinal)));
		}

		///<summary>A group that the Central Manager no longer has goes with every membership and grant. A practice's own user who was in no other group is named in the result.</summary>
		[TestMethod]
		public void ADeletedCentralGroup_LeavesNothingBehind_AndNamesWhoIsInNoGroupNow() {
			NewCentralGroup("Central");
			InsertPracticeGroup(70,"Central gone",987654);
			InsertPracticeGroup(72,"Practice's own");
			InsertPracticeUser(500,"synthetic-only",0,70);
			InsertPracticeUser(501,"synthetic-both",0,70,72);
			InsertPracticeUser(502,"synthetic-lost",0,70,99);//99: a group that is no longer there
			InsertPracticeGrant("grouppermission",EnumPermType.AccountModule,903,70);
			InsertPracticeGrant("forkgrouppermission",EnumPermType.PredeterminationDecide,905,70);
			string result=CentralSyncHelper.PushUsers(_listConns);
			Assert.AreEqual(0L,CountPractice("usergroup WHERE UserGroupNum=70"));
			Assert.AreEqual(0L,CountPractice("usergroupattach WHERE UserGroupNum=70"));
			Assert.AreEqual(1L,CountPractice("usergroupattach WHERE UserGroupNum=72"));
			Assert.AreEqual(0L,CountPractice("grouppermission")+CountPractice("forkgrouppermission"));
			StringAssert.Contains(result,"synthetic-only");
			StringAssert.Contains(result,"synthetic-lost");
			Assert.IsFalse(result.Contains("synthetic-both",StringComparison.Ordinal),result);
			StringAssert.Contains(result,_dbPractice);
			Assert.IsFalse(result.Contains("Critical Errors",StringComparison.Ordinal),result);
		}
		#endregion Groups

		#region The lock
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void TheLockDate_IsStoredAsTheProgramStoresIt(bool isBoth) {
			ScratchDb.SetPrefRaw("SecurityLockDate","2026-11-30");
			ScratchDb.SetPrefRaw("SecurityLockDays","30");
			Assert.AreEqual("Done",isBoth ? CentralSyncHelper.PushBoth(_listConns) : CentralSyncHelper.PushLocks(_listConns));
			Assert.AreEqual(("2026-11-30","30"),(GetPracticePref("SecurityLockDate"),GetPracticePref("SecurityLockDays")));
		}

		///<summary>A practice that belongs to another Central Manager is left alone, by a push of the lock alone too: it compared this database's code with itself.</summary>
		[TestMethod]
		public void AnotherCentralManagersPractice_KeepsItsLock() {
			ScratchDb.SetPrefRaw("SecurityLockDays","30");
			SetPracticePref("SecurityLockDays","7");
			SetPracticePref("CentralManagerSyncCode","SYN-OTHER");
			StringAssert.Contains(CentralSyncHelper.PushLocks(_listConns),"Incorrect Sync Codes:");
			Assert.AreEqual("7",GetPracticePref("SecurityLockDays"));
		}
		#endregion The lock
	}
}
