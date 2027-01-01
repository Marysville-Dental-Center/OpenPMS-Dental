using System;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Printing;
using System.Drawing.Text;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using CodeBase;

namespace OpenPmsDental{
	/// <summary></summary>
	public partial class FormLetterMerges : FormODBase {
		//private bool localChanged;
		//private int pagesPrinted=0;
		private Patient _patient;
		private List<LetterMerge> _listLetterMergesForCat;
		private bool _isChanged;
		///<summary>Of Create Data File and View Data File.</summary>
		private LetterMergeFiles _letterMergeFilesData;
		///<summary>The data that Word shows a template with that is open for editing in the practice's folder.</summary>
		private readonly List<LetterMergeFiles> _listLetterMergeFilesEdit=new List<LetterMergeFiles>();
		///<summary>Null: LetterMergeFiles.GetRoot.</summary>
		private string _rootFiles=null;
#if !DISABLE_MICROSOFT_OFFICE
		//private Word.Application wrdApp;
		///<summary>Word's document, late bound (dynamic COM) so no Office interop assembly is needed. Omitted optional arguments of Word's methods are
		///passed as missing, as the interop calls passed Missing before.</summary>
		private dynamic _wordDocument;
#endif
		private List<Def> _listDefsLetterMergeCat;
		///<summary>Set true when opened from the Chart module's New Chart Letter: the window is titled for picking the template of a chart letter.
		///The Chart Letter button works in either mode.</summary>
		public bool IsChartLetterMode;
		///<summary>The chart letter made with the Chart Letter button, or null.</summary>
		public Document DocumentChartLetter;

		///<summary></summary>
		public FormLetterMerges(Patient patient){
			InitializeComponent();// Required for Windows Form Designer support
			InitializeLayoutManager();
			_patient=patient;
			Lan.F(this);
		}

		
		private void FormLetterMerges_Load(object sender, System.EventArgs e) {
			LetterMergeFiles.DeleteLeftovers(_rootFiles);
			if(PracticeFiles.IsOn()) {
				BeginInvoke(() => LetterTemplateL.OfferEnded());//once this window shows
			}
			FillCats();
			if(listCategories.Items.Count>0){
				listCategories.SelectedIndex=0;
			}
			FillLetters();
			if(listLetters.Items.Count>0){
				listLetters.SelectedIndex=0;
			}
			comboImageCategory.Items.AddDefNone();
			comboImageCategory.Items.AddDefs(Defs.GetDefsForCategory(DefCat.ImageCats,true));
			SelectImageCat();
			if(IsChartLetterMode) {
				Text=Lan.g(this,"New Chart Letter - pick a letter, then click Chart Letter");
			}
		}

		///<summary>Creates a chart letter (24.4) for the patient from the selected letter's template. It is listed in the Chart module's progress
		///notes, not in the Imaging module.</summary>
		private void butChartLetter_Click(object sender,EventArgs e) {
			if(listLetters.SelectedIndex==-1) {
				MsgBox.Show(this,"Please select a letter first.");
				return;
			}
			LetterMerge letterMerge=_listLetterMergesForCat[listLetters.SelectedIndex];
			Document document=ChartLetterL.CreateFromTemplate(_patient,letterMerge);
			if(document==null) {
				return;
			}
			DocumentChartLetter=document;
			DialogResult=DialogResult.OK;
		}

		private void FillCats() {
			_listDefsLetterMergeCat=Defs.GetDefsForCategory(DefCat.LetterMergeCats,true);
			listCategories.Items.Clear();
			for(int i=0;i<_listDefsLetterMergeCat.Count;i++){
				listCategories.Items.Add(_listDefsLetterMergeCat[i].ItemName);
			}
		}

		private void FillLetters(){
			listLetters.Items.Clear();
			if(listCategories.SelectedIndex==-1){
				_listLetterMergesForCat=new List<LetterMerge>();
				return;
			}
			LetterMergeFields.RefreshCache();
			LetterMerges.RefreshCache();
			_listLetterMergesForCat=LetterMerges.GetListForCat(listCategories.SelectedIndex);
			for(int i=0;i<_listLetterMergesForCat.Count;i++){
				listLetters.Items.Add(_listLetterMergesForCat[i].Description);
			}
		}

		private void SelectImageCat() {
			long defNumLetter=0;
			if(listLetters.Items.Count>0 && listLetters.SelectedIndex>=0) {
				LetterMerge letterMergeSelected=_listLetterMergesForCat[listLetters.SelectedIndex];
				if(letterMergeSelected!=null) {
					defNumLetter=letterMergeSelected.ImageFolder;
				}
			}
			comboImageCategory.SetSelectedDefNum(defNumLetter); 
		}

		private void listCategories_Click(object sender, System.EventArgs e) {
			//selectedIndex already changed.
			FillLetters();
			if(listLetters.Items.Count>0){
				listLetters.SelectedIndex=0;
			}
			SelectImageCat();
		}

		private void butEditCats_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.DefEdit)){
				return;
			}
			using FormDefinitions formDefinitions=new FormDefinitions(DefCat.LetterMergeCats);
			formDefinitions.ShowDialog();
			FillCats();
		}

		private void listLetters_DoubleClick(object sender, System.EventArgs e) {
			if(listLetters.SelectedIndex==-1){
				return;
			}
			int selectedRow=listLetters.SelectedIndex;
			LetterMerge letterMerge=_listLetterMergesForCat[listLetters.SelectedIndex];
			using FormLetterMergeEdit formLetterMergeEdit=new FormLetterMergeEdit(letterMerge);
			formLetterMergeEdit.ShowDialog();
			FillLetters();
			if(listLetters.Items.Count>selectedRow){
				listLetters.SetSelected(selectedRow);
			}
			if(listLetters.SelectedIndex==-1 && listLetters.Items.Count>0) {
				listLetters.SelectedIndex=0;
			}
			SelectImageCat();
			_isChanged=true;
		}

		private void listLetters_Click(object sender,EventArgs e) {
			if(listLetters.SelectedIndex==-1) {
				return;
			}
			SelectImageCat();
		}

		private void butAdd_Click(object sender, System.EventArgs e) {
			if(listCategories.SelectedIndex==-1){
				MsgBox.Show(this,"Please select a category first.");
				return;
			}
			LetterMerge letterMerge=new LetterMerge();
			letterMerge.Category=_listDefsLetterMergeCat[listCategories.SelectedIndex].DefNum;
			using FormLetterMergeEdit formLetterMergeEdit=new FormLetterMergeEdit(letterMerge);
			formLetterMergeEdit.IsNew=true;
			formLetterMergeEdit.ShowDialog();
			FillLetters();
			_isChanged=true;
		}

		///<summary>The files of a new merge, with the data of this patient in them (READS-FILES). Null, after a message, when they can't be made.</summary>
		private LetterMergeFiles CreateFiles(LetterMerge letterMerge,byte[] bytesTemplate=null,string pathOpened=null) {
			DataTable table;
			try {
				table=LetterMergesQueries.GetLetterMergeInfo(_patient,letterMerge);
			}
			catch(Exception ex) {
				string message=Lan.g(this,"There was a error getting letter merge info:");
				MessageBox.Show(message+"\r\n"+ex.Message);
				return null;
			}
			table=FormQuery.MakeReadable(table,null,false);
			try {
				return new LetterMergeFiles(letterMerge.DataFileName,LetterMergeFiles.GetData(letterMerge,table),letterMerge.TemplateName,bytesTemplate,pathOpened,_rootFiles);
			}
			catch(ApplicationException ex) {
				MessageBox.Show(this,ex.Message);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				FriendlyException.Show(Lan.g(this,"The letter's files could not be written on this computer."),ex);
			}
			return null;
		}

		///<summary>Null, after a message, when the letter's template can't be read.</summary>
		private byte[] ReadTemplate(LetterMerge letterMerge) {
			try {
				byte[] bytesTemplate=LetterTemplates.Read(letterMerge);
				if(bytesTemplate==null) {
					MessageBox.Show(Lan.g(this,"Template file does not exist:")+"  "+letterMerge.TemplateName);
				}
				return bytesTemplate;
			}
			catch(Exception ex) when(ex is ApiException || ex is IOException || ex is UnauthorizedAccessException) {
				FriendlyException.Show(Lan.g(this,"The letter's template could not be read:")+" "+letterMerge.TemplateName+"\r\n"+ex.Message,ex);
				return null;
			}
		}

		private void butCreateData_Click(object sender, System.EventArgs e) {
			if(!CreateData()){
				return;
			}
			MessageBox.Show(this,Lan.g(this,"The data file is made. It is deleted when this window closes:")+"\r\n"+_letterMergeFilesData.DataPath);
		}

		private void butViewData_Click(object sender,EventArgs e) {
			if(!CreateData()){
				return;
			}
			ODFileUtils.ShellOpen(_letterMergeFilesData.DataPath);
		}

		private bool CreateData(){
			if(listLetters.SelectedIndex==-1){
				MsgBox.Show(this,"Please select a letter first.");
				return false;
			}
			LetterMerge letterMerge=_listLetterMergesForCat[listLetters.SelectedIndex];
			Cursor=Cursors.WaitCursor;
			_letterMergeFilesData?.Dispose();
			_letterMergeFilesData=CreateFiles(letterMerge);
			Cursor=Cursors.Default;
			return _letterMergeFilesData!=null;
		}

		private void butPrint_Click(object sender, System.EventArgs e) {//TODO: Implement ODprintout pattern
#if DISABLE_MICROSOFT_OFFICE
			MessageBox.Show(this, "This version of Open PMS - Dental does not support Microsoft Word.");
			return;
#endif
			if(listLetters.SelectedIndex==-1){
				MsgBox.Show(this,"Please select a letter first.");
				return;
			}
			LetterMerge letterMerge=_listLetterMergesForCat[listLetters.SelectedIndex];
			letterMerge.ImageFolder=comboImageCategory.GetSelectedDefNum();
			byte[] bytesTemplate=ReadTemplate(letterMerge);
			if(bytesTemplate==null) {
				return;
			}
			PrintDocument printDocument=new PrintDocument();
			if(!PrinterL.SetPrinter(printDocument,PrintSituation.Default,PrintedItem.OfRecord(PrintedKind.LetterMerge,letterMerge.LetterMergeNum,_patient.PatNum,name:letterMerge.Description))) {
				return;
			}
			PrintLetter(letterMerge,bytesTemplate,printDocument.PrinterSettings.PrinterName);
		}

		private void PrintLetter(LetterMerge letterMerge,byte[] bytesTemplate,string printerName) {
			using LetterMergeFiles letterMergeFiles=CreateFiles(letterMerge,bytesTemplate);
			if(letterMergeFiles==null) {
				return;
			}
			dynamic word_MailMerge;
			//Create an instance of Word.
			dynamic word_Application;
			try {
				word_Application=LetterMerges.GetWordApp();
			}
			catch(Exception ex) {
				FriendlyException.Show(LetterMerges.GetWordStartFailureText(ex,Lan.g(this,"Error. Is MS Word installed?")),ex);
				return;
			}
			try {
				//Open a document.
				_wordDocument=LetterTemplateWord.Open(word_Application,letterMergeFiles.TemplatePath);
				_wordDocument.Select();
				word_MailMerge=_wordDocument.MailMerge;
				//Attach the data file.
				_wordDocument.MailMerge.OpenDataSource(letterMergeFiles.DataPath);
				word_MailMerge.Destination = LetterMerges.WORD_MAIL_MERGE_TO_PRINTER;
				//WrdApp.ActivePrinter=pd.PrinterSettings.PrinterName;
				//replaced with following 4 lines due to MS bug that changes computer default printer
				object word_Basic = word_Application.WordBasic;
				object[] objectArrayWBValues = new object[] { printerName, 1 };
				String[] stringArrayWBNames = new String[] { "Printer", "DoNotSetAsSysDefault" };
				word_Basic.GetType().InvokeMember("FilePrintSetup", BindingFlags.InvokeMethod, null, word_Basic, objectArrayWBValues, null, null, stringArrayWBNames);
				word_MailMerge.Execute(false);
			}
			catch(Exception ex) {//Word refused something, or the user cancelled in Word: also a COMException
				TellWordFailed(Lan.g(this,"The letter was not printed:"),letterMerge,ex);
				return;
			}
			if(letterMerge.ImageFolder!=0) {//if image folder exist for this letter, save to AtoZ folder
				try {
					_wordDocument.Select();
					word_MailMerge.Destination = LetterMerges.WORD_MAIL_MERGE_TO_NEW_DOCUMENT;
					word_MailMerge.Execute(false);
					word_Application.Activate();
					string tempFilePath=letterMergeFiles.GetPathForResult("letter"+GetFileExtensionForWordDoc(letterMergeFiles.TemplatePath));
					Object objectFileName=tempFilePath;
					word_Application.ActiveDocument.SaveAs(objectFileName);//save the document 
					word_Application.ActiveDocument.Close();
					SaveToImageFolder(tempFilePath,letterMerge);
				}
				catch(Exception ex) {
					FriendlyException.Show(Lan.g(this,"Error saving file to the Image module:")+"\r\n"+ex.Message,ex);
				}
			}
			//Close the original form document since just one record.
			try {
				_wordDocument.Saved=true;
				_wordDocument.Close(false);
				//At this point, Word remains open with no documents.
				word_Application.WindowState=LetterMerges.WORD_WINDOW_STATE_MINIMIZE;
			}
			catch(Exception ex) {//the letter is printed, so its commlog follows
				TellWordFailed(Lan.g(this,"The letter is printed, but Word could not close it:"),letterMerge,ex);
			}
			word_MailMerge=null;
			_wordDocument=null;
			Commlog commlog=new Commlog();
			commlog.CommDateTime=DateTime.Now;
			commlog.CommType=Commlogs.GetTypeAuto(CommItemTypeAuto.MISC);
			commlog.Mode_=CommItemMode.Mail;
			commlog.SentOrReceived=CommSentOrReceived.Sent;
			commlog.PatNum=_patient.PatNum;
			commlog.Note="Letter sent: "+letterMerge.Description+". ";
			commlog.UserNum=Security.CurUser.UserNum;
			CommlogL.TryRecord(commlog,CommlogOrigin.Letter,Lan.g(this,"The letter is made, but its commlog is not:"));
			DialogResult=DialogResult.OK;
		}

		private void butPreview_Click(object sender, System.EventArgs e) {
#if !DISABLE_MICROSOFT_OFFICE
			if(listLetters.SelectedIndex==-1){
				MsgBox.Show(this,"Please select a letter first.");
				return;
			}
			LetterMerge letterMerge=_listLetterMergesForCat[listLetters.SelectedIndex];
			letterMerge.ImageFolder=comboImageCategory.GetSelectedDefNum();
			byte[] bytesTemplate=ReadTemplate(letterMerge);
			if(bytesTemplate==null) {
				return;
			}
			using LetterMergeFiles letterMergeFiles=CreateFiles(letterMerge,bytesTemplate);
			if(letterMergeFiles==null) {
				return;
			}
			dynamic word_MailMerge;
			//Create an instance of Word.
			dynamic word_Application;
			try{
				word_Application=LetterMerges.GetWordApp();
			}
			catch(Exception ex) {
				FriendlyException.Show(LetterMerges.GetWordStartFailureText(ex,Lan.g(this,"Error. Is MS Word installed?")),ex);
				return;
			}
			string errorMessage="";
			//Open a document.
			try {
				_wordDocument=LetterTemplateWord.Open(word_Application,letterMergeFiles.TemplatePath);
				_wordDocument.Select();
			}
			catch(Exception ex) {
				TellWordFailed(Lan.g(this,"Error opening document:"),letterMerge,ex);
				return;
			}
			//Attach the data file.
			try {
				word_MailMerge=_wordDocument.MailMerge;
				_wordDocument.MailMerge.OpenDataSource(letterMergeFiles.DataPath);
				word_MailMerge.Destination = LetterMerges.WORD_MAIL_MERGE_TO_NEW_DOCUMENT;
				word_MailMerge.Execute(false);
			}
			catch(Exception ex) {
				errorMessage=Lan.g(this,"Error attaching data file:")+"\r\n"+ex.Message;
				MessageBox.Show(errorMessage);
				return;
			}
			Document document=null;
			if(letterMerge.ImageFolder!=0) {//if image folder exist for this letter, save to AtoZ folder
				string tempFilePath=letterMergeFiles.GetPathForResult("letter"+GetFileExtensionForWordDoc(letterMergeFiles.TemplatePath));
				Object objectFileName=tempFilePath;
				try {
					word_Application.Activate();
					word_Application.ActiveDocument.SaveAs(objectFileName);//save the document to temp location
					document=SaveToImageFolder(tempFilePath,letterMerge);
				}
				catch(Exception ex) {//the letter is open in Word all the same, as one without an image folder
					TellWordFailed(Lan.g(this,"The letter is open in Word, but it could not be saved in the Imaging module:"),letterMerge,ex);
				}
			}
			string fileName="";
			if(document!=null) {
				try {
					//Open document from the atoz folder.
					string patFolder=ImageStore.GetPatientFolder(_patient,ImageStore.GetPreferredAtoZpath());
					fileName=OpenPmsDentalBusiness.Api.ImagesArea.ImageFiles.IsOn ? OpenPmsDentalBusiness.Api.ImagesArea.ImageFiles.MakeCopy(document,isReadOnly:true)//Word then says that changes are not kept
						: ImageStore.GetFilePath(document,patFolder);
				}
				catch(Exception ex) {//the merged letter stays open
					TellWordFailed(Lan.g(this,"The letter is saved in the Imaging module, but it could not be opened from there. It is open in Word:"),letterMerge,ex);
				}
			}
			if(fileName!="") {
				if(!FileAtoZ.Exists(fileName)){
					MsgBox.Show(Lan.g(this,"Error saving file to the Imaging module: ")+" "+document.FileName);
					return;
				}
				FileAtoZ.StartProcess(fileName);
				try {
					word_Application.ActiveDocument.Close();//Necessary since we created an extra document
				}
				catch(Exception ex) {//it is saved, and shown
					TellWordFailed(Lan.g(this,"Error closing document:"),letterMerge,ex);
				}
			}
			//Close the original form document since just one record.
			try {
				_wordDocument.Saved=true;
				_wordDocument.Close(false);
			}
			catch(Exception ex) {
				errorMessage=Lan.g(this,"Error closing document:")+"\r\n"+ex.Message;
				MessageBox.Show(errorMessage);
				return;
			}
			//At this point, Word remains open with just one new document.
			try {
				word_Application.Activate();
				if(word_Application.WindowState==LetterMerges.WORD_WINDOW_STATE_MINIMIZE) {
					word_Application.WindowState=LetterMerges.WORD_WINDOW_STATE_MAXIMIZE;
				}
			}
			catch(Exception ex) {
				errorMessage=Lan.g(this,"Error showing Microsoft Word:")+"\r\n"+ex.Message;
				MessageBox.Show(errorMessage);
				return;
			}
			word_MailMerge=null;
			_wordDocument=null;
			Commlog commlog=new Commlog();
			commlog.CommDateTime=DateTime.Now;
			commlog.CommType=Commlogs.GetTypeAuto(CommItemTypeAuto.MISC);
			commlog.Mode_=CommItemMode.Mail;
			commlog.SentOrReceived=CommSentOrReceived.Sent;
			commlog.PatNum=_patient.PatNum;
			commlog.Note="Letter sent: "+letterMerge.Description+". ";
			commlog.UserNum=Security.CurUser.UserNum;
			CommlogL.TryRecord(commlog,CommlogOrigin.Letter,Lan.g(this,"The letter is made, but its commlog is not:"));
#else
			MessageBox.Show(this, "This version of Open PMS - Dental does not support Microsoft Word.");
#endif
			//this window now closes regardless of whether the user saved the comm item.
			DialogResult=DialogResult.OK;
		}

		///<summary>Word refused something (a COMException): the letter's template is named, and the program goes on. Without this it ended.</summary>
		private static void TellWordFailed(string text,LetterMerge letterMerge,Exception exception) {
			FriendlyException.Show(text+" "+letterMerge.TemplateName+"\r\n"+exception.Message,exception);
		}

		///<summary>Returns default Microsoft Word extension of .docx. Returns extension .doc If the file passed in has an extension of .dot,.doc,or .dotm.</summary>
		private string GetFileExtensionForWordDoc(string filePath) {
			string retVal=".docx";//default file extension
			string ext=Path.GetExtension(filePath).ToLower();
			List<string> listBackwardCompat=new List<string> { ".dot",".doc",".dotm" };
			if(listBackwardCompat.Contains(ext)) {
				retVal=".doc";
			}
			return retVal;
		}

		private Document SaveToImageFolder(string fileSourcePath,LetterMerge letterMerge) {
			if(letterMerge.ImageFolder==0) {//This shouldn't happen
				return new Document();
			}
			return ImageStore.ImportArchive(fileSourcePath,Defs.GetImageCategoryForNew(letterMerge.ImageFolder),_patient,docNum => TextFit.WithEnd(letterMerge.Description,docNum,ColumnWidths.Get<Document>(nameof(Document.Description))),
				GetFileExtensionForWordDoc(fileSourcePath),documentOrigin:DocumentOrigin.LetterMerge);
		}

		private void butEditTemplate_Click(object sender, System.EventArgs e) {
#if !DISABLE_MICROSOFT_OFFICE
			if(listLetters.SelectedIndex==-1){
				MsgBox.Show(this,"Please select a letter first.");
				return;
			}
			LetterMerge letterMerge=_listLetterMergesForCat[listLetters.SelectedIndex];
			byte[] bytesTemplate=ReadTemplate(letterMerge);
			if(bytesTemplate==null) {
				return;
			}
			bool isServed=PracticeFiles.IsServed(PracticeFolder.LetterTemplates);
			string templateFile=isServed ? null : StoredFiles.TryGetLetterTemplatePath(letterMerge);//the practice's folder: Word opens the file itself
			LetterMergeFiles letterMergeFiles=CreateFiles(letterMerge,pathOpened:templateFile);
			if(letterMergeFiles==null) {
				return;
			}
			_listLetterMergeFilesEdit.Add(letterMergeFiles);
			//Create an instance of Word.
			dynamic word_Application;
			try {
				word_Application=LetterMerges.GetWordApp();
			}
			catch(Exception ex) {
				FriendlyException.Show(LetterMerges.GetWordStartFailureText(ex,Lan.g(this,"Error. Is MS Word installed?")),ex);
				return;
			}
			string dataFile=letterMergeFiles.DataPath;
			if(isServed) {
				_listLetterMergeFilesEdit.Remove(letterMergeFiles);//deleted with the working copy
				try {
					templateFile=LetterTemplateL.StartEdit(letterMerge.TemplateName,bytesTemplate,letterMergeFiles);
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					letterMergeFiles.Dispose();
					FriendlyException.Show(Lan.g(this,"The letter's files could not be written on this computer."),ex);
					return;
				}
			}
			//Open a document.
			try {
				_wordDocument=LetterTemplateWord.Open(word_Application,templateFile);
				_wordDocument.Select();
				//Attach the data file.
				if(File.Exists(dataFile)) {//not when the template was open already
					_wordDocument.MailMerge.OpenDataSource(dataFile);
				}
				//At this point, Word remains open with just one new document.
				if(word_Application.WindowState==LetterMerges.WORD_WINDOW_STATE_MINIMIZE){
					word_Application.WindowState=LetterMerges.WORD_WINDOW_STATE_MAXIMIZE;
				}
			}
			catch(Exception ex) {
				TellWordFailed(Lan.g(this,"Error opening document:"),letterMerge,ex);
			}
			_wordDocument=null;
#else
			MessageBox.Show(this, "This version of Open PMS - Dental does not support Microsoft Word.");
#endif
		}

		private void FormLetterMerges_Closing(object sender, System.ComponentModel.CancelEventArgs e) {
			_letterMergeFilesData?.Dispose();
			_listLetterMergeFilesEdit.ForEach(x => x.Dispose());
			_listLetterMergeFilesEdit.Clear();
			if(_isChanged){
				DataValid.SetInvalid(InvalidType.LetterMerge);
			}
		}

	}
}