// HIDDEN-VALUES (docs/port-notes/HIDDEN-VALUES.md): a row whose stored choice was hidden since (a definition, an employee, a fee schedule, a provider, a claim form) keeps it when its window
// is opened and saved, and takes another one when the person chooses it. The windows are built in memory on a scratch database and never shown. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using BERATests;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public partial class HiddenValuesDbTests {
		private const string HIDDEN=" (hidden)";
		private static int _count;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;//recalls and dunning messages write this database, as the API would
		}

		[TestCleanup]
		public void TestCleanup() {
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=null;
		}

		#region Helpers
		private static string Unique(string name) {
			return name+" "+(++_count)+Guid.NewGuid().ToString("N").Substring(0,5);
		}

		///<summary>A definition that was hidden after it was used, and one that is shown.</summary>
		private static (Def Hidden,Def Other) MakeDefs(DefCat defCat,string value="") {
			Def defHidden=DefT.CreateDefinition(defCat,Unique("Former"),value,isHidden:true);
			Def defOther=DefT.CreateDefinition(defCat,Unique("Current"),value);
			Cache.Refresh(InvalidType.Defs);
			return (defHidden,defOther);
		}

		private static Patient NewPatient() {
			return PatientT.CreatePatient(suffix:"Hidden",lName:"Sample",fName:"Jane",priProvNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
		}

		///<summary>What a combo box or a list box shows as chosen. A list box never shows the text of SetSelectedKey, only its rows.</summary>
		private static string Shown(object window,string name) {
			dynamic control=WindowRig.Get<object>(window,name);
			if(control.SelectedIndex>=0) {
				return control.Items.GetTextShowingAt(control.SelectedIndex);
			}
			return control is OpenPmsDental.UI.ComboBox ? WindowRig.Get<string>(control,"_overrideText") : "";
		}

		private static void Pick(object window,string name,string text) {
			dynamic control=WindowRig.Get<object>(window,name);
			for(int i=0;i<control.Items.Count;i++) {
				if(control.Items.GetTextShowingAt(i)==text) {
					control.SelectedIndex=i;
					return;
				}
			}
			Assert.Fail(text+" is not in "+name);
		}

		///<summary>Opens the window, does what the test says, saves, and asserts that nothing was asked and that the window took it.</summary>
		private static void OpenAndSave(Func<Form> funcMake,string methodLoad,Action<Form> action,string methodSave="butSave_Click") {
			DialogResult dialogResult=DialogResult.None;
			List<string> listMessages=WindowRig.Run(() => {
				using Form form=funcMake();
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				WindowRig.Call(form,methodLoad);
				action(form);
				WindowRig.Call(form,methodSave);
				dialogResult=form.DialogResult;
			});
			Assert.AreEqual("",string.Join(" | ",listMessages));
			Assert.AreEqual(DialogResult.OK,dialogResult);
		}

		private static void WithPrefs(Action action,params (PrefName PrefName,string Value)[] arrayPrefs) {
			List<(PrefName PrefName,string Value)> listWas=arrayPrefs.Select(x => (x.PrefName,PrefC.GetString(x.PrefName))).ToList();
			try {
				foreach((PrefName prefName,string value) in arrayPrefs) {
					Prefs.UpdateString(prefName,value);
				}
				action();
			}
			finally {
				foreach((PrefName prefName,string value) in listWas) {
					Prefs.UpdateString(prefName,value);
				}
			}
		}

		///<summary>A sent claim of one completed procedure, whose claim procedure has this tracking.</summary>
		private static (Patient Patient,Claim Claim,long ClaimProcNum,Procedure Procedure) MakeClaim(long defNumTracking=0) {
			Patient patient=NewPatient();
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,Unique("Example Carrier"));
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7401",ProcStat.C,"",100,DateTime.Today.AddDays(-3),provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			Claim claim=ClaimT.CreateClaim(new List<Procedure> { procedure },insuranceInfo,"P","HID"+(++_count)+Guid.NewGuid().ToString("N").Substring(0,6));
			ClaimProc claimProc=ClaimProcs.RefreshForClaim(claim.ClaimNum).Single();
			ClaimProc claimProcOld=claimProc.Copy();
			claimProc.FeeBilled=100;
			claimProc.ClaimPaymentTracking=defNumTracking;
			ClaimProcs.Update(claimProc,claimProcOld);
			Claim claimOld=claim.Copy();
			claim.ClaimFee=100;
			claim.ClaimStatus="S";
			claim.DateSent=DateTime.Today.AddDays(-2);
			Claims.Update(claim,claimOld);
			return (patient,Claims.GetClaim(claim.ClaimNum),claimProc.ClaimProcNum,procedure);
		}

		private static ClaimProc GetClaimProc(long claimProcNum) {
			return ClaimProcs.GetOneClaimProc(claimProcNum);
		}
		#endregion Helpers

		#region The controls
		///<summary>The list box adds the hidden entry it is given, with "(hidden)"; of one that is gone it keeps the key; cleared, it gives none.</summary>
		[TestMethod]
		public void ListBox_AHiddenEntry_IsShownAndKept() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.BillingTypes);
			WindowRig.Run(() => {
				using OpenPmsDental.UI.ListBox listBox=new OpenPmsDental.UI.ListBox();
				listBox.Items.AddList(new List<Def> { defOther },x => x.ItemName);
				listBox.SetSelectedDefNum(DefCat.BillingTypes,defHidden.DefNum);
				Assert.AreEqual((2,1,defHidden.ItemName+HIDDEN),(listBox.Items.Count,listBox.SelectedIndex,listBox.Items.GetTextShowingAt(1)));
				Assert.AreEqual(defHidden.DefNum,listBox.GetSelectedDefNum());
				listBox.SetSelectedDefNum(DefCat.BillingTypes,defHidden.DefNum);
				Assert.AreEqual(2,listBox.Items.Count,"Added once.");
				listBox.SetSelectedDefNum(DefCat.BillingTypes,987654321);
				Assert.AreEqual((-1,987654321L),(listBox.SelectedIndex,listBox.GetSelectedDefNum()),"One that is gone is still what is stored.");
				listBox.SelectedIndex=-1;
				Assert.AreEqual(0L,listBox.GetSelectedDefNum());
			});
		}

		///<summary>A combo box that was cleared gave the number that it had been given before.</summary>
		[TestMethod]
		public void ComboBox_Cleared_GivesNothing() {
			(Def defHidden,Def _)=MakeDefs(DefCat.BillingTypes);
			WindowRig.Run(() => {
				using OpenPmsDental.UI.ComboBox comboBox=new OpenPmsDental.UI.ComboBox();
				comboBox.SetSelectedDefNum(defHidden.DefNum);
				Assert.AreEqual(defHidden.DefNum,comboBox.GetSelectedDefNum());
				comboBox.SelectedIndex=-1;
				Assert.AreEqual(0L,comboBox.GetSelectedDefNum());
			});
		}
		#endregion The controls

		#region Money and insurance
		private static Benefit EditBenefit(long covCatNum,Action<Form> action) {
			Benefit benefit=new Benefit { PlanNum=1,CovCatNum=covCatNum,BenefitType=InsBenefitType.CoInsurance,Percent=50,MonetaryAmt=-1,TimePeriod=BenefitTimePeriod.CalendarYear };
			OpenAndSave(() => new FormBenefitEdit(0,1) { BenefitCur=benefit },"FormBenefitEdit_Load",form => {
				action(form);
				WindowRig.Get<Control>(form,"textPercent").Text="60";
			});
			Assert.AreEqual(60,benefit.Percent);
			return benefit;
		}

		///<summary>The worst: without its category the 50% was the whole plan's.</summary>
		[TestMethod]
		public void Benefit_KeepsItsHiddenCategory() {
			CovCat covCat=CovCatT.CreateCovCat(Unique("Former"),isHidden:true);
			CovCat covCatOther=CovCatT.CreateCovCat(Unique("Current"));
			Assert.AreEqual(covCat.CovCatNum,EditBenefit(covCat.CovCatNum,form => {
				Assert.AreEqual(covCat.Description+HIDDEN,Shown(form,"listCategory"));
				StringAssert.Contains(WindowRig.Get<Control>(form,"labelPreview").Text,covCat.Description,"The line that says what is saved.");
			}).CovCatNum);
			Assert.AreEqual(987654321L,EditBenefit(987654321,form => { }).CovCatNum,"A category that is gone does not make it the whole plan's either.");
			Assert.AreEqual(covCatOther.CovCatNum,EditBenefit(covCat.CovCatNum,form => Pick(form,"listCategory",covCatOther.Description)).CovCatNum);
			Assert.AreEqual(0L,EditBenefit(covCat.CovCatNum,form => Pick(form,"listCategory","None")).CovCatNum,"Chosen, it is the whole plan's.");
			Assert.AreEqual(0L,EditBenefit(0,form => Assert.AreEqual("None",Shown(form,"listCategory"))).CovCatNum);
		}

		private static string EditRepeatCharge(string unearnedTypes,Action<OpenPmsDental.UI.ComboBox> action) {
			Patient patient=NewPatient();
			ProcedureCodeT.CreateProcCode("Z7402");
			RepeatCharge repeatCharge=RepeatChargeT.CreateRepeatCharge(patient.PatNum,"Z7402",25);
			repeatCharge.UsePrepay=true;
			repeatCharge.UnearnedTypes=unearnedTypes;
			RepeatCharges.Update(repeatCharge);
			OpenAndSave(() => new FormRepeatChargeEdit(repeatCharge),"FormRepeatChargeEdit_Load",form => {
				action(WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboUnearnedTypes"));
				WindowRig.Get<Control>(form,"textChargeAmt").Text="30";
			});
			RepeatCharge repeatChargeStored=RepeatCharges.Refresh(patient.PatNum).Single();
			Assert.AreEqual(30,repeatChargeStored.ChargeAmt);
			return repeatChargeStored.UnearnedTypes;
		}

		///<summary>Without its one unearned type the charge took from every prepayment: "" is all types.</summary>
		[TestMethod]
		public void RepeatingCharge_KeepsItsHiddenUnearnedTypes() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.PaySplitUnearnedType);
			Def defNotOnAccount=DefT.CreateDefinition(DefCat.PaySplitUnearnedType,Unique("Not shown"),"X");
			Cache.Refresh(InvalidType.Defs);
			string stored=defHidden.DefNum+","+defNotOnAccount.DefNum;
			Assert.AreEqual(stored,string.Join(",",EditRepeatCharge(stored,comboBox => Assert.AreEqual(defHidden.ItemName+HIDDEN+", "+defNotOnAccount.ItemName,comboBox.GetStringSelectedItems())).Split(',')
				.OrderBy(x => x==defHidden.DefNum.ToString() ? 0 : 1)));
			Assert.AreEqual("987654321",EditRepeatCharge("987654321",comboBox => { }),"A type that is gone is not all types.");
			Assert.AreEqual(defOther.DefNum.ToString(),EditRepeatCharge(defHidden.DefNum.ToString(),comboBox => {
				comboBox.SetAll(false);
				comboBox.SetSelected(comboBox.Items.GetAll<Def>().FindIndex(x => x.DefNum==defOther.DefNum),true);
			}));
			Assert.AreEqual("",EditRepeatCharge("",comboBox => Assert.IsTrue(comboBox.IsAllSelected)));
		}

		private static long EditDunning(long billingType,Action<Form> action) {
			Dunning dunning=new Dunning { BillingType=billingType,DunMessage="Please call us.",MessageBold="",EmailSubject="",EmailBody="" };
			Dunnings.Insert(dunning);
			OpenAndSave(() => new FormDunningEdit(dunning),"FormDunningEdit_Load",action);
			return PIn.Long(DataCore.GetScalar("SELECT BillingType FROM dunning WHERE DunningNum="+POut.Long(dunning.DunningNum)));
		}

		///<summary>Without its billing type the message was for all of them, on every statement.</summary>
		[TestMethod]
		public void DunningMessage_KeepsItsHiddenBillingType() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.BillingTypes);
			Assert.AreEqual(defHidden.DefNum,EditDunning(defHidden.DefNum,form => Assert.AreEqual(defHidden.ItemName+HIDDEN,Shown(form,"listBillType"))));
			Assert.AreEqual(987654321L,EditDunning(987654321,form => { }));
			Assert.AreEqual(defOther.DefNum,EditDunning(defHidden.DefNum,form => Pick(form,"listBillType",defOther.ItemName)));
			Assert.AreEqual(0L,EditDunning(0,form => Assert.AreEqual("all",Shown(form,"listBillType"))));
		}
		#endregion Money and insurance

		#region Claims
		private static ClaimForm MakeClaimForm(bool isHidden) {
			ClaimForm claimForm=new ClaimForm { Description=Unique(isHidden ? "Former form" : "Current form"),IsHidden=isHidden,FontName="Arial",FontSize=9,Items=new List<ClaimFormItem>() };
			ClaimForms.Insert(claimForm,includeClaimFormItems:false);
			ClaimForms.RefreshCache();
			return claimForm;
		}

		private static long EditClaim(long claimFormNum,Action<Form> action) {
			(Patient patient,Claim claim,long _,Procedure _)=MakeClaim();
			Claim claimOld=claim.Copy();
			claim.ClaimForm=claimFormNum;
			Claims.Update(claim,claimOld);
			OpenAndSave(() => new FormClaimEdit(Claims.GetClaim(claim.ClaimNum),patient,Patients.GetFamily(patient.PatNum)),"FormClaimEdit_Load",form => {
				action(form);
				WindowRig.Get<Control>(form,"textNote").Text="Changed";
			});
			Claim claimStored=Claims.GetClaim(claim.ClaimNum);
			Assert.AreEqual("Changed",claimStored.ClaimNote);
			return claimStored.ClaimForm;
		}

		[TestMethod]
		public void Claim_KeepsItsHiddenClaimForm() {
			ClaimForm claimForm=MakeClaimForm(isHidden:true);
			ClaimForm claimFormOther=MakeClaimForm(isHidden:false);
			Assert.AreEqual(claimForm.ClaimFormNum,EditClaim(claimForm.ClaimFormNum,form => Assert.AreEqual(claimForm.Description+HIDDEN,Shown(form,"comboClaimForm"))));
			Assert.AreEqual(claimFormOther.ClaimFormNum,EditClaim(claimForm.ClaimFormNum,form => Pick(form,"comboClaimForm",claimFormOther.Description)));
			Assert.AreEqual(0L,EditClaim(claimForm.ClaimFormNum,form => Pick(form,"comboClaimForm","None")));
		}

		private static long EditClaimProc(long defNumTracking,Action<Form> action) {
			(Patient patient,Claim _,long claimProcNum,Procedure _)=MakeClaim(defNumTracking);
			Family family=Patients.GetFamily(patient.PatNum);
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
			List<ClaimProcHist> listClaimProcHistsLoop=new List<ClaimProcHist>();
			OpenAndSave(() => new FormClaimProc(GetClaimProc(claimProcNum),null,family,patient,InsPlans.RefreshForSubList(listInsSubs),new List<ClaimProcHist>(),ref listClaimProcHistsLoop,
				PatPlans.Refresh(patient.PatNum),true,listInsSubs),"FormClaimProcEdit_Load",form => {
				action(form);
				WindowRig.Get<Control>(form,"textRemarks").Text="Changed";
			});
			ClaimProc claimProc=GetClaimProc(claimProcNum);
			Assert.AreEqual("Changed",claimProc.Remarks);
			return claimProc.ClaimPaymentTracking;
		}

		[TestMethod]
		public void ClaimProcedure_KeepsItsHiddenPaymentTracking() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.ClaimPaymentTracking);
			Assert.AreEqual(defHidden.DefNum,EditClaimProc(defHidden.DefNum,form => Assert.AreEqual(defHidden.ItemName+HIDDEN,Shown(form,"comboPayTracker"))));
			Assert.AreEqual(defOther.DefNum,EditClaimProc(defHidden.DefNum,form => Pick(form,"comboPayTracker",defOther.ItemName)));
			Assert.AreEqual(0L,EditClaimProc(0,form => Assert.AreEqual("None",Shown(form,"comboPayTracker"))));
		}

		///<summary>Chooses in the list of a grid's cell, as a person does.</summary>
		private static void PickInCell(GridOD gridOD,string heading,int row,string text) {
			int col=gridOD.Columns.ToList().FindIndex(x => x.Heading==heading);
			gridOD.ListGridRows[row].Cells[col].Text=text;
			gridOD.ListGridRows[row].Cells[col].ComboSelectedIndex=gridOD.Columns[col].ListDisplayStrings.IndexOf(text);
		}

		private static string CellText(GridOD gridOD,string heading,int row) {
			return gridOD.ListGridRows[row].Cells[gridOD.Columns.ToList().FindIndex(x => x.Heading==heading)].Text;
		}

		private static void WithPayTracking(Action action) {
			bool isShownWas=PrefC.GetBool(PrefName.ClaimEditShowPayTracking);
			Prefs.UpdateBool(PrefName.ClaimEditShowPayTracking,true);
			try {
				action();
			}
			finally {
				Prefs.UpdateBool(PrefName.ClaimEditShowPayTracking,isShownWas);
			}
		}

		private static long PayByProcedure(long defNumTracking,Action<GridOD> action) {
			(Patient patient,Claim _,long claimProcNum,Procedure procedure)=MakeClaim(defNumTracking);
			Family family=Patients.GetFamily(patient.PatNum);
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
			ClaimProc claimProc=GetClaimProc(claimProcNum);
			BlueBookEstimateData blueBookEstimateData=new BlueBookEstimateData(InsPlans.RefreshForSubList(listInsSubs),listInsSubs,PatPlans.Refresh(patient.PatNum),new List<Procedure> { procedure },new List<SubstitutionLink>());
			OpenAndSave(() => new FormClaimPayTotal(patient,family,InsPlans.RefreshForSubList(listInsSubs),PatPlans.Refresh(patient.PatNum),listInsSubs,blueBookEstimateData) { ClaimProcArray=new[] { claimProc } },
				"FormClaimPayTotal_Load",form => action(WindowRig.Get<GridOD>(form,"gridMain")));
			return claimProc.ClaimPaymentTracking;
		}

		[TestMethod]
		public void PaymentByProcedure_KeepsAHiddenPaymentTracking() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.ClaimPaymentTracking);
			WithPayTracking(() => {
				Assert.AreEqual(defHidden.DefNum,PayByProcedure(defHidden.DefNum,gridOD => Assert.AreEqual(defHidden.ItemName+HIDDEN,CellText(gridOD,"Pay Tracking",0))));
				Assert.AreEqual(defOther.DefNum,PayByProcedure(defHidden.DefNum,gridOD => PickInCell(gridOD,"Pay Tracking",0,defOther.ItemName)));
				Assert.AreEqual(0L,PayByProcedure(defHidden.DefNum,gridOD => PickInCell(gridOD,"Pay Tracking",0,"None")));
				Assert.AreEqual(0L,PayByProcedure(0,gridOD => { }));
			});
		}

		private static long PayFromEra(long defNumTracking,Action<GridOD> action) {
			(Patient patient,Claim claim,long claimProcNum,Procedure procedure)=MakeClaim(defNumTracking);
			string text=Era835Builder.Build(claim.ClaimIdentifier,patient.LName,patient.FName,procedure.ProcDate,new List<Era835Line> { new Era835Line("Z7401",100,80,procedure.ProcNum,("CO","45",20m)) });
			Etrans etrans=EtransT.Insert835Etrans(text,DateTime.Now);
			X835 x835=EtransT.Construct835(etrans,text,new List<ODTuple<Patient,long>> { new ODTuple<Patient,long>(patient,claim.ClaimNum) },out List<Etrans835Attach> _);
			Family family=Patients.GetFamily(patient.PatNum);
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaim(claim.ClaimNum);
			WindowRig.Run(() => {
				using FormEtrans835ClaimPay formEtrans835ClaimPay=new FormEtrans835ClaimPay(x835,x835.ListClaimsPaid[0],claim,patient,family,InsPlans.RefreshForSubList(listInsSubs),
					PatPlans.Refresh(patient.PatNum),listInsSubs,isSupplementalPay:false) { ListClaimProcs=listClaimProcs };
				Assert.AreNotEqual(IntPtr.Zero,formEtrans835ClaimPay.Handle);
				WindowRig.Call(formEtrans835ClaimPay,"FormEtrans835ClaimPay_Load");
				action(WindowRig.Get<GridOD>(formEtrans835ClaimPay,"gridPayments"));
				WindowRig.Call(formEtrans835ClaimPay,"SaveGridChanges");
			});
			return listClaimProcs.Single(x => x.ClaimProcNum==claimProcNum).ClaimPaymentTracking;
		}

		[TestMethod]
		public void EraPayment_KeepsAHiddenPaymentTracking() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.ClaimPaymentTracking);
			WithPayTracking(() => {
				Assert.AreEqual(defHidden.DefNum,PayFromEra(defHidden.DefNum,gridOD => Assert.AreEqual(defHidden.ItemName+HIDDEN,CellText(gridOD,"Pay Tracking",0))));
				Assert.AreEqual(defOther.DefNum,PayFromEra(defHidden.DefNum,gridOD => PickInCell(gridOD,"Pay Tracking",0,defOther.ItemName)));
				Assert.AreEqual(0L,PayFromEra(defHidden.DefNum,gridOD => PickInCell(gridOD,"Pay Tracking",0,"None")));
			});
		}
		#endregion Claims

		#region Appointments and treatment
		private static long EditAppointment(long employeeNum,Action<Form> action) {
			Patient patient=NewPatient();
			Operatory operatory=OperatoryT.CreateOperatory(Unique("Op"),Unique("Op"),provDentist:PrefC.GetLong(PrefName.PracticeDefaultProv));
			Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(1).AddHours(9),operatory.OperatoryNum,PrefC.GetLong(PrefName.PracticeDefaultProv));
			Appointment appointmentOld=appointment.Copy();
			appointment.Assistant=employeeNum;
			Appointments.Update(appointment,appointmentOld);
			WithPrefs(() => OpenAndSave(() => new FormApptEdit(appointment.AptNum),"FormApptEdit_Load",form => {
				action(form);
				WindowRig.Get<Control>(form,"textNote").Text="Changed";
			}),(PrefName.ApptsRequireProc,"0"));
			Appointment appointmentStored=Appointments.GetOneApt(appointment.AptNum);
			Assert.AreEqual("Changed",appointmentStored.Note);
			return appointmentStored.Assistant;
		}

		///<summary>The most common one: any later save of an appointment took a former employee off it.</summary>
		[TestMethod]
		public void Appointment_KeepsAnAssistantWhoWasHiddenSince() {
			Employee employee=EmployeeT.CreateEmployee(Unique("Former"),"Sample");
			DataCore.NonQ("UPDATE employee SET IsHidden=1 WHERE EmployeeNum="+POut.Long(employee.EmployeeNum));
			Employee employeeOther=EmployeeT.CreateEmployee(Unique("Current"),"Sample");
			Employees.RefreshCache();
			Assert.AreEqual(employee.EmployeeNum,EditAppointment(employee.EmployeeNum,form => Assert.AreEqual(employee.FName+HIDDEN,Shown(form,"comboAssistant"))));
			Assert.AreEqual(employeeOther.EmployeeNum,EditAppointment(employee.EmployeeNum,form => Pick(form,"comboAssistant",employeeOther.FName)));
			Assert.AreEqual(0L,EditAppointment(employee.EmployeeNum,form => Pick(form,"comboAssistant","None")));
		}

		private static long EditBlockout(long blockoutType,Action<Form> action,bool isListGiven) {
			Operatory operatory=OperatoryT.CreateOperatory(Unique("Op"),Unique("Op"));
			Schedule schedule=ScheduleT.CreateSchedule(DateTime.Today.AddDays(5+(++_count)),TimeSpan.FromHours(9),TimeSpan.FromHours(10),ScheduleType.Blockout,blockoutType:blockoutType,
				listOpNums:new List<long> { operatory.OperatoryNum });
			List<Def>? listDefs=isListGiven ? Defs.GetDefsForCategory(DefCat.BlockoutTypes,true) : null;//as the Appointments module gives it
			OpenAndSave(() => new FormScheduleBlockEdit(schedule,0,listDefs),"FormScheduleBlockEdit_Load",form => {
				action(form);
				WindowRig.Get<Control>(form,"textNote").Text="Changed";
			});
			Assert.AreEqual("Changed",DataCore.GetScalar("SELECT Note FROM schedule WHERE ScheduleNum="+POut.Long(schedule.ScheduleNum)));
			return PIn.Long(DataCore.GetScalar("SELECT BlockoutType FROM schedule WHERE ScheduleNum="+POut.Long(schedule.ScheduleNum)));
		}

		///<summary>It became a blockout of the list's first type.</summary>
		[TestMethod]
		public void Blockout_KeepsItsHiddenType() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.BlockoutTypes);
			foreach(bool isListGiven in new[] { true,false }) {
				Assert.AreEqual(defHidden.DefNum,EditBlockout(defHidden.DefNum,form => Assert.AreEqual(defHidden.ItemName+HIDDEN,Shown(form,"listType")),isListGiven));
			}
			Assert.AreEqual(defOther.DefNum,EditBlockout(defHidden.DefNum,form => Pick(form,"listType",defOther.ItemName),true));
		}

		private static ProcTP EditRowOfSavedPlan(long priority,Action<Form> action) {
			Patient patient=NewPatient();
			TreatPlan treatPlan=new TreatPlan { PatNum=patient.PatNum,DateTP=DateTime.Today,Heading="Plan",Note="",TPStatus=TreatPlanStatus.Saved };
			TreatPlans.Insert(treatPlan);
			ProcTP procTP=new ProcTP { TreatPlanNum=treatPlan.TreatPlanNum,PatNum=patient.PatNum,Priority=priority,ProcCode="D2391",Descript="Filling",FeeAmt=100,FeeAllowed=-1 };
			ProcTPs.InsertOrUpdate(procTP,true);
			OpenAndSave(() => new FormProcTPEdit(procTP,DateTime.Today,isSigned:false),"FormProcTPEdit_Load",form => {
				action(form);
				WindowRig.Get<Control>(form,"textDx").Text="K02.9";
			});
			ProcTP procTPStored=ProcTPs.RefreshForTP(treatPlan.TreatPlanNum).Single();
			Assert.AreEqual("K02.9",procTPStored.Dx);
			return procTPStored;
		}

		[TestMethod]
		public void RowOfASavedPlan_KeepsItsHiddenPriority() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.TxPriorities);
			Assert.AreEqual(defHidden.DefNum,EditRowOfSavedPlan(defHidden.DefNum,form => Assert.AreEqual(defHidden.ItemName+HIDDEN,Shown(form,"comboPriority"))).Priority);
			Assert.AreEqual(defOther.DefNum,EditRowOfSavedPlan(defHidden.DefNum,form => Pick(form,"comboPriority",defOther.ItemName)).Priority);
			Assert.AreEqual(0L,EditRowOfSavedPlan(defHidden.DefNum,form => Pick(form,"comboPriority","none")).Priority);
		}
		#endregion Appointments and treatment

		#region Setup
		private static Provider EditProvider(long feeSchedNum,Action<Form> action) {
			long provNum=ProviderT.CreateProvider(Unique("P").Replace(" ",""),"Former","Sample",feeSchedNum,isHidden:true);
			Providers.RefreshCache();
			OpenAndSave(() => new FormProvEdit { ProviderCur=Providers.GetProv(provNum).Copy() },"FormProvEdit_Load",form => {
				action(form);
				WindowRig.Get<Control>(form,"textSuffix").Text="DDS";
			});
			Providers.RefreshCache();
			Provider provider=Providers.GetProv(provNum);
			Assert.AreEqual("DDS",provider.Suffix);
			return provider;
		}

		///<summary>It became the list's first fee schedule. A hidden provider does not stop a fee schedule from being hidden.</summary>
		[TestMethod]
		public void Provider_KeepsTheHiddenFeeSchedule() {
			FeeSched feeSched=FeeSchedT.GetNewFeeSched(FeeScheduleType.Normal,Unique("Former"),isHidden:true);
			FeeSched feeSchedOther=FeeSchedT.GetNewFeeSched(FeeScheduleType.Normal,Unique("Current"));
			FeeScheds.RefreshCache();
			Assert.AreEqual(feeSched.FeeSchedNum,EditProvider(feeSched.FeeSchedNum,form => Assert.AreEqual(feeSched.Description+HIDDEN,Shown(form,"listFeeSched"))).FeeSched);
			Assert.AreEqual(feeSchedOther.FeeSchedNum,EditProvider(feeSched.FeeSchedNum,form => Pick(form,"listFeeSched",feeSchedOther.Description)).FeeSched);
			Assert.AreEqual(0L,EditProvider(0,form => { }).FeeSched,"None stored stays none; only a new provider starts with the first.");
		}

		private static void EditPractice(Action<Form> action) {
			OpenAndSave(() => new FormPractice(),"FormPractice_Load",action);
		}

		///<summary>The default provider became the list's first one, although the window showed the right name; and with a hidden insurance billing provider the window could not be saved.</summary>
		[TestMethod]
		public void PracticeInfo_KeepsHiddenProviders() {
			long provNumWas=PrefC.GetLong(PrefName.PracticeDefaultProv);
			long provNumBillingWas=PrefC.GetLong(PrefName.InsBillingProv);
			FeeSched feeSched=FeeSchedT.GetNewFeeSched(FeeScheduleType.Normal,Unique("Fees"));
			long provNum=ProviderT.CreateProvider(Unique("H").Replace(" ",""),"Former","Sample",feeSched.FeeSchedNum,isHidden:true);
			long provNumOther=ProviderT.CreateProvider(Unique("C").Replace(" ",""),"Current","Sample",feeSched.FeeSchedNum);
			Providers.RefreshCache();
			try {
				Prefs.UpdateLong(PrefName.PracticeDefaultProv,provNum);
				Prefs.UpdateLong(PrefName.InsBillingProv,provNum);
				EditPractice(form => StringAssert.EndsWith(Shown(form,"comboProv"),HIDDEN));
				Assert.AreEqual((provNum,provNum),(PrefC.GetLong(PrefName.PracticeDefaultProv),PrefC.GetLong(PrefName.InsBillingProv)));
				EditPractice(form => {
					WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboProv").SetSelectedProvNum(provNumOther);
					WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboInsBillingProv").SetSelectedProvNum(provNumOther);
				});
				Assert.AreEqual((provNumOther,provNumOther),(PrefC.GetLong(PrefName.PracticeDefaultProv),PrefC.GetLong(PrefName.InsBillingProv)));
			}
			finally {
				Prefs.UpdateLong(PrefName.PracticeDefaultProv,provNumWas);
				Prefs.UpdateLong(PrefName.InsBillingProv,provNumBillingWas);
			}
		}

		private static (long Category,List<long> AutoCodes) EditProcButton(long category,long autoCodeNum,Action<Form> action) {
			ProcButton procButton=ProcButtonT.CreateProcButton(category,Unique("Button"));
			ProcButtonItemT.CreateProcButtonItem(autoCodeNum,procButton.ProcButtonNum,isAutoCode:true);
			ProcButtonItems.RefreshCache();
			OpenAndSave(() => new FormProcButtonEdit(procButton),"FormChartProcedureEntryEdit_Load",form => {
				action(form);
				WindowRig.Get<Control>(form,"textDescript").Text+="b";
			});
			ProcButtons.RefreshCache();
			ProcButtonItems.RefreshCache();
			ProcButton procButtonStored=ProcButtons.GetWhere(x => x.ProcButtonNum==procButton.ProcButtonNum).Single();
			StringAssert.EndsWith(procButtonStored.Description,"b");
			return (procButtonStored.Category,ProcButtonItems.GetAutoListForButton(procButton.ProcButtonNum).ToList());
		}

		///<summary>It went to the list's first category and lost its hidden auto codes.</summary>
		[TestMethod]
		public void ProcedureButton_KeepsItsHiddenCategoryAndAutoCodes() {
			(Def defHidden,Def defOther)=MakeDefs(DefCat.ProcButtonCats);
			AutoCode autoCode=AutoCodeT.CreateAutoCode(Unique("Former"));
			AutoCodeItemT.CreateAutoCodeItem(autoCode.AutoCodeNum,ProcedureCodeT.CreateProcCode("Z7403").CodeNum);
			DataCore.NonQ("UPDATE autocode SET IsHidden=1 WHERE AutoCodeNum="+POut.Long(autoCode.AutoCodeNum));
			Cache.Refresh(InvalidType.AutoCodes);
			(long category,List<long> listAutoCodeNums)=EditProcButton(defHidden.DefNum,autoCode.AutoCodeNum,form => {
				Assert.AreEqual(defHidden.ItemName+HIDDEN,Shown(form,"comboCategory"));
				Assert.AreEqual(autoCode.Description+HIDDEN,WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listAutoCodes").GetStringSelectedItems());
			});
			Assert.AreEqual(defHidden.DefNum,category);
			CollectionAssert.AreEqual(new List<long> { autoCode.AutoCodeNum },listAutoCodeNums);
			Assert.AreEqual(defOther.DefNum,EditProcButton(defHidden.DefNum,autoCode.AutoCodeNum,form => Pick(form,"comboCategory",defOther.ItemName)).Category);
		}
		#endregion Setup
	}
}
