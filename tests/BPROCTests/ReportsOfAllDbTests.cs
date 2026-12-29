// "All providers" and "All clinics" in the reports count everything (docs/decisions/owner-questions.md, 2026-12-27): what has no provider or no clinic, named "Unassigned", and what
// belongs to a hidden or deleted provider. A user who is limited to clinics sees their own clinics and what has none. Through the windows, on this run's scratch database, with
// made-up rows.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.ReportingComplex;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public partial class ReportsOfAllDbTests {
		private const string ALL="Own Hid Non Oth";
		private const string LIMITED="Own Hid Non";
		private const string LIMITED_NONE="Non";
		private bool _isClinicsOnWas;
		private Userod _userodWas=null!;
		private Userod _userodLimited=null!;
		private Userod _userodLimitedNone=null!;
		private string _lName="";
		private string _procCode="";
		private readonly Dictionary<string,Patient> _dictPatients=new Dictionary<string,Patient>();
		private readonly Dictionary<string,long> _dictProvNums=new Dictionary<string,long>();
		private readonly Dictionary<string,long> _dictClinicNums=new Dictionary<string,long>();
		private readonly Dictionary<string,Procedure> _dictProcedures=new Dictionary<string,Procedure>();
		private readonly List<string> _listUpdatesNone=new List<string>();

		private static string Unique(string text) {
			return text+Guid.NewGuid().ToString("N").Substring(0,8);
		}

		///<summary>Four patients: Own has a provider and a clinic of the limited user, Hid a provider hidden on reports and a hidden clinic of that user, Non neither provider nor clinic,
		///Oth a deleted provider and another clinic. Each has a completed procedure of today.</summary>
		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_isClinicsOnWas=PrefC.HasClinicsEnabled;
			_userodWas=Security.CurUser;
			Prefs.UpdateBool(PrefName.EasyNoClinics,false);
			_lName=Unique("All");
			_procCode="Q"+Guid.NewGuid().ToString("N").Substring(0,8);
			_dictClinicNums["Own"]=ClinicT.CreateClinic(Unique("Own ")).ClinicNum;
			_dictClinicNums["Hid"]=ClinicT.CreateClinic(Unique("Hidden "),isHidden:true).ClinicNum;
			_dictClinicNums["Non"]=0;
			_dictClinicNums["Oth"]=ClinicT.CreateClinic(Unique("Other ")).ClinicNum;
			_dictProvNums["Own"]=ProviderT.CreateProvider(Unique("o"),lName:"Owner");
			_dictProvNums["Hid"]=ProviderT.CreateProvider(Unique("h"),lName:"Hidden");
			_dictProvNums["Non"]=0;
			_dictProvNums["Oth"]=ProviderT.CreateProvider(Unique("d"),lName:"Deleted");
			DataCore.NonQ("UPDATE provider SET IsHiddenReport=1 WHERE ProvNum="+POut.Long(_dictProvNums["Hid"]));
			DataCore.NonQ("UPDATE provider SET ProvStatus="+POut.Int((int)ProviderStatus.Deleted)+" WHERE ProvNum="+POut.Long(_dictProvNums["Oth"]));
			Providers.RefreshCache();
			Clinics.RefreshCache();
			long billingType=DefT.CreateDefinition(DefCat.BillingTypes,Unique("Billing ")).DefNum;
			foreach(string name in ALL.Split(' ')) {
				Patient patient=PatientT.CreatePatient(lName:_lName,fName:name,clinicNum:_dictClinicNums[name],billingType:billingType);
				_dictPatients[name]=patient;
				Set("patient","PatNum",patient.PatNum,name,"PriProv");
				_dictProcedures[name]=ProcedureT.CreateProcedure(patient,_procCode,ProcStat.C,"",100,DateTime.Today);
				Set("procedurelog","ProcNum",_dictProcedures[name].ProcNum,name);
				DataCore.NonQ("UPDATE procedurelog SET DateComplete="+POut.Date(DateTime.Today)+" WHERE ProcNum="+POut.Long(_dictProcedures[name].ProcNum));
			}
			//As in old rows: a part of the name that was never filled in is NULL. The patient is found by their name in every report all the same.
			DataCore.NonQ("UPDATE patient SET MiddleI=NULL,Preferred=NULL WHERE PatNum="+POut.Long(_dictPatients["Non"].PatNum));
			long userGroupNum=UserGroupT.CreateUserGroup(Unique("Reports "));
			foreach(EnumPermType permType in new[] { EnumPermType.ReportProdIncAllProviders,EnumPermType.ReportDailyAllProviders,EnumPermType.PatientDOBView }) {
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=permType });
			}
			GroupPermissions.RefreshCache();
			_userodLimited=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum },isClinicIsRestricted:true);
			UserClinics.Insert(new UserClinic(_dictClinicNums["Own"],_userodLimited.UserNum));
			UserClinics.Insert(new UserClinic(_dictClinicNums["Hid"],_userodLimited.UserNum));
			_userodLimitedNone=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum },isClinicIsRestricted:true);
			UserClinics.RefreshCache();
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_userodWas==null) {
				return;//no database
			}
			Security.CurUser=_userodWas;
			Prefs.UpdateBool(PrefName.EasyNoClinics,!_isClinicsOnWas);
		}

		///<summary>The rows without a clinic get this number: 0, or -1 as rows of earlier versions and imports have it.</summary>
		private void SetNoClinic(int clinicNum) {
			foreach(string update in _listUpdatesNone) {
				DataCore.NonQ(string.Format(update,clinicNum));
			}
		}

		///<summary>Sets the provider and the clinic of a row to those of the patient: the helpers put the practice's own provider where they get none.</summary>
		private void Set(string table,string columnKey,long key,string name,string columnProv="ProvNum") {
			DataCore.NonQ("UPDATE "+table+" SET "+columnProv+"="+POut.Long(_dictProvNums[name])+",ClinicNum="+POut.Long(_dictClinicNums[name])+" WHERE "+columnKey+"="+POut.Long(key));
			if(name=="Non") {
				_listUpdatesNone.Add("UPDATE "+table+" SET ClinicNum={0} WHERE "+columnKey+"="+POut.Long(key));
			}
		}

		///<summary>Opens the report's window as each user, chooses "All" for both and presses OK. Returns the rows with these patients.</summary>
		private List<string> GetRows(Userod userod,Func<Form> funcNew,string load,Action<Form>? actionChoose=null,string ok="butOK_Click") {
			List<string> listRows=new List<string>();
			Security.CurUser=userod;
			try {
				List<string> listTexts=WindowRig.Run(() => {
					using Form form=funcNew();
					if(load!="") {
						WindowRig.Call(form,load);
					}
					foreach(string box in new[] { "checkAllProv","checkAllProvs","checkAllClin","checkAllClinics" }) {
						if(form.GetType().GetField(box,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!=null) {
							WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,box).Checked=true;
						}
					}
					actionChoose?.Invoke(form);
					WindowRig.Call(form,ok);
				},formOpen => {
					if(formOpen is FormReportComplex) {
						foreach(ReportObject reportObject in WindowRig.Get<ReportComplex>(formOpen,"_myReport").ReportObjects) {
							if(reportObject is QueryObject queryObject) {
								listRows.AddRange(queryObject.ReportTable.Rows.Cast<DataRow>().Select(x => string.Join("|",x.ItemArray)));
							}
						}
					}
					string? query=formOpen is FormQuery ? WindowRig.Get<ReportSimpleGrid>(formOpen,"_reportSimpleGrid").Query
						: formOpen is FormUserQuery ? WindowRig.Get<string>(formOpen,"_query") : null;
					if(query!=null) {
						listRows.AddRange(Reports.GetTable(query).Rows.Cast<DataRow>().Select(x => string.Join("|",x.ItemArray)));
					}
					return false;
				});
				Assert.IsFalse(listTexts.Any(x => x.Contains("must be selected") || x.Contains("Please select")),string.Join(" | ",listTexts));
			}
			finally {
				Security.CurUser=_userodWas;
			}
			return listRows;
		}

		private string GetNames(List<string> listRows) {
			return string.Join(" ",ALL.Split(' ').Where(x => listRows.Any(y => y.Contains(_lName) && y.Contains(x))));
		}

		///<summary>The report shows everybody to a user who is not limited, and to a limited one their clinics and what has none; the row without a provider or a clinic says "Unassigned"
		///that often. The same with -1 for no clinic, as rows of earlier versions have it.</summary>
		private void Check(int countUnassigned,Func<Form> funcNew,string load,Action<Form>? actionChoose=null,string ok="butOK_Click") {
			CheckRows(countUnassigned,funcNew,load,actionChoose,ok);
			SetNoClinic(-1);
			try {
				CheckRows(countUnassigned,funcNew,load,actionChoose,ok);
			}
			finally {
				SetNoClinic(0);
			}
		}

		private void CheckRows(int countUnassigned,Func<Form> funcNew,string load,Action<Form>? actionChoose,string ok) {
			List<string> listRows=GetRows(_userodWas,funcNew,load,actionChoose,ok);
			Assert.AreEqual(ALL,GetNames(listRows),string.Join("; ",listRows.Take(20)));
			foreach(string row in listRows.Where(x => x.Contains(_lName) && x.Contains("Non"))) {
				Assert.AreEqual(countUnassigned,row.Split('|').Count(x => x=="Unassigned"),row);
			}
			Assert.AreEqual(LIMITED,GetNames(GetRows(_userodLimited,funcNew,load,actionChoose,ok)),"limited");
			Assert.AreEqual(LIMITED_NONE,GetNames(GetRows(_userodLimitedNone,funcNew,load,actionChoose,ok)),"limited, without a clinic");
		}

		[TestMethod]
		public void Adjustments() {
			long adjType=DefT.CreateDefinition(DefCat.AdjTypes,Unique("Adjustment "),"+").DefNum;
			foreach(string name in ALL.Split(' ')) {
				Set("adjustment","AdjNum",AdjustmentT.MakeAdjustment(_dictPatients[name].PatNum,5,DateTime.Today,DateTime.Today,adjType:adjType).AdjNum,name);
			}
			Check(2,() => new FormRpAdjSheet(),"FormDailyAdjustment_Load");
			List<string> listRows=GetRows(_userodWas,() => new FormRpAdjSheet(),"FormDailyAdjustment_Load");
			foreach(string name in new[] { "Hid","Oth" }) {//by name
				StringAssert.Contains(listRows.Single(x => x.Contains(_lName) && x.Contains(name)),"|"+Providers.GetAbbr(_dictProvNums[name])+"|");
			}
		}

		[TestMethod]
		public void PresentedTreatmentProduction() {
			foreach(string name in ALL.Split(' ')) {//the report names the user who presented the plan, not the patient
				Userod userod=UserodT.CreateUser();
				DataCore.NonQ("UPDATE userod SET UserName='"+POut.String(_lName+name)+"' WHERE UserNum="+POut.Long(userod.UserNum));
				TreatPlan treatPlan=TreatPlanT.CreateTreatPlan(_dictPatients[name].PatNum,"Saved",new List<Procedure> { _dictProcedures[name] },TreatPlanStatus.Saved);
				DataCore.NonQ("UPDATE treatplan SET UserNumPresenter="+POut.Long(userod.UserNum)+" WHERE TreatPlanNum="+POut.Long(treatPlan.TreatPlanNum));
			}
			Userods.RefreshCache();
			foreach(string radio in new[] { "radioDetailed","radioTotals" }) {
				Check(0,() => new FormRpPresentedTreatmentProduction(),"FormRpTreatPlanPresenter_Load",form => {
					SetToday(form,"date1");
					SetToday(form,"date2");
					WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkAllUsers").Checked=true;
					WindowRig.Get<RadioButton>(form,"radioPresenter").Checked=true;
					WindowRig.Get<RadioButton>(form,radio).Checked=true;
				});
			}
		}

		///<summary>A user who is limited to clinics and has none works in no clinic.</summary>
		[TestMethod]
		public void TheAgingReports_OpenForAUserWithoutAClinic() {
			Security.CurUser=_userodLimitedNone;
			foreach((Func<Form> funcNew,string load) in new (Func<Form>,string)[] { (() => new FormRpAging(),"FormRpAging_Load"),(() => new FormRpInsAging(),"FormRpInsAging_Load") }) {
				WindowRig.Run(() => {
					using Form form=funcNew();
					WindowRig.Call(form,load);
					Assert.IsTrue(WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkAllClin").Checked,load);
				});
			}
		}

		[TestMethod]
		public void WriteOffs_AndInsuranceOverpaid() {
			foreach(string name in ALL.Split(' ')) {
				ClaimProc claimProc=ClaimProcT.CreateClaimProc(_dictPatients[name].PatNum,_dictProcedures[name].ProcNum,0,0,DateTime.Today,cps:ClaimProcStatus.Received,insPayAmt:200);
				Set("claimproc","ClaimProcNum",claimProc.ClaimProcNum,name);
				DataCore.NonQ("UPDATE claimproc SET WriteOff=10,DateCP="+POut.Date(DateTime.Today)+" WHERE ClaimProcNum="+POut.Long(claimProc.ClaimProcNum));
			}
			Check(2,() => new FormRpWriteoffSheet(),"FormDailyWriteoff_Load",form => WindowRig.Get<RadioButton>(form,"radioWriteoffProc").Checked=true);
			Check(2,() => new FormRpWriteoffSheet(),"FormDailyWriteoff_Load",form => WindowRig.Get<RadioButton>(form,"radioWriteoffPay").Checked=true);
			Check(0,() => new FormRpInsOverpaid(),"FormRpInsOverpaid_Load");
		}

		[TestMethod]
		public void Appointments_AndBrokenOnes() {
			long adjType=DefT.CreateDefinition(DefCat.AdjTypes,Unique("Broken "),"+").DefNum;
			foreach(string name in ALL.Split(' ')) {
				long patNum=_dictPatients[name].PatNum;
				foreach(ApptStatus apptStatus in new[] { ApptStatus.Scheduled,ApptStatus.Broken }) {
					Set("appointment","AptNum",AppointmentT.CreateAppointment(patNum,DateTime.Today.AddHours(9),0,0,aptStatus:apptStatus).AptNum,name);
				}
				Set("procedurelog","ProcNum",ProcedureT.CreateProcedure(_dictPatients[name],"D9986",ProcStat.C,"",0,DateTime.Today).ProcNum,name);
				Set("adjustment","AdjNum",AdjustmentT.MakeAdjustment(patNum,5,DateTime.Today,DateTime.Today,adjType:adjType).AdjNum,name);
			}
			Check(1,() => new FormRpAppointments(),"FormRpApptWithPhones_Load",form => WindowRig.Call(form,"butToday_Click"));
			Check(2,() => new FormRpBrokenAppointments(),"FormRpBrokenAppointments_Load",form => WindowRig.Get<RadioButton>(form,"radioAptStatus").Checked=true);
			Check(2,() => new FormRpBrokenAppointments(),"FormRpBrokenAppointments_Load",form => WindowRig.Get<RadioButton>(form,"radioProcs").Checked=true);
			Check(2,() => new FormRpBrokenAppointments(),"FormRpBrokenAppointments_Load",form => {
				WindowRig.Get<RadioButton>(form,"radioAdj").Checked=true;
				WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listOptions").SetAll(true);
			});
		}

		[TestMethod]
		public void BrokenAppointments_OfOneProvider_AreOnlyTheirs() {
			foreach(string name in ALL.Split(' ')) {
				Set("procedurelog","ProcNum",ProcedureT.CreateProcedure(_dictPatients[name],"D9986",ProcStat.C,"",0,DateTime.Today).ProcNum,name);
			}
			DataTable table=RpBrokenAppointments.GetBrokenApptTable(DateTime.Today,DateTime.Today,new List<long> { _dictProvNums["Own"] },new List<long>(),new List<long>(),
				BrokenApptProcedure.Missed,true,true,false,false,true);
			Assert.AreEqual("Own",GetNames(table.Rows.Cast<DataRow>().Select(x => string.Join("|",x.ItemArray)).ToList()));
			Assert.AreEqual(1,table.Rows.Count);
		}

		[TestMethod]
		public void HiddenPaymentSplits_AndDailyPayments() {
			long unearnedType=DefT.CreateDefinition(DefCat.PaySplitUnearnedType,Unique("Prepay "),"X").DefNum;
			long payType=DefT.CreateDefinition(DefCat.PaymentTypes,Unique("Paid ")).DefNum;
			foreach(string name in ALL.Split(' ')) {
				long patNum=_dictPatients[name].PatNum;
				Payment payment=PaymentT.MakePaymentNoSplits(patNum,30,DateTime.Today,payType:payType);
				foreach(long type in new[] { unearnedType,0 }) {
					Set("paysplit","SplitNum",PaySplitT.CreateSplit(0,patNum,payment.PayNum,0,DateTime.Today,0,0,15,type,datePay:DateTime.Today).SplitNum,name);
				}
			}
			Check(2,() => new FormRpHiddenPaySplits(),"FormRpTpPreAllocation_Load",ok:"ButOK_Click");
			Check(1,() => new FormRpPaySheet(),"FormPaymentSheet_Load",form => {
				WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkPatientTypes").Checked=true;
				WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkInsuranceTypes").Checked=true;
				WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkAllClaimPayGroups").Checked=true;
			});
		}

		[TestMethod]
		public void PaymentPlans_ActivePatients_AndProductionAndIncome() {
			foreach(string name in ALL.Split(' ')) {
				PayPlan payPlan=PayPlanT.CreatePayPlan(_dictPatients[name].PatNum,100,50,DateTime.Today.AddMonths(-1),0);
				Set("payplancharge","PayPlanNum",payPlan.PayPlanNum,name);
			}
			Check(1,() => new FormRpPayPlans(),"FormRpPayPlans_Load",form => WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkHasDateRange").Checked=false);
			Check(2,() => new FormRpNetProdDetail(true),"FormProduction_Load");
			Check(1,() => new FormRpActivePatients(),"FormRpActivePatients_Load",form => WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkAllBilling").Checked=true);
			foreach((Userod userod,string expected) in new[] { (_userodWas,ALL),(_userodLimited,LIMITED),(_userodLimitedNone,LIMITED_NONE) }) {
				Assert.AreEqual(expected,GetNames(GetRows(userod,() => new FormRpProdInc { DailyMonthlyAnnual="Daily" },"FormProduction_Load",form => {
					WindowRig.Get<Control>(form,"textDateFrom").Text=DateTime.Today.ToShortDateString();
					WindowRig.Get<Control>(form,"textDateTo").Text=DateTime.Today.ToShortDateString();
				})));
			}
		}

		[TestMethod]
		public void ProductionByProcedure_AndReferralAnalysis_CountEverybody() {
			Referral referral=ReferralT.CreateReferralWithoutRefAttach(0,lName:_lName,fName:"Ref");
			foreach(string name in ALL.Split(' ')) {
				RefAttaches.Insert(new RefAttach { PatNum=_dictPatients[name].PatNum,ReferralNum=referral.ReferralNum,RefType=ReferralType.RefFrom,RefDate=DateTime.Today });
			}
			string GetCount(Userod userod) {
				return GetRows(userod,() => new FormRpProcSheet(),"FormDailySummary_Load").Single(x => x.Contains(_procCode)).Split('|')[3];
			}
			List<string> listRows=RpProcSheet.GetProceduresTable(DateTime.Today,DateTime.Today,new List<long>(),new List<long>(),_procCode,false,true,true).Rows.Cast<DataRow>()
				.Select(x => string.Join("|",x.ItemArray)).ToList();
			Assert.AreEqual(ALL,GetNames(listRows));
			Assert.AreEqual(2,listRows.Single(x => x.Contains("Non")).Split('|').Count(x => x=="Unassigned"));
			Assert.AreEqual("4 3 1",GetCount(_userodWas)+" "+GetCount(_userodLimited)+" "+GetCount(_userodLimitedNone));
			Assert.AreEqual("4",GetRows(_userodWas,() => new FormRpReferralAnalysis(),"FormReferralAnalysis_Load").Single(x => x.Contains(_lName)).Split('|')[2]);
		}

		///<summary>Reads the grid of a report that shows it in its own window: the patients, and the number of cells that say "Unassigned" for the one without a provider and a clinic.</summary>
		private (string,int) GetGrid(Userod userod,Func<Form> funcNew,string load,Func<object,long> funcPatNum,Action<Form>? actionChoose=null) {
			(string,int) result=("",0);
			Security.CurUser=userod;
			try {
				WindowRig.Run(() => {
					using Form form=funcNew();
					WindowRig.Call(form,load);
					string box=form is FormRpProcOverpaid ? "comboBoxMultiClinics" : "comboClinics";
					WindowRig.Get<ComboBoxClinicPicker>(form,box).IsAllSelected=true;
					actionChoose?.Invoke(form);
					WindowRig.Call(form,"butRefresh_Click");
					List<GridRow> listRows=WindowRig.Get<GridOD>(form,"gridMain").ListGridRows.Cast<GridRow>().ToList();
					bool IsOf(GridRow gridRow,string name) => funcPatNum(gridRow.Tag)==_dictPatients[name].PatNum;
					result=(string.Join(" ",ALL.Split(' ').Where(x => listRows.Any(y => IsOf(y,x)))),
						listRows.Where(x => IsOf(x,"Non")).Sum(x => x.Cells.Cast<GridCell>().Count(y => y.Text=="Unassigned")));
				});
			}
			finally {
				Security.CurUser=_userodWas;
			}
			return result;
		}

		private void CheckGrid(int countUnassigned,Func<Form> funcNew,string load,Func<object,long> funcPatNum,Action<Form>? actionChoose=null) {
			CheckGridRows(countUnassigned,funcNew,load,funcPatNum,actionChoose);
			SetNoClinic(-1);
			try {
				CheckGridRows(countUnassigned,funcNew,load,funcPatNum,actionChoose);
			}
			finally {
				SetNoClinic(0);
			}
		}

		private void CheckGridRows(int countUnassigned,Func<Form> funcNew,string load,Func<object,long> funcPatNum,Action<Form>? actionChoose) {
			Assert.AreEqual((ALL,countUnassigned),GetGrid(_userodWas,funcNew,load,funcPatNum,actionChoose));
			Assert.AreEqual((LIMITED,countUnassigned),GetGrid(_userodLimited,funcNew,load,funcPatNum,actionChoose),"limited");
			Assert.AreEqual((LIMITED_NONE,countUnassigned),GetGrid(_userodLimitedNone,funcNew,load,funcPatNum,actionChoose),"limited, without a clinic");
		}

		private static long GetPatNumOfRow(object tag) {
			return PIn.Long(((DataRow)tag)["PatNum"].ToString());
		}

		[TestMethod]
		public void ReportsInAWindow_ProceduresOverpaid_IncompleteNotes_TreatmentFinder() {
			foreach(string name in ALL.Split(' ')) {
				long patNum=_dictPatients[name].PatNum;
				Payment payment=PaymentT.MakePaymentNoSplits(patNum,150,DateTime.Today);
				PaySplitT.CreateSplit(_dictClinicNums[name],patNum,payment.PayNum,0,DateTime.Today,_dictProcedures[name].ProcNum,_dictProvNums[name],150,0,datePay:DateTime.Today);
				Procedure procedure=ProcedureT.CreateProcedure(_dictPatients[name],_procCode,ProcStat.TP,"",80,DateTime.Today);
				Set("procedurelog","ProcNum",procedure.ProcNum,name);
				DataCore.NonQ("UPDATE procedurelog SET DateTP="+POut.Date(DateTime.Today)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
			}
			CheckGrid(1,() => new FormRpProcOverpaid(),"FormProcOverpaid_Load",GetPatNumOfRow);
			CheckGrid(0,() => new FormRpProcNote(new Control()),"FormRpProcNote_Load",x => PIn.Long(x.ToString()),
				form => WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkNoNotes").Checked=true);
			foreach(bool useTreatingProvider in new[] { false,true }) {
				CheckGrid(1,() => new FormRpTreatmentFinder(),"FormRpTreatmentFinder_Load",GetPatNumOfRow,form => {
					WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkIncludeNoIns").Checked=true;
					WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkUseTreatingProvider").Checked=useTreatingProvider;
				});
			}
		}

		[TestMethod]
		public void OutstandingInsuranceClaims() {
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(_lName).CarrierNum);
			foreach(string name in ALL.Split(' ')) {
				InsSub insSub=InsSubT.CreateInsSub(_dictPatients[name].PatNum,insPlan.PlanNum);
				Claim claim=new Claim { PatNum=_dictPatients[name].PatNum,PlanNum=insPlan.PlanNum,InsSubNum=insSub.InsSubNum,ClaimStatus="S",ClaimType="P",DateSent=DateTime.Today.AddDays(-60),
					DateSentOrig=DateTime.Today.AddDays(-60),DateService=DateTime.Today.AddDays(-60),ClaimFee=100 };//the window begins with claims older than 30 days
				Claims.Insert(claim);
				Set("claim","ClaimNum",claim.ClaimNum,name,"ProvTreat");
			}
			CheckGrid(0,() => new FormRpOutstandingIns(),"FormRpOutIns_Load",x => ((RpOutstandingIns.OutstandingInsClaim)x).PatNum);
		}

		[TestMethod]
		public void WhatHasNoProviderOrClinic_IsNamed() {
			DataTable table=new DataTable();
			table.Columns.Add("Abbr");
			table.Columns.Add("Clinic");
			table.Rows.Add("doc",DBNull.Value);
			table.Rows.Add("","North");
			ReportsComplex.SetUnassigned(table,"Abbr","Clinic","Missing");
			Assert.AreEqual("doc|Unassigned; Unassigned|North",string.Join("; ",table.Rows.Cast<DataRow>().Select(x => string.Join("|",x.ItemArray))));
		}

		[TestMethod]
		public void ClinicsOfAll_AreWithoutOneFirst_AndHiddenOnesLast() {
			List<Clinic> listClinics=Clinics.GetClinicsOfAll(_userodLimited,"Unassigned");
			CollectionAssert.AreEqual(new[] { 0,_dictClinicNums["Own"],_dictClinicNums["Hid"] },listClinics.Select(x => x.ClinicNum).ToArray());
			Assert.AreEqual("Unassigned",listClinics[0].Abbr);
			Assert.AreEqual("",listClinics[0].Description);
			CollectionAssert.AreEqual(new[] { 0L },Clinics.GetClinicsOfAll(_userodLimitedNone,"Unassigned").Select(x => x.ClinicNum).ToArray());
			CollectionAssert.IsSubsetOf(_dictClinicNums.Values,Clinics.GetClinicsOfAll(_userodWas,"Unassigned").Select(x => x.ClinicNum).ToArray());
		}
	}
}
