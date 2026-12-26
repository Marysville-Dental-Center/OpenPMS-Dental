using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using System.Linq;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental{
	/// <summary></summary>
	public partial class FormLabCaseEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		public LabCase LabCaseCur;
		private List<Laboratory> _listLaboratories;
		private List<LabTurnaround> _listLabTurnarounds;
		///<summary>The lab slip, if one exists.</summary>
		private Sheet _sheet;
		private List<Provider> _listProviders;
		public List<long> ListProcCodeNums;

		///<summary></summary>
		public FormLabCaseEdit()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			_textLimits.Set<LabCase>(textInstructions,nameof(LabCase.Instructions));
			_textLimits.Set<LabCase>(textInvoiceNumber,nameof(LabCase.InvoiceNum));
			BuildDictated();//SCRIBE-6
			InitializeLayoutManager();
			//CRM-3c (docs/specs/click-to-call.md): the lab list's menu calls the selected laboratory (its items show the lab's phone). The menu
			//has no item of its own: while the softphone is off it never opens, as before.
			if(listLab.ContextMenuStrip==null) {
				ContextMenuStrip contextMenuStripLab=new ContextMenuStrip();
				listLab.ContextMenuStrip=contextMenuStripLab;
				Disposed+=(sender,e) => contextMenuStripLab.Dispose();
			}
			ClickToCall.AddToMenu(listLab.ContextMenuStrip,() => listLab.SelectedIndex<0 || _listLaboratories==null || listLab.SelectedIndex>=_listLaboratories.Count ? null
				: CallTargets.ForNumber(CallKind.Lab,_listLaboratories[listLab.SelectedIndex].Phone));
			Lan.F(this);
		}

		private void FormLabCaseEdit_Load(object sender, System.EventArgs e) {
			if(Plugins.HookMethod(this,"FormLabCaseEdit.Load_start",LabCaseCur,IsNew)) {
				return;
			}
			if(LabCaseCur==null) {
				MsgBox.Show(this,"Lab case no longer exists.");
				DialogResult=DialogResult.Abort;//Results in form closing logic
				if(!Modal) {
					BeginInvoke((System.Action)Close);//FB-2d: beside the program, still loading
				}
				return;
			}
			Patient patient=Patients.GetPat(LabCaseCur.PatNum);
			//If pat is null, this can trickle down and allow the user to create a lab sheet with a FK to an invalid Patient. Only allow user to delete or view lab case.
			if(patient==null) {
				MsgBox.Show(this,"There is no valid Patient attached to this Labcase. Labcase can only be viewed or deleted.");
				DisableAllExcept(butDelete,textInstructions);
				textInstructions.ReadOnly=true;//Allows user to scroll and see entire instructions instead of disabling the control which doesn't allow user to scroll.
			}
			else {
				textPatient.Text=patient.GetNameFL();
			}
			LoadDictated();//SCRIBE-6: before the fields are filled from the lab case
			_labCaseOld=LabCaseCur.LabCaseNum==0 ? null : LabCaseCur.Copy();
			_listLaboratories=Laboratories.Refresh();
			//Include the current lab, even if it is hidden.
			_listLaboratories=_listLaboratories.Where(x => x.LaboratoryNum==LabCaseCur.LaboratoryNum || !x.IsHidden).ToList();
			for(int i=0;i<_listLaboratories.Count;i++){
				listLab.Items.Add(_listLaboratories[i].Description+" "+_listLaboratories[i].Phone);
				if(_listLaboratories[i].LaboratoryNum==LabCaseCur.LaboratoryNum){
					listLab.SelectedIndex=i;
				}
			}
			//Include the current provider, even if it is hidden.
			_listProviders=Providers.GetWhere(x => x.ProvNum==LabCaseCur.ProvNum || !x.IsHidden);
			comboProv.Items.AddProvsAbbr(_listProviders);
			comboProv.SetSelectedProvNum(LabCaseCur.ProvNum);
			Appointment appointment=Appointments.GetOneApt(LabCaseCur.AptNum);
			if(appointment!=null){
				if(appointment.AptStatus==ApptStatus.UnschedList){
					textAppointment.Text=Lan.g(this,"Unscheduled");
				}
				else{
					textAppointment.Text=appointment.AptDateTime.ToShortDateString()+" "+appointment.AptDateTime.ToShortTimeString();
				}
				textAppointment.Text+=", "+appointment.ProcDescript;
			}
			appointment=Appointments.GetOneApt(LabCaseCur.PlannedAptNum);
			if(appointment!=null){
				textPlanned.Text=appointment.ProcDescript;
				if(textPlanned.Text==""){
					textPlanned.Text=Lan.g(this,"Attached");
				}
			}
			if(LabCaseCur.DateTimeCreated.Year>1880){
				textDateCreated.Text=LabCaseCur.DateTimeCreated.ToString();
			}
			if(LabCaseCur.DateTimeSent.Year>1880) {
				textDateSent.Text=LabCaseCur.DateTimeSent.ToString();
			}
			if(LabCaseCur.DateTimeRecd.Year>1880) {
				textDateRecd.Text=LabCaseCur.DateTimeRecd.ToString();
			}
			if(LabCaseCur.DateTimeChecked.Year>1880) {
				textDateChecked.Text=LabCaseCur.DateTimeChecked.ToString();
			}
			if(LabCaseCur.DateTimeDue.Year>1880) {
				textDateDue.Text=LabCaseCur.DateTimeDue.ToShortDateString()+" "+LabCaseCur.DateTimeDue.ToShortTimeString();
			}
			textInstructions.Text=LabCaseCur.Instructions;
			textLabFee.Text=LabCaseCur.LabFee.ToStringNetFx("n");
			_sheet=Sheets.GetLabSlip(LabCaseCur.PatNum,LabCaseCur.LabCaseNum);
			if(_sheet==null) {
				butSlip.Text=Lan.g(this,"New Slip");
			}
			else {
				butSlip.Text=Lan.g(this,"Edit Slip");
			}
			textInvoiceNumber.Text=LabCaseCur.InvoiceNum;
			LoadGlidewell(patient);
			_snapshotAtLoad=GetSnapshot();
			Plugins.HookAddCode(this,"FormLabCaseEdit.Load_end",LabCaseCur,IsNew);
		}

		#region FB-2d: beside the program
		///<summary>FB-2d: the fields as loaded, to tell whether closing now would lose edits.</summary>
		private string _snapshotAtLoad="";

		///<summary>The fields Save writes, as one string.</summary>
		private string GetSnapshot() {
			return string.Join("\u001f",listLab.SelectedIndex.ToString(),comboProv.SelectedIndex.ToString(),textDateCreated.Text,textDateSent.Text,
				textDateRecd.Text,textDateChecked.Text,textDateDue.Text,textInstructions.Text,textLabFee.Text,textInvoiceNumber.Text);
		}

		///<summary>FB-2d: true when a field differs from what was loaded (a patient change or log off asks first).</summary>
		public bool HasUnsavedChanges() {
			return DialogResult!=DialogResult.OK && (_isDictated || GetSnapshot()!=_snapshotAtLoad);
		}

		///<summary>FB-2d: Save with every check, then close. False when a check refused: the window stays open.</summary>
		public bool SaveAndClose() {
			if(!CanLeaveDictation() || !SaveToDb()) {
				return false;
			}
			_dictationDraftBox?.Saved();
			DialogResult=DialogResult.OK;
			CloseIfBesideProgram();
			return true;
		}

		///<summary>A window shown beside the program (Show, not ShowDialog) does not close when DialogResult is set.</summary>
		private void CloseIfBesideProgram() {
			if(!Modal) {
				Close();
			}
		}
		#endregion FB-2d: beside the program

		private void textDateDue_TextChanged(object sender,EventArgs e) {
			try{
				DateTime date=DateTime.Parse(textDateDue.Text);
				textWeekday.Text=date.ToString("ddd");
			}
			catch{
				textWeekday.Text="";
			}
		}

		private void butDetach_Click(object sender,EventArgs e) {
			LabCaseCur.AptNum=0;
			textAppointment.Text="";
		}

		private void butDetachPlanned_Click(object sender,EventArgs e) {
			LabCaseCur.PlannedAptNum=0;
			textPlanned.Text="";
		}

		private void listLab_SelectedIndexChanged(object sender,EventArgs e) {
			if(listLab.SelectedIndex==-1){
				return;
			}
			_listLabTurnarounds=LabTurnarounds.GetForLab(_listLaboratories[listLab.SelectedIndex].LaboratoryNum);
			listTurnaround.Items.Clear();
			for(int i=0;i<_listLabTurnarounds.Count;i++){
				listTurnaround.Items.Add(_listLabTurnarounds[i].Description+", "+_listLabTurnarounds[i].DaysActual.ToString());
			}
		}

		private void listTurnaround_Click(object sender,EventArgs e) {
			if(listTurnaround.SelectedIndex==-1){
				return;
			}
			DateTime dateDue=LabTurnarounds.ComputeDueDate
				(MiscData.GetNowDateTime().Date,_listLabTurnarounds[listTurnaround.SelectedIndex].DaysActual);
			textDateDue.Text=dateDue.ToShortDateString()+" "+dateDue.ToShortTimeString();
			listTurnaround.SelectedIndex=-1;
		}

		private void butCreatedNow_Click(object sender,EventArgs e) {
			textDateCreated.Text=MiscData.GetNowDateTime().ToString();
		}

		private void butSentNow_Click(object sender,EventArgs e) {
			textDateSent.Text=MiscData.GetNowDateTime().ToString();
		}

		private void butRecdNow_Click(object sender,EventArgs e) {
			textDateRecd.Text=MiscData.GetNowDateTime().ToString();
		}

		private void butCheckedNow_Click(object sender,EventArgs e) {
			textDateChecked.Text=MiscData.GetNowDateTime().ToString();
		}

		/*private void buttonEmail_Click(object sender,EventArgs e) {
			int CurPatNum=CaseCur.PatNum;
			EmailMessage message=new EmailMessage();
			message.PatNum=CurPatNum;
			Patient pat=Patients.GetPat(CurPatNum);
			message.ToAddress="";//pat.Email;
			message.FromAddress=PrefC.GetString(PrefName.EmailSenderAddress");
			message.Subject=Lan.g(this,"RE: ")+pat.GetNameFL();
			using FormEmailMessageEdit FormE=new FormEmailMessageEdit(message);
			FormE.IsNew=true;
			FormE.ShowDialog();

		}*/

		private void butSlip_Click(object sender,EventArgs e) {
			if(_sheet==null) {//create new
				if(!SaveToDb()) {
					return;
				}
				Laboratory laboratory=_listLaboratories[listLab.SelectedIndex];
				SheetDef sheetDef;
				if(laboratory.Slip==0){
					sheetDef=SheetsInternal.GetSheetDef(SheetInternalType.LabSlip);
				}
				else{
					sheetDef=SheetDefs.GetSheetDef(laboratory.Slip);
				}
				_sheet=SheetUtil.CreateSheet(sheetDef,LabCaseCur.PatNum);
				SheetParameter.SetParameter(_sheet,"PatNum",LabCaseCur.PatNum);
				SheetParameter.SetParameter(_sheet,"LabCaseNum",LabCaseCur.LabCaseNum);
				if(ListProcCodeNums!=null) {
					StaticTextData staticTextData=new StaticTextData();
				List<EnumStaticTextField> listEnumStaticTextFields=SheetFiller.GetAllStaticTextFieldsForSheet(_sheet);
					StaticTextFieldDependency staticTextFieldDependency=StaticTextData.GetStaticTextDependencies(listEnumStaticTextFields);
					if(ListProcCodeNums.Count()>0) {
						staticTextFieldDependency|=StaticTextFieldDependency.ListSelectedTpProcs;
					}
					Family family=Patients.GetFamily(LabCaseCur.PatNum);
					Patient patient=Patients.GetPat(LabCaseCur.PatNum);
					staticTextData=StaticTextData.GetStaticTextData(staticTextFieldDependency,patient,family,ListProcCodeNums);
					SheetFiller.FillFields(_sheet,staticTextData: staticTextData);
				}
				else {
					SheetFiller.FillFields(_sheet);
				}
				SheetUtil.CalculateHeights(_sheet);
				using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit();
				formSheetFillEdit.SheetCur=_sheet;
				formSheetFillEdit.ShowDialog();
			}
			else {//edit existing
				SheetFields.GetFieldsAndParameters(_sheet);
				using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit();
				formSheetFillEdit.SheetCur=_sheet;
				formSheetFillEdit.ShowDialog();
			}
			//refresh
			_sheet=Sheets.GetLabSlip(LabCaseCur.PatNum,LabCaseCur.LabCaseNum);
			if(_sheet==null) {
				butSlip.Text=Lan.g(this,"New Slip");
				return;
			}
			butSlip.Text=Lan.g(this,"Edit Slip");
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			//whether new or not
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete Lab Case?")){
				return;
			}
			try{
				if(LabCaseCur.LabCaseNum!=0) {//0: a new one, which the OpenPMS API stores with Save
					LabCases.Delete(LabCaseCur.LabCaseNum);
				}
				DialogResult=DialogResult.OK;
				CloseIfBesideProgram();
			}
			catch(Exception ex){
				MessageBox.Show(ex.Message);
			}
		}

		/// <summary>Returns false if not able to save.</summary>
		private bool SaveToDb() {
			if(_textLimits.IsTooLong()) {
				return false;
			}
			if(listLab.SelectedIndex==-1){
				MsgBox.Show(this,"Please select a lab first.");
				return false;
			}
			if(comboProv.SelectedIndex==-1){
				MsgBox.Show(this,"Please select a provider first.");
				return false;
			}
			if(textDateCreated.Text!=""){
				try{
					DateTime.Parse(textDateCreated.Text);
				}
				catch{
					MsgBox.Show(this,"Date Time Created is invalid.");
					return false;
				}
			}
			if(textDateSent.Text!="") {
				try {
					DateTime.Parse(textDateSent.Text);
				}
				catch {
					MsgBox.Show(this,"Date Time Sent is invalid.");
					return false;
				}
			}
			if(textDateRecd.Text!="") {
				try {
					DateTime.Parse(textDateRecd.Text);
				}
				catch {
					MsgBox.Show(this,"Date Time Received is invalid.");
					return false;
				}
			}
			if(textDateChecked.Text!="") {
				try {
					DateTime.Parse(textDateChecked.Text);
				}
				catch {
					MsgBox.Show(this,"Date Time Checked is invalid.");
					return false;
				}
			}
			if(textDateDue.Text!="") {
				try {
					DateTime.Parse(textDateDue.Text);
				}
				catch {
					MsgBox.Show(this,"Date Time Due is invalid.");
					return false;
				}
			}
			if(!textLabFee.IsValid()) {
				MsgBox.Show(this,"Lab fee amount is invalid.");
				return false;
			}
			LabCaseCur.LaboratoryNum=_listLaboratories[listLab.SelectedIndex].LaboratoryNum;
			//AptNum
			//PlannedAptNum
			LabCaseCur.ProvNum=_listProviders[comboProv.SelectedIndex].ProvNum;
			if(textDateCreated.Text==""){
				LabCaseCur.DateTimeCreated=DateTime.MinValue;
			}
			else{
				LabCaseCur.DateTimeCreated=DateTime.Parse(textDateCreated.Text);
			}
			if(textDateSent.Text==""){
				LabCaseCur.DateTimeSent=DateTime.MinValue;
			}
			else{
				LabCaseCur.DateTimeSent=DateTime.Parse(textDateSent.Text);
			}
			if(textDateRecd.Text==""){
				LabCaseCur.DateTimeRecd=DateTime.MinValue;
			}
			else{
				LabCaseCur.DateTimeRecd=DateTime.Parse(textDateRecd.Text);
			}
			if(textDateChecked.Text==""){
				LabCaseCur.DateTimeChecked=DateTime.MinValue;
			}
			else{
				LabCaseCur.DateTimeChecked=DateTime.Parse(textDateChecked.Text);
			}
			if(textDateDue.Text==""){
				LabCaseCur.DateTimeDue=DateTime.MinValue;
			}
			else{
				LabCaseCur.DateTimeDue=DateTime.Parse(textDateDue.Text);
			}
			LabCaseCur.Instructions=textInstructions.Text;
			LabCaseCur.LabFee=PIn.Double(textLabFee.Text);
			LabCaseCur.InvoiceNum=textInvoiceNumber.Text;
			object[] objectArrayParameters= { true };
			Plugins.HookAddCode(this,"FormLabCaseEdit.SaveToDb_update",objectArrayParameters);
			if(!(bool)objectArrayParameters[0]) {
				return false;
			}
			if(AppointmentCalls.IsOn()) {
				return Routed_SaveToDb();
			}
			try{
				//if(IsNew){//No.  Always created ahead of time
				LabCases.Update(LabCaseCur);
			}
			catch(ApplicationException ex){
				MessageBox.Show(ex.Message);
				return false;
			}
			SaveGlidewellProducts();
			return true;
		}

		///<summary>MA-ROUTE-APPT: the lab case as it is stored; null for one that is not.</summary>
		private LabCase _labCaseOld;

		///<summary>MA-ROUTE-APPT: the lab case with its products in one request. A new one gets its number here.</summary>
		private bool Routed_SaveToDb() {
			List<LabCaseProduct> listLabCaseProducts=null;
			bool isSaved=AppointmentL.TrySave(this,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				listLabCaseProducts=LabSaves.SaveCase(LabCaseCur,_labCaseOld,_isGlidewellShown ? _listLabCaseProducts : null);
			});
			if(!isSaved) {
				return false;
			}
			_labCaseOld=LabCaseCur.Copy();
			if(_isGlidewellShown) {
				_listLabCaseProducts=listLabCaseProducts;
				FillGwProducts();
			}
			return true;
		}

		private void butSave_Click(object sender,System.EventArgs e) {
			if(!CanLeaveDictation() || !SaveToDb()) {
				return;
			}
			_dictationDraftBox?.Saved();
			DialogResult=DialogResult.OK;
			CloseIfBesideProgram();
		}

		private void FormLabCaseEdit_FormClosing(object sender,FormClosingEventArgs e) {
			if(DialogResult==DialogResult.OK) {
				return;
			}
			if(!CanLeaveDictation()) {
				e.Cancel=true;
				return;
			}
			if(!IsNew) {
				return;
			}
			if(IsSentToGlidewell()) {
				//Sending saved the lab case and Glidewell has it now, so it stays, like a lab case with a slip.
				return;
			}
			if(LabCaseCur.LabCaseNum==0) {
				return;//through the OpenPMS API: never stored
			}
			if(AppointmentCalls.IsOn() && _sheet==null) {
				AppointmentL.TrySave(this,() => LabCases.Delete(LabCaseCur.LabCaseNum));
				return;
			}
			if(_sheet==null) {
				LabCases.Delete(LabCaseCur.LabCaseNum);
			}
			else {//user created and possibly printed a lab slip.  We can't let them delete this lab case
				//lab cases are always created ahead of time, so no need to save here
			}
		}

	}
}