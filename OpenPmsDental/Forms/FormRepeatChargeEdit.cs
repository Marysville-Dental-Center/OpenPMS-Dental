using System;
using System.Collections.Generic;
using System.Linq;
using System.ComponentModel;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Procs;
using CodeBase;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormRepeatChargeEdit :FormODBase{
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		private RepeatCharge _repeatCharge;
		///<summary>Unearned types of the charge that no definition has any more. They can't be shown, and are saved again.</summary>
		private List<long> _listDefNumsUnearnedGone=new List<long>();
		private RepeatCharge _repeatChargeOld;
		///<summary>The questions that were answered with Yes, sent with the save.</summary>
		private readonly List<string> _listAnswered=new List<string>();
		private bool _isErx;

		///<summary>The eService that this procedure is associated to if it associated to one.</summary>
		private eServiceCode _eServiceCode;
		private bool _isMassEmail;

		private bool IsForZipwhip() {
			return _eServiceCode.In(eServiceCode.IntegratedTexting,eServiceCode.ConfirmationRequest);
		}

		///<summary></summary>
		public FormRepeatChargeEdit(RepeatCharge repeatCur)
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<RepeatCharge>(textCode,nameof(RepeatCharge.ProcCode));
			_textLimits.Set<RepeatCharge>(textNpi,nameof(RepeatCharge.Npi));
			_textLimits.Set<RepeatCharge>(textErxAccountId,nameof(RepeatCharge.ErxAccountId));
			_textLimits.Set<RepeatCharge>(textNote,nameof(RepeatCharge.Note));
			_textLimits.Set<RepeatCharge>(textProvName,nameof(RepeatCharge.ProviderName));
			Lan.F(this);
			_repeatCharge=repeatCur;
			_repeatChargeOld=repeatCur.Copy();
			_isMassEmail=_repeatCharge.ProcCode==ProcedureCodes.GetProcCodeForEService(eServiceCode.EmailMassUsage);
		}

		private void FormRepeatChargeEdit_Load(object sender,EventArgs e) {
			SetPatient();
			if(IsNew){
				using FormProcCodes formProcCodes=new FormProcCodes();
				formProcCodes.IsSelectionMode=true;
				formProcCodes.ShowDialog();
				if(formProcCodes.DialogResult!=DialogResult.OK){
					DialogResult=DialogResult.Cancel;
					return;
				}
				ProcedureCode procedureCode=ProcedureCodes.GetProcCode(formProcCodes.CodeNumSelected);
				if(procedureCode.TreatArea!=TreatmentArea.Mouth 
					&& procedureCode.TreatArea!=TreatmentArea.None){
					MsgBox.Show(this,"Procedure codes that require tooth numbers are not allowed.");
					DialogResult=DialogResult.Cancel;
					return;
				}
				_repeatCharge.ProcCode=ProcedureCodes.GetStringProcCode(formProcCodes.CodeNumSelected);
				_repeatCharge.IsEnabled=true;
				_repeatCharge.CreatesClaim=false;
			}
			textCode.Text=_repeatCharge.ProcCode;
			textDesc.Text=ProcedureCodes.GetProcCode(_repeatCharge.ProcCode).Descript;
			textChargeAmt.Text=_repeatCharge.ChargeAmt.ToStringNetFx("F");
			if(_repeatCharge.DateStart.Year>1880){
				textDateStart.Text=_repeatCharge.DateStart.ToShortDateString();
			}
			if(_repeatCharge.DateStop.Year>1880){
				textDateStop.Text=_repeatCharge.DateStop.ToShortDateString();
			}
			textNote.Text=_repeatCharge.Note;
			_isErx=false;
			if(PrefC.GetBool(PrefName.DistributorKey) && Regex.IsMatch(_repeatCharge.ProcCode,"^Z[0-9]{3,}$")) {//Is eRx if HQ and a using an eRx Z code.
				_isErx=true;
				labelPatNum.Visible=true;
				textPatNum.Visible=true;
				butMoveTo.Visible=true;
				labelNpi.Visible=true;
				textNpi.Visible=true;
				labelProviderName.Visible=true;
				textProvName.Visible=true;
				labelErxAccountId.Visible=true;
				textErxAccountId.Visible=true;
				if(IsNew && _repeatCharge.ProcCode=="Z100") {//DoseSpot Procedure Code
					List<string> listDoseSpotAccountIds=ClinicErxs.GetAccountIdsForPatNum(_repeatCharge.PatNum)
					.Union(ProviderErxs.GetAccountIdsForPatNum(_repeatCharge.PatNum))
					.Union(
						RepeatCharges.GetForErx()
						.FindAll(x => x.PatNum==_repeatCharge.PatNum && x.ProcCode=="Z100")
						.Select(x => x.ErxAccountId)
						.ToList()
					)
					.Distinct()
					.ToList()
					.FindAll(x => DoseSpot.IsDoseSpotAccountId(x));
					if(listDoseSpotAccountIds.Count==0) {
						listDoseSpotAccountIds.Add(DoseSpot.GenerateAccountId(_repeatCharge.PatNum));
					}
					if(listDoseSpotAccountIds.Count==1) {
						textErxAccountId.Text=listDoseSpotAccountIds[0];
					}
					else if(listDoseSpotAccountIds.Count>1) {
						InputBox inputAccountIds=new InputBox(Lans.g(this,"Multiple Account IDs found.  Select one to assign to this repeat charge."),listDoseSpotAccountIds,0);
						inputAccountIds.ShowDialog();
						if(inputAccountIds.IsDialogOK) {
							textErxAccountId.Text=listDoseSpotAccountIds[inputAccountIds.SelectedIndex];
						}
					}
				}
				else {//Existing eRx repeating charge.
					textNpi.Text=_repeatCharge.Npi;
					textErxAccountId.Text=_repeatCharge.ErxAccountId;
					textProvName.Text=_repeatCharge.ProviderName;
					textNpi.ReadOnly=true;
					textErxAccountId.ReadOnly=true;
					textProvName.ReadOnly=true;
				}
			}
			checkCopyNoteToProc.Checked=_repeatCharge.CopyNoteToProc;
			checkCreatesClaim.Checked=_repeatCharge.CreatesClaim;
			checkIsEnabled.Checked=_repeatCharge.IsEnabled;
			if(PrefC.GetBool(PrefName.DistributorKey)) {//OD HQ disable the IsEnabled and CreatesClaim checkboxes
				checkCreatesClaim.Enabled=false;
				checkIsEnabled.Enabled=false;
			}
			Patient patient=GetPatient();//pat should never be null. If it is, this will fail.
			//If this is a new repeat charge and no other active repeat charges exist, set the billing cycle day to today
			if(IsNew && !HasActiveCharge()) {
				textBillingDay.Text=DateTime.Today.Day.ToString();
			}
			else {
				textBillingDay.Text=Patients.GetBillingDay(patient.BillingCycleDay).ToString();//0 is not valid in the box: the window could not be saved
			}
			if(PrefC.GetBool(PrefName.BillingUseBillingCycleDay)) {
				labelBillingCycleDay.Visible=true;
				textBillingDay.Visible=true;
			}
			comboFrequencyTypes.Items.AddEnums<EnumRepeatChargeFrequency>();
			comboFrequencyTypes.SelectedItem=_repeatCharge.Frequency;
			checkUseUnearned.Checked=_repeatCharge.UsePrepay;
			List<long> listDefNumsUnearnedTypeCur=(_repeatCharge.UnearnedTypes??"").Split(new char[] { ',' },StringSplitOptions.RemoveEmptyEntries)
				.Select(x => PIn.Long(x,false)).ToList();
			List<Def> listDefs=new List<Def>();
			listDefs.AddRange(Defs.GetUnearnedDefs(isShort:true));
			//The charge's own types stay in the list when they were hidden, or marked not to show on the account, since. Without them the charge could end up with none, which means all.
			List<Def> listDefsStored=Defs.GetDefs(DefCat.PaySplitUnearnedType,listDefNumsUnearnedTypeCur);
			listDefs.AddRange(listDefsStored.FindAll(x => !listDefs.Any(y => y.DefNum==x.DefNum)));
			_listDefNumsUnearnedGone=listDefNumsUnearnedTypeCur.FindAll(x => !listDefsStored.Any(y => y.DefNum==x));
			comboUnearnedTypes.IncludeAll=true;
			comboUnearnedTypes.Items.AddDefs(listDefs);
			for(int i=0;i<listDefNumsUnearnedTypeCur.Count;i++) {//There isn't an easy way to set selected multiple defs, so loop through each one that was selected on the RepeatCharge and set it selected if it matches an item from the list of all defs(listUnread)
				for(int j=0;j<comboUnearnedTypes.Items.Count;j++) {
					if(listDefs[j].DefNum==listDefNumsUnearnedTypeCur[i]) {
						comboUnearnedTypes.SetSelected(j,true);
						continue;
					}
				}
			}
			if(string.IsNullOrEmpty(_repeatCharge.UnearnedTypes)) {
				//An empty value indicates 'All'
				comboUnearnedTypes.IsAllSelected=true;
			}
		}

		///<summary>Recursively disables all controls for the control passed in by looping through any sub controls and disabling them.</summary>
		private void SetFormReadOnly(Control controlsInput,params Control[] controlsToIgnore) {
			for(int i=0;i<controlsInput.Controls.Count;i++) { 
				for(int j=0;j<controlsInput.Controls[i].Controls.Count;j++) {
					SetFormReadOnly(controlsInput.Controls[i].Controls[j]);
				}
				if(controlsToIgnore.Contains(controlsInput.Controls[i])) {
					continue;
				}
				try {
					controlsInput.Controls[i].Enabled=false;
				}
				catch(Exception e) { 
					e.DoNothing();	
				}
			}
		}

		private void SetPatient() {
			//Set the title bar to show the patient's name much like the main screen does.
			Text+=" - "+(PatientOfAccount?.PatNum==_repeatCharge.PatNum ? PatientOfAccount : Patients.GetLim(_repeatCharge.PatNum)).GetNameLF();
			textPatNum.Text=_repeatCharge.PatNum.ToString();
		}

		///<summary>Adds the procedure code of the repeating charge to a credit card on the patient's account if the user okays it.</summary>
		private void AddProcedureToCC() {
			List<CreditCard> listCreditCards=CreditCards.GetActiveCards(_repeatCharge.PatNum);
			if(listCreditCards.Count==0) {
				return;
			}
			CreditCard creditCard=null;
			if(listCreditCards.Count==1) { //Only one active card so ask the user to add the procedure to that one
				if(MsgBox.Show(this,MsgBoxButtons.YesNo,"There is one active credit card on this patient's account.\r\nDo you want to add this procedure to "+
					"that card?")) {
					creditCard=listCreditCards[0];
				}
			}
			else if(listCreditCards.FindAll(x => x.Procedures!="").Count==1) { //Only one card has procedures attached so ask the user to add to that card
				if(MsgBox.Show(this,MsgBoxButtons.YesNo,"There is one active credit card on this patient's account with authorized procedures attached.\r\n"
					+"Do you want to add this procedure to that card?")) {
					creditCard=listCreditCards.FirstOrDefault(x => x.Procedures!="");
				}
			}
			else { //At least two cards have procedures attached to them or there are multiple active cards and none have procedures attached
				MsgBox.Show(this,"If you would like to add this procedure to a credit card, go to Credit Card Manage to choose the card.");
			}
			if(creditCard==null) {
				return;
			}
			//Check if the procedure is already attached to this card; CreditCard.Procedures is a comma delimited list.
			List<string> listProcsOnCard=creditCard.Procedures.Split(new string[] { "," },StringSplitOptions.RemoveEmptyEntries).ToList();
			if(listProcsOnCard.Exists(x => x==_repeatCharge.ProcCode)) {
				return;
			}
			CreditCard creditCardOld=creditCard.Copy();
			listProcsOnCard.Add(_repeatCharge.ProcCode);
			creditCard.Procedures=String.Join(",",listProcsOnCard);
			if(LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER
				LedgerL.TrySave(this,() => CreditCardSaves.Update(creditCard,creditCardOld,new string[0],LedgerL.Ask));
				return;
			}
			CreditCards.Update(creditCard);
			CreditCards.InsertAuditTrailEntry(creditCard,creditCardOld);
		}

		private void checkUseUnearned_CheckedChanged(object sender,EventArgs e) {
			comboUnearnedTypes.Enabled=checkUseUnearned.Checked;
		}

		///<summary>A save or an Add Manual that got no answer may have been done.</summary>
		protected override void OnFormClosing(FormClosingEventArgs e) {
			if(DialogResult!=DialogResult.OK && (!LedgerL.IsCloseConfirmed(this,_repeatCharge) || !LedgerL.IsCloseConfirmedOfButton(this,this,Lan.g(this,"Add Manual")))) {
				e.Cancel=true;
				return;
			}
			base.OnFormClosing(e);
		}

		private void butManual_Click(object sender,EventArgs e) {
			Prefs.RefreshCache();//Refresh the cache in case another machine has updated this pref
			if(PrefC.GetString(PrefName.RepeatingChargesBeginDateTime)!="") {
				MsgBox.Show(this,"Repeating charges already running on another workstation, you must wait for them to finish before continuing.");
				return;
			}
			if(_repeatCharge.RepeatChargeNum==0) {
				MsgBox.Show(this,"Please click 'OK' to save the repeat charge before adding a manual charge.");
				return;
			}
			double procFee;
			try {
				procFee=Double.Parse(textChargeAmt.Text);
			}
			catch {
				MsgBox.Show(this,"Invalid charge amount.");
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ProcComplCreate,DateTime.Today,ProcedureCodes.GetCodeNum(textCode.Text),procFee)) {
				return;
			}
			RepeatCharge chargeManual=_repeatCharge.Copy();//Update the fields from the form in case the user made changes
			if(!UpdateRepeatCharge(chargeManual)) {
				return;
			}
			if(LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER: the procedure and the prepayments moved onto it, in one save
				if(LedgerL.TrySave(this,() => RepeatChargeSaves.AddNow(this,chargeManual,LedgerL.Ask))) {
					MsgBox.Show(this,"Procedure added.");
				}
				return;
			}
			if(ProceduresArea.IsOn()) {
				AddManualRouted(chargeManual);
				return;
			}
			Procedures.SetDateFirstVisit(DateTime.Today,1,Patients.GetPat(_repeatCharge.PatNum));
			Procedure procedure;
			try {
				procedure=RepeatCharges.AddManualCharge(chargeManual);
			}
			catch(ODException ex) {
				MessageBox.Show(ex.Message);
				return;
			}
			if(!string.IsNullOrEmpty(chargeManual.Note)) {
				textNote.Text=chargeManual.Note;
			}
			RepeatCharges.AllocateUnearned(chargeManual,procedure,DateTime.Today);
			Recalls.Synch(_repeatCharge.PatNum);
			MsgBox.Show(this,"Procedure added.");
			Signalods.SetInvalid(InvalidType.BillingList);
		}

		///<summary>MA-ROUTE-PROC: the manual charge through the OpenPMS API, which dates the first visit, links the ortho case, and synchronizes the recalls. The unearned
		///money is allocated by the program, as before.</summary>
		private void AddManualRouted(RepeatCharge chargeManual) {
			Procedure procedure;
			try {
				procedure=RepeatCharges.MakeProcForRepeatCharge(chargeManual,DateTime.Today,DateTime.Today);
				ChartEntry.MakeUnsaved(procedure);
				ProceduresArea.IsRouted();//throws when the API cannot be used
				ProcedureSaves.AddRepeatingCharge(this,procedure,chargeManual.RepeatChargeNum);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				ProceduresQuestionL.ShowRefusal(this,ex);
				return;
			}
			catch(ODException ex) {
				MessageBox.Show(ex.Message);
				return;
			}
			RepeatCharges.AllocateUnearned(chargeManual,procedure,DateTime.Today);
			MsgBox.Show(this,"Procedure added.");
		}

		private void butCalculate_Click(object sender,EventArgs e) {
			foreach(TextBox textBox in new[] { textTotalAmount,textNumOfCharges }) {
				if(textBox.Text.Trim()!="" && !double.TryParse(textBox.Text,out double _)) {//else it counts as 0, and the Charge Amount goes back to the stored one
					MsgBox.Show(this,"Please enter a valid number.");
					textBox.Focus();
					return;
				}
			}
			if(CompareDouble.IsZero(PIn.Double(textNumOfCharges.Text))	|| CompareDouble.IsZero(PIn.Double(textTotalAmount.Text))) {
				textChargeAmt.Text=_repeatCharge.ChargeAmt.ToStringNetFx("F");
				return;
			}
			textChargeAmt.Text=(PIn.Double(textTotalAmount.Text)/PIn.Double(textNumOfCharges.Text)).ToStringNetFx("F");
		}

		///<summary>This button is only visible internally and for other distributors.</summary>
		private void butMoveTo_Click(object sender,EventArgs e) {
			if(!Regex.IsMatch(textErxAccountId.Text,"^(DS;)?[0-9]+\\-[a-zA-Z0-9]{5}$")) {
				MsgBox.Show(this,"A valid ErxAccountId is required before moving this eRx repeating charge to another customer.  "
					+"The ErxAccountId is typically filled in automatically when running eRx billing.  You can manually enter by "
					+"logging into the eRx portal and clicking the Maintain Top-Level Account Kids link, "
					+"then locate the customer account in the list and copy the customer Account ID into the ErxAccountId of this repeating charge.");
				return;
			}
			FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
			frmPatientSelect.ShowDialog();
			if(frmPatientSelect.IsDialogCancel) {
				return;
			}
			_repeatCharge.PatNum=frmPatientSelect.PatNumSelected;
			SetPatient();
			Patient patient=Patients.GetPat(_repeatCharge.PatNum);
			textBillingDay.Text=Patients.GetBillingDay(patient.BillingCycleDay).ToString();//0 is not valid in the box: the window could not be saved
		}

		private void butDelete_Click(object sender, EventArgs e) {
			if(LedgerCalls.IsOn()) {
				if(_repeatChargeOld.RepeatChargeNum==0 || LedgerL.TrySave(this,() => RepeatChargeSaves.Delete(_repeatCharge,_repeatChargeOld))) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			Patient patientOld=Patients.GetPat(_repeatCharge.PatNum);
			RepeatCharges.InsertRepeatChargeChangeSecurityLogEntry(_repeatCharge,EnumPermType.RepeatChargeDelete,patientOld,isAutomated:false);
			RepeatCharges.Delete(_repeatCharge);
			DialogResult=DialogResult.OK;
		}

		///<summary>Updates the repeatCharge with the values entered on the form.</summary>
		private bool UpdateRepeatCharge(RepeatCharge repeatCharge) {
			if(_textLimits.IsTooLong()) {
				return false;
			}
			if(!textChargeAmt.IsValid()
				|| !textDateStart.IsValid()
				|| !textDateStop.IsValid()
				|| !textBillingDay.IsValid()
				|| (IsForZipwhip() && !textZipwhipChargeAmount.IsValid())) 
			{
				MsgBox.Show(this,"Please fix data entry errors first.");
				return false;
			}
			if(PIn.Double(textChargeAmt.Text)<0 && checkCreatesClaim.Checked) {//user entered a value less than zero while checkCreatesClaim is checked
				MsgBox.Show(this,"Creates Claim cannot be checked while Charge Amout is less than zero.");
				return false;
			}
			if(textDateStart.Text=="") {
				MsgBox.Show(this,"Start date cannot be left blank.");
				return false;
			}
			if(PIn.Date(textDateStart.Text)!=_repeatCharge.DateStart) {//if the user changed the date
				if(PIn.Date(textDateStart.Text)<DateTime.Today.AddDays(-3)) {//and if the date the user entered is more than three days in the past
					MsgBox.Show(this,"Start date cannot be more than three days in the past.  You should enter previous charges manually in the account.");
					return false;
				}
			}
			if(textDateStop.Text.Trim()!="" && PIn.Date(textDateStart.Text)>PIn.Date(textDateStop.Text)) {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"The start date is after the stop date.  Continue?")) {
					return false;
				}
				_listAnswered.Add(RepeatChargeSaves.CodeStartAfterStop);
			}
			if(_isErx && !Regex.IsMatch(textNpi.Text,"^[0-9]{10}$")) {
				MsgBox.Show(this,"Invalid NPI.  Must be 10 digits.");
				return false;
			}
			string accountId=textErxAccountId.Text;
			if(textErxAccountId.Text.Length>2 && textErxAccountId.Text.Substring(0,3).ToLower()=="ds;") {//support for DoseSpot account Ids
				accountId=textErxAccountId.Text.Substring(3);
			}
			if(_isErx && textErxAccountId.Text!="" && !Regex.IsMatch(accountId,"^[0-9]+\\-[a-zA-Z0-9]{5}$")) {
				MsgBox.Show(this,"Invalid ErxAccountId.");
				return false;
			}
			if((IsForZipwhip() || _isMassEmail) && CompareDouble.IsGreaterThan(_repeatCharge.ChargeAmtAlt,-1) && textZipwhipChargeAmount.Text.Trim()=="") {
				if(_isMassEmail) {
					MsgBox.Show(this,"Usage Rate must not be blank when it was previously set.");
					return false;
				}
				MsgBox.Show(this,"Zipwhip Amount must not be blank when it was previously set.");
				return false;
			}
			repeatCharge.ProcCode=textCode.Text;
			repeatCharge.ChargeAmt=PIn.Double(textChargeAmt.Text);
			repeatCharge.Frequency=(EnumRepeatChargeFrequency)comboFrequencyTypes.SelectedItem;
			repeatCharge.DateStart=PIn.Date(textDateStart.Text);
			repeatCharge.DateStop=PIn.Date(textDateStop.Text);
			repeatCharge.Npi=textNpi.Text;
			repeatCharge.ErxAccountId=textErxAccountId.Text;
			repeatCharge.Note=textNote.Text;
			repeatCharge.ProviderName=textProvName.Text;
			repeatCharge.CopyNoteToProc=checkCopyNoteToProc.Checked;
			repeatCharge.IsEnabled=checkIsEnabled.Checked;
			repeatCharge.CreatesClaim=checkCreatesClaim.Checked;
			repeatCharge.UsePrepay=checkUseUnearned.Checked;
			repeatCharge.UnearnedTypes="";//If 'All' is selected. An empty database column indicates all unearned types are to be used.
			if(!comboUnearnedTypes.IsAllSelected) {
				repeatCharge.UnearnedTypes=string.Join(",",comboUnearnedTypes.GetListSelected<Def>().Select(x => x.DefNum).Concat(_listDefNumsUnearnedGone));
			}
			if((IsForZipwhip() || _isMassEmail) && textZipwhipChargeAmount.Text.Trim()!="") {
				repeatCharge.ChargeAmtAlt=Currency.Round(PIn.Double(textZipwhipChargeAmount.Text));
			}
			return true;
		}

		private void butSave_Click(object sender, EventArgs e){
			_listAnswered.Clear();
			if(!UpdateRepeatCharge(_repeatCharge)) {
				return;
			}
			if((IsNew || _repeatCharge.DateStart!=_repeatChargeOld.DateStart) && RepeatChargeBackdating.IsStartDateSkipped(_repeatCharge.DateStart,DateTime.Today)) {
				//26.1: with backdating turned off, the billing dates between the start date and today are never posted.
				MsgBox.Show(this,"Repeating charges are not backdated (Preferences, Account, Rec and Rep Charges).  No charge will be posted for a billing "
					+"date before today; the first charge is posted on the next billing date.");
			}
			Patient patientOldChange=GetPatient();
			Patient patientNewChange=patientOldChange.Copy();
			if(patientNewChange.PatStatus==PatientStatus.Deleted) {
				MsgBox.Show("Patient has been deleted by another user.");
				return;
			}
			if(LedgerCalls.IsOn()) {//MA-ROUTE-LEDGER: the patient's billing day and the charge, in one save
				int billingDay=PrefC.GetBool(PrefName.BillingUseBillingCycleDay) ? PIn.Int(textBillingDay.Text,hasExceptions:false) : 0;
				if(LedgerL.TrySave(this,() => RepeatChargeSaves.Save(_repeatCharge,IsNew ? null : _repeatChargeOld,billingDay==0 ? (int?)null : billingDay,_listAnswered,LedgerL.Ask))) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			if(PrefC.GetBool(PrefName.BillingUseBillingCycleDay) && textBillingDay.Text!="") {
				patientNewChange.BillingCycleDay=PIn.Int(textBillingDay.Text);
				if(!SetupListsL.TrySave(() => Patients.Update(patientNewChange,patientOldChange))) {
					return;
				}
			}
			if(IsNew) {
				if(!RepeatCharges.ActiveRepeatChargeExists(_repeatCharge.PatNum) 
					&& (textBillingDay.Text=="" || textBillingDay.Text=="0"))
				{
					patientNewChange.BillingCycleDay=PIn.Date(textDateStart.Text).Day;
					if(!SetupListsL.TrySave(() => Patients.Update(patientNewChange,patientOldChange))) {
						return;
					}
				}
				_repeatCharge.RepeatChargeNum=RepeatCharges.Insert(_repeatCharge);
				RepeatCharges.InsertRepeatChargeChangeSecurityLogEntry(_repeatCharge,EnumPermType.RepeatChargeCreate,patientOldChange,isAutomated:false);
			}
			else{ //not a new repeat charge
				RepeatCharges.InsertRepeatChargeChangeSecurityLogEntry(_repeatChargeOld,EnumPermType.RepeatChargeUpdate,patientOldChange,newCharge:_repeatCharge,isAutomated:false,newPat:patientNewChange);
				RepeatCharges.Update(_repeatCharge);
			}
			DialogResult=DialogResult.OK;
		}

	}
}