// READS-IMAGES (docs/port-notes/READS-IMAGES.md, part 4; docs/specs/api-reads.md, section 15): the image or mount of one display, read through the OpenPMS API: one question for everything beside the picture
// itself (ImageViewData), asked for in the background (ApiScreen), and the files behind it. ControlImages says what a display shows and fills it once the answer is there; what changes later, here or on
// another computer, is taken over in place, with the zoom and the selected slot as they are.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public partial class ControlImageDisplay {
		///<summary>Null until something is asked for, and for good while images are read from the database.</summary>
		private ApiScreen<ImageViewQuestion,ImageViewData>? _apiScreenView;
		private ScreenLoadNotice? _screenLoadNotice;
		private ScreenNoticePanel? _screenNoticePanel;
		///<summary>The answer that what is shown was made from; null while nothing of the question is shown.</summary>
		private ImageViewData? _imageViewDataShown;
		///<summary>A later answer that waits until nobody is in the middle of something.</summary>
		private ImageViewData? _imageViewDataWaiting;
		private System.Windows.Forms.Timer? _timerView;
		///<summary>Why nothing of it will be shown any more; "" while it is there.</summary>
		private string _textGone="";
		private const int _msViewAgain=300;

		///<summary>Another computer deleted it, or it is not for this user: what to say. Nothing of it is shown any more.</summary>
		public event EventHandler<string>? EventViewGone;
		///<summary>What is shown was changed by a later answer: its title, note and signature may be others.</summary>
		public event EventHandler? EventViewTaken;
		///<summary>Set by the module: something else works on what is shown (the Enhance window), so nothing is changed under it.</summary>
		public Func<bool>? FuncIsHeld;
		///<summary>Set by the module: around what is saved from here, the screens that come with the save.</summary>
		public Func<IDisposable>? FuncSavesOfShown;

		public static bool IsReadThroughApi => ImageFiles.IsOn;

		private static bool IsCloud => !IsReadThroughApi && CloudStorage.IsCloudStorage;

		///<summary>The answer for what this display was told to show; null before it is there.</summary>
		public ImageViewData? ViewShown => _apiScreenView?.Shown;

		public IApiSavedScreen? ViewSaved => _apiScreenView?.Saved;

		private IDisposable? SavesOfShown() {
			return FuncSavesOfShown?.Invoke();
		}

		#region Asking
		///<summary>Shows this image or mount once its answer is here; until then nothing of it, with a word when it takes longer. For the one that is shown it costs no call unless something changed.</summary>
		///<param name="defNumCategory">The category that the module's list has it in: what is pasted before the answer is here goes there too. 0 when it is not in the list.</param>
		public void AskView(NodeTypeAndKey nodeTypeAndKey,long defNumCategory) {
			long docNum=nodeTypeAndKey.NodeType==EnumImageNodeType.Document ? nodeTypeAndKey.PriKey : 0;
			long mountNum=nodeTypeAndKey.NodeType==EnumImageNodeType.Mount ? nodeTypeAndKey.PriKey : 0;
			ImageViewQuestion imageViewQuestion=new ImageViewQuestion(docNum,mountNum,PatientCur.PatNum);
			ApiScreen<ImageViewQuestion,ImageViewData> apiScreen=GetViewScreen();
			if(!imageViewQuestion.Equals(apiScreen.Question) || apiScreen.IsOfAnotherSignIn) {
				ForgetShown();
			}
			_nodeTypeKeyCatSelected=new NodeTypeKeyCat { ImageNodeType=nodeTypeAndKey.NodeType,PriKey=nodeTypeAndKey.PriKey,DefNumCategory=defNumCategory };
			apiScreen.Ask(imageViewQuestion,isAnew:!ImagesCalls.IsOn());//saved past the API, nothing says that something changed
		}

		///<summary>After something that changed what is shown: the answer with it comes by itself, and this asks when nothing has said so yet.</summary>
		private void AskViewAgain() {
			if(_apiScreenView?.Question is ImageViewQuestion imageViewQuestion) {
				_apiScreenView.Ask(imageViewQuestion,isAnew:!ImagesCalls.IsOn());
			}
		}

		///<summary>For the Refresh of the notice line.</summary>
		public void RefreshViewAnew() {
			if(_apiScreenView?.Question is ImageViewQuestion imageViewQuestion) {
				_apiScreenView.Ask(imageViewQuestion,isAnew:true);
			}
		}

		///<summary>Once an answer is here that has all that is known to have changed. Not at all when something else is chosen first.</summary>
		public void WhenViewCurrent(Action action) {
			_apiScreenView?.WhenCurrent(action);
		}

		///<summary>What was shown is gone, or nothing is chosen: nothing is asked for any more.</summary>
		public void LeaveView() {
			ForgetShown();
			_apiScreenView?.Leave();
			_screenLoadNotice?.Tell(ScreenLoadState.Shown);
		}

		///<summary>What is shown is not the patient's any more. It goes once nobody is in the middle of something with it.</summary>
		public void SayGone(string text) {
			_textGone=text;
			ViewInvoke(TakeView);
		}

		private void ForgetShown() {
			_textGone="";
			_imageViewDataShown=null;
			_imageViewDataWaiting=null;
			_timerView?.Stop();
		}

		private ApiScreen<ImageViewQuestion,ImageViewData> GetViewScreen() {
			if(_apiScreenView==null) {
				_=Handle;//BeginInvoke needs it
				_screenNoticePanel=new ScreenNoticePanel(LayoutManager,_ => ClientRectangle);
				LayoutManager.Add(_screenNoticePanel,this);
				_screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,ViewInvoke,ViewNoticeShow,Lan.g(this,"Loading..."));
				_apiScreenView=new ApiScreen<ImageViewQuestion,ImageViewData>(new ApiScreenSurroundings { ActionInvoke=ViewInvoke },"An image",(x,y) => new ImageViewData(x,y),ViewDraw,ViewStateChanged);
				_timerView=new System.Windows.Forms.Timer { Interval=_msViewAgain };
				_timerView.Tick+=(sender,e) => TakeView();
				Resize+=(sender,e) => {
					_screenNoticePanel.Place();
				};
				_controlVideoPlayer.FuncGetAdjust=x => _imageViewDataShown?.GetAdjust(x)!;
				_controlVideoPlayer.FuncIsThumbnailMissing=() => ImageSelector_?.IsSmallPictureMissing(EnumImageNodeType.Document,_controlVideoPlayer.Document.DocNum)==true;
				_controlVideoPlayer.ActionKeepThumbnail=x => KeepSmallPicture(x,isChanged:true);
				Disposed+=(sender,e) => {
					_timerView.Dispose();
					_apiScreenView.Dispose();
					_screenLoadNotice.Dispose();
				};
			}
			return _apiScreenView;
		}

		private void ViewInvoke(Action action) {
			if(IsHandleCreated && !IsDisposed) {
				BeginInvoke(action);
			}
		}

		private void ViewStateChanged(ScreenLoadState screenLoadState,Exception? exception) {
			string text="";
			if(screenLoadState==ScreenLoadState.Failed) {
				ApiException? apiException=exception as ApiException;
				if(apiException?.Status==404) {
					ImageViewQuestion imageViewQuestion=_apiScreenView!.Question!;
					ViewInvoke(() => {
						if(!imageViewQuestion.Equals(_apiScreenView.Question)) {
							return;
						}
						LeaveView();
						EventViewGone?.Invoke(this,GetTextDeleted(imageViewQuestion.MountNum>0));
					});
					return;
				}
				text=GetTextNotNow(apiException)+"\r\n\r\n"+Lan.g(this,"Open PMS keeps trying. The image shows here as soon as there is an answer.");
			}
			_screenLoadNotice!.Tell(screenLoadState,text);
		}

		public static string GetTextDeleted(bool isMount) {
			return isMount ? Lan.g("ContrImages","Mount was previously deleted.") : Lan.g("ContrImages","Document was previously deleted.");
		}

		///<summary>What staff read when something of the images didn't work: of the OpenPMS API its reason after the program's own sentence, never alone. Anything else says it itself, as it always did.</summary>
		public static string GetTextAfter(string textOwn,Exception ex) {
			return ex is ApiException apiException ? apiException.GetMessageAfter(textOwn) : ex.Message;
		}

		private static string GetTextNotNow(ApiException? apiException) {
			return Lan.g("ControlImageDisplay","The image cannot be shown now.")+"\r\n"+ApiException.GetNoticeText(apiException);
		}

		private void ViewNoticeShow(ScreenLoadNoticeKind screenLoadNoticeKind,string text) {
			if(screenLoadNoticeKind==ScreenLoadNoticeKind.Loading || screenLoadNoticeKind==ScreenLoadNoticeKind.Failed) {
				ClearObjects();//nothing of what was shown before stays under it
			}
			_screenNoticePanel!.SetNotice(screenLoadNoticeKind,text);
		}
		#endregion Asking

		#region Filling
		///<summary>SelectTreeNode2's rows from the answer. False when it is not here: nothing can be shown.</summary>
		private bool TakeRowsOfView(EnumImageNodeType imageNodeType) {
			ImageViewData? imageViewData=ViewShown;
			if(imageViewData==null || (imageViewData.Mount!=null)!=(imageNodeType==EnumImageNodeType.Mount)) {
				return false;
			}
			_imageViewDataShown=imageViewData;
			_imageViewDataWaiting=null;
			_listImageDraws=CopyDrawings(imageViewData);
			if(imageViewData.Mount!=null) {
				_mountShowing=imageViewData.Mount.Copy();
				_listMountItems=imageViewData.ListMountItems.Select(x => x.Copy()).ToList();
				_documentArrayShowing=imageViewData.GetDocumentsOfItems(_listMountItems).Select(x => x?.Copy()).ToArray();
			}
			TakeAdjusts(imageViewData);
			return true;
		}

		///<summary>SetDocumentOrMount's row from the answer. False when it is not here.</summary>
		public bool SetShownFromView() {
			ImageViewData? imageViewData=ViewShown;
			if(imageViewData==null) {
				return false;
			}
			if(imageViewData.Mount!=null) {
				SetMountShowing(imageViewData.Mount.Copy());
			}
			else {
				SetDocumentShowing(0,imageViewData.Document!.Copy());
			}
			return true;
		}

		private static List<ImageDraw> CopyDrawings(ImageViewData imageViewData) {
			return imageViewData.ListImageDraws.Select(x => x.Copy()).ToList();
		}

		private void TakeAdjusts(ImageViewData imageViewData) {
			foreach(Document document in imageViewData.ListDocuments) {
				_dictAdjustSettings[document.DocNum]=imageViewData.GetAdjust(document.DocNum)?.ToSettings();
			}
		}

		///<summary>An answer. The first is drawn by ControlImages, which waits for it (WhenViewCurrent).</summary>
		private void ViewDraw(ImageViewData imageViewData) {
			if(_imageViewDataShown==null) {
				return;
			}
			_imageViewDataWaiting=imageViewData;
			ViewInvoke(TakeView);
		}

		///<summary>Nobody is in the middle of something that the next answer would take away, and everything drawn here is stored.</summary>
		private bool IsViewHeld() {
			Form? form=FindForm();
			return _isMouseDownPanel || _isDraggingMount || _isPanSlotDragging || _isDraggingText || _isRightDown || _isRightDragging || _isLineStarted || _isLineExtending || _listPointFsDrawing.Count>0
				|| IsLoadingPictures || DrawingSaves.IsWaiting || FuncIsHeld?.Invoke()==true
				|| (form!=null && form.Visible && !form.CanFocus);//a dialog is open, and works on the rows shown
		}

		///<summary>What came after the first answer, in place: the picture is read again only when it is another file, and rendered again when its window or filters are others.</summary>
		private void TakeView() {
			if(_textGone!="" && !IsDisposed) {
				if(IsViewHeld()) {
					_timerView!.Start();
					return;
				}
				string text=_textGone;
				LeaveView();
				ClearObjects();
				EnableToolBarButtons();
				_screenLoadNotice!.Tell(ScreenLoadState.Failed,text);
				return;
			}
			ImageViewData? imageViewData=_imageViewDataWaiting;
			if(imageViewData==null || _imageViewDataShown==null || IsDisposed) {
				_timerView?.Stop();
				return;
			}
			if(!_apiScreenView!.IsCurrent || IsViewHeld()) {//not current: what was done here since is not in it, and the next answer has it
				_timerView!.Start();
				return;
			}
			_timerView!.Stop();
			imageViewData=ViewShown!;
			_imageViewDataWaiting=null;
			_imageViewDataShown=imageViewData;
			if(imageViewData.Mount!=null) {
				TakeMount(imageViewData);
			}
			else {
				TakeDocument(imageViewData);
			}
			if(IsDisposed || _imageViewDataShown!=imageViewData) {
				return;//it was chosen anew
			}
			if(_listImageDraws==null || _listImageDraws.Count!=imageViewData.ListImageDraws.Count || _listImageDraws.Where((x,i) => !ImageRecords.IsSame(x,imageViewData.ListImageDraws[i])).Any()) {
				_listImageDraws=CopyDrawings(imageViewData);
				_idxTextMouseDown=-1;
			}
			panelMain.Invalidate();
			EventViewTaken?.Invoke(this,EventArgs.Empty);
		}

		private void TakeDocument(ImageViewData imageViewData) {
			Document? documentShown=GetDocumentShowing(0);
			Document documentNew=imageViewData.Document!;
			if(documentShown==null) {
				return;
			}
			if(documentShown.FileName!=documentNew.FileName) {
				EventSelectTreeNode?.Invoke(this,GetNodeTypeAndKey());
				return;
			}
			bool isLookNew=IsLookNew(documentShown,imageViewData);
			bool isPlaceNew=IsPlaceNew(documentShown,documentNew);
			DocumentSaves.PutBack(documentShown,documentNew);//the same object: other windows hold it
			_nodeTypeKeyCatSelected.DefNumCategory=documentShown.DocCategory;
			TakeAdjusts(imageViewData);
			if(isLookNew) {
				InvalidateSettingsColor();
				SetWindowingSlider();
			}
			if(isPlaceNew) {
				SetZoomSliderToFit();
			}
		}

		///<summary>Its brightness, contrast or filters are not those shown.</summary>
		private bool IsLookNew(Document documentShown,ImageViewData imageViewData) {
			Document? documentNew=imageViewData.GetDocument(documentShown.DocNum);
			if(documentNew==null) {
				return false;
			}
			_dictAdjustSettings.TryGetValue(documentShown.DocNum,out ImageAdjustSettings? imageAdjustSettingsShown);
			return documentShown.WindowingMin!=documentNew.WindowingMin || documentShown.WindowingMax!=documentNew.WindowingMax
				|| ImageEnhance.Describe(imageAdjustSettingsShown)!=ImageEnhance.Describe(imageViewData.GetAdjust(documentShown.DocNum)?.ToSettings());
		}

		private static bool IsPlaceNew(Document document1,Document document2) {
			return document1.CropX!=document2.CropX || document1.CropY!=document2.CropY || document1.CropW!=document2.CropW || document1.CropH!=document2.CropH || document1.DegreesRotated!=document2.DegreesRotated;
		}

		private void TakeMount(ImageViewData imageViewData) {
			bool isSizeNew=_mountShowing.Width!=imageViewData.Mount!.Width || _mountShowing.Height!=imageViewData.Mount.Height;
			long mountItemNumSelected=_idxSelectedInMount>-1 && _idxSelectedInMount<_listMountItems.Count ? _listMountItems[_idxSelectedInMount].MountItemNum : 0;
			long docNumSelected=GetDocumentShowing(_idxSelectedInMount>-1 ? _idxSelectedInMount : 0)?.DocNum??0;
			Dictionary<long,(Document document,Bitmap? bitmap)> dictShown=new Dictionary<long,(Document document,Bitmap? bitmap)>();
			for(int i=0;i<_documentArrayShowing.Length;i++) {
				if(_documentArrayShowing[i]!=null) {
					dictShown[_documentArrayShowing[i].DocNum]=(_documentArrayShowing[i],i<_bitmapArrayShowing.Length ? _bitmapArrayShowing[i] : null);
				}
			}
			List<MountItem> listMountItems=imageViewData.ListMountItems.Select(x => x.Copy()).ToList();
			Document?[] arrayDocuments=imageViewData.GetDocumentsOfItems(listMountItems);
			Bitmap?[] arrayBitmaps=new Bitmap?[arrayDocuments.Length];
			HashSet<long> hashSetDocNumsToLoad=new HashSet<long>();
			for(int i=0;i<arrayDocuments.Length;i++) {
				Document? documentNew=arrayDocuments[i];
				if(documentNew==null) {
					continue;
				}
				if(!dictShown.TryGetValue(documentNew.DocNum,out (Document document,Bitmap? bitmap) shown)) {
					arrayDocuments[i]=documentNew.Copy();
					hashSetDocNumsToLoad.Add(documentNew.DocNum);
					continue;
				}
				if(shown.document.FileName!=documentNew.FileName || IsLookNew(shown.document,imageViewData)) {
					hashSetDocNumsToLoad.Add(documentNew.DocNum);
				}
				else {
					arrayBitmaps[i]=shown.bitmap;
					dictShown.Remove(documentNew.DocNum);
				}
				DocumentSaves.PutBack(shown.document,documentNew);
				arrayDocuments[i]=shown.document;
			}
			foreach((Document document,Bitmap? bitmap) in dictShown.Values) {
				bitmap?.Dispose();
			}
			_mountShowing=imageViewData.Mount.Copy();
			_nodeTypeKeyCatSelected.DefNumCategory=_mountShowing.DocCategory;
			_listMountItems=listMountItems;
			_documentArrayShowing=arrayDocuments;
			_bitmapArrayShowing=arrayBitmaps;
			TakeAdjusts(imageViewData);
			_idxSelectedInMount=mountItemNumSelected==0 ? -1 : listMountItems.FindIndex(x => x.MountItemNum==mountItemNumSelected);
			long docNumSelectedNow=_idxSelectedInMount==-1 ? 0 : arrayDocuments[_idxSelectedInMount]?.DocNum??0;
			if(mountItemNumSelected!=0 && (docNumSelectedNow!=docNumSelected || hashSetDocNumsToLoad.Contains(docNumSelectedNow))) {
				_bitmapRaw?.Dispose();
				_bitmapRaw=null;
				_bitmapDicomRaw=null;
				if(docNumSelectedNow!=0 && !hashSetDocNumsToLoad.Contains(docNumSelectedNow)) {
					LoadBitmap(_idxSelectedInMount,EnumLoadBitmapType.OnlyRaw);
				}
			}
			if(isSizeNew) {
				SetZoomSliderToFit();
			}
			if(hashSetDocNumsToLoad.Count>0) {
				LoadMountInBackground(hashSetDocNumsToLoad);
				return;
			}
			EnableToolBarButtons();
			SetWindowingSlider();
		}
		#endregion Filling

		#region Rows of the answer
		///<summary>The drawings of what is shown, after some were saved or given up: from the database at once; through the API the shown ones stay until the answer that has it.</summary>
		private void RefreshDraws() {
			if(IsReadThroughApi) {
				AskViewAgain();
				return;
			}
			if(IsMountShowing()) {
				_listImageDraws=ImageDraws.RefreshForMount(_mountShowing.MountNum);
			}
			else if(GetDocumentShowing(0)!=null) {
				_listImageDraws=ImageDraws.RefreshForDoc(GetDocumentShowing(0).DocNum);
			}
		}

		///<summary>After the window of one text or line was closed with its change saved.</summary>
		private void RefreshDrawsAfter(FrmImageDrawEdit frmImageDrawEdit) {
			if(!IsReadThroughApi) {
				if(IsBitmapShowing()) {
					_listImageDraws=ImageDraws.RefreshForDoc(GetDocumentShowing(0).DocNum);
				}
				if(IsMountShowing()) {
					_listImageDraws=ImageDraws.RefreshForMount(GetMountShowing().MountNum);
				}
				return;
			}
			_listImageDraws??=new List<ImageDraw>();
			if(frmImageDrawEdit.IsDeleted) {
				_listImageDraws.Remove(frmImageDrawEdit.ImageDrawCur);
			}
			else if(!_listImageDraws.Contains(frmImageDrawEdit.ImageDrawCur)) {
				_listImageDraws.Add(frmImageDrawEdit.ImageDrawCur);
			}
			AskViewAgain();
		}

		private bool MustDrawForCopy(Document document,bool includeDrawings) {
			return IsReadThroughApi ? ImageCopyRules.MustDrawForCopy(document,includeDrawings,_imageViewDataShown?.ListImageDraws??Array.Empty<ImageDraw>())
				: ImageCopyRules.MustDrawForCopy(document,includeDrawings);
		}

		///<summary>Null: no filter and no trim is stored.</summary>
		private DocumentAdjust? GetAdjustStored(long docNum) {
			return IsReadThroughApi ? _imageViewDataShown?.GetAdjust(docNum) : DocumentAdjusts.GetForDoc(docNum);
		}

		///<summary>The images of the mount that is shown, for its permissions.</summary>
		private Document[] GetDocumentsForPermission() {
			return IsReadThroughApi ? _documentArrayShowing : Documents.GetDocumentsForMountItems(_listMountItems);
		}

		///<summary>For an action that works on the patient's files: "" where they come from the API.</summary>
		private string GetPatFolderNow() {
			return IsReadThroughApi ? "" : ImageStore.GetPatientFolder(PatientCur,ImageStore.GetPreferredAtoZpath());
		}

		///<summary>The other images of the pairs of what is shown. Null when they could not be read, and that was shown.</summary>
		public List<Document>? GetPartnersRouted(List<Document> listDocuments) {
			List<Document> listPartners=new List<Document>();
			HashSet<long> hashSetDocNums=new HashSet<long>(listDocuments.Select(x => x.DocNum));
			bool isRead=ImageSaveL.TryRead(() => {
				foreach(Document document in listDocuments) {
					ImageViewPair? imageViewPair=_imageViewDataShown?.GetPair(document.DocNum);
					if(imageViewPair==null || imageViewPair.IsGone || !hashSetDocNums.Add(imageViewPair.DocNum)) {
						continue;
					}
					Document? documentPartner=ImageRecords.GetDocument(imageViewPair.DocNum,PatientCur.PatNum);
					if(documentPartner!=null && documentPartner.PatNum==document.PatNum) {
						listPartners.Add(documentPartner);
					}
				}
			});
			return isRead ? listPartners : null;
		}

		///<summary>Whether the image is the 16-bit original of its pair.</summary>
		private bool IsOriginalOfPair(long docNum) {
			if(IsReadThroughApi) {
				return _imageViewDataShown?.GetPair(docNum)?.IsOriginal==false;//the other one is the display image
			}
			return DocumentPairs.GetForDoc(docNum)?.DocNumOriginal==docNum;
		}
		#endregion Rows of the answer

		#region Files
		///<summary>The other image of a pair, or null when it cannot be shown, which was said.</summary>
		private Bitmap? GetBitmapRouted(Document document) {
			Bitmap? bitmap=null;
			Cursor=Cursors.WaitCursor;
			bool isRead=ImageSaveL.TryRead(() => bitmap=ImageFiles.GetBitmapOfDocument(document.DocNum,document.PatNum));
			Cursor=Cursors.Default;
			if(isRead && bitmap==null) {
				MessageBox.Show(Lan.g(this,"File not found")+": "+document.FileName);
			}
			return bitmap;
		}

		///<summary>Why the picture of a document that is shown could not be read, "" when it is missing or broken: that is said with its name.</summary>
		private static string GetMessageNotNow(Exception? exception) {
			return exception is ApiException apiException ? GetTextNotNow(apiException) : "";
		}

		///<summary>A copy of the file of what is shown for a control that opens a path, made in the background. Null when something else is shown by then, or when there is none, which was said.</summary>
		private async Task<string?> GetCopyAsync(Document document) {
			Document documentRead=document.Copy();
			string? path=null;
			string message="";
			try {
				path=await Task.Run(() => ImageFiles.MakeCopy(documentRead,isReadOnly:true));
			}
			catch(ApiException ex) {
				message=GetTextNotNow(ex);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				message=GetTextNotNow(null);
				ApiLog.Write("Images: a file was not copied to this computer: "+ex.GetType().Name);
			}
			if(IsDisposed || GetDocumentShowing(0)?.DocNum!=documentRead.DocNum) {
				return null;
			}
			if(path==null) {
				MessageBox.Show(message!="" ? message : Lan.g(this,"File not found")+": "+documentRead.FileName);
			}
			return path;
		}

		private async void LoadPdfRouted(Document document) {
			try {
				string? path=await GetCopyAsync(document);
				if(path==null) {
					return;
				}
				_odWebView2FilePath=path;
				_odWebView2.Visible=true;
				if(_odWebView2.CoreWebView2==null) {
					await _odWebView2.Init();//tells the user once when the WebView2 Runtime is missing
				}
				if(IsDisposed || GetDocumentShowing(0)?.DocNum!=document.DocNum) {
					return;
				}
				_odWebView2.SetScriptEnabled(ImageHelper.IsPdfJavascriptAllowed());
				_odWebView2.ODWebView2Navigate(path);
			}
			catch(Exception ex) {
				ApiLog.Write("Images: a PDF was not shown: "+ex.GetType().Name);//as LoadPdf: without the WebView2 Runtime nothing shows
			}
		}

		private async void ShowVideoRouted(Document document) {
			try {
				panelMain.Visible=false;
				string? path=await GetCopyAsync(document);
				if(path==null) {
					return;
				}
				_controlVideoPlayer.Visible=true;
				_controlVideoPlayer.BringToFront();
				_controlVideoPlayer.ShowVideo(GetDocumentShowing(0),PatientCur,PatFolder,path);
			}
			catch(Exception ex) {
				ApiLog.Write("Images: a video was not shown: "+ex.GetType().Name);
			}
		}

		///<summary>With a window that says so while a large file is on its way. False when there is none, which was said, or somebody cancelled.</summary>
		private bool TryGetFile(Func<bool> funcGet,Document document) {
			bool isThere=false;
			Exception? exception=null;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Reading the file...");
			progressWin.ActionMain=() => {
				try {
					isThere=funcGet();
				}
				catch(Exception ex) when(ex is ApiException || ex is IOException || ex is UnauthorizedAccessException) {
					exception=ex;
				}
			};
			progressWin.ShowDialog();
			if(progressWin.IsCancelled) {
				return false;
			}
			if(exception!=null) {
				MessageBox.Show(Lan.g(this,"Unable to export file, may be in use")+": "+exception.Message);
				return false;
			}
			if(!isThere) {
				MessageBox.Show(Lan.g(this,"File not found")+": "+document.FileName);
			}
			return isThere;
		}

		private InsSub? _insSubOfText;
		private (long patNum,long mountNum) _askedInsSubOfText;

		///<summary>The patient's first subscription, whose number a text of the mount names. Painting waits for no answer: the mount is drawn again when it is there.</summary>
		private InsSub? GetInsSubForText() {
			long patNum=PatientCur!.PatNum;
			if(!IsReadThroughApi) {
				PatPlan? patPlan=PatPlans.GetPatPlan(patNum,1);
				return patPlan==null ? null : InsSubs.GetOne(patPlan.InsSubNum);
			}
			(long,long) asked=(patNum,_mountShowing?.MountNum??0);
			if(_askedInsSubOfText!=asked) {
				_askedInsSubOfText=asked;
				_insSubOfText=null;
				_=ReadInsSubForText(asked);
			}
			return _insSubOfText;
		}

		private async Task ReadInsSubForText((long patNum,long mountNum) asked) {
			try {
				InsSub? insSub=await Task.Run(() => {
					PatPlan? patPlan=PatPlans.GetPatPlan(asked.patNum,1);
					return patPlan==null ? null : InsSubs.GetOne(patPlan.InsSubNum);
				});
				if(!IsDisposed && _askedInsSubOfText==asked) {
					_insSubOfText=insSub;
					panelMain.Invalidate();
				}
			}
			catch(ApiException ex) {//the text stays without the number
				ApiLog.Write("Images: the subscriber's number of a mount's text was not read: "+ex.ToLogLine());
			}
		}

		///<summary>A copy with the file's own name, for the clipboard. Null when there is none, which was said.</summary>
		private string? GetCopyForClipboard(Document document) {
			string? path=null;
			bool isRead=ImageSaveL.TryRead(() => path=ImageFiles.MakeNamedCopy(document));
			if(isRead && path==null) {
				MsgBox.Show(this,"Unable to copy, the image could not be opened.");
			}
			return path;
		}

		///<summary>For the list: how what is shown looks in small. isChanged: it was changed here, so the one that the list has is old.</summary>
		private void KeepSmallPicture(Bitmap bitmap,bool isChanged) {
			NodeTypeAndKey nodeTypeAndKey=GetNodeTypeAndKey();
			if(PatientCur==null || !(isChanged || ImageSelector_?.IsSmallPictureMissing(nodeTypeAndKey.NodeType,nodeTypeAndKey.PriKey)==true)) {
				return;
			}
			ImageFiles.KeepSmallPicture(nodeTypeAndKey.NodeType==EnumImageNodeType.Document ? nodeTypeAndKey.PriKey : 0,nodeTypeAndKey.NodeType==EnumImageNodeType.Mount ? nodeTypeAndKey.PriKey : 0,
				PatientCur.PatNum,bitmap);
		}

		///<summary>What is shown in small, for the list on the screen. Null when no picture is shown. The caller disposes it.</summary>
		public Bitmap? GetSmallPictureShown() {
			return IsMountShowing() ? MakeMountThumbnail() : MakeDocumentThumbnail();
		}
		#endregion Files
	}
}
