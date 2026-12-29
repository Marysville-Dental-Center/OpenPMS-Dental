// The names in the reports (DbHelper.NameLFM and NameLF): old rows can have NULL where a part of a name was never filled in, and CONCAT gives nothing at all then, so the patient's
// name was blank in the report. Each report is asked directly, on this run's scratch database, for two patients with the same made-up rows: one with every part of the name, and one
// without first name and middle initial.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public partial class ReportNamesDbTests {
		private static readonly List<long> NONE=new List<long>();
		private bool _isClinicsOnWas;
		private bool _isPatNumShownWas;
		private string _lName="";
		private string _carrierName="";
		private string _discountPlanName="";
		private string _procCode="";
		private long _adjType;
		private long _unearnedTypeHidden;
		///<summary>What is wrong, for all reports together: one run shows every report without the name.</summary>
		private readonly List<string> _listFaults=new List<string>();

		private static string Unique(string text) {
			return text+Guid.NewGuid().ToString("N").Substring(0,8);
		}

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_isClinicsOnWas=PrefC.HasClinicsEnabled;
			_isPatNumShownWas=PrefC.GetBool(PrefName.ReportsShowPatNum);
			Prefs.UpdateBool(PrefName.EasyNoClinics,true);
			Prefs.UpdateBool(PrefName.ReportsShowPatNum,false);
			ReportsByApiDbTestsBase.ClearRows();
			_lName=Unique("Name");
			_carrierName=Unique("Example Mutual ");
			_discountPlanName=Unique("Savings ");
			_procCode="Q"+Guid.NewGuid().ToString("N").Substring(0,8);
			_adjType=DefT.CreateDefinition(DefCat.AdjTypes,Unique("Discount ")).DefNum;
			_unearnedTypeHidden=DefT.CreateDefinition(DefCat.PaySplitUnearnedType,Unique("Hidden "),"X").DefNum;
			long payType=DefT.CreateDefinition(DefCat.PaymentTypes,Unique("Check ")).DefNum;
			long unearnedType=DefT.CreateDefinition(DefCat.PaySplitUnearnedType,Unique("Prepayment ")).DefNum;
			long payTypeIns=DefT.CreateDefinition(DefCat.InsurancePaymentType,Unique("EFT ")).DefNum;
			Carrier carrier=CarrierT.CreateCarrier(_carrierName);
			InsPlan insPlan=InsPlanT.CreateInsPlan(carrier.CarrierNum);
			InsPlan insPlanPPO=InsPlanT.CreateInsPlan(carrier.CarrierNum,planType:"p");
			InsPlan insPlanCap=InsPlanT.CreateInsPlan(carrier.CarrierNum,planType:"c");
			DiscountPlan discountPlan=DiscountPlanT.CreateDiscountPlan(_discountPlanName);
			foreach(bool isWhole in new[] { false,true }) {//the one whose name comes later in the alphabet first: the order is the report's
				string lName=_lName+(isWhole ? "A" : "B");
				long provNum=ProviderT.CreateProvider(Unique("p"),fName:"Fay",lName:lName);
				Patient patient=PatientT.CreatePatient(lName:lName,fName:"Fay",middleI:"M",priProvNum:provNum);
				Referral referral=ReferralT.CreateReferralWithoutRefAttach(0,lName:lName,fName:"Fay");
				if(!isWhole) {
					DataCore.NonQ("UPDATE patient SET FName=NULL,MiddleI=NULL,Preferred=NULL WHERE PatNum="+POut.Long(patient.PatNum));
					DataCore.NonQ("UPDATE provider SET FName=NULL WHERE ProvNum="+POut.Long(provNum));
					DataCore.NonQ("UPDATE referral SET FName=NULL WHERE ReferralNum="+POut.Long(referral.ReferralNum));
				}
				MakeRows(patient,provNum,insPlan,insPlanPPO,insPlanCap,payType,unearnedType,payTypeIns);
				RefAttaches.Insert(new RefAttach { PatNum=patient.PatNum,ReferralNum=referral.ReferralNum,RefType=ReferralType.RefFrom,RefDate=DateTime.Today,Note="" });
				DiscountPlanSubT.CreateDiscountPlanSub(patient.PatNum,discountPlan.DiscountPlanNum);
				RxPats.Insert(new RxPat { PatNum=patient.PatNum,RxDate=DateTime.Today,Drug="Drug",Sig="One a day",Disp="10",Refills="0",Notes="",ProvNum=provNum });
			}
			Providers.RefreshCache();
			Referrals.RefreshCache();
		}

		[TestCleanup]
		public void TestCleanup() {
			if(ProcDb.SkipReason!=null) {
				return;
			}
			Prefs.UpdateBool(PrefName.EasyNoClinics,!_isClinicsOnWas);
			Prefs.UpdateBool(PrefName.ReportsShowPatNum,_isPatNumShownWas);
			ReportsByApiDbTestsBase.ClearRows();
		}

		///<summary>What puts a patient in each of the reports, all of today.</summary>
		private void MakeRows(Patient patient,long provNum,InsPlan insPlan,InsPlan insPlanPPO,InsPlan insPlanCap,long payType,long unearnedType,long payTypeIns) {
			long patNum=patient.PatNum;
			Dictionary<long,long> dictInsSubNums=new Dictionary<long,long>();
			foreach(InsPlan insPlanOne in new[] { insPlan,insPlanPPO,insPlanCap }) {
				dictInsSubNums[insPlanOne.PlanNum]=InsSubT.CreateInsSub(patNum,insPlanOne.PlanNum).InsSubNum;
			}
			PatPlanT.CreatePatPlan(1,patNum,dictInsSubNums[insPlan.PlanNum]);
			Procedure MakeProcedure() {
				Procedure procedure=ProcedureT.CreateProcedure(patient,_procCode,ProcStat.C,"",100,DateTime.Today,provNum:provNum);
				DataCore.NonQ("UPDATE procedurelog SET DateComplete="+POut.Date(DateTime.Today)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
				return procedure;
			}
			ClaimProc MakeClaimProc(InsPlan insPlanOf,ClaimProcStatus claimProcStatus,string claimStatus,string set) {
				Procedure procedure=MakeProcedure();
				long insSubNum=dictInsSubNums[insPlanOf.PlanNum];
				long claimNum=claimStatus=="" ? 0 : Claims.Insert(new Claim { PatNum=patNum,PlanNum=insPlanOf.PlanNum,InsSubNum=insSubNum,DateService=DateTime.Today,DateSent=DateTime.Today,ClaimType="P",
					ClaimStatus=claimStatus,ClaimFee=100,ProvTreat=provNum,ProvBill=provNum });
				ClaimProc claimProc=ClaimProcT.CreateClaimProc(patNum,procedure.ProcNum,insPlanOf.PlanNum,insSubNum,DateTime.Today,cps:claimProcStatus,claimNum:claimNum);
				DataCore.NonQ("UPDATE claimproc SET DateCP="+POut.Date(DateTime.Today)+",ProvNum="+POut.Long(provNum)+",FeeBilled=100,NoBillIns=0"+set+" WHERE ClaimProcNum="+POut.Long(claimProc.ClaimProcNum));
				return claimProc;
			}
			long claimPaymentNum=ClaimPaymentT.CreateClaimPayment(DateTime.Today,200,"","","","",DateTime.Today,payTypeIns,0,0).ClaimPaymentNum;
			ClaimProc claimProcReceived=MakeClaimProc(insPlanPPO,ClaimProcStatus.Received,"R",",InsPayAmt=200,WriteOff=10,ClaimPaymentNum="+POut.Long(claimPaymentNum));
			ClaimSnapshots.Insert(new ClaimSnapshot { ProcNum=claimProcReceived.ProcNum,ClaimProcNum=claimProcReceived.ClaimProcNum,ClaimType="P",Writeoff=12,InsPayEst=80,Fee=100 });
			MakeClaimProc(insPlan,ClaimProcStatus.NotReceived,"U",",InsPayEst=20");
			MakeClaimProc(insPlan,ClaimProcStatus.NotReceived,"S",",InsPayEst=20,IsOverpay=1,InsEstTotalOverride=5");
			MakeClaimProc(insPlan,ClaimProcStatus.Estimate,"","");
			MakeClaimProc(insPlanCap,ClaimProcStatus.CapComplete,"",",WriteOff=30");
			MakeProcedure();
			AdjustmentT.MakeAdjustment(patNum,-5,DateTime.Today,DateTime.Today,provNum:provNum,adjType:_adjType);
			PaymentT.MakePayment(patNum,30,DateTime.Today,provNum:provNum,payType:payType);
			PaymentT.MakePayment(patNum,31,DateTime.Today,provNum:provNum,payType:payType,unearnedType:unearnedType);
			PaymentT.MakePayment(patNum,32,DateTime.Today,provNum:provNum,payType:payType,unearnedType:_unearnedTypeHidden);
			AppointmentT.CreateAppointment(patNum,DateTime.Today.AddHours(9),0,provNum);
			AppointmentT.CreateAppointment(patNum,DateTime.Today.AddHours(10),0,provNum,aptStatus:ApptStatus.Broken);
			ProcedureT.CreateProcedure(patient,"D9986",ProcStat.C,"",0,DateTime.Today,provNum:provNum);
			Procedure procedureOfPlan=MakeProcedure();
			PayPlan payPlan=PayPlanT.CreateDynamicPaymentPlan(patNum,patNum,DateTime.Today,0,0,20,new List<Procedure> { procedureOfPlan },new List<Adjustment>(),PayPlanFrequency.Monthly,runService:false,
				doInsertChargeForToday:false);
			PayPlanCharges.Insert(PayPlanEdit.CreateDebitChargeDynamic(payPlan,Patients.GetFamily(patNum),0,0,130.4,0,DateTime.Today,"",procedureOfPlan.ProcNum,PayPlanLinkType.Procedure));
		}

		///<summary>In every column with the name of the one patient stands the name of the other as often, and in the order of the names; texts: how the two are written. In columnCount columns at least.</summary>
		private void Check(string report,Func<IEnumerable<DataTable>> funcTables,(string whole,string part) texts,int columnCount=1,bool hasOrder=true) {
			List<DataTable> listTables;
			try {
				listTables=funcTables().ToList();
			}
			catch(Exception ex) {
				_listFaults.Add(report+": "+ex.GetType().Name);
				return;
			}
			int count=0;
			foreach(DataTable table in listTables) {
				foreach(DataColumn column in table.Columns) {
					List<string> listTexts=table.Rows.Cast<DataRow>().Select(x => x[column].ToString()!).ToList();
					int countWhole=listTexts.Count(x => x.EndsWith(texts.whole,StringComparison.Ordinal));
					int countPart=listTexts.Count(x => x.EndsWith(texts.part,StringComparison.Ordinal));
					if(countWhole==0 && countPart==0) {
						continue;
					}
					count++;
					if(countWhole!=countPart) {
						_listFaults.Add(report+" "+table.TableName+"."+column.ColumnName+": "+countWhole+" with the whole name, "+countPart+" with the other");
					}
					else if(hasOrder && listTexts.FindIndex(x => x.EndsWith(texts.whole,StringComparison.Ordinal))>listTexts.FindIndex(x => x.EndsWith(texts.part,StringComparison.Ordinal))) {
						_listFaults.Add(report+" "+table.TableName+"."+column.ColumnName+": not in the order of the names");
					}
				}
			}
			if(count<columnCount) {
				_listFaults.Add(report+": names in "+count+" columns, not in "+columnCount);
			}
		}

		[TestMethod]
		public void EveryReport_HasTheName_WhenAPartWasNeverFilledIn() {
			(string,string) lastFirstMiddle=(_lName+"A, Fay M",_lName+"B,  ");//the space before the middle initial stands there without one too, as always
			(string,string) lastFirst=(_lName+"A, Fay",_lName+"B, ");
			DateTime today=DateTime.Today;
			void CheckLFM(string report,Func<DataTable> funcTable,bool hasOrder=true) {
				Check(report,() => new[] { funcTable() },lastFirstMiddle,hasOrder:hasOrder);
			}
			void CheckLF(string report,Func<DataTable> funcTable,int columnCount=1,bool hasOrder=true) {
				Check(report,() => new[] { funcTable() },lastFirst,columnCount,hasOrder);
			}
			PPOWriteoffDateCalc[] arrayDateCalcs=new[] { PPOWriteoffDateCalc.InsPayDate,PPOWriteoffDateCalc.ProcDate,PPOWriteoffDateCalc.ClaimPayDate };
			CheckLFM("Adjustments",() => RpAdjSheet.GetAdjTable(today,today,NONE,NONE,new List<string> { _adjType.ToString() },true,false),hasOrder:false);
			foreach(bool isPatNumShown in new[] { false,true }) {
				Prefs.UpdateBool(PrefName.ReportsShowPatNum,isPatNumShown);
				CheckLFM("Aging",() => RpAging.GetAgingTable(new RpAgingParamObject { IsInsPayWoCombined=false }));
				CheckLFM("Insurance Aging",() => RpInsAging.GetInsAgingTable(new RpAgingParamObject { IsForInsAging=true,IsInsPayWoCombined=false }),hasOrder:!isPatNumShown);//with the numbers it is sorted by them
				CheckLFM("Insurance Aging, detailed",() => RpInsAging.GetInsAgingTable(new RpAgingParamObject { IsForInsAging=true,IsInsPayWoCombined=false,IsDetailedBreakdown=true }));
				CheckLFM("Procedures Not Billed",() => RpProcNotBilledIns.GetProcsNotBilled(NONE,true,today,today,EnumShowProcsBeforeIns.None,true));
				CheckLFM("Procedures Overpaid",() => RpProcOverpaid.GetOverPaidProcs(0,NONE,NONE,today,today),hasOrder:false);
			}
			Prefs.UpdateBool(PrefName.ReportsShowPatNum,false);
			Check("Appointments",() => new[] { RpAppointments.GetAppointmentTable(today,today,NONE,NONE,false,false,false,false,false,RpAppointments.SortAndFilterBy.AptDateTime,new List<ApptStatus>(),NONE,"") },
				(_lName+"A, Fay M",_lName+"B,"),hasOrder:false);
			CheckLF("Broken Appointments, by status",() => RpBrokenAppointments.GetBrokenApptTable(today,today,NONE,NONE,NONE,BrokenApptProcedure.None,true,false,true,false,false),hasOrder:false);
			CheckLF("Broken Appointments, by adjustment",() => RpBrokenAppointments.GetBrokenApptTable(today,today,NONE,NONE,new List<long> { _adjType },BrokenApptProcedure.None,true,false,false,true,false),
				hasOrder:false);
			CheckLF("Broken Appointments, by procedure",() => RpBrokenAppointments.GetBrokenApptTable(today,today,NONE,NONE,NONE,BrokenApptProcedure.Missed,true,true,false,false,false),hasOrder:false);
			CheckLF("Capitation Utilization",() => RpCapitation.GetCapitationTable(today,today,_carrierName,false),columnCount:2,hasOrder:false);
			CheckLFM("Claims Not Sent",() => RpClaimNotSent.GetClaimsNotSent(today,today,NONE,false,ClaimNotSentStatuses.All),hasOrder:false);
			CheckLFM("Discount Plans",() => RpDiscountPlan.GetTable(_discountPlanName));
			CheckLF("Payment Plans Overcharged",() => RpDPPOvercharged.GetDPPOvercharged(today,today,NONE,NONE,0),columnCount:2,hasOrder:false);
			CheckLFM("Finance Charges",() => RpFinanceCharge.GetFinanceChargeTable(today,today,_adjType,NONE,NONE,NONE));
			CheckLF("Hidden Payment Splits",() => RpHiddenPaySplits.GetReportData(NONE,new List<long> { _unearnedTypeHidden },NONE,false,today,today));
			CheckLFM("Insurance Plans",() => RpInsCo.GetInsCoTable(_carrierName));
			CheckLF("Insurance Overpaid",() => RpInsOverpaid.GetInsuranceOverpaid(today,today,NONE,true));
			CheckLF("Pending Supplementals",() => RpInsPendingSupplementals.GetTable(NONE,RpInsPendingSupplementals.PendingSupplementalFilter.All,today,today));
			Check("New Patients, referral",() => new[] { RpNewPatients.GetNewPatients(today,today,NONE,false,false,true).DefaultView.ToTable(false,"refname") },(_lName+"A, Fay",_lName+"B"));
			CheckLF("Patient Portion Uncollected",() => RpPatPortionUncollected.GetPatUncollected(today,today,NONE));
			CheckLFM("Payments, patients",() => RpPaySheet.GetPatTable(today,today,NONE,NONE,NONE,true,true,true,true,true,false,true),hasOrder:false);
			CheckLFM("Payments, insurance",() => RpPaySheet.GetInsTable(today,today,NONE,NONE,NONE,NONE,true,true,true,true,true,false),hasOrder:false);
			foreach(PPOWriteoffDateCalc dateCalc in arrayDateCalcs) {
				CheckLFM("PPO Write-offs "+dateCalc,() => RpPPOwriteoff.GetWriteoffTable(today,today,true,_carrierName,dateCalc),hasOrder:false);
				CheckLFM("Write-offs "+dateCalc,() => RpWriteoffSheet.GetWriteoffTable(today,today,NONE,NONE,true,false,dateCalc),hasOrder:false);
				Check("Production and Income "+dateCalc,() => RpProdInc.GetDailyProdIncDataSet(today,today,new List<Provider>(),new List<Clinic>(),true,true,true,dateCalc).Tables.Cast<DataTable>(),lastFirstMiddle,columnCount:5);
			}
			CheckLFM("Prescriptions, by patient",() => RpPrescriptions.GetPrescriptionTable(true,_lName));
			CheckLFM("Prescriptions, by drug",() => RpPrescriptions.GetPrescriptionTable(false,"Drug"));
			CheckLFM("Procedures",() => RpProcSheet.GetIndividualTable(today,today,NONE,NONE,_procCode,false,true,false),hasOrder:false);
			CheckLF("Incomplete Procedure Notes",() => RpProcNote.GetData(NONE,NONE,today,today,true,true,ToothNumberingNomenclature.Universal,RpProcNote.ProcNoteGroupBy.Patient,includeAllNoNotes:true));
			CheckLF("Net Production Detail",() => RpProdInc.GetNetProductionDetailDataSet(today,today,new List<Provider>(),new List<Clinic>(),true,false),columnCount:2,hasOrder:false);
			CheckLF("Public Health, population",() => DataCore.GetTable(RpPublicHealthRaw.GetPopulationQuery(new List<long> { _adjType },today,today)),hasOrder:false);
			CheckLFM("Unearned Income, lines",() => RpUnearnedIncome.GetLineItemUnearnedData(NONE,today,today,false));
			CheckLFM("Unearned Income, accounts",() => RpUnearnedIncome.GetUnearnedAccountData(NONE));
			List<string> listSubscribers=RpOutstandingIns.GetOutInsClaims(NONE,today,today,RpOutstandingIns.PreauthOptions.ExcludingPreauths,NONE,_carrierName,NONE,RpOutstandingIns.DateFilterBy.DateSent)
				.Select(x => x.SubName).ToList();
			if(!listSubscribers.OrderBy(x => x,StringComparer.Ordinal).SequenceEqual(new[] { _lName+"A, Fay",_lName+"B, " })) {
				_listFaults.Add("Outstanding Insurance Claims: subscribers "+string.Join(" | ",listSubscribers));
			}
			Assert.AreEqual("",string.Join("\r\n",_listFaults));
		}

		///<summary>The guarantor of a plan without middle initial and preferred name got those of the patient.</summary>
		[TestMethod]
		public void PaymentPlans_TheGuarantorHasTheirOwnNameOnly() {
			string lName=Unique("Payer");
			Patient patientGuarantor=PatientT.CreatePatient(lName:lName,fName:"Gail");
			DataCore.NonQ("UPDATE patient SET MiddleI=NULL,Preferred=NULL WHERE PatNum="+POut.Long(patientGuarantor.PatNum));
			Patient patient=PatientT.CreatePatient(lName:Unique("Child"),fName:"Kim",middleI:"Q",preferredName:"Kit");
			PayPlan payPlan=new PayPlan { PatNum=patient.PatNum,Guarantor=patientGuarantor.PatNum,PayPlanDate=DateTime.Today,CompletedAmt=100 };
			PayPlans.Insert(payPlan);
			PayPlanCharges.Insert(new PayPlanCharge { PayPlanNum=payPlan.PayPlanNum,PatNum=patient.PatNum,Guarantor=patientGuarantor.PatNum,ChargeType=PayPlanChargeType.Debit,Principal=30,
				ChargeDate=DateTime.Today });
			DataTable table=RpPayPlan.GetPayPlanTable(DateTime.Today,DateTime.Today,NONE,NONE,true,DisplayPayPlanType.Patient,false,false,false,true).Tables["Clinic"]!;
			CollectionAssert.Contains(table.Rows.Cast<DataRow>().Select(x => x["guarantor"].ToString()).ToList(),lName+", Gail");
		}
	}
}
