// The Overcharged Payment Plans report and the Close Payment Plans tool (docs/specs/api-ledger.md, section 9, bugs 64 to 67). Synthetic data on a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPAYTests {
	[TestClass]
	public class PayPlanCloseAndOverchargedTests {
		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			BPayDb.LogInWith(EnumPermType.PaymentCreate,EnumPermType.AccountModule,EnumPermType.PayPlanEdit);
		}

		private static PayPlan NewDynamicPlan(Patient patient,List<Procedure> listProcedures,List<Adjustment>? listAdjustments=null) {
			return PayPlanT.CreateDynamicPaymentPlan(patient.PatNum,patient.PatNum,DateTime.Today,0,0,20,listProcedures,listAdjustments??new List<Adjustment>(),PayPlanFrequency.Monthly,
				dynamicPayPlanTPOptions:DynamicPayPlanTPOptions.TreatAsComplete,runService:false,doInsertChargeForToday:false);
		}

		private static void AddCharge(PayPlan payPlan,Patient patient,double principal,long fKey,PayPlanLinkType payPlanLinkType=PayPlanLinkType.Procedure) {
			PayPlanCharges.Insert(PayPlanEdit.CreateDebitChargeDynamic(payPlan,Patients.GetFamily(patient.PatNum),0,0,principal,0,DateTime.Today,"",fKey,payPlanLinkType));
		}

		private static void AddSplit(Patient patient,double amount,long procNum=0,long adjNum=0,long payPlanNum=0) {
			Payment payment=PaymentT.MakePaymentNoSplits(patient.PatNum,amount,DateTime.Today,payType:Defs.GetDefsForCategory(DefCat.PaymentTypes,true).First().DefNum);
			PaySplits.Insert(new PaySplit { PatNum=patient.PatNum,PayNum=payment.PayNum,ProcNum=procNum,AdjNum=adjNum,PayPlanNum=payPlanNum,ProvNum=patient.PriProv,SplitAmt=amount,DatePay=DateTime.Today });
		}

		private static List<string> GetOvercharged(Patient patient) {
			DataTable table=RpDPPOvercharged.GetDPPOvercharged(DateTime.Today.AddMonths(-1),DateTime.Today,new List<long>(),new List<long>(),patient.PatNum);
			return table.Rows.Cast<DataRow>().Select(x => x["PayPlanNum"]+" "+x["LinkType"]+" "+x["FKey"]+": debits "+PIn.Double(x["planDebits"].ToString())+", over "+PIn.Double(x["amtOvercharged"].ToString())
				+", outside "+PIn.Double(x["patPaidOutsidePlan"].ToString())+", on plan "+PIn.Double(x["patPaidOnPlan"].ToString())).ToList();
		}

		#region Overcharged Payment Plans (64, 65)
		///<summary>A procedure of 100.00 on two plans, 60.00 charged on each: neither charges more than its production.</summary>
		[TestMethod]
		public void Overcharged_AProcedureOnTwoPlans_CountsEachPlansOwnCharges() {
			Patient patient=BPayDb.CreatePatient("TwoPlans");
			Procedure procedure=BPayDb.CreateProcedure(patient,ProcStat.C,100);
			PayPlan payPlan1=NewDynamicPlan(patient,new List<Procedure> { procedure });
			PayPlan payPlan2=NewDynamicPlan(patient,new List<Procedure> { procedure });
			AddCharge(payPlan1,patient,60,procedure.ProcNum);
			AddCharge(payPlan2,patient,60,procedure.ProcNum);
			CollectionAssert.AreEqual(new List<string>(),GetOvercharged(patient));
			AddCharge(payPlan2,patient,70,procedure.ProcNum);
			CollectionAssert.AreEqual(new List<string> { payPlan2.PayPlanNum+" "+(int)PayPlanLinkType.Procedure+" "+procedure.ProcNum+": debits 130, over 30, outside 0, on plan 0" },GetOvercharged(patient));
		}

		///<summary>A procedure of 100.00 with an adjustment of 20.00, 10.00 paid on the procedure and 15.00 on its adjustment outside the plan, 5.00 and 4.00 on the plan, 130.00 charged: one line, over by
		///130.00-(120.00-25.00)=35.00.</summary>
		[TestMethod]
		public void Overcharged_SplitsOnAProcedureAndOnItsAdjustment_AreOneLine() {
			Patient patient=BPayDb.CreatePatient("TwoSplits");
			Procedure procedure=BPayDb.CreateProcedure(patient,ProcStat.C,100);
			Adjustment adjustment=AdjustmentT.MakeAdjustment(patient.PatNum,20,procNum:procedure.ProcNum,adjType:Defs.GetPositiveAdjTypes()[0].DefNum,provNum:patient.PriProv);
			PayPlan payPlan=NewDynamicPlan(patient,new List<Procedure> { procedure });
			AddSplit(patient,10,procNum:procedure.ProcNum);
			AddSplit(patient,15,procNum:procedure.ProcNum,adjNum:adjustment.AdjNum);
			AddSplit(patient,5,procNum:procedure.ProcNum,payPlanNum:payPlan.PayPlanNum);
			AddSplit(patient,4,procNum:procedure.ProcNum,adjNum:adjustment.AdjNum,payPlanNum:payPlan.PayPlanNum);
			AddCharge(payPlan,patient,130,procedure.ProcNum);
			CollectionAssert.AreEqual(new List<string> { payPlan.PayPlanNum+" "+(int)PayPlanLinkType.Procedure+" "+procedure.ProcNum+": debits 130, over 35, outside 25, on plan 9" },GetOvercharged(patient));
		}

		///<summary>An adjustment of 40.00 on a plan, with splits that name it alone and with a procedure.</summary>
		[TestMethod]
		public void Overcharged_AnAdjustment_IsSummedByTheAdjustment() {
			Patient patient=BPayDb.CreatePatient("AdjSplits");
			Procedure procedure=BPayDb.CreateProcedure(patient,ProcStat.C,100);
			Adjustment adjustment=AdjustmentT.MakeAdjustment(patient.PatNum,40,adjType:Defs.GetPositiveAdjTypes()[0].DefNum,provNum:patient.PriProv);
			PayPlan payPlan=NewDynamicPlan(patient,new List<Procedure>(),new List<Adjustment> { adjustment });
			AddSplit(patient,10,adjNum:adjustment.AdjNum);
			AddSplit(patient,5,procNum:procedure.ProcNum,adjNum:adjustment.AdjNum);
			AddCharge(payPlan,patient,45,adjustment.AdjNum,PayPlanLinkType.Adjustment);
			CollectionAssert.AreEqual(new List<string> { payPlan.PayPlanNum+" "+(int)PayPlanLinkType.Adjustment+" "+adjustment.AdjNum+": debits 45, over 20, outside 15, on plan 0" },GetOvercharged(patient));
		}
		#endregion Overcharged Payment Plans (64, 65)

		#region Close Payment Plans (66, 67)
		///<summary>An old-style plan of 300.00, charged a week ago.</summary>
		private static PayPlan NewStaticPlan(Patient patient,double interest=0) {
			PayPlan payPlan=PayPlanT.CreatePayPlanNoCharges(patient.PatNum,300,DateTime.Today.AddDays(-7),patient.PatNum);
			PayPlanCharges.Insert(new PayPlanCharge { PayPlanNum=payPlan.PayPlanNum,PatNum=patient.PatNum,Guarantor=patient.PatNum,ChargeDate=DateTime.Today.AddDays(-7),Principal=300,Interest=interest,
				ChargeType=PayPlanChargeType.Debit,Note="",ProvNum=patient.PriProv });
			return payPlan;
		}

		///<summary>Paid to the cent, with a fraction of a cent in the interest: closed. One cent less paid: open.</summary>
		[TestMethod]
		public void AutoClose_ComparesToTheCent() {
			Patient patient=BPayDb.CreatePatient("Cents");
			PayPlan payPlanPaid=NewStaticPlan(patient,interest:1);
			DataCore.NonQ("UPDATE payplancharge SET Interest=1.004 WHERE PayPlanNum="+POut.Long(payPlanPaid.PayPlanNum));//PayPlanCharges.Insert stores cents
			AddSplit(patient,301,payPlanNum:payPlanPaid.PayPlanNum);
			PayPlan payPlanCentShort=NewStaticPlan(patient,interest:1);
			AddSplit(patient,300.99,payPlanNum:payPlanCentShort.PayPlanNum);
			PayPlans.AutoClose(canIncludeOldPaymentPlans:true);
			Assert.IsTrue(PayPlans.GetOne(payPlanPaid.PayPlanNum).IsClosed);
			Assert.IsFalse(PayPlans.GetOne(payPlanCentShort.PayPlanNum).IsClosed);
		}

		///<summary>A dynamic plan of 100.00 whose charge has a fraction of a cent of interest, paid to the cent.</summary>
		[TestMethod]
		public void AutoClose_ADynamicPlan_ComparesToTheCent() {
			Patient patient=BPayDb.CreatePatient("CentsDyn");
			Procedure procedure=BPayDb.CreateProcedure(patient,ProcStat.C,100);
			PayPlan payPlan=NewDynamicPlan(patient,new List<Procedure> { procedure });
			AddCharge(payPlan,patient,100,procedure.ProcNum);
			DataCore.NonQ("UPDATE payplancharge SET Interest=0.004 WHERE PayPlanNum="+POut.Long(payPlan.PayPlanNum));
			AddSplit(patient,100,procNum:procedure.ProcNum,payPlanNum:payPlan.PayPlanNum);
			PayPlans.AutoClose();
			Assert.IsTrue(PayPlans.GetOne(payPlan.PayPlanNum).IsClosed);
		}

		///<summary>The saved card that pays the plan every month: closed with the tool, the plan takes its recurring charge along, as when it is closed in its own window.</summary>
		[TestMethod]
		public void AutoClose_RemovesTheRecurringChargeOfTheSavedCard() {
			Patient patient=BPayDb.CreatePatient("Recurring");
			PayPlan payPlan=NewStaticPlan(patient);
			AddSplit(patient,300,payPlanNum:payPlan.PayPlanNum);
			CreditCard creditCard=CreditCardT.CreateCard(patient.PatNum,50,DateTime.Today.AddMonths(-2),payPlan.PayPlanNum);
			PayPlans.AutoClose(canIncludeOldPaymentPlans:true);
			Assert.IsTrue(PayPlans.GetOne(payPlan.PayPlanNum).IsClosed);
			CreditCard creditCardAfter=CreditCards.GetOne(creditCard.CreditCardNum);
			Assert.AreEqual("0 0",creditCardAfter.PayPlanNum+" "+creditCardAfter.ChargeAmt);
			Assert.IsTrue(creditCardAfter.DateStart.Year<1880);
			Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM securitylog WHERE PermType="+POut.Int((int)EnumPermType.CreditCardEdit)+" AND PatNum="+POut.Long(patient.PatNum)
				+" AND LogText LIKE 'Recurring charge of%'"));
		}
		#endregion Close Payment Plans (66, 67)
	}
}
