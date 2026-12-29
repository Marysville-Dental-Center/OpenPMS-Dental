// Database tests for package SECLOGHASH (docs/specs/remove-security-log-hash.md) on a scratch database (see ScratchDb): every path that writes
// a security log entry writes no securityloghash row, the Audit Trail's query reads entries without the hash, and Remove old data still deletes
// the hash rows of the entries it deletes. The hash rows the tests put in stand for the ones Open Dental (or an earlier version) wrote. Synthetic
// rows only. Skipped (inconclusive) when the local MariaDB does not answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BAUDITTests {
	[TestClass]
	public class SecurityLogNoHashDbTests {
		private static readonly string DB_NAME=ScratchDb.NewName();
		private static string _skipReason;
		private static int _counter;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			try {
				ScratchDb.DropStale();
				ScratchDb.Create(DB_NAME);
			}
			catch(Exception ex) {
				_skipReason="Could not build the scratch database: "+ex.GetBaseException().Message;
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason!=null || Environment.GetEnvironmentVariable("BAUDIT_TEST_KEEP_DB")=="1") {
				return;
			}
			try {
				ScratchDb.Drop(DB_NAME);
			}
			catch(Exception) {
				//Harmless to leave behind; the name is unique to this run and a later run drops it once it is stale.
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ScratchDb.Connect(DB_NAME);
			Security.CurUser=new Userod { UserNum=1,UserName="baudittest" };
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
			Thread.CurrentThread.CurrentUICulture=new CultureInfo("en-US");
		}

		#region Helpers
		///<summary>A text no other test writes, so a test finds exactly its own entries.</summary>
		private static string NewText(string what) {
			return "Seclognohash "+what+" "+Interlocked.Increment(ref _counter).ToString(CultureInfo.InvariantCulture);
		}

		private static List<long> GetLogNums(string textStart) {
			return DataCore.GetList("SELECT SecurityLogNum FROM securitylog WHERE LogText LIKE '"+POut.String(textStart)+"%' ORDER BY SecurityLogNum",
				x => PIn.Long(x["SecurityLogNum"].ToString()));
		}

		private static long CountHashRows(List<long> listSecurityLogNums) {
			if(listSecurityLogNums.Count==0) {
				return 0;
			}
			return PIn.Long(DataCore.GetScalar("SELECT COUNT(*) FROM securityloghash WHERE SecurityLogNum IN ("+string.Join(",",listSecurityLogNums)+")"));
		}

		private static long CountAllHashRows() {
			return PIn.Long(DataCore.GetScalar("SELECT COUNT(*) FROM securityloghash"));
		}

		///<summary>A hash row as Open Dental wrote one (the value is synthetic: nothing reads it).</summary>
		private static void AddHashRow(long securityLogNum) {
			DataCore.NonQ("INSERT INTO securityloghash (SecurityLogNum,LogHash) VALUES ("+POut.Long(securityLogNum)+",'c3ludGhldGljIGhhc2g=')");
		}

		private static long CountAppointmentEntryLogs(long fKey) {
			return PIn.Long(DataCore.GetScalar("SELECT COUNT(*) FROM entrylog WHERE FKeyType="+POut.Int((int)EntryLogFKeyType.Appointment)
				+" AND FKey="+POut.Long(fKey)));
		}

		private static SecurityLog[] RefreshToday(EnumPermType permType,int limit=0) {
			return SecurityLogs.Refresh(DateTime.Today.AddDays(-1),DateTime.Today,permType,0,DateTime.MinValue,DateTime.Today,limit);
		}
		#endregion Helpers

		[TestMethod]
		public void EveryWritePath_WritesItsEntries_AndNoHashRow() {
			long countHashBefore=CountAllHashRows();
			string text=NewText("single");
			SecurityLogs.MakeLogEntry(SecurityLogs.MakeLogEntryNoInsert(EnumPermType.Setup,0,text,0,LogSources.None));
			Assert.AreEqual(1,GetLogNums(text).Count,"MakeLogEntry(SecurityLog)");
			text=NewText("permission");
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,text);
			Assert.AreEqual(1,GetLogNums(text).Count,"MakeLogEntry(permType,patNum,logText)");
			text=NewText("fkey");
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,text,7,DateTime.MinValue);
			Assert.AreEqual(1,GetLogNums(text).Count,"MakeLogEntry with a key");
			text=NewText("user");
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,text,0,LogSources.None,DateTime.MinValue,2);
			Assert.AreEqual(1,GetLogNums(text).Count,"MakeLogEntry with a user");
			text=NewText("several");
			SecurityLogs.MakeLogEntries(EnumPermType.Setup,0,new List<string> { text+" a",text+" b",text+" c" });
			Assert.AreEqual(3,GetLogNums(text).Count,"MakeLogEntries");
			text=NewText("patients");
			SecurityLogs.MakeLogEntry(EnumPermType.PatientEdit,new List<long> { 11,12,13,14 },text);
			Assert.AreEqual(4,GetLogNums(text).Count,"MakeLogEntry for a list of patients");
			text=NewText("nocache");
			SecurityLogs.MakeLogEntryNoCache(EnumPermType.Setup,0,text,1);
			Assert.AreEqual(1,GetLogNums(text).Count,"MakeLogEntryNoCache");
			Assert.AreEqual(countHashBefore,CountAllHashRows(),"No path writes a securityloghash row.");
			Assert.AreEqual(0,CountHashRows(GetLogNums("Seclognohash ")));
		}

		///<summary>Found by ReadTrial (docs/port-notes/READS-G10.md): those of one second came in any order, mostly the last one first; the OpenPMS API gives them as they were written.</summary>
		[TestMethod]
		public void Refresh_EntriesOfOneSecond_StandAsTheyWereWritten() {
			string text=NewText("one second");
			SecurityLogs.MakeLogEntries(EnumPermType.ProviderEdit,0,new List<string> { text+" a",text+" b",text+" c",text+" d" });
			List<long> listNums=GetLogNums(text);
			DataCore.NonQ("UPDATE securitylog SET FKey=987654321,LogDateTime='2026-05-04 09:00:00' WHERE SecurityLogNum IN ("+string.Join(",",listNums)+")");
			DateTime date=new DateTime(2026,5,4);
			SecurityLog[] Refresh(int limit) {
				return SecurityLogs.Refresh(date,date,EnumPermType.ProviderEdit,0,DateTime.MinValue,DateTime.Today,limit);
			}
			//Without the second sort key this one is right by chance in so small a table; the newest two are not.
			CollectionAssert.AreEqual(listNums,Refresh(0).Select(x => x.SecurityLogNum).ToList(),"The Audit Trail");
			CollectionAssert.AreEqual(listNums.Skip(2).ToList(),Refresh(2).Select(x => x.SecurityLogNum).ToList(),"The Audit Trail, the newest two");
			CollectionAssert.AreEqual(listNums,SecurityLogs.Refresh(0,new List<EnumPermType> { EnumPermType.ProviderEdit },987654321).Select(x => x.SecurityLogNum).ToList(),"The audit button of a record");
		}

		[TestMethod]
		public void AppointmentCreate_StillGetsItsEntryLog_OnTheSingleAndTheListPath() {
			long fKeySingle=900000+Interlocked.Increment(ref _counter);
			string text=NewText("appointment");
			SecurityLogs.MakeLogEntry(EnumPermType.AppointmentCreate,21,text,fKeySingle,DateTime.MinValue);
			Assert.AreEqual(1,CountAppointmentEntryLogs(fKeySingle),"The single path.");
			//The list path keeps FKey 0 (MakeLogEntryNoInsert with no key): one EntryLog row per patient, with the user and source of the entry.
			long countBefore=CountAppointmentEntryLogs(0);
			text=NewText("appointments");
			Security.CurUser=new Userod { UserNum=3,UserName="baudittest3" };
			SecurityLogs.MakeLogEntry(EnumPermType.AppointmentCreate,new List<long> { 31,32,33 },text);
			Assert.AreEqual(countBefore+3,CountAppointmentEntryLogs(0),"The list path.");
			Assert.AreEqual("3",DataCore.GetScalar("SELECT COUNT(*) FROM entrylog WHERE FKeyType="+POut.Int((int)EntryLogFKeyType.Appointment)
				+" AND FKey=0 AND UserNum=3"),"The user of the entries.");
			Assert.AreEqual(0,CountHashRows(GetLogNums(text)));
		}

		[TestMethod]
		public void Refresh_ShowsEachEntryOnce_WithOrWithoutHashRows_AndLeavesTheRows() {
			string textStart=NewText("refresh");
			SecurityLogs.MakeLogEntry(EnumPermType.ProcComplEdit,0,textStart+" none");
			SecurityLogs.MakeLogEntry(EnumPermType.ProcComplEdit,0,textStart+" one");
			SecurityLogs.MakeLogEntry(EnumPermType.ProcComplEdit,0,textStart+" two");
			List<long> listNums=GetLogNums(textStart);
			Assert.AreEqual(3,listNums.Count);
			//One second apart, late today, so the Rows limit below picks "one" and "two" (the three were inserted within the same second).
			for(int i=0;i<listNums.Count;i++) {
				DataCore.NonQ("UPDATE securitylog SET LogDateTime="+POut.DateT(DateTime.Today.AddHours(23).AddMinutes(59).AddSeconds(i+1))
					+" WHERE SecurityLogNum="+POut.Long(listNums[i]));
			}
			AddHashRow(listNums[1]);
			AddHashRow(listNums[2]);
			AddHashRow(listNums[2]);
			SecurityLog[] arrayLogs=RefreshToday(EnumPermType.ProcComplEdit).Where(x => x.LogText.StartsWith(textStart)).ToArray();
			CollectionAssert.AreEquivalent(listNums,arrayLogs.Select(x => x.SecurityLogNum).ToList(),"Each entry once, whatever its hash rows.");
			Assert.AreEqual(3,CountHashRows(listNums),"The hash rows stay as they are.");
			//The Rows limit counts entries, not entries times hash rows: the newest two, each once (the join with the hash rows gave the last one twice).
			SecurityLog[] arrayLimited=RefreshToday(EnumPermType.ProcComplEdit,limit:2);
			CollectionAssert.AreEquivalent(new List<long> { listNums[1],listNums[2] },arrayLimited.Select(x => x.SecurityLogNum).ToList());
		}

		///<summary>Owner, 2026-12-25: the check counts, and Fix deletes nothing, however old the entries are.</summary>
		[TestMethod]
		public void AuditTrailDeleteDuplicateApptCreate_CountsThem_AndFixDeletesNone() {
			string textStart=NewText("appointment");
			const long APT_NUM_TWICE=987001;
			SecurityLogs.MakeLogEntry(EnumPermType.AppointmentCreate,0,textStart+" first",APT_NUM_TWICE,DateTime.MinValue);
			SecurityLogs.MakeLogEntry(EnumPermType.AppointmentCreate,0,textStart+" second",APT_NUM_TWICE,DateTime.MinValue);
			SecurityLogs.MakeLogEntry(EnumPermType.AppointmentCreate,0,textStart+" once",APT_NUM_TWICE+1,DateTime.MinValue);
			List<long> listNums=GetLogNums(textStart);
			Assert.AreEqual(3,listNums.Count);
			DataCore.NonQ("UPDATE securitylog SET LogDateTime='2020-01-15 10:00:00' WHERE SecurityLogNum="+POut.Long(listNums[0]));
			string logCheck=DatabaseMaintenances.AuditTrailDeleteDuplicateApptCreate(false,DbmMode.Check);
			StringAssert.Contains(logCheck,"duplicate Appt Create audit trail entries: 1.");
			Assert.AreEqual(logCheck,DatabaseMaintenances.AuditTrailDeleteDuplicateApptCreate(false,DbmMode.Fix));
			CollectionAssert.AreEqual(listNums,GetLogNums(textStart));
		}

		[TestMethod]
		public void DeleteBeforeDateInclusive_DeletesOldEntriesWithTheirHashRows_KeepsNewerOnes() {
			string textStart=NewText("old data");
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,textStart+" old with hash");
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,textStart+" old without");
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,textStart+" new with hash");
			List<long> listNums=GetLogNums(textStart);
			Assert.AreEqual(3,listNums.Count);
			//LogDateTime is the database's time of the insert (DateTEntry): the old entries are backdated with SQL.
			DataCore.NonQ("UPDATE securitylog SET LogDateTime='2020-01-15 10:00:00' WHERE SecurityLogNum IN ("+POut.Long(listNums[0])+","+POut.Long(listNums[1])+")");
			AddHashRow(listNums[0]);
			AddHashRow(listNums[2]);
			//ANS-ACCESS: only a user with Backup and Security Admin deletes entries.
			UserGroup userGroup=new UserGroup { Description="Synthetic "+textStart };
			UserGroups.Insert(userGroup);
			GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroup.UserGroupNum,PermType=EnumPermType.Backup });
			GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroup.UserGroupNum,PermType=EnumPermType.SecurityAdmin });
			Userod userod=new Userod { UserName="Synthetic "+textStart };
			//Made as if nobody were signed in: what a signed-in user may give a new one (UserRules) is not what this is for.
			Userod userodSignedIn=Security.CurUser;
			Security.CurUser=null;
			try {
				userod.UserNum=Userods.Insert(userod,new List<long> { userGroup.UserGroupNum });
			}
			finally {
				Security.CurUser=userodSignedIn;
			}
			UserGroupAttaches.RefreshCache();
			UserGroups.RefreshCache();
			GroupPermissions.RefreshCache();
			Security.CurUser=userod;
			long countDeleted=SecurityLogs.DeleteBeforeDateInclusive(new DateTime(2020,1,31));
			Assert.IsTrue(countDeleted>=2,countDeleted.ToString(CultureInfo.InvariantCulture));
			CollectionAssert.AreEqual(new List<long> { listNums[2] },GetLogNums(textStart),"The newer entry stays.");
			Assert.AreEqual(0,CountHashRows(new List<long> { listNums[0],listNums[1] }),"The old entry's hash row goes with it.");
			Assert.AreEqual(1,CountHashRows(new List<long> { listNums[2] }),"The newer entry's hash row stays.");
		}
	}
}
