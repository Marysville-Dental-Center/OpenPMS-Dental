// READS-IMAGES (docs/port-notes/READS-IMAGES.md, part 4; docs/specs/api-reads.md, section 15): the Images module read through the OpenPMS API: the patient and the list are one question, asked for in the
// background (ApiScreen), and each image or mount on the screen is another (ControlImageDisplay.Reads.cs). The module says what it shows and draws what comes; it never waits. What changes anywhere comes
// by itself, and what is saved here comes with the save.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.ImageShares;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using WpfControls.UI;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public partial class ControlImages:IHoldsCommands {
		///<summary>Null until the first patient is asked for, and for good while images are read from the database.</summary>
		private ApiScreen<ImagesModuleQuestion,ImagesModuleData>? _apiScreenImages;
		private ScreenLoadNotice? _screenLoadNotice;
		private ScreenNoticePanel? _screenNoticePanel;
		///<summary>The answer that the list on the screen was made from, and the categories with it.</summary>
		private string _listShown="";
		private bool _isImagesDrawing;
		///<summary>SelectTreeNode1 fills a display whose answer is here.</summary>
		private bool _isSelectingNow;
		///<summary>The display that SelectTreeNode1 chose last: what follows a choice waits for its answer.</summary>
		private ControlImageDisplay? _controlImageDisplayChosen;
		private SignatureKeys? _signatureKeys;
		private int _countSignatures;

		///<summary>What a signature is checked with, computed in the background from the image as it was then: with its file, and without.</summary>
		private sealed class SignatureKeys {
			public Document DocumentOf=new Document();
			public string WithFile="";
			public string WithoutFile="";
			public bool IsFailed;
		}

		///<summary>READS-ASOF: until when what is shown is known to be right, for the line across the main window; null while nothing is, or the module is read from the database.</summary>
		public ApiShownAsOf? ShownAsOf => IsReadThroughApi ? _apiScreenImages?.ShownAsOf : null;

		private static bool IsReadThroughApi => ImageFiles.IsOn;

		///<summary>Somebody was chosen, and the answer is on its way: there is nobody yet to work on. The grids and toolbars raise nothing then (HeldCommands).</summary>
		public bool IsHoldingCommands => IsReadThroughApi && _patient==null && _apiScreenImages?.Question!=null;

		private static bool IsImage(NodeTypeAndKey? nodeTypeAndKey) {
			return nodeTypeAndKey!=null && (nodeTypeAndKey.NodeType==EnumImageNodeType.Document || nodeTypeAndKey.NodeType==EnumImageNodeType.Mount);
		}

		#region Saves
		///<summary>Around what is saved from here: the answer of a save brings the list and the image that is shown. Null, which does nothing, while images are read from the database.</summary>
		private IDisposable? SavesOfShown(ControlImageDisplay? controlImageDisplay=null) {
			if(!IsReadThroughApi) {
				return null;
			}
			IReadOnlyList<IApiSavedScreen> listScreens=ApiSaveScope.GetScreens();//one handler calls another
			IApiSavedScreen? apiSavedScreenList=_apiScreenImages?.Saved;
			IApiSavedScreen? apiSavedScreenView=(controlImageDisplay??GetControlImageDisplaySelected())?.ViewSaved;
			return new SavesOfScreens(listScreens.Contains(apiSavedScreenList) ? null : apiSavedScreenList,listScreens.Contains(apiSavedScreenView) ? null : apiSavedScreenView);
		}

		private sealed class SavesOfScreens:IDisposable {
			private readonly ApiSaveScope? _apiSaveScopeOuter;
			private readonly ApiSaveScope? _apiSaveScopeInner;

			public SavesOfScreens(IApiSavedScreen? apiSavedScreenOuter,IApiSavedScreen? apiSavedScreenInner) {
				_apiSaveScopeOuter=ApiSaveScope.For(apiSavedScreenOuter);
				_apiSaveScopeInner=ApiSaveScope.For(apiSavedScreenInner);
			}

			public void Dispose() {
				_apiSaveScopeInner?.Dispose();
				_apiSaveScopeOuter?.Dispose();
			}
		}

		#endregion Saves

		#region The patient and the list
		///<summary>ModuleSelected. For the patient that is shown it costs no call unless something changed, and the image stays.</summary>
		private void ImagesAsk(long patNum,long docNum) {
			if(patNum==0) {
				ImagesClear();
				return;
			}
			ApiScreen<ImagesModuleQuestion,ImagesModuleData> apiScreen=GetImagesScreen();
			ImagesModuleQuestion imagesModuleQuestion=new ImagesModuleQuestion(patNum,isWithShares:ImageShareCalls.IsServed());
			bool isOpening=!imagesModuleQuestion.Equals(apiScreen.Question) || apiScreen.IsOfAnotherSignIn;
			if(isOpening) {
				ForgetPatient();//nothing works on the patient before any more, though the list stays for a moment
			}
			apiScreen.Ask(imagesModuleQuestion,isAnew:!ImagesCalls.IsOn());//saved past the API, nothing says that something changed
			if(!isOpening && apiScreen.State==ScreenLoadState.Shown) {
				RefreshModuleLayout();//the fonts, after a change of the zoom
			}
			apiScreen.WhenShown(() => ImagesAfter(patNum,docNum,isOpening));
		}

		private ApiScreen<ImagesModuleQuestion,ImagesModuleData> GetImagesScreen() {
			if(_apiScreenImages==null) {
				_=Handle;//BeginInvoke needs it
				_screenNoticePanel=new ScreenNoticePanel(LayoutManager,GetNoticeBounds);
				LayoutManager.Add(_screenNoticePanel,this);
				_screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,ImagesInvoke,ImagesNoticeShow,Lan.g(this,"Loading..."));
				_apiScreenImages=new ApiScreen<ImagesModuleQuestion,ImagesModuleData>(new ApiScreenSurroundings { ActionInvoke=ImagesInvoke },"The Images module",(x,y) => new ImagesModuleData(x,y),
					ImagesDraw,ImagesStateChanged);
				Disposed+=(sender,e) => {
					_apiScreenImages.Dispose();
					_screenLoadNotice.Dispose();
				};
			}
			return _apiScreenImages;
		}

		///<summary>For the Refresh of the notice line: the list, and what is open.</summary>
		public void RefreshImagesAnew() {
			if(!IsReadThroughApi || !(_apiScreenImages?.Question is ImagesModuleQuestion imagesModuleQuestion)) {
				return;
			}
			_apiScreenImages.Ask(imagesModuleQuestion,isAnew:true);
			foreach(ControlImageDisplay controlImageDisplay in GetDisplays()) {
				controlImageDisplay.RefreshViewAnew();
			}
		}

		private void ImagesInvoke(Action action) {
			if(IsHandleCreated && !IsDisposed) {
				BeginInvoke(action);
			}
		}

		///<summary>A photo of the Video window while the next patient is on the way: it is that patient's, whom the title shows already, whoever is chosen after them. It is filed without the module, which
		///shows it with the patient.</summary>
		private void FilePhotoOnTheWay(Bitmap bitmap,long defNumCategory) {
			long patNum=_apiScreenImages!.Question!.PatNum;
			ImagingCapture.Photo.PhotoUnsaved photoUnsaved=new ImagingCapture.Photo.PhotoUnsaved { PatNum=patNum,CategoryDefNum=defNumCategory,DateTimeTaken=DateTime.Now };
			string message;
			bool isFiled=ImagesCalls.IsOn() ? ImagingCapture.Save.UnsavedImageKeeper.FilePhoto(bitmap,photoUnsaved,out message)!=null
				: ImagingCapture.Save.UnsavedImageKeeper.SavePhoto(bitmap,() => ImageStore.Import(bitmap,defNumCategory,ImageType.Photo,Patients.GetPat(patNum)),() => photoUnsaved,out message)!=null;
			if(!isFiled || message!="") {//also one that is in the chart into which this patient was merged
				MessageBox.Show(message);
				return;
			}
			if(_apiScreenImages.Question?.PatNum==patNum) {
				RefreshImagesAnew();
			}
		}

		private void ForgetPatient() {
			ImportAutoEnd(FolderImport.TEXT_LEFT);
			_familyCur=null;
			_patient=null;
			_patFolder="";
			_listShown="";
			_isImageSelectorFilledLater=true;
			try {
				SelectTreeNode1(null);//also a PDF of the patient before
			}
			finally {
				_isImageSelectorFilledLater=false;
			}
		}

		///<summary>No patient, or the module is left: the next time is an opening again.</summary>
		private void ImagesClear() {
			_apiScreenImages?.Leave();
			_screenLoadNotice?.Tell(ScreenLoadState.Shown);
			ForgetPatient();
			RefreshModuleScreen();
			DrawShares();
		}

		///<summary>An answer. It must not save or wait.</summary>
		private void ImagesDraw(ImagesModuleData imagesModuleData) {
			bool isFirst=_patient==null || _patient.PatNum!=imagesModuleData.Question.PatNum || _listShown=="";
			_isImagesDrawing=true;
			try {
				if(imagesModuleData.Patient.PatStatus==PatientStatus.Deleted) {
					ImportAutoEnd(FolderImport.TEXT_LEFT);
					_familyCur=null;
					_patient=null;
					RefreshModuleScreen();
					return;
				}
				_familyCur=imagesModuleData.Family;
				_patient=imagesModuleData.Patient;
				_patFolder="";
				if(isFirst) {
					RefreshModuleScreen();
					DrawShares();
					return;
				}
				List<ControlImageDisplay> listDisplaysGone=GetDisplays().FindAll(x => x.PatientCur?.PatNum==_patient.PatNum && !x.DidLaunchFromChartModule && x.ViewShown!=null
					&& imageSelector.GetRow(x.GetSelectedType(),x.GetSelectedPriKey())!=null);
				FillImageSelector(keepSelection:true);
				DrawShares();
				foreach(ControlImageDisplay controlImageDisplay in listDisplaysGone.Where(x => imageSelector.GetRow(x.GetSelectedType(),x.GetSelectedPriKey())==null)) {
					controlImageDisplay.SayGone(Lan.g(this,"This image is not in the patient's list any more: it was deleted, moved or put into a mount on another computer."));
				}
			}
			finally {
				_isImagesDrawing=false;
			}
		}

		///<summary>What follows the drawing of a patient that was asked for.</summary>
		private void ImagesAfter(long patNum,long docNum,bool isOpening) {
			if(_patient==null) {
				PatientIsGone(patNum);
				return;
			}
			if(isOpening) {
				AdoptFiles();
			}
			if(docNum!=0) {
				SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Document,docNum));
			}
		}

		///<summary>Files that somebody put into the patient's folder become images. Behind the screen: the list comes with them when there are any.</summary>
		private void AdoptFiles() {
			if(!ImagesCalls.IsOn()) {
				return;
			}
			Patient patient=_patient.Copy();
			IApiSavedScreen? apiSavedScreen=_apiScreenImages?.Saved;
			Task.Run(() => {
				try {
					using ApiSaveScope? apiSaveScope=ApiSaveScope.For(apiSavedScreen);
					ImageStore.AddMissingFilesToDatabase(patient);
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					ApiLog.Write("The Images module: the files put into the patient's folder could not be recorded: "+ex.GetType().Name);
				}
			});
		}

		private void PatientIsGone(long patNum) {
			MsgBox.Show("Selected patient has been deleted by another workstation.");
			PatientL.RemoveFromMenu(patNum);
			ShowNobody();
		}

		private void ShowNobody() {
			GlobalFormOpenDental.PatientSelected(new Patient(),false);
			ImagesClear();
		}

		private void ImagesStateChanged(ScreenLoadState screenLoadState,Exception? exception) {
			string text="";
			if(screenLoadState==ScreenLoadState.Failed) {
				ApiException? apiException=exception as ApiException;
				long patNum=_apiScreenImages!.Question!.PatNum;
				if(apiException?.Status==404 || apiException?.Code=="patient_archived") {//for this user there is no such patient
					bool isGone=apiException.Status==404;
					ImagesInvoke(() => {
						if(_apiScreenImages.Question?.PatNum!=patNum) {
							return;
						}
						if(isGone) {
							PatientIsGone(patNum);
							return;
						}
						ShowNobody();
					});
					return;
				}
				text=Lan.g(this,"The images cannot be shown now.")+"\r\n"+ApiException.GetNoticeText(apiException)+"\r\n\r\n"
					+Lan.g(this,"Open PMS keeps trying. The images show here as soon as there is an answer.");
			}
			_screenLoadNotice!.Tell(screenLoadState,text);
		}

		private void ImagesNoticeShow(ScreenLoadNoticeKind screenLoadNoticeKind,string text) {
			if(screenLoadNoticeKind==ScreenLoadNoticeKind.Loading || screenLoadNoticeKind==ScreenLoadNoticeKind.Failed) {
				RefreshModuleScreen();//nothing of the patient before stays, and no button works
			}
			_screenNoticePanel!.SetNotice(screenLoadNoticeKind,text);
		}

		///<summary>While the answer is on its way in the usual time everything is covered, and stays as it was; afterwards the toolbar shows, with its buttons off.</summary>
		private Rectangle GetNoticeBounds(ScreenLoadNoticeKind screenLoadNoticeKind) {
			int top=screenLoadNoticeKind==ScreenLoadNoticeKind.Waiting ? 0 : elementHostToolBarMain.Bottom;
			return new Rectangle(0,top,Width,Math.Max(0,Height-top));
		}

		///<summary>The module's size changed.</summary>
		private void ImagesNoticeLayout() {
			_screenNoticePanel?.Place();
		}

		///<summary>FillImageSelector: draws the answer that is here, and asks for what changed since when nothing has said so yet. After a save the list stays until the answer with it.</summary>
		private void FillImageSelectorRouted(bool keepSelection) {
			ImagesModuleData? imagesModuleData=_apiScreenImages?.Shown;
			if(_patient==null || imagesModuleData==null || imagesModuleData.Question.PatNum!=_patient.PatNum) {
				imageSelector.ClearAll();
				_listShown="";
				return;
			}
			if(_isImagesDrawing || _listShown=="" || _apiScreenImages!.IsCurrent) {
				DrawList(imagesModuleData.TableImages,keepSelection);
			}
			else if(!keepSelection && imageSelector.GetSelectedType()!=EnumImageNodeType.Category) {
				imageSelector.SetSelected(EnumImageNodeType.None,0);
			}
			if(!_isImagesDrawing) {
				_apiScreenImages!.Ask(imagesModuleData.Question,isAnew:!ImagesCalls.IsOn());
			}
		}

		private void DrawList(DataTable table,bool keepSelection) {
			List<Def> listDefsImageCats=Defs.GetDefsForCategory(DefCat.ImageCats,true);
			ImageSharesShown? imageSharesShown=GetSharesShown();
			imageSelector.FuncGetMark=(nodeType,priKey) => imageSharesShown?.GetMark(nodeType==EnumImageNodeType.Mount ? 0 : priKey,nodeType==EnumImageNodeType.Mount ? priKey : 0)??"";
			string marks=imageSharesShown==null ? "" : string.Join(",",imageSharesShown.Data.Shares.Where(x => !x.IsEnded).Select(x => x.DocNum+" "+x.MountNum+" "+(x.Looks>0)));
			string list=marks+"\n\n"+string.Join("\n",listDefsImageCats.Select(x => x.DefNum+"\t"+x.ItemName+"\t"+x.ItemValue))+"\n\n"+string.Join("\n",table.Rows.Cast<DataRow>().Select(x => string.Join("\t",x.ItemArray)));
			if(_isImagesDrawing && list==_listShown) {
				return;//what changed is not in the list: it stays as it is, with its pictures
			}
			_listShown=list;
			int scrollVal=imageSelector.ScrollValue;
			imageSelector.SetCategories(listDefsImageCats);
			imageSelector.SetData(_patient,table,keepSelection,"");
			imageSelector.LoadExpandedPrefs();
			if(keepSelection) {
				imageSelector.ScrollValue=scrollVal;
			}
			if(!_isImagesDrawing || imageSelector.GetSelectedType()!=EnumImageNodeType.None) {
				return;
			}
			ControlImageDisplay? controlImageDisplay=GetControlImageDisplaySelected();
			NodeTypeAndKey? nodeTypeAndKey=controlImageDisplay?.GetNodeTypeAndKey();
			if(controlImageDisplay?.ViewSaved!=null && IsImage(nodeTypeAndKey) && imageSelector.GetRow(nodeTypeAndKey!.NodeType,nodeTypeAndKey.PriKey)!=null) {
				imageSelector.SetSelected(nodeTypeAndKey.NodeType,nodeTypeAndKey.PriKey);//its row was not here yet when it was chosen
			}
		}

		///<summary>Once the module shows this patient. Not at all when another is chosen first.</summary>
		private void WhenPatientShown(long patNum,Action action) {
			if(!IsReadThroughApi) {
				action();
				return;
			}
			if(_apiScreenImages?.Question?.PatNum!=patNum) {
				return;
			}
			_apiScreenImages.WhenShown(() => {
				if(_patient!=null) {
					using IDisposable? saves=SavesOfShown();
					action();
				}
			});
		}
		#endregion The patient and the list

		#region The chosen image or mount
		private List<ControlImageDisplay> GetDisplays() {
			return _listFormImageFloats.Select(x => x.ControlImageDisplay_).Prepend(controlImageDock.ControlImageDisplay_).Where(x => x!=null && !x.IsDisposed).ToList();
		}

		private FormImageFloat? GetFloaterOf(ControlImageDisplay controlImageDisplay) {
			return _listFormImageFloats.FirstOrDefault(x => x.ControlImageDisplay_==controlImageDisplay);
		}

		private void InitReadsDisplay(ControlImageDisplay controlImageDisplay) {
			controlImageDisplay.FuncSavesOfShown=() => SavesOfShown(controlImageDisplay)!;
			controlImageDisplay.FuncIsHeld=() => _controlCameraSession!=null || (_formImageViewer!=null && !_formImageViewer.IsDisposed)
				|| (_formImageEnhance!=null && !_formImageEnhance.IsDisposed && _formImageEnhance.Visible && controlImageDisplay==GetControlImageDisplaySelected());
			controlImageDisplay.EventViewGone+=(sender,text) => ViewIsGone(controlImageDisplay,text);
			controlImageDisplay.EventViewTaken+=(sender,e) => ViewIsTaken(controlImageDisplay);
		}

		///<summary>SelectTreeNode1 for an image or mount: its display is there at once, and is filled when the answer is.</summary>
		private void SelectRouted(NodeTypeAndKey nodeTypeAndKey,bool isChartModuleFloater) {
			imageSelector.SetSelected(nodeTypeAndKey.NodeType,nodeTypeAndKey.PriKey);
			ControlImageDisplay? controlImageDisplay=isChartModuleFloater ? null : controlImageDock.ControlImageDisplay_;
			if(controlImageDisplay==null || !controlImageDisplay.GetNodeTypeAndKey().IsMatching(nodeTypeAndKey)) {
				controlImageDisplay=_listFormImageFloats.FirstOrDefault(x => x.ControlImageDisplay_.GetNodeTypeAndKey().IsMatching(nodeTypeAndKey))?.ControlImageDisplay_;
			}
			_signatureKeys=null;
			if(controlImageDisplay==null) {
				if(_patient==null) {
					return;
				}
				controlImageDisplay=CreateControlImageDisplay();
				panelDraw.Visible=false;
				controlImageDisplay.PatientCur=_patient;
				controlImageDisplay.PatFolder="";
				controlImageDisplay.ZoomSliderValue=zoomSlider.Value;
				controlImageDock.SetControlImageDisplay(controlImageDisplay);
				controlImageDock.Text="";
				controlImageDock.IsImageFloatSelected=true;
				SetDrawMode(EnumDrawMode.None);
				_listFormImageFloats.ForEach(x => x.IsImageFloatSelected=false);
				controlImageDisplay.ClearObjects();
				controlImageDisplay.AskView(nodeTypeAndKey,GetCategoryInList(nodeTypeAndKey));
				DisableAllToolBarButtons(enablePrint:true);
				SetPanelNoteVisibility();
				_isAcquiring=false;
				SetUnmountedBarVisibility();
				LayoutControls();
			}
			else {
				controlImageDisplay.AskView(nodeTypeAndKey,GetCategoryInList(nodeTypeAndKey));
			}
			_controlImageDisplayChosen=controlImageDisplay;
			controlImageDisplay.WhenViewCurrent(() => {
				if(IsDisposed || controlImageDisplay.IsDisposed || !GetDisplays().Contains(controlImageDisplay)) {
					return;
				}
				_isSelectingNow=true;
				try {
					SelectTreeNode1(nodeTypeAndKey,isChartModuleFloater:isChartModuleFloater);
				}
				finally {
					_isSelectingNow=false;
				}
			});
		}

		///<summary>0 for one that is not in the list.</summary>
		private long GetCategoryInList(NodeTypeAndKey nodeTypeAndKey) {
			DataRow? dataRow=imageSelector.GetRow(nodeTypeAndKey.NodeType,nodeTypeAndKey.PriKey);
			return dataRow==null ? 0 : PIn.Long(dataRow["DocCategory"].ToString());
		}

		///<summary>For what follows SelectTreeNode1 and works on the image or mount that it chose: at once, or when it is read through the OpenPMS API, once it is shown. Not at all when something else is
		///chosen first.</summary>
		private void WhenSelected(Action action) {
			ControlImageDisplay? controlImageDisplay=_controlImageDisplayChosen;
			if(!IsReadThroughApi || controlImageDisplay==null || controlImageDisplay.IsDisposed) {
				action();
				return;
			}
			controlImageDisplay.WhenViewCurrent(() => {
				if(IsDisposed || controlImageDisplay.IsDisposed) {
					return;
				}
				using IDisposable? saves=SavesOfShown(controlImageDisplay);
				action();
			});
		}

		///<summary>Another computer deleted what somebody chose here.</summary>
		private void ViewIsGone(ControlImageDisplay controlImageDisplay,string text) {
			MsgBox.Show(text);
			if(IsDisposed || controlImageDisplay.IsDisposed || controlImageDisplay.ViewSaved!=null) {//or something else was chosen while the message was there
				return;
			}
			controlImageDisplay.ClearObjects();
			FormImageFloat? formImageFloat=GetFloaterOf(controlImageDisplay);
			if(formImageFloat!=null) {
				formImageFloat.Close();
			}
			else if(controlImageDock.ControlImageDisplay_==controlImageDisplay) {
				SelectTreeNode1(null);
			}
			FillImageSelector(keepSelection:false);
			if(_apiScreenImages?.Question!=null) {
				_apiScreenImages.Ask(_apiScreenImages.Question,isAnew:true);//the list has it still when no event has told of it
			}
		}

		///<summary>What a display shows was changed by a later answer: what stands around it follows.</summary>
		private void ViewIsTaken(ControlImageDisplay controlImageDisplay) {
			SetTitle(controlImageDisplay,GetFloaterOf(controlImageDisplay));
			if(controlImageDisplay!=GetControlImageDisplaySelected()) {
				return;
			}
			if(controlImageDisplay.IsMountShowing()) {
				unmountedBar.SetObjects(controlImageDisplay.GetUmountedObjs());
				unmountedBar.SetColorBack(ColorOD.ToWpf(controlImageDisplay.GetMountShowing().ColorBack));
			}
			SetPanelNoteVisibility();
			SetUnmountedBarVisibility();
			LayoutControls();
			FillSignature();
		}

		///<summary>The signature's keys need the image's file. False while they are not here: they are computed in the background, and FillSignature is called again.</summary>
		private bool TryGetSignatureKeys(Document document) {
			if(_signatureKeys!=null && ImageRecords.IsSame(_signatureKeys.DocumentOf,document)) {
				return true;
			}
			int countSignatures=++_countSignatures;
			Document documentRead=document.Copy();
			Task.Run(() => {
				SignatureKeys signatureKeys=new SignatureKeys { DocumentOf=documentRead };
				try {
					signatureKeys.WithFile=ImageStore.GetHashString(documentRead,"");
					signatureKeys.WithoutFile=ImageStore.GetHashString(documentRead,"",includeFileInHash:false);
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					ApiLog.Write("The Images module: a signature was not checked: "+(ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
					signatureKeys.IsFailed=true;
				}
				ImagesInvoke(() => {
					if(countSignatures!=_countSignatures || !IsDocumentShowing() || GetDocumentShowing(0).DocNum!=documentRead.DocNum) {
						return;
					}
					_signatureKeys=signatureKeys;
					FillSignature();
				});
			});
			return false;
		}

		///<summary>As ImageStore.GetHashString. Through the API, once TryGetSignatureKeys has said that the keys are here.</summary>
		private string GetSignatureKey(Document document,bool includeFileInHash=true) {
			if(!IsReadThroughApi) {
				return ImageStore.GetHashString(document,_patFolder,includeFileInHash:includeFileInHash);
			}
			return includeFileInHash ? _signatureKeys!.WithFile : _signatureKeys!.WithoutFile;
		}

		///<summary>What the image analysis is doing with the image. Null when it was never sent.</summary>
		private PearlRequest? GetAnalysis(long docNum) {
			return IsReadThroughApi ? GetControlImageDisplaySelected()?.ViewShown?.GetAnalysis(docNum) : PearlRequests.GetOneByDocNum(docNum);
		}
		#endregion The chosen image or mount

		#region Actions
		///<summary>What the list shows in a category, for Print All: the number, the name of the file and the category. A mount has no DocNum.</summary>
		private List<Document> GetRowsOfCategory(long defNumCategory) {
			DataTable? table=_apiScreenImages?.Shown?.TableImages;
			return table==null ? new List<Document>() : table.Rows.Cast<DataRow>().Select(x => new Document {
				DocNum=PIn.Long(x["DocNum"].ToString()),DocCategory=PIn.Long(x["DocCategory"].ToString()),FileName=x[ImagesTable.COLUMN_FILE_NAME].ToString() }).Where(x => x.DocCategory==defNumCategory).ToList();
		}

		///<summary>What Print All in Category needs of each image: read once, behind a window that says so. Null when it could not be read, and that was shown, or somebody cancelled.</summary>
		private Dictionary<long,ImageViewData>? GetViewsToPrint(List<long> listDocNums) {
			Dictionary<long,ImageViewData> dictViews=new Dictionary<long,ImageViewData>();
			ApiException? exception=null;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Reading the images...");
			long patNum=_patient.PatNum;
			progressWin.ActionMain=() => {
				try {
					foreach(long docNum in listDocNums) {
						progressWin.CancellationToken.ThrowIfCancellationRequested();
						ImageViewData? imageViewData=ImageViewReads.Get(docNum,0,patNum);
						if(imageViewData==null) {
							continue;//deleted meanwhile
						}
						dictViews[docNum]=imageViewData;
						ImageFiles.GetBytes(imageViewData.Document!);
					}
				}
				catch(ApiException ex) {
					exception=ex;
				}
			};
			progressWin.ShowDialog();
			if(progressWin.IsCancelled) {
				return null;
			}
			if(exception!=null) {
				MessageBox.Show(Lan.g(this,"The images cannot be printed now.")+"\r\n"+exception.Message);
				return null;
			}
			return dictViews;
		}

		///<summary>The window of an image that was just taken. Cancel takes it back.</summary>
		private void ShowInfoOfNew(Document document) {
			FrmDocInfo frmDocInfo=new FrmDocInfo(_patient,document,isDocCreate:true);
			frmDocInfo.ShowDialog();
			if(frmDocInfo.IsDialogCancel) {
				DeleteDocument(false,false,document);
			}
			else {
				FillImageSelector(true);
			}
		}
		#endregion Actions
	}
}
