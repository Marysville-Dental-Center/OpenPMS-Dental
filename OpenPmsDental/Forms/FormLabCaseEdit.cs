using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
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
		///<summary>The lab case, or LabCaseNumToRead for one that the window reads by itself.</summary>
		public LabCase LabCaseCur;
		///<summary>The number of a stored lab case, in place of LabCaseCur.</summary>
		public long LabCaseNumToRead;
		///<summary>Whether Delete deleted it, with DialogResult OK as Save.</summary>
		public bool IsDeleted { get; private set; }
		///<summary>The patient of a new lab case, from the window that has read them. Null: read when it opens.</summary>
		public Patient PatientCur;
		private List<Laboratory> _listLaboratories;
		private List<LabTurnaround> _listLabTurnarounds;
		///<summary>The lab slip, 0 for none.</summary>
		private long _sheetNumSlip;
		private List<Provider> _listProviders;
		///<summary>The procedures chosen in the treatment plan, which the lab slip names. Null when opened elsewhere.</summary>
		public List<long> ListProcNums;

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
			if(!ReadLabCase()) {
				DialogResult=DialogResult.Cancel;
				if(!Modal) {
					OpeningWindow.CloseLater(this);
				}
				return;
			}
			if(Plugins.HookMethod(this,"FormLabCaseEdit.Load_start",LabCaseCur,IsNew)) {
				return;
			}
			if(LabCaseCur==null) {
				MsgBox.Show(this,"Lab case no longer exists.");
				DialogResult=DialogResult.Abort;//Results in form closing logic
				if(!Modal) {
					OpeningWindow.CloseLater(this);//FB-2d: beside the program, still loading
				}
				return;
			}
			Patient patient=IsReadThroughApi && LabCaseCur.LabCaseNum!=0 ? _labCaseWindow.Patient : PatientCur??Patients.GetPat(LabCaseCur.PatNum);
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
			_listLaboratories=_listLaboratoriesAll;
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
			Appointment appointment=GetAppointment(LabCaseCur.AptNum);
			if(appointment!=null){
				if(appointment.AptStatus==ApptStatus.UnschedList){
					textAppointment.Text=Lan.g(this,"Unscheduled");
				}
				else{
					textAppointment.Text=appointment.AptDateTime.ToShortDateString()+" "+appointment.AptDateTime.ToShortTimeString();
				}
				textAppointment.Text+=", "+appointment.ProcDescript;
			}
			appointment=GetAppointment(LabCaseCur.PlannedAptNum);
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
			_sheetNumSlip=IsReadThroughApi ? _labCaseWindow?.LabSlipSheetNum??0 : Sheets.GetLabSlip(LabCaseCur.PatNum,LabCaseCur.LabCaseNum)?.SheetNum??0;
			SetTextOfSlip();
			textInvoiceNumber.Text=LabCaseCur.InvoiceNum;
			LoadGlidewell(patient);
			_snapshotAtLoad=GetSnapshot();
			Plugins.HookAddCode(this,"FormLabCaseEdit.Load_end",LabCaseCur,IsNew);
		}

		private void SetTextOfSlip() {
			butSlip.Text=_sheetNumSlip==0 ? Lan.g(this,"New Slip") : Lan.g(this,"Edit Slip");
		}

		#region READS-APPT: through the OpenPMS API
		private static bool IsReadThroughApi {
			get { return ApiListWindow.IsReadThroughApi; }
		}

		///<summary>The API's answer; null for a new lab case.</summary>
		private LabCaseWindow _labCaseWindow;
		private List<Laboratory> _listLaboratoriesAll;
		///<summary>The appointment that a dictated new lab case is for.</summary>
		private Appointment _appointmentOfNew;
		private readonly Dictionary<long,List<LabTurnaround>> _dictLabTurnarounds=new Dictionary<long,List<LabTurnaround>>();

		///<summary>What the window shows, in one wait. LabCaseCur is null after it when the lab case is gone. False, having said why, when there is no answer.</summary>
		private bool ReadLabCase() {
			long labCaseNum=LabCaseCur?.LabCaseNum??LabCaseNumToRead;
			if(!IsReadThroughApi) {
				if(LabCaseCur==null && labCaseNum!=0) {
					LabCaseCur=LabCases.GetOne(labCaseNum);
				}
				_listLaboratoriesAll=Laboratories.Refresh();
				return true;
			}
			bool isRead=ApiListWindow.TryRead(this,() => {
				_listLaboratoriesAll=Laboratories.Refresh();
				if(labCaseNum==0) {
					_appointmentOfNew=LabCaseReads.GetAppointment(_aptNumDictated);
					return;
				}
				_labCaseWindow=LabCaseReads.GetWindow(labCaseNum);
				if(_labCaseWindow!=null && _labCaseWindow.LabCase.LaboratoryNum!=0) {
					_dictLabTurnarounds[_labCaseWindow.LabCase.LaboratoryNum]=LabTurnarounds.GetForLab(_labCaseWindow.LabCase.LaboratoryNum);//choosing it asks for them
				}
			});
			if(!isRead) {
				return false;
			}
			if(labCaseNum!=0) {
				LabCaseCur=_labCaseWindow?.LabCase;
				_labCaseStored=_labCaseWindow?.Stored;
			}
			return true;
		}

		private Appointment GetAppointment(long aptNum) {
			if(!IsReadThroughApi) {
				return Appointments.GetOneApt(aptNum);
			}
			return new[] { _labCaseWindow?.Appointment,_labCaseWindow?.AppointmentPlanned,_appointmentOfNew }.FirstOrDefault(x => x!=null && x.AptNum==aptNum);
		}

		///<summary>The turnaround times of a laboratory, each read once; none, having said why, when there is no answer.</summary>
		private List<LabTurnaround> GetLabTurnarounds(long laboratoryNum) {
			if(!IsReadThroughApi) {
				return LabTurnarounds.GetForLab(laboratoryNum);
			}
			if(!_dictLabTurnarounds.ContainsKey(laboratoryNum)) {
				List<LabTurnaround> listLabTurnarounds=null;
				if(!ApiListWindow.TryRead(this,() => listLabTurnarounds=LabTurnarounds.GetForLab(laboratoryNum))) {
					return new List<LabTurnaround>();
				}
				_dictLabTurnarounds[laboratoryNum]=listLabTurnarounds;
			}
			return _dictLabTurnarounds[laboratoryNum];
		}

		///<summary>Whether there is a slip now, after its window.</summary>
		private void ReadSlip() {
			if(!IsReadThroughApi) {
				_sheetNumSlip=Sheets.GetLabSlip(LabCaseCur.PatNum,LabCaseCur.LabCaseNum)?.SheetNum??0;
				return;
			}
			LabCaseWindow labCaseWindow=null;
			if(ApiListWindow.TryRead(this,() => labCaseWindow=LabCaseReads.GetWindow(LabCaseCur.LabCaseNum))) {
				_sheetNumSlip=labCaseWindow?.LabSlipSheetNum??0;
			}
		}
		#endregion READS-APPT: through the OpenPMS API

		#region FB-2d: beside the program
		///<summary>FB-2d: the fields as loaded, to tell whether closing now would lose edits.</summary>
		private string _snapshotAtLoad="";

		///<summary>The fields Save writes, as one string.</summary>
		private string GetSnapshot() {
			return string.Join("\u001f",listLab.SelectedIndex.ToString(),comboProv.SelectedIndex.ToString(),textDateCreated.Text,textDateSent.Text,
				textDateRecd.Text,textDateChecked.Text,textDateDue.Text,textInstructions.Text,textLabFee.Text,textInvoiceNumber.Text,
				(LabCaseCur?.AptNum??0).ToString(),(LabCaseCur?.PlannedAptNum??0).ToString());//Detach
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
			_listLabTurnarounds=GetLabTurnarounds(_listLaboratories[listLab.SelectedIndex].LaboratoryNum);
			listTurnaround.Items.Clear();
			for(int i=0;i<_listLabTurnarounds.Count;i++){
				listTurnaround.Items.Add(_listLabTurnarounds[i].Description+", "+_listLabTurnarounds[i].DaysActual.ToString());
			}
		}

		private void listTurnaround_Click(object sender,EventArgs e) {
			if(listTurnaround.SelectedIndex==-1){
				return;
			}
			int daysActual=_listLabTurnarounds[listTurnaround.SelectedIndex].DaysActual;
			DateTime dateDue=DateTime.MinValue;
			void ComputeDueDate() {
				dateDue=LabTurnarounds.ComputeDueDate(MiscData.GetNowDateTime().Date,daysActual);
			}
			if(!IsReadThroughApi) {
				ComputeDueDate();
			}
			else if(!ApiListWindow.TryRead(this,ComputeDueDate)) {//the holidays
				listTurnaround.SelectedIndex=-1;
				return;
			}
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
			Sheet sheet;
			if(_sheetNumSlip==0) {//create new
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
				sheet=SheetUtil.CreateSheet(sheetDef,LabCaseCur.PatNum);
				SheetParameter.SetParameter(sheet,"PatNum",LabCaseCur.PatNum);
				SheetParameter.SetParameter(sheet,"LabCaseNum",LabCaseCur.LabCaseNum);
				if(!FormOpenL.TryFill(sheet,staticTextData:StaticTextData.GetForChosenProcs(ListProcNums))) {
					return;//there is none yet
				}
				SheetUtil.CalculateHeights(sheet);
			}
			else {//edit existing
				sheet=Sheets.GetSheet(_sheetNumSlip);
			}
			if(sheet==null || sheet.IsDeleted) {
				MsgBox.Show(this,"The lab slip was deleted.");
			}
			else {
				using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit();
				formSheetFillEdit.SheetCur=sheet;
				formSheetFillEdit.ShowDialog();
			}
			//refresh
			ReadSlip();
			SetTextOfSlip();
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			//whether new or not
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete Lab Case?")){
				return;
			}
			try{
				if(LabCaseCur.LabCaseNum!=0) {//0: a new one, which the OpenPMS API stores with Save
					LabCases.Delete(LabCaseCur.LabCaseNum,_labCaseStored);
				}
				IsDeleted=true;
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
		///<summary>READS-APPT: its version, for its saves without a read before each. Null when the window did not read it through the API.</summary>
		private LabCaseStored _labCaseStored;

		///<summary>MA-ROUTE-APPT: the lab case with its products in one request. A new one gets its number here.</summary>
		private bool Routed_SaveToDb() {
			List<LabCaseProduct> listLabCaseProducts=null;
			bool isSaved=AppointmentL.TrySave(this,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				_labCaseStored??=IsReadThroughApi ? new LabCaseStored() : null;//a new one, from this save on
				listLabCaseProducts=LabSaves.SaveCase(LabCaseCur,_labCaseOld,_isGlidewellShown ? _listLabCaseProducts : null,_labCaseOld==null ? null : _listLabCaseProductsOld,_labCaseStored);
			});
			if(!isSaved) {
				return false;
			}
			_labCaseOld=LabCaseCur.Copy();
			if(_isGlidewellShown) {
				_listLabCaseProducts=listLabCaseProducts;
				_listLabCaseProductsOld=listLabCaseProducts.ConvertAll(x => x.Copy());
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
			if(AppointmentCalls.IsOn() && _sheetNumSlip==0) {
				AppointmentL.TrySave(this,() => {
					try {
						LabCases.Delete(LabCaseCur.LabCaseNum,_labCaseStored);
					}
					catch(ApiInUseException) {
						//It was sent to Glidewell, or has a slip by now: it stays, as above and below.
					}
				});
				return;
			}
			if(_sheetNumSlip==0) {
				LabCases.Delete(LabCaseCur.LabCaseNum);
			}
			else {//user created and possibly printed a lab slip.  We can't let them delete this lab case
				//lab cases are always created ahead of time, so no need to save here
			}
		}

	}
}