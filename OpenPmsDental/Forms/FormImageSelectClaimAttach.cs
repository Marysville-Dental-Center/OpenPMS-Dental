using System;
using System.Diagnostics;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using CodeBase;

namespace OpenPmsDental{
	/// <summary>Only used from Claim Edit to "attach" an image. These are not the kind that get sent with claims.
	/// FB-4c (docs/specs/fb4-revisions.md, section 4): Attach Images. The patient's pictures as thumbnails under their folders, each on its own (also
	/// one in a mount), newest first, dated, with their tooth numbers; several may be attached at once; a preview of the one selected.</summary>
	public partial class FormImageSelectClaimAttach:FormODBase {
		public long PatNum;
		private Patient _patient;
		///<summary>The last attachment made (SaveAttachment), added to ListAttached.</summary>
		private ClaimAttach ClaimAttachNew;
		///<summary>CLAIM-ENCLOSURES-2: the type of the image ClaimAttachNew was made from (ClaimAttachKinds.GetKindOfDocument), which Edit Claim
		///records for the attachment's file.</summary>
		private ImageType ImgTypeAttached=ImageType.Document;
		///<summary>If DialogResult==OK, the new attachments in the order chosen, each with the filename its file was saved under (in the
		///EmailAttachments folder) and the type of the image it was made from. ClaimNum is not set.</summary>
		public List<AttachedPicture> ListAttached=new List<AttachedPicture>();
		///<summary>The patient's images folder, "" when the images are kept in the database.</summary>
		private string _patFolder="";
		///<summary>Stops the thumbnails and the preview loading when the window closes.</summary>
		private CancellationTokenSource _cancellationTokenSource=new CancellationTokenSource();
		///<summary>Counts the previews asked for; only the newest one is shown.</summary>
		private int _countPreviews;
		///<summary>Set to true to allow TXT files.</summary>
		public bool CanAttachTxt=false;
		///<summary>Set to true to allow DOC/DOCX files.</summary>
		public bool CanAttachDoc=false;
		/// <summary>Set to true to allow PDF files.</summary>
		public bool CanAttachPdf=false;
		private static readonly string _snipSketchURI="ms-screensketch";
		///<summary> Keeps track of how long we've been trying to kill all running Snip Tool processes </summary>
		private Stopwatch _stopwatchKillSnipToolProcesses=new Stopwatch();
		private string _titleOriginal;

		///<summary></summary>
		public FormImageSelectClaimAttach()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormImageSelect_Load(object sender,EventArgs e) {
			_patient=Patients.GetPat(PatNum);
			thumbnailPicker.FuncScale=x => LayoutManager.Scale(x);
			thumbnailPicker.FuncScaleF=x => LayoutManager.ScaleF(x);
			thumbnailPicker.TextEmpty=Lan.g(this,"This patient has no pictures in the folders chosen for claims (Setup, Definitions, Image Categories).");
			pictureBoxPreview.BackColor=UiTheme.SurfaceSubtle;
			if(PrefC.AtoZfolderUsed!=DataStorageType.InDatabase) {
				try {
					_patFolder=ImageStore.GetPatientFolder(_patient,ImageStore.GetPreferredAtoZpath());
				}
				catch(Exception ex) when(ex is ApplicationException || ex is IOException || ex is UnauthorizedAccessException) {
					Logger.WriteLine("FB-4c: the images folder of patient "+PatNum+" was not found: "+ex.GetType().Name,"ClaimAttach");
				}
			}
			FillPictures();
		}

		///<summary>The pictures under their folders (ClaimAttachPictures), their thumbnails loaded in the background.</summary>
		private void FillPictures() {
			List<Document> listDocuments=Documents.GetAllWithPat(PatNum).ToList();
			//The mount positions of pictures in mounts, for their tooth numbers: the patient's mounts' items (read only when a picture is in one).
			Dictionary<long,MountItem> dictMountItems=new Dictionary<long,MountItem>();
			if(listDocuments.Any(x => x.MountItemNum>0)) {
				foreach(Mount mount in Mounts.GetPatientData(PatNum)) {
					foreach(MountItem mountItem in MountItems.GetItemsForMount(mount.MountNum)) {
						dictMountItems[mountItem.MountItemNum]=mountItem;
					}
				}
			}
			List<ClaimAttachPictureGroup> listGroups=ClaimAttachPictures.Build(listDocuments,Defs.GetDefsForCategory(DefCat.ImageCats),
				ClaimAttachImageCats.GetDefNums(),dictMountItems,IsAttachable,x => x.ToShortDateString(),x => Tooth.DisplayRange(x),Lan.g(this,"Other"));
			List<UI.ThumbnailPicker.Group> listPickerGroups=new List<UI.ThumbnailPicker.Group>();
			foreach(ClaimAttachPictureGroup claimAttachPictureGroup in listGroups) {
				UI.ThumbnailPicker.Group group=new UI.ThumbnailPicker.Group();
				group.Title=claimAttachPictureGroup.FolderName;
				foreach(ClaimAttachPicture claimAttachPicture in claimAttachPictureGroup.ListPictures) {
					UI.ThumbnailPicker.Tile tile=new UI.ThumbnailPicker.Tile();
					tile.Tag=claimAttachPicture.Document;
					tile.Line1=claimAttachPicture.DateText;
					tile.Line2=claimAttachPicture.TeethText;
					group.ListTiles.Add(tile);
				}
				listPickerGroups.Add(group);
			}
			thumbnailPicker.SetGroups(listPickerGroups);
			_=LoadThumbnailsAsync(thumbnailPicker.ListTiles.ToList(),thumbnailPicker.SizePicture);//its own catch
		}

		///<summary>Whether this window may attach the file: an image (also DICOM), or a text, Word or PDF file where Edit Claim allows them.</summary>
		private bool IsAttachable(string fileName) {
			if(ImageHelper.HasImageExtension(fileName) || ClaimAttachDicom.IsDicomFileName(fileName)) {
				return true;
			}
			string extension=Path.GetExtension(fileName).ToLowerInvariant();
			return (CanAttachTxt && extension==".txt") || (CanAttachDoc && (extension==".doc" || extension==".docx")) || (CanAttachPdf && extension==".pdf");
		}

		///<summary>Each tile's thumbnail (Documents.GetThumbnail, made once and kept in the patient's Thumbnails folder), fitted into a square, made
		///off the UI thread and handed to the picker on it.</summary>
		private async System.Threading.Tasks.Task LoadThumbnailsAsync(List<UI.ThumbnailPicker.Tile> listTiles,int sizePicture) {
			try {
				CancellationToken cancellationToken=_cancellationTokenSource.Token;
				string patFolder=_patFolder;
				Color colorBack=UiTheme.SurfaceSubtle;
				foreach(UI.ThumbnailPicker.Tile tile in listTiles) {
					if(cancellationToken.IsCancellationRequested) {
						return;
					}
					Document document=(Document)tile.Tag;
					Bitmap bitmapFitted=await System.Threading.Tasks.Task.Run(() => MakeThumbnail(document,patFolder,sizePicture,colorBack),cancellationToken);
					if(cancellationToken.IsCancellationRequested || IsDisposed) {
						bitmapFitted?.Dispose();
						return;
					}
					thumbnailPicker.SetBitmap(tile,bitmapFitted,bitmapFitted==null ? Lan.g(this,"No picture") : "");
				}
			}
			catch(OperationCanceledException) {
				//the window closed
			}
			catch(ObjectDisposedException ex) {
				Logger.WriteLine("FB-4c: thumbnails of patient "+PatNum+" stopped, the window closed: "+ex.GetType().Name,"ClaimAttach");
			}
		}

		///<summary>The document's thumbnail fitted into a square of sizePicture (its proportions kept, the rest in colorBack); null when none. Also
		///Attachments for the Claim's (CH-AUTO-3).</summary>
		internal static Bitmap MakeThumbnail(Document document,string patFolder,int sizePicture,Color colorBack) {
			if(patFolder=="") {
				return null;
			}
			Bitmap bitmapThumb;
			try {
				bitmapThumb=Documents.GetThumbnail(document,patFolder);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException
				|| ex is System.Runtime.InteropServices.ExternalException || ex is OutOfMemoryException || ex is ODException)
			{
				Logger.WriteLine("FB-4c: no thumbnail for document "+document.DocNum+": "+ex.GetType().Name,"ClaimAttach");
				return null;
			}
			if(bitmapThumb==null) {
				return null;
			}
			using(bitmapThumb) {
				return FitInSquare(bitmapThumb,sizePicture,colorBack);
			}
		}

		///<summary>The picture scaled to fit a square of size, centred, its proportions kept.</summary>
		private static Bitmap FitInSquare(Image image,int size,Color colorBack) {
			Bitmap bitmap=new Bitmap(size,size);
			using Graphics g=Graphics.FromImage(bitmap);
			using SolidBrush solidBrush=new SolidBrush(colorBack);
			g.FillRectangle(solidBrush,0,0,size,size);
			if(image.Width>0 && image.Height>0) {
				float scale=Math.Min((float)size/image.Width,(float)size/image.Height);
				int width=Math.Max(1,(int)(image.Width*scale));
				int height=Math.Max(1,(int)(image.Height*scale));
				g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
				g.DrawImage(image,new Rectangle((size-width)/2,(size-height)/2,width,height));
			}
			return bitmap;
		}

		private void thumbnailPicker_SelectionChanged(object sender,EventArgs e) {
			UI.ThumbnailPicker.Tile tile=thumbnailPicker.GetTileCurrent();
			_=ShowPreviewAsync(tile?.Tag as Document);//its own catch
		}

		private void thumbnailPicker_TilesActivated(object sender,EventArgs e) {
			AttachSelected();
		}

		///<summary>The selected picture as the claim would get it (ClaimAttachImage: with its crop, rotation, flip and brightness; a DICOM file as its
		///8-bit copy), read off the UI thread; only the newest one asked for is shown.</summary>
		private async System.Threading.Tasks.Task ShowPreviewAsync(Document document) {
			int countPreview=++_countPreviews;
			SetPreview(null);
			if(document==null || _patFolder=="") {
				return;
			}
			try {
				string patFolder=_patFolder;
				CancellationToken cancellationToken=_cancellationTokenSource.Token;
				Bitmap bitmap=await System.Threading.Tasks.Task.Run(() => MakePreview(document,patFolder),cancellationToken);
				if(countPreview!=_countPreviews || IsDisposed || cancellationToken.IsCancellationRequested) {
					bitmap?.Dispose();
					return;
				}
				SetPreview(bitmap);
			}
			catch(OperationCanceledException) {
				//the window closed
			}
			catch(ObjectDisposedException ex) {
				Logger.WriteLine("FB-4c: no preview for document "+document.DocNum+", the window closed: "+ex.GetType().Name,"ClaimAttach");
			}
		}

		private void SetPreview(Bitmap bitmap) {
			Image imageOld=pictureBoxPreview.Image;
			pictureBoxPreview.Image=bitmap;
			imageOld?.Dispose();
		}

		///<summary>The picture's bytes as attached (local images folder or cloud storage), as a bitmap; null when it cannot be read or is not a picture.</summary>
		private static Bitmap MakePreview(Document document,string patFolder) {
			try {
				byte[] arrayBytes;
				if(ClaimAttachDicom.IsDicomFileName(document.FileName)) {
					arrayBytes=ClaimAttachDicom.BuildClaimAttachFile(document,patFolder)?.FileBytes;
				}
				else {
					if(!ImageHelper.HasImageExtension(document.FileName)) {
						return null;
					}
					byte[] arrayBytesFile=CloudStorage.IsCloudStorage ? CloudStorage.Download(patFolder,document.FileName)
						: File.ReadAllBytes(ODFileUtils.CombinePaths(patFolder,document.FileName));
					arrayBytes=arrayBytesFile==null ? null : ClaimAttachImage.BuildFileBytes(document,arrayBytesFile);
				}
				if(arrayBytes==null || arrayBytes.Length==0) {
					return null;
				}
				using MemoryStream memoryStream=new MemoryStream(arrayBytes);
				using Image image=Image.FromStream(memoryStream);
				return new Bitmap(image);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException
				|| ex is System.Runtime.InteropServices.ExternalException || ex is OutOfMemoryException || ex is ODException || ex is InvalidOperationException)
			{
				Logger.WriteLine("FB-4c: no preview for document "+document.DocNum+": "+ex.GetType().Name,"ClaimAttach");
				return null;
			}
		}

		///<summary>Attaches the selected pictures in the order shown; closes with OK when at least one was attached. One that cannot be attached shows
		///its message (SaveAttachment) and the rest are still attached.</summary>
		private void AttachSelected() {
			List<Document> listDocuments=thumbnailPicker.GetSelected().Select(x => (Document)x.Tag).ToList();
			if(listDocuments.Count==0) {
				MsgBox.Show(this,"Please select an image first.");
				return;
			}
			foreach(Document document in listDocuments) {
				SaveAttachment(document);
			}
			if(ListAttached.Count>0) {
				DialogResult=DialogResult.OK;
			}
		}

		private void FormImageSelectClaimAttach_FormClosing(object sender,FormClosingEventArgs e) {
			_cancellationTokenSource.Cancel();
			SetPreview(null);
		}

		///<summary>Returns an image from the clipboard. If no image is found or there was an error, then returns with a popup message.</summary>
		private Bitmap GetImageFromClipboard(bool isSilent=false, bool doShowProgressBar=true) {
			Bitmap bitmapClipboard=ODClipboard.GetImage(doShowProgressBar:doShowProgressBar);
			if(bitmapClipboard!=null || isSilent) {
				return bitmapClipboard;
			}
			string[] stringArrayFiles;
			try {
				stringArrayFiles=ODClipboard.GetFileDropList();
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
				return null;
			}
			if(stringArrayFiles==null) {
				MsgBox.Show(this,"Could not find a valid image or image file on the clipboard.");
				return null;
			}
			if(stringArrayFiles.Length>1) {//Show error if multiple images are in the list
				MsgBox.Show(this,"Can only paste one image from a file at a time");
				return null;
			}
			string fileName=stringArrayFiles.First();
			if(!File.Exists(fileName)) {
				MsgBox.Show(this,"The file on the clipboard could not be located. It may have been moved, deleted or renamed.");
				return null;
			}
			if(ClaimAttachDicom.IsDicomFileName(fileName)) {//CLAIM-DCM: a DICOM file is pasted as its 8-bit copy; null (after a message) if unreadable.
				return ClaimAttachDicomL.GetBitmapForFile(this,_patient,fileName);
			}
			try {
				bitmapClipboard?.Dispose();
				bitmapClipboard=new Bitmap(fileName);//Create a bitmap of the original file to avoid the transparency bug with the image class
			}
			catch(ArgumentException) {//Catch the "Parameter is not valid" error
				MsgBox.Show(this,"Invalid file type when copying image from location. Valid file types include BMP, GIF, JPEG, PNG, and TIFF.");
				return null;
			}
			return bitmapClipboard;
		}

		///<summary>Imports a document from the passed in path then calls SaveAttachment.</summary>
		private void ImportDocument(string path) {
			long defNumCategory=Defs.GetImageCat(ImageCategorySpecial.C);
				if(defNumCategory==0) {
					MsgBox.Show(this,"In Setup, Definitions, Image Categories, a category needs to be set for Claim Attachments.");
					return;
				}
				Document document;
				try {
					document=ImageStore.Import(path,defNumCategory,_patient);
				}
				catch(Exception ex) {
					MessageBox.Show(ex.Message);
					return;
				}
				SaveAttachment(document);
				if(ListAttached.Count>0) {
					DialogResult=DialogResult.OK;
				}
		}

		///<summary>Imports the passed in Bitmap, disposes the Bitmap, then calls SaveAttachment for the imported image.</summary>
		private void ImportImage(Bitmap bitmap) {
			long defNumCategory=Defs.GetImageCat(ImageCategorySpecial.C);
			if(defNumCategory==0) {
				MsgBox.Show(this,"In Setup, Definitions, Image Categories, a category needs to be set for Claim Attachments.");
				return;
			}
			Document document;
			try {
				document=ImageStore.Import(bitmap,defNumCategory,ImageType.Attachment,_patient);
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
				return;
			}
			bitmap.Dispose();
			SaveAttachment(document);
			if(ListAttached.Count>0) {
				DialogResult=DialogResult.OK;
			}
		}

		///<summary>Sets ClaimAttachNew to the passed in document and adds it to ListAttached (FB-4c: the caller closes the window). Will show a popup
		///message and return if there are any errors with trying to save the passed in document.</summary>
		private void SaveAttachment(Document document){
			ImgTypeAttached=ClaimAttachKinds.GetKindOfDocument(document.ImgType,document.FileName);//CLAIM-ENCLOSURES-2
			if(PrefC.AtoZfolderUsed==DataStorageType.InDatabase) {
				MsgBox.Show(this,"Error. Not using AtoZ images folder.");
				return;
			}
			string patientfolder=ImageStore.GetPatientFolder(_patient,ImageStore.GetPreferredAtoZpath());
			if(ClaimAttachDicom.IsDicomFileName(document.FileName)) {//CLAIM-DCM: an 8-bit JPEG copy is attached, never the DICOM file.
				SaveAttachmentDicom(document,patientfolder);
				return;
			}
			if(!ImageHelper.HasImageExtension(document.FileName)){
				if(CanAttachTxt && Path.GetExtension(document.FileName).ToLower()==".txt") {
				}
				else if(CanAttachDoc && Path.GetExtension(document.FileName).ToLower().In(".doc",".docx")) {
				}
				else if(CanAttachPdf && Path.GetExtension(document.FileName).ToLower()==".pdf") {
				}
				else {
					List<string> listAllowedFormats=new List<string>() { "images" };
					if(CanAttachTxt) {
						listAllowedFormats.Add("text (TXT)");
					}
					if(CanAttachDoc) {
						listAllowedFormats.Add("Microsoft Word (doc/docx)");
					}
					if(CanAttachPdf) {
						listAllowedFormats.Add("PDF");
					}
					MsgBox.Show(this,"Invalid file. Only "+string.Join(", ",listAllowedFormats)+" may be attached, no other file formats.");
					return;
				}
			}
			//CLAIM-DCM 1 (owner question, fixed on 2026-11-07): the file is read, an image with a crop, rotation, flip or brightness and contrast
			//window gets them applied (ClaimAttachImage), and the result is always written where the attachment points, in the local images folder or
			//in cloud storage alike. Before, an edited image in a local folder got an attachment row but no file, and cloud storage got the file unedited.
			string oldPath=ODFileUtils.CombinePaths(patientfolder,document.FileName);
			byte[] arrayBytesFile=null;
			if(CloudStorage.IsCloudStorage) {
				oldPath=oldPath.Replace("\\","/");
				UI.ProgressWin progressWinDownload=new UI.ProgressWin();
				progressWinDownload.StartingMessage="Downloading...";
				progressWinDownload.ActionMain=() => arrayBytesFile=CloudStorage.Download(patientfolder,document.FileName);
				progressWinDownload.ShowDialog();
				if(progressWinDownload.IsCancelled) {
					return;
				}
			}
			else {
				if(!File.Exists(oldPath)) {
					MsgBox.Show(this,"File not found: "+oldPath);
					return;
				}
				try {
					arrayBytesFile=File.ReadAllBytes(oldPath);
				}
				catch(Exception ex) {
					MessageBox.Show(ex.Message);
					return;
				}
			}
			if(arrayBytesFile==null || arrayBytesFile.Length==0) {
				MsgBox.Show(this,"File not found: "+oldPath);
				return;
			}
			byte[] arrayBytesAttach;
			try {
				arrayBytesAttach=ClaimAttachImage.BuildFileBytes(document,arrayBytesFile);
			}
			catch(Exception ex) {
				MessageBox.Show(this,Lan.g(this,"The image could not be prepared for the claim, so it was not attached.")+"\r\n"+ex.Message);
				return;
			}
			Random random=new Random();
			string newName=DateTime.Now.ToString("yyyyMMdd")+"_"+DateTime.Now.TimeOfDay.Ticks.ToString()+random.Next(1000).ToString()
				+ClaimAttachImage.GetAttachExtension(document);
			string attachPath=EmailAttaches.GetAttachPath();
			if(CloudStorage.IsCloudStorage) {
				UI.ProgressWin progressWinUpload=new UI.ProgressWin();
				progressWinUpload.StartingMessage="Uploading Image for Claim Attach...";
				progressWinUpload.ActionMain=() => CloudStorage.Upload(attachPath,newName,arrayBytesAttach);
				try {
					progressWinUpload.ShowDialog();
				}
				catch(Exception ex) {
					MessageBox.Show(this,ex.Message);
					return;
				}
				if(progressWinUpload.IsCancelled) {
					return;
				}
			}
			else {
				try {
					File.WriteAllBytes(ODFileUtils.CombinePaths(attachPath,newName),arrayBytesAttach);
				}
				catch(Exception ex) {
					MessageBox.Show(ex.Message);
					return;
				}
			}
			ClaimAttachNew=new ClaimAttach();
			ClaimAttachNew.DisplayedFileName=document.FileName;
			ClaimAttachNew.ActualFileName=newName;
			ListAttached.Add(new AttachedPicture { ClaimAttach=ClaimAttachNew,ImgType=ImgTypeAttached });
		}

		///<summary>CLAIM-DCM: attaches a DICOM document as an 8-bit JPEG copy (ClaimAttachDicom.BuildClaimAttachFile: the stored window, crop,
		///rotation and flip, read through the Imaging module's DICOM path). The copy goes into the EmailAttachments folder under a new .jpg name;
		///the DICOM file and its document are not changed. A file that cannot be read shows a message and nothing is attached.</summary>
		private void SaveAttachmentDicom(Document document,string patientFolder) {
			ClaimAttachDicomFile claimAttachDicomFile=null;
			try {
				if(CloudStorage.IsCloudStorage) {
					UI.ProgressWin progressWinDownload=new UI.ProgressWin();
					progressWinDownload.StartingMessage="Downloading...";
					progressWinDownload.ActionMain=() => claimAttachDicomFile=ClaimAttachDicom.BuildClaimAttachFile(document,patientFolder);
					progressWinDownload.ShowDialog();
					if(progressWinDownload.IsCancelled) {
						return;
					}
				}
				else {
					claimAttachDicomFile=ClaimAttachDicom.BuildClaimAttachFile(document,patientFolder);
				}
			}
			catch(ODException ex) {
				MessageBox.Show(this,ex.Message);
				return;
			}
			catch(Exception ex) {
				MessageBox.Show(this,ClaimAttachDicom.GetUnreadableMessage(document.FileName)+"\r\n"+ex.Message);
				return;
			}
			if(claimAttachDicomFile==null) {
				return;
			}
			Random random=new Random();
			string newName=DateTime.Now.ToString("yyyyMMdd")+"_"+DateTime.Now.TimeOfDay.Ticks.ToString()+random.Next(1000).ToString()
				+ClaimAttachDicom.JpegExtension;
			string attachPath=EmailAttaches.GetAttachPath();
			if(CloudStorage.IsCloudStorage) {
				UI.ProgressWin progressWin=new UI.ProgressWin();
				progressWin.StartingMessage="Uploading Image for Claim Attach...";
				progressWin.ActionMain=() => CloudStorage.Upload(attachPath,newName,claimAttachDicomFile.FileBytes);
				try {
					progressWin.ShowDialog();
				}
				catch(Exception ex) {
					MessageBox.Show(this,ex.Message);
					return;
				}
				if(progressWin.IsCancelled) {
					return;
				}
			}
			else {
				try {
					File.WriteAllBytes(ODFileUtils.CombinePaths(attachPath,newName),claimAttachDicomFile.FileBytes);
				}
				catch(Exception ex) {
					MessageBox.Show(this,ex.Message);
					return;
				}
			}
			ClaimAttachNew=new ClaimAttach();
			ClaimAttachNew.DisplayedFileName=claimAttachDicomFile.DisplayedFileName;
			ClaimAttachNew.ActualFileName=newName;
			ListAttached.Add(new AttachedPicture { ClaimAttach=ClaimAttachNew,ImgType=ImgTypeAttached });
		}

		#region Snipping tool
		private void EndSnipping() {
			timerMonitorClipboard.Stop();
			//Show the window in case it was minimized
			WindowState=FormWindowState.Normal;
			//Remove the "waiting for snip" text from the title
			Text=_titleOriginal;
			butSnipTool.Enabled=true;
			butImport.Enabled=true;
			butPasteImage.Enabled=true;
    }

		private void timerMonitorClipboard_Tick(object sender,EventArgs e) {
			timerMonitorClipboard.Stop();
			bool hasRunningProcess;
		List<Process> listProcesses=GetProcessesSnipTool();
			hasRunningProcess=listProcesses.Count>0;
			if(!hasRunningProcess) {
				WindowState=FormWindowState.Normal;
				BringToFront();
				MsgBox.Show(this,"The snipping tool was closed while waiting for a snip. Stopping snip.");
				EndSnipping();
				return;
			}
			Bitmap bitmapClipboard=GetImageFromClipboard(isSilent:true,doShowProgressBar:false);
			if(bitmapClipboard==null) {
			timerMonitorClipboard.Start();
				return;
			}
			EndSnipping();
			BringToFront();
			//Start trying to kill Snip & Sketch and Snipping Tool
			_stopwatchKillSnipToolProcesses.Restart();
			timerKillSnipToolProcesses.Start();
			ImportImage(bitmapClipboard);
		}

		///<summary>100ms. Monitor the list of running processes for Snip & Sketch and Snipping Tool, for a short duration,
		///and kill any matching processes.  Doesn't stop trying until the duration is over. </summary>
		private void timerKillSnipToolProcesses_Tick(object sender,EventArgs e) {
			List<Process> listProcesses=GetProcessesSnipTool();
			KillProcesses(listProcesses);
			if(_stopwatchKillSnipToolProcesses.Elapsed>TimeSpan.FromSeconds(3)) {
				timerKillSnipToolProcesses.Stop();
				_stopwatchKillSnipToolProcesses.Reset();
			}
		}

		///<summary> Kill all passed-in processes, ignoring any failures, and return True if any were killed. </summary>
		private bool KillProcesses(List<Process> listProcessesToKills) {
			int countProcesseskilled=0;
			for(int i=listProcessesToKills.Count-1;i>=0;i--) {//backward
				try {
					listProcessesToKills[i].Kill();
				}
				catch { }
				countProcesseskilled+=1;
			}
			return countProcesseskilled>0;
		}

		/// <summary> Return any running Snipping Tool or Snip & Sketch processes </summary>
		private List<Process> GetProcessesSnipTool() {
			string snippingToolProcess="SnippingTool";
			string snipAndSketchProcess="ScreenSketch";
			Process[] processesArrayRunnings=Process.GetProcesses();
			List<Process> listProcesses=new List<Process>();
			for(int i=0;i<processesArrayRunnings.Length;i++) {
				//Skip any processes that aren't Snipping Tool or Snip & Sketch
				if(processesArrayRunnings[i].ProcessName!=snippingToolProcess && processesArrayRunnings[i].ProcessName!=snipAndSketchProcess) {
					continue;
				}
				listProcesses.Add(processesArrayRunnings[i]);
			}
			return listProcesses;
		}

		///<summary>Returns false if a protocol handler for ms-screensketch does not exist, meaning Snip & Sketch is not installed.</summary>
		public static bool DoesSnipAndSketchExist() {
			try {
				using Microsoft.Win32.RegistryKey registryKeyScreenSketchProtocol=Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(_snipSketchURI);
				return registryKeyScreenSketchProtocol!=null;
			}
			catch {
				return false;
			}
		}

		///<summary>Returns true if the Snipping Tool exe can be located.  False otherwise.</summary>
		public static bool DoesSnippingToolExist() {
			//The path the start below uses: Sysnative in a 32-bit process on 64-bit Windows, System32 otherwise (ODSystemFolders).
			return System.IO.File.Exists(GetSnippingToolPath());
		}

		///<summary>SnippingTool.exe in the folder of the 64-bit Windows tools as this process must name it: Sysnative for a 32-bit process on
		///64-bit Windows (WOW64 would redirect System32 to SysWOW64, which has no Snipping Tool), System32 for a 64-bit process or on 32-bit
		///Windows (Sysnative exists only for a 32-bit process).</summary>
		public static string GetSnippingToolPath() {
			return System.IO.Path.Combine(ODSystemFolders.GetNativeSystemFolder(),"SnippingTool.exe");
		}

		///<summary>Attempts to start Snip & Sketch, then Snipping Tool if that fails. Returns true if either started, false if neither did.</summary>
		public static bool StartSnipAndSketchOrSnippingTool() {
			//Determine if the screensketch protocol is in the registry; if not, we assume Snip & Sketch is not installed.
			if(DoesSnipAndSketchExist()) {
				Process processSnipAndSketch=new Process();
				processSnipAndSketch.StartInfo.UseShellExecute=true;
				processSnipAndSketch.StartInfo.FileName=$"{_snipSketchURI}:";
				try {
					processSnipAndSketch.Start();
					return true;
				}
				catch {

				}
			}
			//Couldn't start Snip & Sketch, so try Snipping Tool next
			if(DoesSnippingToolExist()) {
				Process processSnippingTool=new Process();
				processSnippingTool.StartInfo.UseShellExecute=true;//Through the shell, the .NET Framework default (the .NET default is false).
				processSnippingTool.StartInfo.FileName=GetSnippingToolPath();
				try {
					processSnippingTool.Start();
				}
				catch {
					//Couldn't start either tool
					return false;
				}
				return true;
			}
			return false;
		}

		///<summary>Mimics FormClaimAttachmentDXC.StartSnipping()</summary>
		private void StartSnipping() {
			if(!ODClipboard.Clear()) {
				MsgBox.Show(this,"Couldn't access clipboard, try again.");
				return;
			}
			//If we're in the middle of trying to kill Snip Tool processes, stop for now.
			timerKillSnipToolProcesses.Stop();
			_stopwatchKillSnipToolProcesses.Reset();
			List<Process> listProcesses=GetProcessesSnipTool();
			if(KillProcesses(listProcesses)) {
				//Wait a short time before launching, since otherwise the Win32Exception "The remote procedure call failed and did not execute" can happen
				Thread.Sleep(100);
			}
			if(!StartSnipAndSketchOrSnippingTool()) {
				MsgBox.Show(this,"Neither the Snip & Sketch tool nor the Snipping Tool could be launched.  Copy an image to the clipboard, then use the Paste Image button to add it as an attachment.  If you are on a Remote Desktop connection, launch your local system's Snip & Sketch or Snipping Tool, and make snips using either of those, which will be automatically copied to the clipboard.  If neither tool is available on your system, use the Print Screen keyboard key, or other screenshot software, to copy screenshots to the clipboard.");
				return;
			}
			_titleOriginal=Text;
			Text=_titleOriginal+$" ({Lan.g(this,"Waiting For Snip")}...)";
			butSnipTool.Enabled=false;
			butImport.Enabled=false;
			butPasteImage.Enabled=false;
			//Wait half a second before minimizing, otherwise Snip & Sketch can end up behind Open Dental
			Thread.Sleep(500);
			WindowState=FormWindowState.Minimized;
			//begin monitoring the clipboard for results
			timerMonitorClipboard.Start();
		}
		#endregion

		private void butImport_Click(object sender,EventArgs e) {
			string importFilePath;
			using OpenFileDialog openFileDialog=new OpenFileDialog();
			openFileDialog.Multiselect=false;
			if(openFileDialog.ShowDialog()!=DialogResult.OK) {
				return;
			}
			importFilePath=openFileDialog.FileName;
			string selectedFilePath=importFilePath;
			if(ClaimAttachDicom.IsDicomFileName(selectedFilePath)) {
				//CLAIM-DCM: imported into the patient's images as the DICOM it is, then attached as an 8-bit copy (SaveAttachmentDicom). A file
				//that cannot be read is neither imported nor attached.
				if(ClaimAttachDicomL.CanReadFile(this,selectedFilePath)) {
					ImportDocument(selectedFilePath);
				}
				return;
			}
			//Only Image.FromFile's OutOfMemoryException or ExternalException means "not an image": the same exceptions from ImportDocument keep the
			//generic message below (S3a-2f).
			bool isReadingImage=true;
			try {
				Bitmap bitmap=(Bitmap)Image.FromFile(selectedFilePath);
				bitmap.Dispose();
				isReadingImage=false;
				ImportDocument(selectedFilePath);
			}
			catch(FileNotFoundException ex) {
				FriendlyException.Show(Lan.g(this,"The selected file at")+": "+selectedFilePath+" "+Lan.g(this,"could not be found"),ex);
			}
			catch(Exception ex) when(isReadingImage && (ex is OutOfMemoryException || ex is System.Runtime.InteropServices.ExternalException)) {
				//GDI+ reports this as OutOfMemoryException on .NET Framework and as ExternalException on .NET 10.
				//Image.FromFile() will throw an OOM exception when the image format is invalid or not supported.
				//See MSDN if you have trust issues:  https://msdn.microsoft.com/en-us/library/stf701f5(v=vs.110).aspx
				string extension=Path.GetExtension(selectedFilePath);
				if(CanAttachTxt && extension.ToLower()==".txt") {
				}
				else if(CanAttachDoc && extension.ToLower().In(".doc",".docx")) {
				}
				else if(CanAttachPdf && extension.ToLower()==".pdf") {
				}
				else {
					MsgBox.Show(Lan.g(this,"The file does not have a valid format. Please try again or call support."));
					return;
				}
				ImportDocument(selectedFilePath);
			}
			catch(Exception ex) {
				FriendlyException.Show(Lan.g(this,"An error occurred. Please try again or call support.")+"\r\n"+ex.Message,ex);
			}
		}

		private void butPasteImage_Click(object sender,EventArgs e) {
			Bitmap bitmapPasted=GetImageFromClipboard();
			if(bitmapPasted!=null) {
				ImportImage(bitmapPasted);
			}
		}

		private void butSnipTool_Click(object sender,EventArgs e) {
			StartSnipping();
		}

		private void butOK_Click(object sender,System.EventArgs e) {
			AttachSelected();
		}

		///<summary>FB-4c: one attachment made: the claim's row (ClaimNum not set) and the type of the image it was made from.</summary>
		public class AttachedPicture {
			public ClaimAttach ClaimAttach;
			public ImageType ImgType;
		}
	}
}