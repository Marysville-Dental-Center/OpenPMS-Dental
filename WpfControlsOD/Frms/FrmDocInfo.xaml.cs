using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using WpfControls.UI;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
///<summary></summary>
	public partial class FrmDocInfo : FrmODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		private Patient _patient;
		private Document _document;
		///<summary>If the image is stored in the db, it would be a waste of time to update the image if just changing a few fields in this window, so a synch is used.</summary>
		private Document _documentOld;
		//private string _initialCategoryName;
		private bool _isOkDisabled;
		private List<Def> _listDefsImageCats;
		///<summary>Used for permissions in the case where the user has permission to create but not edit a document.</summary>
		private bool _isDocCreate;

		///<summary>This hides the category selection</summary>
		public bool IsMountItem;
		///<summary>IMG-DISP-2 (docs/specs/xray-display-rendering.md 4.9): shows a document in the image viewer, its own window (the program's
		///FormImageViewer), so the 16-bit original opens even when its category is hidden. Set by the caller; null hides Open.</summary>
		public Action<Document> ActionOpenDocument;
		///<summary>The link of this document to the other image of its pair, or null.</summary>
		private DocumentPairLink _documentPairLink;

		///<summary></summary>
		public FrmDocInfo(Patient patient,Document document,bool isOkDisabled=false,bool isDocCreate=false){
			InitializeComponent();
			_textLimits.Set<Document>(textToothNumbers,nameof(Document.ToothNumbers));
			_textLimits.Set<Document>(textDescript,nameof(Document.Description));
			_patient=patient;
			_document=document;
			_documentOld=_document.Copy();
			_isOkDisabled=isOkDisabled;
			_isDocCreate=isDocCreate;
			Load+=FrmDocInfo_Load;
			KeyDown+=Frm_KeyDown;
			PreviewKeyDown+=FrmDocInfo_PreviewKeyDown;
		}

		///<summary></summary>
		public void FrmDocInfo_Load(object sender, System.EventArgs e){
			if(CodeBase.ODBuild.IsDebug()){
				labelDocNum.Text="DocNum:"+_document.DocNum.ToString();
			}
			else{
				labelDocNum.Visible=false;
			}
			Lang.F(this);
			if(_isDocCreate){
				//Blocking for creating is done in other places outside this form
			}
			else if(!Security.IsAuthorized(EnumPermType.ImageEdit,_documentOld.DateCreated,suppressMessage:true)) {
				butSave.IsEnabled=false;
			}
			else if(!ImageSignaturePermissions.IsAuthorizedForSigned(_documentOld,suppressMessage:true)) {
				//24.4: a signed image also needs SignedImageEdit. The window still opens so the info can be read.
				butSave.IsEnabled=false;
			}
			if(IsMountItem){
				labelCategory.Visible=false;
				listCategory.Visible=false;
			}
			else{
				labelMountItem.Visible=false;
			}
			if(_isOkDisabled) {
				butSave.IsEnabled=false;
			}
			listCategory.Items.Clear();
			_listDefsImageCats=Defs.GetDefsForCategory(DefCat.ImageCats,true);
			for(int i=0;i<_listDefsImageCats.Count;i++){
				string folderName=_listDefsImageCats[i].ItemName;
				listCategory.Items.Add(folderName);
				if(_listDefsImageCats[i].DefNum==_document.DocCategory){
					listCategory.SelectedIndex=i;
				}
			}
			//Bug 72 (docs/specs/api-images-forms.md): the category of the image was hidden since. It is in the list of this image only, and the image stays in it until another is chosen.
			Def defHidden=Defs.GetDef(DefCat.ImageCats,_document.DocCategory);
			if(listCategory.SelectedIndex==-1 && defHidden!=null) {
				_listDefsImageCats.Add(defHidden);
				listCategory.Items.Add(defHidden.ItemName+" "+Lang.g("Defs","(hidden)"));
				listCategory.SelectedIndex=_listDefsImageCats.Count-1;
			}
			if(listCategory.SelectedIndex==-1 && _listDefsImageCats.Count>0) {//in no category at all
				listCategory.SelectedIndex=0;
			}
			textDate.Text=_document.DateCreated.ToShortDateString();
			textTime.Text=_document.DateCreated.ToLongTimeString();
			FillComboProv();
			comboProv.SetSelectedProvNum(_document.ProvNum);
			listType.Items.Clear();
			listType.Items.AddEnums<ImageType>();
			listType.SelectedIndex=(int)_document.ImgType;
			textToothNumbers.Text=Tooth.DisplayRange(_document.ToothNumbers);
			textDescript.Text=_document.Description;
			if(ImageFiles.IsOn) {//READS-IMAGES: the file is the OpenPMS API's to give. This computer knows its name and no path.
				SetFileNameText(PathInside.IsFileName(_document.FileName) ? _document.FileName : null);
				textSize.Text=ImageFiles.GetSizeRead(_document)?.ToString("n0")??"";
				butOpen.Text=Lang.g(this,"Open File");
			}
			else if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ) {
				string patFolderName=TryGetPatientFolder();
				if(patFolderName.IsNullOrEmpty()) {
					IsDialogCancel=true;
					this.Close();
					return;
				}
				SetFileNameText(StoredFiles.TryGetPath(patFolderName,_document));
				if(File.Exists(textFileName.Text)) {
					FileInfo fileInfo=new FileInfo(textFileName.Text);
					textSize.Text=fileInfo.Length.ToString("n0");
				}
			}
			else if(CloudStorage.IsCloudStorage) {
				string patFolderName=TryGetPatientFolder();
				if(patFolderName.IsNullOrEmpty()) {
					IsDialogCancel=true;
					this.Close();
					return;
				}
				SetFileNameText(StoredFiles.TryGetPath(patFolderName,_document)?.Replace(Path.DirectorySeparatorChar,'/'));
				butOpen.Text="Open File";//Open Folder seems like a nice idea. Maybe someone could build that. But this indicates what it currently does.
			}
			else {
				labelFileName.Visible=false;
				textFileName.Visible=false;
				butOpen.Visible=false;
				textSize.Text=_document.RawBase64.Length.ToString("n0");
			}
			if(Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
				labelToothNums.Visible=false;
				textToothNumbers.Visible=false;
			}
			checkPrintHeading.Checked=_document.PrintHeading;
			FillPair();
		}

		///<summary>IMG-DISP-2 (design 4.9, 4.10): the line about the other image of the pair. On the working image "16-bit original: &lt;category&gt;,
		///&lt;date&gt;", the rendering and the adjustments; on the original "Display image in &lt;mount&gt;, &lt;slot&gt;"; then why the two differ in
		///orientation when the source rotated or mirrored. A broken link says so and opens nothing.</summary>
		private void FillPair() {
			labelPair.Visible=false;
			butPairOpen.Visible=false;
			if(ImageFiles.IsOn) {
				Task.Run(() => ReadPair(_document));
				return;
			}
			try {
				_documentPairLink=DocumentPairs.GetLink(_document);
			}
			catch(Exception ex) {
				ex.DoNothing();//no table yet (a database before the migration) or no connection: no line
				_documentPairLink=null;
			}
			ShowPair();
		}

		///<summary>READS-IMAGES: on a background thread, while the window is in use. The line comes with the answer.</summary>
		private void ReadPair(Document document) {
			try {
				DocumentPairLink documentPairLink=ImagePairReads.GetLink(document);
				Dispatcher.InvokeAsync(() => {
					_documentPairLink=documentPairLink;
					ShowPair();
				});
			}
			catch(ApiException ex) {
				Dispatcher.InvokeAsync(() => {
					labelPair.Visible=true;
					labelPair.Text=Lang.g(this,"Open PMS cannot tell now whether this image is one of a pair.")+" "+SetupListsL.GetText(ex);
				});
			}
		}

		private void ShowPair() {
			if(_documentPairLink==null) {
				return;
			}
			labelPair.Visible=true;
			if(_documentPairLink.IsBroken) {
				labelPair.Text=Lang.g(this,DocumentPairs.TEXT_BROKEN);
				return;
			}
			Document documentOther=_documentPairLink.DocumentOther;
			string text;
			if(_documentPairLink.IsOriginal) {
				text=Lang.g(this,"Display image in")+" "+GetPlaceText(documentOther,_documentPairLink.PlaceOther)+".";
			}
			else {
				text=Lang.g(this,"16-bit original")+": "+Defs.GetName(DefCat.ImageCats,documentOther.DocCategory)+", "
					+documentOther.DateCreated.ToShortDateString()+". "+Lang.g(this,DocumentPairText.DescribeRenderingPlain(_documentPairLink.Pair.Rendering))+".";
			}
			string orientation=DocumentPairText.DescribeOrientationDifference(_documentPairLink.Pair);
			labelPair.Text=text+(orientation=="" ? "" : " "+Lang.g(this,orientation));
			//For support: the rendering's code name and every adjustment the source reported, as recorded with the pair.
			labelPair.ToolTip=Lang.g(this,"Rendering")+": "+DocumentPairText.DescribeRendering(_documentPairLink.Pair)
				+(string.IsNullOrEmpty(_documentPairLink.Pair.Adjustments) ? "" : " ("+_documentPairLink.Pair.Adjustments+")");
			butPairOpen.Visible=ActionOpenDocument!=null;
		}

		///<summary>"&lt;mount&gt;, &lt;slot&gt;" for a document in a mount, else its category.</summary>
		private static string GetPlaceText(Document document,Tuple<string,int> place) {
			if(!ImageFiles.IsOn && document.MountItemNum>0) {
				place=DocumentPairs.GetMountPlace(document.MountItemNum);
			}
			if(place!=null) {
				return "\""+place.Item1+"\", "+(place.Item2>0 ? "slot "+place.Item2 : "unmounted");
			}
			return Defs.GetName(DefCat.ImageCats,document.DocCategory);
		}

		private void butPairOpen_Click(object sender,EventArgs e) {
			if(_documentPairLink==null || _documentPairLink.IsBroken || _documentPairLink.DocumentOther==null) {
				MsgBox.Show(Lang.g(this,DocumentPairs.TEXT_BROKEN));
				return;
			}
			//Checked again on use: the other image may have been deleted or moved since the window opened.
			DocumentPairLink linkNow=null;
			if(!ImageSaveL.TryRead(() => linkNow=ImageFiles.IsOn ? ImagePairReads.GetLink(_document) : DocumentPairs.GetLink(_document))) {
				return;
			}
			if(linkNow==null || linkNow.IsBroken || linkNow.DocumentOther==null) {
				MsgBox.Show(Lang.g(this,DocumentPairs.TEXT_BROKEN));
				return;
			}
			ActionOpenDocument?.Invoke(linkNow.DocumentOther);
		}

		///<summary>Returns patient folder name when the ImageStore was able to find or create a patient folder for the selected patient.  Sets patFolder to the corresponding folder name.
		///Otherwise, displays an error message to the user (with additional details regarding what went wrong) and returns empty string.</summary>
		private string TryGetPatientFolder() {
			string patFolderName;
			try {
				patFolderName=ImageStore.GetPatientFolder(_patient,ImageStore.GetPreferredAtoZpath());
			}
			catch(Exception ex) {
				FriendlyException.Show(ex.Message,ex);
				patFolderName="";
			}
			return patFolderName;
		}

		///<summary>path is null when there is nothing to open: no name, or one that is not used (StoredFiles).</summary>
		private void SetFileNameText(string path) {
			textFileName.Text=path??(string.IsNullOrEmpty(_document.FileName) ? "" : StoredFiles.TextNotUsed);
			butOpen.IsEnabled=path!=null;
		}

		private void Frm_KeyDown(object sender,KeyEventArgs e) {
			if(e.Key==Key.Enter) {
				butSave_Click(this,new EventArgs());
			}
		}

		private void butOpen_Click(object sender,EventArgs e) {
			if(ImageFiles.IsOn) {//READS-IMAGES
				ImageSaveL.OpenCopy(_document);
				return;
			}
			if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ) {
				ODFileUtils.ProcessStart("Explorer",Path.GetDirectoryName(textFileName.Text));
				return;
			}
			if(!CloudStorage.IsCloudStorage) {
				return;
			}
			//CloudStorage from here down------------------------
			string patFolderName=TryGetPatientFolder();
			if(patFolderName.IsNullOrEmpty()) {
				return;
			}
			string tempFile=PrefC.GetRandomTempFile(Path.GetExtension(_document.FileName));
			ProgressWin progressWin=new UI.ProgressWin();
			progressWin.StartingMessage="Downloading...";
			byte[] byteArray=null;
			progressWin.ActionMain=() => {
				byteArray=CloudStorage.Download(patFolderName,_document.FileName);
			};
			progressWin.ShowDialog();
			if(byteArray==null || byteArray.Length==0){
				return;
			}
			File.WriteAllBytes(tempFile,byteArray);
			ODFileUtils.ShellOpen(tempFile);
		}

		private void FillComboProv(){
			long provNum=comboProv.GetSelectedProvNum();
			List<Provider> listProviders=Providers.GetProvsForClinic(Clinics.ClinicNum);
			comboProv.Items.Clear();
			comboProv.Items.AddProvNone();
			if(PrefC.GetBool(PrefName.EasyHideDentalSchools)) {//not dental school
				comboProv.Items.AddProvsAbbr(listProviders);
			}
			else{
				comboProv.Items.AddProvsFull(listProviders);
			}
			comboProv.SetSelectedProvNum(provNum);
		}

		private void butAudit_Click(object sender,EventArgs e) {
			FrmAuditOneType frmAuditOneType=new FrmAuditOneType(AuditRecordKind.Document,0,Lang.g(this,"Audit Trail for Document"),_document.DocNum);
			frmAuditOneType.ShowDialog();
		}

		private void FrmDocInfo_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
		}

		private void butSave_Click(object sender, System.EventArgs e){
			//However it was asked for: Image Edit for the image's date, and Signed Image Edit for a signed one (24.4).
			if(!_isDocCreate && !ImageSignaturePermissions.IsAuthorizedToEdit(_documentOld)) {
				return;//The message names the permission.
			}
			if(_isOkDisabled) {
				return;
			}
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(!textDate.IsValid()) {
				MessageBox.Show(Lang.g(this,"Please fix data entry errors first."));
				return;
			}
			if(textDate.Text=="") {
				MsgBox.Show(this,"Please enter a date.");
				return;
			}
			if(textTime.Text=="") {
				MsgBox.Show(this,"Please enter a time.");
				return;
			}
			DateTime date;
			if(!DateTime.TryParse(textTime.Text,out date)) {
				MsgBox.Show(this,"Please enter a valid time.");
				return;
			}
			//We had a security bug where users could change the date to a more recent date, and then subsequently delete.
			//The code below is for that specific scenario.
			DateTime dateTimeEntered=PIn.DateT(textDate.Text+" "+textTime.Text);
			if(dateTimeEntered>_document.DateCreated) {
				//user is trying to change the date to some date after the previously linked date
				//is the new doc date allowed?
				if(!Security.IsAuthorized(EnumPermType.ImageDelete,_document.DateCreated,suppressMessage:true)) {
					//suppress the default security message above (it's too confusing for this case) and generate our own here
					MessageBox.Show(Lang.g(this,"Not allowed to future date this image from")+": "
						+"\r\n"+_document.DateCreated.ToString()+" to "+dateTimeEntered.ToString()
						+"\r\n\r\n"+Lang.g(this,"A user with the SecurityAdmin permission must grant you access for")
						+":\r\n"+GroupPermissions.GetDesc(EnumPermType.ImageDelete));
					return;
				}
			}
			try{
				_document.ToothNumbers=Tooth.ParseRange(textToothNumbers.Text);
			}
			catch(Exception ex){
				MessageBox.Show(ex.Message);
				return;
			}
			if(!IsMountItem && listCategory.SelectedIndex!=-1) {//an image in a mount is in the mount's category, and the list does not show
				_document.DocCategory=_listDefsImageCats[listCategory.SelectedIndex].DefNum;
			}
			_document.DateCreated=dateTimeEntered;	
			_document.ProvNum=comboProv.GetSelectedProvNum();
			_document.Description=textDescript.Text;			
			_document.ImgType=listType.GetSelected<ImageType>();
			if(checkPrintHeading.Checked==true) {
				_document.PrintHeading=true;
			}
			else {
				_document.PrintHeading=false;
			}
			if(OpenPmsDentalBusiness.Api.ImagesArea.ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: with its line in the security log
				EnumImageSaved imageSaved=ImageSaveL.Save(() => OpenPmsDentalBusiness.Api.ImagesArea.DocumentSaves.Change(_document,_documentOld,
					OpenPmsDentalBusiness.Api.ImagesArea.DocumentGesture.ItemInfo));
				if(imageSaved!=EnumImageSaved.Saved) {
					OpenPmsDentalBusiness.Api.ImagesArea.DocumentSaves.PutBack(_document,_documentOld);//what was typed stays in the window
				}
				if(imageSaved==EnumImageSaved.Refused) {
					return;
				}
			}
			else if(Documents.Update(_document,_documentOld)) {
				ImageStore.LogDocument(Lang.g(this,"Document Edited")+": ",EnumPermType.ImageEdit,_document,_documentOld.DateTStamp);
				ImageSignaturePermissions.LogSignedImageEdited(_documentOld,Lang.g(this,"Item Info"));
			}
			IsDialogOK=true;
		}

	}
}