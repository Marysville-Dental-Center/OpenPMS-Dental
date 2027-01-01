// Database Maintenance: which check-in rules are orphaned, the auto code made for items without one, and what the breakdowns of pay plan charges and of procedures that are not complete say; on the scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Crud;
using UnitTestsCore;

namespace BDBMTests {
	[TestClass]
	public class MaintenanceBreakdownsDbTests {
		[TestInitialize]
		public void Init() {
			BDbmDb.Begin();
		}

		[TestCleanup]
		public void Cleanup() {
			if(BDbmDb.SkipReason==null) {
				DataCore.NonQ("DELETE FROM eclipboardsheetdef");
			}
		}

		private static long InsertRule(long sheetDefNum,long eFormDefNum) {
			return EClipboardSheetDefCrud.Insert(new EClipboardSheetDef { SheetDefNum=sheetDefNum,EFormDefNum=eFormDefNum,IgnoreSheetDefNums="",SheetDefNumsConsidered="" });
		}

		[TestMethod]
		public void CheckInRules_OfAnEFormAreNotOrphaned() {
			DataCore.NonQ("DELETE FROM eclipboardsheetdef");
			long numEForm=InsertRule(0,8000001);
			long numSheetGone=InsertRule(987654321,0);
			Assert.AreEqual("Invalid rules for patient forms found: 1\r\n",DatabaseMaintenances.EClipboardOrphanedSheetDefRow(false,DbmMode.Check));
			DatabaseMaintenances.EClipboardOrphanedSheetDefRow(false,DbmMode.Fix);
			List<long> listNums=DataCore.GetTable("SELECT EClipboardSheetDefNum FROM eclipboardsheetdef").Select().Select(x => PIn.Long(x[0].ToString())).ToList();
			CollectionAssert.AreEqual(new List<long> { numEForm },listNums,"The rule for the eForm stays; the one whose sheet is gone ("+numSheetGone+") goes.");
			Assert.AreEqual("",DatabaseMaintenances.EClipboardOrphanedSheetDefRow(false,DbmMode.Check));
		}

		[TestMethod]
		public void AutoCodeItemsWithoutANumber_GetTheOneAutoCodeThatFixMakes() {
			DatabaseMaintenances.AutoCodeItemsWithNoAutoCode(false,DbmMode.Fix);//start clean
			long countBefore=long.Parse(DataCore.GetScalar("SELECT COUNT(*) FROM autocode"));
			List<long> listNums=new List<long> { AutoCodeItemCrud.Insert(new AutoCodeItem { AutoCodeNum=0 }),AutoCodeItemCrud.Insert(new AutoCodeItem { AutoCodeNum=0 }) };
			try {
				DatabaseMaintenances.AutoCodeItemsWithNoAutoCode(false,DbmMode.Fix);
				Assert.AreEqual("",DatabaseMaintenances.AutoCodeItemsWithNoAutoCode(false,DbmMode.Check));
				Assert.AreEqual("",DatabaseMaintenances.AutoCodeItemsWithNoAutoCode(false,DbmMode.Fix),"A second Fix finds nothing.");
				Assert.AreEqual(countBefore+1,long.Parse(DataCore.GetScalar("SELECT COUNT(*) FROM autocode")));
			}
			finally {
				DataCore.NonQ("DELETE FROM autocode WHERE AutoCodeNum IN(SELECT AutoCodeNum FROM autocodeitem WHERE AutoCodeItemNum IN("+string.Join(",",listNums)+"))");
				DataCore.NonQ("DELETE FROM autocodeitem WHERE AutoCodeItemNum IN("+string.Join(",",listNums)+")");
			}
		}

		///<summary>Two estimates for one procedure and plan, one of them with the number of another patient: the check looked at each patient alone and found nothing.</summary>
		[TestMethod]
		public void MultipleClaimProcs_OneOfThemNamesAnotherPatient_AreFound() {
			Patient patient=PatientT.CreatePatient("MultiPat",lName:"Sample",fName:"Multi");
			Patient patientOther=PatientT.CreatePatient("MultiOther",lName:"Sample",fName:"Other");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"D0120",ProcStat.C,"",50);
			string before=DatabaseMaintenances.ProcedurelogMultipleClaimProcForInsSub(true,DbmMode.Check);
			foreach(long patNum in new[] { patient.PatNum,patientOther.PatNum }) {
				ClaimProcCrud.Insert(new ClaimProc { ProcNum=procedure.ProcNum,PatNum=patNum,InsSubNum=987001,PlanNum=987002,Status=ClaimProcStatus.Estimate });
			}
			try {
				Assert.AreNotEqual(before,DatabaseMaintenances.ProcedurelogMultipleClaimProcForInsSub(true,DbmMode.Check));
				StringAssert.Contains(DatabaseMaintenances.ProcedurelogMultipleClaimProcForInsSub(false,DbmMode.Breakdown),"   "+patient.PatNum+"-"+patient.LName+", "+patient.FName+"  Procedure Date: ");
				StringAssert.StartsWith(DatabaseMaintenances.ClaimProcAttachedToPatientPaymentPlans(true,DbmMode.Check),"ClaimProcs attached to patient payment plans: ");
			}
			finally {
				DataCore.NonQ("DELETE FROM claimproc WHERE ProcNum="+procedure.ProcNum);
			}
		}

		[TestMethod]
		public void PayPlanCharges_TheBreakdownNamesTheGuarantorAndThePatient() {
			Patient patient=PatientT.CreatePatient("PlanPat",lName:"Sample",fName:"Child");
			Patient patientGuar=PatientT.CreatePatient("PlanGuar",lName:"Sample",fName:"Parent");
			PayPlan payPlan=PayPlanT.CreatePayPlanNoCharges(patient.PatNum,100,new DateTime(2026,1,5),patientGuar.PatNum,doSetGuarantorToPatNum:false);
			PayPlanCharges.Insert(new PayPlanCharge { PayPlanNum=payPlan.PayPlanNum,PatNum=patient.PatNum,Guarantor=patientGuar.PatNum,ChargeDate=new DateTime(2026,1,5),Principal=100,ProvNum=0,Note="" });
			string log=DatabaseMaintenances.PayPlanChargeProvNum(false,DbmMode.Breakdown);
			StringAssert.Contains(log,"Guarantor: #"+patientGuar.PatNum+" - "+patientGuar.FName+" "+patientGuar.LName+"\r\n      For Patient: #"+patient.PatNum+" - "+patient.FName+" "+patient.LName+"\r\n");
		}

		[TestMethod]
		public void ProceduresNotComplete_TheBreakdownListsEachLabFeeOnce() {
			Patient patient=BDbmDb.CreatePatient("LabFees");
			//The first procedure has two lab fees; the second has one, which broke the breakdown.
			Procedure procedure1=ProcedureT.CreateProcedure(patient,"T7001",ProcStat.TP,"",100,new DateTime(2026,1,5));
			Procedure procedure2=ProcedureT.CreateProcedure(patient,"T7002",ProcStat.TP,"",100,new DateTime(2026,1,5));
			List<Procedure> listProceduresLab=new List<Procedure> {
				ProcedureT.CreateProcedure(patient,"T7101",ProcStat.TP,"",10,new DateTime(2026,1,5),procNumLab:procedure1.ProcNum),
				ProcedureT.CreateProcedure(patient,"T7102",ProcStat.TP,"",10,new DateTime(2026,1,5),procNumLab:procedure1.ProcNum),
				ProcedureT.CreateProcedure(patient,"T7103",ProcStat.TP,"",10,new DateTime(2026,1,5),procNumLab:procedure2.ProcNum),
			};
			long claimNum=987650001;
			foreach(Procedure procedure in new[] { procedure1,procedure2 }) {
				ClaimProcCrud.Insert(new ClaimProc { ProcNum=procedure.ProcNum,PatNum=patient.PatNum,ClaimNum=claimNum,Status=ClaimProcStatus.Received,ProcDate=new DateTime(2026,1,5),
					CodeSent="",Remarks="",ClaimAdjReasonCodes="",EstimateNote="" });
			}
			PaySplit paySplit=PaySplitT.CreateSplit(0,patient.PatNum,987650002,0,new DateTime(2026,1,5),procedure1.ProcNum,0,25,0);
			string log=DatabaseMaintenances.ProcedurelogNotCompletedAttachedToReceivedClaimprocOrPaySplitOrAdj(false,DbmMode.Breakdown,patient.PatNum);
			string claim=log.Substring(log.IndexOf("  Claim (ClaimNum: "+claimNum+")",StringComparison.Ordinal)).Split(new[] { "  Payment (" },StringSplitOptions.None)[0];
			CollectionAssert.AreEqual(listProceduresLab.Select(x => x.ProcNum).ToList(),
				claim.Split(new[] { "\r\n" },StringSplitOptions.None).Where(x => x.Contains("Lab Fee")).Select(x => long.Parse(x.Split(new[] { "ProcNum:" },StringSplitOptions.None)[1].Split(')')[0])).ToList(),log);
			StringAssert.Contains(log,"  Payment (SplitNum: "+paySplit.SplitNum+") ");
		}

		[TestMethod]
		public void FutureDates_AProcedureOnADynamicPlanIsListedOnce() {
			bool isAllowed=PrefC.GetBool(PrefName.FutureTransDatesAllowed);
			int payPlansVersion=PrefC.GetInt(PrefName.PayPlansVersion);
			PrefT.UpdateBool(PrefName.FutureTransDatesAllowed,false);
			PrefT.UpdateInt(PrefName.PayPlansVersion,(int)PayPlanVersions.AgeCreditsAndDebits);
			try {
				Patient patient=BDbmDb.CreatePatient("FutureDates");
				Procedure procedure=ProcedureT.CreateProcedure(patient,"T7201",ProcStat.C,"",123,DateTime.Today.AddDays(40));
				PayPlan payPlan=PayPlanT.CreatePayPlanNoCharges(patient.PatNum,123,DateTime.Today,patient.PatNum);
				PayPlanLinkCrud.Insert(new PayPlanLink { PayPlanNum=payPlan.PayPlanNum,LinkType=PayPlanLinkType.Procedure,FKey=procedure.ProcNum });
				string log=DatabaseMaintenances.TransactionsWithFutureDates(false,DbmMode.Breakdown);
				Assert.AreEqual(1,log.Split(new[] { "found for patient #"+patient.PatNum+" " },StringSplitOptions.None).Length-1,log);
				DataCore.NonQ("UPDATE procedurelog SET ProcDate=CURDATE() WHERE ProcNum="+procedure.ProcNum);
				StringAssert.StartsWith(DatabaseMaintenances.TransactionsWithFutureDates(true,DbmMode.Check),"Future dated transactions found: 0");
				Assert.AreEqual("",DatabaseMaintenances.TransactionsWithFutureDates(false,DbmMode.Check),"As every other check, it says nothing when it finds nothing.");
			}
			finally {
				PrefT.UpdateBool(PrefName.FutureTransDatesAllowed,isAllowed);
				PrefT.UpdateInt(PrefName.PayPlansVersion,payPlansVersion);
			}
		}

		[TestMethod]
		public void RemoveNulls_LeavesTheColumnsThatTheDatabaseComputes() {
			BDbmDb.CreatePatient("RemoveNulls");//without an e-mail address, so the computed one is null
			DatabaseMaintenances.MySqlRemoveNullStrings();
			Assert.AreEqual(0,DatabaseMaintenances.MySqlRemoveNullStrings(),"The second time there is nothing left to replace.");
		}

		[TestMethod]
		public void EtransTexts_OneWhoseTransactionIsStillToComeStays() {
			long numOld=EtransMessageTextCrud.Insert(new EtransMessageText { MessageText="Old, unused" });
			long numUsed=EtransMessageTextCrud.Insert(new EtransMessageText { MessageText="Used" });
			long etransNum=EtransCrud.Insert(new Etrans { EtransMessageTextNum=numUsed,Note="" });
			DataCore.NonQ("UPDATE etrans SET DateTimeTrans=NOW()-INTERVAL 3 DAY WHERE EtransNum="+etransNum);
			long numNew=EtransMessageTextCrud.Insert(new EtransMessageText { MessageText="Its transaction is still to come" });
			try {
				DatabaseMaintenances.ClearOldEtransMessageText();
				CollectionAssert.AreEqual(new List<long> { numUsed,numNew },DataCore.GetTable("SELECT EtransMessageTextNum FROM etransmessagetext WHERE EtransMessageTextNum>="+numOld+" ORDER BY EtransMessageTextNum")
					.Select().Select(x => PIn.Long(x[0].ToString())).ToList());
			}
			finally {
				DataCore.NonQ("DELETE FROM etrans WHERE EtransNum="+etransNum);
				DataCore.NonQ("DELETE FROM etransmessagetext WHERE EtransMessageTextNum>="+numOld);
			}
		}
	}
}
