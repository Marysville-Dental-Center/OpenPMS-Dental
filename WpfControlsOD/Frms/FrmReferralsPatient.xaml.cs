using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.PatientsArea;
using WpfControls;
using WpfControls.UI;

namespace OpenPmsDental {
	/// <summary></summary>
	public partial class FrmReferralsPatient : FrmODBase {
		public long PatNum;
		private List<RefAttach> _listRefAttaches;
		///<summary>The last new one whose save was refused or got no answer; null when there is none. The same one is sent again (SaveNew).</summary>
		private RefAttach _refAttachNotSaved;
		///<summary>What the list shows beside the attachments, and what a new one takes from the patient.</summary>
		private PatientReferralsParts _patientReferralsParts;
		///<summary>READS-EDITPAT: null while the window reads the database.</summary>
		private FrmLoad<PatientReferralsParts> _frmLoad;
		///<summary>This number is normally zero.  If this number is set externally before opening this form, then this will behave differently.</summary>
		public long ProcNum;
		///<summary>Selection mode is currently only used for transitions of care.  Changes text of butClose to Cancel and shows OK and None buttons.</summary>
		public bool IsSelectionMode;
		///<summary>This number is normally zero.  If in selection mode, this will be the PK of the selected refattach.</summary>
		public long RefAttachNum;
		///<summary>This number is normally zero.  If form is opened by double clicking a summary of care event then this will be filled with the current FKey of that measure event.</summary>
		public long DefaultRefAttachNum;
		///<summary>SCRIBE-6: the note of a new "referred to" that the window opens with, in its own window until that is saved; "" for none. ReferralNumNew: the source it is to, 0 when the
		///user is to choose it first. ProvNumNew: who refers, 0 for the program's own choice.</summary>
		public string NoteNew="";
		public long ReferralNumNew;
		public long ProvNumNew;
		///<summary>The new one once it was saved, 0 when it was not.</summary>
		public long RefAttachNumNew;

		///<summary></summary>
		public FrmReferralsPatient()
		{
			InitializeComponent();
			PreviewKeyDown+=FrmReferralsPatient_PreviewKeyDown;
			gridMain.CellDoubleClick+=gridMain_CellDoubleClick;
			Load+=FrmReferralsPatient_Load;
			linkLabel.LinkClicked+=LinkLabel_LinkClicked;
		}

		private void FrmReferralsPatient_Load(object sender,EventArgs e) {
			Lang.F(this);
			if(IsSelectionMode) {
				gridMain.SelectionMode=GridSelectionMode.OneRow;
			}
			else {
				butOK.Visible=false;
			}
			if(ProcNum!=0) {
				Text=Lang.g(this,"Referrals");
				butAddFrom.IsEnabled=false;
				butAddCustom.IsEnabled=false;
			}
			else {//all for patient
				checkShowAll.Visible=false;//we will always show all
			}
			butLetter.Visible=!IsSelectionMode && (DocumentDesk.Find()?.AreDocumentsShown??false);//SCRIBE-7
			if(!ReferralReads.IsOn()) {
				ShowParts(PatientReferralsParts.FromDatabase(PatNum));
				Opened();
				return;
			}
			_frmLoad=new FrmLoad<PatientReferralsParts>(this);
			_frmLoad.Open(x => ReferralReads.ReadOfPatientAsync(PatNum,isBackground:false,x),x => {
				ShowParts(x);
				Opened();
			});
		}

		private void ShowParts(PatientReferralsParts patientReferralsParts) {
			_patientReferralsParts=patientReferralsParts;
			_listRefAttaches=patientReferralsParts.ListRefAttaches;
			FillGrid();
		}

		///<summary>After a change. refAttachNumSelected: the row to select once the list is there.</summary>
		private void RefreshGrid(long refAttachNumSelected) {
			if(_frmLoad==null) {
				ShowParts(PatientReferralsParts.FromDatabase(PatNum));
				SelectRow(refAttachNumSelected);
				return;
			}
			_frmLoad.Again(x => ReferralReads.ReadOfPatientAsync(PatNum,isBackground:true,x),x => {
				ShowParts(x);
				SelectRow(refAttachNumSelected);
			});
		}

		///<summary>By what the row is: the list can show fewer rows than the patient has, those of one procedure.</summary>
		private void SelectRow(long refAttachNum) {
			for(int i=0;i<gridMain.ListGridRows.Count;i++) {
				if(((RefAttach)gridMain.ListGridRows[i].Tag).RefAttachNum==refAttachNum) {
					gridMain.SetSelected(i,true);
					return;
				}
			}
		}

		private RefAttach GetSelectedRefAttach() {
			return (RefAttach)gridMain.ListGridRows[gridMain.GetSelectedIndex()].Tag;
		}

		///<summary>Once the list is there for the first time.</summary>
		private void Opened() {
			if(gridMain.ListGridRows.Count>0 && !IsSelectionMode) {
				gridMain.SetSelected(0,true);
			}
			Plugins.HookAddCode(this,"FormReferralsPatient.Load_end");
			if(NoteNew!="") {
				Dispatcher.BeginInvoke(new Action(AddToDictated));//once this window is there
			}
		}

		private void LinkLabel_LinkClicked(object sender,EventArgs e) {
			string str="Neither To nor From. Will not show on referral reports. Will still show in Letters dropdown. To change the label in front of it, go to DisplayFields, Patient Information. Change the display text for the field called Referrals. This will show in the Family module, in this grid, and in the Edit Referral Attachment window.";
			MsgBox.Show(str);
		}

		private void checkShowAll_Click(object sender,EventArgs e) {
			FillGrid();
		}

		private void FillGrid() {
			string referralDescript=DisplayFields.GetForCategory(DisplayFieldCategory.PatientInformation)
				.FirstOrDefault(x => x.InternalName=="Referrals")?.Description; 
			if(string.IsNullOrWhiteSpace(referralDescript)) {//either not displaying the Referral field or no description entered, default to 'Referral'
				//used to also show (other) here, but that word is already used in automatic import.
				referralDescript=Lang.g(this,"Referral");
			}
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn(Lang.g("TableRefList","Referral Type"),85));
			gridMain.Columns.Add(new GridColumn(Lang.g("TableRefList","Name"),120));
			gridMain.Columns.Add(new GridColumn(Lang.g("TableRefList","Date"),65));
			gridMain.Columns.Add(new GridColumn(Lang.g("TableRefList","Status"),70));
			gridMain.Columns.Add(new GridColumn(Lang.g("TableRefList","Proc"),120));
			gridMain.Columns.Add(new GridColumn(Lang.g("TableRefList","Note"),170));
			gridMain.Columns.Add(new GridColumn(Lang.g("TableRefList","Email"),190));
			gridMain.ListGridRows.Clear();
			bool hasInvalidRef=false;
			GridRow row;
			List<string> listRefTypeNames=new List<string>() {Lang.g(this,"To"),Lang.g(this,"From"),referralDescript };
			for(int i=0;i<_listRefAttaches.Count;i++) {
				RefAttach refAttach=_listRefAttaches[i];
				if(ProcNum != 0 && !checkShowAll.Checked==true
					&& ProcNum != refAttach.ProcNum)
				{
					continue;
				}
				row=new GridRow();
				row.Cells.Add(listRefTypeNames[(int)refAttach.RefType]);
				row.Cells.Add(Referrals.GetNameFL(refAttach.ReferralNum));
				if(refAttach.RefDate.Year < 1880) {
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(refAttach.RefDate.ToShortDateString());
				}
				row.Cells.Add(Lang.g("enumReferralToStatus",refAttach.RefToStatus.ToString()));
				if(refAttach.ProcNum==0) {
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(_patientReferralsParts.GetProcDescription(refAttach.ProcNum));
				}
				row.Cells.Add(refAttach.Note);
				Referral referral=ReferralL.GetReferral(refAttach.ReferralNum,false);
				if(referral==null) {
					hasInvalidRef=true;
					continue;
				}
				row.Cells.Add(referral.EMail);
				row.Tag=refAttach;
				gridMain.ListGridRows.Add(row);
			}
			if(hasInvalidRef) {
				MsgBox.Show("Referrals","Could not retrieve referral. Please run Database Maintenance or call support.");
			}
			gridMain.EndUpdate();
			SelectRow(DefaultRefAttachNum);
		}

		private void gridMain_CellDoubleClick(object sender,GridClickEventArgs e) {
			//This does not automatically select a retattch when in selection mode; it just lets user edit.
			FrmRefAttachEdit frmRefAttachEdit=new FrmRefAttachEdit();
			RefAttach refattach=((RefAttach)gridMain.ListGridRows[e.Row].Tag).Copy();
			frmRefAttachEdit.RefAttachCur=refattach;
			frmRefAttachEdit.ShowDialog();
			RefreshGrid(refattach.RefAttachNum);
		}

		private void butAddFrom_Click(object sender,System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.RefAttachAdd)) {
				return;
			}
			FrmReferralSelect frmReferralSelect=new FrmReferralSelect();
			frmReferralSelect.IsSelectionMode=true;
			frmReferralSelect.ShowDialog();
			if(frmReferralSelect.IsDialogCancel) {
				return;
			}
			RefAttach refattach=new RefAttach();
			refattach.ReferralNum=frmReferralSelect.ReferralSelected.ReferralNum;
			refattach.PatNum=PatNum;
			refattach.RefType=ReferralType.RefFrom;
			refattach.RefDate=DateTime.Today;
			refattach.IsTransitionOfCare=frmReferralSelect.ReferralSelected.IsDoctor;
			refattach.ItemOrder=_listRefAttaches.Select(x=>x.ItemOrder+1).OrderByDescending(x=>x).FirstOrDefault();//Max+1 or 0
			refattach=SaveNew(refattach);
			if(refattach==null) {
				return;
			}
			RefAttaches.MakeAddLogEntry(PatNum,"Referred From "+Referrals.GetNameFL(refattach.ReferralNum));
			RefreshGrid(refattach.RefAttachNum);
		}

		///<summary>Returns the attachment that is saved now, null when none is, which was said. A save without an answer may have been carried out: when the user adds the same referral again, the
		///attachment of the first time is sent, which the OpenPMS API knows again, so the patient has it once.</summary>
		private RefAttach SaveNew(RefAttach refAttach) {
			if(_refAttachNotSaved!=null && _refAttachNotSaved.ReferralNum==refAttach.ReferralNum && _refAttachNotSaved.RefType==refAttach.RefType && _refAttachNotSaved.PatNum==refAttach.PatNum
				&& _refAttachNotSaved.ProcNum==refAttach.ProcNum && _refAttachNotSaved.RefDate==refAttach.RefDate)
			{
				refAttach=_refAttachNotSaved;
			}
			_refAttachNotSaved=refAttach;
			if(!SetupListsL.TrySave(() => RefAttaches.Insert(refAttach))) {
				return null;
			}
			_refAttachNotSaved=null;
			return refAttach;
		}

		private void sendSummaryOfCare(Referral referral, long refAttachNum) {
			Patient patient=Patients.GetPat(PatNum);
			string strCcdValidationErrors=EhrCCD.ValidateSettings();
			//This is like FormEhrClinicalSummary.butSendToPortal_Click such that the email gets treated like a web mail.
			if(strCcdValidationErrors!="") {
				MsgBox.Show(this,"There was a problem automatically sending a summary of care.  Please go to the EHR dashboard to send a summary of care to meet the summary of care core measure.");
				return;
			}
			strCcdValidationErrors=EhrCCD.ValidatePatient(patient);
			if(strCcdValidationErrors!="") {
				MsgBox.Show(this,"There was a problem automatically sending a summary of care.  Please go to the EHR dashboard to send a summary of care to meet the summary of care core measure.");
				return;
			}
			Provider provider=null;
			if(Security.CurUser.ProvNum!=0) {
				provider=Providers.GetProv(Security.CurUser.ProvNum);
			}
			else {
				provider=Providers.GetProv(patient.PriProv);
			}
			EmailMessage emailMessage=new EmailMessage();//New mail object				
			emailMessage.FromAddress=provider.GetFormalName();//Adding from address
			emailMessage.ToAddress=patient.GetNameFL();//Adding to address
			emailMessage.PatNum=patient.PatNum;//Adding patient number
			emailMessage.SentOrReceived=EmailSentOrReceived.WebMailSent;//Setting to sent
			emailMessage.ProvNumWebMail=provider.ProvNum;//Adding provider number
			emailMessage.Subject="Referral To "+referral.GetNameFL();
			emailMessage.BodyText=
				"You have been referred to another provider.  Your summary of care is attached.\r\n"
				+"You may give a copy of this summary of care to the referred provider if desired.\r\n"
				+"The contact information for the doctor you are being referred to is as follows:\r\n"
				+"\r\n";
			//Here we provide the same information that would go out on a Referral Slip.
			//When the user prints a Referral Slip, the doctor referred to information is included and contains the doctor's name, address, and phone.
			emailMessage.BodyText+="Name: "+referral.GetNameFL()+"\r\n";
			if(referral.Address.Trim()!="") {
				emailMessage.BodyText+="Address: "+referral.Address.Trim()+"\r\n";
				if(referral.Address2.Trim()!="") {
					emailMessage.BodyText+="\t"+referral.Address2.Trim()+"\r\n";
				}
				emailMessage.BodyText+="\t"+referral.City+" "+referral.ST+" "+referral.Zip+"\r\n";
			}
			if(referral.Telephone!="") {
				emailMessage.BodyText+="Phone: "+TelephoneNumbers.ReFormat(referral.Telephone)+"\r\n";
			}
			emailMessage.BodyText+=
				"\r\n"
				+"To view the Summary of Care for the referral to this provider:\r\n"
				+"1) Download all attachments to the same folder.  Do not rename the files.\r\n"
				+"2) Open the ccd.xml file in an internet browser.";
			emailMessage.MsgDateTime=DateTime.Now;//Message time is now
			emailMessage.PatNumSubj=patient.PatNum;//Subject of the message is current patient
			string ccd="";
			Cursor=Cursors.Wait;
			try {
				ccd=EhrCCD.GenerateSummaryOfCare(Patients.GetPat(PatNum),out string warnings);//Create summary of care, can throw exceptions
				if(!string.IsNullOrEmpty(warnings)) {
					this.Cursor=Cursors.Arrow; 
					if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,warnings,"Warnings")) {
						return;
					}
				}
				emailMessage.Attachments.Add(EmailAttaches.CreateAttach("ccd.xml",Encoding.UTF8.GetBytes(ccd)));//Create summary of care attachment, can throw exceptions
				foreach(KeyValuePair<string,string> pairFile in EhrSummaryCcds.GetCcdStylesheetFiles(doIncludeLicense:false)) {//ccd.xsl and its two companions, can throw exceptions
					emailMessage.Attachments.Add(EmailAttaches.CreateAttach(pairFile.Key,Encoding.UTF8.GetBytes(pairFile.Value)));
				}
			}
			catch {
				//We are just trying to be helpful so it doesn't really matter if something failed above. 
				//They can simply go to the EHR dashboard and send the summary of care manually like they always have.  They will get detailed validation errors there.
				MsgBox.Show(this,"There was a problem automatically sending a summary of care.  Please go to the EHR dashboard to send a summary of care to meet the summary of care core measure.");
				return;
			}
			emailMessage.MsgType=EmailMessageSource.WebMail;
			if(!SetupListsL.TrySave(() => EmailMessages.Insert(emailMessage))) {//for the patient portal
				Cursor=Cursors.Arrow;
				return;//not sent, so not counted as provided below
			}
			EhrMeasureEvent ehrMeasureEvent=new EhrMeasureEvent();
			ehrMeasureEvent.DateTEvent=DateTime.Now;
			ehrMeasureEvent.EventType=EhrMeasureEventType.SummaryOfCareProvidedToDr;
			ehrMeasureEvent.PatNum=patient.PatNum;
			ehrMeasureEvent.FKey=refAttachNum;//Can be 0 if user didn't pick a referral for some reason.
			ClinicalL.TrySave(() => EhrMeasureEvents.Insert(ehrMeasureEvent));
		}

		private void butAddTo_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.RefAttachAdd)) {
				return;
			}
			FrmReferralSelect frmReferralSelect=new FrmReferralSelect();
			frmReferralSelect.IsSelectionMode=true;
			frmReferralSelect.ShowDialog();
			if(frmReferralSelect.IsDialogCancel) {
				return;
			}
			RefAttach refattach=SaveNew(MakeReferredTo(frmReferralSelect.ReferralSelected));
			if(refattach==null) {
				return;
			}
			RefAttaches.MakeAddLogEntry(PatNum,"Referred To "+Referrals.GetNameFL(refattach.ReferralNum));
			if(PrefC.GetBool(PrefName.AutomaticSummaryOfCareWebmail)) {
				FrmRefAttachEdit frmRefAttachEdit=new FrmRefAttachEdit();
				frmRefAttachEdit.RefAttachCur=refattach;
				frmRefAttachEdit.ShowDialog();
				//In order to help offices meet EHR Summary of Care measure 1 of Core Measure 15 of 17, we are going to send a summary of care to the patient portal behind the scenes.
				//We can send the summary of care to the patient instead of to the Dr. because of the following point in the Additional Information section of the Core Measure:
				//"The EP can send an electronic or paper copy of the summary care record directly to the next provider or can provide it to the patient to deliver to the next provider, if the patient can reasonably expected to do so and meet Measure 1."
				//We will only send the summary of care if the ref attach is a TO referral and is a transition of care.
				if(frmRefAttachEdit.IsDialogOK && refattach.RefType==ReferralType.RefTo && refattach.IsTransitionOfCare) {
					sendSummaryOfCare(frmReferralSelect.ReferralSelected, frmRefAttachEdit.RefAttachCur.RefAttachNum);
				}
			}
			Cursor=Cursors.Arrow; //Cursors.Default doesn't exist in WPF
			RefreshGrid(refattach.RefAttachNum);
		}

		///<summary>A new "referred to" as Refer To makes it, not saved.</summary>
		private RefAttach MakeReferredTo(Referral referral) {
			RefAttach refattach=new RefAttach();
			refattach.ReferralNum=referral.ReferralNum;
			refattach.PatNum=PatNum;
			refattach.RefType=ReferralType.RefTo;
			refattach.RefDate=DateTime.Today;
			refattach.IsTransitionOfCare=referral.IsDoctor;
			refattach.ItemOrder=_listRefAttaches.Select(x=>x.ItemOrder+1).OrderByDescending(x=>x).FirstOrDefault();//Max+1 or 0
			refattach.ProcNum=ProcNum;
			//We want to help EHR users meet their measures.  Therefore, we are going to make an educated guess as to who is making this referral.
			//We are doing this for non-EHR users as well because we think it might be nice automation.
			refattach.ProvNum=_patientReferralsParts.GetProvNumReferring();
			return refattach;
		}

		///<summary>SCRIBE-6: the "referred to" that was dictated, in Edit Referral Attachment with its note: what is there is saved by that window's Save, and logged as Refer To logs
		///it.</summary>
		private void AddToDictated() {
			if(!Security.IsAuthorized(EnumPermType.RefAttachAdd)) {
				return;
			}
			Referral referral=Referrals.GetFirstOrDefault(x => x.ReferralNum==ReferralNumNew && !x.IsHidden);
			if(referral==null) {//no name was said, or it can mean two
				FrmReferralSelect frmReferralSelect=new FrmReferralSelect();
				frmReferralSelect.IsSelectionMode=true;
				frmReferralSelect.ShowDialog();
				if(frmReferralSelect.IsDialogCancel) {
					return;
				}
				referral=frmReferralSelect.ReferralSelected;
			}
			RefAttach refattach=MakeReferredTo(referral);
			refattach.Note=NoteNew;
			if(ProvNumNew!=0) {
				refattach.ProvNum=ProvNumNew;
			}
			FrmRefAttachEdit frmRefAttachEdit=new FrmRefAttachEdit();
			frmRefAttachEdit.IsNew=true;
			frmRefAttachEdit.RefAttachCur=refattach;
			frmRefAttachEdit.ShowDialog();
			RefreshGrid(refattach.RefAttachNum);
			if(!frmRefAttachEdit.IsDialogOK || refattach.RefAttachNum==0) {
				return;//cancelled, or detached in its window
			}
			RefAttachNumNew=refattach.RefAttachNum;
			RefAttaches.MakeAddLogEntry(PatNum,"Referred To "+Referrals.GetNameFL(refattach.ReferralNum));
			if(PrefC.GetBool(PrefName.AutomaticSummaryOfCareWebmail) && refattach.RefType==ReferralType.RefTo && refattach.IsTransitionOfCare) {//as Refer To does after that window
				sendSummaryOfCare(Referrals.GetReferral(refattach.ReferralNum)??referral,refattach.RefAttachNum);
			}
		}

		private void butAddCustom_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.RefAttachAdd)) {
				return;
			}
			FrmReferralSelect frmReferralSelect=new FrmReferralSelect();
			frmReferralSelect.IsSelectionMode=true;
			frmReferralSelect.ShowDialog();
			if(frmReferralSelect.IsDialogCancel) {
				return;
			}
			RefAttach refattach=new RefAttach();
			refattach.ReferralNum=frmReferralSelect.ReferralSelected.ReferralNum;
			refattach.PatNum=PatNum;
			refattach.RefType=ReferralType.RefCustom;
			refattach.RefDate=DateTime.Today;
			refattach.IsTransitionOfCare=false;
			refattach.ItemOrder=_listRefAttaches.Select(x=>x.ItemOrder+1).OrderByDescending(x=>x).FirstOrDefault();//Max+1 or 0
			refattach=SaveNew(refattach);
			if(refattach==null) {
				return;
			}
			RefAttaches.MakeAddLogEntry(PatNum,"Referred (custom) "+Referrals.GetNameFL(refattach.ReferralNum));
			RefreshGrid(refattach.RefAttachNum);
		}

		private void butSlip_Click(object sender,EventArgs e) {
			int idx=gridMain.GetSelectedIndex();
			if(idx==-1){
				MsgBox.Show(this,"Please select a referral first");
				return;
			}
			//The selected referral's provNum will be non zero if referral type is "referred to".
			RefAttach refAttach=(RefAttach)gridMain.ListGridRows[idx].Tag;
			Referral referral=ReferralL.GetReferral(refAttach.ReferralNum);
			if(referral==null) {
				return;
			}
			SheetDef sheetDef;
			if(referral.Slip==0){
				sheetDef=SheetsInternal.GetSheetDef(SheetInternalType.ReferralSlip);
			}
			else{
				sheetDef=SheetDefs.GetSheetDef(referral.Slip);
			}
			Sheet sheet=SheetUtil.CreateSheet(sheetDef,PatNum);
			SheetParameter.SetParameter(sheet,"PatNum",PatNum);
			SheetParameter.SetParameter(sheet,"ReferralNum",referral.ReferralNum);
			if(!FormOpenL.TryFill(sheet,refAttachProvNum:refAttach.ProvNum)) {//Attempt to pass in the selected referral's provider rather than defaulting to patient's provider.
				return;
			}
			SheetUtil.CalculateHeights(sheet);
			FormLauncher formLauncherSheetFillEdit=new FormLauncher(EnumFormName.FormSheetFillEdit);
			formLauncherSheetFillEdit.SetField("SheetCur",sheet);
			formLauncherSheetFillEdit.Show();
		}

		///<summary>SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2): a letter to the practice referred to, drafted from the chart in its own
		///window.</summary>
		private void butLetter_Click(object sender,EventArgs e) {
			int idx=gridMain.GetSelectedIndex();
			if(idx==-1){
				MsgBox.Show(this,"Please select a referral first");
				return;
			}
			RefAttach refAttach=(RefAttach)gridMain.ListGridRows[idx].Tag;
			if(refAttach.RefType!=ReferralType.RefTo) {
				MsgBox.Show(this,"A letter is written to someone the patient was referred to. Select a row whose type is To.");
				return;
			}
			DocumentDesk.Find()?.WriteLetter(refAttach);
		}

		///<summary>The procedure whose referrals alone the list shows, 0 when it shows all of the patient's.</summary>
		private long GetProcNumShown() {
			return checkShowAll.Checked==true ? 0 : ProcNum;
		}

		private void butUp_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.RefAttachAdd)) {
				return;
			}
			if(gridMain.SelectedIndices.Length!=1) {
				MsgBox.Show(this,"Please select exactly one referral first.");
				return;
			}
			int selectedIndex=gridMain.GetSelectedIndex();
			if(selectedIndex==0) {//already at top
				return;
			}
			RefAttach refAttachSource=((RefAttach)gridMain.ListGridRows[selectedIndex].Tag);
			RefAttach refAttachDest=((RefAttach)gridMain.ListGridRows[selectedIndex-1].Tag);
			if(!SetupListsL.TrySave(() => RefAttaches.SwapOrder(refAttachSource,refAttachDest,GetProcNumShown()))) {
				return;
			}
			if(!gridMain.SwapRows(selectedIndex,selectedIndex-1)) {
				MsgBox.Show(this,"Unable to change order.");
				return;
			}
			gridMain.SetSelected(selectedIndex-1,true);
		}

		private void butDown_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.RefAttachAdd)) {
				return;
			}
			if(gridMain.SelectedIndices.Length!=1) {
				MsgBox.Show(this,"Please select exactly one referral first.");
				return;
			}
			int selectedIndex=gridMain.GetSelectedIndex();
			if(selectedIndex==gridMain.ListGridRows.Count-1) {//already at bottom
				return;
			}
			RefAttach refAttachSource=((RefAttach)gridMain.ListGridRows[selectedIndex].Tag);
			RefAttach refAttachDest=((RefAttach)gridMain.ListGridRows[selectedIndex+1].Tag);
			if(!SetupListsL.TrySave(() => RefAttaches.SwapOrder(refAttachSource,refAttachDest,GetProcNumShown()))) {
				return;
			}
			if(!gridMain.SwapRows(selectedIndex,selectedIndex+1)) {
				MsgBox.Show(this,"Unable to change order.");
				return;
			}			
			gridMain.SetSelected(selectedIndex+1,true);
		}

		private void FrmReferralsPatient_PreviewKeyDown(object sender,KeyEventArgs e){
			if(butUp.IsAltKey(Key.U,e)){
				butUp_Click(this,new EventArgs());
			}
			if(butDown.IsAltKey(Key.D,e)){
				butDown_Click(this,new EventArgs());
			}
		}

		private void butOK_Click(object sender,EventArgs e) {
			if(gridMain.GetSelectedIndex() < 0) {
				MsgBox.Show(this,"Please select a referral first");
				return;
			}
			if(IsSelectionMode && PrefC.GetBool(PrefName.ShowFeatureEhr)) {
				string warning="";
				if(GetSelectedRefAttach().ProvNum==0) {
					warning+=Lans.g(this,"Selected patient referral does not have a referring provider set.");
				}
				if(GetSelectedRefAttach().RefType!=ReferralType.RefTo) {
					if(warning!="") {
						warning+="\r\n";
					}
					warning+=Lans.g(this,"Selected patient referral is not an outgoing referral.");
				}
				if(!GetSelectedRefAttach().IsTransitionOfCare) {
					if(warning!="") {
						warning+="\r\n";
					}
					warning+=Lans.g(this,"Selected patient referral is not flagged as a transition of care.");
				}
				if(warning!="") {
					warning+="\r\n"+Lans.g(this,"It does not meet the EHR summary of care requirements.")+"  "+Lans.g(this,"Continue anyway?");
					if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,warning,Lans.g(this,"EHR Measure Warning"))) {
						return;
					}
				}
			}
			RefAttachNum=GetSelectedRefAttach().RefAttachNum;
			IsDialogOK=true;
		}

	}
}