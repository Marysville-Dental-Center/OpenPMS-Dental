using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clinical;
using System.Drawing.Printing;
using CodeBase;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormRxEdit : FormODBase {
		///<summary></summary>
		public bool IsNew;
		///<summary>The template a new prescription is made from, 0 for a blank one.</summary>
		public long RxDefNum;
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary>The template's RxNorm code, 0 for none.</summary>
		public long RxCui;
		///<summary>The medication saved with a new prescription of a template, 0 for none.</summary>
		public long MedOrderNum;
		///<summary>The prescription is saved, and its medication could not be: the next save adds it.</summary>
		private bool _isMedicationMissing;
		///<summary>This window has stored the prescription, by Save or before a print.</summary>
		private bool _isStoredHere;
		///<summary>What follows a new prescription has run (TriggerNew).</summary>
		private bool _isNewTriggered;
		private Patient _patient;
		//private User user;
		private RxPat _rxPat;
		///<summary>If the Rx has already been printed, this will contain the archived sheet. The print button will be not visible, and the view button will be visible.</summary>
		private Sheet _sheet;
		private RxPat _rxPatOld;
		private List <Procedure> _listProceduresInUse;
		private Provider _userProvider=null;
		private readonly RxAllergiesL _rxAllergiesL;
		///<summary>Names, as in the practice's list, of the patient's allergies that a rule of the template has just named, and staff went on.</summary>
		public List<string> ListAllergiesSaid=new List<string>();
		///<summary>RxAlert.RxAlertNum of all alerts of the template that were just shown, and staff went on.</summary>
		public List<long> ListRxAlertNumsSaid=new List<long>();

		///<summary></summary>
		public FormRxEdit(Patient patient,RxPat rxPat){
			//){//
			InitializeComponent();
			InitializeLayoutManager();
			_rxPat=rxPat;
			_patient=patient;
			_rxAllergiesL=new RxAllergiesL(this,textAllergies,patient.PatNum);
			_textLimits.Set<RxPat>(textDrug,nameof(RxPat.Drug));
			_textLimits.Set<RxPat>(textSig,nameof(RxPat.Sig));
			_textLimits.Set<RxPat>(textDisp,nameof(RxPat.Disp));
			_textLimits.Set<RxPat>(textRefills,nameof(RxPat.Refills));
			_textLimits.Set<RxPat>(textDosageCode,nameof(RxPat.DosageCode));
			_textLimits.Set<RxPat>(textNotes,nameof(RxPat.Notes));
			_textLimits.Set<RxPat>(textPatInstructions,nameof(RxPat.PatientInstruction));
			Lan.F(this);
		}

		private void FormRxEdit_Load(object sender, System.EventArgs e) {
			_rxAllergiesL.SetSaid(_rxPat.Drug??"",ListAllergiesSaid,ListRxAlertNumsSaid);
			_rxAllergiesL.Show();
			if(!Reads_Open()) {
				LoadRx();
			}
		}

		private void LoadRx() {
			_rxPat.IsNew=IsNew;
			_rxPatOld=_rxPat.Copy();
			if(IsNew){
				butAudit.Visible=false;
				butView.Visible=false;
				labelView.Visible=false;
				_sheet=null;
				_userProvider=Providers.GetProv(Security.CurUser.ProvNum);
				comboClinic.SelectClinicOfRow(_patient.ClinicNum,isNew:true);
				if(PrefC.GetBool(PrefName.ElectronicRxClinicUseSelected)){
					comboClinic.ClinicNumSelected=Clinics.ClinicNum;
				}
				if(_userProvider!=null && !_userProvider.IsSecondary) {//Only set the provider on the Rx if the provider is not a hygienist.
					if(PrefC.GetBool(PrefName.ShowFeatureEhr)) {//Is CPOE
						labelCPOE.Visible=true;
						comboProv.Enabled=false;
						butPickProv.Enabled=false;
					}
				}
			}
			else {
				_sheet=GetSheet();
				comboClinic.SelectClinicOfRow(_rxPat.ClinicNum);
				if(_sheet==null){
					butView.Visible=false;
					labelView.Visible=false;
				}
				else{
					butPrint.Visible=false;
				}
				if(!Security.IsAuthorized(EnumPermType.RxEdit)) {
					textDate.Enabled=false;
					checkControlled.Enabled=false;
					checkProcRequired.Enabled=false;
					comboProcCode.Enabled=false;
					textDaysOfSupply.Enabled=false;
					textDrug.Enabled=false;
					textSig.Enabled=false;
					textDisp.Enabled=false;
					textRefills.Enabled=false;
					textPatInstructions.Enabled=false;
					comboProv.Enabled=false;
					butPickProv.Enabled=false;
					textDosageCode.Enabled=false;
					textNotes.Enabled=false;
					butPick.Enabled=false;
					comboSendStatus.Enabled=false;
					butDelete.Enabled=false;
					comboClinic.Enabled=false;
					butSave.Enabled=false;
				}
			}
			//security is handled on the Rx button click in the Chart module
			textDate.Text=_rxPat.RxDate.Year<1880 ? "" : _rxPat.RxDate.ToString("d");
			checkControlled.Checked=_rxPat.IsControlled;
			comboProcCode.Items.Clear();
			if(PrefC.GetBool(PrefName.RxHasProc)) {
				checkProcRequired.Checked=_rxPat.IsProcRequired;
				comboProcCode.Items.Add(Lan.g(this,"none"));
				comboProcCode.SelectedIndex=0;
				List <ProcedureCode> listProcedureCodes=ProcedureCodes.GetListDeep();
				DateTime dateRx=PIn.Date(textDate.Text);
				if(dateRx.Year < 1880) {
					dateRx=DateTime.Today;
				}
				_listProceduresInUse=GetProcedures(dateRx);
				for(int i=0;i<_listProceduresInUse.Count;i++) {
					ProcedureCode procedureCode = ProcedureCodes.GetProcCode(_listProceduresInUse[i].CodeNum,listProcedureCodes);
					string itemText=Lan.g("enumProcStat",_listProceduresInUse[i].ProcStatus.ToString());
					if(IsInProcess(_listProceduresInUse[i])) {
						itemText=Lan.g("enumProcStat",ProcStatExt.InProcess);
					}
					if(_listProceduresInUse[i].ProcStatus==ProcStat.C) {
						itemText+=" "+_listProceduresInUse[i].DateComplete.ToShortDateString();
					}
					else {
						itemText+=" "+_listProceduresInUse[i].DateTP.ToShortDateString();
					}
					itemText+=" "+Procedures.GetDescription(_listProceduresInUse[i]);
					comboProcCode.Items.Add(itemText);
					if(_listProceduresInUse[i].ProcNum==_rxPat.ProcNum) {
						comboProcCode.SelectedIndex=comboProcCode.Items.Count-1;
					}
				}
				if(_rxPat.DaysOfSupply!=0) {
					textDaysOfSupply.Text=POut.Double(_rxPat.DaysOfSupply);
				}
			}
			else {
				checkProcRequired.Enabled=false;
				labelProcedure.Enabled=false;
				comboProcCode.Enabled=false;
				labelDaysOfSupply.Enabled=false;
				textDaysOfSupply.Enabled=false;
			}
			for(int i=0;i<Enum.GetNames(typeof(RxSendStatus)).Length;i++) {
				comboSendStatus.Items.Add(Enum.GetNames(typeof(RxSendStatus))[i]);
			}
			comboSendStatus.SelectedIndex=(int)_rxPat.SendStatus;
			textDrug.Text=_rxPat.Drug;
			textSig.Text=_rxPat.Sig;
			textDisp.Text=_rxPat.Disp;
			textRefills.Text=_rxPat.Refills;
			textPatInstructions.Text=_rxPat.PatientInstruction;
			if(PrefC.GetBool(PrefName.ShowFeatureEhr)){
				textDosageCode.Text=_rxPat.DosageCode;
			}
			else{
				labelDosageCode.Visible=false;
				textDosageCode.Visible=false;
			}
			textNotes.Text=_rxPat.Notes;
			textPharmInfo.Text=_rxPat.ErxPharmacyInfo;
			textPharmacy.Text=Pharmacies.GetDescription(_rxPat.PharmacyNum);
			FillComboProvNum();
			if(comboProv.Items.Count==0) {
				MsgBox.Show(this,"No providers available from clinic with a DEA#");
				DialogResult=DialogResult.Cancel;
			}
		}

		///<summary>Fill the provider combobox with items depending on the clinic selected</summary>
		private void FillComboProvNum() { 
			comboProv.Items.Clear();
			List<Provider> listProviders = Providers.GetProvsForClinicList(new List<long>{0, comboClinic.ClinicNumSelected}).Where(x => !x.IsNotPerson).ToList();
			if(_userProvider!=null && !listProviders.Any(x => x.ProvNum==_userProvider.ProvNum) && !_userProvider.IsNotPerson) {
				listProviders.Add(_userProvider);
			}
			if(PrefC.GetBool(PrefName.RxHideProvsWithoutDEA)) {
				List<long> listProvNums=listProviders.Select(x => x.ProvNum).ToList();
				List<long> listProviderNumsToKeep = ProviderClinics.GetByProvNumsAndClinicNum(listProvNums,comboClinic.ClinicNumSelected,includeUnsassigned:true)
				.Where(x => !x.DEANum.IsNullOrEmpty())
				.Select(x => x.ProvNum)
				.ToList();
				listProviders = listProviders.Where(x => listProviderNumsToKeep.Contains(x.ProvNum)).ToList();
				if(_rxPat.ProvNum != 0 && listProviders.FindIndex(x=> x.ProvNum==_rxPat.ProvNum) == -1) {//because List<T>.Contains can't manage to find a provider that is in the list
					Provider provider = Providers.GetProv(_rxPat.ProvNum);
					if(!provider.IsNotPerson) {
						listProviders.Add(provider);
					}
				}
			}
			comboProv.Items.AddProvsAbbr(listProviders);
			if(_rxPat.ProvNum==0) {//If new Rx 
				if(_userProvider!=null && listProviders.Any(x=>x.ProvNum==_userProvider.ProvNum)) {
					comboProv.SetSelectedProvNum(_userProvider.ProvNum);
				}
				else if(listProviders.Any(x=>x.ProvNum==_patient.PriProv)) {//Select the patient's primary provider, if possible.
					comboProv.SetSelectedProvNum(_patient.PriProv);
				}
				else if(listProviders.Count==1) {
					comboProv.SetSelectedProvNum(listProviders[0].ProvNum);
				}
				else {
					//no provider will be selected.  This will be caught at OK click.
				}
			}
			else {
				comboProv.SetSelectedProvNum(_rxPat.ProvNum);//Use prov from Rx
			}
		}

		private void butPickProv_Click(object sender,EventArgs e) {
			FrmProviderPick frmProviderPick = new FrmProviderPick(comboProv.Items.GetAll<Provider>());
			frmProviderPick.ProvNumSelected=comboProv.GetSelectedProvNum();
			frmProviderPick.ShowDialog();
			if(!frmProviderPick.IsDialogOK) {
				return;
			}
			comboProv.SetSelectedProvNum(frmProviderPick.ProvNumSelected);
		}

		private void butPick_Click(object sender,EventArgs e) {
			using FormPharmacies formPharmacies=new FormPharmacies();
			formPharmacies.IsSelectionMode=true;
			formPharmacies.PharmacyNumSelected=_rxPat.PharmacyNum;
			formPharmacies.ShowDialog();
			if(formPharmacies.DialogResult!=DialogResult.OK){
				return;
			}
			_rxPat.PharmacyNum=formPharmacies.PharmacyNumSelected;
			textPharmacy.Text=Pharmacies.GetDescription(_rxPat.PharmacyNum);
		}

		private void butAudit_Click(object sender,EventArgs e) {
			FrmAuditOneType frmAuditOneType=new FrmAuditOneType(AuditRecordKind.Prescription,_rxPat.PatNum,Lan.g(this,"Audit Trail for Rx"),_rxPat.RxNum);
			frmAuditOneType.ShowDialog();
		}

		///<summary>RX-ALLERGIES: asks about the patient's allergies that the drug meets. The RxNorm number belongs to the drug as it was chosen.</summary>
		private bool IsToPrescribe() {
			return _rxAllergiesL.IsToPrescribe(textDrug.Text,textDrug.Text!=(_rxPatOld.Drug??"") ? 0 : RxCui!=0 ? RxCui : _rxPat.RxCui);
		}

		///<summary>RX-ALLERGIES: saves what is about to be printed, and asks, also about an allergy of an old one that was entered since. False: it is not printed.</summary>
		private bool SaveToPrint() {
			RxAllergyAsk rxAllergyAsk=_rxAllergiesL.GetAsk(textDrug.Text);
			if(rxAllergyAsk==null) {
				return IsToPrescribe() && SaveRx();
			}
			return SaveRx() && ClinicalL.TrySave(() => PrescriptionSaves.AskBeforePrint(new List<RxPat> { _rxPat },rxAllergyAsk));
		}

		///<summary>Attempts to save, returning true if successful.</summary>
		private bool SaveRx(){
			if(_textLimits.IsTooLong()) {
				return false;
			}
			if(!textDate.IsValid() 
				|| (textDaysOfSupply.Text!="" && !textDaysOfSupply.IsValid())) 
			{
				MessageBox.Show(Lan.g(this,"Please fix data entry errors first."));
				return false;
			}
			if(textDate.Text=="" && (IsNew || _rxPatOld.RxDate.Year>=1880)) {//only one stored earlier has none, for example from an electronic prescription service
				MessageBox.Show(Lan.g(this,"Please enter a date."));
				return false;
			}
			long selectedProvNum=comboProv.GetSelectedProvNum();//zero if nothing selected
			if(selectedProvNum==0) {//Happens if the patient's primary provider is not in the list of providers or the logged in user is not a provider. 
				MessageBox.Show(Lan.g(this,"Please select a provider."));
				return false;
			}
			//Prevents prescriptions from being added that have a provider selected that is past their term date
			List<long> listInvalidProvNums=Providers.GetInvalidProvsByTermDate(new List<long> { selectedProvNum },DateTime.Now);
			if(listInvalidProvNums.Count > 0) {
				MsgBox.Show(this,"The provider selected has a Term Date prior to today. Please select another provider.");
				return false;
			}
			bool isSentNow=comboSendStatus.SelectedIndex!=(int)RxSendStatus.Unsent && comboSendStatus.SelectedIndex!=(int)_rxPatOld.SendStatus;
			RxAllergyAsk rxAllergyAsk=_rxAllergiesL.GetAsk(textDrug.Text);//else the API asks, with the same rule
			if(rxAllergyAsk==null && (IsNew || textDrug.Text!=(_rxPatOld.Drug??"") || isSentNow) && !IsToPrescribe()) {//not when only the directions of a stored one change
				return false;
			}
			_rxPat.ProvNum=selectedProvNum;
			_rxPat.RxDate=PIn.Date(textDate.Text);
			_rxPat.Drug=textDrug.Text;
			_rxPat.IsControlled=checkControlled.Checked;
			if(PrefC.GetBool(PrefName.RxHasProc)) {
				_rxPat.IsProcRequired=checkProcRequired.Checked;
				if(comboProcCode.SelectedIndex==0) {//none
					_rxPat.ProcNum=0;
				}
				else {
					_rxPat.ProcNum=_listProceduresInUse[comboProcCode.SelectedIndex-1].ProcNum;
				}
				_rxPat.DaysOfSupply=PIn.Double(textDaysOfSupply.Text);
			}
			_rxPat.Sig=textSig.Text;
			_rxPat.Disp=textDisp.Text;
			_rxPat.Refills=textRefills.Text;
			_rxPat.DosageCode=textDosageCode.Text;
			_rxPat.Notes=textNotes.Text;
			_rxPat.SendStatus=(RxSendStatus)comboSendStatus.SelectedIndex;
			_rxPat.PatientInstruction=textPatInstructions.Text;
			_rxPat.ClinicNum=comboClinic.GetClinicNumToStore(_rxPat.ClinicNum);//If no selection, don't change the ClinicNum
			// hook for additional authorization before prescription is saved
			bool[] boolArrayAuthorized=new bool[1] { false };
			if(Plugins.HookMethod(this,"FormRxEdit.SaveRx_Authorize",boolArrayAuthorized,Providers.GetProv(selectedProvNum),_rxPat,_rxPatOld)) {
				if(!boolArrayAuthorized[0]) {
					return false;
				}
			}
			bool isPharmClinicSaved=false;
			//pharmacy is set when using pick button.
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: with its lines in the security log and the pharmacy's link to the clinic
				bool isSent=true;
				if(!ClinicalL.TrySave(() => {
					if(IsNew) {
						MedOrderNum=PrescriptionSaves.Insert(_rxPat,RxDefNum,rxAllergyAsk);
					}
					else {
						isSent=PrescriptionSaves.Update(_rxPat,_rxPatOld,rxAllergyAsk);
					}
				})) {
					return false;
				}
				if(IsNew && FormProcGroup.IsOpen) {
					FormProcGroup.RxNum=_rxPat.RxNum;
				}
				isPharmClinicSaved=isSent;
			}
			else if(IsNew){
				_rxPat.RxNum=RxPats.Insert(_rxPat);
				SecurityLogs.MakeLogEntry(EnumPermType.RxCreate,_rxPat.PatNum,"CREATED("+_rxPat.RxDate.ToShortDateString()+","+_rxPat.Drug+","
					+RecordReferenceText.Of(RecordKind.Provider,_rxPat.ProvNum)+",Disp:"+_rxPat.Disp+",Refills:"+_rxPat.Refills+")",_rxPat.RxNum,DateTime.MinValue);//No date previous needed, new Rx Pat
				if(FormProcGroup.IsOpen){
					FormProcGroup.RxNum=_rxPat.RxNum;
				}
			}
			else{
				if(RxPats.Update(_rxPat,_rxPatOld)) {
					//The rx has changed, make an edit entry.
					SecurityLogs.MakeLogEntry(EnumPermType.RxEdit,_rxPat.PatNum,"FROM("+_rxPatOld.RxDate.ToShortDateString()+","+_rxPatOld.Drug+","
						+RecordReferenceText.Of(RecordKind.Provider,_rxPatOld.ProvNum)+","+_rxPatOld.Disp+","+_rxPatOld.Refills+")"+"\r\nTO("+_rxPat.RxDate.ToShortDateString()+","+_rxPat.Drug+","
						+RecordReferenceText.Of(RecordKind.Provider,_rxPat.ProvNum)+","+_rxPat.Disp+","+_rxPat.Refills+")",_rxPat.RxNum,_rxPatOld.DateTStamp);
					if(_rxPat.SendStatus!=_rxPatOld.SendStatus) {//Make an additional log entry only if the send status changed
						SecurityLogs.MakeLogEntry(EnumPermType.RxEdit,_rxPat.PatNum,"Send Status of Rx "+_rxPat.Drug+" changed from "+_rxPatOld.SendStatus+" to "+_rxPat.SendStatus,
							_rxPat.RxNum,_rxPatOld.DateTStamp);
					}
				}
			}
			//If there is not a link for the current PharmClinic combo, make one.
			if(!isPharmClinicSaved && _rxPat.ClinicNum>=0 && Pharmacies.GetOne(_rxPat.PharmacyNum)!=null && PharmClinics.GetOneForPharmacyAndClinic(_rxPat.PharmacyNum,_rxPat.ClinicNum)==null) {
				SetupSaveL.TrySave(() => PharmClinics.Insert(new PharmClinic(_rxPat.PharmacyNum,_rxPat.ClinicNum)));//refused, the prescription is saved all the same
			}
			bool isNewWas=IsNew;
			IsNew=false;//so that we can save it again after printing if needed.
			_isStoredHere=true;
			if(!ClinicalCalls.IsOn() && RxDefNum!=0 && (isNewWas || MedOrderNum!=0 || _isMedicationMissing)) {
				try {
					SaveMedication(isFirst:isNewWas || _isMedicationMissing);
					_isMedicationMissing=false;
				}
				catch(Exception ex) {
					_isMedicationMissing|=isNewWas;
					_rxPatOld=_rxPat.Copy();
					FailureLog.Write("Prescription "+_rxPat.RxNum+" is saved, but not in the patient's medications",ex);
					FriendlyException.Show(Lan.g(this,"The prescription is saved, but it could not be written into the patient's medications. Save again: the prescription is not added twice."),ex);
					return false;
				}
			}
			//The next save and its log line start from what is saved now.
			RxPat rxPatSaved=OpenPmsDentalBusiness.Api.ApiRouting.IsReadInThisBuild(OpenPmsDentalBusiness.Api.ApiArea.Clinical) ? null : RxPats.GetRx(_rxPat.RxNum);//only the log line of a save without the API has the time
			if(rxPatSaved!=null) {
				_rxPat.DateTStamp=rxPatSaved.DateTStamp;
			}
			_rxPatOld=_rxPat.Copy();
			return true;
		}

		///<summary>A template's prescription goes into the patient's medications with its first save, which printing can be, and is counted once; a later save in this window
		///brings the medication up to date.</summary>
		private void SaveMedication(bool isFirst) {
			MedOrderNum=MedicationPats.InsertOrUpdateMedOrderForRx(_rxPat,RxCui,isProvOrder:Security.CurUser.ProvNum!=0);
			if(!isFirst) {
				return;
			}
			EhrMeasureEvent ehrMeasureEvent=new EhrMeasureEvent();
			ehrMeasureEvent.DateTEvent=DateTime.Now;
			ehrMeasureEvent.EventType=EhrMeasureEventType.CPOE_MedOrdered;
			ehrMeasureEvent.PatNum=_patient.PatNum;
			ehrMeasureEvent.MoreInfo="";
			ehrMeasureEvent.FKey=MedOrderNum;
			EhrMeasureEvents.Insert(ehrMeasureEvent);
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			if(IsNew) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(MessageBox.Show(Lan.g(this,"Delete Prescription?"),"",MessageBoxButtons.OKCancel)!=DialogResult.OK) {
				return;
			}
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: the API writes the security log
				if(ClinicalL.TrySave(() => RxPats.Delete(_rxPat.RxNum))) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.RxEdit,_rxPat.PatNum,"FROM("+_rxPatOld.RxDate.ToShortDateString()+","+_rxPatOld.Drug+","+RecordReferenceText.Of(RecordKind.Provider,_rxPatOld.ProvNum)+","+_rxPatOld.Disp+","+_rxPatOld.Refills+")"+"\r\nTO('deleted')",_rxPat.RxNum,_rxPatOld.DateTStamp);
			RxPats.Delete(_rxPat.RxNum);
			DialogResult=DialogResult.OK;	
		}
		
		private void butPrintPatInstructions_Click(object sender,EventArgs e) {
			PrintRx(true);
		}

		private void butPrint_Click(object sender, System.EventArgs e) {
			if(!PrintRx(false)) {
				return;
			}
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: the status and the line in the security log, as in the list of prescriptions
				ClinicalL.TrySave(() => PrescriptionSaves.SavePrinted(new List<RxPat> { _rxPat },_rxAllergiesL.GetAsk(_rxPat.Drug)));
			}
			else {
				if(_rxPat.SendStatus!=RxSendStatus.InElectQueue && _rxPat.SendStatus!=RxSendStatus.SentElect && _rxPat.SendStatus!=RxSendStatus.Printed) {
					SecurityLogs.MakeLogEntry(EnumPermType.RxEdit,_rxPat.PatNum,"Send Status of Rx "+_rxPat.Drug+" changed from "+_rxPat.SendStatus+" to Printed",_rxPat.RxNum,_rxPat.DateTStamp);
					_rxPat.SendStatus=RxSendStatus.Printed;
					RxPats.Update(_rxPat);
				}
				SecurityLogs.MakeLogEntry(EnumPermType.RxEdit,_rxPat.PatNum,"Printed as: "+_rxPat.RxDate.ToShortDateString()+","+_rxPat.Drug+","+RecordReferenceText.Of(RecordKind.Provider,_rxPat.ProvNum)+",Disp:"+_rxPat.Disp+",Refills:"+_rxPat.Refills,_rxPat.RxNum, _rxPat.DateTStamp);
			}
			TriggerNew();
			DialogResult=DialogResult.OK;
		}

		///<summary>The automations of a new prescription, once.</summary>
		private void TriggerNew() {
			if(!_rxPat.IsNew || _isNewTriggered) {
				return;
			}
			_isNewTriggered=true;
			AutomationL.Trigger(EnumAutomationTrigger.RxCreate,new List<string>(),_patient.PatNum,0,new List<RxPat>() { _rxPat });
		}

		///<summary>A prescription that was stored before a print, and then the print was cancelled and the window closed, is there: whoever opened the window shows it, as after Save. Taken for not made, it was entered
		///again. Not at the program's own log-off: nobody is there to be shown anything, and a window of an automation would keep the user signed in.</summary>
		private void FormRxEdit_FormClosing(object sender,FormClosingEventArgs e) {
			if(_isStoredHere && DialogResult!=DialogResult.OK && !PatientNoteL.IsLogOffForced) {
				DialogResult=DialogResult.OK;
				TriggerNew();
			}
		}

		///<summary>Saves and prints the prescription.  Returns true if printing was successful.  It is saved with the status it has: Printed is set when the printer has taken it (butPrint_Click).</summary>
		private bool PrintRx(bool isInstructions) {
			if(!SaveToPrint()) {
				return false;
			}
			//This logic is an exact copy of FormRxManage.butPrintSelect_Click()'s logic when 1 Rx is selected.  
			//If this is updated, that method needs to be updated as well.
			SheetDef sheetDef;
			if(isInstructions) {
				sheetDef=SheetDefs.GetInternalOrCustom(SheetInternalType.RxInstruction);
			}
			else {
				sheetDef=SheetDefs.GetSheetsDefault(SheetTypeEnum.Rx,Clinics.ClinicNum);
			}
			_sheet=SheetUtil.CreateSheet(sheetDef,_patient.PatNum);
			SheetParameter.SetParameter(_sheet,"RxNum",_rxPat.RxNum);
			if(!FormOpenL.TryFill(_sheet)) {
				return false;
			}
			SheetUtil.CalculateHeights(_sheet);
			if(!SheetPrinting.PrintRx(_sheet,_rxPat)) {
				return false;
			}
			return true;
		}

		private void butView_Click(object sender,EventArgs e) {
			//only visible if there is already a sheet.
			if(!SaveToPrint()) {//it can be printed again from there
				return;
			}
			if(_rxPatEditData!=null) {
				Sheet sheet=Sheets.GetSheet(_sheet.SheetNum);//with its fields
				if(sheet==null) {
					MsgBox.Show(this,"The printed prescription has been deleted.");
					return;
				}
				_sheet=sheet;
			}
			else {
				SheetFields.GetFieldsAndParameters(_sheet);
			}
			FormSheetFillEdit.ShowForm(_sheet,FormSheetFillEdit_FormClosing);
		}

		private void comboClinic_SelectionChangeCommitted(object sender,EventArgs e) {
			//When the clinic changes we need to refill the provider combo for the new clinic.
			FillComboProvNum();
		}

		///<summary>Event handler for closing FormSheetFillEdit when it is non-modal.</summary>
		private void FormSheetFillEdit_FormClosing(object sender,FormClosingEventArgs e) {
			if(((FormSheetFillEdit)sender).DialogResult==DialogResult.OK) { //if user clicked cancel, then we can just stay in this form.
				DialogResult=DialogResult.OK;
			}
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(!SaveRx()){
				return;
			}
			TriggerNew();
			DialogResult=DialogResult.OK;
		}

	}
}