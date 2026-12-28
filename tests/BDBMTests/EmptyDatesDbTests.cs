// EMPTY-DATES (docs/port-notes/EMPTY-DATES.md): rows of earlier versions hold 0000-00-00 where the program writes 0001-01-01 for no date. The program's objects read both alike, and so must its SQL:
// each test puts the zero date in one row and asks the function that used to compare with 0001-01-01 alone. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Crud;
using UnitTestsCore;

namespace BDBMTests {
	[TestClass]
	public class EmptyDatesDbTests {
		///<summary>The rows that hold a zero date. Removed after the test: Database Maintenance's own tests count the zero dates of whole tables.</summary>
		private readonly List<string> _listDeletes=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			BDbmDb.Begin();
		}

		[TestCleanup]
		public void TestCleanup() {
			_listDeletes.ForEach(x => DataCore.NonQ(x));
		}

		private void SetZero(string table,string column,string key,long num) {
			_listDeletes.Add("DELETE FROM "+table+" WHERE "+key+"="+num);
			DataCore.NonQ("UPDATE "+table+" SET "+column+"='0000-00-00' WHERE "+key+"="+num);
			Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM "+table+" WHERE "+column+"='0000-00-00' AND "+key+"="+num),table+"."+column+" holds the zero date");
		}

		private static string GetDate(string table,string column,string key,long num) {
			return DataCore.GetScalar("SELECT DATE_FORMAT("+column+",'%Y-%m-%d') FROM "+table+" WHERE "+key+"="+num);
		}

		///<summary>What the helpers find, for each form of an empty date and for real ones.</summary>
		[TestMethod]
		public void IsDateEmpty_FindsEveryFormOfAnEmptyDate() {
			string IsTrue(string condition,string value) {
				return DataCore.GetScalar("SELECT IF("+condition+",'yes','no') FROM (SELECT "+value+" AS d) AS t");
			}
			foreach(string value in new[] { "CAST('0000-00-00' AS DATE)","CAST('0000-00-00 00:00:00' AS DATETIME)","CAST(NULL AS DATE)","CAST('0001-01-01' AS DATE)","CAST('0001-01-02' AS DATE)",
				"CAST('1879-12-31 23:59:59' AS DATETIME)" })
			{
				Assert.AreEqual("yes",IsTrue(DbHelper.IsDateEmpty("d"),value),value);
				Assert.AreEqual("yes",IsTrue(DbHelper.IsDate("d",DateTime.MinValue),value),value);
				Assert.AreEqual("no",IsTrue(DbHelper.IsDate("d",new DateTime(2026,3,5)),value),value);
			}
			foreach(string value in new[] { "CAST('1880-01-01' AS DATE)","CAST('2026-03-05' AS DATE)" }) {
				Assert.AreEqual("no",IsTrue(DbHelper.IsDateEmpty("d"),value),value);
				Assert.AreEqual("no",IsTrue(DbHelper.IsDate("d",DateTime.MinValue),value),value);
			}
			Assert.AreEqual("yes",IsTrue(DbHelper.IsDate("d",new DateTime(2026,3,5)),"CAST('2026-03-05' AS DATE)"));
		}

		#region Claims
		[TestMethod]
		public void SetClaimSent_GivesTheFirstDateOfSending() {
			long patNum=BDbmDb.CreatePatient("EdSent").PatNum;
			string today=DataCore.GetScalar("SELECT DATE_FORMAT(CURDATE(),'%Y-%m-%d')");
			long claimNum=ClaimCrud.Insert(new Claim { PatNum=patNum,ClaimType="P",ClaimStatus="W",DateService=DateTime.Today });
			SetZero("claim","DateSentOrig","ClaimNum",claimNum);
			Claims.SetClaimSent(claimNum);
			Assert.AreEqual(today,GetDate("claim","DateSentOrig","ClaimNum",claimNum));
			//The first date stays when the claim is sent again.
			DataCore.NonQ("UPDATE claim SET DateSentOrig='2026-01-05' WHERE ClaimNum="+claimNum);
			Claims.SetClaimSent(claimNum);
			Assert.AreEqual("2026-01-05",GetDate("claim","DateSentOrig","ClaimNum",claimNum));
			SetZero("claim","DateSentOrig","ClaimNum",claimNum);
			Claims.SetClaimSentForApi(claimNum,new DateTime(2026,2,3),new DateTime(2026,2,2));
			Assert.AreEqual("2026-02-02",GetDate("claim","DateSentOrig","ClaimNum",claimNum));
		}

		///<summary>The claims an ERA's claims are matched with: a preauthorization has no date of service, so it is always among them.</summary>
		[TestMethod]
		public void GetClaimTable_HasThePreauthorization() {
			long patNum=BDbmDb.CreatePatient("EdPreauth").PatNum;
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier("Syn Empty Dates Carrier").CarrierNum);
			long insSubNum=InsSubT.CreateInsSub(patNum,insPlan.PlanNum,"SYN000001").InsSubNum;
			long claimNum=ClaimCrud.Insert(new Claim { PatNum=patNum,ClaimType="PreAuth",ClaimStatus="S",ClaimFee=123.45,PlanNum=insPlan.PlanNum,InsSubNum=insSubNum });
			long claimNumOther=ClaimCrud.Insert(new Claim { PatNum=patNum,ClaimType="P",ClaimStatus="S",ClaimFee=123.45,PlanNum=insPlan.PlanNum,InsSubNum=insSubNum });
			SetZero("claim","DateService","ClaimNum",claimNum);
			SetZero("claim","DateService","ClaimNum",claimNumOther);
			List<double> listFees=new List<double> { 123.45 };
			foreach(DataTable table in new[] { Claims.GetClaimTable(new List<DateTime> { DateTime.Today },listFees),Claims.GetClaimTable(DateTime.Today.AddDays(-1),DateTime.Today,listFees) }) {
				List<string> listClaimNums=table.Select().Select(x => x["ClaimNum"].ToString()!).ToList();
				CollectionAssert.Contains(listClaimNums,claimNum.ToString());
				CollectionAssert.DoesNotContain(listClaimNums,claimNumOther.ToString(),"a claim that isn't a preauthorization is matched by its date");
			}
		}
		#endregion Claims

		#region Money and plans
		private static long InsertRepeatCharge(long patNum) {
			return RepeatChargeCrud.Insert(new RepeatCharge { PatNum=patNum,ProcCode="D0120",ChargeAmt=10,ChargeAmtAlt=-1,DateStart=DateTime.Today.AddMonths(-3),IsEnabled=true });
		}

		[TestMethod]
		public void ActiveRepeatChargeExists_WithoutAStopDate() {
			long patNum=BDbmDb.CreatePatient("EdRepeat").PatNum;
			long repeatChargeNum=InsertRepeatCharge(patNum);
			SetZero("repeatcharge","DateStop","RepeatChargeNum",repeatChargeNum);
			Assert.IsTrue(RepeatCharges.ActiveRepeatChargeExists(patNum));
			DataCore.NonQ("UPDATE repeatcharge SET DateStop=CURDATE()-INTERVAL 1 DAY WHERE RepeatChargeNum="+repeatChargeNum);
			Assert.IsFalse(RepeatCharges.ActiveRepeatChargeExists(patNum));
		}

		[TestMethod]
		public void GetDiscountPlanNumForPat_WithoutAnEnd() {
			long patNum=BDbmDb.CreatePatient("EdDiscount").PatNum;
			long discountPlanNum=DiscountPlanT.CreateDiscountPlan("Synthetic plan").DiscountPlanNum;
			long discountSubNum=DiscountPlanSubCrud.Insert(new DiscountPlanSub { PatNum=patNum,DiscountPlanNum=discountPlanNum,DateEffective=DateTime.Today.AddYears(-1) });
			SetZero("discountplansub","DateTerm","DiscountSubNum",discountSubNum);
			Assert.AreEqual(discountPlanNum,DiscountPlanSubs.GetDiscountPlanNumForPat(patNum));
			Assert.AreEqual(discountPlanNum,DiscountPlanSubs.GetDiscountPlanNumForPat(patNum,DateTime.Today),"the same plan with a date");
			Assert.AreEqual(0L,DiscountPlanSubs.GetDiscountPlanNumForPat(patNum,DateTime.Today.AddYears(-2)),"before it began");
			DataCore.NonQ("UPDATE discountplansub SET DateTerm=CURDATE()-INTERVAL 1 DAY WHERE DiscountSubNum="+discountSubNum);
			Assert.AreEqual(0L,DiscountPlanSubs.GetDiscountPlanNumForPat(patNum,DateTime.Today),"after it ended");
		}

		///<summary>An adjustment without a service date is dated by its own date.</summary>
		[TestMethod]
		public void ServiceDateView_DatesAnAdjustmentByItsOwnDate() {
			long patNum=BDbmDb.CreatePatient("EdAdjustment").PatNum;
			DateTime dateAdj=DateTime.Today.AddDays(-20);
			long adjNum=AdjustmentCrud.Insert(new Adjustment { PatNum=patNum,AdjAmt=-10,AdjDate=dateAdj,AdjType=Defs.GetDefsForCategory(DefCat.AdjTypes,true).First().DefNum,AdjNote="" });
			SetZero("adjustment","ProcDate","AdjNum",adjNum);
			ServiceDateViewCoreRow coreRow=ServiceDateViews.ReadCoreRows(RpServiceDateView.GetCoreTable(patNum,false)).Single(x => x.TranType=="Adj");
			Assert.AreEqual(dateAdj,coreRow.DateService);
		}
		#endregion Money and plans

		#region Recalls, tasks, popups, referrals
		[TestMethod]
		public void RecallList_HasARecallWithoutAnAppointment() {
			long patNum=BDbmDb.CreatePatient("EdRecall").PatNum;
			long recallTypeNum=RecallTypeT.CreateRecallType("Synthetic recall","EDREC","/X/",new Interval(0,0,6,0)).RecallTypeNum;
			long recallNum=RecallT.CreateRecall(patNum,recallTypeNum,DateTime.Today.AddDays(1),new Interval(0,0,6,0)).RecallNum;
			SetZero("recall","DateScheduled","RecallNum",recallNum);
			bool isExcludedWas=PrefC.GetBool(PrefName.RecallExcludeIfAnyFutureAppt);
			string typesWere=PrefC.GetString(PrefName.RecallTypesShowingInList);
			List<string> GetRecallNums() {
				return Recalls.GetRecallList(DateTime.Today.AddDays(-14),DateTime.Today.AddDays(14),false,0,new List<long>(),0,RecallListSort.Alphabetical,RecallListShowNumberReminders.All,-1)
					.Select().Select(x => x["RecallNum"].ToString()!).ToList();
			}
			try {
				Prefs.UpdateBool(PrefName.RecallExcludeIfAnyFutureAppt,false);
				Prefs.UpdateString(PrefName.RecallTypesShowingInList,recallTypeNum.ToString());
				CollectionAssert.Contains(GetRecallNums(),recallNum.ToString());
				DataCore.NonQ("UPDATE recall SET DateScheduled=CURDATE()+INTERVAL 3 DAY WHERE RecallNum="+recallNum);
				CollectionAssert.DoesNotContain(GetRecallNums(),recallNum.ToString(),"it has an appointment");
			}
			finally {
				Prefs.UpdateBool(PrefName.RecallExcludeIfAnyFutureAppt,isExcludedWas);
				Prefs.UpdateString(PrefName.RecallTypesShowingInList,typesWere);
			}
		}

		private static long InsertTaskDone(long taskListNum) {
			return TaskCrud.Insert(new Task { TaskListNum=taskListNum,Descript="Synthetic task",TaskStatus=TaskStatusEnum.Done,DateTimeEntry=DateTime.Today.AddDays(-90),ReminderGroupId="",DescriptOverride="" });
		}

		///<summary>A task that is done but has no finish date is listed whatever the start date, so somebody can open and correct it.</summary>
		[TestMethod]
		public void TaskList_WithDoneTasks_HasOneWithoutAFinishDate() {
			long taskListNum=TaskListT.CreateTaskList("Synthetic list").TaskListNum;
			long taskNum=InsertTaskDone(taskListNum);
			SetZero("task","DateTimeFinished","TaskNum",taskNum);
			List<long> GetTaskNums(bool showDone) {
				return Tasks.RefreshChildren(taskListNum,showDone,DateTime.Today.AddDays(-7),0,0,TaskType.All).Select(x => x.TaskNum).ToList();
			}
			CollectionAssert.AreEqual(new List<long> { taskNum },GetTaskNums(true));
			Assert.AreEqual(0,GetTaskNums(false).Count);
			DataCore.NonQ("UPDATE task SET DateTimeFinished=NOW()-INTERVAL 30 DAY WHERE TaskNum="+taskNum);
			Assert.AreEqual(0,GetTaskNums(true).Count,"finished before the start date");
		}

		[TestMethod]
		public void Popup_WithoutADisabledDate_Shows() {
			Patient patient=BDbmDb.CreatePatient("EdPopup");
			long popupNum=PopupCrud.Insert(new Popup { PatNum=patient.PatNum,Description="Synthetic popup",PopupLevel=EnumPopupLevel.Patient });
			SetZero("popup","DateTimeDisabled","PopupNum",popupNum);
			CollectionAssert.AreEqual(new List<long> { popupNum },Popups.GetForPatient(patient).Select(x => x.PopupNum).ToList());
			DataCore.NonQ("UPDATE popup SET DateTimeDisabled=NOW()-INTERVAL 1 DAY WHERE PopupNum="+popupNum);
			Assert.AreEqual(0,Popups.GetForPatient(patient).Count);
		}

		///<summary>Referred procedures that aren't complete: the window's list and the list with the same rule beside it.</summary>
		[TestMethod]
		public void ReferralTracking_HasAProcedureThatIsNotComplete() {
			Patient patient=BDbmDb.CreatePatient("EdReferral");
			Referral referral=ReferralT.CreateReferralWithoutRefAttach(0,isDoctor:true,fName:"Synthetic",lName:"EdReferral");
			long procNum=ProcedureT.CreateProcedure(patient,"D0120",ProcStat.TP,"",50).ProcNum;
			long refAttachNum=RefAttachT.CreateRefAttach(referral,patient.PatNum,DateTime.Today,ReferralType.RefTo,ReferralToStatus.None,procNum:procNum).RefAttachNum;
			SetZero("refattach","DateProcComplete","RefAttachNum",refAttachNum);
			int CountReferred() {
				return Procedures.GetReferred(DateTime.Today,DateTime.Today,false).Select().Count(x => x["PatNum"].ToString()==patient.PatNum.ToString());
			}
			int CountTracked() {
				return RefAttaches.RefreshForReferralProcTrack(DateTime.Today,DateTime.Today,false).Count(x => x.RefAttachNum==refAttachNum);
			}
			Assert.AreEqual(1,CountReferred());
			Assert.AreEqual(1,CountTracked());
			DataCore.NonQ("UPDATE refattach SET DateProcComplete=CURDATE() WHERE RefAttachNum="+refAttachNum);
			Assert.AreEqual(0,CountReferred());
			Assert.AreEqual(0,CountTracked());
		}
		#endregion Recalls, tasks, popups, referrals

		#region Database Maintenance
		[TestMethod]
		public void Maintenance_FindsADoneTaskWithoutAFinishDate() {
			DatabaseMaintenances.TasksCompletedWithInvalidFinishDateTime(false,DbmMode.Fix);
			long taskNum=InsertTaskDone(TaskListT.CreateTaskList("Synthetic list").TaskListNum);
			SetZero("task","DateTimeFinished","TaskNum",taskNum);
			StringAssert.EndsWith(DatabaseMaintenances.TasksCompletedWithInvalidFinishDateTime(false,DbmMode.Check),": 1\r\n");
			StringAssert.EndsWith(DatabaseMaintenances.TasksCompletedWithInvalidFinishDateTime(false,DbmMode.Fix),": 1\r\n");
			Assert.AreEqual(DateTime.Today.AddDays(-90),Tasks.GetOne(taskNum).DateTimeFinished,"the date it was made, for want of a note");
			Assert.AreEqual("",DatabaseMaintenances.TasksCompletedWithInvalidFinishDateTime(false,DbmMode.Check));
		}

		[TestMethod]
		public void Maintenance_FindsADocumentWithoutADate_AndOnlyOnce() {
			DatabaseMaintenances.DocumentWithInvalidDate(false,DbmMode.Fix);
			long patNum=BDbmDb.CreatePatient("EdDocument").PatNum;
			long docNum=DocumentCrud.Insert(new Document { PatNum=patNum,Description="Synthetic",DateCreated=DateTime.Today,FileName="",ToothNumbers="",Note="" });
			SetZero("document","DateCreated","DocNum",docNum);
			StringAssert.EndsWith(DatabaseMaintenances.DocumentWithInvalidDate(false,DbmMode.Check),": 1\r\n");
			StringAssert.EndsWith(DatabaseMaintenances.DocumentWithInvalidDate(false,DbmMode.Fix),": 1\r\n");
			Assert.AreEqual("0001-01-02",GetDate("document","DateCreated","DocNum",docNum));
			Assert.AreEqual("",DatabaseMaintenances.DocumentWithInvalidDate(false,DbmMode.Check),"the date the check writes is not found again");
		}
		#endregion Database Maintenance

		#region Patients and users
		[TestMethod]
		public void AdvertisingList_HasAPatientWithoutABirthdate() {
			long patNum=BDbmDb.CreatePatient("EdMailing").PatNum;
			SetZero("patient","Birthdate","PatNum",patNum);
			int CountPatients() {
				return Patients.GetPatientsWithFirstLastAppointments(new List<PatientStatus> { PatientStatus.Patient },false,new List<long>(),20,30,DateTime.MinValue,DateTime.MinValue,new List<Def>(),
					listPatNums:new List<long> { patNum }).Rows.Count;
			}
			Assert.AreEqual(1,CountPatients());
			DataCore.NonQ("UPDATE patient SET Birthdate=CURDATE()-INTERVAL 50 YEAR WHERE PatNum="+patNum);
			Assert.AreEqual(0,CountPatients(),"outside the ages");
		}

		[TestMethod]
		public void PatientsByNameAndBirthday_WithoutABirthdate() {
			Patient patient=BDbmDb.CreatePatient("EdBirthday");
			SetZero("patient","Birthdate","PatNum",patient.PatNum);
			void AssertFound(DateTime birthdate,bool isFound) {
				List<long> listExpected=isFound ? new List<long> { patient.PatNum } : new List<long>();
				Assert.AreEqual(isFound ? patient.PatNum : 0L,Patients.GetPatNumByNameAndBirthday(patient.LName,patient.FName,birthdate));
				CollectionAssert.AreEqual(listExpected,Patients.GetListPatNumsByNameAndBirthday(patient.LName,patient.FName,birthdate));
				CollectionAssert.AreEqual(listExpected,Patients.GetListByNameAndBirthdate(0,patient.LName,patient.FName,birthdate).Select(x => x.PatNum).ToList());
			}
			DateTime birthdateReal=new DateTime(1990,4,5);
			AssertFound(DateTime.MinValue,true);
			AssertFound(birthdateReal,false);
			DataCore.NonQ("UPDATE patient SET Birthdate='1990-04-05' WHERE PatNum="+patient.PatNum);
			AssertFound(DateTime.MinValue,false);
			AssertFound(birthdateReal,true);
		}

		///<summary>The Central Manager takes a permission back by all its columns.</summary>
		[TestMethod]
		public void DeleteNoCache_TakesBackAPermissionWithoutADate() {
			long userGroupNum=UserGroupT.CreateUserGroup("Synthetic group EdPermission");
			GroupPermission groupPermission=new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.AppointmentEdit };
			GroupPermissions.Insert(groupPermission);
			SetZero("grouppermission","NewerDate","GroupPermNum",groupPermission.GroupPermNum);
			GroupPermissions.DeleteNoCache(groupPermission);
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM grouppermission WHERE GroupPermNum="+groupPermission.GroupPermNum));
		}
		#endregion Patients and users

		#region Without a caller in the program today
		[TestMethod]
		public void RegistrationKeys_WithoutCharges() {
			long patNumNone=BDbmDb.CreatePatient("EdKeyNone").PatNum;
			long patNumCharged=BDbmDb.CreatePatient("EdKeyCharged").PatNum;
			foreach(long patNum in new[] { patNumNone,patNumCharged }) {
				long registrationKeyNum=RegistrationKeyT.CreateRegKey(patNum).RegistrationKeyNum;
				SetZero("registrationkey","DateDisabled","RegistrationKeyNum",registrationKeyNum);
				SetZero("registrationkey","DateEnded","RegistrationKeyNum",registrationKeyNum);
			}
			SetZero("repeatcharge","DateStop","RepeatChargeNum",InsertRepeatCharge(patNumCharged));
			List<string> listPatNums=RegistrationKeys.GetAllWithoutCharges().Select().Select(x => x["PatNum"].ToString()!).ToList();
			CollectionAssert.Contains(listPatNums,patNumNone.ToString(),"an active key without a charge");
			CollectionAssert.DoesNotContain(listPatNums,patNumCharged.ToString(),"its charge has no end");
		}

		[TestMethod]
		public void ApiSubscription_WithoutAnEnd_Exists() {
			const string URL="https://example.com/events";
			ApiSubscription apiSubscription=new ApiSubscription { CustomerKey="synthetic",EndPointUrl=URL,Workstation="",WatchTable=EnumWatchTable.Patient.ToString(),UiEventType="",Note="" };
			long apiSubscriptionNum=ApiSubscriptionCrud.Insert(apiSubscription);
			SetZero("apisubscription","DateTimeStop","ApiSubscriptionNum",apiSubscriptionNum);
			Assert.IsTrue(ApiSubscriptions.IsExistingSubscription(apiSubscription));
			Assert.AreEqual(apiSubscriptionNum,ApiSubscriptions.GetOne("synthetic",URL,"",EnumWatchTable.Patient)?.ApiSubscriptionNum);
			Assert.IsNull(ApiSubscriptions.GetOne("synthetic",URL,"",EnumWatchTable.Provider),"another table");
			DataCore.NonQ("UPDATE apisubscription SET DateTimeStop=NOW()-INTERVAL 2 DAY WHERE ApiSubscriptionNum="+apiSubscriptionNum);
			Assert.IsFalse(ApiSubscriptions.IsExistingSubscription(apiSubscription));
			Assert.IsNull(ApiSubscriptions.GetOne("synthetic",URL,"",EnumWatchTable.Patient));
		}

		///<summary>The full lists: a row whose date of change (or entry) is the zero date belongs to them as any other.</summary>
		[TestMethod]
		public void FullLists_HaveARowWithTheZeroDate() {
			const long NUM_OTHER=987654;//a fee schedule and a carrier that no other test uses
			long patNum=BDbmDb.CreatePatient("EdLists").PatNum;
			(string table,string column,string key,long num,Func<IEnumerable<long>> funcGet)[] arrayLists={
				("claimproc","SecDateTEdit","ClaimProcNum",ClaimProcCrud.Insert(new ClaimProc { PatNum=patNum }),() => ClaimProcs.GetClaimProcsForApi(100,0,0,0,patNum,0).Select(x => x.ClaimProcNum)),
				("fee","SecDateTEdit","FeeNum",FeeCrud.Insert(new Fee { FeeSched=NUM_OTHER,CodeNum=1,Amount=1 }),() => Fees.GetFeesForApi(100,0,NUM_OTHER,0,-1,-1).Select(x => x.FeeNum)),
				("insplan","SecDateEntry","PlanNum",InsPlanCrud.Insert(new InsPlan { CarrierNum=NUM_OTHER }),() => InsPlans.GetInsPlansForApi(100,0,null,NUM_OTHER).Select(x => x.PlanNum)),
				("labcase","DateTStamp","LabCaseNum",LabCaseCrud.Insert(new LabCase { PatNum=patNum }),() => LabCases.GetLabCasesForApi(100,0,patNum,0,-1,-1,0).Select(x => x.LabCaseNum)),
				("patplan","SecDateTEdit","PatPlanNum",PatPlanCrud.Insert(new PatPlan { PatNum=patNum,Ordinal=1 }),() => PatPlans.GetPatPlansForApi(100,0,patNum,-1).Select(x => x.PatPlanNum)),
				("paysplit","SecDateTEdit","SplitNum",PaySplitCrud.Insert(new PaySplit { PatNum=patNum }),() => PaySplits.GetPaySplitsForApi(0,patNum,100,0).Select(x => x.SplitNum)),
				("procnote","EntryDateTime","ProcNoteNum",ProcNoteCrud.Insert(new ProcNote { PatNum=patNum,Note="",Signature="" }),() => ProcNotes.GetProcNotesForApi(100,0,patNum,0).Select(x => x.ProcNoteNum)),
				("referral","DateTStamp","ReferralNum",ReferralCrud.Insert(new Referral { LName="EdLists",FName="Synthetic" }),
					() => Referrals.GetReferralsForApi(100000,0,false,false,false,false,false).Select(x => x.ReferralNum)),
				("rxpat","DateTStamp","RxNum",RxPatCrud.Insert(new RxPat { PatNum=patNum,Drug="Synthetic" }),() => RxPats.GetRxPatsForApi(100,0,patNum).Select(x => x.RxNum)),
			};
			foreach((string table,string column,string key,long num,Func<IEnumerable<long>> funcGet) in arrayLists) {
				SetZero(table,column,key,num);
			}
			Assert.AreEqual("",string.Join(" ",arrayLists.Where(x => !x.funcGet().Contains(x.num)).Select(x => x.table)));
		}
		#endregion Without a caller in the program today
	}
}
