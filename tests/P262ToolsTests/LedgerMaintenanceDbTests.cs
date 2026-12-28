// DBM-LEDGER (docs/specs/api-ledger.md, section 9, 81 to 84): what Database Maintenance got wrong in payment plans, splits and balances, on the scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using ApiArea=OpenPmsDentalBusiness.Api.ApiArea;
using ApiRouting=OpenPmsDentalBusiness.Api.ApiRouting;
using Crud=OpenPmsDentalBusiness.Crud;

namespace P262ToolsTests {
	[TestClass]
	public class LedgerMaintenanceDbTests {
		private const double STALE=777;

		[TestInitialize]
		public void TestInitialize() {
			ToolsDb.Begin();
			ApiRouting.FuncIsRoutedOverride=x => false;//this suite has no API: the program's own aging
			Prefs.UpdateString(PrefName.AgingBeginDateTime,"");
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=null;
			if(ToolsDb.SkipReason==null) {
				Prefs.UpdateString(PrefName.AgingBeginDateTime,"");
			}
		}

		private static PayPlan InsertPayPlan(long patNum,long planNum,long guarantor) {
			PayPlan payPlan=new PayPlan { PatNum=patNum,Guarantor=guarantor,PlanNum=planNum,PayPlanDate=DateTime.Today.AddDays(-30),Note="" };
			Crud.PayPlanCrud.Insert(payPlan);
			return payPlan;
		}

		private static void SetStale(params Patient[] arrayPatients) {
			DataCore.NonQ("UPDATE patient SET BalTotal="+POut.Double(STALE)+" WHERE PatNum IN("+string.Join(",",arrayPatients.Select(x => POut.Long(x.PatNum)))+")");
		}

		private static double GetBalance(Patient patient) {
			return Patients.GetPat(patient.PatNum).BalTotal;
		}

		///<summary>A family's payment on an insurance plan, and another family's insurance payment on a patient payment plan.</summary>
		private static (Patient patientSplit,PaySplit paySplit,Patient patientClaimProc,ClaimProc claimProc) InsertInvalid() {
			Patient patientSplit=ToolsDb.NewPatient();
			ToolsDb.InsertProcedure(patientSplit.PatNum,DateTime.Today.AddDays(-10));
			Payment payment=ToolsDb.InsertPayment(patientSplit.PatNum,ToolsDb.NewPayType(),30,DateTime.Today.AddDays(-5));
			PaySplit paySplit=ToolsDb.InsertSplit(payment,30,payPlanNum:InsertPayPlan(patientSplit.PatNum,99,0).PayPlanNum);
			Patient patientClaimProc=ToolsDb.NewPatient();
			Procedure procedure=ToolsDb.InsertProcedure(patientClaimProc.PatNum,DateTime.Today.AddDays(-10));
			ClaimProc claimProc=new ClaimProc { PatNum=patientClaimProc.PatNum,ProcNum=procedure.ProcNum,ClaimNum=1,Status=ClaimProcStatus.Received,InsPayAmt=40,DateCP=DateTime.Today.AddDays(-5),
				ProcDate=procedure.ProcDate,ProvNum=1,PayPlanNum=InsertPayPlan(patientClaimProc.PatNum,0,patientClaimProc.PatNum).PayPlanNum,AllowedOverride=-1,CopayAmt=-1,PaidOtherIns=-1 };
			Crud.ClaimProcCrud.Insert(claimProc);
			SetStale(patientSplit,patientClaimProc);
			return (patientSplit,paySplit,patientClaimProc,claimProc);
		}

		private static void AssertDetached(PaySplit paySplit,ClaimProc claimProc) {
			Assert.AreEqual(0L,ToolsDb.GetSplits(paySplit.PayNum).Single().PayPlanNum);
			Assert.AreEqual(0L,Crud.ClaimProcCrud.SelectOne(claimProc.ClaimProcNum).PayPlanNum);
		}

		///<summary>84.</summary>
		[TestMethod]
		public void DetachPayments_TheFamiliesBalancesAreBroughtUpToDate() {
			(Patient patientSplit,PaySplit paySplit,Patient patientClaimProc,ClaimProc claimProc)=InsertInvalid();
			string log=DatabaseMaintenances.DetachInvalidPaymentPlanPayments();
			AssertDetached(paySplit,claimProc);
			Assert.AreEqual((70.0,60.0),(GetBalance(patientSplit),GetBalance(patientClaimProc)),"100 less the payment, both families.");
			Assert.IsFalse(log.Contains("balances"),log);
			Assert.AreEqual("No payments found that needed to be detached from payment plans.",DatabaseMaintenances.DetachInvalidPaymentPlanPayments());
		}

		///<summary>84: aging that cannot run now is told, and undoes nothing.</summary>
		[TestMethod]
		public void DetachPayments_AgingIsBusy_ItIsTold_AndThePaymentsStayDetached() {
			(Patient patientSplit,PaySplit paySplit,Patient patientClaimProc,ClaimProc claimProc)=InsertInvalid();
			Prefs.UpdateString(PrefName.AgingBeginDateTime,POut.DateT(MiscData.GetNowDateTime(),false));
			string log=DatabaseMaintenances.DetachInvalidPaymentPlanPayments();
			AssertDetached(paySplit,claimProc);
			StringAssert.Contains(log,"The following patient payments were detached");
			StringAssert.Contains(log,"The balances of 2 families are not up to date yet");
			Assert.AreEqual((STALE,STALE),(GetBalance(patientSplit),GetBalance(patientClaimProc)));
			Assert.IsFalse(PrefC.IsAgingAllowedToStart(),"The other aging's mark stays.");
		}

		///<summary>84: aging that fails (the API that does it is away) is told too.</summary>
		[TestMethod]
		public void DetachPayments_AgingFails_ItIsTold_AndThePaymentsStayDetached() {
			(Patient _,PaySplit paySplit,Patient _,ClaimProc claimProc)=InsertInvalid();
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Statements ? throw new InvalidOperationException("Synthetic") : false;
			string log=DatabaseMaintenances.DetachInvalidPaymentPlanPayments();
			AssertDetached(paySplit,claimProc);
			StringAssert.Contains(log,"The balances of 2 families are not up to date yet");
			Assert.IsFalse(log.Contains("Synthetic"));
		}

		///<summary>84: a transfer between two families, moved to the conversion date.</summary>
		[TestMethod]
		public void ConversionDates_TheFamiliesBalancesAreBroughtUpToDate() {
			DateTime dateConversion=new DateTime(2009,3,31);
			Patient patient=ToolsDb.NewPatient();
			Patient patientOther=ToolsDb.NewPatient();
			ToolsDb.InsertProcedure(patient.PatNum,dateConversion.AddMonths(-2));
			Payment payment=ToolsDb.InsertPayment(patient.PatNum,0,0,new DateTime(2010,1,10));
			ToolsDb.InsertSplit(payment,-25,unearnedType:1);
			PaySplit paySplit=ToolsDb.InsertSplit(payment,25,unearnedType:1);
			paySplit.PatNum=patientOther.PatNum;
			Crud.PaySplitCrud.Update(paySplit);
			SetStale(patient,patientOther);
			string log=DatabaseMaintenances.FixConversionPaymentDates(new List<long> { payment.PayNum },dateConversion);
			Assert.AreEqual(dateConversion,ToolsDb.GetPayment(payment.PayNum).PayDate,log);
			Assert.AreEqual((125.0,-25.0),(GetBalance(patient),GetBalance(patientOther)));
			Assert.IsFalse(log.Contains("balances"),log);
			//Nothing moved, nothing aged.
			SetStale(patient);
			DatabaseMaintenances.FixConversionPaymentDates(new List<long> { payment.PayNum },dateConversion);
			Assert.AreEqual(STALE,GetBalance(patient));
		}

		///<summary>81: every insurance plan was found and logged at each run.</summary>
		[TestMethod]
		public void InsurancePlanWithoutAGuarantor_IsNotFound() {
			PayPlan payPlanRight=InsertPayPlan(ToolsDb.NewPatient().PatNum,99,0);
			PayPlan payPlanWrong=InsertPayPlan(ToolsDb.NewPatient().PatNum,99,5);
			DatabaseMaintenances.InsPayPlanWithNonZeroGuarantor(false,DbmMode.Fix);
			Assert.AreEqual(1,ToolsDb.GetDbmLogs("InsPayPlanWithNonZeroGuarantor",payPlanWrong.PayPlanNum).Count);
			Assert.AreEqual(0L,Crud.PayPlanCrud.SelectOne(payPlanWrong.PayPlanNum).Guarantor);
			Assert.AreEqual(0,ToolsDb.GetDbmLogs("InsPayPlanWithNonZeroGuarantor",payPlanRight.PayPlanNum).Count);
			Assert.AreEqual("",DatabaseMaintenances.InsPayPlanWithNonZeroGuarantor(false,DbmMode.Check));
		}

		///<summary>82: a saved card without a plan was logged as changed.</summary>
		[TestMethod]
		public void SavedCardWithoutAPlan_IsNotLogged() {
			long Insert(long payPlanNum) => Crud.CreditCardCrud.Insert(new CreditCard { PatNum=ToolsDb.NewPatient().PatNum,PayPlanNum=payPlanNum });
			long creditCardNumRight=Insert(0);
			long creditCardNumWrong=Insert(987654321);
			DatabaseMaintenances.PayPlanChargeWithInvalidPayPlanNum(false,DbmMode.Fix);
			Assert.AreEqual(1,ToolsDb.GetDbmLogs("PayPlanChargeWithInvalidPayPlanNum",creditCardNumWrong).Count);
			Assert.AreEqual(0L,Crud.CreditCardCrud.SelectOne(creditCardNumWrong).PayPlanNum);
			Assert.AreEqual(0,ToolsDb.GetDbmLogs("PayPlanChargeWithInvalidPayPlanNum",creditCardNumRight).Count);
		}

		///<summary>A procedure and an adjustment on a plan whose row is gone could not be deleted. The links go, with a line each; those of a plan that is there stay.</summary>
		[TestMethod]
		public void LinksOfAPlanThatIsGone_AreDeleted_AndTheirProcedureCanBe() {
			const long GONE=987654321;
			Patient patient=ToolsDb.NewPatient();
			Procedure procedure=ToolsDb.InsertProcedure(patient.PatNum,DateTime.Today.AddDays(-10));
			Procedure procedureOnPlan=ToolsDb.InsertProcedure(patient.PatNum,DateTime.Today.AddDays(-10));
			Adjustment adjustment=ToolsDb.InsertAdjustment(patient.PatNum,DateTime.Today.AddDays(-10),20);
			PayPlan payPlan=InsertPayPlan(patient.PatNum,0,patient.PatNum);
			long Insert(long payPlanNum,PayPlanLinkType payPlanLinkType,long fKey) => Crud.PayPlanLinkCrud.Insert(new PayPlanLink { PayPlanNum=payPlanNum,LinkType=payPlanLinkType,FKey=fKey });
			Insert(GONE,PayPlanLinkType.Procedure,procedure.ProcNum);
			Insert(GONE,PayPlanLinkType.Adjustment,adjustment.AdjNum);
			long payPlanLinkNumOrthoCase=Insert(GONE,PayPlanLinkType.OrthoCase,77);//no procedure or adjustment: not counted, and it stays
			long payPlanLinkNumKept=Insert(payPlan.PayPlanNum,PayPlanLinkType.Procedure,procedureOnPlan.ProcNum);
			Assert.ThrowsExactly<Exception>(() => Procedures.ValidateDelete(procedure.ProcNum));
			StringAssert.EndsWith(DatabaseMaintenances.PayPlanLinkWithInvalidPayPlanNum(false,DbmMode.Check),": 2\r\n");
			Assert.AreEqual(3,PayPlanLinks.GetListForPayplan(GONE).Count,"Check changes nothing.");
			StringAssert.EndsWith(DatabaseMaintenances.PayPlanLinkWithInvalidPayPlanNum(false,DbmMode.Fix),": 2\r\n");
			Assert.AreEqual(payPlanLinkNumOrthoCase,PayPlanLinks.GetListForPayplan(GONE).Single().PayPlanLinkNum);
			Assert.AreEqual(payPlanLinkNumKept,PayPlanLinks.GetListForPayplan(payPlan.PayPlanNum).Single().PayPlanLinkNum);
			List<DbmLog> listDbmLogs=ToolsDb.GetDbmLogs(nameof(DatabaseMaintenances.PayPlanLinkWithInvalidPayPlanNum),GONE);
			Assert.AreEqual(2,listDbmLogs.Count);
			Assert.IsTrue(listDbmLogs.Any(x => x.LogText.Contains("Procedure "+procedure.ProcNum+":")),listDbmLogs[0].LogText);
			Procedures.ValidateDelete(procedure.ProcNum);
			Assert.AreEqual("",DatabaseMaintenances.PayPlanLinkWithInvalidPayPlanNum(false,DbmMode.Check));
		}

		///<summary>83: with every payment type hidden, the fix stopped with an error.</summary>
		[TestMethod]
		public void SplitsWithoutAPayment_NoPaymentTypeVisible_AMessage_AndNothingChanged() {
			Patient patient=ToolsDb.NewPatient();
			PaySplit paySplit=ToolsDb.InsertSplit(new Payment { PayNum=876543210,PatNum=patient.PatNum,PayDate=DateTime.Today },15);
			List<long> listDefNums=Defs.GetDefsForCategory(DefCat.PaymentTypes,true).Select(x => x.DefNum).ToList();
			string where=" WHERE DefNum IN("+string.Join(",",listDefNums.Append(0))+")";
			DataCore.NonQ("UPDATE definition SET IsHidden=1"+where);
			Cache.Refresh(InvalidType.Defs);
			try {
				string log=DatabaseMaintenances.PaySplitWithInvalidPayNum(false,DbmMode.Fix,patient.PatNum);
				StringAssert.Contains(log,"not fixed: 1. There is no payment type");
				Assert.IsNull(ToolsDb.GetPayment(876543210));
				Assert.AreEqual(876543210L,Crud.PaySplitCrud.SelectOne(paySplit.SplitNum).PayNum);
			}
			finally {
				DataCore.NonQ("UPDATE definition SET IsHidden=0"+where);
				Cache.Refresh(InvalidType.Defs);
			}
			ToolsDb.NewPayType();
			DatabaseMaintenances.PaySplitWithInvalidPayNum(false,DbmMode.Fix,patient.PatNum);
			Assert.AreEqual(15.0,ToolsDb.GetPayment(876543210).PayAmt);
		}
	}
}
