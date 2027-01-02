using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api.PreferencesArea;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormFinanceCharges : FormODBase {
		///<summary>MA-ROUTE-PREFS: the settings as this window showed them.</summary>
		private readonly PrefsShown _prefsShown=new PrefsShown();
		//private ArrayList ALPosIndices;
		private List<Def> _listDefsBillingType;
		///<summary>Filtered list of providers based on the current clinic--used to populate the Combo Box Providers.</summary>
		private List<Provider> _listProviders;
		private int _chargesAdded=0;
		private int _chargesProcessed=0;
		///<summary>Total of the charges created by the current run, for its Audit Trail entry. Charges are added on several threads; guarded by _lockCharges.</summary>
		private double _chargesTotal=0;
		private readonly object _lockCharges=new object();

		///<summary></summary>
		public FormFinanceCharges(){
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormFinanceCharges_Load(object sender, System.EventArgs e) {
			FinanceChargeAudit.LogOpened();
			if(PrefC.GetLong(PrefName.FinanceChargeAdjustmentType)==0){
				MsgBox.Show(this,"No finance charge adjustment type has been set.  Please go to Setup | Preferences | Account - General | Adjustments to fix this.");
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(PrefC.GetLong(PrefName.BillingChargeAdjustmentType)==0){
				MsgBox.Show(this,"No billing charge adjustment type has been set.  Please go to Setup | Preferences | Account - General | Adjustments to fix this.");
				DialogResult=DialogResult.Cancel;
				return;
			}
			_listDefsBillingType=Defs.GetDefsForCategory(DefCat.BillingTypes,true);
			if(_listDefsBillingType.Count==0){//highly unlikely that this would happen
				MsgBox.Show(this,"No billing types have been set up or are visible.");
				DialogResult=DialogResult.Cancel;
				return;
			}
		}

		///<summary>The following logic was moved into a Shown method, rather than a Load method, because the progress bar causes the 
		///window to popbehind FormOpenDental when in Load.</summary>
		private void FormFinanceCharges_Shown(object sender,EventArgs e) {
			if(!RunAgingEnterprise(true)) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			textDate.Text=DateTime.Today.ToShortDateString();		
			textAPR.MaxVal=100;
			textAPR.MinVal=0;
			textAPR.Text=PrefC.GetDoubleText(PrefName.FinanceChargeAPR);
			textBillingCharge.Text=PrefC.GetDoubleText(PrefName.BillingChargeAmount);
			for(int i=0;i<_listDefsBillingType.Count;i++) {
				listBillType.Items.Add(_listDefsBillingType[i].ItemName);
				listBillType.SetSelected(i);
			}
			string defaultChargeMethod = PrefC.GetString(PrefName.BillingChargeOrFinanceIsDefault);
			if (defaultChargeMethod == "Finance") {
				radioFinanceCharge.Checked = true;
				textDateLastRun.Text=GetDateTimeForDisplay(PrefC.GetDate(PrefName.FinanceChargeLastRun));
				textDateUndo.Text=GetDateTimeForDisplay(PrefC.GetDate(PrefName.FinanceChargeLastRun));
				textBillingCharge.ReadOnly=true;
				textBillingCharge.BackColor=System.Drawing.SystemColors.Control;
			}
			else if (defaultChargeMethod == "Billing") {
				radioBillingCharge.Checked = true;
				textDateLastRun.Text=GetDateTimeForDisplay(PrefC.GetDate(PrefName.BillingChargeLastRun));
				textDateUndo.Text=GetDateTimeForDisplay(PrefC.GetDate(PrefName.BillingChargeLastRun));
			}
			textAtLeast.Text=PrefC.GetDoubleText(PrefName.FinanceChargeAtLeast);
			textOver.Text=PrefC.GetDoubleText(PrefName.FinanceChargeOnlyIfOver);
			checkExcludeInsPending.Checked=PrefC.GetBool(PrefName.BillingExcludeInsPending);
			if(checkExcludeInsPending.Checked) {
				textDaysInsPendingExclude.Value=PrefC.GetInt(PrefName.BillingDaysExcludeInsPending);
			}
			else {
				textDaysInsPendingExclude.Value=0;
			}
			textExcludeNotBilledSince.Text=GetDateTimeForDisplay(GetFinanceBillingLastRun());
			comboSpecificProv.Items.AddProvsAbbr(Providers.GetProvsForClinic(Clinics.ClinicNum));
			comboSpecificProv.SelectedIndex=0;
			radioPatPriProv.Checked=true;
		}

		///<summary>Runs enterprise aging. Returns false if there are any errors while running aging. SP-STMT: a run of the OpenPMS API's Aging job
		///(AgingRunL); on load, aging done today is enough, after charges it runs again.</summary>
		private bool RunAgingEnterprise(bool isOnLoad=false) {
			return AgingRunL.RunAging(this,isOnLoad ? OpenPmsDentalBusiness.Api.AgingRunWhen.SkipWhenDoneToday : OpenPmsDentalBusiness.Api.AgingRunWhen.Always);
		}

		///<summary>Returns the short date time string version of the DateTime passed in, empty string if the year falls before 1880.</summary>
		private string GetDateTimeForDisplay(DateTime dateTime) {
			string strDateTime="";
			if(dateTime.Year>1880) {
				strDateTime=dateTime.ToShortDateString();
			}
			return strDateTime;
		}

		/// <summary>Gets an Aging List from the Finance/Billing Charges with the filter settings from the UI.</summary>
		private List<PatAging> GetFinanceBillingAgingList() {
			List<long> listSelectedBillTypes=listBillType.SelectedIndices.Select(x => _listDefsBillingType[x].DefNum).ToList();
			SerializableDictionary<long,PatAgingData> serializableDictionaryPatAgingData=AgingData.GetAgingData(isSinglePatient:false,includeChanged:true,
				checkExcludeInsPending.Checked,excludeIfUnsentProcs:false,isSuperBills:false,new List<long>(),daysExcludeInsPending:textDaysInsPendingExclude.Value);
			List<long> listPendingInsPatNums=new List<long>();
			List<long> listKeys=serializableDictionaryPatAgingData.Keys.ToList();//keys are almost certainly not the same as the value of i below
			if(checkExcludeInsPending.Checked) { //Only fill list if excluding pending ins
				for(int i=0;i<serializableDictionaryPatAgingData.Count;i++) { 
					if(serializableDictionaryPatAgingData[listKeys[i]].HasPendingIns) {
						listPendingInsPatNums.Add(listKeys[i]);
					}
				}
			}
			string age="";
			if(radio30.Checked) {
				age="30";
			}
			else if(radio60.Checked) {
				age="60";
			}
			else if(radio90.Checked) {
				age="90";
			}
			DateTime dateLastStatement=PIn.Date(textExcludeNotBilledSince.Text);
			bool hasFilterSinceLastStatement=true;
			//If the 'exclude accounts not billed since' date has been removed, select the latest Billing/Finance Statement date. 
			if(textExcludeNotBilledSince.Text=="") {
				dateLastStatement=GetFinanceBillingLastRun();
				//Because the user did not specify a filter date, we are NOT going to exclude accounts not billed since lastStatement.
				hasFilterSinceLastStatement=false;
			}
			bool excludeNegativeCredits=false;
			bool isSuperStatements=false;
			bool isSinglePatient=false;
			List<PatAging> listPatAgings=Patients.GetAgingList(age,dateLastStatement,listSelectedBillTypes,checkBadAddress.Checked,excludeNegativeCredits,PIn.Double(textExcludeLessThan.Text)
				,checkExcludeInactive.Checked,checkIgnoreInPerson.Checked,new List<long>(),isSuperStatements,isSinglePatient,listPendingInsPatNums,
				new List<long>(),new SerializableDictionary<long,List<PatAgingTransaction>>(),checkExcludeAccountNoTil.Checked,hasFilterSinceLastStatement,isFinanceBilling:true);
			return listPatAgings;
		}

		///<summary>Returns the date the Finance or Billing was last run depending on the currently selected preference.</summary>
		private DateTime GetFinanceBillingLastRun() {
			if(PrefC.GetString(PrefName.BillingChargeOrFinanceIsDefault)=="Finance") {
				return PrefC.GetDate(PrefName.FinanceChargeLastRun);
			}
			else {
				return PrefC.GetDate(PrefName.BillingChargeLastRun);
			}
		}

		///<summary>The Treating Provider radio button is clicked: disable the provider combo box and picker.
		///This setting will run the Finance/Billing Charge on the primary provider (PriProv)</summary>
		private void RadioPatPriProv_CheckedChanged(object sender,EventArgs e) {
			if(radioPatPriProv.Checked) {
				comboSpecificProv.Enabled=false;
			}
			else {
				comboSpecificProv.Enabled=true;
			}
		}

		private void radioFinanceCharge_CheckedChanged(object sender, EventArgs e) {
			textAPR.ReadOnly = false;
			textAPR.BackColor = System.Drawing.SystemColors.Window;
			textAtLeast.ReadOnly=false;
			textAtLeast.BackColor = System.Drawing.SystemColors.Window;
			labelAtLeast.Enabled=true;
			textOver.ReadOnly=false;
			textOver.BackColor = System.Drawing.SystemColors.Window;
			labelOver.Enabled=true;
			textBillingCharge.ReadOnly = true;
			textBillingCharge.BackColor = System.Drawing.SystemColors.Control;
			textDateLastRun.Text=GetDateTimeForDisplay(PrefC.GetDate(PrefName.FinanceChargeLastRun));
			textDateUndo.Text=GetDateTimeForDisplay(PrefC.GetDate(PrefName.FinanceChargeLastRun));
		}

		private void radioBillingCharge_CheckedChanged(object sender, EventArgs e) {
			textAPR.ReadOnly = true;
			textAPR.BackColor = System.Drawing.SystemColors.Control;
			textAtLeast.ReadOnly=true;
			textAtLeast.BackColor = System.Drawing.SystemColors.Control;
			labelAtLeast.Enabled=false;
			textOver.ReadOnly=true;
			textOver.BackColor = System.Drawing.SystemColors.Control;
			labelOver.Enabled=false;
			textBillingCharge.ReadOnly = false;
			textBillingCharge.BackColor = System.Drawing.SystemColors.Window;
			textDateLastRun.Text=GetDateTimeForDisplay(PrefC.GetDate(PrefName.BillingChargeLastRun));
			textDateUndo.Text=GetDateTimeForDisplay(PrefC.GetDate(PrefName.BillingChargeLastRun));
		}

		private void butUndo_Click(object sender,EventArgs e) {
			DateTime dateUndo=PIn.Date(textDateUndo.Text);
			if(dateUndo.Year<1880) {
				MsgBox.Show(this,"There are no previous billing/finance charges to undo.");
				return;
			}
			if(Security.IsGlobalDateLock(EnumPermType.AdjustmentEdit,dateUndo)) {
				return;
			}
			string chargeType=(radioFinanceCharge.Checked?"Finance":"Billing");
			if(MessageBox.Show(Lan.g(this,"Undo all "+chargeType.ToLower()+" charges for")+" "+textDateUndo.Text+"?","",MessageBoxButtons.OKCancel)
				!=DialogResult.OK)
			{
				return;
			}
			bool isBillingCharge=radioBillingCharge.Checked;
			if(LedgerCalls.IsOn()) {
				UndoRouted(dateUndo,chargeType);
				return;
			}
			Adjustments.ChargeUndoData chargeUndoData=new Adjustments.ChargeUndoData();
			ProgressWin progressOD=new ProgressWin();
			progressOD.ActionMain=() => chargeUndoData=Adjustments.UndoFinanceOrBillingCharges(dateUndo,isBillingCharge);
			progressOD.StartingMessage=Lan.g(this,"Deleting "+chargeType.ToLower()+" charge adjustments")+"...";
			progressOD.ShowDialog();
			if(progressOD.IsCancelled){
				return;
			}
			MessageBox.Show(Lan.g(this,chargeType+" charge adjustments deleted")+": "+chargeUndoData.CountDeletedAdjustments);
			if(!chargeUndoData.ListSkippedPatNums.IsNullOrEmpty()
				&& MessageBox.Show($"Some "+chargeType.ToLower()+" charges could not be deleted because they have pay splits or a payment plans attached. "
				+"Would you like to see a list of the patients for whom we could not delete "
				+chargeType.ToLower()+" charges?","",MessageBoxButtons.YesNo)==DialogResult.Yes)
			{
				string message="";
				List<Patient> listPatients=Patients.GetLimForPats(chargeUndoData.ListSkippedPatNums);
				for(int i=0;i<listPatients.Count;i++) {
					Patient patient=listPatients[i];
					message+=$"PatNum: {patient.PatNum}, {patient.GetNameFL()}\r\n";
				}
				using MsgBoxCopyPaste msgBoxCopyPastePatsSkipped=new MsgBoxCopyPaste(message);
				msgBoxCopyPastePatsSkipped.ShowDialog();
			}
			if(chargeUndoData.CountDeletedAdjustments==0) {
				DialogResult=DialogResult.OK;
				return;
			}
			if(!RunAgingEnterprise()) {
				MsgBox.Show(this,"There was an error calculating aging after the "+chargeType.ToLower()+" charge adjustments were deleted.\r\n"
					+"You should run aging later to update affected accounts.");
			}
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,chargeType+" Charges undo. Date "+textDateUndo.Text);
			DialogResult=DialogResult.OK;
		}

		private void butRun_Click(object sender,System.EventArgs e) {
			if(!textDate.IsValid()
				|| !textAPR.IsValid()
				|| !textAtLeast.IsValid()
				|| !textOver.IsValid()
				|| !textExcludeLessThan.IsValid()
				|| !textExcludeNotBilledSince.IsValid()
				|| !textBillingCharge.IsValid()
				|| !textDaysInsPendingExclude.IsValid())
			{
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			if(textDate.Text=="") {//else the charges would be dated 01/01/0001
				MsgBox.Show(this,"Please enter the 'Date of new charges'.");
				return;
			}
			DateTime date=PIn.Date(textDate.Text);
			if(date.Date > DateTime.Today.Date && !PrefC.GetBool(PrefName.FutureTransDatesAllowed)) {
				MsgBox.Show(this,"Adjustments cannot be made for future dates");
				return;
			}
			if(Security.IsGlobalDateLock(EnumPermType.AdjustmentCreate,date)) {
				return;
			}
			if(radioBillingCharge.Checked && textBillingCharge.Text.Trim()=="") {//else every account gets a charge of 0.00
				MsgBox.Show(this,"Please enter the amount of the billing charge.");
				return;
			}
			List<string> listAnswered=new List<string>();//MA-ROUTE-LEDGER: the questions answered here
			if(PrefC.GetDate(PrefName.FinanceChargeLastRun).AddDays(25)>date && radioFinanceCharge.Checked) {
				if(!MsgBox.ShowDefaultNo(this,MsgBoxButtons.OKCancel,"Warning.  Finance charges should not be run more than once per month.  Continue?")) {
					return;
				}
				listAnswered.Add(AccountChargeRuns.CodeChargedRecently);
			} 
			else if(PrefC.GetDate(PrefName.BillingChargeLastRun).AddDays(25)>date && radioBillingCharge.Checked) {
				if(!MsgBox.ShowDefaultNo(this,MsgBoxButtons.OKCancel,"Warning.  Billing charges should not be run more than once per month.  Continue?")) {
					return;
				}
				listAnswered.Add(AccountChargeRuns.CodeChargedRecently);
			}
			if(listBillType.SelectedIndices.Count==0) {
				MsgBox.Show(this,"Please select at least one billing type first.");
				return;
			}
			if(PIn.Double(textAPR.Text) < 2) {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"The APR is much lower than normal. Do you wish to proceed?")) {
					return;
				}
				if(radioFinanceCharge.Checked) {
					listAnswered.Add(AccountChargeRuns.CodeLowApr);
				}
			}
			string chargeType=(radioFinanceCharge.Checked?"Finance":"Billing");//For display only
			if(LedgerCalls.IsOn()) {
				RunRouted(date,chargeType,listAnswered);
				return;
			}
			_chargesAdded=0;//Counts are per run, so a run after a cancelled one reports and logs only its own charges.
			_chargesProcessed=0;
			lock(_lockCharges) {
				_chargesTotal=0;
			}
			List<PatAging> listPatAgings=GetFinanceBillingAgingList();//Get the Aging List for Finance and Billing
			long adjType=PrefC.GetLong(PrefName.FinanceChargeAdjustmentType);
			List<Adjustment> listAdjustments = new List<Adjustment>();
			if(!checkCompound.Checked) {
				int daysOver=90;
				if(radio30.Checked) {
					daysOver=30;
				}
				else if(radio60.Checked) {
					daysOver=60;
				}
				DateTime dateTMaxAdj=MiscData.GetNowDateTime().Date.AddDays(-daysOver);
				listAdjustments=Adjustments.GetAdjustForPatsByType(listPatAgings.Select(x => x.PatNum).ToList(),adjType,dateTMaxAdj);
			}
			bool isRadioBillingChargeChecked=radioBillingCharge.Checked;
			List<long> listPatNums=listPatAgings.Select(x => x.PatNum).ToList();
			List<Action> listActions=new List<Action>();
			List<InstallmentPlan> listInstallmentPlans=new List<InstallmentPlan>();
			if(!isRadioBillingChargeChecked) {//Finance charge
				listInstallmentPlans=InstallmentPlans.GetListForFams(listPatNums);
			}
			for(int i = 0;i<listPatAgings.Count;i++) {
				PatAging patAging = listPatAgings[i];
				//Each charge is one unit with its log entries (S3a-1b): after a cancel the charges under way finish, RunParallel starts no further one
				//and then throws, so the action stops there.
				listActions.Add(new Action(() => ODCancellation.RunUncancellable(() =>
					AddBillingOrFinanceCharge(patAging,listPatAgings.Count,listAdjustments,listInstallmentPlans))));
			}
			ProgressWin progressOD = new ProgressWin();
			progressOD.ActionMain=() => {
				//System.Threading.Thread.Sleep(5000);
				ODThread.RunParallel(listActions,TimeSpan.FromMinutes(2));//each group of actions gets X minutes.
			};
			progressOD.StartingMessage=Lan.g(this,"Gathering patients with aged balances")+"...";
			progressOD.ShowDialog();
			if(progressOD.IsCancelled) {
				FinanceChargeAudit.LogRun(GetFinanceChargeRun(date,isCancelled:true));
				MessageBox.Show(Lan.g(this,$"{_chargesAdded} {chargeType} charges added out of {listPatAgings.Count}"));
				return;
			}
			FinanceChargeAudit.LogRun(GetFinanceChargeRun(date,isCancelled:false));
			if(!PrefsL.TrySave(_prefsShown,() => {//MA-ROUTE-PREFS: one request; ...ChargeLastRun is runFinanceCharges'
				if(radioFinanceCharge.Checked) {
					if(Prefs.UpdateString(PrefName.FinanceChargeAPR,textAPR.Text.Trim()=="" ? "0" : textAPR.Text)//blank is charged as 0
						| Prefs.UpdateString(PrefName.FinanceChargeLastRun,POut.Date(date,false))
						| Prefs.UpdateString(PrefName.FinanceChargeAtLeast,textAtLeast.Text)
						| Prefs.UpdateString(PrefName.FinanceChargeOnlyIfOver,textOver.Text)
						| Prefs.UpdateString(PrefName.BillingChargeOrFinanceIsDefault,"Finance"))
					{
						DataValid.SetInvalid(InvalidType.Prefs);
					}
				}
				else if(radioBillingCharge.Checked) {
					if(Prefs.UpdateString(PrefName.BillingChargeAmount,textBillingCharge.Text)
						| Prefs.UpdateString(PrefName.BillingChargeLastRun,POut.Date(date,false))
						| Prefs.UpdateString(PrefName.BillingChargeOrFinanceIsDefault,"Billing"))
					{//The two boxes about pending insurance count for this run only: their preferences are the statements' defaults (Billing Options).
						DataValid.SetInvalid(InvalidType.Prefs);
					}
				}
			})) {
				DataValid.SetInvalid(InvalidType.Prefs);//the day of the run is written all the same, by the program
			}
			MessageBox.Show(Lan.g(this,chargeType+" charges added")+": "+_chargesAdded);
			if(!RunAgingEnterprise()) {
				MsgBox.Show(this,"There was an error calculating aging after the "+chargeType.ToLower()+" charge adjustments were added.\r\n"
					+"You should run aging later to update affected accounts.");
			}
			DialogResult = DialogResult.OK;
		}

		
		///<summary>Adds a billing charge or finance charge based on the patAging and adjustments passed in.</summary>
		private void AddBillingOrFinanceCharge(PatAging patAging,int listPatAgingsCount,List<Adjustment> listAdjustments,List<InstallmentPlan> listInstallmentPlans) {
			bool isRadio60Checked=radio60.Checked;
			bool isRadio30Checked=radio30.Checked;
			bool isRadioBillingChargeChecked=radioBillingCharge.Checked;
			string billingChargeText=textBillingCharge.Text;
			string aprText=textAPR.Text;
			string atLeastText=textAtLeast.Text;
			string overText=textOver.Text;
			string chargeType=(radioFinanceCharge.Checked?"Finance":"Billing");
			long adjType=PrefC.GetLong(PrefName.FinanceChargeAdjustmentType);
			DateTime date=PIn.Date(textDate.Text);
			_chargesProcessed++;
			if(_chargesProcessed%5==0) {
				ODEvent.Fire(ODEventType.Billing,Lan.g(this,"Processing "+chargeType+" charges")+": "+_chargesProcessed+" out of "
					+listPatAgingsCount);
			}
			//This WILL NOT be the same as the patient's total balance. Start with BalOver90 since all options include that bucket. Add others if needed.
			double overallBalance=patAging.BalOver90;
			if(isRadio60Checked) {
				overallBalance+=patAging.Bal_61_90;
			}
			else if(isRadio30Checked) {
				overallBalance+=patAging.Bal_31_60+patAging.Bal_61_90;
			}
			if(overallBalance<=.01d) {
				return; 
			}
			long provNumToAssignCharges;
			if(radioSpecificProv.Checked) {
				long provNum=comboSpecificProv.GetSelectedProvNum();
				provNumToAssignCharges=comboSpecificProv.GetSelectedProvNum();
			}
			else {
				provNumToAssignCharges=patAging.PriProv;
			}
			if(isRadioBillingChargeChecked) {
				AddBillingCharge(patAging.PatNum,date,billingChargeText,provNumToAssignCharges);
			}
			else {//Finance charge
				if(listAdjustments.Any(x=>x.PatNum==patAging.PatNum)){
					overallBalance-=listAdjustments.FindAll(x => x.PatNum==patAging.PatNum).Sum(x => x.AdjAmt);
				}
				if(!AddFinanceCharge(patAging.PatNum,date,aprText,atLeastText,overText,overallBalance,
					provNumToAssignCharges,adjType,listInstallmentPlans))
				{
					return; 
				}
			}
			System.Threading.Interlocked.Increment(ref _chargesAdded);
		}

		///<summary>The settings and result of the run, for its Audit Trail entry (26.1).</summary>
		private FinanceChargeRun GetFinanceChargeRun(DateTime date,bool isCancelled) {
			FinanceChargeRun financeChargeRun=new FinanceChargeRun();
			financeChargeRun.IsBillingCharge=radioBillingCharge.Checked;
			financeChargeRun.DateCharge=date;
			financeChargeRun.Apr=PIn.Double(textAPR.Text);
			financeChargeRun.AtLeast=PIn.Double(textAtLeast.Text);
			financeChargeRun.OnlyIfOver=PIn.Double(textOver.Text);
			financeChargeRun.IsCompound=checkCompound.Checked;
			financeChargeRun.BillingChargeAmount=PIn.Double(textBillingCharge.Text);
			financeChargeRun.DaysOver=90;
			if(radio30.Checked) {
				financeChargeRun.DaysOver=30;
			}
			else if(radio60.Checked) {
				financeChargeRun.DaysOver=60;
			}
			financeChargeRun.ListBillingTypes=listBillType.SelectedIndices.Select(x => _listDefsBillingType[x].ItemName).ToList();
			if(radioSpecificProv.Checked) {
				financeChargeRun.ProviderAbbr=Providers.GetAbbr(comboSpecificProv.GetSelectedProvNum());
			}
			financeChargeRun.CountCharges=_chargesAdded;
			lock(_lockCharges) {
				financeChargeRun.TotalAmount=_chargesTotal;
			}
			financeChargeRun.IsCancelled=isCancelled;
			return financeChargeRun;
		}

		private void AddToChargesTotal(double amount) {
			lock(_lockCharges) {
				_chargesTotal+=amount;
			}
		}

		/// <summary>Returns true if a finance charge is added, false if one is not added</summary>
		private bool AddFinanceCharge(long patNum,DateTime date,string APR,string atLeast,string ifOver,double overallBalance,long priProv,long adjType,
			List<InstallmentPlan> listInstallmentPlans=null)
		{
			if(listInstallmentPlans!=null) {
				InstallmentPlan installmentPlan=listInstallmentPlans.Find(x => x.PatNum==patNum);
				if(installmentPlan!=null) {//Patient has an installment plan so use that APR instead.
					APR=installmentPlan.APR.ToStringNetFx();
				}
			}
			Adjustment adjustment = new Adjustment();
			adjustment.PatNum = patNum;
			//AdjustmentCur.DateEntry=PIn.PDate(textDate.Text);//automatically handled
			adjustment.AdjDate = date;
			adjustment.ProcDate = date;
			adjustment.AdjType = adjType;
			adjustment.AdjNote = "";//"Finance Charge";
			adjustment.AdjAmt = Math.Round(((PIn.Double(APR) * .01d / 12d) * overallBalance),2);
			if(CompareDouble.IsZero(adjustment.AdjAmt) || adjustment.AdjAmt<PIn.Double(ifOver)) {
				//Don't add the charge if it is less than FinanceChargeOnlyIfOver; if the charge is exactly equal to FinanceChargeOnlyIfOver,
				//the charge will be added. Ex., AdjAmt=2.00 and FinanceChargeOnlyIfOver=2.00, the charge will be added.
				//Unless AdjAmt=0.00, in which case don't add a $0.00 finance charge
				return false;
			}
			//Add an amount that is at least the amount of FinanceChargeAtLeast 
			adjustment.AdjAmt=Math.Max(adjustment.AdjAmt,PIn.Double(atLeast));
			adjustment.ProvNum = priProv;
			Adjustments.Insert(adjustment);
			AddToChargesTotal(adjustment.AdjAmt);
			TsiTransLogs.CheckAndInsertLogsIfAdjTypeExcluded(adjustment);
			Signalods.SetInvalid(InvalidType.BillingList);
			return true;
		}

		private void AddBillingCharge(long patNum,DateTime date,string billingChargeAmount,long priProv) {
			Adjustment AdjustmentCur = new Adjustment();
			AdjustmentCur.PatNum = patNum;
			//AdjustmentCur.DateEntry=PIn.PDate(textDate.Text);//automatically handled
			AdjustmentCur.AdjDate = date;
			AdjustmentCur.ProcDate = date;
			AdjustmentCur.AdjType = PrefC.GetLong(PrefName.BillingChargeAdjustmentType);
			AdjustmentCur.AdjNote = "";//"Billing Charge";
			AdjustmentCur.AdjAmt = PIn.Double(billingChargeAmount);
			AdjustmentCur.ProvNum = priProv;
			Adjustments.Insert(AdjustmentCur);
			AddToChargesTotal(AdjustmentCur.AdjAmt);
			TsiTransLogs.CheckAndInsertLogsIfAdjTypeExcluded(AdjustmentCur);
			Signalods.SetInvalid(InvalidType.BillingList);
		}

	}
}