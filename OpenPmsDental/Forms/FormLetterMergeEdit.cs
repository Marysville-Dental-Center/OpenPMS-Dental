using System;
using System.Collections;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.SetupLists;
using CodeBase;
using System.Collections.Generic;

namespace OpenPmsDental{
	/// <summary></summary>
	public partial class FormLetterMergeEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		private LetterMerge _letterMerge;
		private string mergePath;

		//private ArrayList ALpatSelect;

		///<summary></summary>
		public FormLetterMergeEdit(LetterMerge letterMerge)
		{
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<LetterMerge>(textDescription,nameof(LetterMerge.Description));
			_textLimits.Set<LetterMerge>(textTemplateName,nameof(LetterMerge.TemplateName));
			_textLimits.Set<LetterMerge>(textDataFileName,nameof(LetterMerge.DataFileName));
			_letterMerge=letterMerge;
			Lan.F(this);
		}

		///<summary>As loaded.</summary>
		private List<string> _listFieldNamesOld;

		private void FormLetterMergeEdit_Load(object sender, System.EventArgs e) {
			_listFieldNamesOld=_letterMerge.Fields;//read from the cache
			textDescription.Text=_letterMerge.Description;
			mergePath=PrefC.GetString(PrefName.LetterMergePath);
			textPath.Text=mergePath;
			textTemplateName.Text=_letterMerge.TemplateName;
			textDataFileName.Text=_letterMerge.DataFileName;
			comboCategory.Items.AddDefs(Defs.GetDefsForCategory(DefCat.LetterMergeCats,true));
			if(_letterMerge.Category!=0) {
				comboCategory.SetSelectedDefNum(_letterMerge.Category);
			}
			comboImageFolder.Items.Clear();
			comboImageFolder.Items.AddDefNone();
			comboImageFolder.Items.AddDefs(Defs.GetDefsForCategory(DefCat.ImageCats,true));
			comboImageFolder.SetSelectedDefNum(_letterMerge.ImageFolder); 
			FillPatSelect();
			FillListReferral();
			FillListOther();
		}

		private void FillPatSelect(){
			listPatSelect.Items.Clear();
			listPatSelect.Items.Add("PatNum"); 
			listPatSelect.Items.Add("LName");
			listPatSelect.Items.Add("FName");
			listPatSelect.Items.Add("MiddleI"); 
			listPatSelect.Items.Add("Preferred");
			listPatSelect.Items.Add("Title");
			listPatSelect.Items.Add("Salutation");
			listPatSelect.Items.Add("Address"); 
			listPatSelect.Items.Add("Address2");
			listPatSelect.Items.Add("City"); 
			listPatSelect.Items.Add("State");   
			listPatSelect.Items.Add("Zip");
			listPatSelect.Items.Add("HmPhone");
			listPatSelect.Items.Add("WkPhone"); 
			listPatSelect.Items.Add("WirelessPhone"); 
			listPatSelect.Items.Add("Birthdate");
			listPatSelect.Items.Add("Email");
			listPatSelect.Items.Add("SSN");
			listPatSelect.Items.Add("Gender");
			listPatSelect.Items.Add("PatStatus");
			listPatSelect.Items.Add("Position");  
			listPatSelect.Items.Add("CreditType");
			listPatSelect.Items.Add("BillingType"); 
			listPatSelect.Items.Add("ChartNumber");   
			listPatSelect.Items.Add("PriProv"); 
			listPatSelect.Items.Add("SecProv");
			listPatSelect.Items.Add("FeeSched"); 
			listPatSelect.Items.Add("ApptModNote");
			listPatSelect.Items.Add("AddrNote"); 
			listPatSelect.Items.Add("EstBalance"); 
			listPatSelect.Items.Add("FamFinUrgNote"); 
			listPatSelect.Items.Add("Guarantor");   
			listPatSelect.Items.Add("ImageFolder");
			listPatSelect.Items.Add("MedUrgNote"); 
			listPatSelect.Items.Add("NextAptNum"); 
			listPatSelect.Items.Add("SchoolName"); 
			listPatSelect.Items.Add("StudentStatus");
			listPatSelect.Items.Add("MedicaidID");
			listPatSelect.Items.Add("Bal_0_30");
			listPatSelect.Items.Add("Bal_31_60");
			listPatSelect.Items.Add("Bal_61_90");
			listPatSelect.Items.Add("BalOver90");
			listPatSelect.Items.Add("InsEst");
			listPatSelect.Items.Add("BalTotal");
			listPatSelect.Items.Add("EmployerNum");
			listPatSelect.Items.Add("Race"); //Race is depricated in the patient table, we get it from the PatientRace table entries converted into a PatientRaceOld enum value.
			listPatSelect.Items.Add("County");
			listPatSelect.Items.Add("GradeSchool");
			listPatSelect.Items.Add("GradeLevel");
			listPatSelect.Items.Add("Urgency");
			listPatSelect.Items.Add("DateFirstVisit");
			for(int i=0;i<_letterMerge.Fields.Count;i++){
				for(int j=0;j<listPatSelect.Items.Count;j++){
					if(listPatSelect.Items.GetTextShowingAt(j)==(string)_letterMerge.Fields[i]){
						listPatSelect.SetSelected(j);
					}
				}
			}
		}

		private void FillListReferral(){
			listReferral.Items.Add("LName");
			listReferral.Items.Add("FName");
			listReferral.Items.Add("MName");       
			listReferral.Items.Add("Title"); 
			listReferral.Items.Add("Address"); 
			listReferral.Items.Add("Address2");
			listReferral.Items.Add("City");
			listReferral.Items.Add("ST");
			listReferral.Items.Add("Zip");
			listReferral.Items.Add("Telephone");
			listReferral.Items.Add("Phone2"); 
			listReferral.Items.Add("Email");
			listReferral.Items.Add("IsHidden"); 
			listReferral.Items.Add("NotPerson");  
			listReferral.Items.Add("PatNum"); 
			listReferral.Items.Add("ReferralNum");
			listReferral.Items.Add("Specialty"); 
			listReferral.Items.Add("SSN");
			listReferral.Items.Add("UsingTIN"); 
			listReferral.Items.Add("Note");
			for(int i=0;i<_letterMerge.Fields.Count;i++){
				for(int j=0;j<listReferral.Items.Count;j++){
					if("referral."+listReferral.Items.GetTextShowingAt(j)==(string)_letterMerge.Fields[i]){
						listReferral.SetSelected(j);
					}
				}
			}
		}

		private void FillListOther(){
			listOther.Items.Add("TPResponsPartyNameFL");
			listOther.Items.Add("TPResponsPartyAddress");
			listOther.Items.Add("TPResponsPartyCityStZip");
			listOther.Items.Add("SiteDescription");
			listOther.Items.Add("DateOfLastSavedTP");
			listOther.Items.Add("DateRecallDue");
			listOther.Items.Add("CarrierName");
			listOther.Items.Add("CarrierAddress");
			listOther.Items.Add("CarrierAddress2");
			listOther.Items.Add("CarrierCityStZip");
			listOther.Items.Add("SubscriberNameFL");
			listOther.Items.Add("SubscriberID");
			listOther.Items.Add("NextSchedAppt");
			listOther.Items.Add("Age");
			for(int i=0;i<_letterMerge.Fields.Count;i++){
				for(int j=0;j<listOther.Items.Count;j++){
					if(listOther.Items.GetTextShowingAt(j)==(string)_letterMerge.Fields[i]){
						listOther.SetSelected(j);
					}
				}
			}
		}

		private void butEditPaths_Click(object sender, System.EventArgs e) {
			using FormPath formPath=new FormPath();
			formPath.ShowDialog();
			mergePath=PrefC.GetString(PrefName.LetterMergePath);
			textPath.Text=mergePath;
		}

		private void butBrowse_Click(object sender, System.EventArgs e) {
			if(PickStoredTemplate()) {
				return;
			}
			if(!Directory.Exists(PrefC.GetString(PrefName.LetterMergePath))){
				MsgBox.Show(this,"Letter merge path invalid");
				return;
			}
			openFileDlg.InitialDirectory=PrefC.GetString(PrefName.LetterMergePath);
			if(openFileDlg.ShowDialog() !=DialogResult.OK){
				openFileDlg.Dispose();
				return;
			}
			textTemplateName.Text=Path.GetFileName(openFileDlg.FileName);
			openFileDlg.Dispose();
		}

		///<summary>READS-FILES: picks one of the server's templates, or stores one of this computer's there. False when the practice's folder is opened instead.</summary>
		private bool PickStoredTemplate() {
			try {
				List<string> listNames=PracticeFiles.GetNames(PracticeFolder.LetterTemplates);
				if(listNames==null) {
					return false;
				}
				listNames.Insert(0,Lan.g(this,"Import from this computer..."));
				InputBox inputBox=new InputBox(Lan.g(this,"Letter templates"),listNames);
				inputBox.ShowDialog();
				if(inputBox.IsDialogCancel || inputBox.SelectedIndex<0) {
					return true;
				}
				if(inputBox.SelectedIndex>0) {
					textTemplateName.Text=listNames[inputBox.SelectedIndex];
					return true;
				}
				using OpenFileDialog openFileDialog=new OpenFileDialog();
				if(openFileDialog.ShowDialog()!=DialogResult.OK) {
					return true;
				}
				string name=Path.GetFileName(openFileDialog.FileName);
				PracticeFiles.Upload(PracticeFolder.LetterTemplates,name,File.ReadAllBytes(openFileDialog.FileName));
				textTemplateName.Text=name;
			}
			catch(Exception ex) when(ex is ApiException || ex is IOException || ex is UnauthorizedAccessException) {
				FriendlyException.Show(ex.Message,ex);
			}
			return true;
		}

		///<summary>READS-FILES: stores a new, empty template on the server. False when it isn't stored, after a message.</summary>
		private bool TryStoreNew(byte[] arrayBytes) {
			try {
				PracticeFiles.Upload(PracticeFolder.LetterTemplates,textTemplateName.Text,arrayBytes);
				return true;
			}
			catch(ApiException ex) when(PracticeFiles.IsNameInUse(ex)) {
				MsgBox.Show(this,"A file with that name already exists.  Choose a different name, or close this window to edit the template.");
			}
			catch(ApiException ex) {
				FriendlyException.Show(Lan.g(this,"The template could not be created.")+"\r\n"+ex.Message,ex);
			}
			return false;
		}

		///<summary>READS-FILES: asks the server the first time. False, after a message, when the server doesn't answer.</summary>
		private bool TryGetIsServed(out bool isServed) {
			isServed=false;
			try {
				isServed=PracticeFiles.GetNames(PracticeFolder.LetterTemplates)!=null;
				return true;
			}
			catch(ApiException ex) {
				FriendlyException.Show(ex.Message,ex);
				return false;
			}
		}

		private void butNew_Click(object sender, System.EventArgs e) {
			if(DocxMailMerge.IsSupportedTemplate(textTemplateName.Text) && Path.GetExtension(textTemplateName.Text).ToLower()==".docx") {
				CreateDocxTemplate();//No word processor needed. Also the usual format for chart letter templates.
				return;
			}
			#if DISABLE_MICROSOFT_OFFICE
				MessageBox.Show(this, "This version of Open PMS - Dental does not support Microsoft Word.");
				return;
			#endif
			if(!TryGetIsServed(out bool isServed)) {
				return;
			}
			using LetterMergeFiles letterMergeFiles=isServed ? new LetterMergeFiles("data.txt","") : null;//a place for the new file until it is stored
			string folderTemplates=isServed ? letterMergeFiles.FolderPath : PrefC.GetString(PrefName.LetterMergePath);
			if(!Directory.Exists(folderTemplates)){
				MsgBox.Show(this,"Letter merge path invalid");
				return;
			}
			if(textTemplateName.Text==""){
				MsgBox.Show(this,"Please enter a template file name first.");
				return;
			}
			string templateFile=PathInside.GetPathBelow(folderTemplates,textTemplateName.Text);
			if(templateFile==null) {
				MsgBox.Show(this,"Please enter a template file name first.");
				return;
			}
			if(File.Exists(templateFile)){
				MsgBox.Show(this,"A file with that name already exists.  Choose a different name, or close this window to edit the template.");
				return;
			}
			//Create an instance of Word. Late bound (dynamic COM); omitted optional arguments are passed as missing, as before.
			dynamic word_Application;
			try {
				word_Application=LetterMerges.GetWordApp();
			}
			catch(Exception ex) {
				if(ex is WordRegistrationException) {
					FriendlyException.Show(ex.Message,ex);//a clear message for a broken registration (N64-A), as the other callers show it (CLEAN-1)
					return;
				}
				MsgBox.Show(this,"Error. Is MS Word installed?");
				return;
			}
			//Create a new document.
			byte[] arrayBytes=null;
			try {
				dynamic word_Document;
				word_Document=word_Application.Documents.Add();
				word_Document.SaveAs(templateFile);
				word_Document.Saved=true;
				word_Document.Close(false);
				word_Application.WindowState=LetterMerges.WORD_WINDOW_STATE_MINIMIZE;
				word_Document=null;
				if(isServed) {
					arrayBytes=File.ReadAllBytes(templateFile);
				}
			}
			catch(Exception ex) {//Word refused something (a COMException), or the file is still held
				FriendlyException.Show(Lan.g(this,"The template could not be created.")+" "+textTemplateName.Text+"\r\n"+ex.Message,ex);
				return;
			}
			if(isServed && !TryStoreNew(arrayBytes)) {
				return;
			}
			MsgBox.Show(this,"Done. You can edit the new template after closing this window.");
		}

		///<summary>Writes a starter .docx template with a merge field for each field selected in this window, without a word processor.</summary>
		private void CreateDocxTemplate() {
			if(!TryGetIsServed(out bool isServed)) {
				return;
			}
			if(!isServed && !Directory.Exists(PrefC.GetString(PrefName.LetterMergePath))){
				MsgBox.Show(this,"Letter merge path invalid");
				return;
			}
			string templateFile=isServed ? null : PathInside.GetPathBelow(PrefC.GetString(PrefName.LetterMergePath),textTemplateName.Text);
			if(!isServed && templateFile==null) {
				MsgBox.Show(this,"Please enter a template file name first.");
				return;
			}
			if(!isServed && File.Exists(templateFile)){
				MsgBox.Show(this,"A file with that name already exists.  Choose a different name, or close this window to edit the template.");
				return;
			}
			List<string> listFieldNames=new List<string>();
			for(int i=0;i<listPatSelect.SelectedIndices.Count;i++){
				listFieldNames.Add(listPatSelect.Items.GetTextShowingAt(listPatSelect.SelectedIndices[i]));
			}
			for(int i=0;i<listReferral.SelectedIndices.Count;i++){
				listFieldNames.Add(LetterMergesQueries.GetDataFieldName("referral."+listReferral.Items.GetTextShowingAt(listReferral.SelectedIndices[i])));
			}
			for(int i=0;i<listOther.SelectedIndices.Count;i++){
				listFieldNames.Add(listOther.Items.GetTextShowingAt(listOther.SelectedIndices[i]));
			}
			try {
				byte[] arrayBytes=DocxMailMerge.CreateTemplate(textDescription.Text,listFieldNames);
				if(!isServed) {
					File.WriteAllBytes(templateFile,arrayBytes);
				}
				else if(!TryStoreNew(arrayBytes)) {
					return;
				}
			}
			catch(Exception ex) {
				FriendlyException.Show(Lan.g(this,"The template could not be created."),ex);
				return;
			}
			MsgBox.Show(this,"Done. The new template lists the selected fields. Edit it with any program that opens .docx files after closing this window.");
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete?")){
				return;
			}
			if(!SetupSaveL.TrySave(() => LetterMerges.Delete(_letterMerge))) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textDescription.Text==""){
				MsgBox.Show(this,"Please enter a description");
				return;
			}
			if(this.textDataFileName.Text==""
				|| this.textTemplateName.Text=="")
			{
				MsgBox.Show(this,"Filenames cannot be left blank.");
				return;
			}
			if(comboCategory.GetSelectedDefNum()==0){
				MsgBox.Show(this,"Please select a category");
				return;
			}
			if(listPatSelect.SelectedIndices.Count==0
				&& listReferral.SelectedIndices.Count==0)
			{
				MsgBox.Show(this,"Please select at least one field.");
				return;
			}
			Cursor.Current=Cursors.WaitCursor;
			LetterMerge letterMergeOld=SetupListRefusal.CopyOf(_letterMerge);//nothing changes it before here
			_letterMerge.Description=textDescription.Text;
			_letterMerge.TemplateName=textTemplateName.Text;
			_letterMerge.DataFileName=textDataFileName.Text;
			_letterMerge.Category=comboCategory.GetSelectedDefNum();
			_letterMerge.ImageFolder=comboImageFolder.GetSelectedDefNum();
			List<string> listFieldNames=new List<string>();
			for(int i=0;i<listPatSelect.SelectedIndices.Count;i++){
				listFieldNames.Add(listPatSelect.Items.GetTextShowingAt(listPatSelect.SelectedIndices[i]));
			}
			for(int i=0;i<listReferral.SelectedIndices.Count;i++){
				listFieldNames.Add("referral."+listReferral.Items.GetTextShowingAt(listReferral.SelectedIndices[i]));
			}
			for(int i=0;i<listOther.SelectedIndices.Count;i++){
				listFieldNames.Add(listOther.Items.GetTextShowingAt(listOther.SelectedIndices[i]));
			}
			bool isSaved=SetupSaveL.TrySave(() => LetterMerges.SaveWithFields(_letterMerge,IsNew ? null : letterMergeOld,listFieldNames,_listFieldNamesOld),
				_letterMerge,letterMergeOld);
			Cursor.Current=Cursors.Default;
			if(!isSaved) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}