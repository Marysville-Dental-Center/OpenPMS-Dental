using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using WpfControls.UI;
using CodeBase;
using OpenPmsDental.Drawing;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace OpenPmsDental {
	/// <summary></summary>
	public partial class FrmEFormFillEdit : FrmODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		#region Fields
		///<summary>This is the object we are editing.</summary>
		public EForm EFormCur;
		private bool _isLoaded;
		///<summary>Used to keep track of what masked SSN was shown when the form was loaded, and stop us from storing masked SSNs on accident.</summary>
		private string _maskedSSNOld;
		///<summary>When this form opens or after any save to db, this list gets reset as a copy of the fields. This allows us to compare to see if anything changed before saving.</summary>
		private List<EFormField> _listEFormFieldsOld;
		///<summary>The patient the form belongs to in the database: EFormCur.PatNum when the window opened or after any save. Change Patient sets only EFormCur.PatNum.</summary>
		private long _patNumOld;
		//these three fields are the result for TryToSaveData().
		private bool _wasError;
		private bool _wasUnchanged;
		private bool _wasSaved;
		#endregion Fields

		#region Constructor
		///<summary></summary>
		public FrmEFormFillEdit() {
			InitializeComponent();
			_textLimits.Set<EForm>(textDescription,nameof(EForm.Description));
			Load+=FrmEFormFillEdit_Load;
			SizeChanged+=FrmEFormFillEdit_SizeChanged;
			FormClosing+=FrmEFormFillEdit_FormClosing;
		}
		#endregion Constructor

		#region Methods - event handlers
		private void FrmEFormFillEdit_Load(object sender, EventArgs e) {
			//Half filled, Save would store no description and no image category.
			if(!SetupListsL.TrySave(FillWindow)) {
				Close();
			}
		}

		private void FillWindow() {
			_listEFormFieldsOld=EFormFields.GetDeepCopy(EFormCur.ListEFormFields);
			_patNumOld=EFormCur.PatNum;
			_eFormWindowSave=ImagesCalls.IsOn() ? new EFormWindowSave(EFormCur) : null;//MA-ROUTE-FORMS
			_isSignedAtOpen=!EFormCur.IsNew && EFormCur.ListEFormFields.Exists(EFormFields.IsSigned);
			Lang.F(this);
			ctrlEFormFill.ListEFormFields=EFormCur.ListEFormFields;//two references to same list of objects
			ctrlEFormFill.DateShown=EFormCur.DateTimeShown;
			ctrlEFormFill.PatNum=EFormCur.PatNum;//Patient List and Ins Pick fields read this patient's family
			ctrlEFormFill.ShowLabelsBold=EFormCur.ShowLabelsBold;
			ctrlEFormFill.SpaceBelowEachField=EFormCur.SpaceBelowEachField;
			ctrlEFormFill.SpaceToRightEachField=EFormCur.SpaceToRightEachField;
			ctrlEFormFill.Zoom=GetZoom();
			ResolvePatientMinor(isPatientChanged:false);//API-SET-2: before the layout, so a field only a minor's guardian sees is hidden for an adult
			ctrlEFormFill.RefreshLayout();
			_maskedSSNOld=EFormCur.ListEFormFields.Find(x=>x.DbLink=="SSN")?.ValueString;//null is ok
			ctrlEFormFill.MaskedSSNOld=_maskedSSNOld;
			textDescription.Text=EFormCur.Description;
			textDateTime.Text=EFormCur.DateTimeShown.ToShortDateString()+" "+EFormCur.DateTimeShown.ToShortTimeString();
			textDateSubmitted.Text=FormSubmittedDates.ToDisplay(EFormCur.DateTimeSubmitted);//Open Dental 25.4; empty means not submitted
			if(EFormCur.SaveImageCategory==0){
				groupSaveImages.Visible=false;
			}
			else{
				List<Def> listDefs=Defs.GetDefsForCategory(DefCat.ImageCats,isShort:true);
				comboImageCat.Items.AddDefNone();
				comboImageCat.Items.AddDefs(listDefs);
				comboImageCat.SetSelectedDefNum(EFormCur.SaveImageCategory);
			}
			bool isSigned=false;
			for(int i=0;i<EFormCur.ListEFormFields.Count;i++) {
				if(EFormCur.ListEFormFields[i].FieldType.In(EnumEFormFieldType.SigBox)
					&& EFormCur.ListEFormFields[i].ValueString.Length>1) 
				{
					isSigned=true;
					break;
				}
			}
			if(isSigned) {
				ctrlEFormFill.IsReadOnly=true;
			}
			else{
				butUnlockSig.Visible=false;
			}
			if(EFormCur.PatNum!=0 && !Security.IsAuthorized(EnumPermType.EFormDelete,EFormCur.DateTimeShown,suppressMessage:true,suppressLockDateMessage:true)) {
				butDelete.IsEnabled=false;
			}
			_isLoaded=true;
			SetCtrlWidth();
		}

		private void FrmEFormFillEdit_SizeChanged(object sender,System.Windows.SizeChangedEventArgs e) {
			SetCtrlWidth();
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete entire form?")){
				return;
			}
			if(EFormCur.IsNew){
				IsDialogCancel=true;
				return;
			}
			if(ImagesCalls.IsOn()) {//MA-ROUTE-FORMS: with its fields and the security log's line
				if(SetupListsL.TrySave(() => EForms.Delete(EFormCur.EFormNum,_patNumOld))) {
					IsDialogOK=true;
				}
				return;
			}
			EFormCur.PatNum=_patNumOld;//a Change Patient that was not saved: the form is deleted from the chart it is in, and logged there
			EFormFields.DeleteForForm(EFormCur.EFormNum);
			EForms.Delete(EFormCur.EFormNum,EFormCur.PatNum);
			EForms.MakeDeleteLogEntry(EFormCur);//Open Dental 26.1: Audit Trail entry under eForm Delete
			//There is no need to send any signal to calling form that user deleted.
			IsDialogOK=true;
		}

		//private void butSaveImport_Click(object sender, EventArgs e) {
		//	if(!ValidateAndSave()){
		//		return;
		//	}
		//	EFormCur.ListEFormFields=ListEFormFields;
		//	EFormImport.Import(EFormCur);
		//	IsDialogOK=true;
		//}

		private void butPrint_Click(object sender,EventArgs e) {
			//Unlike sheets, we have no need to save first because we are just printing whatever is on the screen at the moment.
			try {
				ctrlEFormFill.FillFieldsFromControls();//so that RefreshLayout will work
			}
			catch(Helper32Exception ex) {
				MsgBox.Show(ex.Message);//S3a-14g: a Topaz signature the 32-bit helper lost; before, the program ended
				return;
			}
			Printout printout=new Printout();
			printout.FuncPrintPage=ctrlEFormFill.Pd_PrintPage;
			printout.thicknessMarginInches=new Thickness(0.5);
			ctrlEFormFill.PagesPrinted=0;
			WpfControls.PrinterL.TryPrintOrDebugClassicPreview(printout);
			ctrlEFormFill.RefreshLayout();//todo: have this run while the preview window is still open?
		}

		private void butUnlockSig_Click(object sender,EventArgs e) {
			_isUnlockPressed=true;
			ctrlEFormFill.IsReadOnly=false;
			butUnlockSig.Visible=false;
		}

		private void butChangePat_Click(object sender,EventArgs e) {
			FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
			frmPatientSelect.ShowDialog();
			if(frmPatientSelect.IsDialogCancel) {
				return;
			}
			EFormCur.PatNum=frmPatientSelect.PatNumSelected;//saved, and logged in both charts, by TryToSaveData
			ctrlEFormFill.PatNum=EFormCur.PatNum;
			ResolvePatientMinor(isPatientChanged:true);//API-SET-2: the new patient may be a minor or not
			ctrlEFormFill.SetVisibilities(ctrlEFormFill.GetPageShowing(),forceRefresh:true);
		}

		private void butSave_Click(object sender,EventArgs e) {
			TryToSaveData();
			if(_wasError){
				return;
			}
			IsDialogOK=true;
		}

		private void butSaveImage_Click(object sender,EventArgs e) {
			TryToSaveData();//includes whatever's in the combo
			if(_wasError){
				return;
			}
			if(EFormCur.SaveImageCategory==0){
				MsgBox.Show(this,"Please pick a category first.");
				return;
			}
			Cursor=Cursors.Wait;
			ctrlEFormFill.DoFinishAnswers=true;//the same answers as the save above stored
			try {
				ctrlEFormFill.FillFieldsFromControls();//so that RefreshLayout will work
			}
			catch(Helper32Exception ex) {
				Cursor=Cursors.Arrow;
				MsgBox.Show(ex.Message);//S3a-14g: the helper ended after the save above; the form is saved, the image is not made
				return;
			}
			Printout printout=new Printout();
			printout.FuncPrintPage=ctrlEFormFill.Pd_PrintPage;
			printout.thicknessMarginInches=new Thickness(0.5);
			ctrlEFormFill.PagesPrinted=0;
			WpfControls.PrinterL.CreateFixedDocument(printout);//the document is on the printout
			ctrlEFormFill.RefreshLayout();
			string tempFilePath=PrefC.GetRandomTempFile(".pdf");
			PdfDocument pdfDocument=new PdfDocument();
			for(int i=0;i<printout.FixedDocument_.Pages.Count;i++){
				PageContent pageContent=printout.FixedDocument_.Pages[i];
				FixedPage fixedPage=pageContent.Child;
				fixedPage.Measure(new Size(fixedPage.Width, fixedPage.Height));
				fixedPage.Arrange(new Rect(new Size(fixedPage.Width, fixedPage.Height)));
				fixedPage.UpdateLayout();
				double dpi=200;
				RenderTargetBitmap renderTarget = new RenderTargetBitmap(
					(int)(fixedPage.ActualWidth*dpi/96),(int)(fixedPage.ActualHeight*dpi/96),dpi,dpi,PixelFormats.Pbgra32);
				renderTarget.Render(fixedPage);
				BitmapSource bitmapSource=renderTarget;
				string tempImgFile=Path.GetTempFileName()+".png";
				using(FileStream fileStream = new FileStream(tempImgFile,FileMode.Create)) {
					PngBitmapEncoder pngBitmapEncoder = new PngBitmapEncoder();
					pngBitmapEncoder.Frames.Add(BitmapFrame.Create(bitmapSource));
					pngBitmapEncoder.Save(fileStream);
				}
				PdfPage pdfPage =new PdfPage();
				pdfDocument.AddPage(pdfPage);
				using XGraphics xGraphics=XGraphics.FromPdfPage(pdfPage);
				XImage xImage=XImage.FromFile(tempImgFile);
				xGraphics.DrawImage(xImage,0,0,pdfPage.Width.Point,pdfPage.Height.Point);
			}
			pdfDocument.Save(tempFilePath);
			Cursor=Cursors.Arrow;
			bool isCopied=ImageCopyL.TrySave(Lans.g("FrmEFormFillEdit","The form is saved, but its copy in the Imaging module is not."),
				() => ImageStore.Import(tempFilePath,EFormCur.SaveImageCategory,Patients.GetPat(EFormCur.PatNum),documentOrigin:DocumentOrigin.EForm));
			if(isCopied) {
				MsgBox.Show(this,"Done");
			}
		}

		private void FrmEFormFillEdit_FormClosing(object sender,CancelEventArgs e) {
			for(int i=0;i<EFormCur.ListEFormFields.Count;i++){
				if(EFormCur.ListEFormFields[i].FieldType!=EnumEFormFieldType.SigBox){
					continue;
				}
				System.Windows.Controls.Border borderBox=EFormCur.ListEFormFields[i].TagOD as System.Windows.Controls.Border;
				//None when the form could not be laid out: the window closes all the same.
				System.Windows.Controls.StackPanel stackPanel=borderBox?.Child as System.Windows.Controls.StackPanel;
				SignatureBoxWrapper signatureBoxWrapper=stackPanel?.Children.OfType<SignatureBoxWrapper>().FirstOrDefault();
				signatureBoxWrapper?.SetTabletState(0);
			}
		}
		#endregion Methods - event handlers

		#region Methods - private
//todo: This will be called each time we change any field
		private void ClearSigs(){
			for(int i=0;i<EFormCur.ListEFormFields.Count;i++){
				if(EFormCur.ListEFormFields[i].FieldType!=EnumEFormFieldType.SigBox){
					continue;
				}
				//todo:
				//When any field values change, the user is purposefully "invalidating" the old signature. They can resign.
				//But maybe only clear it if it was signed when this form was opened.
				//If it was unsigned when opened, they should be able to sign in any order.
				//Or if they signed it again since opening, that should count too.
				//So maybe the boolean should be if it was signed this session.
				//Use event, and use FrmCommItem as an example.
				//sigBox.ClearSignature(clearTopazTablet:false);
			}
		}

		private void SetCtrlWidth(){
			//This only sets control width, not width of form.
			//We let it grow as much as possible, limited by max width and by space available.
			if(!_isLoaded){
				return;
			}
			int maxWidth=EFormCur.MaxWidth;//no validation of range needed here
			maxWidth+=17+2;//scrollbar plus border width
			int avail=(int)ActualWidth-(int)ctrlEFormFill.Margin.Left-147;//147 is our chosen right margin
			if(maxWidth>avail){
				maxWidth=avail;
			}
			if(maxWidth<50){
				maxWidth=50;
				//if window gets extremely narrow, this control might spill out to the right
			}
			ctrlEFormFill.Width=maxWidth;
			ctrlEFormFill.UpdateLayout();
			try {
				ctrlEFormFill.FillFieldsFromControls();
			}
			catch(Helper32Exception ex) {
				//S3a-14g: a Topaz signature the 32-bit helper lost (before, the program ended). The box already says so, and a save says it again; a
				//message here would come with every size change. The layout is not rebuilt, so the box stays as it is for the user to clear and sign.
				ex.DoNothing();
				return;
			}
			ctrlEFormFill.RefreshLayout();
			//The one thing this doesn't do perfectly is
			//if already signed in this session, then size changed, then change text,
			//signature disappears when it shouldn't. 
			//I can live with that. User can just sign again. Why would they be resizing that much anyway?
		}

		///<summary>3 variables track the result.</summary>
		private void TryToSaveData() {
			if(_textLimits.IsTooLong()) {
				_wasError=true;
				return;
			}
			_wasError=false;
			_wasUnchanged=false;
			_wasSaved=false;
			//S3a-14g: a Topaz signature the 32-bit helper lost stops the save here, with the message, before anything is written; the window stays
			//open, so the user can clear the box and sign again. Before, GetSignature's failure ended the program.
			//The answers are finished before the signatures are read: phone numbers and SSN formatted and (API-SET-2), for a patient who is not a
			//minor, the fields only a minor's guardian sees (and their children) emptied. A form that keeps an earlier signature keeps its answers.
			ctrlEFormFill.DoFinishAnswers=true;
			try {
				ctrlEFormFill.CheckTopazSignaturesReachable();
				ctrlEFormFill.FillFieldsFromControls();
			}
			catch(Helper32Exception ex) {
				MsgBox.Show(ex.Message);
				_wasError=true;
				return;
			}
			if(!EFormCur.IsNew && !Security.IsAuthorized(EnumPermType.EFormEdit,EFormCur.DateTimeShown)) {
				_wasError=true;
				return;
			}
			//eClipboard, where Open Dental checks required fields, is cut, so they are checked here on every save. Fields hidden by conditional logic
			//are not required. The med list None checkbox is not stored in the field, so it is read from the control.
			EFormValidation eFormValidationR=EForms.ValidateRequired(EFormCur,ctrlEFormFill.GetMedListIsNoneChecked());
			if(eFormValidationR.ErrorMsg!="") {
				ctrlEFormFill.SetVisibilities(eFormValidationR.PageNum);
				MsgBox.Show(eFormValidationR.ErrorMsg);
				_wasError=true;
				return;
			}
			EFormValidation eFormValidation = EForms.Validate(EFormCur,_maskedSSNOld,doKeepAnswers:ctrlEFormFill.IsEarlierSignatureKept());
			if(eFormValidation.ErrorMsg!="") {
				ctrlEFormFill.SetVisibilities(eFormValidation.PageNum);
				MsgBox.Show(eFormValidation.ErrorMsg);
				_wasError=true;
				return;
			}
			DateTime dateTimeShown=DateTime.MinValue;
			try {
				dateTimeShown=DateTime.Parse(textDateTime.Text);
			}
			catch(Exception) {
				MsgBox.Show(this,"Please fix data entry errors first.");
				_wasError=true;
				return;
			}
			if(!FormSubmittedDates.TryParse(textDateSubmitted.Text,EFormCur.DateTimeSubmitted,out DateTime dateTimeSubmitted)) {
				MsgBox.Show(this,"Please fix data entry errors first.");
				_wasError=true;
				return;
			}
			long saveImageCategory=0;
			if(groupSaveImages.Visible){
				saveImageCategory=comboImageCat.GetSelectedDefNum();
			}
			//End of validation.
			//Test to see if any changes were made.
			bool isChanged=false;
			if(EFormCur.IsNew){
				isChanged=true;
			}
			if(EFormCur.Description!=textDescription.Text
				|| EFormCur.DateTimeShown!=dateTimeShown
				|| EFormCur.SaveImageCategory!=saveImageCategory
				|| EFormCur.PatNum!=_patNumOld)//Change Patient
			{
				isChanged=true;
			}
			isChanged|=EFormCur.DateTimeSubmitted!=dateTimeSubmitted;
			//Open Dental 26.1: a signature that is new or changed gets the server time; a cleared one loses its time.
			if(_eFormWindowSave==null) {//MA-ROUTE-FORMS: else the API does it with the save
				EFormFields.SetDateTimeSigs(EFormCur.ListEFormFields,_listEFormFieldsOld,() => MiscData.GetNowDateTime());
			}
			isChanged|=EFormFields.IsAnyChanged(EFormCur.ListEFormFields,_listEFormFieldsOld);
			//Auto Import fields (Open Dental 25.1) are written into the patient record only by the save that first inserts the form. A form that was
			//already in the database, whether saved here earlier or filled by Open Dental, is never imported again by opening and saving it.
			//The status is left as it is: Open Dental's 25.3 docs say a form added and filled in OD proper stays None; Filled is set by eClipboard.
			bool doAutoImport=EFormImport.ShouldAutoImportOnSave(EFormCur);
			if(!isChanged){
				_wasUnchanged=true;
				return;
			}
			if(!OkToSaveBecauseNoOtherEdits()) {
				_wasError=true;
				return;
			}
			if(_eFormWindowSave!=null) {//MA-ROUTE-FORMS: the whole form in one save, see FrmEFormFillEdit.Routed.cs
				SaveRouted(dateTimeShown,dateTimeSubmitted,saveImageCategory);
				return;
			}
			_listEFormFieldsOld=EFormFields.GetDeepCopy(EFormCur.ListEFormFields);
			//from here down we will actually save
			_wasSaved=true;
			EFormCur.Description=textDescription.Text;
			EFormCur.SaveImageCategory=saveImageCategory;
			//Open Dental 25.4: a new form saved with a signature and no date entered counts as submitted now (fork decision).
			EFormCur.DateTimeSubmitted=FormSubmittedDates.GetToSave(dateTimeSubmitted,EFormCur.IsNew,FormSubmittedDates.IsEFormSigned(EFormCur.ListEFormFields),
				DateTime.Now);
			textDateSubmitted.Text=FormSubmittedDates.ToDisplay(EFormCur.DateTimeSubmitted);
			if(EFormCur.IsNew){
				EFormCur.DateTimeShown=DateTime.Now;//instead of what user might have typed in
				//DateTEdited gets set automatically for insert
				EForms.Insert(EFormCur);
				EFormCur.IsNew=false;//because we frequently stay in this form
				for(int i=0;i<EFormCur.ListEFormFields.Count;i++) {
					EFormCur.ListEFormFields[i].EFormNum=EFormCur.EFormNum;
					EFormCur.ListEFormFields[i].ItemOrder=i;
					EFormFields.Insert(EFormCur.ListEFormFields[i]);
				}
			}
			else{
				EFormCur.DateTimeShown=dateTimeShown;
				EFormCur.DateTEdited=DateTime.Now;
				EForms.Update(EFormCur);
				EForms.MakeMovedLogEntries(EFormCur,_patNumOld);
			}
			_patNumOld=EFormCur.PatNum;
			//Synching here will be very easy compared to other places because user can't delete, add, or reorder. It's all just simple edits.
			//Could do this in a number of different ways.
			//Decided in this case that the simplest approach is to just
			//delete all of the fields that are on the form from the database and re-insert them.
			EFormFields.DeleteForForm(EFormCur.EFormNum);
			for(int i=0;i<EFormCur.ListEFormFields.Count;i++) {
				EFormCur.ListEFormFields[i].EFormNum=EFormCur.EFormNum;
				EFormCur.ListEFormFields[i].ItemOrder=i;
				EFormFields.Insert(EFormCur.ListEFormFields[i]);//ignores any existing PK when inserting
			}
			SecurityLogs.MakeLogEntry(EnumPermType.EFormEdit,EFormCur.PatNum,"EForm: "+EFormCur.Description+" from "+EFormCur.DateTimeShown.ToShortDateString());
			if(doAutoImport){
				EFormImport.ImportAutoFields(EFormCur,out List<string> listNotImported);//logs its own changes
				//ODOPTS: typed allergies or problems skipped because they match no list entry (EFormImportAllergiesAsOther or
				//EFormImportProblemsAsOther off) are in the Audit Trail; the user who saved the form is told too.
				string notImported=EFormImport.GetNotImportedMessage(listNotImported);
				if(notImported!=""){
					MsgBox.Show(notImported);
				}
			}
		}

		///<summary>API-SET-2: works out the built-in condition "Patient is a minor" for a form with such fields: the form's patient, on the day the form
		///is filled (its date). The patient's age decides alone below 1 and from 21, and an unknown birth date is not a minor; in between the practice's
		///minor age (the forms settings' Forms.MinorAge) is read from the OpenPMS API on a background thread,
		///18 until it answers and when it can't, and the fields are shown again if it changes the answer. Fields the caller already resolved are kept
		///unless the patient changed. With no patient the condition is not resolved and the fields show.</summary>
		private void ResolvePatientMinor(bool isPatientChanged){
			List<EFormField> listEFormFields=EFormCur.ListEFormFields;
			if(!EFormMinorRules.HasMinorFields(listEFormFields)){
				return;
			}
			if(!isPatientChanged && listEFormFields.Exists(x=>x.PatientMinor!=EnumEFormPatientMinor.NotResolved)){
				return;
			}
			Patient patient=null;
			if(EFormCur.PatNum!=0){
				patient=Patients.GetPat(EFormCur.PatNum);
			}
			if(patient==null){
				EFormMinorRules.SetPatientMinor(listEFormFields,EnumEFormPatientMinor.NotResolved);
				return;
			}
			DateTime dateFilled=EFormCur.DateTimeShown.Year<1880 ? DateTime.Today : EFormCur.DateTimeShown.Date;
			(int youngest,int oldest)? ages=OpenPmsDentalBusiness.Api.PatientsArea.PatientAges.GetOnDay(patient,dateFilled);
			EFormMinorRules.SetPatientMinor(listEFormFields,EFormMinorRules.Resolve(ages,EFormMinorRules.MinorAgeDefault));
			if(!EFormMinorRules.NeedsMinorAge(ages)){
				return;
			}
			string address=ApiConnection.GetAddressText();
			Func<string,ApiSettingsSection> funcRead=part=>ApiSettingsClient.Read(ApiConnection.GetSession,ApiConnection.ETags,part,address);
			_=ReadMinorAgeAsync(funcRead,EFormCur.PatNum,ages);
		}

		///<summary>API-SET-2: reads the practice's minor age off the UI thread, then applies it if the form's patient is still the same.</summary>
		private async System.Threading.Tasks.Task ReadMinorAgeAsync(Func<string,ApiSettingsSection> funcRead,long patNum,(int youngest,int oldest)? ages) {
			long eFormNum=EFormCur.EFormNum;
			int minorAge=await System.Threading.Tasks.Task.Run(()=>EFormMinorRules.ReadMinorAge(funcRead,
				line=>ODException.SwallowAnyException(()=>Logger.WriteLine("EForm "+eFormNum+": "+line,"EFormMinor"))));
			if(EFormCur.PatNum!=patNum || !IsLoaded){
				return;
			}
			EnumEFormPatientMinor eFormPatientMinor=EFormMinorRules.Resolve(ages,minorAge);
			if(!EFormCur.ListEFormFields.Exists(x=>x.PatientMinor!=eFormPatientMinor)){
				return;
			}
			EFormMinorRules.SetPatientMinor(EFormCur.ListEFormFields,eFormPatientMinor);
			try {
				ctrlEFormFill.FillFieldsFromControls();
			}
			catch(Helper32Exception ex) {
				ex.DoNothing();//a lost Topaz signature: the box already says so, and a save says it again (as SetCtrlWidth)
				return;
			}
			ctrlEFormFill.SetVisibilities(ctrlEFormFill.GetPageShowing(),forceRefresh:true);
		}

		#endregion Methods - private

		
	}
}