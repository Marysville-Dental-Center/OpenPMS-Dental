// What a dynamic payment plan takes off the account is exactly what it charges (docs/specs/api-ledger.md, section 9, numbers 96 to 98 and 100 to 104): in the aging of one family, of several and of all, in
// the Account, on statements, in the service date view and in the two reports of payment plans. Synthetic data on a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPAYTests {
	[TestClass]
	public class PlanCreditTests {
		private static int _counter;
		private int _payPlansVersionOld;
		private bool _isItemDateOld;
		private int _agingProcLifoOld;

		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			BPayDb.LogInWith(EnumPermType.PayPlanEdit,EnumPermType.PayPlanChargeEdit,EnumPermType.AccountModule,EnumPermType.Reports);
			_payPlansVersionOld=PrefC.GetInt(PrefName.PayPlansVersion);
			_isItemDateOld=PrefC.GetBool(PrefName.PayPlanItemDateShowProc);
			_agingProcLifoOld=PrefC.GetInt(PrefName.AgingProcLifo);
		}

		[TestCleanup]
		public void TestCleanup() {
			if(BPayDb.SkipReason==null) {
				Prefs.UpdateInt(PrefName.PayPlansVersion,_payPlansVersionOld);
				Prefs.UpdateBool(PrefName.PayPlanItemDateShowProc,_isItemDateOld);
				Prefs.UpdateInt(PrefName.AgingProcLifo,_agingProcLifoOld);
			}
		}

		private static void SetVersion(PayPlanVersions payPlanVersion) {
			Prefs.UpdateInt(PrefName.PayPlansVersion,(int)payPlanVersion);
		}

		///<summary>A family of two, the second being the patient, and the head of another family who pays 40.00 on the patient's item of 100.00 outside the plan.</summary>
		private sealed class TwoFamilies {
			public Patient Guarantor=null!;
			public Patient Patient=null!;
			public Patient Payer=null!;
			public PayPlan PayPlan=null!;
			///<summary>The item on the plan: one of the two.</summary>
			public Procedure? Procedure;
			public Adjustment? Adjustment;
		}

		private static TwoFamilies Create(bool isAdjustment,DateTime dateWork=default,double amtPayer=40,double amtPeriod=30) {
			TwoFamilies families=new TwoFamilies();
			families.Guarantor=BPayDb.CreatePatient("PlanHead"+(++_counter));
			families.Patient=BPayDb.CreatePatient("PlanChild",families.Guarantor.PatNum);
			families.Payer=BPayDb.CreatePatient("PlanPayer");
			List<Procedure> listProcedures=new List<Procedure>();
			List<Adjustment> listAdjustments=new List<Adjustment>();
			if(isAdjustment) {
				listAdjustments.Add(AdjustmentT.MakeAdjustment(families.Patient.PatNum,100,adjType:Defs.GetPositiveAdjTypes()[0].DefNum,provNum:families.Patient.PriProv));
				families.Adjustment=listAdjustments[0];
			}
			else {
				Procedure procedure=BPayDb.CreateProcedure(families.Patient,ProcStat.C,100);
				if(dateWork!=default) {
					DataCore.NonQ("UPDATE procedurelog SET ProcDate="+POut.Date(dateWork)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
				}
				listProcedures.Add(procedure);
				families.Procedure=procedure;
			}
			if(amtPayer!=0) {
				Pay(families,families.Payer,amtPayer);
			}
			//30.00 a month without interest; the first charge is today's.
			families.PayPlan=PayPlanT.CreateDynamicPaymentPlan(families.Patient.PatNum,families.Guarantor.PatNum,DateTime.Today,0,0,amtPeriod,listProcedures,listAdjustments,
				PayPlanFrequency.Monthly,runService:false);
			return families;
		}

		///<summary>A payment of today on the item, outside the plan or on it.</summary>
		private static void Pay(TwoFamilies families,Patient patient,double amount,long payPlanNum=0,long payPlanChargeNum=0,long adjNumToo=0) {
			PaymentT.MakePayment(patient.PatNum,amount,DateTime.Today,payPlanNum,families.Patient.PriProv,families.Procedure?.ProcNum??0,adjNum:families.Adjustment?.AdjNum??adjNumToo,
				payPlanChargeNum:payPlanChargeNum);
		}

		///<summary>The item was put on the plan ten days ago.</summary>
		private static void LinkedEarlier(TwoFamilies families) {
			DataCore.NonQ("UPDATE payplanlink SET SecDateTEntry=SecDateTEntry-INTERVAL 10 DAY WHERE PayPlanNum="+POut.Long(families.PayPlan.PayPlanNum));
		}

		private static double GetStored(Patient guarantor) {
			return Patients.GetPat(guarantor.PatNum).BalTotal;
		}

		///<summary>What the Account shows as the family's balance, all patients together, without aging again.</summary>
		private static double GetAccountTotal(TwoFamilies families) {
			Statement statement=new Statement { PatNum=families.Guarantor.PatNum,DateRangeFrom=DateTime.MinValue,DateRangeTo=DateTime.MaxValue,Intermingled=true,SinglePatient=false,
				StatementType=StmtType.NotSet };
			DataRow[] arrayDataRows=AccountModules.GetAccount(families.Guarantor.PatNum,statement,isComputeAging:false).Tables["account"]!.Select();
			return arrayDataRows.Sum(x => Convert.ToDouble(x["chargesDouble"],CultureInfo.InvariantCulture)-Convert.ToDouble(x["creditsDouble"],CultureInfo.InvariantCulture));
		}

		///<summary>The last balance of the service date view.</summary>
		private static double GetServiceDateTotal(long patNum,bool isFamily) {
			return (double)RpServiceDateView.GetRows(patNum,isFamily,new ServiceDateViewOptions()).Last().AcctBal;
		}

		///<summary>The family's stored balance after its own aging, after the aging of both families and after that of all.</summary>
		private static string AgeEveryWay(TwoFamilies families,DateTime dateAsOf=default) {
			dateAsOf=dateAsOf==default ? DateTime.Today : dateAsOf;
			List<string> listBalances=new List<string>();
			foreach(List<long> listGuarantorNums in new[] { new List<long> { families.Guarantor.PatNum },new List<long> { families.Guarantor.PatNum,families.Payer.PatNum },new List<long>() }) {
				DataCore.NonQ("UPDATE patient SET BalTotal=-1");
				Ledgers.ComputeAging(listGuarantorNums,dateAsOf);
				listBalances.Add(GetStored(families.Guarantor).ToString("0.00",CultureInfo.InvariantCulture));
			}
			return string.Join(" ",listBalances);
		}

		///<summary>100.00, of which another family paid 40.00: the plan takes over 60.00. The family owes the 40.00 that stand with the payer, and what the plan has charged by now (version 2).</summary>
		[DataTestMethod]
		[DataRow(PayPlanVersions.AgeCreditsAndDebits,false,70)]
		[DataRow(PayPlanVersions.AgeCreditsAndDebits,true,70)]
		[DataRow(PayPlanVersions.AgeCreditsOnly,false,40)]
		[DataRow(PayPlanVersions.AgeCreditsOnly,true,40)]
		public void AnotherFamilysPayment_CountsInEveryBalance(PayPlanVersions payPlanVersion,bool isAdjustment,double balance) {
			SetVersion(payPlanVersion);
			TwoFamilies families=Create(isAdjustment);
			Assert.AreEqual(60m,PayPlanProductionEntry.GetProductionForLinks(PayPlanLinks.GetListForPayplan(families.PayPlan.PayPlanNum)).Sum(x => x.AmountOriginal),"What the plan charges.");
			string expected=balance.ToString("0.00",CultureInfo.InvariantCulture);
			Assert.AreEqual(expected+" "+expected+" "+expected,AgeEveryWay(families),"Aged alone, with the payer's family, and with all.");
			Assert.AreEqual(balance,GetAccountTotal(families),0.001,"The Account.");
			Assert.AreEqual(balance,GetServiceDateTotal(families.Guarantor.PatNum,true),0.001,"The service date view of the family.");
			Assert.AreEqual(-40,GetStored(families.Payer),0.001,"The payer's family.");
		}

		///<summary>The service date view of the patient alone has the credit of the Account too: 60.00, not 100.00.</summary>
		[DataTestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void ServiceDateView_OfThePatient_HasTheSameCredit(bool isAdjustment) {
			SetVersion(PayPlanVersions.AgeCreditsOnly);
			TwoFamilies families=Create(isAdjustment);
			Assert.AreEqual(40,GetServiceDateTotal(families.Patient.PatNum,false),0.001);
		}

		///<summary>A payment that is attached to the plan itself is not taken off the credit: it pays the plan's charges. Must stay so.</summary>
		[TestMethod]
		public void PaymentOnThePlan_LeavesTheCredit() {
			SetVersion(PayPlanVersions.AgeCreditsOnly);
			TwoFamilies families=Create(false);
			DataCore.NonQ("UPDATE paysplit SET PayPlanNum="+POut.Long(families.PayPlan.PayPlanNum)+" WHERE PatNum="+POut.Long(families.Payer.PatNum));
			Assert.AreEqual("0.00 0.00 0.00",AgeEveryWay(families));
			Assert.AreEqual(0,GetAccountTotal(families),0.001);
		}

		///<summary>A plan that is gone from the database charges nothing, so what is left of its items takes nothing off the account. For a procedure this must stay so.</summary>
		[DataTestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void PlanThatIsGone_TakesNothingOff(bool isAdjustment) {
			SetVersion(PayPlanVersions.AgeCreditsOnly);
			TwoFamilies families=Create(isAdjustment);
			DataCore.NonQ("DELETE FROM payplancharge WHERE PayPlanNum="+POut.Long(families.PayPlan.PayPlanNum));
			DataCore.NonQ("DELETE FROM payplan WHERE PayPlanNum="+POut.Long(families.PayPlan.PayPlanNum));
			Assert.AreEqual("100.00 100.00 100.00",AgeEveryWay(families));
			Assert.AreEqual(100,GetAccountTotal(families),0.001);
			Assert.AreEqual(100,GetServiceDateTotal(families.Guarantor.PatNum,true),0.001);
			DataCore.NonQ("DELETE FROM payplanlink WHERE PayPlanNum="+POut.Long(families.PayPlan.PayPlanNum));
		}

		///<summary>Work completed with a date to come: the balance has its fee already, so it has the plan's credit too, however the family is aged. As of a day before it, neither counts.</summary>
		[TestMethod]
		public void WorkOfALaterDate_HasItsCredit_HoweverTheFamilyIsAged() {
			SetVersion(PayPlanVersions.AgeCreditsOnly);
			TwoFamilies families=Create(false,DateTime.Today.AddDays(5));
			Assert.AreEqual("40.00 40.00 40.00",AgeEveryWay(families));
			Assert.AreEqual(40,GetAccountTotal(families),0.001);
			foreach(List<long> listGuarantorNums in new[] { new List<long> { families.Guarantor.PatNum },new List<long>() }) {
				Dictionary<long,DataRow> dictDataRows=Ledgers.GetAgingGuarTransTable(DateTime.Today,listGuarantorNums,isHistoric:true);
				Assert.AreEqual(0,dictDataRows.TryGetValue(families.Guarantor.PatNum,out DataRow? dataRow) ? PIn.Double(dataRow["BalTotal"].ToString()) : 0,0.001,"As of today.");
			}
		}

		///<summary>A statement has the credit of 60.00 too.</summary>
		[TestMethod]
		public void Statement_ShowsTheSameCredit() {
			SetVersion(PayPlanVersions.AgeCreditsAndDebits);
			TwoFamilies families=Create(false);
			Statement statement=new Statement { PatNum=families.Guarantor.PatNum,DateRangeFrom=DateTime.Today.AddDays(-30),DateRangeTo=DateTime.Today,Intermingled=false,SinglePatient=false,
				StatementType=StmtType.NotSet,IsNew=true };
			Statements.Insert(statement);
			DataSet dataSet=AccountModules.GetAccount(families.Guarantor.PatNum,statement,isComputeAging:false);
			List<string> listCredits=dataSet.Tables.Cast<DataTable>().Where(x => x.TableName.StartsWith("account",StringComparison.Ordinal)).SelectMany(x => x.Select())
				.Where(x => x["PayPlanNum"].ToString()==families.PayPlan.PayPlanNum.ToString() && Convert.ToDouble(x["creditsDouble"],CultureInfo.InvariantCulture)!=0)
				.Select(x => x["credits"].ToString()!).ToList();
			CollectionAssert.AreEqual(new[] { 60m.ToString("n") },listCredits);
		}

		///<summary>What the plan charges for its item and what each place takes off the account for it.</summary>
		private static List<string> GetAmounts(TwoFamilies families) {
			string planNum=POut.Long(families.PayPlan.PayPlanNum);
			string patNums=POut.Long(families.Guarantor.PatNum)+","+POut.Long(families.Patient.PatNum);
			List<PayPlanLink> listPayPlanLinks=PayPlanLinks.GetListForPayplan(families.PayPlan.PayPlanNum);
			List<string> listAmounts=new List<string>();
			void Add(string name,double amount) {
				listAmounts.Add(name+" "+amount.ToString("0.00",CultureInfo.InvariantCulture));
			}
			Add("charges",(double)PayPlanProductionEntry.GetProductionForLinks(listPayPlanLinks).Sum(x => x.AmountOriginal));
			foreach(string patNumsAged in new[] { patNums,"" }) {
				Add("aging",-PIn.Double(DataCore.GetScalar("SELECT SUM(TranAmount) FROM ("+Ledgers.GetTransQueryString(DateTime.Today,patNumsAged)+") trans WHERE TranType='PayPlanLink' AND PriKey="
					+POut.Long(listPayPlanLinks.Single().PayPlanLinkNum))));
				Add("account",PIn.Double(DataCore.GetScalar("SELECT Fee FROM ("+AccountModules.GetDynamicPayPlanCreditsString(patNumsAged)+") credit WHERE PayPlanNum="+planNum)));
			}
			foreach(bool isFamily in new[] { true,false }) {
				Add("service date view",RpServiceDateView.GetCoreTable(isFamily ? families.Guarantor.PatNum : families.Patient.PatNum,isFamily).Select("Type='Dynamic PayPlan Credit'")
					.Sum(x => PIn.Double(x["Credit"].ToString())));
			}
			DataTable table=RpPayPlan.GetPayPlanTable(DateTime.Today,DateTime.Today,new List<long>(),new List<long>(),true,DisplayPayPlanType.Both,false,false,false,true).Tables["Clinic"]!;
			Add("report",PIn.Double(table.Select().Single(x => x["guarantor"].ToString()==families.Guarantor.GetNameLF())["princ"].ToString()));
			return listAmounts;
		}

		///<summary>One item of 100.00 on a plan, without an amount of its own, and something else that stands on it.</summary>
		[DataTestMethod]
		[DataRow("another family paid 40 on the procedure",60)]
		[DataRow("another family paid 40 on the adjustment",60)]
		[DataRow("10 paid on the procedure after it was put on the plan",90)]
		[DataRow("10 paid on the adjustment after it was put on the plan",100)]
		[DataRow("10 paid on the adjustment the same day",90)]
		[DataRow("40 paid on a charge of the plan, without the plan",100)]
		[DataRow("two payments, one of them names an adjustment too",80)]
		[DataRow("a discount of the procedure's provider and one of another",90)]
		[DataRow("an estimate typed over",65)]
		[DataRow("a capitation claim",80)]
		[DataRow("no units",100)]
		public void WhatThePlanTakesOff_IsWhatItCharges(string what,double amount) {
			SetVersion(PayPlanVersions.AgeCreditsAndDebits);
			TwoFamilies families=Create(what.Contains("on the adjustment"),amtPayer:0);
			switch(what) {
				case "another family paid 40 on the procedure":
				case "another family paid 40 on the adjustment":
					Pay(families,families.Payer,40);
					break;
				case "10 paid on the procedure after it was put on the plan":
				case "10 paid on the adjustment after it was put on the plan":
					LinkedEarlier(families);
					Pay(families,families.Patient,10);
					break;
				case "10 paid on the adjustment the same day":
					Pay(families,families.Patient,10);
					break;
				case "40 paid on a charge of the plan, without the plan":
					Pay(families,families.Patient,40,payPlanChargeNum:PayPlanCharges.GetForPayPlan(families.PayPlan.PayPlanNum)[0].PayPlanChargeNum);
					break;
				case "two payments, one of them names an adjustment too":
					Adjustment adjustment=AdjustmentT.MakeAdjustment(families.Patient.PatNum,10,adjType:Defs.GetPositiveAdjTypes()[0].DefNum,provNum:families.Patient.PriProv);
					Pay(families,families.Patient,10);
					Pay(families,families.Patient,10,adjNumToo:adjustment.AdjNum);
					break;
				case "a discount of the procedure's provider and one of another":
					long provNumOther=ProviderT.CreateProvider("PL"+_counter);
					Cache.Refresh(InvalidType.Providers);
					AdjustmentT.MakeAdjustment(families.Patient.PatNum,-10,procNum:families.Procedure!.ProcNum,provNum:families.Procedure.ProvNum);
					AdjustmentT.MakeAdjustment(families.Patient.PatNum,-7,procNum:families.Procedure.ProcNum,provNum:provNumOther);
					break;
				case "an estimate typed over":
					ClaimProcs.Insert(new ClaimProc { PatNum=families.Patient.PatNum,ProcNum=families.Procedure!.ProcNum,Status=ClaimProcStatus.NotReceived,InsPayEst=30,InsEstTotalOverride=50,
						WriteOffEst=5,WriteOffEstOverride=-1,ProcDate=DateTime.Today,DateCP=DateTime.Today });
					break;
				case "a capitation claim":
					ClaimProcs.Insert(new ClaimProc { PatNum=families.Patient.PatNum,ProcNum=families.Procedure!.ProcNum,Status=ClaimProcStatus.CapClaim,InsPayAmt=20,InsEstTotalOverride=-1,
						WriteOffEst=-1,WriteOffEstOverride=-1,ProcDate=DateTime.Today,DateCP=DateTime.Today });
					break;
				case "no units":
					DataCore.NonQ("UPDATE procedurelog SET UnitQty=0,BaseUnits=0 WHERE ProcNum="+POut.Long(families.Procedure!.ProcNum));
					break;
				default:
					Assert.Fail(what);
					break;
			}
			string expected=amount.ToString("0.00",CultureInfo.InvariantCulture);
			CollectionAssert.AreEqual(new[] { "charges","aging","account","aging","account","service date view","service date view","report" }.Select(x => x+" "+expected).ToList(),GetAmounts(families),
				string.Join(", ",GetAmounts(families)));
		}

		///<summary>100.00 of an adjustment goes on a plan, the plan is paid, and 10.00 more are paid on the adjustment itself later: they are in the patient's favor.</summary>
		[TestMethod]
		public void PaidTwice_IsInThePatientsFavor() {
			SetVersion(PayPlanVersions.AgeCreditsAndDebits);
			TwoFamilies families=Create(true,amtPayer:0,amtPeriod:100);
			LinkedEarlier(families);
			PayPlanCharge payPlanCharge=PayPlanCharges.GetForPayPlan(families.PayPlan.PayPlanNum).Single();
			Assert.AreEqual(100,payPlanCharge.Principal,0.001);
			Pay(families,families.Patient,100,families.PayPlan.PayPlanNum,payPlanCharge.PayPlanChargeNum);
			Pay(families,families.Patient,10);
			Assert.AreEqual("-10.00 -10.00 -10.00",AgeEveryWay(families));
			Assert.AreEqual(-10,GetAccountTotal(families),0.001);
			Assert.AreEqual(-10,GetServiceDateTotal(families.Guarantor.PatNum,true),0.001);
		}

		///<summary>Overcharged Payment Plans measures a plan by what it was to charge: a payment on the adjustment after it was put on the plan, and another provider's discount, don't make it
		///overcharged. A payment on the procedure does, which must stay so.</summary>
		[DataTestMethod]
		[DataRow(true,0)]
		[DataRow(false,0)]
		[DataRow(false,10)]
		public void OverchargedReport_MeasuresByThePlansOwnAmounts(bool isAdjustment,double overcharged) {
			SetVersion(PayPlanVersions.AgeCreditsAndDebits);
			TwoFamilies families=Create(isAdjustment,amtPayer:0,amtPeriod:100);
			LinkedEarlier(families);
			if(isAdjustment || overcharged!=0) {
				Pay(families,families.Patient,10);
			}
			else {
				long provNumOther=ProviderT.CreateProvider("PO"+_counter);
				Cache.Refresh(InvalidType.Providers);
				AdjustmentT.MakeAdjustment(families.Patient.PatNum,-7,procNum:families.Procedure!.ProcNum,provNum:provNumOther);
			}
			DataTable table=RpDPPOvercharged.GetDPPOvercharged(DateTime.Today.AddMonths(-1),DateTime.Today,new List<long>(),new List<long>(),families.Patient.PatNum);
			Assert.AreEqual(overcharged,table.Select().Sum(x => Convert.ToDouble(x["amtOvercharged"],CultureInfo.InvariantCulture)),0.001);
			//The warning in the plan's window and in the Account has the same answer.
			Assert.AreEqual(overcharged!=0,PayPlans.GetOverChargedPayPlans(new List<long> { families.PayPlan.PayPlanNum }).Count==1);
			//Fix in the window writes a charge back only for a plan that is overcharged.
			LedgerWindowRig.Run(() => {
				FormRpDPPOvercharged formRpDPPOvercharged=new FormRpDPPOvercharged();
				LedgerWindowRig.WithOpen(formRpDPPOvercharged,() => {
					LedgerWindowRig.Set(formRpDPPOvercharged,"_patNum",families.Patient.PatNum);
					LedgerWindowRig.Call(formRpDPPOvercharged,"FillGrid");
					Assert.AreEqual(overcharged!=0 ? 1 : 0,LedgerWindowRig.Get<GridOD>(formRpDPPOvercharged,"gridMain").ListGridRows.Count);
					LedgerWindowRig.Get<GridOD>(formRpDPPOvercharged,"gridMain").SetAll(true);
					LedgerWindowRig.Call(formRpDPPOvercharged,"butFix_Click");
				});
			},text => text.Contains("offsetting debits") ? DialogResult.Yes : text.Contains("Please select the overcharged items first.") ? DialogResult.OK : (DialogResult?)null);
			Assert.AreEqual(100-overcharged,PayPlanCharges.GetForPayPlan(families.PayPlan.PayPlanNum).Sum(x => x.Principal),0.001);
		}

		///<summary>A plan of planned work of 100.00 with a discount of 10.00 charges 90.00: 100.00 is too much.</summary>
		[TestMethod]
		public void Overcharged_PlannedWorkWithADiscount_IsMeasuredByThePlan() {
			SetVersion(PayPlanVersions.AgeCreditsAndDebits);
			Patient patient=BPayDb.CreatePatient("PlanTp"+(++_counter));
			Procedure procedure=BPayDb.CreateProcedure(patient,ProcStat.TP,100);
			DataCore.NonQ("UPDATE procedurelog SET Discount=10 WHERE ProcNum="+POut.Long(procedure.ProcNum));
			PayPlan payPlan=PayPlanT.CreateDynamicPaymentPlan(patient.PatNum,patient.PatNum,DateTime.Today,0,0,100,new List<Procedure> { procedure },new List<Adjustment>(),PayPlanFrequency.Monthly,
				runService:false);
			Assert.AreEqual(90,PayPlanCharges.GetForPayPlan(payPlan.PayPlanNum).Sum(x => x.Principal),0.001);
			Assert.AreEqual(0,PayPlans.GetOverChargedPayPlans(new List<long> { payPlan.PayPlanNum }).Count);
			//10.00 more than the plan's own amount.
			DataCore.NonQ("UPDATE payplancharge SET Principal=100 WHERE PayPlanNum="+POut.Long(payPlan.PayPlanNum));
			Assert.AreEqual(1,PayPlans.GetOverChargedPayPlans(new List<long> { payPlan.PayPlanNum }).Count);
			DataTable table=RpDPPOvercharged.GetDPPOvercharged(DateTime.Today.AddMonths(-1),DateTime.Today,new List<long>(),new List<long>(),patient.PatNum);
			Assert.AreEqual(10,Convert.ToDouble(table.Rows[0]["amtOvercharged"],CultureInfo.InvariantCulture),0.001);
		}

		///<summary>Planned work of 100.00 with a discount of 10.00 and a sales tax of 7 %, and other work of 200.00 for which the plan has 50.00: the Payment Plans report has the principal that the plan
		///charges, 147.00. It was 140.00. Once the work is done, its tax is an adjustment, and nothing is added.</summary>
		[DataTestMethod]
		[DataRow(ProcStat.TP,147)]
		[DataRow(ProcStat.C,150)]
		public void PaymentPlansReport_HasTheSalesTaxOfPlannedWork(ProcStat procStat,double principal) {
			SetVersion(PayPlanVersions.AgeCreditsAndDebits);
			string taxPercentOld=PrefC.GetString(PrefName.SalesTaxPercentage);
			bool isAutomaticOld=PrefC.GetBool(PrefName.SalesTaxDoAutomate);
			Patient patient=BPayDb.CreatePatient("PlanTax"+(++_counter));
			Procedure procedure=BPayDb.CreateProcedure(patient,procStat,100);
			Procedure procedureOwnAmount=BPayDb.CreateProcedure(patient,procStat,200);
			DataCore.NonQ("UPDATE procedurelog SET Discount=10 WHERE ProcNum="+POut.Long(procedure.ProcNum));
			bool isTaxedOld=ProcedureCodes.GetProcCode(procedure.CodeNum).IsTaxed;
			try {
				Prefs.UpdateDouble(PrefName.SalesTaxPercentage,7);
				Prefs.UpdateBool(PrefName.SalesTaxDoAutomate,true);
				DataCore.NonQ("UPDATE procedurecode SET IsTaxed=1 WHERE CodeNum="+POut.Long(procedure.CodeNum));
				Cache.Refresh(InvalidType.ProcCodes);
				PayPlan payPlan=PayPlanT.CreateDynamicPaymentPlan(patient.PatNum,patient.PatNum,DateTime.Today,0,0,30,new List<Procedure> { procedure,procedureOwnAmount },new List<Adjustment>(),
					PayPlanFrequency.Monthly,runService:false);
				DataCore.NonQ("UPDATE payplanlink SET AmountOverride=50 WHERE PayPlanNum="+POut.Long(payPlan.PayPlanNum)+" AND FKey="+POut.Long(procedureOwnAmount.ProcNum));
				Assert.AreEqual((decimal)principal,PayPlanProductionEntry.GetProductionForLinks(PayPlanLinks.GetListForPayplan(payPlan.PayPlanNum)).Sum(x => x.GetAmountAttached()),"What the plan charges.");
				DataTable table=RpPayPlan.GetPayPlanTable(DateTime.Today,DateTime.Today,new List<long>(),new List<long>(),true,DisplayPayPlanType.Both,false,false,false,true).Tables["Clinic"]!;
				DataRow row=table.Select().Single(x => x["guarantor"].ToString()==patient.GetNameLF());
				Assert.AreEqual(principal,PIn.Double(row["princ"].ToString()),0.001);
				Assert.AreEqual(principal,PIn.Double(row["balance"].ToString()),0.001);
			}
			finally {
				DataCore.NonQ("UPDATE procedurecode SET IsTaxed="+POut.Bool(isTaxedOld)+" WHERE CodeNum="+POut.Long(procedure.CodeNum));
				Cache.Refresh(InvalidType.ProcCodes);
				Prefs.UpdateString(PrefName.SalesTaxPercentage,taxPercentOld);
				Prefs.UpdateBool(PrefName.SalesTaxDoAutomate,isAutomaticOld);
			}
		}

		///<summary>A plan charged 110.00 for work of 100.00. It also has an adjustment that is gone from the database, with an amount of its own of 50.00: that hides nothing. Fix takes back the 10.00, and
		///nothing for what is gone.</summary>
		[DataTestMethod]
		[DataRow(0)]
		[DataRow(20)]
		public void OverchargedReport_AnItemThatIsGone_CountsForNothing(double amountChargedForGone) {
			SetVersion(PayPlanVersions.AgeCreditsAndDebits);
			TwoFamilies families=Create(false,amtPayer:0,amtPeriod:100);
			DataCore.NonQ("UPDATE payplancharge SET Principal=110 WHERE PayPlanNum="+POut.Long(families.PayPlan.PayPlanNum));
			Adjustment adjustment=AdjustmentT.MakeAdjustment(families.Patient.PatNum,70,adjType:Defs.GetPositiveAdjTypes()[0].DefNum,provNum:families.Patient.PriProv);
			PayPlanLinks.Insert(new PayPlanLink { PayPlanNum=families.PayPlan.PayPlanNum,LinkType=PayPlanLinkType.Adjustment,FKey=adjustment.AdjNum,AmountOverride=50 });
			if(amountChargedForGone!=0) {
				PayPlanCharges.Insert(PayPlanEdit.CreateDebitChargeDynamic(families.PayPlan,Patients.GetFamily(families.Patient.PatNum),families.Patient.PriProv,0,amountChargedForGone,0,DateTime.Today,"",
					adjustment.AdjNum,PayPlanLinkType.Adjustment));
			}
			DataTable GetReport() {
				return RpDPPOvercharged.GetDPPOvercharged(DateTime.Today.AddMonths(-1),DateTime.Today,new List<long>(),new List<long>(),families.Patient.PatNum);
			}
			Assert.AreEqual(0,GetReport().Rows.Count,"50.00 more may be charged.");
			DataCore.NonQ("DELETE FROM adjustment WHERE AdjNum="+POut.Long(adjustment.AdjNum));
			DataRow row=GetReport().Select().Single();
			Assert.AreEqual("procedure 10",(PIn.Long(row["FKey"].ToString())==families.Procedure!.ProcNum ? "procedure " : "gone ")+Convert.ToDouble(row["amtOvercharged"],CultureInfo.InvariantCulture)
				.ToString("0.##",CultureInfo.InvariantCulture));
			Assert.AreEqual(1,PayPlans.GetOverChargedPayPlans(new List<long> { families.PayPlan.PayPlanNum }).Count,"The warning.");
			DataTable table=RpPayPlan.GetPayPlanTable(DateTime.Today,DateTime.Today,new List<long>(),new List<long>(),true,DisplayPayPlanType.Both,false,false,false,true).Tables["Clinic"]!;
			Assert.AreEqual(100,PIn.Double(table.Select().Single(x => x["guarantor"].ToString()==families.Guarantor.GetNameLF())["princ"].ToString()),0.001,"The Payment Plans report.");
		}

		///<summary>One procedure on two plans, 60.00 charged by each: neither charges more than its 100.00.</summary>
		[TestMethod]
		public void OverchargedWarning_CountsEachPlansOwnCharges() {
			SetVersion(PayPlanVersions.AgeCreditsAndDebits);
			Patient patient=BPayDb.CreatePatient("PlanTwice"+(++_counter));
			Procedure procedure=BPayDb.CreateProcedure(patient,ProcStat.C,100);
			List<long> listPayPlanNums=Enumerable.Range(0,2).Select(x => PayPlanT.CreateDynamicPaymentPlan(patient.PatNum,patient.PatNum,DateTime.Today,0,0,60,new List<Procedure> { procedure },
				new List<Adjustment>(),PayPlanFrequency.Monthly,runService:false).PayPlanNum).ToList();
			Assert.AreEqual(0,PayPlans.GetOverChargedPayPlans(listPayPlanNums).Count);
		}

		///<summary>A fee of 100.00 with no units (damaged data): the Account shows 100.00, so every balance has it, with a plan that has charged it all and without one.</summary>
		[DataTestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void WithoutUnits_TheFeeCountsAsOneUnit(bool isOnPlan) {
			SetVersion(PayPlanVersions.AgeCreditsAndDebits);
			TwoFamilies families=Create(false,amtPayer:0,amtPeriod:100);
			DataCore.NonQ("UPDATE procedurelog SET UnitQty=0,BaseUnits=0 WHERE ProcNum="+POut.Long(families.Procedure!.ProcNum));
			if(!isOnPlan) {
				foreach(string table in new[] { "payplan","payplanlink","payplancharge" }) {
					DataCore.NonQ("DELETE FROM "+table+" WHERE PayPlanNum="+POut.Long(families.PayPlan.PayPlanNum));
				}
			}
			foreach(YN aging in new[] { YN.No,YN.Yes }) {//by date, and by procedure
				Prefs.UpdateInt(PrefName.AgingProcLifo,(int)aging);
				Assert.AreEqual("100.00 100.00 100.00",AgeEveryWay(families),aging.ToString());
			}
			Assert.AreEqual(100,GetAccountTotal(families),0.001);
			Assert.AreEqual(100,GetServiceDateTotal(families.Guarantor.PatNum,true),0.001);
			AgingOptions agingOptions=new AgingOptions { DateAsOf=DateTime.Today,AgingInc=Enum.GetValues<AgingOptions.AgingInclude>().Aggregate((x,y) => x|y),
				WriteoffOptions=PPOWriteoffDateCalc.InsPayDate,FamGroup=AgingOptions.FamilyGrouping.Family,AgeAccount=AgeOfAccount.Any,
				NegativeBalOptions=AgingOptions.NegativeBalAgingOptions.Include,ListProvs=new List<Provider>(),ListClins=new List<Clinic>(),ListBillTypes=new List<Def>() };
			Assert.AreEqual(100,RpCustomAging.GetAgingList(agingOptions).Single(x => x.Pat.PatNum==families.Guarantor.PatNum).BalTotal,0.001);
		}

		///<summary>Nearly every payment split has AdjNum 0. The sum of the splits on an adjustment uses the index all the same, and never reads the whole table for each adjustment.</summary>
		[TestMethod]
		public void SplitsOfAnAdjustment_AreLookedUp() {
			SetVersion(PayPlanVersions.AgeCreditsAndDebits);
			TwoFamilies families=Create(true);
			DataCore.NonQ("INSERT INTO paysplit (PatNum,SplitAmt,DatePay) SELECT "+POut.Long(families.Payer.PatNum)+",0,CURDATE() FROM seq_1_to_500");
			DataCore.NonQ("ANALYZE TABLE paysplit");
			foreach(string query in new[] { PayPlanProductionEntry.GetAmountsQuery(),PayPlanProductionEntry.GetAmountsQuery(patNumsOfItems:POut.Long(families.Patient.PatNum)) })
			{
				DataTable table=DataCore.GetTable("EXPLAIN "+query);
				List<string> listSplits=table.Select("table='paysplit'").Select(x => x["type"]+" "+x["key"]).ToList();
				Assert.AreEqual(2,listSplits.Count);
				Assert.AreEqual("ref AdjNum",listSplits.Single(x => x.EndsWith("AdjNum")));
			}
			DataCore.NonQ("DELETE FROM paysplit WHERE SplitAmt=0 AND PatNum="+POut.Long(families.Payer.PatNum));
		}

		///<summary>Edit Procedure and the other windows refuse a quantity of 0, so such a row can only come from outside or from an old version. Must stay so.</summary>
		[TestMethod]
		public void AQuantityOfZero_IsRefused() {
			string message="";
			Assert.IsFalse(Procedures.IsQuantityValid(0,x => message=x));
			StringAssert.Contains(message,"Qty not valid");
			Assert.IsTrue(Procedures.IsQuantityValid(1));
		}

		///<summary>Receivables Breakdown: every credit of a day, no planned work, the plan's own amounts and a fee without units as one unit. Its balance is the one of the aging.</summary>
		[TestMethod]
		public void ReceivablesBreakdown_AgreesWithTheAging() {
			SetVersion(PayPlanVersions.AgeCreditsAndDebits);
			long provNum=ProviderT.CreateProvider("PlanRecv"+(++_counter));
			long provNumOther=ProviderT.CreateProvider("PlanRecv"+(++_counter));
			Patient patient=BPayDb.CreatePatient("PlanRecv"+(++_counter));
			Patient patientPayer=BPayDb.CreatePatient("PlanRecvPayer"+(++_counter));
			DateTime date=DateTime.Today.AddDays(-3);
			Procedure NewOnPlan(ProcStat procStat,double fee,long provNumProc,double amountOverride=0) {
				Procedure procedure=ProcedureT.CreateProcedure(patient,"D0220",procStat,"",fee,date,provNum:provNumProc);
				PayPlan payPlan=PayPlanT.CreateDynamicPaymentPlan(patient.PatNum,patient.PatNum,DateTime.Today.AddMonths(1),0,0,10,new List<Procedure> { procedure },new List<Adjustment>(),
					PayPlanFrequency.Monthly,runService:false);
				DataCore.NonQ("DELETE FROM payplancharge WHERE PayPlanNum="+POut.Long(payPlan.PayPlanNum));//nothing is due yet
				DataCore.NonQ("UPDATE payplanlink SET AmountOverride="+POut.Double(amountOverride)+" WHERE PayPlanNum="+POut.Long(payPlan.PayPlanNum));
				return procedure;
			}
			Procedure procedurePaid=NewOnPlan(ProcStat.C,100,provNum);
			PaymentT.MakePayment(patientPayer.PatNum,40,payDate:date,procNum:procedurePaid.ProcNum,provNum:provNum);//another family's
			Procedure procedureNoUnits=NewOnPlan(ProcStat.C,100,provNum);
			DataCore.NonQ("UPDATE procedurelog SET UnitQty=0,BaseUnits=0 WHERE ProcNum="+POut.Long(procedureNoUnits.ProcNum));
			NewOnPlan(ProcStat.C,80,provNum,50);
			NewOnPlan(ProcStat.TP,70,provNum);
			NewOnPlan(ProcStat.C,30,provNumOther);
			double Sum(string tableName,params long[] arrayProvNums) {
				string from=POut.Date(date,false);
				string to=POut.Date(DateTime.Today.AddDays(1),false);
				return RpReceivablesBreakdown.GetRecvBreakdownTable(DateTime.Today,arrayProvNums.ToList(),false,true,from,to,from,tableName).Select()
					.Sum(x => Convert.ToDouble(x["Amt"],CultureInfo.InvariantCulture));
			}
			Assert.AreEqual(210,Sum("TablePayPlanCreditDynamic",provNum),0.001);//60, 100 and 50
			Assert.AreEqual(240,Sum("TablePayPlanCreditDynamic",provNum,provNumOther),0.001);
			Assert.AreEqual(280,Sum("TableProduction",provNum),0.001);
			Assert.AreEqual(70,Sum("TableCharge",provNum),0.001);
			//The patient has no payment of their own, so production less credits is the whole balance.
			Ledgers.ComputeAging(patient.PatNum,DateTime.Today);
			Assert.AreEqual(Patients.GetPat(patient.PatNum).BalTotal,Sum("TableCharge",provNum,provNumOther),0.001);
		}

		///<summary>The service date view of both families against their aging, and of each patient alone against the sum of the family.</summary>
		private static void AssertViewIsTheAging(double balance,double balancePayer,TwoFamilies families,string text) {
			Assert.AreEqual(string.Join(" ",Enumerable.Repeat(balance.ToString("0.00",CultureInfo.InvariantCulture),3)),AgeEveryWay(families),text);
			Assert.AreEqual(balancePayer,GetStored(families.Payer),0.001,text+": the other family's aging.");
			Assert.AreEqual(balance,GetServiceDateTotal(families.Guarantor.PatNum,true),0.001,text+": the family's view.");
			Assert.AreEqual(balancePayer,GetServiceDateTotalOrZero(families.Payer.PatNum,true),0.001,text+": the other family's view.");
			Assert.AreEqual(balance,GetServiceDateTotalOrZero(families.Guarantor.PatNum,false)+GetServiceDateTotalOrZero(families.Patient.PatNum,false),0.001,text+": the patients' views.");
		}

		private static double GetServiceDateTotalOrZero(long patNum,bool isFamily) {
			return (double)(RpServiceDateView.GetRows(patNum,isFamily,new ServiceDateViewOptions()).LastOrDefault()?.AcctBal??0);
		}

		private static int CountCredits(long patNum,bool isFamily) {
			return RpServiceDateView.GetCoreTable(patNum,isFamily).Select("Type='Dynamic PayPlan Credit'").Length;
		}

		///<summary>A child's work of 100.00 on a plan that somebody of another family answers for; 30.00 is due. The credit is the child's, the charge is the other's, who gets no credit.</summary>
		[DataTestMethod]
		[DataRow(PayPlanVersions.AgeCreditsAndDebits,false,30)]
		[DataRow(PayPlanVersions.AgeCreditsOnly,false,0)]
		[DataRow(PayPlanVersions.AgeCreditsAndDebits,true,30)]
		[DataRow(PayPlanVersions.AgeCreditsOnly,true,0)]
		public void ServiceDateView_PlanGuarantorOfAnotherFamily(PayPlanVersions version,bool isAdjustment,double balancePayer) {
			SetVersion(version);
			TwoFamilies families=Create(isAdjustment,amtPayer:0);
			DataCore.NonQ("UPDATE payplan SET Guarantor="+POut.Long(families.Payer.PatNum)+" WHERE PayPlanNum="+POut.Long(families.PayPlan.PayPlanNum));
			DataCore.NonQ("UPDATE payplancharge SET Guarantor="+POut.Long(families.Payer.PatNum)+" WHERE PayPlanNum="+POut.Long(families.PayPlan.PayPlanNum));
			AssertViewIsTheAging(0,balancePayer,families,version.ToString());
			Assert.AreEqual(1,CountCredits(families.Guarantor.PatNum,true));
			Assert.AreEqual(1,CountCredits(families.Patient.PatNum,false));
			Assert.AreEqual(0,CountCredits(families.Payer.PatNum,true));
		}

		///<summary>The charges less the credits that the Account shows: of the family, of the patient alone, and on a statement of the family by patient.</summary>
		private static string GetAccountEveryWay(long patNum) {
			double Sum(bool isIntermingled,bool isSinglePatient,long statementNum) {
				Statement statement=new Statement { StatementNum=statementNum,PatNum=patNum,DateRangeFrom=DateTime.MinValue,DateRangeTo=DateTime.Today,Intermingled=isIntermingled,SinglePatient=isSinglePatient,
					StatementType=StmtType.NotSet };
				return AccountModules.GetAccount(patNum,statement,isComputeAging:false).Tables.Cast<DataTable>().Where(x => x.TableName.StartsWith("account",StringComparison.Ordinal))
					.SelectMany(x => x.Select()).Sum(x => Convert.ToDouble(x["chargesDouble"],CultureInfo.InvariantCulture)-Convert.ToDouble(x["creditsDouble"],CultureInfo.InvariantCulture));
			}
			long statementNumNew=Statements.Insert(new Statement { PatNum=patNum,DateSent=DateTime.Today,DateRangeFrom=DateTime.MinValue,DateRangeTo=DateTime.Today,StatementType=StmtType.NotSet });
			return string.Join(" ",new[] { Sum(true,false,0),Sum(false,true,0),Sum(false,false,statementNumNew),Sum(true,false,statementNumNew) }.Select(x => x.ToString("0.00",CultureInfo.InvariantCulture)));
		}

		///<summary>A child's work of 100.00 on a plan that somebody of another family answers for; 30.00 is due. The Account and the statement of each family are its aging: the credit is where the work is.
		///The other's family had the credit too, so it was at -70.00.</summary>
		[DataTestMethod]
		[DataRow(PayPlanVersions.AgeCreditsAndDebits,false,"30.00")]
		[DataRow(PayPlanVersions.AgeCreditsOnly,false,"0.00")]
		[DataRow(PayPlanVersions.AgeCreditsAndDebits,true,"30.00")]
		[DataRow(PayPlanVersions.AgeCreditsOnly,true,"0.00")]
		public void Account_PlanGuarantorOfAnotherFamily_HasNoCredit(PayPlanVersions version,bool isAdjustment,string balancePayer) {
			SetVersion(version);
			TwoFamilies families=Create(isAdjustment,amtPayer:0);
			DataCore.NonQ("UPDATE payplan SET Guarantor="+POut.Long(families.Payer.PatNum)+" WHERE PayPlanNum="+POut.Long(families.PayPlan.PayPlanNum));
			DataCore.NonQ("UPDATE payplancharge SET Guarantor="+POut.Long(families.Payer.PatNum)+" WHERE PayPlanNum="+POut.Long(families.PayPlan.PayPlanNum));
			string aging=AgeEveryWay(families)+", other family "+GetStored(families.Payer).ToString("0.00",CultureInfo.InvariantCulture);
			string actual="aging "+aging+"; account "+GetAccountEveryWay(families.Guarantor.PatNum)+", other family "+GetAccountEveryWay(families.Payer.PatNum);
			Assert.AreEqual("aging 0.00 0.00 0.00, other family "+balancePayer+"; account 0.00 0.00 0.00 0.00, other family "+string.Join(" ",Enumerable.Repeat(balancePayer,4)),actual);
		}

		///<summary>Planned work of 100.00 with a discount of 10.00 on a plan charges 97.00 with its tax of 7.00. When it is completed, the discount and the tax become adjustments. A plan counts those of the
		///work's own provider: the tax is of the provider that the settings name for it, so it stays on the plan only when that is who did the work. Otherwise it is on the account beside the plan.</summary>
		[DataTestMethod]
		[DataRow(false,90)]
		[DataRow(true,97)]
		public void PaymentPlansReport_WorkCompleted_HasTheTaxOfTheWorksProviderOnly(bool isTaxOfWorksProvider,double principal) {
			SetVersion(PayPlanVersions.AgeCreditsAndDebits);
			string taxPercentOld=PrefC.GetString(PrefName.SalesTaxPercentage);
			bool isAutomaticOld=PrefC.GetBool(PrefName.SalesTaxDoAutomate);
			long provNumTaxOld=PrefC.GetLong(PrefName.SalesTaxDefaultProvider);
			Patient patient=BPayDb.CreatePatient("TaxDone"+(++_counter));
			Procedure procedure=BPayDb.CreateProcedure(patient,ProcStat.TP,100);
			long provNumOther=ProviderT.CreateProvider("TaxDone"+_counter);
			DataCore.NonQ("UPDATE procedurelog SET Discount=10 WHERE ProcNum="+POut.Long(procedure.ProcNum));
			bool isTaxedOld=ProcedureCodes.GetProcCode(procedure.CodeNum).IsTaxed;
			try {
				Prefs.UpdateDouble(PrefName.SalesTaxPercentage,7);
				Prefs.UpdateBool(PrefName.SalesTaxDoAutomate,true);
				Prefs.UpdateLong(PrefName.SalesTaxDefaultProvider,isTaxOfWorksProvider ? procedure.ProvNum : provNumOther);
				DataCore.NonQ("UPDATE procedurecode SET IsTaxed=1 WHERE CodeNum="+POut.Long(procedure.CodeNum));
				Cache.Refresh(InvalidType.ProcCodes);
				PayPlanT.CreateDynamicPaymentPlan(patient.PatNum,patient.PatNum,DateTime.Today,0,0,30,new List<Procedure> { procedure },new List<Adjustment>(),PayPlanFrequency.Monthly,runService:false);
				double GetPrincipal() {
					DataTable table=RpPayPlan.GetPayPlanTable(DateTime.Today,DateTime.Today,new List<long>(),new List<long>(),true,DisplayPayPlanType.Both,false,false,false,true).Tables["Clinic"]!;
					return PIn.Double(table.Select().Single(x => x["guarantor"].ToString()==patient.GetNameLF())["princ"].ToString());
				}
				Assert.AreEqual(97,GetPrincipal(),0.001,"Planned.");
				Procedure procedureOld=Procedures.GetOneProc(procedure.ProcNum,false);
				Procedure procedureDone=procedureOld.Copy();
				procedureDone.ProcStatus=ProcStat.C;
				Procedures.Update(procedureDone,procedureOld);
				Procedures.AfterProcsSetComplete(new List<Procedure> { procedureDone });
				Assert.AreEqual("-10 7",string.Join(" ",Adjustments.GetForProcs(new List<long> { procedure.ProcNum }).Select(x => x.AdjAmt).OrderBy(x => x)));
				Assert.AreEqual(principal,GetPrincipal(),0.001,"Completed.");
				Ledgers.ComputeAging(patient.PatNum,DateTime.Today);
				Assert.AreEqual(30+97-principal,Patients.GetPat(patient.PatNum).BalTotal,0.001,"The charge of 30.00 that is due, and what the account has beside the plan.");
			}
			finally {
				DataCore.NonQ("UPDATE procedurecode SET IsTaxed="+POut.Bool(isTaxedOld)+" WHERE CodeNum="+POut.Long(procedure.CodeNum));
				Cache.Refresh(InvalidType.ProcCodes);
				Prefs.UpdateString(PrefName.SalesTaxPercentage,taxPercentOld);
				Prefs.UpdateBool(PrefName.SalesTaxDoAutomate,isAutomaticOld);
				Prefs.UpdateLong(PrefName.SalesTaxDefaultProvider,provNumTaxOld);
			}
		}

		#region A plan with stored credits
		///<summary>The child's work of 100.00 on a plan that is not dynamic and that somebody of the other family answers for; 30.00 is due. isCreditOfPayer: the credit names that person as the charges do; the
		///program writes the plan's patient there, other programs and old databases may not.</summary>
		private static TwoFamilies CreateStored(bool isCreditOfPayer) {
			TwoFamilies families=CreateWithoutPlan();
			families.PayPlan=PayPlanT.CreatePayPlanWithCredits(families.Patient.PatNum,30,DateTime.Today,provNum:families.Patient.PriProv,listProcs:new List<Procedure> { families.Procedure! },guarantorNum:families.Payer.PatNum);
			string where=" WHERE PayPlanNum="+POut.Long(families.PayPlan.PayPlanNum);
			Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM payplancharge"+where+" AND ChargeType=0 AND ChargeDate<=CURDATE() AND Principal=30 AND Guarantor="+POut.Long(families.Payer.PatNum)),"The charge due.");
			Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM payplancharge"+where+" AND ChargeType=1 AND Principal=100 AND Guarantor=PatNum"),"The credit.");
			if(isCreditOfPayer) {
				DataCore.NonQ("UPDATE payplancharge SET Guarantor="+POut.Long(families.Payer.PatNum)+where);
			}
			return families;
		}

		private static double GetAgingReportTotal(long patNum) {
			AgingOptions agingOptions=new AgingOptions { DateAsOf=DateTime.Today,AgingInc=Enum.GetValues<AgingOptions.AgingInclude>().Aggregate((x,y) => x|y),
				WriteoffOptions=PPOWriteoffDateCalc.InsPayDate,FamGroup=AgingOptions.FamilyGrouping.Family,AgeAccount=AgeOfAccount.Any,
				NegativeBalOptions=AgingOptions.NegativeBalAgingOptions.Include,ListProvs=new List<Provider>(),ListClins=new List<Clinic>(),ListBillTypes=new List<Def>() };
			return RpCustomAging.GetAgingList(agingOptions).SingleOrDefault(x => x.Pat.PatNum==patNum)?.BalTotal??0;
		}

		///<summary>As with a dynamic plan: the credit is the child's, the charge the other's. In the aging, the aging report, the service date view, the Account and on statements.</summary>
		[DataTestMethod]
		[DataRow(PayPlanVersions.AgeCreditsAndDebits,false,"30.00")]
		[DataRow(PayPlanVersions.AgeCreditsAndDebits,true,"30.00")]
		[DataRow(PayPlanVersions.AgeCreditsOnly,false,"0.00")]
		[DataRow(PayPlanVersions.AgeCreditsOnly,true,"0.00")]
		public void StoredCredits_PlanGuarantorOfAnotherFamily_HasNone(PayPlanVersions version,bool isCreditOfPayer,string balancePayer) {
			SetVersion(version);
			TwoFamilies families=CreateStored(isCreditOfPayer);
			string Text(double amount) => amount.ToString("0.00",CultureInfo.InvariantCulture);
			string aging=AgeEveryWay(families)+", other "+Text(GetStored(families.Payer));
			string actual="aging "+aging+"; view "+Text(GetServiceDateTotal(families.Guarantor.PatNum,true))+", other "+Text(GetServiceDateTotalOrZero(families.Payer.PatNum,true))
				+(version==PayPlanVersions.AgeCreditsAndDebits ? "; report "+Text(GetAgingReportTotal(families.Guarantor.PatNum))+", other "+Text(GetAgingReportTotal(families.Payer.PatNum)) : "")
				+"; account "+GetAccountEveryWay(families.Guarantor.PatNum)+", child "+GetAccountEveryWay(families.Patient.PatNum)+", other "+GetAccountEveryWay(families.Payer.PatNum);
			Assert.AreEqual("aging 0.00 0.00 0.00, other "+balancePayer+"; view 0.00, other "+balancePayer+(version==PayPlanVersions.AgeCreditsAndDebits ? "; report 0.00, other "+balancePayer : "")
				+"; account 0.00 0.00 0.00 0.00, child 0.00 0.00 0.00 0.00, other "+string.Join(" ",Enumerable.Repeat(balancePayer,4)),actual);
		}
		#endregion A plan with stored credits

		///<summary>The other family is of the same super family. On its statement each family has a part, and each part is its aging: a charge and a credit of the plan stand once.</summary>
		[DataTestMethod]
		[DataRow(PayPlanVersions.AgeCreditsAndDebits,false,true,"0.00 30.00",2)]
		[DataRow(PayPlanVersions.AgeCreditsAndDebits,true,true,"0.00 30.00",2)]
		[DataRow(PayPlanVersions.AgeCreditsOnly,false,true,"0.00 0.00",1)]
		[DataRow(PayPlanVersions.AgeCreditsOnly,true,true,"0.00 0.00",1)]
		[DataRow(PayPlanVersions.AgeCreditsAndDebits,false,false,"0.00 0.00",1)]//without billing for the super family the other family has no part
		public void SuperFamilyStatement_PlanOfTwoFamilies_StandsOnce(PayPlanVersions version,bool isDynamic,bool isPayerBilled,string balances,int countRows) {
			SetVersion(version);
			TwoFamilies families=isDynamic ? Create(false,amtPayer:0) : CreateStored(true);
			if(isDynamic) {
				DataCore.NonQ("UPDATE payplan SET Guarantor="+POut.Long(families.Payer.PatNum)+" WHERE PayPlanNum="+POut.Long(families.PayPlan.PayPlanNum));
				DataCore.NonQ("UPDATE payplancharge SET Guarantor="+POut.Long(families.Payer.PatNum)+" WHERE PayPlanNum="+POut.Long(families.PayPlan.PayPlanNum));
			}
			DataCore.NonQ("UPDATE patient SET SuperFamily="+POut.Long(families.Guarantor.PatNum)+",HasSuperBilling=(PatNum="+POut.Long(families.Guarantor.PatNum)+" OR "+POut.Bool(isPayerBilled)
				+") WHERE PatNum IN ("+string.Join(",",new[] { families.Guarantor,families.Patient,families.Payer }.Select(x => POut.Long(x.PatNum)))+")");
			AgeEveryWay(families);
			Statement statement=new Statement { PatNum=families.Guarantor.PatNum,SuperFamily=families.Guarantor.PatNum,DateRangeFrom=DateTime.MinValue,DateRangeTo=DateTime.Today,StatementType=StmtType.NotSet };
			DataTable table=AccountModules.GetSuperFamAccount(statement,isComputeAging:false).Tables["account"]!;
			double Sum(Patient patient) => table.Select("PatNum='"+POut.Long(patient.PatNum)+"'")
				.Sum(x => Convert.ToDouble(x["chargesDouble"],CultureInfo.InvariantCulture)-Convert.ToDouble(x["creditsDouble"],CultureInfo.InvariantCulture));
			Assert.AreEqual(balances,Sum(families.Guarantor).ToString("0.00",CultureInfo.InvariantCulture)+" "+Sum(families.Payer).ToString("0.00",CultureInfo.InvariantCulture));
			if(isPayerBilled) {
				Assert.AreEqual(balances,GetStored(families.Guarantor).ToString("0.00",CultureInfo.InvariantCulture)+" "+GetStored(families.Payer).ToString("0.00",CultureInfo.InvariantCulture),"The aging.");
			}
			Assert.AreEqual(countRows,table.Select("PayPlanNum='"+POut.Long(families.PayPlan.PayPlanNum)+"'").Length,"Rows of the plan.");
		}

		///<summary>An invoice for a super family is made of its head's account alone, and has the charges of every family on it.</summary>
		[TestMethod]
		public void SuperFamilyInvoice_HasTheChargesOfEveryFamily_Once() {
			SetVersion(PayPlanVersions.AgeCreditsAndDebits);
			TwoFamilies families=CreateStored(false);
			DataCore.NonQ("UPDATE patient SET SuperFamily="+POut.Long(families.Guarantor.PatNum)+",HasSuperBilling=1 WHERE PatNum IN ("
				+string.Join(",",new[] { families.Guarantor,families.Patient,families.Payer }.Select(x => POut.Long(x.PatNum)))+")");
			Statement statement=new Statement { PatNum=families.Guarantor.PatNum,SuperFamily=families.Guarantor.PatNum,DateSent=DateTime.Today,DateRangeFrom=DateTime.MinValue,DateRangeTo=DateTime.Today,
				StatementType=StmtType.NotSet,IsInvoice=true };
			statement.StatementNum=Statements.Insert(statement);
			DataCore.NonQ("UPDATE payplancharge SET StatementNum="+POut.Long(statement.StatementNum)+" WHERE ChargeType=0 AND ChargeDate<=CURDATE() AND PayPlanNum="+POut.Long(families.PayPlan.PayPlanNum));
			DataRow[] arrayDataRows=AccountModules.GetSuperFamAccount(statement,isComputeAging:false).Tables["account"]!.Select("PayPlanChargeNum<>'0'");
			Assert.AreEqual("30.00",string.Join(" ",arrayDataRows.Select(x => Convert.ToDouble(x["chargesDouble"],CultureInfo.InvariantCulture).ToString("0.00",CultureInfo.InvariantCulture))));
		}

		///<summary>A plan of the child with 100.00 of the child's work and 50.00 of the guarantor's: in the Account each has the credit of their own work, also when the plan itself, patient and guarantor, is another family's.</summary>
		[DataTestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void Account_PlanOfTwoMembers_IsDividedByTheWork(bool isOfAnotherFamily) {
			SetVersion(PayPlanVersions.AgeCreditsOnly);
			TwoFamilies families=Create(false,amtPayer:0);
			Procedure procedure=BPayDb.CreateProcedure(families.Guarantor,ProcStat.C,50);
			PayPlanLinks.Insert(new PayPlanLink { PayPlanNum=families.PayPlan.PayPlanNum,LinkType=PayPlanLinkType.Procedure,FKey=procedure.ProcNum });
			if(isOfAnotherFamily) {
				DataCore.NonQ("UPDATE payplan SET Guarantor="+POut.Long(families.Payer.PatNum)+",PatNum="+POut.Long(families.Payer.PatNum)+" WHERE PayPlanNum="+POut.Long(families.PayPlan.PayPlanNum));
				DataCore.NonQ("UPDATE payplancharge SET Guarantor="+POut.Long(families.Payer.PatNum)+",PatNum="+POut.Long(families.Payer.PatNum)+" WHERE PayPlanNum="+POut.Long(families.PayPlan.PayPlanNum));
			}
			Assert.AreEqual("0.00 0.00 0.00",AgeEveryWay(families));
			Assert.AreEqual("0.00 0.00 0.00 0.00",GetAccountEveryWay(families.Patient.PatNum),"The child.");
			Assert.AreEqual("0.00 0.00 0.00 0.00",GetAccountEveryWay(families.Guarantor.PatNum),"The guarantor.");
			Assert.AreEqual("0.00 0.00 0.00 0.00",GetAccountEveryWay(families.Payer.PatNum),"The other family.");
		}

		///<summary>A plan of the child with 100.00 of the child's work and 50.00 of the guarantor's: each has the credit of their own work.</summary>
		[DataTestMethod]
		[DataRow(PayPlanVersions.AgeCreditsAndDebits,30)]
		[DataRow(PayPlanVersions.AgeCreditsOnly,0)]
		public void ServiceDateView_PlanOfTwoMembers_IsDividedByTheWork(PayPlanVersions version,double balance) {
			SetVersion(version);
			TwoFamilies families=Create(false,amtPayer:0);
			Procedure procedure=BPayDb.CreateProcedure(families.Guarantor,ProcStat.C,50);
			PayPlanLinks.Insert(new PayPlanLink { PayPlanNum=families.PayPlan.PayPlanNum,LinkType=PayPlanLinkType.Procedure,FKey=procedure.ProcNum });
			AssertViewIsTheAging(balance,0,families,version.ToString());
			DataTable table=RpServiceDateView.GetCoreTable(families.Guarantor.PatNum,true);
			Assert.AreEqual(100,table.Select("Type='Dynamic PayPlan Credit' AND PatNum="+families.Patient.PatNum).Sum(x => PIn.Double(x["Credit"].ToString())),0.001);
			Assert.AreEqual(50,table.Select("Type='Dynamic PayPlan Credit' AND PatNum="+families.Guarantor.PatNum).Sum(x => PIn.Double(x["Credit"].ToString())),0.001);
			Assert.AreEqual(1,CountCredits(families.Guarantor.PatNum,false));
		}

		///<summary>Work of 100.00 without a plan. A capitation claim paid 20.00 and wrote off 15.00: 65.00 are left, in the aging, in the service date view (an actual write-off, not an estimate) and in what
		///Unearned Income can use money for.</summary>
		[DataTestMethod]
		[DataRow(PayPlanVersions.AgeCreditsAndDebits)]
		[DataRow(PayPlanVersions.AgeCreditsOnly)]
		public void CapitationClaim_TheWriteOffIsTakenOff(PayPlanVersions version) {
			SetVersion(version);
			TwoFamilies families=CreateWithoutPlan();
			ClaimProcs.Insert(new ClaimProc { PatNum=families.Patient.PatNum,ProcNum=families.Procedure!.ProcNum,Status=ClaimProcStatus.CapClaim,InsPayAmt=20,WriteOff=15,ProcDate=DateTime.Today,DateCP=DateTime.Today,
				InsEstTotalOverride=-1,WriteOffEst=-1,WriteOffEstOverride=-1,ProvNum=families.Patient.PriProv });
			AssertViewIsTheAging(65,0,families,version.ToString());
			DataRow row=RpServiceDateView.GetCoreTable(families.Patient.PatNum,false).Select("Type='WriteOff-Att.'").Single();
			Assert.AreEqual("15 0",PIn.Double(row["Credit"].ToString())+" "+PIn.Double(row["InsPayEst"].ToString()));
			Assert.AreEqual(65m,GetRemaining(families));
		}

		private static TwoFamilies CreateWithoutPlan() {
			TwoFamilies families=Create(false,amtPayer:0);
			foreach(string table in new[] { "payplan","payplanlink","payplancharge" }) {
				DataCore.NonQ("DELETE FROM "+table+" WHERE PayPlanNum="+POut.Long(families.PayPlan.PayPlanNum));
			}
			return families;
		}

		///<summary>What is left of the family's work, by Unearned Income.</summary>
		private static decimal GetRemaining(TwoFamilies families) {
			return Procedures.GetRemainingProcsForFamilies(new List<long> { families.Guarantor.PatNum }).Sum(x => x.UnallocatedAmt);
		}

		///<summary>Work of 100.00: another family's payment of 40.00 counts, and without units the fee counts once.</summary>
		[TestMethod]
		public void RemainingWork_CountsEveryPayment_AndTheFeeWithoutUnits() {
			SetVersion(PayPlanVersions.AgeCreditsAndDebits);
			TwoFamilies families=CreateWithoutPlan();
			Assert.AreEqual(100m,GetRemaining(families));
			Pay(families,families.Payer,40);
			Assert.AreEqual(60m,GetRemaining(families));
			DataCore.NonQ("UPDATE procedurelog SET UnitQty=0,BaseUnits=0 WHERE ProcNum="+POut.Long(families.Procedure!.ProcNum));
			Assert.AreEqual(60m,GetRemaining(families));
			Pay(families,families.Guarantor,60);
			Assert.AreEqual(0m,GetRemaining(families));
		}

		///<summary>The payment window's starting balances count the fee without units once too.</summary>
		[TestMethod]
		public void StartingBalances_CountTheFeeWithoutUnits() {
			SetVersion(PayPlanVersions.AgeCreditsAndDebits);
			TwoFamilies families=CreateWithoutPlan();
			DataCore.NonQ("UPDATE procedurelog SET UnitQty=0,BaseUnits=0 WHERE ProcNum="+POut.Long(families.Procedure!.ProcNum));
			Assert.AreEqual(100,Patients.GetPaymentStartingBalances(families.Guarantor.PatNum,0).Select().Sum(x => PIn.Double(x["StartBal"].ToString())),0.001);
		}
	}
}
