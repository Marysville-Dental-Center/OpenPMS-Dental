using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using WpfControls;
using WpfControls.UI;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental {
///<summary></summary>
	public partial class FrmReferralEdit:FrmODBase {
		///<summary>An SSN with its two dashes. The nine digits alone are stored (Referrals.GetSsnToStore).</summary>
		private const int SSN_TYPED_MAX=11;
		///<summary>The number is stored or not, and this computer wasn't told.</summary>
		private bool _isSsnNotKnown;
		///<summary></summary>
		public bool IsNew;
		///<summary></summary>
		private bool _isPatient;
		///<summary></summary>
		public Referral ReferralCur;
		///<summary>The referral as the window got it; the save writes only what differs.</summary>
		private Referral _referralOld;
		private List<SheetDef> _listSheetDefs;
		///<summary>The clinics that the referral was in when the window opened.</summary>
		private List<long> _listClinicNums;
		///<summary>Those of a referral that is saved, as they were read last.</summary>
		private List<Commlog> _listCommlogs;
		///<summary>Used to keep an in memory list of referral type commlogs. Only used when the referral IsNew.</summary>
		private List<Commlog> _listCommlogIsNews=new List<Commlog>();
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary>PII-MASK: a patient's number as the window shows it; null for a referral that is not a patient. What is saved is ReferralCur's, never the mask.</summary>
		private PatientFieldShown _patientFieldShownSsn;
		///<summary>READS-EDITPAT: null while the window reads the database, and for a new referral.</summary>
		private FrmLoad<List<Commlog>> _frmLoadCommlogs;

		///<summary></summary>
		public FrmReferralEdit(Referral referral){
			InitializeComponent();
			//CRM-3c (docs/specs/click-to-call.md): the call button in the referral's phone fields.
			ClickToCallWpf.AddToField(textPhone,CallKind.Referral,() => ReferralCur?.PatNum??0);
			ClickToCallWpf.AddToField(textOtherPhone,CallKind.Referral,() => ReferralCur?.PatNum??0);
			_textLimits.Set<Referral>(textLName,nameof(Referral.LName));
			_textLimits.Set<Referral>(textFName,nameof(Referral.FName));
			_textLimits.Set<Referral>(textMName,nameof(Referral.MName));
			_textLimits.Set<Referral>(textTitle,nameof(Referral.Title));
			_textLimits.Set<Referral>(textAddress,nameof(Referral.Address));
			_textLimits.Set<Referral>(textAddress2,nameof(Referral.Address2));
			_textLimits.Set<Referral>(textCity,nameof(Referral.City));
			_textLimits.Set<Referral>(textST,nameof(Referral.ST));
			_textLimits.Set<Referral>(textZip,nameof(Referral.Zip));
			_textLimits.Set<Referral>(textOtherPhone,nameof(Referral.Phone2));
			_textLimits.Set<Referral>(textNationalProvID,nameof(Referral.NationalProvID));
			_textLimits.Set<Referral>(textEmail,nameof(Referral.EMail));
			_textLimits.Set<Referral>(textBusinessName,nameof(Referral.BusinessName));
			_textLimits.Set<Referral>(textDisplayNote,nameof(Referral.DisplayNote));
			_textLimits.Set<Referral>(textNotes,nameof(Referral.Note));
			textSSN.MaxLength=SSN_TYPED_MAX;
			ReferralCur=referral;
			_referralOld=referral.Copy();
			if(referral.PatNum>0) {
				_isPatient=true;
			}
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				groupSSN.Text=Lang.g(this,"CDA Number");
				radioSSN.Visible=false;
				radioTIN.Visible=false;
				labelST.Text=Lang.g(this,"Province");
				labelZip.Text=Lang.g(this,"Postal Code");
			}
			Load+=FrmReferralEdit_Load;
			gridComm.CellDoubleClick+=gridComm_CellDoubleClick;
			textOtherPhone.TextChanged+=PatientL.ValidPhone_TextChanged;
			textPhone.TextChanged+=PatientL.ValidPhone_TextChanged;//25.4: one box, up to 30 characters, like the other phone fields
			FormClosing+=FrmReferralEdit_FormClosing;
			PreviewKeyDown+=FrmReferralEdit_PreviewKeyDown;
		}

		private void FrmReferralEdit_Load(object sender, System.EventArgs e) {
			Lang.F(this);
			labelPatient.Visible=false;//Set in load because not allowed in frm designer
			if(Plugins.HookMethod(this,"FormReferralEdit.Load",ReferralCur,IsNew)) {
				return;
			}
			comboSpecialty.Items.Clear();
			comboSpecialty.Items.AddNone<Def>(); //Add "None" onto the list
			List<Def> listDefs=Defs.GetDefsForCategory(DefCat.ProviderSpecialties,true);
			comboSpecialty.Items.AddList(listDefs,x=>x.ItemName);
			if(!ReferralReads.IsOn()) {
				FillWindow(ReferralEditParts.FromDatabase(ReferralCur,IsNew,IsCommAuthorized(true)));
				return;
			}
			if(IsNew && !_isPatient) {
				FillWindow(ReferralEditParts.OfNew(null));//there is nothing to read
				return;
			}
			//READS-EDITPAT: through the OpenPMS API, while the window stands and says that it is loading.
			FrmLoad<ReferralEditParts> frmLoad=new FrmLoad<ReferralEditParts>(this,"This referral has been deleted by another workstation.");
			long referralNum=ReferralCur.ReferralNum;
			long patNum=ReferralCur.PatNum;
			if(IsNew) {
				frmLoad.Open(x => ReferralReads.ReadNewAsync(patNum,x),FillWindow);
				return;
			}
			_frmLoadCommlogs=new FrmLoad<List<Commlog>>(this);
			frmLoad.Open(x => ReferralReads.ReadAsync(referralNum,x),FillWindow);
		}

		///<summary>The same whether what the window shows was read from the database or through the OpenPMS API.</summary>
		private void FillWindow(ReferralEditParts referralEditParts) {
			if(referralEditParts.Referral!=null) {
				ReferralCur=referralEditParts.Referral;//as it is stored now; the opener's is of a list
				_referralOld=ReferralCur.Copy();
				_isPatient=ReferralCur.PatNum>0;
			}
			if(_isPatient){
				if(IsNew){
					Text=Lang.g(this,"Add Referral"); 
					Patient patient=referralEditParts.PatientOfNew;
					ReferralCur.Address=patient.Address;
					ReferralCur.Address2=patient.Address2;	
					ReferralCur.City=patient.City;	
					ReferralCur.EMail=patient.Email;	
					ReferralCur.FName=patient.FName;	
					ReferralCur.LName=patient.LName;	
					ReferralCur.MName=patient.MiddleI;	
					//RefCur.PatNum=Patients.Cur.PatNum;//already handled
					ReferralCur.SSN=patient.SsnShown;
					ReferralCur.Telephone=ReferralPhones.FromPatientPhone(patient.HmPhone);
					if(patient.WkPhone==""){
						ReferralCur.Phone2=patient.WirelessPhone;
					}
					else{
						ReferralCur.Phone2=patient.WkPhone;
					}
					ReferralCur.ST=patient.State;	
					ReferralCur.Zip=patient.Zip;
					Referrals.FitFromPatient(ReferralCur);//a number that the OpenPMS API masked is shown so, and the save takes it from the patient (ReferralSaves.Insert)
				}
				labelPatient.Visible=true;
				textLName.ReadOnly=true;
				textFName.ReadOnly=true;
				textMName.ReadOnly=true;
				textTitle.ReadOnly=true;
				textAddress.ReadOnly=true;
				textAddress2.ReadOnly=true;
				textCity.ReadOnly=true;         
				textST.ReadOnly=true;
				textZip.ReadOnly=true;
				checkNotPerson.IsEnabled=false;
				textPhone.ReadOnly=true;
				textSSN.ReadOnly=true;				
				radioTIN.IsEnabled=false;
				textEmail.ReadOnly=true;
				textBusinessName.ReadOnly=true;
				comboSpecialty.IsEnabled=false;
				comboSpecialty.SelectedIndex=-1;
				checkIsDoctor.IsEnabled=false;
				textNotes.Focus();
			}
			else{//non patient
				if(IsNew){
					this.Text=Lang.g(this,"Add Referral"); 
					ReferralCur=new Referral();
					ReferralCur.Specialty=0; //If new patient, set specialty to 0 or "None".
				}
				comboSpecialty.SetSelectedKey<Def>(ReferralCur.Specialty,x=>x.DefNum); //If specialty is "None", the selected index will default to 0.
			}
			checkIsDoctor.Checked=ReferralCur.IsDoctor;
			checkNotPerson.Checked=ReferralCur.NotPerson;
			checkHidden.Checked=ReferralCur.IsHidden;
			checkEmailTrustDirect.Checked=ReferralCur.IsTrustedDirect;
			textLName.Text=ReferralCur.LName;
			textFName.Text=ReferralCur.FName;
			textMName.Text=ReferralCur.MName;
			textTitle.Text=ReferralCur.Title;
			textAddress.Text=ReferralCur.Address;
			textAddress2.Text=ReferralCur.Address2;
			textCity.Text=ReferralCur.City;         
			textST.Text=ReferralCur.ST;
			textZip.Text=ReferralCur.Zip;
			//25.4: 10-digit values are shown in the office phone format, anything else as stored.
			textPhone.Text=ReferralPhones.GetDisplay(ReferralCur.Telephone);
			_isSsnNotKnown=ApiLeftOut.IsNotKnown(ReferralCur,nameof(Referral.SSN));
			if(_isSsnNotKnown) {//the OpenPMS API didn't tell it: it is not shown as none, and the save leaves it alone
				textSSN.Text=Lang.g(this,"(not shown)");
				textSSN.ReadOnly=true;
			}
			else {
				textSSN.Text=ReferralCur.SSN;
			}
			if(_isPatient && !_isSsnNotKnown) {
				_patientFieldShownSsn=PatientFieldShown.Ssn(ReferralCur.PatNum,ReferralCur.SSN,PatientImports.FieldViewPlace.ReferralEdit,ReferralCur.ReferralNum);
				textSSN.Text=_patientFieldShownSsn.Text;
				butViewSSN.Visible=_patientFieldShownSsn.CanView;
			}
			if(ReferralCur.UsingTIN){ 
				radioTIN.Checked=true;
				radioSSN.Checked=false;
			} 
			else{
				radioSSN.Checked=true;
				radioTIN.Checked=false;
			}
			textNationalProvID.Text=ReferralCur.NationalProvID;
			textOtherPhone.Text=ReferralCur.Phone2;  
			textEmail.Text=ReferralCur.EMail; 
			textBusinessName.Text=ReferralCur.BusinessName;
			textNotes.Text=ReferralCur.Note;
			textDisplayNote.Text=ReferralCur.DisplayNote;
			_listClinicNums=referralEditParts.ListClinicNums;
			if(_listClinicNums.Count==0) {
				comboClinicPicker.ClinicNumSelected=0;
			}
			else {
				comboClinicPicker.ListClinicNumsSelected=_listClinicNums.ToList();
			}
			//Patients using:
			List<string> listPatsTo=referralEditParts.ListPatientsTo;
			List<string> listPatsFrom=referralEditParts.ListPatientsFrom;
			comboPatientsTo.Items.Clear();
			comboPatientsFrom.Items.Clear();
			for(int i=0;i<listPatsTo.Count;i++) {
				comboPatientsTo.Items.Add(listPatsTo[i]);
			}
			textPatientsNumTo.Text=listPatsTo.Count.ToString();
			for(int i=0;i<listPatsFrom.Count;i++) {
				comboPatientsFrom.Items.Add(listPatsFrom[i]);
			}
			textPatientsNumFrom.Text=listPatsFrom.Count.ToString();
			if(listPatsTo.Count>0){
				comboPatientsTo.SelectedIndex=0;
			}
			if(listPatsFrom.Count>0){
				comboPatientsFrom.SelectedIndex=0;
			}
			comboSlip.Items.Add(Lang.g(this,"Default"));
			comboSlip.SelectedIndex=0;
			_listSheetDefs=SheetDefs.GetCustomForType(SheetTypeEnum.ReferralSlip);
			for(int i=0;i<_listSheetDefs.Count;i++){
				comboSlip.Items.Add(_listSheetDefs[i].Description);
				if(ReferralCur.Slip==_listSheetDefs[i].SheetDefNum){
					comboSlip.SelectedIndex=i+1;
				}
			}
			if(!IsNew && !Security.IsAuthorized(EnumPermType.ReferralEdit,true)) {//User may have add permissions but may not have access to edit.
				this.Text+=" - "+Lang.g(this,"Read Only");
			}
			checkIsPreferred.Checked=ReferralCur.IsPreferred;
			if(!IsCommAuthorized(true)) {
				gridComm.Title+=" - "+Lang.g(this,"Not authorized");//else an empty list would say that there are none
			}
			_listCommlogs=referralEditParts.ListCommlogs;
			FillCommlogGrid();
		}

		private void butViewSSN_Click(object sender,EventArgs e) {
			if(!SetupListsL.TrySave(_patientFieldShownSsn.View)) {
				return;//its line in the Audit Trail was not written: it stays masked
			}
			textSSN.Text=_patientFieldShownSsn.Text;
			butViewSSN.Visible=false;
		}

		private void radioSSN_Click(object sender, System.EventArgs e) {
			ReferralCur.UsingTIN=false;
		}

		private void radioTIN_Click(object sender, System.EventArgs e) {
			ReferralCur.UsingTIN=true;
		}

		///<summary>The entries are read, added and changed with the permission to edit referrals (owner, 2026-12-26); those of a source that is not saved yet also by whoever may add one.</summary>
		private bool IsCommAuthorized(bool suppressMessage) {
			return (IsNew && Security.IsAuthorized(EnumPermType.ReferralAdd,true)) || Security.IsAuthorized(EnumPermType.ReferralEdit,suppressMessage);
		}

		///<summary>After one was added or changed.</summary>
		private void RefreshCommlogs() {
			if(IsNew) {
				FillCommlogGrid();
				return;
			}
			long referralNum=ReferralCur.ReferralNum;
			if(_frmLoadCommlogs==null) {
				_listCommlogs=Commlogs.GetForReferral(referralNum);
				FillCommlogGrid();
				return;
			}
			_frmLoadCommlogs.Again(x => ReferralReads.ReadCommlogsAsync(referralNum,x),listCommlogs => {
				_listCommlogs=listCommlogs;
				FillCommlogGrid();
			});
		}

		private void FillCommlogGrid() {
			List<Commlog> listCommlogs=new List<Commlog>();
			if(!IsCommAuthorized(true)) {
				//none are read
			}
			else if(IsNew) {
				listCommlogs=new List<Commlog>(_listCommlogIsNews);
			}
			else {
				listCommlogs=new List<Commlog>(_listCommlogs);
			}
			//Handle unique grid sorting:
			List<Commlog> listCommlogsAnchored=listCommlogs.FindAll(x => x.CommReferralBehavior==EnumCommReferralBehavior.TopAnchored);
			listCommlogs.RemoveAll(x => x.CommReferralBehavior==EnumCommReferralBehavior.TopAnchored);
			List<Def> listDefsTypes=CommlogReferralTypes.GetDefsAll();//Open Dental 26.2: Commlog Referral Types
			gridComm.BeginUpdate();
			gridComm.Columns.Clear();
			GridColumn col=new GridColumn(Lang.g("TableCommLog","Date"),65);
			gridComm.Columns.Add(col);
			col=new GridColumn(Lang.g("TableCommLog","Type"),100);
			gridComm.Columns.Add(col);
			col=new GridColumn(Lang.g("TableCommLog","Hidden"),50,HorizontalAlignment.Center);
			gridComm.Columns.Add(col);
			col=new GridColumn(Lang.g("TableCommLog","Description"),335);
			gridComm.Columns.Add(col);
			gridComm.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<listCommlogsAnchored.Count;i++){
				if(listCommlogsAnchored[i].CommReferralBehavior==EnumCommReferralBehavior.Hidden && checkHiddenComms.Checked==false) {
					continue;
				}
				row=new GridRow();
				row.Tag=listCommlogsAnchored[i];
				//Sort by created, oldest on bottom.
				row.Cells.Add(listCommlogsAnchored[i].CommDateTime.ToShortDateString());
				row.Cells.Add(GetTypeCell(listCommlogsAnchored[i].CommType,listDefsTypes));
				if(listCommlogsAnchored[i].CommReferralBehavior==EnumCommReferralBehavior.Hidden) {
					row.Cells.Add("X");
				}
				else{
					row.Cells.Add("");
				}
				row.Cells.Add(listCommlogsAnchored[i].Note);
				//Visually indicate anchored rows.
				row.ColorBackG=Color.FromArgb(255,240,246,251);
				gridComm.ListGridRows.Add(row);
			}
			for(int i=0;i<listCommlogs.Count;i++){
				if(listCommlogs[i].CommReferralBehavior==EnumCommReferralBehavior.Hidden && checkHiddenComms.Checked==false) {
					continue;
				}
				row=new GridRow();
				row.Tag=listCommlogs[i];
				//Sort by created, oldest on bottom.
				row.Cells.Add(listCommlogs[i].CommDateTime.ToShortDateString());
				row.Cells.Add(GetTypeCell(listCommlogs[i].CommType,listDefsTypes));
				if(listCommlogs[i].CommReferralBehavior==EnumCommReferralBehavior.Hidden) {
					row.Cells.Add("X");
				}
				else{
					row.Cells.Add("");
				}
				row.Cells.Add(listCommlogs[i].Note);
				gridComm.ListGridRows.Add(row);
			}
			gridComm.EndUpdate();
		}

		///<summary>Open Dental 26.2: the Type cell of a referral commlog, shaded with the type's color when the type has one (Setup, Definitions, Commlog
		///Referral Types). Blank for no type.</summary>
		private GridCell GetTypeCell(long commType,List<Def> listDefsTypes) {
			GridCell gridCell=new GridCell(CommlogReferralTypes.GetTypeName(commType,listDefsTypes));
			Def def=listDefsTypes.Find(x => x.DefNum==commType);
			if(def!=null && def.ItemColor.A>0 && def.ItemColor.ToArgb()!=0) {
				gridCell.ColorBackG=Color.FromArgb(def.ItemColor.A,def.ItemColor.R,def.ItemColor.G,def.ItemColor.B);
			}
			return gridCell;
		}

		private void checkHiddenComms_Click(object sender,EventArgs e) {
			FillCommlogGrid();
		}

		private void gridComm_CellDoubleClick(object sender,GridClickEventArgs e) {
			if(!IsCommAuthorized(false)) {
				return;
			}
			FrmCommReferral frmCommReferral=new FrmCommReferral();
			frmCommReferral.CommlogCur=(Commlog)gridComm.ListGridRows[gridComm.GetSelectedIndex()].Tag;
			frmCommReferral.CommlogCur.IsNew=false;
			frmCommReferral.ShowDialog();
			if(frmCommReferral.IsDialogOK) {
				RefreshCommlogs();
			}
		}

		private void butAddComm_Click(object sender,EventArgs e) {
			if(!IsCommAuthorized(false)) {
				return;
			}
			Commlog commlog=new Commlog();
			commlog.IsNew=true;
			commlog.CommDateTime=DateTime.Now;
			commlog.CommType=CommlogReferralTypes.GetDefaultCommType();//Open Dental 26.2: the first Commlog Referral Type, or 0 (none) when there is none
			commlog.UserNum=Security.CurUser.UserNum;
			commlog.ReferralNum=ReferralCur.ReferralNum;
			FrmCommReferral frmCommReferral=new FrmCommReferral();
			frmCommReferral.CommlogCur=commlog;
			frmCommReferral.ShowDialog();
			if(frmCommReferral.IsDialogOK) {
				if(IsNew) {
					_listCommlogIsNews.Add(frmCommReferral.CommlogCur);
				}
				RefreshCommlogs();
			}
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(IsNew) {
				//User may have created referral commlogs. If so delete them.
				DeleteNewCommlogs();
				IsDialogOK=false;
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ReferralEdit)) {
				return;
			}	
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete?")) {
				return;
			}
			try {
				Referrals.DeleteWithCommlogs(ReferralCur);
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
				return;
			}
			IsDialogOK=true;
		}

		private void FrmReferralEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(!IsNew && !Security.IsAuthorized(EnumPermType.ReferralEdit)) {//User may have add permissions but may not have access to edit.
				return;
			}
			string ssn=_isSsnNotKnown ? "" : _isPatient ? ReferralCur.SSN : Referrals.GetSsnToStore(textSSN.Text);//a patient's is read-only here, and may be shown masked
			if(_textLimits.IsTooLong() || TextLimits.IsTooLong<Referral>(ssn,nameof(Referral.SSN),groupSSN.Text)) {
				return;
			}
			//25.4: no longer limited to 10 digits. A plain 10-digit number is still stored as 10 digits.
			string phone=ReferralPhones.GetStorage(textPhone.Text);
			string phoneError=ReferralPhones.GetError(textPhone.Text);
			if(phoneError!=""){
				MessageBox.Show(Lang.g(this,phoneError));
				return;
			}
			if(textLName.Text=="") {
				MsgBox.Show(this,"Please enter a last name.");
				return;
			}
			if(comboSpecialty.SelectedIndex==-1 && !_isPatient) {
				MsgBox.Show(this,"Please select a specialty.");
				return;
			}
			Cursor=Cursors.Wait;
			//Not asked for again when neither the box nor the address was changed: it needs the right to send e-mail, which not everybody has who may edit a referral. A Direct message looks for the certificate itself.
			bool isTrustedAlready=!IsNew && _referralOld.IsTrustedDirect && _referralOld.EMail==textEmail.Text;
			bool isTrustFailed;
			try {
				isTrustFailed=checkEmailTrustDirect.Checked==true && !isTrustedAlready && !EmailMessages.TryAddTrustDirect(textEmail.Text);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				Cursor=Cursors.Arrow;
				SetupListsL.ShowRefusal(ex);
				return;
			}
			if(isTrustFailed) {
				string trustEmailErrorMessage=Lang.g("Referral","You elected to trust this email address for Direct messaging.")
					+"  "+Lang.g("Referral","Adding trust for the address failed, because we were unable to locate the public certificate for the address.")
					+"  "+Lang.g("Referral","Check that the email address is correctly typed and is a valid Direct messaging address, then try again.")
					+"  "+Lang.g("Referral","Otherwise, uncheck the E-mail Trust for Direct checkbox before clicking OK or press Cancel if no other changes were made.");
				MessageBox.Show(trustEmailErrorMessage);
				Cursor=Cursors.Arrow;
				return;
			}
			Cursor=Cursors.Arrow;
			ReferralCur.IsHidden=checkHidden.Checked==true;
			ReferralCur.NotPerson=checkNotPerson.Checked==true;
			ReferralCur.IsTrustedDirect=checkEmailTrustDirect.Checked==true;
			ReferralCur.LName=textLName.Text;
			ReferralCur.FName=textFName.Text;
			ReferralCur.MName=textMName.Text;
			ReferralCur.Title=textTitle.Text;
			ReferralCur.Address=textAddress.Text;
			ReferralCur.Address2=textAddress2.Text;
			ReferralCur.City=textCity.Text;
			ReferralCur.ST=textST.Text;
			ReferralCur.Zip=textZip.Text;
			ReferralCur.Telephone=phone;
			ReferralCur.Phone2=textOtherPhone.Text;    
			if(!_isSsnNotKnown) {
				ReferralCur.SSN=ssn;
			}
			ReferralCur.NationalProvID=textNationalProvID.Text;
			ReferralCur.EMail=textEmail.Text;
			ReferralCur.BusinessName=textBusinessName.Text;
			ReferralCur.Note=textNotes.Text; 
			ReferralCur.DisplayNote=textDisplayNote.Text;
			ReferralCur.Slip=0;
			ReferralCur.IsPreferred=checkIsPreferred.Checked==true;
			if(comboSlip.SelectedIndex>0){
				ReferralCur.Slip=_listSheetDefs[comboSlip.SelectedIndex-1].SheetDefNum;
			}
			//ReferralCur.UsingTIN already taken care of
			if(!_isPatient){
				ReferralCur.IsDoctor=checkIsDoctor.Checked==true;
				ReferralCur.Specialty=comboSpecialty.GetSelectedKey<Def>(x=>x.DefNum); //Specialty will be set to 0 if "None" or does not exist.
			}
			bool AskDuplicate() {
				return MsgBox.Show(this,MsgBoxButtons.YesNo,"Referral of same name exists. Add anyway?");
			}
			bool isDuplicate=IsNew && Referrals.GetExists(x => x.LName+x.FName==ReferralCur.LName+ReferralCur.FName);
			if(isDuplicate && !AskDuplicate()) {
				IsDialogOK=false;
				return;
			}
			List<long> listClinicNums=comboClinicPicker.ListClinicNumsSelected;
			if(!IsNew) {//Without clinics the picker is not shown and gives back none: the links stay as they are.
				listClinicNums=!PrefC.HasClinicsEnabled ? null : ReferralClinicLinks.GetClinicNumsToSave(
					comboClinicPicker.ListClinicNumsSelected,comboClinicPicker.ListClinics.Select(x => x.ClinicNum).ToList(),
					_listClinicNums);
			}
			try {
				Referrals.Save(ReferralCur,IsNew ? null : _referralOld,listClinicNums,IsNew ? new List<long>() : _listClinicNums,
					_listCommlogIsNews,isDuplicate,AskDuplicate);
			}
			catch(OpenPmsDentalBusiness.Api.SetupLists.ApiConfirmDeclinedException) {
				return;
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				SetupListsL.ShowRefusal(ex);
				return;
			}
			Referrals.RefreshCache();//We might want to enhance this to call DataValid.SetInvalid(InvalidType.Referral); eventually.
			//MessageBox.Show(ReferralCur.ReferralNum.ToString());
			IsDialogOK=true;
		}

		private void FrmReferralEdit_FormClosing(object sender,CancelEventArgs e) {
			if(IsDialogOK) {
				return;
			}
			//User canceled out of form, but may have created referral commlogs. If so delete them.
			if(IsNew) {
				DeleteNewCommlogs();
			}
		}

		private void DeleteNewCommlogs() {
			SetupListsL.TrySave(() => {
				while(_listCommlogIsNews.Count>0) {
					Commlogs.Delete(_listCommlogIsNews[0]);
					_listCommlogIsNews.RemoveAt(0);
				}
			});
		}

	}
}