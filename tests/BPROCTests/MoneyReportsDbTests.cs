// The money reports: write-offs, payment plans, claims not sent, adjustments and unfinalized insurance payments. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.ReportingComplex;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class MoneyReportsDbTests {
		private static readonly DateTime DATE=new DateTime(2004,3,10);

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			//The reports show everything of their dates.
			ClaimProcT.ClearClaimProcTable();
			ClaimSnapshotT.ClearClaimSnapshotTable();
			PayPlanT.ClearPayPlanTable();
			PayPlanChargeT.ClearPayPlanChargeTable();
			ClaimPaymentT.ClearClaimPaymentTable();
		}

		[TestCleanup]
		public void TestCleanup() {
			if(ProcDb.SkipReason!=null) {
				return;
			}
			Prefs.UpdateBool(PrefName.EasyNoClinics,true);
			Cache.Refresh(InvalidType.Prefs);
		}

		private static string Unique(string text) {
			return text+Guid.NewGuid().ToString("N").Substring(0,8);
		}

		private static double GetDouble(DataRow row,string column) {
			return PIn.Double(row[column].ToString());
		}

		#region Write-offs
		private static ClaimProc AddClaimProc(Patient patient,InsPlan insPlan,long provNum,double writeOff,DateTime dateProc,DateTime datePaid,long claimNum=0,
			ClaimProcStatus claimProcStatus=ClaimProcStatus.Received,double writeOffSnapshot=0,DateTime dateTEntry=default)
		{
			Procedure procedure=ProcedureT.CreateProcedure(patient,"D2740",ProcStat.C,"",100,dateProc,provNum:provNum);
			ClaimProc claimProc=ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,insPlan.PlanNum,0,dateProc,cps:claimProcStatus,claimNum:claimNum,feeBilled:100);
			claimProc.ProvNum=provNum;
			claimProc.WriteOff=writeOff;
			claimProc.DateCP=datePaid;
			ClaimProcs.Update(claimProc);
			if(dateTEntry!=default) {
				long claimSnapshotNum=ClaimSnapshots.Insert(new ClaimSnapshot { ProcNum=procedure.ProcNum,ClaimProcNum=claimProc.ClaimProcNum,ClaimType="P",Writeoff=writeOffSnapshot });
				DataCore.NonQ("UPDATE claimsnapshot SET DateTEntry="+POut.DateT(dateTEntry)+" WHERE ClaimSnapshotNum="+POut.Long(claimSnapshotNum));
			}
			return claimProc;
		}

		private static InsPlan AddPlan(string carrierName) {
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(carrierName).CarrierNum);
			DataCore.NonQ("UPDATE insplan SET PlanType='p' WHERE PlanNum="+POut.Long(insPlan.PlanNum));//PPO
			return insPlan;
		}

		private static DataTable GetWriteoffs(DateTime dateStart,DateTime dateEnd,PPOWriteoffDateCalc ppoWriteoffDateCalc) {
			return RpWriteoffSheet.GetWriteoffTable(dateStart,dateEnd,new List<long>(),new List<long>(),true,false,ppoWriteoffDateCalc);
		}

		[TestMethod]
		public void Writeoffs_ByClaimDate_AnEstimateAtMidnightAfterTheLastDay_IsOfTheNextDay() {
			long provNum=ProviderT.CreateProvider(Unique("P"));
			Patient patient=PatientT.CreatePatient();
			InsPlan insPlan=AddPlan(Unique("Carrier "));
			AddClaimProc(patient,insPlan,provNum,0,DATE,DATE,claimProcStatus:ClaimProcStatus.NotReceived,writeOffSnapshot:10,dateTEntry:DATE.AddDays(1).AddSeconds(-1));
			AddClaimProc(patient,insPlan,provNum,0,DATE,DATE,claimProcStatus:ClaimProcStatus.NotReceived,writeOffSnapshot:25,dateTEntry:DATE.AddDays(1));
			DataTable table=GetWriteoffs(DATE,DATE,PPOWriteoffDateCalc.ClaimPayDate);
			Assert.AreEqual(1,table.Rows.Count);
			Assert.AreEqual(10,GetDouble(table.Rows[0],"Estimate"));
			Assert.AreEqual(25,GetWriteoffs(DATE.AddDays(1),DATE.AddDays(1),PPOWriteoffDateCalc.ClaimPayDate).Select().Sum(x => GetDouble(x,"Estimate")));
		}

		[TestMethod]
		public void Writeoffs_ByClaimDate_TheEstimatesOfADayAreOneRow() {
			long provNum=ProviderT.CreateProvider(Unique("P"));
			Patient patient=PatientT.CreatePatient();
			InsPlan insPlan=AddPlan(Unique("Carrier "));
			foreach(int hour in new[] { 9,14 }) {
				AddClaimProc(patient,insPlan,provNum,0,DATE,DATE,claimProcStatus:ClaimProcStatus.NotReceived,writeOffSnapshot:10,dateTEntry:DATE.AddHours(hour));
			}
			DataTable table=GetWriteoffs(DATE,DATE,PPOWriteoffDateCalc.ClaimPayDate);
			Assert.AreEqual(1,table.Rows.Count);
			Assert.AreEqual(20,GetDouble(table.Rows[0],"Estimate"));
		}

		[TestMethod]
		public void Writeoffs_ByClaimDate_AnAdjustmentIsOfTheDayOfItsPayment() {
			long provNum=ProviderT.CreateProvider(Unique("P"));
			Patient patient=PatientT.CreatePatient();
			InsPlan insPlan=AddPlan(Unique("Carrier "));
			//Two procedures of one day, paid on two days; and a procedure of another day, paid with the second.
			AddClaimProc(patient,insPlan,provNum,10,DATE.AddDays(-30),DATE);
			AddClaimProc(patient,insPlan,provNum,20,DATE.AddDays(-30),DATE.AddDays(1));
			AddClaimProc(patient,insPlan,provNum,40,DATE.AddDays(-29),DATE.AddDays(1));
			DataTable table=GetWriteoffs(DATE,DATE.AddDays(1),PPOWriteoffDateCalc.ClaimPayDate);
			CollectionAssert.AreEqual(new[] { "2004-03-10 10","2004-03-11 60" },
				table.Select().Select(x => ((DateTime)x["date"]).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+" "
					+GetDouble(x,"Adjustment").ToString(CultureInfo.InvariantCulture)).ToArray());
		}

		[TestMethod]
		public void Writeoffs_ARowOfTwoCarriers_NamesBoth_EachOnce() {
			long provNum=ProviderT.CreateProvider(Unique("P"));
			Patient patient=PatientT.CreatePatient();
			string name=Unique("Carrier ");
			InsPlan insPlanB=AddPlan(name+"B");
			InsPlan insPlanA=AddPlan(name+"A");
			foreach(InsPlan insPlan in new[] { insPlanB,insPlanA,insPlanB }) {
				AddClaimProc(patient,insPlan,provNum,15,DATE,DATE,writeOffSnapshot:10,dateTEntry:DATE.AddHours(9));
			}
			foreach(PPOWriteoffDateCalc ppoWriteoffDateCalc in new[] { PPOWriteoffDateCalc.InsPayDate,PPOWriteoffDateCalc.ProcDate,PPOWriteoffDateCalc.ClaimPayDate }) {
				DataTable table=GetWriteoffs(DATE,DATE,ppoWriteoffDateCalc);
				Assert.AreEqual(ppoWriteoffDateCalc==PPOWriteoffDateCalc.ClaimPayDate ? 2 : 1,table.Rows.Count,ppoWriteoffDateCalc.ToString());//the estimates and the adjustments
				Assert.IsTrue(table.Select().All(x => x["CarrierName"].ToString()==name+"A, "+name+"B"),ppoWriteoffDateCalc.ToString());
			}
		}

		[TestMethod]
		public void PpoWriteoffs_AClaimOfTwoProvidersAndDates_NamesBothProviders_AndTheFirstDateOfThePeriod() {
			string abbr=Unique("P");
			long provNumB=ProviderT.CreateProvider(abbr+"B");
			long provNumA=ProviderT.CreateProvider(abbr+"A");
			Patient patient=PatientT.CreatePatient();
			string name=Unique("Carrier ");
			InsPlan insPlan=AddPlan(name);
			long claimNum=987654321;
			AddClaimProc(patient,insPlan,provNumB,10,DATE.AddDays(2),DATE.AddDays(2),claimNum,writeOffSnapshot:10,dateTEntry:DATE.AddDays(2));
			AddClaimProc(patient,insPlan,provNumA,10,DATE.AddDays(1),DATE.AddDays(1),claimNum,writeOffSnapshot:10,dateTEntry:DATE.AddDays(1));
			AddClaimProc(patient,insPlan,provNumB,10,DATE.AddDays(-1),DATE.AddDays(-1),claimNum,writeOffSnapshot:10,dateTEntry:DATE.AddDays(-1));//before the period
			foreach(PPOWriteoffDateCalc ppoWriteoffDateCalc in new[] { PPOWriteoffDateCalc.InsPayDate,PPOWriteoffDateCalc.ProcDate,PPOWriteoffDateCalc.ClaimPayDate }) {
				DataTable table=RpPPOwriteoff.GetWriteoffTable(DATE,DATE.AddDays(5),true,name,ppoWriteoffDateCalc);
				Assert.AreEqual(1,table.Rows.Count,ppoWriteoffDateCalc.ToString());
				Assert.AreEqual(DATE.AddDays(1),(DateTime)table.Rows[0][0],ppoWriteoffDateCalc.ToString());
				Assert.AreEqual(abbr+"A, "+abbr+"B",table.Rows[0][3].ToString(),ppoWriteoffDateCalc.ToString());
			}
		}

		[TestMethod]
		public void Writeoffs_ByClaimDate_OfTwoSnapshotsOfAClaimLine_TheFirstCounts() {
			long provNum=ProviderT.CreateProvider(Unique("P"));
			Patient patient=PatientT.CreatePatient();
			string name=Unique("Carrier ");
			ClaimProc claimProc=AddClaimProc(patient,AddPlan(name),provNum,30,DATE,DATE.AddDays(5),987654322,writeOffSnapshot:20,dateTEntry:DATE.AddHours(9));
			//ClaimSnapshots.Insert writes no second one; what else writes to the database can.
			DataCore.NonQ("INSERT INTO claimsnapshot (ProcNum,ClaimType,Writeoff,InsPayEst,Fee,DateTEntry,ClaimProcNum,SnapshotTrigger) VALUES("
				+POut.Long(claimProc.ProcNum)+",'P',25,0,100,"+POut.DateT(DATE.AddDays(1).AddHours(9))+","+POut.Long(claimProc.ClaimProcNum)+",0)");
			DataTable table=GetWriteoffs(DATE,DATE.AddDays(5),PPOWriteoffDateCalc.ClaimPayDate);
			Assert.AreEqual(20,table.Select().Sum(x => GetDouble(x,"Estimate")),0.001);
			Assert.AreEqual(10,table.Select().Sum(x => GetDouble(x,"Adjustment")),0.001);
			Assert.AreEqual(0,GetWriteoffs(DATE.AddDays(1),DATE.AddDays(1),PPOWriteoffDateCalc.ClaimPayDate).Rows.Count,"the day of the second snapshot");
			foreach(bool isIndividual in new[] { true,false }) {
				DataRow row=RpPPOwriteoff.GetWriteoffTable(DATE,DATE.AddDays(5),isIndividual,name,PPOWriteoffDateCalc.ClaimPayDate).Select().Single();
				int idxFee=isIndividual ? 4 : 1;
				CollectionAssert.AreEqual(new[] { 100d,-20,-10,70 },Enumerable.Range(idxFee,4).Select(x => PIn.Double(row[x].ToString())).ToArray(),"isIndividual "+isIndividual);
				Assert.AreEqual(0,RpPPOwriteoff.GetWriteoffTable(DATE.AddDays(1),DATE.AddDays(1),isIndividual,name,PPOWriteoffDateCalc.ClaimPayDate).Rows.Count);
			}
		}

		[TestMethod]
		public void PpoWriteoffs_AClaimLineWithoutAProvider_IsInBothViews() {
			Patient patient=PatientT.CreatePatient();
			string name=Unique("Carrier ");
			AddClaimProc(patient,AddPlan(name),0,10,DATE,DATE,987654323,writeOffSnapshot:10,dateTEntry:DATE.AddHours(9));
			foreach(PPOWriteoffDateCalc ppoWriteoffDateCalc in new[] { PPOWriteoffDateCalc.InsPayDate,PPOWriteoffDateCalc.ProcDate,PPOWriteoffDateCalc.ClaimPayDate }) {
				double[] arrayFees=new[] { true,false }.Select(x => RpPPOwriteoff.GetWriteoffTable(DATE,DATE,x,name,ppoWriteoffDateCalc).Select().Sum(y => GetDouble(y,"PPO Fee"))).ToArray();
				CollectionAssert.AreEqual(new[] { 90d,90 },arrayFees,ppoWriteoffDateCalc.ToString());
			}
		}

		[TestMethod]
		public void PpoWriteoffs_ByCarrier_SaysOnceWhichCarrier() {
			int count=-1;
			WindowRig.Run(() => {
				using FormRpPPOwriteoffs formRpPPOwriteoffs=new FormRpPPOwriteoffs();
				WindowRig.Get<Control>(formRpPPOwriteoffs,"textCarrier").Text="Test";
				WindowRig.Call(formRpPPOwriteoffs,"ExecuteGroup");
			},form => {
				if(form is FormReportComplex) {
					ReportComplex reportComplex=WindowRig.Get<ReportComplex>(form,"_myReport");
					count=((IEnumerable)reportComplex.ReportObjects).Cast<ReportObject>().Count(x => x.StaticText!=null && x.StaticText.StartsWith("Carrier like: "));
				}
				return false;
			});
			Assert.AreEqual(1,count);
		}
		#endregion

		#region Payment plans
		private static DataSet GetPayPlans(List<long>? listProvNums=null,List<long>? listClinicNums=null,bool showFamilyBalance=false) {
			return RpPayPlan.GetPayPlanTable(DATE,DATE,listProvNums??new List<long>(),listClinicNums??new List<long>(),listProvNums==null,DisplayPayPlanType.Both,false,
				showFamilyBalance,false,false);
		}

		private static void UseClinics() {
			Prefs.UpdateBool(PrefName.EasyNoClinics,false);
			Cache.Refresh(InvalidType.Prefs);
		}

		private static PayPlan AddPayPlan(Patient patient,bool isDynamic=false) {
			PayPlan payPlan=new PayPlan { PatNum=patient.PatNum,Guarantor=patient.PatNum,PayPlanDate=DATE,IsDynamic=isDynamic };
			payPlan.PayPlanNum=PayPlans.Insert(payPlan);
			return payPlan;
		}

		[TestMethod]
		public void PaymentPlans_NamesEveryProviderOfThePlan_AndTheClinicOfItsFirstCharge_ThatTheFiltersAllow() {
			UseClinics();
			string name=Unique("Test");
			long provNumB=ProviderT.CreateProvider(Unique("P"),lName:name+"B");
			long provNumA=ProviderT.CreateProvider(Unique("P"),lName:name+"A");
			Clinic clinicFirst=ClinicT.CreateClinic(Unique("First "));
			Clinic clinicLater=ClinicT.CreateClinic(Unique("Later "));
			Patient patient=PatientT.CreatePatient();
			PayPlan payPlan=AddPayPlan(patient);
			PayPlanChargeT.CreateOne(payPlan.PayPlanNum,patient.PatNum,patient.PatNum,DATE.AddDays(30),50,provNum:provNumA,clinicNum:clinicLater.ClinicNum);
			PayPlanChargeT.CreateOne(payPlan.PayPlanNum,patient.PatNum,patient.PatNum,DATE,50,provNum:provNumB,clinicNum:clinicFirst.ClinicNum);
			PayPlanChargeT.CreateOne(payPlan.PayPlanNum,patient.PatNum,patient.PatNum,DATE.AddDays(60),50,provNum:provNumB,clinicNum:clinicLater.ClinicNum);
			List<long> listClinicNums=new List<long> { 0,clinicFirst.ClinicNum,clinicLater.ClinicNum };
			DataRow row=GetPayPlans(listClinicNums:listClinicNums).Tables["Clinic"].Select().Single();
			Assert.AreEqual(name+"A, "+name+"B",row["provider"].ToString());
			Assert.AreEqual(clinicFirst.Abbr,row["clinicName"].ToString());
			Assert.AreEqual(150,GetDouble(row,"princ"));
			//The chosen provider and clinic are the ones shown.
			row=GetPayPlans(new List<long> { provNumA },listClinicNums).Tables["Clinic"].Select().Single();
			Assert.AreEqual(name+"A",row["provider"].ToString());
			Assert.AreEqual(clinicLater.Abbr,row["clinicName"].ToString());
			row=GetPayPlans(listClinicNums:new List<long> { clinicLater.ClinicNum }).Tables["Clinic"].Select().Single();
			Assert.AreEqual(clinicLater.Abbr,row["clinicName"].ToString());
		}

		[TestMethod]
		public void PaymentPlans_ADynamicPlanWithoutCharges_HasTheProvidersOfItsProduction_AndTheClinicOfItsFirst() {
			UseClinics();
			string name=Unique("Test");
			long provNumB=ProviderT.CreateProvider(Unique("P"),lName:name+"B");
			long provNumA=ProviderT.CreateProvider(Unique("P"),lName:name+"A");
			Clinic clinicFirst=ClinicT.CreateClinic(Unique("First "));
			Clinic clinicLater=ClinicT.CreateClinic(Unique("Later "));
			Patient patient=PatientT.CreatePatient();
			PayPlan payPlan=AddPayPlan(patient,isDynamic:true);
			Procedure procedure=ProcedureT.CreateProcedure(patient,"D2740",ProcStat.C,"",100,DATE,provNum:provNumB,clinicNum:clinicFirst.ClinicNum);
			PayPlanLinkT.CreatePayPlanLink(payPlan,procedure.ProcNum,PayPlanLinkType.Procedure);
			Adjustment adjustment=AdjustmentT.MakeAdjustment(patient.PatNum,20,DATE,DATE,provNum:provNumA,clinicNum:clinicLater.ClinicNum);
			PayPlanLinkT.CreatePayPlanLink(payPlan,adjustment.AdjNum,PayPlanLinkType.Adjustment);
			List<long> listClinicNums=new List<long> { clinicFirst.ClinicNum,clinicLater.ClinicNum };
			DataRow row=GetPayPlans(listClinicNums:listClinicNums).Tables["Clinic"].Select().Single();
			Assert.AreEqual(name+"A, "+name+"B",row["provider"].ToString());
			Assert.AreEqual(clinicFirst.Abbr,row["clinicName"].ToString());
			Assert.AreEqual(120,GetDouble(row,"princ"));
			row=GetPayPlans(new List<long> { provNumA },listClinicNums).Tables["Clinic"].Select().Single();
			Assert.AreEqual(name+"A",row["provider"].ToString());
			Assert.AreEqual(120,GetDouble(row,"princ"),"the whole plan's principal");
		}

		[TestMethod]
		public void PaymentPlans_TheClinicsTotalOfTheFamilyBalance_IsTheSumOfItsRows() {
			UseClinics();
			Clinic clinic=ClinicT.CreateClinic(Unique("Clinic "));
			foreach(double insEst in new[] { 30.25,0,10 }) {
				Patient patient=PatientT.CreatePatient();
				DataCore.NonQ("UPDATE patient SET BalTotal=100,InsEst="+POut.Double(insEst)+" WHERE PatNum="+POut.Long(patient.PatNum));
				PayPlan payPlan=AddPayPlan(patient);
				PayPlanChargeT.CreateOne(payPlan.PayPlanNum,patient.PatNum,patient.PatNum,DATE,50,clinicNum:clinic.ClinicNum);
			}
			DataSet dataSet=GetPayPlans(listClinicNums:new List<long> { clinic.ClinicNum },showFamilyBalance:true);
			Assert.AreEqual(259.75,dataSet.Tables["Clinic"].Select().Sum(x => GetDouble(x,"famBal")),0.001);
			Assert.AreEqual(259.75,GetDouble(dataSet.Tables["Total"].Select().Single(),"famBal"),0.001);
		}

		[TestMethod]
		public void InsurancePaymentPlansPastDue_CountsACapitationPayment() {
			Patient patient=PatientT.CreatePatient(lName:Unique("Test"));
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(Unique("Carrier ")).CarrierNum);
			PayPlan payPlan=PayPlanT.CreateInsurancePaymentPlan(patient.PatNum,insPlan.PlanNum,0,100,DateTime.Today.AddDays(-60),ProviderT.GetFirstProvNum());
			ClaimProc claimProc=ClaimProcT.CreateClaimProc(patient.PatNum,0,insPlan.PlanNum,0,cps:ClaimProcStatus.CapClaim,insPayAmt:40);
			claimProc.PayPlanNum=payPlan.PayPlanNum;
			ClaimProcs.Update(claimProc);
			double amtOverdue=0;
			WindowRig.Run(() => {
				using FormRpInsPayPlansPastDue formRpInsPayPlansPastDue=new FormRpInsPayPlansPastDue();
				WindowRig.Call(formRpInsPayPlansPastDue,"LoadData");
				amtOverdue=WindowRig.Get<List<FormRpInsPayPlansPastDue.PayPlanExtended>>(formRpInsPayPlansPastDue,"_listPayPlanExtended").Single().AmtOverdue;
			});
			Assert.AreEqual(60,amtOverdue,0.001);
			Assert.AreEqual(40,GetDouble(GetPayPlans().Tables["Clinic"].Select().Single(),"paid"),0.001);
		}
		#endregion

		[TestMethod]
		public void Adjustments_AMiddleInitial_HasNoCommaBeforeIt() {
			Patient patient=PatientT.CreatePatient(lName:Unique("Test"),fName:"Pat",middleI:"M");
			Def def=DefT.CreateDefinition(DefCat.AdjTypes,Unique("Type "));
			AdjustmentT.MakeAdjustment(patient.PatNum,-5,DATE,DATE,adjType:def.DefNum);
			DataTable table=RpAdjSheet.GetAdjTable(DATE,DATE,new List<long>(),new List<long>(),new List<string> { def.DefNum.ToString() },true,false);
			Assert.AreEqual(patient.LName+", Pat M",table.Rows[0][1].ToString());
		}

		[TestMethod]
		public void ClaimsNotSent_OneCodeForEachProcedure() {
			Patient patient=PatientT.CreatePatient();
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(Unique("Carrier ")).CarrierNum);
			Claim claim=new Claim { PatNum=patient.PatNum,PlanNum=insPlan.PlanNum,DateService=DATE,ClaimStatus="U",ClaimType="P" };
			claim.ClaimNum=Claims.Insert(claim);
			long procNumFirst=0;
			foreach(string code in new[] { "D2740","D2740","D0120" }) {//two crowns
				Procedure procedure=ProcedureT.CreateProcedure(patient,code,ProcStat.C,"",100,DATE);
				procNumFirst=procNumFirst==0 ? procedure.ProcNum : procNumFirst;
				ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,insPlan.PlanNum,0,DATE,claimNum:claim.ClaimNum);
			}
			ClaimProcT.CreateClaimProc(patient.PatNum,procNumFirst,insPlan.PlanNum,0,DATE,cps:ClaimProcStatus.Supplemental,claimNum:claim.ClaimNum);
			DataTable table=RpClaimNotSent.GetClaimsNotSent(DATE,DATE,new List<long>(),false,ClaimNotSentStatuses.All);
			Assert.AreEqual("D0120, D2740, D2740",table.Select("ClaimNum="+claim.ClaimNum).Single()["ProcCodes"].ToString());
		}

		[TestMethod]
		public void UnearnedIncomeAccounts_NamesEachTypeOnce() {
			Patient patient=PatientT.CreatePatient(lName:Unique("Test"));
			string name=Unique("Type ");
			Def defB=DefT.CreateDefinition(DefCat.PaySplitUnearnedType,name+"B");
			Def defA=DefT.CreateDefinition(DefCat.PaySplitUnearnedType,name+"A");
			foreach(Def def in new[] { defB,defA,defB }) {
				PaySplits.Insert(new PaySplit { PatNum=patient.PatNum,SplitAmt=10,DatePay=DATE,UnearnedType=def.DefNum });
			}
			DataRow row=RpUnearnedIncome.GetUnearnedAccountData(new List<long>()).Select().Single(x => x[0].ToString()!.StartsWith(patient.LName));
			Assert.AreEqual(name+"A,"+name+"B",row[1].ToString());
		}

		[TestMethod]
		public void UnfinalizedInsurancePayments_APartialPaymentOfSeveralPatients_SaysOfHowMany() {
			string name=Unique("Carrier ");
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(name).CarrierNum);
			ClaimPayment claimPayment=ClaimPaymentT.CreateClaimPayment(DATE,60,"1","","",name,DATE,0,0,0,isPartial:true);
			for(int i=0;i<3;i++) {
				ClaimProc claimProc=ClaimProcT.CreateClaimProc(PatientT.CreatePatient(lName:"Test",fName:"Pat").PatNum,0,insPlan.PlanNum,0,DATE,cps:ClaimProcStatus.Received,insPayAmt:20);
				claimProc.ClaimPaymentNum=claimPayment.ClaimPaymentNum;
				ClaimProcs.Update(claimProc);
			}
			string text="";
			WindowRig.Run(() => {
				using FormRpUnfinalizedInsPay formRpUnfinalizedInsPay=new FormRpUnfinalizedInsPay();
				WindowRig.Get<Control>(formRpUnfinalizedInsPay,"textCarrier").Text=name;
				WindowRig.Call(formRpUnfinalizedInsPay,"LoadData");
				WindowRig.Get<object>(formRpUnfinalizedInsPay,"comboBoxMultiType").GetType().GetProperty("IsAllSelected")!
					.SetValue(WindowRig.Get<object>(formRpUnfinalizedInsPay,"comboBoxMultiType"),true);
				WindowRig.Call(formRpUnfinalizedInsPay,"FillGrid");
				text=WindowRig.Get<GridOD>(formRpUnfinalizedInsPay,"gridMain").ListGridRows[0].Cells[1].Text;
			});
			Assert.AreEqual("Test, Pat (one of 3 patients)",text);
		}
	}
}
