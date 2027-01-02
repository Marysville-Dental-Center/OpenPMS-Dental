#region using
using CodeBase;
using ImagingDeviceManager;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Threading;
using System.Windows.Forms;
#endregion using

namespace OpenPmsDental{
	///<summary>The Imaging Module.</summary>
	public partial class ControlImages : UserControl{
		#region Fields - Public
		public LayoutManagerForms LayoutManager=new LayoutManagerForms();
		#endregion Fields - Public

		#region Fields - Private
		///<summary>Color for drawing lines and text. This allows color selection to stay consistent for one session as the user switches images. Used for images and mounts. Each mount also internally stores its own colors, which cause this to change when loading a mount.</summary>
		private Color _colorFore=Color.Black;
		///<summary>Color for background of text. Only for images, not mounts (not sure why now. Maybe because that's pulled from the mount, whereas images don't have a field to pull from). Transparent (no background) can be selected and is supported.</summary>
		private Color _colorTextBack=Color.White;
		///<summary>One of these 3 states is active at any time.</summary>
		private EnumCropPanAdj _cropPanAdj;
		///<summary>If the draw toolbar is showing, then one of these 5 modes will be active.</summary>
		private EnumDrawMode _drawMode;
		private Family _familyCur=null;
		///<summary>Import Automatically, while it runs. Null otherwise.</summary>
		private FolderImport _folderImport;
		private FormLauncher _formLauncherVideo;
		///<summary>The camera session covering the module while it runs (IMG-P4b), or null.</summary>
		private ControlCameraSession _controlCameraSession;
		///<summary>The kind of camera session started last in this run: a photo mount definition's MountDefNum, 0 for quick photos, -1 when none
		///was started yet. The Camera button starts it when Setup's "Camera button opens" is "The last session used" (IMG-CAMBUTTON; then -1
		///starts the first photo mount, else quick photos).</summary>
		private long _mountDefNumCameraLast=-1;
		///<summary>The photo mount the running session made, 0 when it fills an existing one or takes quick photos. Removed again when the session
		///ends without a photo.</summary>
		private long _mountNumCameraCreated;
		///<summary>The borderless window holding the camera session on the whole monitor (F11), or null while it is in the module.</summary>
		private Form _formCameraFullScreen;
		private FrmPearlLayers _frmPearlLayers;
		private WpfControls.UI.ImageSelector imageSelector;
		///<summary>A list of the forms that are currently floating. Can be empty.  When a form is closed, it is removed from the list at FormImageFloat_FormClosed.</summary>
		private List<FormImageFloat> _listFormImageFloats=new List<FormImageFloat>();
		///<summary>The image viewer window a double-click opens. One window is reused. Null or disposed when none is open.</summary>
		private FormImageViewer _formImageViewer;
		///<summary>Each with the other image of a pair (ControlImageDisplay.OpenDocumentInViewer).</summary>
		private readonly List<FormImageViewer> _listFormImageViewersPair=new List<FormImageViewer>();
		///<summary>The Enhance window (IMG-P3b). One window, following the selection. Null or disposed when none is open.</summary>
		private FormImageEnhance _formImageEnhance;
		private bool _initializedOnStartup=false;
		///<summary>SPEED step 2: true while RefreshModuleData clears the last patient's image: the list is filled once, by RefreshModuleScreen, not when the image closes too.</summary>
		private bool _isImageSelectorFilledLater;
		///<summary>Gets set to true when acquiring so that the unmounted bar will show.  Once you click on an image in the tree, this is set back to false.</summary>
		private bool _isAcquiring;
		///<summary>Collapse is toggled with the triangle on the sizer.  Always starts out not collapsed.</summary>
		private bool _isTreeDockerCollapsed=false;
		///<summary>Collapsing while the mouse is down triggers another mouse move, so this prevents taking action on that phantom mouse move.</summary>
		private bool _isTreeDockerCollapsing=false;
		private Patient _patient=null;
		///<summary>Set with each RefreshModuleData, and that's where it's set if it doesn't yet exist.  For now, we are not using _patCur.ImageFolder, because we haven't tested whether it properly updates the patient object.  We don't want to risk using an outdated patient folder path.  And we don't want to waste time refreshing PatCur after every ImageStore.GetPatientFolder().</summary>
		private string _patFolder="";
		///<summary>Prevents too many security logs for this patient.</summary>
		private long _patNumLastSecurityLog=0;
		///<summary>For moving the splitter</summary>
		private Point _pointMouseDown=new Point(0,0);
		///<summary>Maintains same state for the entire session, even as user changes to different images. Does not control showing drawings for Pearl or any other external source.</summary>
		private bool _showDrawingsOD=true;
		///<summary>Maintains same state for the entire session, even as user changes to different images.</summary>
		private bool _showDrawingsPearl=true;
		///<summary>List of Pearl types that are toggled to display. Set by FrmPearlLayers. Maintains same state for the entire session, even as user changes to different images.</summary>
		private List<OpenPmsDentalBusiness.Pearl.EnumCategoryOD> _listPearlCategoriesShown=null;
		///<summary>Used to display Topaz signatures on Windows. Null when Topaz's software is not installed on this computer.</summary>
		private Control _sigBoxTopaz;
		///<summary>The invalid signature label's own text while it says that Topaz's software is not installed, else null.</summary>
		private string _textInvalidSigBeforeTopaz;
		///<summary>User can control width of tree.  This is stored as the 96dpi equivalent as float for conversion accuracy.  When tree is minimized, this doesn't change, allowing restoration to previous width.  It does not remember width between sessions.  Minimum 0, max 500.</summary>
		private float _widthTree96=228;
		private float _widthTree96StartDrag;
		private WpfControls.UI.UnmountedBar unmountedBar;
		private WpfControls.UI.WindowingSlider windowingSlider;
		private WpfControls.UI.ZoomSlider zoomSlider;
		private WpfControls.UI.ToolBar toolBarMain;
		#endregion Fields - Private

		///<summary>The pictures of the two image toolbars' ImageList by index (UI-9b-2, docs/port-notes/UI-9b.md): the purposes of today's
		///ImageIndex pictures in their order, as icons (ToolBarOD.SetImageListIcons), so a plug-in's button set by ImageIndex still shows the
		///same purpose. Index 7 is the Crop picture (its key was empty), 14 the scan document picture (the selector's document page).</summary>
		public static readonly EnumIcons[] ArrayIconsImageList=new EnumIcons[] {
			EnumIcons.PatSelect,EnumIcons.Print,EnumIcons.DeleteX,EnumIcons.Info,EnumIcons.Scan,EnumIcons.Import,EnumIcons.Paste,EnumIcons.Crop,
			EnumIcons.ZoomIn,EnumIcons.ZoomOut,EnumIcons.Hand,EnumIcons.Flip,EnumIcons.RotateL,EnumIcons.RotateR,EnumIcons.ImageSelectorDoc,
			EnumIcons.ScanPhoto,EnumIcons.ScanXray,EnumIcons.Copy,EnumIcons.ScanMulti,EnumIcons.Export,EnumIcons.ArrowsAll
		};

		///<summary>The pictures of the document tree's ImageList by index (UI-9b-2): today's eight pictures in their order, as icons. The tree
		///(WpfControls.UI.ImageSelector) draws its own icons; no code gave this list to a control, so it stays at its indexes for plug-ins and
		///any later tree. ImageListTree builds it at the current DPI.</summary>
		public static readonly EnumIcons[] ArrayIconsImageListTree=new EnumIcons[] {
			EnumIcons.UsbStick,EnumIcons.ImageSelectorFolder,EnumIcons.ImageSelectorDoc,EnumIcons.ImageSelectorXray,EnumIcons.ImageSelectorPhoto,
			EnumIcons.ImageSelectorFile,EnumIcons.ImageSelectorMount,EnumIcons.ImageSelectorFolderWeb
		};
		///<summary>The tree's list, owned here and disposed with the control; built again by ImageListTree when the DPI changes.</summary>
		private ImageList _imageListTree;

		///<summary>The tree's ImageList (UI-9b-2): ArrayIconsImageListTree at the 16 px slot of the current DPI, 16 at 100%, 24 at 150%, 32 at 200%.
		///Built again, and the old one disposed, when the scale has changed since the last call.</summary>
		public ImageList ImageListTree{
			get{
				_imageListTree=IconLibrary.GetImageListForSize(_imageListTree,ArrayIconsImageListTree,LayoutManager.Scale(16));
				return _imageListTree;
			}
		}

		#region Constructor
		public ControlImages(){
			Logger.LogToPath("Ctor",LogPath.Startup,LogPhase.Start);
			Logger.LogToPath("InitializeComponent",LogPath.Startup,LogPhase.Start);
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
			toolBarPaint.SetImageListIcons(ArrayIconsImageList);//UI-9b-2: the lists of icons, one for each toolbar
			toolBarDraw.SetImageListIcons(ArrayIconsImageList);
			Disposed+=(sender,e) => _imageListTree?.Dispose();
			_funcImportAutoSave=ImportAutoSave;
			_funcScanSave=(path,defNumCategory,patient) => ImageStore.Import(path,defNumCategory,patient);
			_funcScanSavePage=(bitmap,defNumCategory,imageType,patient) => ImageStore.Import(bitmap,defNumCategory,imageType,patient,doPrintHeading:imageType==ImageType.Radiograph);
			Disposed+=(sender,e) => _folderImport?.End(FolderImport.TEXT_LEFT);
			WatchDrawings();//MA-ROUTE-IMAGES
			Logger.LogToPath("InitializeComponent",LogPath.Startup,LogPhase.End);
			imageSelector=new WpfControls.UI.ImageSelector();
			elementHostImageSelector.Child=imageSelector;
			//imageSelector.ContextMenu=menuTree;
			imageSelector.MenuClick+=menuTree_Click2;
			imageSelector.AboveClicked+=(sender,num) => OpenComparison(num);
			imageSelector.DragDropImport+=imageSelector_DragDropImport;
			imageSelector.DraggedToCategory+=imageSelector_DraggedToCategory;
			imageSelector.ItemDoubleClick+=imageSelector_ItemDoubleClick;
			imageSelector.ItemReselected+=imageSelector_ItemReselected;
			imageSelector.SelectionChangeCommitted+=imageSelector_SelectionChangeCommitted;
			try {
				_sigBoxTopaz=TopazWrapper.GetTopaz();
				LayoutManager.Add(_sigBoxTopaz,panelNote);
				_sigBoxTopaz.Location=sigBox.Location;//new System.Drawing.Point(437,15);
				_sigBoxTopaz.Name="sigBoxTopaz";
				_sigBoxTopaz.Size=new System.Drawing.Size(362,79);
				_sigBoxTopaz.TabIndex=93;
				_sigBoxTopaz.Text="sigPlusNET1";
				_sigBoxTopaz.DoubleClick+=new System.EventHandler(this.sigBoxTopaz_DoubleClick);
				TopazWrapper.SetTopazState(_sigBoxTopaz,0);
			}
			catch (Exception ex){
				Logger.LogToPath("ControlImagesJ Ctor failed: "+ex.Message,LogPath.Startup,LogPhase.Unspecified);
			}
			unmountedBar=new WpfControls.UI.UnmountedBar();
			elementHostUnmountedBar.Child=unmountedBar;
			unmountedBar.HorizontalAlignment=System.Windows.HorizontalAlignment.Stretch;
			unmountedBar.VerticalAlignment=System.Windows.VerticalAlignment.Stretch;
			unmountedBar.EventClose+=unmountedBar_Close;
			unmountedBar.EventRefreshParent+=unmountedBar_RefreshParent;
			unmountedBar.EventRemount+=unmountedBar_Remount;
			unmountedBar.EventRetake+=unmountedBar_Retake;
			unmountedBar.FuncDeleteDocument=unmountedBar_DeleteDocument;
			InitRegroup();//FB-2b-2
			InitMountDrop();//IMG-VIEW2
			windowingSlider=new WpfControls.UI.WindowingSlider();
			elementHostWindowingSlider.Child=windowingSlider;
			windowingSlider.Width=154;
			windowingSlider.IsEnabled=false;
			windowingSlider.Scroll+=windowingSlider_Scroll;
			windowingSlider.ScrollComplete+=windowingSlider_ScrollComplete;
			zoomSlider=new WpfControls.UI.ZoomSlider();
			elementHostZoomSlider.Child=zoomSlider;
			zoomSlider.EventResetTranslation+=zoomSlider_EventResetTranslation;
			zoomSlider.EventZoomed+=zoomSlider_EventZoomed;
			toolBarMain=new WpfControls.UI.ToolBar();
			toolBarMain.FontSize=UiTheme.FontBody.SizeInPoints*96/72;//not that of its host, which the program's zoom enlarges too, beside LayoutTransform
			elementHostToolBarMain.Child=toolBarMain;
			//controlImageDock.Enter+=ControlImageDock_Enter;//doesn't work for clicking. Also, when user changes focus to OD, we don't necessarily need this to focus.
			controlImageDock.EventGotODFocus+=ControlImageDock_GotODFocus;
			controlImageDock.EventImageClosed+=ControlImageDock_ImageClosed;
			controlImageDock.EventButClicked+=DockOrFloat_EventButClicked;
			controlImageDock.EventWinPicked+=DockOrFloat_EventWinClicked;
			controlImageDock.EventPopFloater+=Docker_EventPopFloater;
			controlImageDock.FuncListFloaters=()=>_listFormImageFloats;
			OpenPmsDentalBusiness.Bridges.Pearl.EventRefreshDisplay+=pearl_EventRefreshDisplay;
			Logger.LogToPath("Ctor",LogPath.Startup,LogPhase.End);
		}
		#endregion Constructor

		#region Events
		///<summary>For Ctrl-P for select patient. Won't fire if handled instead by Adobe for print.</summary>
		[Browsable(false)]
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public event EventHandler<KeyEventArgs> EventKeyDown=null;
		#endregion

		#region Enums
		///<summary>ToolBarButton enumeration instead of strings. For all three toolBars combined. These are used much less than in the past and many of these are no longer used at all.</summary>
		private enum TB{
			Print,
			Delete,
			Info,
			Teeth,
			Enhance,
			Sign,
			//ScanDoc,
			//ScanMultiDoc,
			//ScanXRay,
			//ScanPhoto,
			//MountAcquire,
			Video,
			Import,
			Export,
			Copy,
			Paste,
			Forms,
			ZoomOne,
			Crop,
			Pan,
			Flip,
			RotateL,
			RotateR,
			Rotate180,
			Adj,
			Size,
			Unmount,
			DrawTool,
			Color,
			Text,
			Line,
			Pen,
			Polygon,
			Eraser,
			ChangeColor,
			EditPoints,
			Measure,
			SetScale,
			Filter,
			Close
		}

		#endregion Enums

		#region Methods - Public
		///<summary>Refreshes list from db, then fills the treeview.  Set keepSelection to true in order to keep the current selection active.</summary>
		public void FillImageSelector(bool keepSelection) {
			if(_patient==null) {
				imageSelector.ClearAll();
				return;
			}
			if(IsReadThroughApi) {
				FillImageSelectorRouted(keepSelection);
				return;
			}
			int scrollVal=imageSelector.ScrollValue;
			List<Def> listDefsImageCats=Defs.GetDefsForCategory(DefCat.ImageCats,true);
			imageSelector.SetCategories(listDefsImageCats);
			DataSet dataSet=Documents.RefreshForPatient(_patient.PatNum,PrefC.GetBool(PrefName.ImagingOrderDescending));
			imageSelector.SetData(_patient,dataSet.Tables["DocumentList"],keepSelection,_patFolder);
			imageSelector.LoadExpandedPrefs();
			if(keepSelection){
				imageSelector.ScrollValue=scrollVal;
			}
		}

		///<summary>Also does LayoutToolBars. Doesn't do much, be we want to have one for each module.</summary>
		public void InitializeOnStartup(){
			if(_initializedOnStartup) {
				return;
			}
			_initializedOnStartup=true;
			LayoutToolBars();
		}

		///<summary>Key down from FormOpenDental is passed in to allow some keys to work here.  As long as this module is open, all key down events are sent here.</summary>
		public void ControlImages_KeyDown(Keys keys){
			if(_controlCameraSession!=null){
				return;//the camera session covers the module and takes its own keys (IMG-P4b)
			}
			if(_formLauncherVideo!=null && !_formLauncherVideo.IsNullDisposedOrNotVis()){
				_formLauncherVideo.MethodGetVoid("Parent_KeyDown",keys);
			}
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay!=null){
				controlImageDisplay.Parent_KeyDown(keys);
			}
		}
		
		///<summary>Layout the Main and Paint toolbars.</summary>
		public void LayoutToolBars() {
			toolBarMain.Clear();
			WpfControls.UI.ContextMenu contextMenuPrint=new WpfControls.UI.ContextMenu();
			contextMenuPrint.Add(new WpfControls.UI.MenuItem(Lan.g(this,"Print All in Category"),ToolBarPrintCategory));
			toolBarMain.Add(Lan.g(this,"Print"),ToolBarPrint_Click,WpfControls.UI.EnumIcons.Print,tag:TB.Print.ToString(),toolBarButtonStyle:WpfControls.UI.ToolBarButtonStyle.DropDownButton,contextMenuDropDown:contextMenuPrint);
			toolBarMain.Add(Lan.g(this,"Delete"),ToolBarDelete_Click,WpfControls.UI.EnumIcons.DeleteX,tag:TB.Delete.ToString());
			toolBarMain.Add(Lan.g(this,"Info"),ToolBarInfo_Click,WpfControls.UI.EnumIcons.Info,tag:TB.Info.ToString());
			toolBarMain.Add(Lan.g(this,"Enhance"),ToolBarEnhance_Click,WpfControls.UI.EnumIcons.Image,tag:TB.Enhance.ToString(),toolTipText:Lan.g(this,"Brightness, contrast, filters and presets of the selected image (A)"));
			toolBarMain.Add(Lan.g(this,"Teeth"),ToolBarTeeth_Click,WpfControls.UI.EnumIcons.Chart32G,tag:TB.Teeth.ToString(),toolTipText:Lan.g(this,"Change the teeth of the selected image (T)"));
			toolBarMain.Add(Lan.g(this,"Sign"),ToolBarSign_Click,tag:TB.Sign.ToString());
			toolBarMain.AddSeparator();
			toolBarMain.Add(Lan.g(this,"Scan:"),null);
			toolBarMain.Add("",ToolBarScanDoc_Click,WpfControls.UI.EnumIcons.ImageSelectorDoc,toolTipText:Lan.g(this,"Scan Document"));
			toolBarMain.Add("",ToolBarScanMulti_Click,WpfControls.UI.EnumIcons.ScanMulti,toolTipText:Lan.g(this,"Scan Multi-Page Document"));
			toolBarMain.Add("",ToolBarScanXRay_Click,WpfControls.UI.EnumIcons.ScanXray,toolTipText:Lan.g(this,"Scan Radiograph"));
			toolBarMain.Add("",ToolBarScanPhoto_Click,WpfControls.UI.EnumIcons.ScanPhoto,toolTipText:Lan.g(this,"Scan Photo"));
			toolBarMain.AddSeparator();
			toolBarMain.Add(Lan.g(this,"Mount / Acquire"),ToolBarMountAcquire_Click,WpfControls.UI.EnumIcons.Acquire,toolTipText:Lan.g(this,"Create Mount and/or Acquire from device"));
			//IMG-P4b: Camera replaces Video. The button starts what Setup's "Camera button opens" says (IMG-CAMBUTTON); its arrow lists the photo mounts, Quick photos and the
			//Video window (camera settings and Learn until IMG-P4e). The list is filled when it opens.
			WpfControls.UI.ContextMenu contextMenuCamera=new WpfControls.UI.ContextMenu();
			contextMenuCamera.Opened+=contextMenuCamera_Opened;
			FillCameraMenu(contextMenuCamera,new List<MountDef>());
			toolBarMain.Add(Lan.g(this,"Camera"),ToolBarCamera_Click,WpfControls.UI.EnumIcons.Video,WpfControls.UI.ToolBarButtonStyle.DropDownButton,
				Lan.g(this,"Intraoral camera: photo series, quick photos (Ctrl+Shift+P)"),contextMenuCamera);
			toolBarMain.AddSeparator();
			WpfControls.UI.ContextMenu contextMenuImport = new WpfControls.UI.ContextMenu();
			contextMenuImport.Add(new WpfControls.UI.MenuItem(Lan.g(this,"Import Automatically"),ToolBarImportAuto));
			//toolStripMenuItem.ToolTipText="Import files as they are created in a folder.";//todo? no tooltip available for menus
			WpfControls.UI.ToolBarButtonStyle buttonStyle=WpfControls.UI.ToolBarButtonStyle.DropDownButton;
			toolBarMain.Add(Lan.g(this,"Import"),ToolBarImport_Click,WpfControls.UI.EnumIcons.Import,buttonStyle,Lan.g(this,"Import From File"),contextMenuImport);
			WpfControls.UI.ContextMenu contextMenuExport = new WpfControls.UI.ContextMenu();
			contextMenuExport.Add(new WpfControls.UI.MenuItem(Lan.g(this,"Move to Patient..."),ToolBarMoveToPatient));
			contextMenuExport.Add(new WpfControls.UI.MenuItem(Lan.g(this,"Export TIFF"),ToolBarExportTIFF));
			toolBarMain.Add(Lan.g(this,"Export"),ToolBarExport_Click,WpfControls.UI.EnumIcons.Export,WpfControls.UI.ToolBarButtonStyle.DropDownButton,Lan.g(this,"Export to File"),contextMenuExport,TB.Export.ToString());
			WpfControls.UI.ContextMenu contextMenuCopy=new WpfControls.UI.ContextMenu();
			contextMenuCopy.Add(new WpfControls.UI.MenuItem(Lan.g(this,"Copy"),ToolBarCopy_Click));
			contextMenuCopy.Add(new WpfControls.UI.MenuItem(Lan.g(this,"Copy without drawings"),ToolBarCopyWithoutDrawings_Click));
			toolBarMain.Add(Lan.g(this,"Copy"),ToolBarCopy_Click,WpfControls.UI.EnumIcons.Copy,WpfControls.UI.ToolBarButtonStyle.DropDownButton,Lan.g(this,"Copy displayed image to clipboard"),contextMenuCopy,TB.Copy.ToString());
			toolBarMain.Add(Lan.g(this,"Paste"),ToolBarPaste_Click,WpfControls.UI.EnumIcons.Paste,toolTipText:Lan.g(this,"Paste From Clipboard"));
			AddShareButtons();
			WpfControls.UI.ContextMenu contextMenuForms = new WpfControls.UI.ContextMenu();
			bool isFormsServed=OpenPmsDentalBusiness.Api.ImagesArea.PracticeFiles.IsServed(OpenPmsDentalBusiness.Api.ImagesArea.PracticeFolder.Forms);
			string formDir=isFormsServed ? "" : FileAtoZ.CombinePaths(ImageStore.GetPreferredAtoZpath(),"Forms");
			if(isFormsServed) {
				FillMenuForms(contextMenuForms);
			}
			else if(CloudStorage.IsCloudStorage) {
				//Running this asynchronously to not slowdown start up time.
				ODThread odThreadTemplate=new ODThread((o) => {
					List<string> listFiles=CloudStorage.ListFolderContents(formDir);
					foreach(string fileName in listFiles) {
						if(InvokeRequired) {
							Invoke((Action)delegate () {
								contextMenuForms.Add(Path.GetFileName(fileName),new System.Windows.RoutedEventHandler(menuForms_Click));
							});
						}
					}
				});
				//Swallow all exceptions and allow thread to exit gracefully.
				odThreadTemplate.AddExceptionHandler(new ODThread.ExceptionDelegate((Exception ex) => { }));
				odThreadTemplate.Start(true);
			}
			else {//Not cloud
				if(Directory.Exists(formDir)) {
					DirectoryInfo dirInfo=new DirectoryInfo(formDir);
					FileInfo[] fileInfos=dirInfo.GetFiles();
					for(int i=0;i<fileInfos.Length;i++) {
						if(Documents.IsAcceptableFileName(fileInfos[i].FullName)) {
							contextMenuForms.Add(fileInfos[i].Name,menuForms_Click);
						}
					}
				}
			}
			if(!contextMenuForms.HasItems && !isFormsServed && !CloudStorage.IsCloudStorage) {//those two fill it a moment later
				contextMenuForms=null;
			}
			toolBarMain.Add(Lan.g(this,"Forms"),ToolBarForms_Click,toolBarButtonStyle:WpfControls.UI.ToolBarButtonStyle.DropDownButton,contextMenuDropDown:contextMenuForms);
			WpfControls.ProgramL.LoadToolBar(toolBarMain,EnumToolBar.ImagingModule,ToolBarProgram_Click);
			if(_listPearlCategoriesShown is null){//happens once on startup
				if(Programs.IsEnabled(ProgramName.Pearl)){
					long programNum=Programs.GetProgramNum(ProgramName.Pearl);
					ProgramProperty programProperty=ProgramProperties.GetFirstOrDefault(x => x.ProgramNum==programNum && x.PropertyDesc=="Show Pearl annotations by default");
					if(programProperty==null) {
						_listPearlCategoriesShown=new List<OpenPmsDentalBusiness.Pearl.EnumCategoryOD>();
					}
					else{
						//Add all categories to list except tooth parts.
						_listPearlCategoriesShown=OpenPmsDentalBusiness.Bridges.Pearl.GetAllCategoryODsExceptToothParts();
					}
				}
				else{
					_listPearlCategoriesShown=new List<OpenPmsDentalBusiness.Pearl.EnumCategoryOD>();
				}
			}
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(!(controlImageDisplay is null)){
				controlImageDisplay.SetShowDrawings(_showDrawingsOD,_showDrawingsPearl,_listPearlCategoriesShown);
			}
			//ToolbarPaint-------------------------------------------------------------------------------------
			#region toolbarPaint
			toolBarPaint.Buttons.Clear();
			ODToolBarButton button;
			toolBarPaint.Buttons.Add(new ODToolBarButton(Lan.g(this,"Fit 1"),-1,Lan.g(this,"Zoom to fit one image"),TB.ZoomOne));
			toolBarPaint.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			button=new ODToolBarButton(Lan.g(this,"Crop"),EnumIcons.Crop,"",TB.Crop);
			button.Style=ODToolBarButtonStyle.ToggleButton;
			toolBarPaint.Buttons.Add(button);
			if(_cropPanAdj==EnumCropPanAdj.Crop){
				toolBarPaint.Buttons[TB.Crop.ToString()].IsTogglePushed=true;
			}
			button=new ODToolBarButton(Lan.g(this,"Pan"),EnumIcons.Hand,"",TB.Pan);
			button.Style=ODToolBarButtonStyle.ToggleButton;
			toolBarPaint.Buttons.Add(button);
			if(_cropPanAdj==EnumCropPanAdj.Pan){
				toolBarPaint.Buttons[TB.Pan.ToString()].IsTogglePushed=true;
			}
			button=new ODToolBarButton(Lan.g(this,"Adj"),EnumIcons.ArrowsAll,Lan.g(this,"Adjust position"),TB.Adj);
			button.Style=ODToolBarButtonStyle.ToggleButton;
			toolBarPaint.Buttons.Add(button);
			if(_cropPanAdj==EnumCropPanAdj.Adj){
				toolBarPaint.Buttons[TB.Adj.ToString()].IsTogglePushed=true;
			}
			toolBarPaint.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			toolBarPaint.Buttons.Add(new ODToolBarButton(Lan.g(this,"Size/Rotation"),-1,Lan.g(this,"Set Size and Rotation"),TB.Size));
			toolBarPaint.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			toolBarPaint.Buttons.Add(new ODToolBarButton(Lan.g(this,"FlipH"),EnumIcons.Flip,Lan.g(this,"Flip Horizontally"),TB.Flip));
			toolBarPaint.Buttons.Add(new ODToolBarButton(Lan.g(this,"-90"),EnumIcons.RotateL,Lan.g(this,"Rotate Left"),TB.RotateL));
			toolBarPaint.Buttons.Add(new ODToolBarButton(Lan.g(this,"+90"),EnumIcons.RotateR,Lan.g(this,"Rotate Right"),TB.RotateR));
			toolBarPaint.Buttons.Add(new ODToolBarButton(Lan.g(this,"180"),-1,Lan.g(this,"Rotate 180"),TB.Rotate180));
			toolBarPaint.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			toolBarPaint.Buttons.Add(new ODToolBarButton(Lan.g(this,"Draw"),-1,Lan.g(this,"Lines and text"),TB.DrawTool));
			toolBarPaint.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			toolBarPaint.Buttons.Add(new ODToolBarButton(Lan.g(this,"Unmount"),-1,Lan.g(this,"Move selected image to unmounted area"),TB.Unmount));
			toolBarPaint.Invalidate();
			#endregion toolbarPaint
			UpdateToolbarButtons();
		}

		///<summary>Layout the Draw toolbar only.</summary>
		public void LayoutToolBarDraw() {
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return;
			}
			controlImageDisplay.ColorFore=_colorFore;
			controlImageDisplay.ColorTextBack=_colorTextBack;
			controlImageDisplay.SetShowDrawings(_showDrawingsOD,_showDrawingsPearl,_listPearlCategoriesShown);
			Bitmap bitmapColor=new Bitmap(22,22);//no using. Pass bitmap to toolbar, which will handle disposing the old one.
			using Graphics g=Graphics.FromImage(bitmapColor);
			g.SmoothingMode=SmoothingMode.HighQuality;
			if(_colorTextBack.ToArgb()==Color.Transparent.ToArgb()){
				if(IsMountShowing()){
					g.Clear(GetMountShowing().ColorBack);
				}
				else{
					//There is no background color for images
					g.Clear(Color.White);
				}
			}
			else{
				g.Clear(_colorTextBack);
			}
			using SolidBrush solidBrush=new SolidBrush(_colorFore);
			RectangleF rectangleF=new RectangleF(0,0,22,22);
			StringFormat stringFormat=new StringFormat();
			stringFormat.Alignment=StringAlignment.Center;
			stringFormat.LineAlignment=StringAlignment.Center;
			Font font=new Font(UiTheme.FontFamilyName,LayoutManager.ScaleF(12),FontStyle.Bold);//A size no role has: the token family (UI-2a-5).
			g.DrawString("A",font,solidBrush,rectangleF,stringFormat);
			stringFormat.Dispose();
			//Toolbar itself------------------------------------------------------------------------
			toolBarDraw.Buttons.Clear();
			ODToolBarButton button;
			button=new ODToolBarButton(Lan.g(this,"Color"),-1,"",TB.Color);
			button.Style=ODToolBarButtonStyle.ToggleButton;
			button.Bitmap=bitmapColor;
			toolBarDraw.Buttons.Add(button);
			//toolBarDraw.Buttons[TB.Color.ToString()].Bitmap=bitmapColor;
			button=new ODToolBarButton(Lan.g(this,"Text"),-1,"",TB.Text);
			button.Style=ODToolBarButtonStyle.ToggleButton;
			toolBarDraw.Buttons.Add(button);
			if(_drawMode==EnumDrawMode.Text){
				toolBarDraw.Buttons[TB.Text.ToString()].IsTogglePushed=true;
			}
			button=new ODToolBarButton(Lan.g(this,"Pen"),-1,"",TB.Pen);
			button.Style=ODToolBarButtonStyle.ToggleButton;
			toolBarDraw.Buttons.Add(button);
			if(_drawMode==EnumDrawMode.Pen){
				toolBarDraw.Buttons[TB.Pen.ToString()].IsTogglePushed=true;
			}
			button=new ODToolBarButton(Lan.g(this,"Line"),-1,"",TB.Line);
			button.Style=ODToolBarButtonStyle.ToggleButton;
			toolBarDraw.Buttons.Add(button);
			if(_drawMode==EnumDrawMode.Line){
				toolBarDraw.Buttons[TB.Line.ToString()].IsTogglePushed=true;
			}
			button=new ODToolBarButton(Lan.g(this,"Polygon"),-1,"",TB.Polygon);
			button.Style=ODToolBarButtonStyle.ToggleButton;
			toolBarDraw.Buttons.Add(button);
			if(_drawMode==EnumDrawMode.Polygon){
				toolBarDraw.Buttons[TB.Polygon.ToString()].IsTogglePushed=true;
			}
			toolBarDraw.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			if(_drawMode==EnumDrawMode.Line
				|| _drawMode==EnumDrawMode.LineEditPoints
				|| _drawMode==EnumDrawMode.LineMeasure
				|| _drawMode==EnumDrawMode.LineSetScale)
			{
				button=new ODToolBarButton(Lan.g(this,"Edit Points"),-1,"",TB.EditPoints);
				button.Style=ODToolBarButtonStyle.ToggleButton;
				toolBarDraw.Buttons.Add(button);
				button=new ODToolBarButton(Lan.g(this,"Measure"),-1,"",TB.Measure);
				button.Style=ODToolBarButtonStyle.ToggleButton;
				toolBarDraw.Buttons.Add(button);
				button=new ODToolBarButton(Lan.g(this,"Set Scale"),-1,"",TB.SetScale);
				button.Style=ODToolBarButtonStyle.ToggleButton;
				toolBarDraw.Buttons.Add(button);
				toolBarDraw.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			}
			if(_drawMode==EnumDrawMode.LineEditPoints){
				toolBarDraw.Buttons[TB.EditPoints.ToString()].IsTogglePushed=true;
			}
			if(_drawMode==EnumDrawMode.LineMeasure){
				toolBarDraw.Buttons[TB.Measure.ToString()].IsTogglePushed=true;
			}
			if(_drawMode==EnumDrawMode.LineSetScale){
				toolBarDraw.Buttons[TB.SetScale.ToString()].IsTogglePushed=true;
			}
			button=new ODToolBarButton(Lan.g(this,"Eraser"),-1,"",TB.Eraser);
			button.Style=ODToolBarButtonStyle.ToggleButton;
			toolBarDraw.Buttons.Add(button);
			if(_drawMode==EnumDrawMode.Eraser){
				toolBarDraw.Buttons[TB.Eraser.ToString()].IsTogglePushed=true;
			}
			button=new ODToolBarButton(Lan.g(this,"Change Color"),-1,"",TB.ChangeColor);
			button.Style=ODToolBarButtonStyle.ToggleButton;
			toolBarDraw.Buttons.Add(button);
			if(_drawMode==EnumDrawMode.ChangeColor){
				toolBarDraw.Buttons[TB.ChangeColor.ToString()].IsTogglePushed=true;
			}
			button=new ODToolBarButton(Lan.g(this,"Filter"),-1,"",TB.Filter);
			toolBarDraw.Buttons.Add(button);
			toolBarDraw.Buttons.Add(new ODToolBarButton(ODToolBarButtonStyle.Separator));
			toolBarDraw.Buttons.Add(new ODToolBarButton(Lan.g(this,"Close"),-1,"",TB.Close));
			toolBarDraw.Invalidate();
		}
		
		///<summary></summary>
		public void ModuleSelected(long patNum,long docNum=0){
			if(IsReadThroughApi) {
				ImagesAsk(patNum,docNum);
				ModuleSelectedEnd(patNum,docNum);
				return;
			}
			try {
				RefreshModuleData(patNum);
			}
			catch(Exception ex) {
				FriendlyException.Show(Lan.g(this,"Error accessing images."),ex);
			}
			if(_patient!=null && _patient.PatStatus==PatientStatus.Deleted) {
				FillImageSelector(false);//not the last patient's list behind the message
				MsgBox.Show("Selected patient has been deleted by another workstation.");
				PatientL.RemoveFromMenu(_patient.PatNum);
				GlobalFormOpenDental.PatientSelected(new Patient(),false);
				try {
					RefreshModuleData(0);
				}
				catch(Exception ex) {//Exception should never get thrown because RefreshModuleData() will return when PatNum is zero.
					FriendlyException.Show(Lan.g(this,"Error accessing images."),ex);
				}
			}
			if(_patient!=null && _patient.PatStatus==PatientStatus.Archived && !Security.IsAuthorized(EnumPermType.ArchivedPatientSelect,suppressMessage:true)) {
				GlobalFormOpenDental.PatientSelected(new Patient(),false);
				try {
					RefreshModuleData(0);
				}
				catch(Exception ex) {//Exception should never throw because RefreshModuleData() will return when PatNum is zero.
					FriendlyException.Show(Lan.g(this,"Error accessing images."),ex);
				}
			}
			RefreshModuleScreen();
			if(docNum!=0) {
				SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Document,docNum));
			}
			ModuleSelectedEnd(patNum,docNum);
		}

		private void ModuleSelectedEnd(long patNum,long docNum) {
			float scaleZoom=LayoutManager.ScaleMyFont();
			imageSelector.LayoutTransform=new System.Windows.Media.ScaleTransform(scaleZoom,scaleZoom);
			windowingSlider.LayoutTransform=new System.Windows.Media.ScaleTransform(scaleZoom,scaleZoom);
			zoomSlider.LayoutTransform=new System.Windows.Media.ScaleTransform(scaleZoom,scaleZoom);
			toolBarMain.LayoutTransform=new System.Windows.Media.ScaleTransform(scaleZoom,scaleZoom);
			unmountedBar.LayoutTransform=new System.Windows.Media.ScaleTransform(scaleZoom,scaleZoom);
			Plugins.HookAddCode(this,"ContrImages.ModuleSelected_end",patNum,docNum);
		}
		
		///<summary></summary>
		public void ModuleUnselected(){
			ImportAutoEnd(FolderImport.TEXT_LEFT);
			_controlCameraSession?.End(isModuleLeft:true);//leaving the Imaging module releases the camera
			SettleDrawings();//MA-ROUTE-IMAGES: what was drawn is stored, or the user is asked, before the module is left
			controlImageDock.ControlImageDisplay_?.StopVideo();//and stops a video playing in it (floaters keep theirs)
			if(IsReadThroughApi && _apiScreenImages!=null) {//READS-IMAGES: the next time is an opening again, of whomever, and nothing of this patient shows until then
				ImagesClear();
			}
			_familyCur=null;
			//We will not close any undocked floaters here.
			//So _listFormImageFloats remains valid and still has all the floaters in it, even when we are in the Chart module. 
			//In CloseFloaters below, we close the floaters when changing patients.
			_patNumLastSecurityLog=0;//Clear out the last pat num so that a security log gets entered that the module was "visited" or "refreshed".
			Plugins.HookAddCode(this,"ContrImages.ModuleUnselected_end");
		}

		///<summary>Called when changing patients by any means.  Closes the undocked floating image windows.</summary>
		public void CloseFloaters(){
			//The camera session belongs to the previous patient: it ends (its photos are saved already).
			_controlCameraSession?.End(isPatientChange:true);
			ImportAutoEnd(FolderImport.TEXT_LEFT);//the files of the folder are that patient's too
			for(int i=_listFormImageFloats.Count-1;i>=0;i--){//go backwards
				if(!_listFormImageFloats[i].IsDisposed){
					_listFormImageFloats[i].Close();//remove gets handled automatically here
				}
			}
			//The image viewer window shows the previous patient's image too, and the Enhance window would change it.
			if(_formImageViewer!=null && !_formImageViewer.IsDisposed){
				_formImageViewer.Close();
			}
			_listFormImageViewersPair.FindAll(x => !x.IsDisposed).ForEach(x => x.Close());
			_listFormImageViewersPair.Clear();
			if(_formImageEnhance!=null && !_formImageEnhance.IsDisposed){
				_formImageEnhance.Close();
			}
		}

		///<summary>Launches a new floater. Does not reuse any existing floater or dock. Pass in an existing controlImageDisplay that already has an image in it. This is used when popping a dock to a floater. </summary>
		private void LaunchFloater(ControlImageDisplay controlImageDisplay,int x,int y,int w,int h,bool isMin=false,bool isMax=false){
			//controlImageDisplay is already filled, which means the rest of the module is also already set up properly with the correct patient, etc.
			FormImageFloat formImageFloat=new FormImageFloat();
			formImageFloat.IsImageFloatSelected=true;
			formImageFloat.FuncListFloaters=()=>_listFormImageFloats;
			formImageFloat.FuncDockedTitle=()=>controlImageDock.Text;
			formImageFloat.SetControlImageDisplay(controlImageDisplay);
			SetTitle(controlImageDisplay,formImageFloat);
			formImageFloat.Activated +=FormImageFloat_Activated;
			formImageFloat.FormClosed += FormImageFloat_FormClosed;
			formImageFloat.EventButClicked+=DockOrFloat_EventButClicked;
			formImageFloat.EventWinPicked+=DockOrFloat_EventWinClicked;
			_listFormImageFloats.Add(formImageFloat);
			formImageFloat.Show();//triggers Activated, then imageSelector.SetSelected 
			//Note: Must use Bounds here. Using DesktopBounds makes it shift off by about 200px.
			formImageFloat.Bounds=new Rectangle(x,y,w,h);
			//formImageFloat.RestoreBounds=new Rectangle(x,y,w,h);//can only get
			if(isMax){
				formImageFloat.WindowState=FormWindowState.Maximized;
			}
			formImageFloat.Bounds=new Rectangle(x,y,w,h);//#2
			//the above line can trigger a resize due to dpi change, so once more:
			formImageFloat.Bounds=new Rectangle(x,y,w,h);//#3
			Point pointMousePosDesktop=Cursor.Position;//variable is for debugging
			//Point pointMouseDownLocal=formImageFloat.PointToClient(pointMousePosDesktop);
			//Point pointMouseScreen=formImageFloat.PointToScreen(pointMouseDownLocal);
			//Must use DesktopBounds below because that's how base does it.
			formImageFloat.SimulateMouseDown(pointMousePosDesktop,formImageFloat.DesktopBounds);
			controlImageDisplay.SetZoomSliderToFit();
			NodeTypeAndKey nodeTypeAndKey=controlImageDisplay.GetNodeTypeAndKey();
			controlImageDock.SetControlImageDisplay(null);//this unfortunately clears the selected item in the image selector
			//controlImageDisplay.ClearObjects();
			//SelectTreeNode must come before Show. Must come after bounds are set for the zoom to be correct.
			SelectTreeNode1(nodeTypeAndKey);
			if(isMin){
				formImageFloat.WindowState=FormWindowState.Minimized;
			}
		}

		///<summary>Launches a new floater. Does not reuse any existing floater or dock. This is used from Chart module when double clicking on a thumbnail.</summary>
		public void LaunchFloaterFromChart(long patNum,long docNum,long mountNum,Patient patient=null){//patient: as the caller shows it, for images read through the OpenPMS API
			ControlImageDisplay controlImageDisplay=CreateControlImageDisplay();
			if(IsReadThroughApi) {
				if(_patient==null || _patient.PatNum!=patNum) {
					_familyCur=null;
					_patient=patient??new Patient { PatNum=patNum };
				}
			}
			else {
				_familyCur=Patients.GetFamily(patNum);
				_patient=_familyCur.GetPatient(patNum);
			}
			_patFolder="";//not the last patient's when this one's cannot be used, which throws
			if(!IsReadThroughApi) {
				_patFolder=ImageStore.GetPatientFolder(_patient,ImageStore.GetPreferredAtoZpath());
			}
			controlImageDisplay.PatientCur=_patient;
			controlImageDisplay.PatFolder=_patFolder;
			controlImageDisplay.ZoomSliderValue=zoomSlider.Value;
			controlImageDisplay.DidLaunchFromChartModule=true;
			FormImageFloat formImageFloat=new FormImageFloat();
			formImageFloat.IsImageFloatSelected=true;
			formImageFloat.FuncListFloaters=()=>_listFormImageFloats;
			formImageFloat.FuncDockedTitle=()=>controlImageDock.Text;
			formImageFloat.Activated +=FormImageFloat_Activated;
			formImageFloat.FormClosed += FormImageFloat_FormClosed;
			formImageFloat.EventButClicked+=DockOrFloat_EventButClicked;
			formImageFloat.EventWinPicked+=DockOrFloat_EventWinClicked;
			_listFormImageFloats.Add(formImageFloat);
			System.Windows.Forms.Screen[] screenArray=System.Windows.Forms.Screen.AllScreens;
			Size size=new Size();
			Point location=new Point();
			if(screenArray.Length==1){
				System.Windows.Forms.Screen screen=screenArray[0];
				//show on this screen.
				//I would rather calculate the ratio of the image so that I can make the window the same size.
				//But to do that, I would need to load the bitmap, rotate as needed, and then do the calc.  Maybe later.
				//So make it square, about 50% of height. Push it to the right.  They can resize.
				size=new Size(screen.WorkingArea.Height/2,screen.WorkingArea.Height/2);
				location=new Point(screen.WorkingArea.Right-size.Width,screen.WorkingArea.Top+screen.WorkingArea.Height/4);//centered up and down
				formImageFloat.SetDesktopBounds(location.X,location.Y,size.Width,size.Height);
			}
			else{
				//show on other screen, maximized
				System.Windows.Forms.Screen screen=screenArray[0];
				if(screen==System.Windows.Forms.Screen.FromControl(this)){
					screen=screenArray[1];
				}
				//set a moderate size in case they unmaximize
				size=new Size(screen.WorkingArea.Width/2,screen.WorkingArea.Height/2);
				location=new Point(screen.WorkingArea.Left+screen.WorkingArea.Width/4,screen.WorkingArea.Top+screen.WorkingArea.Height/4);//centered
				//but set the size to the full screen so that the zoom will be correct.
				formImageFloat.SetDesktopBounds(screen.WorkingArea.X,screen.WorkingArea.Y,screen.WorkingArea.Width,screen.WorkingArea.Height);
			}
			NodeTypeAndKey nodeTypeAndKey=null;
			if(docNum>0){
				nodeTypeAndKey=new NodeTypeAndKey(EnumImageNodeType.Document,docNum);
			}
			if(mountNum>0){
				nodeTypeAndKey=new NodeTypeAndKey(EnumImageNodeType.Mount,mountNum);
			}
			controlImageDisplay.ClearObjects();
			if(IsReadThroughApi) {//the window is there at once, and filled when the answer is
				formImageFloat.SetControlImageDisplay(controlImageDisplay);
				controlImageDisplay.AskView(nodeTypeAndKey,GetCategoryInList(nodeTypeAndKey));
				SelectTreeNode1(nodeTypeAndKey,isChartModuleFloater:true);
			}
			//Set _mountShowing prior to SelectTreeNode2() to avoid UE when _mountShowing is null.
			else if(!SetDocumentOrMount(nodeTypeAndKey,controlImageDisplay)){
				_listFormImageFloats.Remove(formImageFloat);//it was said; no empty window
				controlImageDisplay.Dispose();
				formImageFloat.Dispose();
				return;
			}
			else {
				//SelectTreeNode must come before Show. Must come after bounds are set for the zoom to be correct.
				controlImageDisplay.SelectTreeNode2(nodeTypeAndKey);//must come before Show, but after bounds set.
				formImageFloat.SetControlImageDisplay(controlImageDisplay);
				SelectTreeNode1(nodeTypeAndKey,isChartModuleFloater:true);
			}
			formImageFloat.Show();//triggers Activated, then imageSelector.SetSelected
			formImageFloat.SetDesktopBounds(location.X,location.Y,size.Width,size.Height);//#2
			//the above line can trigger a resize due to dpi change, so once more:
			formImageFloat.SetDesktopBounds(location.X,location.Y,size.Width,size.Height);//#3
			if(screenArray.Length>1){
				formImageFloat.WindowState=FormWindowState.Maximized;
			}
			formImageFloat.ControlImageDisplay_.SetZoomSliderToFit();
		}

		///<summary>Fired when user clicks on tree and also for automated selection that's not by mouse, such as image import, image paste, etc.  Can pass in NULL to clear the image.  localPathImported will be set only if using Cloud storage and an image was imported.  We want to use the local version instead of re-downloading what was just uploaded.  nodeObjTag does not need to be ref to same object, but must match type and priKey.</summary>
		public void SelectTreeNode1(NodeTypeAndKey nodeTypeAndKey,string localPathImportedCloud="",bool isChartModuleFloater=false) {
			if(IsReadThroughApi && !_isSelectingNow) {
				if(IsImage(nodeTypeAndKey)) {
					SelectRouted(nodeTypeAndKey,isChartModuleFloater);
					return;
				}
				_controlImageDisplayChosen=null;
			}
			//Select the node always, but perform additional tasks when necessary (i.e. load an image, or mount).	
			if(nodeTypeAndKey!=null && nodeTypeAndKey.NodeType!=EnumImageNodeType.None){	
				imageSelector.SetSelected(nodeTypeAndKey.NodeType,nodeTypeAndKey.PriKey);//this is redundant when user is clicking, but harmless 
			}
			ControlImageDisplay controlImageDisplay=null;
			if(controlImageDock.ControlImageDisplay_!=null && controlImageDock.ControlImageDisplay_.GetNodeTypeAndKey().IsMatching(nodeTypeAndKey) && !isChartModuleFloater) {//Ignore Image Module Dock if launching a floater in Chart Module
				//The one we want is docked
				controlImageDisplay=controlImageDock.ControlImageDisplay_;
				controlImageDock.Select();
				ControlImageDock_GotODFocus(controlImageDock,new EventArgs());//This enables toolbar buttons, etc
			}
			FormImageFloat formImageFloat=null;
			if(controlImageDisplay==null){
				formImageFloat=_listFormImageFloats.FirstOrDefault(x=>x.ControlImageDisplay_.GetNodeTypeAndKey().IsMatching(nodeTypeAndKey));
				if(formImageFloat!=null){
					//The one we want is in a floater
					controlImageDisplay=formImageFloat.ControlImageDisplay_;
					formImageFloat.Select();//This triggers FormImageFloat_Activated which enables toolbar buttons, etc
					if(formImageFloat.WindowState==FormWindowState.Minimized){
						formImageFloat.Restore();
					}
					formImageFloat.BringToFront();
					//when this is called by from imageSelector_SelectionChangeCommitted, additional effort is made there to keep the floater on top.
				}
			}
			if(controlImageDisplay!=null){//found the doc/mount we're after already showing
				SetDrawMode(EnumDrawMode.None);
				panelDraw.Visible=false;
				controlImageDisplay.ClearObjects();
				SetDocumentOrMount(nodeTypeAndKey,controlImageDisplay,formImageFloat);
				controlImageDisplay.SelectTreeNode2(nodeTypeAndKey,localPathImportedCloud);
				SetTitle(controlImageDisplay,formImageFloat);
				if(controlImageDisplay.IsDisposed){
					//see note 35 lines down
					return;
				}
				controlImageDisplay.Select();
				if(IsMountShowing()){
					unmountedBar.SetObjects(controlImageDisplay.GetUmountedObjs());
					unmountedBar.SetColorBack(ColorOD.ToWpf(GetMountShowing().ColorBack));
				}
				SetPanelNoteVisibility();
				_isAcquiring=false;
				SetUnmountedBarVisibility();
				LayoutControls();
				//SetZoomSlider();
				FillSignature();
				controlImageDisplay.EnableToolBarButtons();
				EnableMenuItemTreePrintHelper(controlImageDisplay);
				//Debug.WriteLine("End of SelectTreeNode");
				return;
			}
			//From here down, the doc/mount was not found, so we need to load it up.
			//This always happens on controlImageDock instead of any floater.
			if(nodeTypeAndKey is null 
				|| nodeTypeAndKey.NodeType==EnumImageNodeType.None
				|| nodeTypeAndKey.NodeType==EnumImageNodeType.Category)
			{
				controlImageDock.SetControlImageDisplay(null);//This disables all toolbutton items since ControlImageDisplay is null.
				DisableAllToolBarButtons(enablePrint:true);
			}
			else{
				controlImageDisplay=CreateControlImageDisplay();
				//close the draw panel because we are going to change to a different image in the window
				panelDraw.Visible=false;
				controlImageDisplay.PatientCur=_patient;
				controlImageDisplay.PatFolder=_patFolder;
				controlImageDisplay.ZoomSliderValue=zoomSlider.Value;
				controlImageDock.SetControlImageDisplay(controlImageDisplay);
				controlImageDock.IsImageFloatSelected=true;
				SetDrawMode(EnumDrawMode.None);
				//deactivate all floaters
				for(int i=0;i<_listFormImageFloats.Count;i++){
					_listFormImageFloats[i].IsImageFloatSelected=false;
				}
				controlImageDisplay.ClearObjects();
				SetDocumentOrMount(nodeTypeAndKey,controlImageDisplay);
				controlImageDisplay.SelectTreeNode2(nodeTypeAndKey,localPathImportedCloud);
				SetTitle(controlImageDisplay);
				controlImageDock.Select();
				ControlImageDock_GotODFocus(controlImageDock,new EventArgs());//This enables toolbar buttons, etc
				if(IsMountShowing()){
					unmountedBar.SetObjects(controlImageDisplay.GetUmountedObjs());
					unmountedBar.SetColorBack(ColorOD.ToWpf(GetMountShowing().ColorBack));
				}
				controlImageDisplay.EnableToolBarButtons();
				EnableMenuItemTreePrintHelper(controlImageDisplay);
			}
			SetPanelNoteVisibility();
			_isAcquiring=false;
			SetUnmountedBarVisibility();
			LayoutControls();
			//SetZoomSlider();
			FillSignature();
		}

		///<summary>This loads from db. False when another computer deleted it: the user is told, and the list is filled again.</summary>
		public bool SetDocumentOrMount(NodeTypeAndKey nodeTypeAndKey,ControlImageDisplay controlImageDisplay,FormImageFloat formImageFloat=null){
			if(IsReadThroughApi && IsImage(nodeTypeAndKey)) {
				return controlImageDisplay.SetShownFromView();
			}
			if(nodeTypeAndKey!=null && nodeTypeAndKey.NodeType==EnumImageNodeType.Document){
				Document document=Documents.GetByNum(nodeTypeAndKey.PriKey,doReturnNullIfNotFound:true);
				if(document==null) {
					//must use specific controlImageDisplay here because we have not yet set selected
					controlImageDisplay.SetDocumentShowing(0,null);
					MsgBox.Show(this,"Document was previously deleted.");
					FillImageSelector(keepSelection:false);
					return false;
				}
				controlImageDisplay.SetDocumentShowing(0,document);
			}
			if(nodeTypeAndKey!=null && nodeTypeAndKey.NodeType==EnumImageNodeType.Mount){
				Mount mount=Mounts.GetByNum(nodeTypeAndKey.PriKey);
				if(mount.MountNum==0) {
					controlImageDisplay.SetMountShowing(null);
					MsgBox.Show(this,"Mount was previously deleted.");
					FillImageSelector(keepSelection:false);
					return false;
				}
				controlImageDisplay.SetMountShowing(mount);
			}
			return true;
		}

		///<summary>This sets the title text of the docked or floater titlebar. This gets done after SetDocumentOrMount. It also must be done after SelectTreeNode or the NodeTypeAndKey won't be set yet.</summary>
		public void SetTitle(ControlImageDisplay controlImageDisplay,FormImageFloat formImageFloat=null){
			NodeTypeAndKey nodeTypeAndKey=controlImageDisplay.GetNodeTypeAndKey();
			Document document=controlImageDisplay.GetDocumentShowing(0);
			Mount mount=controlImageDisplay.GetMountShowing();
			string text="";
			if(nodeTypeAndKey!=null && nodeTypeAndKey.NodeType==EnumImageNodeType.Document && document!=null){
				text=document.DateCreated.ToShortDateString()+": "+document.Description;
				//no need to show document note in title because it shows as bottom in separate panel.
				if(document.ToothNumbers!=""){
					if(document.ToothNumbers.Contains(",")){
						text+=", "+Lan.g(this,"Teeth")+": ";
					}
					else{
						text+=", "+Lan.g(this,"Tooth")+": ";
					}
					text+=Tooth.DisplayRange(document.ToothNumbers);
				}
			}
			if(nodeTypeAndKey!=null && nodeTypeAndKey.NodeType==EnumImageNodeType.Mount && mount!=null){
				text=mount.DateCreated.ToShortDateString()+": "+mount.Description;
				if(mount.Note!=""){
					text+=", "+mount.Note;
				}
			}
			if(formImageFloat==null){
				controlImageDock.Text=text;
			}
			else{
				formImageFloat.Text=text;
			}
		}
		#endregion Methods - Public

		#region Methods - Event Handlers
		private void butBrowse_Click(object sender,EventArgs e) {
			FolderBrowserDialog folderBrowserDialog=new FolderBrowserDialog();
			if(Directory.Exists(textImportAuto.Text)){
				folderBrowserDialog.SelectedPath=textImportAuto.Text;
			}
			else{
				folderBrowserDialog.SelectedPath=@"C:\";
			}
			DialogResult dialogResult=folderBrowserDialog.ShowDialog();
			if(dialogResult!=DialogResult.OK){
				return;
			}
			if(textImportAuto.Text=="" && CanSetImportDefault()){
				if(MsgBox.Show(this,MsgBoxButtons.YesNo,"Set as default?")){
					PrefsL.TrySave(() => {//MA-ROUTE-PREFS
						if(Prefs.UpdateString(PrefName.AutoImportFolder,folderBrowserDialog.SelectedPath)) {
							DataValid.SetInvalid(InvalidType.Prefs);
						}
					});
				}
			}
			textImportAuto.Text=folderBrowserDialog.SelectedPath;
		}

		///<summary>The practice's default folder for automatic import is anybody's to set while there is none. One that is there is changed with Setup, as in Data Paths: an emptied box here does not say
		///that there is none.</summary>
		public static bool CanSetImportDefault() {
			return string.IsNullOrWhiteSpace(PrefC.GetString(PrefName.AutoImportFolder)) || Security.IsAuthorized(EnumPermType.Setup,true);
		}

		private void butGoTo_Click(object sender,EventArgs e) {
			if(!Directory.Exists(textImportAuto.Text)){
				MsgBox.Show(this,"Folder does not exist.");
				return;
			}
			ODFileUtils.ShellOpen(textImportAuto.Text);
		}

		private void butImportClose_Click(object sender,EventArgs e) {
			ImportAutoEnd(FolderImport.TEXT_STOPPED);
		}

		private void butImportStart_Click(object sender,EventArgs e) {
			if(textImportAuto.Text==""){
				MsgBox.Show(this,"Please enter a folder name.");
				return;
			}
			if(!Directory.Exists(textImportAuto.Text)){
				MsgBox.Show(this,"Folder does not exist.");
				return;
			}
			if(_patient==null){
				return;
			}
			PreselectFirstItem();//We already did this when clicking toolbar button, but user might have selected a mount after clicking that.
			if(IsMountShowing()){
				List<MountItem> listAvail=GetAvailSlots(1);
				if(listAvail is null){
					//no more available slots, so start saving in unmounted area
				}
				else if(IsMountItemSelected() || GetIdxSelectedInMount()==-1){
					MsgBox.Show(this,"Please select an empty position in the mount, first.");
					return;
				}
			}
			_folderImport?.End(FolderImport.TEXT_STOPPED);//each Start is for its own folder and patient
			_folderImport=null;
			try{
				_folderImport=new FolderImport(textImportAuto.Text,_patient.PatNum,ImportAutoPost,ImportAutoFile,ImportAutoLate);
				_folderImport.Start();
			}
			catch(Exception ex) when(ex is ArgumentException || ex is IOException || ex is UnauthorizedAccessException){//a share that went away since
				_folderImport=null;
				MsgBox.Show(this,"Folder does not exist.");
				return;
			}
			textImportAuto.ReadOnly=true;
			textImportAuto.BackColor=Color.White;
			butBrowse.Visible=false;
			butGoTo.Visible=false;
			butImportStart.Visible=false;
			butImportClose.Text=Lan.g(this,"Stop");
			_isAcquiring=true;
			SetUnmountedBarVisibility();
			LayoutControls();
		}

		private void butPearlLayers_Click(object sender, EventArgs e) {
			if(_frmPearlLayers is null) {
				_frmPearlLayers=new FrmPearlLayers();
			}
			_frmPearlLayers.ListEnumCategoryODsShown=_listPearlCategoriesShown;
			_frmPearlLayers.ShowPearlLayers=_showDrawingsPearl;
			//Tell frmPearlLayers how to refresh the display
			_frmPearlLayers.EventRefreshControlImages+=(s,e) => {
				_listPearlCategoriesShown=_frmPearlLayers.ListEnumCategoryODsShown;
				_showDrawingsPearl=_frmPearlLayers.ShowPearlLayers;
				pearl_EventRefreshDisplay(s,e);
			};
			_frmPearlLayers.EventClickDeleteAnnotations+=pearl_EventClickDeleteAnnotations;
			_frmPearlLayers.FormClosing+=(s,e) => {
				_frmPearlLayers=null;
			};
			_frmPearlLayers.Location=this.PointToScreen(Point.Empty);
			_frmPearlLayers.Location.Y+=50;//Place below toolbars
			_frmPearlLayers.Show();
			_frmPearlLayers.Owner=(Form)this.ParentForm;//Keeps _frmPearlLayers on top of OD, but not other windows
			_frmPearlLayers.Activate();
		}
		
		private void butStart_Click(object sender, EventArgs e){	
			
		}

		private void ContrImages_Resize(object sender, EventArgs e){
			LayoutControls();
		}

		private void checkPearlShow_Click(object sender, EventArgs e) {
			_showDrawingsPearl=checkPearlShow.Checked;
			pearl_EventRefreshDisplay(sender,e);
		}

		private void checkPearlToothParts_Click(object sender, EventArgs e) {
			List<OpenPmsDentalBusiness.Pearl.EnumCategoryOD> listEnumCategoryODs=OpenPmsDentalBusiness.Bridges.Pearl.GetToothPartsCategoryODs();
			if(checkPearlToothParts.Checked) {
				_listPearlCategoriesShown=_listPearlCategoriesShown.Union(listEnumCategoryODs).ToList();
			}
			else {
				_listPearlCategoriesShown=_listPearlCategoriesShown.Except(listEnumCategoryODs).ToList();
			}
			pearl_EventRefreshDisplay(sender,e);
		}

		private void DockOrFloat_EventButClicked(object sender,WpfControls.UI.EnumImageFloatWinButton enumImageFloatWinButton) {
			//MessageBox.Show(this,enumImageFloatWinButton.ToString());//Must specify owner because the floater closes
			ControlImageDisplay controlImageDisplay=null;
			//sender is either controlImageDock or FormImageFloat
			System.Drawing.Point drawing_PointScreen=new Point();
			if(sender is ControlImageDock){
				controlImageDisplay=controlImageDock.ControlImageDisplay_;
				drawing_PointScreen=PointToScreen(new Point(0,0));//UL corner of this control, converted to screen coords
			}
			FormImageFloat formImageFloat=null;
			if(sender is FormImageFloat){
				formImageFloat=(FormImageFloat)sender;
				controlImageDisplay=formImageFloat.ControlImageDisplay_;
				drawing_PointScreen=formImageFloat.PointToScreen(new Point(0,0));//UL corner of that form, converted to screen coords
			}
			//screenThis refers to the screen where the sender is located.
			//screen2 is the "other" screen.
			System.Windows.Forms.Screen screenThis=System.Windows.Forms.Screen.FromPoint(drawing_PointScreen);
			System.Windows.Forms.Screen screen2=null;
			System.Windows.Forms.Screen[] screenArray=System.Windows.Forms.Screen.AllScreens;
			if(screenArray.Length>1){
				screen2=screenArray[0];
				if(screen2.Bounds==screenThis.Bounds){//probably a better way to do this
					screen2=screenArray[1];
				}
			}
			Rectangle rectangle=new Rectangle();
			if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.Minimize
				|| enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.Maximize)
			{
				//We want to set a "medium" size first for when they restore from max or min.
				//I would rather calculate the ratio of the image so that I can make the window the same size.
				//But to do that, I would need to load the bitmap, rotate as needed, and then do the calc.  Maybe later.
				//So make it square, about 50% of height. Push it to the right.  They can resize.
				int width=screenThis.WorkingArea.Height/2;
				rectangle=new Rectangle(
					screenThis.WorkingArea.Right-width,
					screenThis.WorkingArea.Top+screenThis.WorkingArea.Height/4,//centered up and down
					width,
					width);
				if(sender is FormImageFloat){
					if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.Minimize){
						formImageFloat.WindowState=FormWindowState.Minimized;
					}
					else if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.Maximize){
						formImageFloat.WindowState=FormWindowState.Maximized;
					}
					controlImageDisplay.SetZoomSliderToFit();
				}
				else{
					if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.Minimize){
						LaunchFloater(controlImageDisplay,rectangle.X,rectangle.Y,rectangle.Width,rectangle.Height,isMin:true);
					}
					if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.Maximize){
						LaunchFloater(controlImageDisplay,rectangle.X,rectangle.Y,rectangle.Width,rectangle.Height,isMax:true);
					}
				}
				return;
			}
			if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.CloseOthers){
				//if(sender is FormImageFloat){
					//controlImageDock.SetControlImageDisplay(null);
					//I decided that it felt better for this button to not close the docked image.
					//So it's implied that it means "other floaters".
				//}
				for(int i=_listFormImageFloats.Count-1;i>=0;i--){//go backwards
					if(_listFormImageFloats[i]==formImageFloat){
						continue;
					}
					if(!_listFormImageFloats[i].IsDisposed){
						_listFormImageFloats[i].Close();//remove gets handled automatically here
					}
				}
				return;
			}
			if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.DockThis){
				if(sender is FormImageFloat){
					//controlImageDisplay is already filled, which means the rest of the module is also already set up properly with the correct patient, etc.
					controlImageDock.SetControlImageDisplay(controlImageDisplay);
					controlImageDisplay.SetZoomSliderToFit();
					formImageFloat.Close();//remove gets handled automatically here
					//The above causes formImageFloat.Activated to fire, maybe because _windowImageFloatWindows is still open at this point?
					//controlImageDock.IsImageFloatSelected=true;
					NodeTypeAndKey nodeTypeAndKey=controlImageDisplay.GetNodeTypeAndKey();
					controlImageDock.SetControlImageDisplay(null);//this unfortunately clears the selected item in the image selector
					//controlImageDisplay.ClearObjects();
					//SelectTreeNode must come before Show. Must come after bounds are set for the zoom to be correct.
					SelectTreeNode1(nodeTypeAndKey);
				}
				return;
			}
			if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.ShowAll){
				for(int i=0;i<_listFormImageFloats.Count;i++){
					if(_listFormImageFloats[i].WindowState==FormWindowState.Minimized){
						_listFormImageFloats[i].Restore();
					}
					_listFormImageFloats[i].BringToFront();
				}
				if(sender is FormImageFloat){
					formImageFloat.BringToFront();
				}
				return;
			}
			if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.Half_L){
				rectangle=new Rectangle(
					x:screenThis.WorkingArea.Left,
					y:screenThis.WorkingArea.Top,
					screenThis.WorkingArea.Width/2,
					screenThis.WorkingArea.Height);
			}
			if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.Half_R){
				rectangle=new Rectangle(
					x:screenThis.WorkingArea.Left+screenThis.WorkingArea.Width/2,
					y:screenThis.WorkingArea.Top,
					screenThis.WorkingArea.Width/2,
					screenThis.WorkingArea.Height);
			}
			if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.Center){
				rectangle=new Rectangle(
					x:screenThis.WorkingArea.Left+screenThis.WorkingArea.Width/5,
					y:screenThis.WorkingArea.Top+screenThis.WorkingArea.Height/8,
					screenThis.WorkingArea.Width/5*3,
					screenThis.WorkingArea.Height/8*6);
			}
			if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.Quarter_UL){
				rectangle=new Rectangle(
					x:screenThis.WorkingArea.Left,
					y:screenThis.WorkingArea.Top,
					screenThis.WorkingArea.Width/2,
					screenThis.WorkingArea.Height/2);
			}
			if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.Quarter_UR){
				rectangle=new Rectangle(
					x:screenThis.WorkingArea.Left+screenThis.WorkingArea.Width/2,
					y:screenThis.WorkingArea.Top,
					screenThis.WorkingArea.Width/2,
					screenThis.WorkingArea.Height/2);
			}
			if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.Quarter_LL){
				rectangle=new Rectangle(
					x:screenThis.WorkingArea.Left,
					y:screenThis.WorkingArea.Top+screenThis.WorkingArea.Height/2,
					screenThis.WorkingArea.Width/2,
					screenThis.WorkingArea.Height/2);
			}
			if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.Quarter_LR){
				rectangle=new Rectangle(
					x:screenThis.WorkingArea.Left+screenThis.WorkingArea.Width/2,
					y:screenThis.WorkingArea.Top+screenThis.WorkingArea.Height/2,
					screenThis.WorkingArea.Width/2,
					screenThis.WorkingArea.Height/2);
			}
			if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.Half_L2 && screen2!=null){
				rectangle=new Rectangle(
					x:screen2.WorkingArea.Left,
					y:screen2.WorkingArea.Top,
					screen2.WorkingArea.Width/2,
					screen2.WorkingArea.Height);
			}
			if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.Half_R2 && screen2!=null){
				rectangle=new Rectangle(
					x:screen2.WorkingArea.Left+screen2.WorkingArea.Width/2,
					y:screen2.WorkingArea.Top,
					screen2.WorkingArea.Width/2,
					screen2.WorkingArea.Height);
			}
			if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.Center2 && screen2!=null){
				rectangle=new Rectangle(
					x:screen2.WorkingArea.Left+screen2.WorkingArea.Width/5,
					y:screen2.WorkingArea.Top+screen2.WorkingArea.Height/8,
					screen2.WorkingArea.Width/5*3,
					screen2.WorkingArea.Height/8*6);
			}
			if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.Quarter_UL2 && screen2!=null){
				rectangle=new Rectangle(
					x:screen2.WorkingArea.Left,
					y:screen2.WorkingArea.Top,
					screen2.WorkingArea.Width/2,
					screen2.WorkingArea.Height/2);
			}
			if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.Quarter_UR2 && screen2!=null){
				rectangle=new Rectangle(
					x:screen2.WorkingArea.Left+screen2.WorkingArea.Width/2,
					y:screen2.WorkingArea.Top,
					screen2.WorkingArea.Width/2,
					screen2.WorkingArea.Height/2);
			}
			if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.Quarter_LL2 && screen2!=null){
				rectangle=new Rectangle(
					x:screen2.WorkingArea.Left,
					y:screen2.WorkingArea.Top+screen2.WorkingArea.Height/2,
					screen2.WorkingArea.Width/2,
					screen2.WorkingArea.Height/2);
			}
			if(enumImageFloatWinButton==WpfControls.UI.EnumImageFloatWinButton.Quarter_LR2 && screen2!=null){
				rectangle=new Rectangle(
					x:screen2.WorkingArea.Left+screen2.WorkingArea.Width/2,
					y:screen2.WorkingArea.Top+screen2.WorkingArea.Height/2,
					screen2.WorkingArea.Width/2,
					screen2.WorkingArea.Height/2);
			}
			if(sender is FormImageFloat){
				if(formImageFloat.WindowState==FormWindowState.Maximized){
					formImageFloat.WindowState=FormWindowState.Normal;
				}
				formImageFloat.Bounds=rectangle;
				controlImageDisplay.SetZoomSliderToFit();
			}
			else{
				LaunchFloater(controlImageDisplay,rectangle.X,rectangle.Y,rectangle.Width,rectangle.Height);
			}
		}

		private void DockOrFloat_EventWinClicked(object sender,int idx) {
			if(idx==0){//idx docker
				//It would be hard to bring OD to the front, so we won't do anything.
				return;
			}
			int idxInList=idx-1;
			if(idxInList<0) {
				return;
			}
			if(idxInList>_listFormImageFloats.Count-1) {
				return;
			}
			if(_listFormImageFloats[idxInList].WindowState==FormWindowState.Minimized) {
				_listFormImageFloats[idxInList].Restore();
			}
			_listFormImageFloats[idxInList].BringToFront();
			_listFormImageFloats[idxInList].Select();
		}

		private void Docker_EventPopFloater(object sender,EventArgs e) {
			//calculate rectangle in screen coords
			Point pointUL=PointToScreen(controlImageDock.Location);
			Point pointBR=PointToScreen(new Point(controlImageDock.Right,controlImageDock.Bottom));
			Rectangle rectangle=new Rectangle(
				pointUL.X,
				pointUL.Y,
				pointBR.X-pointUL.X,
				pointBR.Y-pointUL.Y);
			ControlImageDisplay controlImageDisplay=controlImageDock.ControlImageDisplay_;
			LaunchFloater(controlImageDisplay,rectangle.X,rectangle.Y,rectangle.Width,rectangle.Height);
		}

		private void imageSelector_DragDropImport(object sender,DragDropImportEventArgs e) {
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			//We already asked the user to confirm.
			//This part will be silent, without additional popups.
			if(e.ListFileNames.Count==0){
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ImageCreate)) {//as every other import
				return;
			}
			Document document=null;
			for(int i=0;i<e.ListFileNames.Count;i++){
				try {
					document=ImageStore.Import(e.ListFileNames[i],e.DefNumNew,_patient);//Makes log
				}
				catch(Exception ex) {
					MessageBox.Show(ImagesInDatabase.GetTextNotSaved(ex,e.ListFileNames[i],Lan.g(this,"Unable to copy file, May be in use: ")+ex.Message+": "+e.ListFileNames[i]));
					continue;
				}
				if(OpenPmsDentalBusiness.Bridges.Pearl.DoAutoUploadForImageCategory(document.DocCategory)) {
					OpenPmsDentalBusiness.Bridges.Pearl pearl=OpenPmsDentalBusiness.Bridges.Pearl.SetupPearlForSendingSingle(_patient,document,filePath:e.ListFileNames[i]);
					pearl?.SendOnThread();
				}
			}
			FillImageSelector(false);
			if(document==null) {
				return;//none could be copied
			}
			NodeTypeAndKey nodeTypeAndKey=new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum);
			SelectTreeNode1(nodeTypeAndKey);
		}

		private void imageSelector_DraggedToCategory(object sender,DragEventArgsOD e) {
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			if(e.DocNum!=0){
				//keep in mind that no change as been made to the selection
				Document document=GetDocumentShowing(0);
				//Get the document from the database if the selected FormImageFloat is no longer available or is for a different document.
				if(document==null || document.DocNum!=e.DocNum) {
					if(!ImageSaveL.TryRead(() => document=OpenPmsDentalBusiness.Api.ImagesArea.ImageRecords.GetDocument(e.DocNum,_patient.PatNum))) {
						FillImageSelector(true);
						return;
					}
					if(document==null) {//The document being moved was deleted by another instance of the program
						MsgBox.Show(this,"Document was previously deleted.");
						FillImageSelector(true);
						return;
					}
				}
				//The category is part of Item Info: Image Edit for the image's date, and (24.4) SignedImageEdit for a signed one, as in FrmDocInfo.
				if(!ImageSignaturePermissions.IsAuthorizedToEdit(document)) {
					FillImageSelector(true);//The drag snaps back.
					return;
				}
				string docOldCat=Defs.GetName(DefCat.ImageCats,document.DocCategory);//"" when it no longer exists: out of it is where the image has to go
				string docNewCat=Defs.GetName(DefCat.ImageCats,e.DefNumNew);
				string logText=Lan.g(this,"Document moved")+": "+document.FileName;
				if(document.Description!="") {
					string docDescript=document.Description;
					if(docDescript.Length>50) {
						docDescript=docDescript.Substring(0,50);
					}
					logText+=" "+Lan.g(this,"with description")+" "+docDescript;
				}
				logText+=" "+Lan.g(this,"from category")+" "+docOldCat+" "+Lan.g(this,"to category")+" "+docNewCat;
				Document docOld=document.Copy();
				if(OpenPmsDentalBusiness.Api.ImagesArea.ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES
					document.DocCategory=e.DefNumNew;
					if(!SetupListsL.TrySave(() => OpenPmsDentalBusiness.Api.ImagesArea.DocumentSaves.Change(document,docOld,
						OpenPmsDentalBusiness.Api.ImagesArea.DocumentGesture.Category)))
					{
						document.DocCategory=docOld.DocCategory;//the drag snaps back
					}
				}
				else {
					SecurityLogs.MakeLogEntry(EnumPermType.ImageEdit,document.PatNum,logText,document.DocNum,document.DateTStamp);
					document.DocCategory=e.DefNumNew;
					Documents.Update(document,docOld);
					ImageSignaturePermissions.LogSignedImageEdited(document,"moved to category "+docNewCat);//24.4
				}
			}
			else if(e.MountNum!=0){
				Mount mountShowing=GetMountShowing();
				if(mountShowing==null || mountShowing.MountNum!=e.MountNum) {//the mount that was dragged is not the one shown
					if(!ImageSaveL.TryRead(() => mountShowing=OpenPmsDentalBusiness.Api.ImagesArea.ImageRecords.GetMount(e.MountNum,_patient.PatNum))) {
						FillImageSelector(true);
						return;
					}
					if(mountShowing==null) {
						MsgBox.Show(this,"Mount was previously deleted.");
						FillImageSelector(true);
						return;
					}
				}
				//Image Edit for the mount's date; 24.4: moving a mount moves its items too, so a mount that holds signed images needs SignedImageEdit.
				Document[] documentArrayMountItems=null;
				if(!ImageSaveL.TryRead(() => documentArrayMountItems=OpenPmsDentalBusiness.Api.ImagesArea.ImageRecords.GetDocumentsInMount(mountShowing.MountNum,_patient.PatNum).ToArray())) {
					FillImageSelector(true);
					return;
				}
				if(!ImageSignaturePermissions.IsAuthorizedToEditMount(mountShowing,documentArrayMountItems)) {
					FillImageSelector(true);//The drag snaps back.
					return;
				}
				if(OpenPmsDentalBusiness.Api.ImagesArea.ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: with its images and the log
					Mount mountBefore=mountShowing.Copy();
					mountShowing.DocCategory=e.DefNumNew;
					if(!SetupListsL.TrySave(() => OpenPmsDentalBusiness.Api.ImagesArea.MountSaves.SaveInfo(mountShowing,mountBefore,isDragged:true))) {
						mountShowing.DocCategory=mountBefore.DocCategory;
					}
					FillImageSelector(true);//refused, the drag snaps back
					return;
				}
				string mountOriginalCat=Defs.GetName(DefCat.ImageCats,mountShowing.DocCategory);//as for an image
				string mountNewCat=Defs.GetName(DefCat.ImageCats,e.DefNumNew);
				SecurityLogs.MakeLogEntry(EnumPermType.ImageEdit,mountShowing.PatNum,Lan.g(this,"Mount moved from")+" "+mountOriginalCat+" "
					+Lan.g(this,"to")+" "+mountNewCat);
				Mount mountOld=mountShowing.Copy();
				mountShowing.DocCategory=e.DefNumNew;
				Mounts.Update(mountShowing,mountOld);
				Documents.UpdateDocCategoryForMountItems(mountShowing.MountNum,mountShowing.DocCategory);
				for(int i=0;i<documentArrayMountItems.Length;i++) {
					if(documentArrayMountItems[i]==null) {//Empty mount position.
						continue;
					}
					documentArrayMountItems[i].DocCategory=mountShowing.DocCategory;//Same as the row now, so the log names the new category.
					ImageSignaturePermissions.LogSignedImageEdited(documentArrayMountItems[i],"moved to category "+mountNewCat);//24.4, signed items only
				}
			}
			FillImageSelector(true);
		}

		private void imageSelector_ItemDoubleClick(object sender,EventArgs e) {
			if(imageSelector.GetSelectedType()==EnumImageNodeType.None
				|| imageSelector.GetSelectedType()==EnumImageNodeType.Category)
			{
				return;
			}
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			//A double-click never opens Mount Edit or Item Info any more (owner, 2026-11-22): both stay on the Info button, the right-click menu and Alt+Enter.
			if(imageSelector.GetSelectedType()==EnumImageNodeType.Mount) {
				return;//the first click already opened the mount in the module
			}
			//From here down is Document=================================================================================================
			Document document=GetDocumentShowing(0);
			if(document==null){
				return;//Unexplained error
			}
			string ext=ImageStore.GetExtension(document);
			List<string> listImageExtensions=new List<string> {".bmp",".dcm",".dicom",".gif",".jpg",".jpeg",".png",".tif",".tiff"};
			if(listImageExtensions.Contains(ext) || ImageHelper.IsDicomPath(document.FileName)) {
				//An image opens in the image viewer window.
				//After the tree's mouse sequence, as the canvas does, so the window is not left behind the main window.
				if(controlImageDisplay!=null && controlImageDisplay.IsBitmapShowing()){
					BeginInvoke(new Action(() => ShowImageViewer(controlImageDisplay,0)));
				}
				return;
			}
			//from here down is attempting to launch document in separate external software=========================================================
			if(PrefC.AtoZfolderUsed==DataStorageType.InDatabase) {
				MsgBox.Show(this,"Images stored directly in database. Export file in order to open with external program.");
				return;//Documents must be stored in the A to Z Folder to open them outside of Open Dental.  Users can use the export button for now.
			}
			if(IsReadThroughApi) {
				ImageSaveL.OpenCopy(document);
				return;
			}
			//We allow anything which ends with a different extention to be viewed in the windows fax viewer.
			//Specifically, multi-page faxes can be viewed more easily by one of our customers using the fax viewer.
			if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ) {
				try {
					string filePath=ImageStore.GetFilePath(document,_patFolder);
					ODFileUtils.ShellOpen(filePath);
				}
				catch(Exception ex) {
					MessageBox.Show(ControlImageDisplay.GetTextAfter(Lan.g(this,"The file cannot be opened now."),ex));
				}
			}
			else {//Cloud
				if(StoredFiles.TryGetPath(_patFolder,document)==null) {
					MessageBox.Show(StoredFiles.TextNotUsed);
					return;
				}
				//Download document into temp directory for displaying.
				string tempFile=PrefC.GetRandomTempFile(Path.GetExtension(GetDocumentShowing(0).FileName));
				ProgressWin progressWin=new UI.ProgressWin();
				progressWin.StartingMessage="Downloading...";
				progressWin.ActionMain=() => {
					byte[] byteArray=CloudStorage.Download(_patFolder.Replace("\\","/"),GetDocumentShowing(0).FileName);
					progressWin.CancellationToken.ThrowIfCancellationRequested();//Cancelled during the download: no temp file is written (S3a-1b).
					File.WriteAllBytes(tempFile,byteArray);
				};
				progressWin.ShowDialog();
				if(progressWin.IsCancelled){
					return;
				}	
				ODFileUtils.ShellOpen(tempFile);
			}
		}

		private void FormImageFloat_Activated(object sender, EventArgs e){
			//There is an analogous event handler for controlImageDock called ControlImageDock_GotODFocus.
			//The purpose of this is to react when the floater gets focus.
			//This gets hit frequently, though: every time user clicks a button in toolbar and then goes back in here.
			//So this usually needs to not really do anything.
			FormImageFloat formImageFloat=(FormImageFloat)sender;
			//Debug.WriteLine(DateTime.Now.ToString()+" FormImageFloat_Activated");
			//We want to SetDrawMode(EnumDrawMode.None) and hide the draw toobar, but only if we change the selected floater.
			if(!formImageFloat.IsImageFloatSelected){
				SetCropPanAdj(EnumCropPanAdj.Pan);
				SetDrawMode(EnumDrawMode.None);
				panelDraw.Visible=false;
				LayoutControls();
			}
			//deactivate all other floaters and the dock
			controlImageDock.IsImageFloatSelected=false;
			for(int i=0;i<_listFormImageFloats.Count;i++){
				if(_listFormImageFloats[i]!=sender){
					_listFormImageFloats[i].IsImageFloatSelected=false;
				}
			}
			formImageFloat.IsImageFloatSelected=true;
			ControlImageDisplay controlImageDisplay=formImageFloat.ControlImageDisplay_;
			controlImageDisplay.EnableToolBarButtons();
			EnumImageNodeType imageNodeType=controlImageDisplay.GetSelectedType();
			if(ODBuild.IsDebug() && controlImageDisplay.Parent!=null) {
				string parent=controlImageDisplay.Parent.GetType().ToString();
				//Debug.WriteLine("ControlImages.FormImageFloat_Activated, Parent:"+parent);
			}
			long priKey=controlImageDisplay.GetSelectedPriKey();
			imageSelector.SetSelected(imageNodeType,priKey);
			ZoomSliderState zoomSliderState=controlImageDisplay.ZoomSliderStateInitial;
			if(zoomSliderState!=null){
				zoomSlider.SetValueInitialFit(zoomSliderState.SizeCanvas,zoomSliderState.SizeImage,zoomSliderState.DegreesRotated);
				zoomSlider.SetValueAndMax(controlImageDisplay.ZoomSliderValue);
			}
			controlImageDisplay.SetWindowingSlider();
		}
		
		private void ControlImageDock_GotODFocus(object sender, EventArgs e){
			//There is an analogous event handler for each formImageFloat called FormImageFloat_Activated.
			//The purpose of this is to react when the floater gets focus.
			//This gets hit frequently, though: every time user clicks a button in toolbar and then goes back in here.
			//So this usually needs to not really do anything.
			//Also, this does not automatically get raised like FormImageFloat_Activated. We must always manually trigger it,
			//whether through click events or otherwise.
			//Debug.WriteLine(DateTime.Now.ToString()+" ControlImageDock_GotODFocus");
			//We want to SetDrawMode(EnumDrawMode.None) and hide the draw toobar, but only if we change the selected floater.
			if(!controlImageDock.IsImageFloatSelected){
				SetCropPanAdj(EnumCropPanAdj.Pan);
				SetDrawMode(EnumDrawMode.None);
				panelDraw.Visible=false;
				LayoutControls();
			}
			//deactivate all floaters
			for(int i=0;i<_listFormImageFloats.Count;i++){
				_listFormImageFloats[i].IsImageFloatSelected=false;
			}
			controlImageDock.IsImageFloatSelected=true;
			if(controlImageDock.ControlImageDisplay_==null) {//nothing displayed
				return;
			}
			ControlImageDisplay controlImageDisplay=controlImageDock.ControlImageDisplay_;
			controlImageDisplay.EnableToolBarButtons();
			EnumImageNodeType imageNodeType=controlImageDisplay.GetSelectedType();
			long priKey=controlImageDisplay.GetSelectedPriKey();
			imageSelector.SetSelected(imageNodeType,priKey);
			ZoomSliderState zoomSliderState=controlImageDisplay.ZoomSliderStateInitial;
			if(zoomSliderState!=null){
				zoomSlider.SetValueInitialFit(zoomSliderState.SizeCanvas,zoomSliderState.SizeImage,zoomSliderState.DegreesRotated);
				zoomSlider.SetValueAndMax(controlImageDisplay.ZoomSliderValue);
			}
			controlImageDisplay.SetWindowingSlider();
		}

		private void FormImageFloat_KeyDown(KeyEventArgs e) {
			EventKeyDown?.Invoke(this,e);
		}

		private void FormImageFloat_FormClosed(object sender, FormClosedEventArgs e){
			//There is analogous event handler for controlImageDock called ControlImageDock_ImageClosed
			//The goal here is to clear out the rest of the UI when an image truly closes.
			//Hopefully, we have done this without causing annoyance when user is switching to another image.
			FormImageFloat formImageFloat=(FormImageFloat)sender;
			SetDrawMode(EnumDrawMode.None);
			panelDraw.Visible=false;
			_listFormImageFloats.Remove(formImageFloat);
			DisableAllToolBarButtons();
			FillImageSelector(false);
			//In case the image had a signature or note:
			SetPanelNoteVisibility();
			SetUnmountedBarVisibility();
			LayoutControls();
			FillSignature();
		}

		private void ControlImageDock_ImageClosed(object sender, EventArgs e){
			//There is analogous event handler for each formImageFloat called FormImageFloat_FormClosed
			//The goal here is to clear out the rest of the UI when an image truly closes.
			//Hopefully, we have done this without causing annoyance when user is switching to another image.
			SetDrawMode(EnumDrawMode.None);
			panelDraw.Visible=false;
			DisableAllToolBarButtons();
			//Maintain scrollbar location when a category is selected
			bool isCategorySelected=imageSelector.GetSelectedType()==EnumImageNodeType.Category;
			if(!_isImageSelectorFilledLater) {
				FillImageSelector(keepSelection:isCategorySelected);
			}
			//In case the image had a signature or note:
			SetPanelNoteVisibility();
			SetUnmountedBarVisibility();
			LayoutControls();
			FillSignature();
		}

		private void FormImageFloat_IsImageFloatDockedChanged(object sender,EventArgs e) {
			SetPanelNoteVisibility();
			SetUnmountedBarVisibility();
			LayoutControls();
			FillSignature();
		}

		private void FormImageFloat_SetWindowingSlider(object sender,WindowingEventArgs windowingEventArgs){
			windowingSlider.SetBounds(windowingEventArgs.MinVal,windowingEventArgs.MaxVal);
		}

		private void FormImageFloat_WindowClicked(object sender, int idx){
			if(idx>_listFormImageFloats.Count-1){
				return;
			}
			if(_listFormImageFloats[idx].WindowState==FormWindowState.Minimized){
			_listFormImageFloats[idx].Restore();
			}
			_listFormImageFloats[idx].BringToFront();
			_listFormImageFloats[idx].Select();
		}

		private void FormImageFloat_WindowCloseOthers(object sender, EventArgs e){
			if(_listFormImageFloats.Count==0){
				return;
			}
			for(int i=_listFormImageFloats.Count-1;i>=0;i--){//go backwards
				if(_listFormImageFloats[i]==(FormImageFloat)sender){
					continue;
				}
				if(!_listFormImageFloats[i].IsDisposed){
					_listFormImageFloats[i].Close();//remove gets handled automatically here
				}
			}
		}

		private void FormImageFloat_WindowDockThis(object sender, EventArgs e){
			if(sender is ControlImageDock){
				MessageBox.Show(this,Lan.g(this,"Already docked."));//must specify different owner because FormImageFloatWindows will close.
				return;
			}
			FormImageFloat formImageFloat=(FormImageFloat)sender;
			if(controlImageDock.ControlImageDisplay_!=null){
				if(MessageBox.Show(this,Lan.g(this,"Another image is already docked. Dock this one instead?"),"",MessageBoxButtons.YesNo)!=DialogResult.Yes){
					return;
				}
			}
			ControlImageDisplay controlImageDisplay=formImageFloat.ControlImageDisplay_;
			controlImageDock.SetControlImageDisplay(controlImageDisplay);//This replaces the other docked control
			controlImageDisplay.SetZoomSliderToFit();
			formImageFloat.Close();//since controlImageDisplay is no longer a child, it will not be disposed.
			NodeTypeAndKey nodeTypeAndKey=controlImageDisplay.GetNodeTypeAndKey();
			SelectTreeNode1(nodeTypeAndKey);//This is necessary when this window replaces an old docked window
		}

		private void FormImageFloat_WindowShowAll(object sender, EventArgs e){
			for(int i=0;i<_listFormImageFloats.Count;i++){
				_listFormImageFloats[i].Show();
				if(_listFormImageFloats[i].WindowState==FormWindowState.Minimized){
					_listFormImageFloats[i].Restore();
				}
				_listFormImageFloats[i].BringToFront();
			}
			FormImageFloat formImageFloat=(FormImageFloat)sender;
			formImageFloat.BringToFront();
		}

		private void imageSelector_ItemReselected(object sender,EventArgs e) {
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return;
			}
			controlImageDisplay.ClearObjects();
			NodeTypeAndKey nodeTypeAndKey=controlImageDisplay.GetNodeTypeAndKey();
			FormImageFloat formImageFloat=_listFormImageFloats
				.FirstOrDefault(x=>x.ControlImageDisplay_==controlImageDisplay);//will be null if docked
			SetDocumentOrMount(nodeTypeAndKey,controlImageDisplay,formImageFloat);
			controlImageDisplay.SelectTreeNode2(nodeTypeAndKey);
			SetTitle(controlImageDisplay,formImageFloat);
			if(IsMountShowing()) {
				unmountedBar.SetObjects(controlImageDisplay.GetUmountedObjs());
				unmountedBar.SetColorBack(ColorOD.ToWpf(GetMountShowing().ColorBack));
			}
			//this resets zoom and pan
		}

		private void imageSelector_SelectionChangeCommitted(object sender,EventArgs e) {
			EnumImageNodeType nodeType=imageSelector.GetSelectedType();
			long priKey=imageSelector.GetSelectedKey();
			NodeTypeAndKey nodeTypeAndKey=new NodeTypeAndKey(nodeType,priKey);
			SelectTreeNode1(nodeTypeAndKey);
			Application.DoEvents();
			FormImageFloat formImageFloat=_listFormImageFloats.FirstOrDefault(x=>x.ControlImageDisplay_.GetNodeTypeAndKey().IsMatching(nodeTypeAndKey));
			if(formImageFloat!=null){
				//The one we want is in a floater
				//There is an unknown event that internally causes main window to come to front.
				//The code below overcomes that.
				formImageFloat.BringToFront();
				formImageFloat.Focus();
				formImageFloat.TopMost=true;
				System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
				timer.Interval=100;
				timer.Tick+=(sender,e)=>{
					formImageFloat.TopMost=false;
					timer.Stop();
					timer.Dispose();
				};
				timer.Start();
			}
		}

		///<summary>A file that came into the folder of Import Automatically. It becomes an image of the patient for whom Start was pressed, or stays where it is.</summary>
		private void ImportAutoFile(FolderImport folderImport,string path) {
			if(!IsImportAutoFor(folderImport)) {
				folderImport.AddLate(path);
				return;
			}
			if(!File.Exists(path) || IsImportedAlready(path)) {
				//When saving a file into the directory being watched, windows may perform multiple operations to save the file, resulting in multiple events.
				//In this case, two create events are detected when saving screenshots using 'Save As', so this method attempts to import one file twice.
				//The first time passing through this method, this file will exist and if it fails to save in open dental, we will get an error message stating so later in the method.
				//The second time, the path will not exist because we remove the file from the folder being watched later on in this method after we have saved the image in AtoZ and DB.
				//By this logic we can assume that if the path no longer exists, we have successfully saved the file and can exit out of this method.
				return;
			}
			bool isFileAvailable=false;
			int maxAttempts=30;//try for 3 seconds
			var attemptsMade=0;
			while(!isFileAvailable && attemptsMade<=maxAttempts){
				try{
					using (File.Open(path, FileMode.Open, FileAccess.ReadWrite)){
						isFileAvailable = true;
					}
				}
				catch{

				}
				attemptsMade++;
				Thread.Sleep(100);
			}
			Document document=null;
			Thread.Sleep(1000);
			if(!IsImportAutoFor(folderImport)) {//looked at again after the waits, right before it is saved
				folderImport.AddLate(path);
				return;
			}
			Patient patient=_patient;
			try{
				document=_funcImportAutoSave(path);
			}
			catch(Exception ex) {
				ImportAutoEnd(FolderImport.TEXT_STOPPED);
				MessageBox.Show(ex is OpenPmsDentalBusiness.Api.ApiException { IsMaybeDone:true }
					? Lan.g(this,"This file may have been imported, or not, and is still in the folder. Look at the patient's images before you import it again:")+" "+path+"\r\n"+ex.Message
					: Lan.g(this,"Unable to import ")+path+": "+ex.Message);
				return;
			}
			if(IsDisposed || _patient?.PatNum!=patient.PatNum) {//it is saved for the patient whose file it is; it only is not shown, as another one is chosen by now
				DeleteImportedFile(path);
				return;
			}
			if(!IsMountShowing() || (document.MountItemNum==0 && OpenPmsDentalBusiness.Api.ImagesArea.ImagesCalls.IsOn())){//single
				try {
					if(OpenPmsDentalBusiness.Bridges.Pearl.DoAutoUploadForImageCategory(document.DocCategory)) {
						OpenPmsDentalBusiness.Bridges.Pearl pearl=OpenPmsDentalBusiness.Bridges.Pearl.SetupPearlForSendingSingle(patient,document,filePath:path);
						pearl?.SendOnThread();
					}
				}
				catch(Exception ex) {
					ex.DoNothing();
				}
				DeleteImportedFile(path);
				FillImageSelector(false);//Reload and keep new document selected.
				SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum));
				return;//user can take another single
			}
			//From here down is mount-----------------------------------------------------------------------------
			Bitmap bitmap;
			try {
				bitmap=PictureFile.Open(path);
			}
			catch(Exception ex) when(PictureFile.IsNotOpened(ex)) {
				DeleteImportedFile(path);
				FillImageSelector(true);
				MessageBox.Show(Lan.g(this,"The file was imported, but it cannot be shown in the mount: ")+ex.Message);
				return;
			}
			DeleteImportedFile(path);//it is stored, whatever becomes of showing it: left in the folder, it could be imported once more
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();//will always succeed because we verified floater idxSelected in IsMountShowing()
			if(document.MountItemNum==0 && IsMountItemSelected()){
				//They shouldn't have selected an item, but we will try to find an unoccupied spot.
				List<MountItem> listAvail2=GetAvailSlots(1);
				if(listAvail2 is null){//no more available slots, so start saving in unmounted area
					SetIdxSelectedInMount(-1);
				}
				else{
					MountItem mountItem2=controlImageDisplay.GetListMountItems().FirstOrDefault(x=>x.MountItemNum==listAvail2[0].MountItemNum);
					if(mountItem2==null){//should not be possible
						return;
					}
					SetIdxSelectedInMount(controlImageDisplay.GetListMountItems().IndexOf(mountItem2));
				}
			}
			int idxSelectedInMount=GetIdxSelectedInMount();
			MountItem mountItem=null;
			if(document.MountItemNum!=0){//MA-ROUTE-IMAGES
				mountItem=controlImageDisplay.GetListMountItems().Find(x => x.MountItemNum==document.MountItemNum);
				if(mountItem==null && !ImageSaveL.TryRead(() => mountItem=OpenPmsDentalBusiness.Api.ImagesArea.ImageRecords.GetMountItems(GetMountShowing().MountNum,_patient.PatNum).Find(x => x.MountItemNum==document.MountItemNum))) {
					bitmap?.Dispose();
					return;
				}
				mountItem=ShowPlace(controlImageDisplay,mountItem??new MountItem { MountItemNum=document.MountItemNum,MountNum=GetMountShowing().MountNum,ItemOrder=-1,Width=100,Height=100 },document,bitmap);
			}
			else if(idxSelectedInMount==-1){
				mountItem=new MountItem();
				mountItem.MountNum=GetMountShowing().MountNum;
				mountItem.ItemOrder=-1;//unmounted
				mountItem.Width=100;//arbitrary; it will scale
				mountItem.Height=100;
				MountItems.Insert(mountItem);
				WpfControls.UI.UnmountedObj unmountedObj=new WpfControls.UI.UnmountedObj();
				unmountedObj.MountItem_=mountItem;
				unmountedObj.Document_=document;
				unmountedObj.SetBitmap(new Bitmap(bitmap));
				unmountedBar.AddObject(unmountedObj);
			}
			else{
				mountItem=controlImageDisplay.GetListMountItems()[idxSelectedInMount];
			}
			controlImageDisplay.DocumentAcquiredForMount(document,bitmap,mountItem,GetMountShowing().FlipOnAcquire);
			if(OpenPmsDentalBusiness.Bridges.Pearl.DoAutoUploadForImageCategory(document.DocCategory)) {
				OpenPmsDentalBusiness.Bridges.Pearl pearl=OpenPmsDentalBusiness.Bridges.Pearl.SetupPearlForSendingSingle(_patient,document,bitmap,mountItem:mountItem);
				pearl?.SendOnThread();
			}
			bitmap?.Dispose();
			//Select next slot position, in preparation for next image.-------------------------------------------------
			List<MountItem> listAvail=GetAvailSlots(1);
			if(listAvail is null){//no more available slots, so start saving in unmounted area
				SetIdxSelectedInMount(-1);
				//MessageBox.Show(Lan.g(this,"No more available mount positions."));
				return;
			}
			mountItem=controlImageDisplay.GetListMountItems().FirstOrDefault(x=>x.MountItemNum==listAvail[0].MountItemNum);
			if(mountItem==null){//should not be possible
				return;
			}
			SetIdxSelectedInMount(controlImageDisplay.GetListMountItems().IndexOf(mountItem));
			//wait for next event to fire
		}

		private void formVideo_BitmapCaptured(object sender, Bitmap bitmap){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			//Current selection could be empty, document, or mount.
			Document document=new Document();
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			//create doc
			long defNumCategory=GetCameraCategory();//asked for when the Video window opened (ToolBarVideo_Click)
			if(defNumCategory==0) {
				defNumCategory=GetCameraCategoryOrAsk();//the setting was cleared, or its category hidden, while the window was open
				if(defNumCategory==0) {
					return;
				}
			}
			if(IsHoldingCommands) {
				FilePhotoOnTheWay(bitmap,defNumCategory);
				return;
			}
			if(OpenPmsDentalBusiness.Api.ImagesArea.ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: in its place, in one save
				OpenPmsDentalBusiness.Api.ImagesArea.CaptureFiled captureFiled=ImagingCapture.Save.UnsavedImageKeeper.FilePhoto(bitmap,
					GetPhotoUnsaved(controlImageDisplay,defNumCategory),out string messageKept);
				if(captureFiled==null || messageKept!="") {//also one that is in the chart into which this patient was merged
					MessageBox.Show(messageKept);
					return;
				}
				if(captureFiled.MountItem!=null && captureFiled.MountItem.ItemOrder>0) {
					ShowPlace(controlImageDisplay,captureFiled.MountItem,captureFiled.Document,bitmap);
					controlImageDisplay.formVideo_BitmapCapturedMount(sender,bitmap,captureFiled.Document);
					return;
				}
				FillImageSelector(false);
				SelectTreeNode1(captureFiled.MountItem==null ? new NodeTypeAndKey(EnumImageNodeType.Document,captureFiled.Document.DocNum)
					: new NodeTypeAndKey(EnumImageNodeType.Mount,captureFiled.MountItem.MountNum));
				return;
			}
			//Create corresponding image file. A photo that cannot be saved is kept on this computer.
			document=ImagingCapture.Save.UnsavedImageKeeper.SavePhoto(bitmap,() => ImageStore.Import(bitmap,defNumCategory,ImageType.Photo,_patient),
				() => GetPhotoUnsaved(controlImageDisplay,defNumCategory),out string messageUnsaved);
			if(document==null) {
				MessageBox.Show(messageUnsaved);
				return;
			}
			//mount selected
			if(controlImageDisplay!=null && controlImageDisplay.GetNodeTypeAndKey().NodeType==EnumImageNodeType.Mount) {
				controlImageDisplay.formVideo_BitmapCapturedMount(sender,bitmap,document);
				return;
			}
			//empty or don't have a mount selected
			FillImageSelector(false);
			SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum));
		}

		///<summary>What is kept with a photo of the Video window that could not be saved: the patient, and the empty slot of the mount it was for.</summary>
		private ImagingCapture.Photo.PhotoUnsaved GetPhotoUnsaved(ControlImageDisplay controlImageDisplay,long defNumCategory){
			ImagingCapture.Photo.PhotoUnsaved photoUnsaved=new ImagingCapture.Photo.PhotoUnsaved {
				PatNum=_patient.PatNum,PatientName=_patient.GetNameLF(),CategoryDefNum=defNumCategory,DateTimeTaken=DateTime.Now,
			};
			ODException.SwallowAnyException(() => {//whatever is wrong with the slot, the photo is kept for its patient
				int idx=controlImageDisplay==null || !controlImageDisplay.IsMountShowing() ? -1 : controlImageDisplay.GetIdxSelectedInMount();
				if(idx<0 || controlImageDisplay.GetDocumentShowing(idx)!=null){
					return;
				}
				MountItem mountItem=controlImageDisplay.GetListMountItems()[idx];
				photoUnsaved.MountNum=mountItem.MountNum;
				photoUnsaved.MountItemNum=mountItem.MountItemNum;
				photoUnsaved.Slot="Slot "+mountItem.ItemOrder;
				photoUnsaved.IsFlipped=controlImageDisplay.GetMountShowing().FlipOnAcquire;
				photoUnsaved.DegreesRotated=mountItem.RotateOnAcquire;
				photoUnsaved.ToothNumbers=mountItem.ToothNumbers;
			});
			return photoUnsaved;
		}

		///<summary>The blank forms through the OpenPMS API, or of the program's own folder when the server says that it doesn't serve them. The menu fills when the answer is there.</summary>
		private async void FillMenuForms(WpfControls.UI.ContextMenu contextMenuForms) {
			try {
				List<string> listNames=await System.Threading.Tasks.Task.Run(() => OpenPmsDentalBusiness.Api.ImagesArea.PracticeFiles.GetNames(OpenPmsDentalBusiness.Api.ImagesArea.PracticeFolder.Forms)
					??FileAtoZ.GetFilesInDirectory(FileAtoZ.CombinePaths(ImageStore.GetPreferredAtoZpath(),"Forms")).Select(x => Path.GetFileName(x)).ToList());
				foreach(string name in listNames.Where(x => Documents.IsAcceptableFileName(x))) {
					contextMenuForms.Add(name,menuForms_Click);
				}
			}
			catch(Exception ex) {//the menu stays empty, as when the folder can't be opened
				Logger.WriteException(ex,"READS-FILES");
			}
		}

		private void menuForms_Click(object sender,System.EventArgs e) {
			if(IsHoldingCommands) {
				return;
			}
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			if(!Security.IsAuthorized(EnumPermType.ImageCreate)) {//as every other import
				return;
			}
			string formName=((WpfControls.UI.MenuItem)sender).Text;
			Document doc;
			try {
				doc=ImageStore.ImportForm(formName,GetCurrentCategory(),_patient);
			}
			catch(Exception ex) {
				MessageBox.Show(ControlImageDisplay.GetTextAfter(Lan.g(this,"The form was not added."),ex));
				return;
			}
			FillImageSelector(false);
			SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Document,doc.DocNum));
			WhenSelected(() => ShowInfoOfNew(doc));//some of the fields might get changed, but not the filename
		}

		///<summary>This is the one for WinForms.</summary>
		private void menuTree_Click(object sender,System.EventArgs e) {
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			if(imageSelector.GetSelectedType()==EnumImageNodeType.None || imageSelector.GetSelectedType()==EnumImageNodeType.Category){
				return;//Probably the user has no patient selected
			}
			//Categories mostly blocked at the click
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return;
			}
			switch(menuTree.Items.IndexOf((ToolStripItem)sender)) {//MenuItem.Index was the item's place in menuTree
				case 0://print
					ToolBarPrint_Click(this,new EventArgs());
					break;
				case 1://delete
					controlImageDisplay.ToolBarDelete_Click(this,new EventArgs());
					break;
				case 2://info
					controlImageDisplay.ToolBarInfo_Click(this,new EventArgs());
					break;
				case 3://Tasks
					controlImageDisplay.ToolBarTasks_Click(this,new EventArgs());
					break;
			}
		}

		///<summary>This is the one for WPF</summary>
		private void menuTree_Click2(object sender,System.EventArgs e) {
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			if(imageSelector.GetSelectedType()==EnumImageNodeType.None || imageSelector.GetSelectedType()==EnumImageNodeType.Category){
				return;//Probably the user has no patient selected
			}
			//Categories mostly blocked at the click
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return;
			}

			if(((WpfControls.UI.MenuItem)sender).Name=="BeforeAfter"){
				OpenBeforeAfterOfChosen();
				return;
			}
			if(((WpfControls.UI.MenuItem)sender).Name=="Share"){
				ShareChosen();
				return;
			}
			if(HandleRegroupMenu(((WpfControls.UI.MenuItem)sender).Name)){
				return;//FB-2b-2: Split into Single Images, Group into Mount...
			}
			switch(((WpfControls.UI.MenuItem)sender).Name) {
				case "Print":
					ToolBarPrint_Click(this,new EventArgs());
					break;
				case "Delete":
					controlImageDisplay.ToolBarDelete_Click(this,new EventArgs());
					break;
				case "Info":
					controlImageDisplay.ToolBarInfo_Click(this,new EventArgs());
					break;
				case "Tasks":
					controlImageDisplay.ToolBarTasks_Click(this,new EventArgs());
					break;
			}
		}

		private void panelMain_Paint(object sender,PaintEventArgs e) {
			e.Graphics.Clear(Color.White);
		}

		private void panelNote_DoubleClick(object sender, EventArgs e){
			ToolBarSign_Click(this,new EventArgs());
		}

		private void panelSplitter_MouseDown(object sender,MouseEventArgs e) {
			_pointMouseDown=Control.MousePosition;
			_widthTree96StartDrag=_widthTree96;
			int yCenter=panelSplitter.Height/2;
			int buttonHeight=25;
			if(e.Y<yCenter-buttonHeight/2 || e.Y>yCenter+buttonHeight/2){
				return;
			}
			//clicked on the triangle
			_isTreeDockerCollapsing=true;//this won't toggle back until mouse up
			if(_isTreeDockerCollapsed){
				_isTreeDockerCollapsed=false;
			}
			else{
				_isTreeDockerCollapsed=true;
			}
			LayoutControls();
			panelSplitter.Invalidate();
		}

		private void panelSplitter_MouseLeave(object sender,EventArgs e) {
			Cursor=Cursors.Default;
		}
		
		private void panelSplitter_MouseMove(object sender,MouseEventArgs e) {
			int yCenter=panelSplitter.Height/2;
			int buttonHeight=25;
			if(e.Y<yCenter-buttonHeight/2 || e.Y>yCenter+buttonHeight/2){
				Cursor=Cursors.SizeWE;
			}
			else{
				Cursor=Cursors.Default;
			}
			if(Control.MouseButtons!=MouseButtons.Left){
				return;
			}
			#region Dragging
			if(_isTreeDockerCollapsing){
				return;
			}
			if(_isTreeDockerCollapsed){
				_isTreeDockerCollapsed=false;//undock
				_widthTree96StartDrag=0;
				panelSplitter.Invalidate();
			}
			Point pointDelta =new Point(Control.MousePosition.X-_pointMouseDown.X,Control.MousePosition.Y-_pointMouseDown.Y);
			float xDelta96=LayoutManager.UnscaleF(pointDelta.X);
			float widthNew=_widthTree96StartDrag+xDelta96;
			if(widthNew<0){
				widthNew=0;
			}
			//if(widthNew>500){
			//	widthNew=500;
			//}
			//No more limit
			_widthTree96=widthNew;
			LayoutControls();
			#endregion Dragging
		}

		private void panelSplitter_MouseUp(object sender,MouseEventArgs e) {
			_isTreeDockerCollapsing=false;
			Point pointDelta =new Point(Control.MousePosition.X-_pointMouseDown.X,Control.MousePosition.Y-_pointMouseDown.Y);
			if(pointDelta.X<0 //moved to left any amount
				&& _widthTree96==0 //until tree width collapsed
				&& !_isTreeDockerCollapsed) //and was not previously collapsed
			{//then collapse
				_isTreeDockerCollapsed=true;//auto collapse
				_widthTree96=_widthTree96StartDrag;//remember the width before the drag
				LayoutControls();
				panelSplitter.Invalidate();
			}
			//Save to db.  This happens for every single mouse up.
			//It does not save collapsed/expanded state, but only the expanded width.
			//Saves for this user only.
			UserOdPref userOdPref=UserOdPrefs.GetFirstOrDefault(x=>x.FkeyType==UserOdFkeyType.ImageSelectorWidth && x.UserNum==Security.CurUser.UserNum);
			if(userOdPref is null){
				userOdPref=new UserOdPref();
				userOdPref.UserNum=Security.CurUser.UserNum;
				userOdPref.FkeyType=UserOdFkeyType.ImageSelectorWidth;
			}
			userOdPref.ValueString=_widthTree96.ToStringNetFx();
			UserOdPrefs.Upsert(userOdPref);
			DataValid.SetInvalid(InvalidType.UserOdPrefs);
		}

		private void panelSplitter_Paint(object sender,PaintEventArgs e) {
			e.Graphics.SmoothingMode=SmoothingMode.HighQuality;
			PointF[] points=new PointF[3];
			float lengthSide=15;//LayoutManager.ScaleF(15f);
			float xCenter=panelSplitter.Width/2f;
			float yCenter=panelSplitter.Height/2f;
			if(_isTreeDockerCollapsed){
				xCenter+=0.5f;
				points[0]=new PointF(xCenter-lengthSide/4,yCenter-lengthSide/2);//top
				points[1]=new PointF(xCenter-lengthSide/4,yCenter+lengthSide/2);//bottom
				points[2]=new PointF(xCenter+lengthSide/4,yCenter);//right
			}
			else{
				xCenter-=1f;
				points[0]=new PointF(xCenter+lengthSide/4,yCenter-lengthSide/2);//top
				points[1]=new PointF(xCenter+lengthSide/4,yCenter+lengthSide/2);//bottom
				points[2]=new PointF(xCenter-lengthSide/4,yCenter);//left
			}
			e.Graphics.Clear(ColorOD.Control);
			using SolidBrush brush=new SolidBrush(ColorOD.Gray(70));
			e.Graphics.FillPolygon(brush,points);
		}

		///<summary>Occurs when a Pearl image result is received. Attempts to refresh the currently shown image.</summary>
		private void pearl_EventRefreshDisplay(object sender,EventArgs eventArgs) {
			if(IsDisposed) {
				return;
			}
			if(InvokeRequired) {
				Invoke((Action)(() => { pearl_EventRefreshDisplay(sender,eventArgs); }));
				return;
			}
			try {
				ControlImageDisplay controlImageDisplay=this.GetControlImageDisplaySelected();
				controlImageDisplay?.SetShowDrawings(_showDrawingsOD,_showDrawingsPearl,_listPearlCategoriesShown);
				labelAIProcessing.Visible=false;
				checkPearlShow.Visible=true;
				checkPearlToothParts.Visible=true;
				butPearlLayers.Visible=true;
				//FrmPearlLayers could have changed what is showing, so update docked checkboxes to match.
				checkPearlShow.Checked=_showDrawingsPearl;
				List<OpenPmsDentalBusiness.Pearl.EnumCategoryOD> listEnumCategoryODsToothParts=OpenPmsDentalBusiness.Bridges.Pearl.GetToothPartsCategoryODs();
				checkPearlToothParts.Checked=true;
				for(int i=0;i<listEnumCategoryODsToothParts.Count;i++) {
					if(!_listPearlCategoriesShown.Contains(listEnumCategoryODsToothParts[i])) {
						checkPearlToothParts.Checked=false;
						break;
					}
				}
				//Docked checkboxes could have changed what is showing, so update FrmPearlLayers to match.
				if(_frmPearlLayers!=null) {
					_frmPearlLayers.ListEnumCategoryODsShown=_listPearlCategoriesShown;
					_frmPearlLayers.ShowPearlLayers=_showDrawingsPearl;
					_frmPearlLayers.RefreshUI();
				}
				//Regenerate thumbnails when new Pearl drawings have been added
				if(sender is OpenPmsDentalBusiness.Bridges.Pearl) {
					controlImageDisplay.ClearObjects();
					NodeTypeAndKey nodeTypeAndKey=controlImageDisplay.GetNodeTypeAndKey();
					SetDocumentOrMount(nodeTypeAndKey,controlImageDisplay);
					controlImageDisplay.SelectTreeNode2(nodeTypeAndKey);
				}
				ThumbnailRefresh();
				LayoutControls();
			}
			catch(Exception ex) {
				ex.DoNothing();
			}
		}

		///<summary>Deletes Pearl annotations for the currently shown document/mount item. Triggered from FrmPearlLayers.</summary>
		private void pearl_EventClickDeleteAnnotations(object sender,EventArgs e) {
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay==null) {
				MessageBox.Show("No image selected.","Pearl AI");
				return;
			}
			long docNum=-1;
			bool isMountShowing=false;
			if(controlImageDisplay.IsMountItemSelected()) {
				isMountShowing=true;
				int idx=GetIdxSelectedInMount();
				docNum=GetDocumentShowing(idx).DocNum;
			}
			else if(controlImageDisplay.IsDocumentShowing()) {
				docNum=GetDocumentShowing(0).DocNum;
			}
			if(docNum==-1) {
				MessageBox.Show("No image selected.","Pearl AI");
				return;
			}
			if(!ImageSignaturePermissions.IsAuthorizedToEdit(GetDocumentShowing(isMountShowing ? GetIdxSelectedInMount() : 0))) {
				return;//deleting drawings, as with the eraser
			}
			DialogResult dialogResult=MessageBox.Show("Delete annotations for the currently selected "+(isMountShowing ? "mount item" : "document")+"?","Pearl AI",MessageBoxButtons.YesNo);
			if(dialogResult!=DialogResult.Yes) {
				return;//User clicked 'No' or closed the popup
			}
			if(docNum!=-1 && OpenPmsDentalBusiness.Api.ImagesArea.ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES
				if(!SetupListsL.TrySave(() => OpenPmsDentalBusiness.Api.ImagesArea.AnalysisSaves.Delete(docNum))) {
					return;
				}
			}
			else if(docNum!=-1) {
				ImageDraws.DeleteByDocNumAndVendor(docNum,EnumImageAnnotVendor.Pearl);
				PearlRequests.DeleteByDocNum(docNum);
			}
			//Regenerate thumbnails when Pearl drawings are deleted
			controlImageDisplay.ClearObjects();
			NodeTypeAndKey nodeTypeAndKey=controlImageDisplay.GetNodeTypeAndKey();
			SetDocumentOrMount(nodeTypeAndKey,controlImageDisplay);
			controlImageDisplay.SelectTreeNode2(nodeTypeAndKey);
			pearl_EventRefreshDisplay(sender,e);
		}

		private void printDocument_PrintPage(object sender,System.Drawing.Printing.PrintPageEventArgs e) {
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return;
			}
			controlImageDisplay.printDocument_PrintPage(sender,e);
		}

		private void sigBox_DoubleClick(object sender, EventArgs e){
			ToolBarSign_Click(this,new EventArgs());
		}

		private void sigBoxTopaz_DoubleClick(object sender,EventArgs e) {
			ToolBarSign_Click(this,new EventArgs());
		}

		private void textNote_DoubleClick(object sender, EventArgs e){
			ToolBarSign_Click(this,new EventArgs());
		}

		private void unmountedBar_Close(object sender, EventArgs e){
			_isAcquiring=false;
			SetUnmountedBarVisibility();
			LayoutControls();
		}

		///<summary>Delete in the unmounted bar: as Delete of the module. False when the image stays; why was said.</summary>
		private bool unmountedBar_DeleteDocument(Document document){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			return controlImageDisplay!=null && controlImageDisplay.DeleteUnmounted(document);
		}

		private void unmountedBar_RefreshParent(object sender, EventArgs e){
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return;
			}
			NodeTypeAndKey nodeTypeAndKey=controlImageDisplay.GetNodeTypeAndKey();
			SelectTreeNode1(nodeTypeAndKey);
		}

		private void unmountedBar_Remount(object sender, WpfControls.UI.UnmountedObj e){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null || !IsMountShowing() || e?.Document_==null){
				return;
			}
			if(e.MountItem_!=null && e.MountItem_.MountNum!=GetMountShowing().MountNum){//the area is the docked mount's, and a mount in a window of its own is selected
				MsgBox.Show(this,"This image belongs to another mount than the one that is selected. Click the mount above the unmounted images first.");
				return;
			}
			int idx=controlImageDisplay.GetIdxSelectedInMount();
			if(idx==-1){
				List<MountItem> listAvail=GetAvailSlots(1);
				if(listAvail is null){//no more available slots
					MsgBox.Show(this,"Please select an item in the mount first.");
					return;
				}
				idx=controlImageDisplay.GetListMountItems().IndexOf(listAvail[0]);
			}
			Size sizeBitmap=e.BitmapImage_==null ? Size.Empty : new Size(e.BitmapImage_.PixelWidth,e.BitmapImage_.PixelHeight);
			bool isRemounted=false;
			if(ImageSaveL.Save(() => isRemounted=MountRegroup.Remount(GetMountShowing(),e.MountItem_,e.Document_,sizeBitmap,controlImageDisplay.GetListMountItems()[idx],
				controlImageDisplay.GetDocumentShowing(idx)))==EnumImageSaved.Gone)
			{
				FillImageSelector(true);
			}
			if(!isRemounted){
				return;//no permission, or refused: the message was shown and nothing changed
			}
			SetIdxSelectedInMount(idx);
			NodeTypeAndKey nodeTypeAndKey=controlImageDisplay.GetNodeTypeAndKey();
			SelectTreeNode1(nodeTypeAndKey);
		}

		///<summary>FB-1: Retake of an existing radiograph in a mount (the unmounted bar's Retake, or "Retake X-ray..." on a slot), in viewing
		///mode as well as right after an acquisition. The capture session opens on this mount with the slot chosen; its Start moves the old image to
		///an unmounted item ("Retake: slot N") and takes the slot again. Closing the session before Start changes nothing. It used to move the image
		///out and then call an empty Start handler, so nothing was taken.</summary>
		private void RetakeInMount(ControlImageDisplay controlImageDisplay,int idx){
			if(_patient==null || controlImageDisplay==null || controlImageDisplay.IsDisposed || !controlImageDisplay.IsMountShowing()){
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ImageCreate)){
				return;
			}
			List<MountItem> listMountItems=controlImageDisplay.GetListMountItems();
			if(idx<0 || idx>=listMountItems.Count || listMountItems[idx].ItemOrder<=0 || controlImageDisplay.GetDocumentShowing(idx)==null){
				MsgBox.Show(this,"Select the X-ray to retake in the mount first.");
				return;
			}
			//As Unmount: Image Edit for the mount's date, and Signed Image Edit for a signed X-ray. Asked before anything opens.
			if(!ImageSignaturePermissions.IsAuthorizedToEditMount(controlImageDisplay.GetMountShowing(),new[]{ controlImageDisplay.GetDocumentShowing(idx) })){
				return;
			}
			MountItem mountItem=listMountItems[idx];
			List<MountItemGuide> listMountItemGuides=IsReadThroughApi ? controlImageDisplay.ViewShown?.ListGuides.ToList()??new List<MountItemGuide>()
				: MountItemGuides.GetForMountItems(listMountItems.Select(x => x.MountItemNum).ToList());
			if(ImagingCapture.Photo.PhotoSessionModel.IsPhotoMount(listMountItemGuides)){
				MsgBox.Show(this,"This is a photo mount. Retake photos from the camera session (Mount/Acquire with the camera).");
				return;
			}
			string workstation=ODEnvironment.MachineName;
			List<ImagingDevice> listImagingDevices=ImagingDevices.GetDeepCopy()
				.FindAll(x => (x.ComputerName=="" || x.ComputerName==workstation) && x.DeviceType==EnumImgDeviceType.TwainRadiograph);
			ImagingDevice imagingDevice;
			if(listImagingDevices.Count==0){
				MsgBox.Show(this,"No X-ray device is set up for this computer. Set one up in Setup, Imaging, Devices.");
				return;
			}
			if(listImagingDevices.Count==1){
				imagingDevice=listImagingDevices[0];
			}
			else{
				FrmMountAndAcquire frmMountAndAcquire=new FrmMountAndAcquire();
				frmMountAndAcquire.ShowDialog();
				if(frmMountAndAcquire.IsDialogCancel || frmMountAndAcquire.ImagingDeviceSelected==null){
					return;
				}
				imagingDevice=frmMountAndAcquire.ImagingDeviceSelected;
			}
			SelectTreeNode1(controlImageDisplay.GetNodeTypeAndKey());//the session opens on the mount showing (kept out of ControlImages.Acquire.cs, whose calls CaptureHookMirror counts)
			WhenSelected(() => {
				if(!TryAcquireWithCaptureSession(imagingDevice,null,mountItem.MountItemNum)){
					MsgBox.Show(this,"Retake needs the capture session, which is turned off on this computer (Capture settings, [Session] Enabled).");
				}
			});
		}

		private void unmountedBar_Retake(object sender, EventArgs e){
			//FB-1: the selected slot's X-ray is taken again with the capture session (RetakeInMount); the old "retake the previous image"
			//guess and its empty Start are gone.
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return;//should never happen
			}
			RetakeInMount(controlImageDisplay,controlImageDisplay.GetIdxSelectedInMount());
		}

		///<summary>Occurs when the slider moves.  UI is typically updated here.  Also see ScrollComplete.</summary>
		private void windowingSlider_Scroll(object sender,EventArgs e) {
			if(IsDocumentShowing()) {
				GetDocumentShowing(0).WindowingMin=windowingSlider.MinVal;
				GetDocumentShowing(0).WindowingMax=windowingSlider.MaxVal;
				InvalidateSettingsColor(doApplyAdjust:false);//IMG-P3b: the filters when the slider is let go (ScrollComplete)
			}
			if(IsMountItemSelected()) {
				int idx=GetIdxSelectedInMount();
				Document document=GetDocumentShowing(idx);
				document.WindowingMin=windowingSlider.MinVal;
				document.WindowingMax=windowingSlider.MaxVal;
				InvalidateSettingsColor(doApplyAdjust:false);
			}
		}

		///<summary>Occurs when user releases slider after moving.  Database is typically updated here.  Also see Scroll event.</summary>
		private void windowingSlider_ScrollComplete(object sender,EventArgs e) {
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			GetControlImageDisplaySelected()?.SaveWindowFromSlider();
			//IMG-P3b: the Enhance window takes this saved window, so its brightness/contrast neither undo it nor log it as theirs.
			if(_formImageEnhance!=null && !_formImageEnhance.IsDisposed){
				_formImageEnhance.SyncWindowFromImage();
			}
		}

		private void zoomSlider_EventResetTranslation(object sender, EventArgs e){
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return;
			}
			controlImageDisplay.ResetTranslation();
		}

		private void zoomSlider_EventZoomed(object sender, EventArgs e){
			//fires repeatedly while dragging
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return;
			}
			controlImageDisplay.ZoomSliderValue=zoomSlider.Value;
		}
		#endregion Methods - Event Handlers

		#region Methods - Event Handlers Toolbars
		private void ToolBarForms_Click(object sender, EventArgs e){
			MsgBox.Show(this,"Use the dropdown list.  Add forms to the list by copying image files into your A-Z folder, Forms.  Restart the program to see newly added forms.");
		}

		private void toolBarPaint_ButtonClick(object sender, ODToolBarButtonClickEventArgs e){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			if(e.Button.Tag.GetType()!=typeof(TB)) {
				return;
			}
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return;
			}
			switch((TB)e.Button.Tag) {
				case TB.ZoomOne:
					controlImageDisplay.ToolBarZoomOne_Click();
					break;
				case TB.Crop:
					SetDrawMode(EnumDrawMode.None);
					SetCropPanAdj(EnumCropPanAdj.Crop);
					break;
				case TB.Pan:
					SetDrawMode(EnumDrawMode.None);
					SetCropPanAdj(EnumCropPanAdj.Pan);
					break;
				case TB.Adj:
					SetDrawMode(EnumDrawMode.None);
					SetCropPanAdj(EnumCropPanAdj.Adj);
					break;
				case TB.Size:
					controlImageDisplay.ToolBarSize_Click();
					break;
				case TB.Flip:
					controlImageDisplay.ToolBarFlip_Click();
					break;
				case TB.RotateL:
					controlImageDisplay.ToolBarRotateL_Click();
					break;
				case TB.RotateR:
					controlImageDisplay.ToolBarRotateR_Click();
					break;
				case TB.Rotate180:
					controlImageDisplay.ToolBarRotate180_Click();
					break;
				case TB.DrawTool:
					ToolBarDraw_Click();
					break;
				case TB.Unmount:
					ToolBarUnmount_Click();
					break;
			}
		}

		private void ToolBarCopy_Click(object sender, EventArgs e){
			GetOrMakeControlImageDisplay().ToolBarCopy_Click(sender,e);
		}

		private void ToolBarCopyWithoutDrawings_Click(object sender,EventArgs e){
			GetOrMakeControlImageDisplay().ToolBarCopyWithoutDrawings_Click(sender,e);
		}

		private void ToolBarDelete_Click(object sender, EventArgs e){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			GetOrMakeControlImageDisplay().ToolBarDelete_Click(sender,e);
		}

		private void toolBarDraw_ButtonClick(object sender, ODToolBarButtonClickEventArgs e){
			if(e.Button.Tag.GetType()!=typeof(TB)) {
				return;
			}
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return;
			}
			//Owner, 2026-12-22: drawing needs Image Edit, and Signed Image Edit on a signed image. The measuring tool shows lengths to anybody; what it writes on the image is checked there.
			if(((TB)e.Button.Tag).In(TB.Text,TB.Line,TB.Pen,TB.Polygon,TB.Eraser,TB.ChangeColor,TB.EditPoints,TB.SetScale)
				&& !controlImageDisplay.IsAuthorizedToDraw())
			{
				return;
			}
			switch((TB)e.Button.Tag) {
				case TB.Color:
					ToolBarColor_Click();
					break;
				case TB.Text:
					SetDrawMode(EnumDrawMode.Text);
					break;
				case TB.Line:
					SetDrawMode(EnumDrawMode.Line);					
					break;
				case TB.Pen:
					SetDrawMode(EnumDrawMode.Pen);	
					break;
				case TB.Polygon:
					SetDrawMode(EnumDrawMode.Polygon);	
					break;
				case TB.Eraser:
					SetDrawMode(EnumDrawMode.Eraser);	
					break;
				case TB.ChangeColor:
					SetDrawMode(EnumDrawMode.ChangeColor);	
					break;
				case TB.EditPoints:
					SetDrawMode(EnumDrawMode.LineEditPoints);
					break;
				case TB.Measure:
					SetDrawMode(EnumDrawMode.LineMeasure);
					break;
				case TB.SetScale:
					SetDrawMode(EnumDrawMode.LineSetScale);
					break;
				case TB.Filter:
					ShowFilterWindow();
					break;
				case TB.Close:
					SetDrawMode(EnumDrawMode.None);
					panelDraw.Visible=false;
					LayoutControls();
					break;
			}
		}

		private void ToolBarExport_Click(object sender, EventArgs e){
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				MsgBox.Show(this,"Please select an item first.");
				return;
			}
			controlImageDisplay.ToolBarExport_Click();
		}

		private void ToolBarExportTIFF(object sender, EventArgs e){
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				MsgBox.Show(this,"Please select an item first.");
				return;
			}
			controlImageDisplay.ToolBarExport_Click(doExportAsTiff:true);
		}

		private void ToolBarImport_Click(object sender, EventArgs e){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			long defNumCategory=imageSelector.GetSelectedCategory();
			EnumImageNodeType enumImageNodeType=imageSelector.GetSelectedType();
			ControlImageDisplay controlImageDisplay=GetOrMakeControlImageDisplay();
			//The above line clears out the category information, so we might need to reset that.
			if(enumImageNodeType==EnumImageNodeType.Category) {
				NodeTypeAndKey nodeTypeAndKeyCategory=new NodeTypeAndKey(enumImageNodeType,defNumCategory);
				controlImageDisplay.ClearObjects();
				controlImageDisplay.SelectTreeNode2(nodeTypeAndKeyCategory);
			}
			controlImageDisplay.ToolBarImport_Click(sender,e);
			//handle the situation where they click cancel and no previous image was selected
			if(!controlImageDock.IsImageFloatSelected){
				return;
			}
			NodeTypeAndKey nodeTypeAndKey=controlImageDock.ControlImageDisplay_.GetNodeTypeAndKey();
			if(nodeTypeAndKey is null){
				return;//not sure how this would happen
			}
			if(nodeTypeAndKey.NodeType==EnumImageNodeType.None){
				SelectTreeNode1(null);//this makes the ControlImageDisplay go away
			}
		}
		
		private void ToolBarInfo_Click(object sender, EventArgs e){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			GetOrMakeControlImageDisplay().ToolBarInfo_Click(sender,e);
		}

		private void ToolBarEnhance_Click(object sender, EventArgs e){
			ShowEnhance(null);
		}

		///<summary>Opens the Enhance window (IMG-P3b), or brings it forward, on the selected image. One window, owned by the main window, at the
		///right edge of the module the first time.</summary>
		///<param name="controlImageDisplay">The display that asked (the A key, also from the image viewer window); null for the selected one.</param>
		private void ShowEnhance(ControlImageDisplay controlImageDisplay){
			if(_formImageEnhance==null || _formImageEnhance.IsDisposed){
				_formImageEnhance=new FormImageEnhance();
				Rectangle rectangleModule=RectangleToScreen(ClientRectangle);
				Rectangle rectangleArea=System.Windows.Forms.Screen.FromControl(this).WorkingArea;
				int x=Math.Min(rectangleModule.Right,rectangleArea.Right)-_formImageEnhance.Width-16;
				int y=Math.Max(rectangleArea.Top,rectangleModule.Top+80);
				_formImageEnhance.Location=new Point(Math.Max(rectangleArea.Left,x),y);
				_formImageEnhance.Show(FindForm());
			}
			_formImageEnhance.SetTarget(controlImageDisplay??GetControlImageDisplaySelected());
			_formImageEnhance.Activate();
		}

		private void ToolBarTeeth_Click(object sender, EventArgs e){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			GetOrMakeControlImageDisplay().ToolBarTeeth_Click();
		}

		///<summary>It says who gets the images: the wrong one of two with the same name was not seen before they had moved.</summary>
		private string GetMoveQuestion(string nameReceiver,bool isMount,int countPartners) {
			string what=!isMount ? countPartners==0 ? Lan.g(this,"Move selected item") : Lan.g(this,"Move this X-ray and its other image (the 16-bit original or the display image)")
				: countPartners==0 ? Lan.g(this,"Move the entire mount") : Lan.g(this,"Move the entire mount, with the 16-bit originals of its X-rays")+" ("+countPartners+"),";
			return what+" "+Lan.g(this,"to this patient?")+"\r\n\r\n"+nameReceiver;
		}

		private void ToolBarMoveToPatient(object sender, EventArgs e){
			if(!IsDocumentShowing() && !IsMountShowing()){
				MsgBox.Show(this,"Please select an item first.");
				return;
			}
			if(!MayEndSharing(GetControlImageDisplaySelected().GetDocNumsLeaving(isWholeMount:true,out long mountNumLeaving),mountNumLeaving)) {//a mount moves whole, also when a place in it is chosen
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ImageCreate)) {//for the other patient, as Paste asks for the one who gets the copy
				return;
			}
			//Moving deletes the original, so a signed image (or a mount holding one) also needs SignedImageEdit (24.4).
			if(IsMountShowing()) {
				if(!Security.IsAuthorized(EnumPermType.ImageDelete,GetMountShowing().DateCreated)) {
					return;
				}
				Document[] documentArrayMount=null;
				if(!ImageSaveL.TryRead(() => documentArrayMount=OpenPmsDentalBusiness.Api.ImagesArea.ImageRecords.GetDocumentsInMount(GetMountShowing().MountNum,_patient.PatNum).ToArray())) {
					return;
				}
				if(!ImageSignaturePermissions.IsAuthorizedForSigned(documentArrayMount)) {
					return;
				}
			}
			else {
				if(!ImageSignaturePermissions.IsAuthorizedToDelete(GetDocumentShowing(0))) {
					return;
				}
			}
			//As the database has them now; read again, and compared, when they are moved.
			Mount mount=IsMountShowing() ? GetMountShowing().Copy() : null;
			List<Document> listDocumentsMoved=null;
			bool isRead=ImageSaveL.TryRead(() => listDocumentsMoved=mount!=null ? OpenPmsDentalBusiness.Api.ImagesArea.ImageRecords.GetDocumentsInMount(mount.MountNum,_patient.PatNum)
				: new List<Document> { OpenPmsDentalBusiness.Api.ImagesArea.ImageRecords.GetDocument(GetDocumentShowing(0).DocNum,_patient.PatNum) }.FindAll(x => x!=null));
			if(!isRead) {
				return;
			}
			if(mount==null && listDocumentsMoved.Count==0) {
				MsgBox.Show(this,"Document was previously deleted.");
				return;
			}
			//IMG-DISP-2 (owner, 2026-12-02): a pair is never split across patients: the other image of each X-ray moves with it, after its own checks.
			List<Document> listPartners=IsReadThroughApi ? GetControlImageDisplaySelected().GetPartnersRouted(listDocumentsMoved) : DocumentPairs.GetPartners(listDocumentsMoved);
			if(listPartners==null) {
				return;
			}
			foreach(Document documentPartner in listPartners) {
				if(!Security.IsAuthorized(EnumPermType.ImageDelete,documentPartner.DateCreated) || !ImageSignaturePermissions.IsAuthorizedToDelete(documentPartner)) {
					return;
				}
			}
			//BUGS-IMAGES 2: what Delete checks (a task, a lab order, a sheet), and the documents of this patient's account.
			//READS-IMAGES: the API says it, before it moves anything.
			string refusal=IsReadThroughApi ? "" : ImageTransfer.GetMoveRefusal(listDocumentsMoved.Concat(listPartners).ToList(),mount==null ? 0 : mount.MountNum);
			if(refusal!="") {
				MsgBox.Show(refusal);
				return;
			}
			Patient patientOld=_patient;
			FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
			frmPatientSelect.ShowDialog();
			if(frmPatientSelect.IsDialogCancel){
				return;
			}
			if(frmPatientSelect.PatNumSelected==patientOld.PatNum) {
				MsgBox.Show(this,"This is the same patient; nothing was moved.");
				return;
			}
			string nameReceiver="";
			if(!ImageSaveL.TryRead(() => nameReceiver=Patients.GetLim(frmPatientSelect.PatNumSelected).GetNameLF())) {
				return;
			}
			string question=GetMoveQuestion(nameReceiver,mount!=null,listPartners.Count);
			NodeTypeAndKey nodeTypeAndKey;
			if(mount==null) {
				nodeTypeAndKey=new NodeTypeAndKey(EnumImageNodeType.Document,listDocumentsMoved[0].DocNum);
			}
			else {
				nodeTypeAndKey=new NodeTypeAndKey(EnumImageNodeType.Mount,mount.MountNum);
			}
			if(!MsgBox.Show(MsgBoxButtons.OKCancel,question)){
				return;
			}
			if(GetIdxSelectedInMount()>-1){
				SetIdxSelectedInMount(-1);
			}
			GlobalFormOpenDental.GoToModule(EnumModuleType.Imaging,patNum:frmPatientSelect.PatNumSelected);
			//The line above will close all undocked floaters and will clear any docked floater, so no file of the images is open here any more.
			//BUGS-IMAGES 1: the images keep their rows, and so everything on them; the files are copied, and the old ones go last.
			ImageTransfer.MoveResult moveResult;
			Cursor=Cursors.WaitCursor;
			try {
				using IDisposable saves=SavesOfShown();
				moveResult=IsReadThroughApi ? ImageTransfer.Move(listDocumentsMoved,mount,patientOld,new Patient { PatNum=frmPatientSelect.PatNumSelected },() => "")
					: ImageTransfer.Move(listDocumentsMoved,mount,patientOld,Patients.GetPat(frmPatientSelect.PatNumSelected));
			}
			catch(Exception ex) {
				moveResult=new ImageTransfer.MoveResult { Error=Lan.g(this,"The images could not be moved:")+" "+ex.Message };
			}
			finally {
				Cursor=Cursors.Default;
			}
			if(moveResult.Error!="") {
				GlobalFormOpenDental.GoToModule(EnumModuleType.Imaging,patNum:patientOld.PatNum);
				WhenPatientShown(patientOld.PatNum,() => SelectTreeNode1(nodeTypeAndKey));
				MsgBox.Show(moveResult.Error);
				return;
			}
			WhenPatientShown(frmPatientSelect.PatNumSelected,() => {
				FillImageSelector(false);
				SelectTreeNode1(nodeTypeAndKey);
			});
			if(moveResult.Warning!="") {
				MsgBox.Show(moveResult.Warning);
			}
		}

		private void ToolBarPaste_Click(object sender, EventArgs e){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			long defNumCategory=imageSelector.GetSelectedCategory();
			EnumImageNodeType enumImageNodeType=imageSelector.GetSelectedType();
			ControlImageDisplay controlImageDisplay=GetOrMakeControlImageDisplay();
			//The above line clears out the category information, so we might need to reset that.
			if(enumImageNodeType==EnumImageNodeType.Category) {
				NodeTypeAndKey nodeTypeAndKey=new NodeTypeAndKey(enumImageNodeType,defNumCategory);
				controlImageDisplay.ClearObjects();
				controlImageDisplay.SelectTreeNode2(nodeTypeAndKey);
			}
			controlImageDisplay.ToolBarPaste_Click(sender,e);
		}
		
		private void ToolBarPrint_Click(object sender,EventArgs e){
			if(!IsDocumentShowing() && !IsMountShowing()){
				MsgBox.Show(this,"Cannot print. No document currently selected.");
				return;
			}
			if(IsDocumentShowing()){
				if(Path.GetExtension(GetDocumentShowing(0).FileName).ToLower()==".pdf") {//Selected document is PDF, we handle differently than documents that aren't pdf.
					ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();//Will always work because we used IsDocumentShowing
					controlImageDisplay.PdfPrintPreview();
					return;
				}
			}
			PrintedItem printedItem;
			if(IsMountShowing()){
				printedItem=PrintedItem.OfRecord(PrintedKind.Mount,GetMountShowing().MountNum,_patient.PatNum,GetMountShowing().DateCreated,GetMountShowing().Description);
			}
			else{
				printedItem=PrintedItem.OfImage(PrintedKind.Image,GetDocumentShowing(0));
			}
			PrinterL.TryPrintOrDebugClassicPreview(printDocument_PrintPage,printedItem);
		}

		private void ToolBarPrintCategory(object sender, EventArgs e){
			if(!IsReadThroughApi && CloudStorage.IsCloudStorage) {
				MsgBox.Show("This feature is only supported when images and documents are stored on a local or network folder.");
				return;
			}
			long defNumCategory=imageSelector.GetSelectedCategory();//hidden or not
			//Grab list of documents in the selected category that aren't mountitems or PDFs
			Dictionary<long,OpenPmsDentalBusiness.Api.ImagesArea.ImageViewData> dictViews=null;
			List<Document> listDocuments;
			if(IsReadThroughApi) {
				listDocuments=GetRowsOfCategory(defNumCategory);
				dictViews=GetViewsToPrint(listDocuments.FindAll(x => x.DocNum!=0 && (ImageHelper.IsPicture(x.FileName) || x.FileName.ToLower().EndsWith(".pdf"))).Select(x => x.DocNum).ToList());
				if(dictViews==null) {
					return;
				}
				listDocuments=listDocuments.Select(x => dictViews.TryGetValue(x.DocNum,out OpenPmsDentalBusiness.Api.ImagesArea.ImageViewData imageViewData) ? imageViewData.Document.Copy() : x).ToList();
			}
			else {
				listDocuments=Documents.GetPatientData(_patient.PatNum);
			}
			List<Document> listDocumentsCategory=listDocuments.FindAll(x => x.DocCategory==defNumCategory
				&& x.MountItemNum==0//Mounts are not currently supported
				&& (dictViews==null || dictViews.ContainsKey(x.DocNum))
				&& (ImageHelper.IsPicture(x.FileName) || x.FileName.ToLower().EndsWith(".pdf")));
			if(listDocumentsCategory.IsNullOrEmpty())
			{
				MsgBox.Show("No supported files found in category. Supported file types are images and PDFs. Mounts are not supported at this time.");
				return;
			}
			using ControlImageDisplay controlImageDisplayPrint=new ControlImageDisplay();
			if(listDocumentsCategory.Count!=listDocuments.Count(x => x.DocCategory==defNumCategory)) {
				controlImageDisplayPrint.ShowError=true;//Some of the images in the category will not be printed. Let the user know.
			}
			controlImageDisplayPrint.PatientCur=_patient;
			controlImageDisplayPrint.SetShowDrawings(_showDrawingsOD,_showDrawingsPearl,_listPearlCategoriesShown);
			//Create one big pdf of all the documents being printed.
			string path="";
			try {
				using IDisposable filesAsRead=IsReadThroughApi ? OpenPmsDentalBusiness.Api.ImagesArea.ImageFiles.UseAsRead() : null;
				path=controlImageDisplayPrint.CreatePDF(listDocumentsCategory,dictViews);
			}
			catch (Exception ex) {
				FriendlyException.Show("Error occurred while printing",ex);
				return;
			}
			if(File.Exists(path)) {
				controlImageDisplayPrint.PrintPDF(path);
				ProgressWin progressWin=new ProgressWin();
				progressWin.StartingMessage=Lans.g(this,"Printing...");
				progressWin.ActionMain=() =>
				{
					while(true) {
						if(!controlImageDisplayPrint.IsPrinting || progressWin.IsCancelled) {
							break;
						}
						Thread.Sleep(1000);//Block the UI while printing is completed async. This protects against threading issues
					}
				};
				progressWin.ShowDialog();
			}
			if(controlImageDisplayPrint.ShowError) {
				MsgBox.Show(this,"One or more documents failed to print.\r\nSupported document types are images and PDFs.");
				controlImageDisplayPrint.ShowError=false;
			}
		}

		private void ToolBarProgram_Click(object sender,EventArgs e){
			System.Windows.FrameworkElement frameworkElementSender=(System.Windows.FrameworkElement)sender;
			Program program=(Program)frameworkElementSender.Tag;//Could be ToolBarButton or MenuItem
			if(program.ProgName!=ProgramName.Pearl.ToString()){
				WpfControls.ProgramL.Execute(program.ProgramNum,_patient);
				return;
			}
			//All code below this line in this method handles the Pearl program link buttons.
			//The Pearl button can only work from the Imaging module, so we handle it here.
			//these first few ifs are copied from ProgramL, because we are skipping that and doing our own here.
			//if(patient!=null && PrefC.GetBool(PrefName.ShowFeaturePatientClone)) {
			//	patient=Patients.GetOriginalPatientForClone(patient);//not sure if this is needed for Imaging. Doesn't seem right.
			//}
			if(!Programs.IsEnabled(program.ProgramNum)) {
				return;//Toolbar buttons only show for enabled program links.
			}
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay==null) {
				MsgBox.Show("ProgramLinks","Image not selected.");
				return;
			}
			if(controlImageDisplay.IsLoadingPictures) {
				MsgBox.Show(this,"The pictures are still being loaded. Please try again in a moment.");
				return;
			}
			List<Bitmap> listBitmaps=controlImageDisplay.GetListBitmaps();
			if(listBitmaps.IsNullOrEmpty()) {
				return;
			}
			Document document=null;
			if(IsMountShowing()){
				List<MountItem> listMountItems=controlImageDisplay.GetListMountItems();
				for(int i=0;i<listBitmaps.Count;i++) {
					document=controlImageDisplay.GetDocumentShowing(i);
					if(listBitmaps[i]==null || document==null) {
						continue;
					}
					OpenPmsDentalBusiness.Bridges.Pearl pearl=OpenPmsDentalBusiness.Bridges.Pearl.SetupPearlForSendingSingle(_patient,document,listBitmaps[i],mountItem:listMountItems[i],isBitmapAsShown:true);
					pearl?.SendOnThread();
				}
			}
			else{//one doc
				document=GetDocumentShowing(0);
				//Look for existing request for this document and skip if one is found.
				PearlRequest pearlRequest=GetAnalysis(document.DocNum);
				if(!PearlRequests.CanSendToPearl(pearlRequest)) {//V-PEARL1: sent again only after a failed upload, a timeout or a processing failure.
					MsgBox.Show(PearlRequests.GetCannotSendText(pearlRequest));
					return;
				}
				OpenPmsDentalBusiness.Bridges.Pearl pearl=OpenPmsDentalBusiness.Bridges.Pearl.SetupPearlForSendingSingle(_patient,document,listBitmaps[0]);
				pearl?.SendOnThread();
			}
			if(_listPearlCategoriesShown.IsNullOrEmpty()) {//if no Pearl annotations are set to show right now
				//turn them all on so that user can see result
				_listPearlCategoriesShown=Enum.GetValues(typeof(OpenPmsDentalBusiness.Pearl.EnumCategoryOD))
					.Cast<OpenPmsDentalBusiness.Pearl.EnumCategoryOD>().ToList();
			}
		}

		///<summary>Valid values for scanType are "doc","xray",and "photo"</summary>
		private void ToolBarScan_Click(ImageType imgType){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			if(!Security.IsAuthorized(EnumPermType.ImageCreate)) {
				return;
			}	
			if(!TryBeginScan(out Patient patientScanned,out long defNumCategory)) {
				return;
			}
			Cursor=Cursors.WaitCursor;
			Bitmap bitmapScanned=null;
			IntPtr handleDIB=IntPtr.Zero;
			try {
				Twain.ActivateEZTwain();
			}
			catch {
				Cursor=Cursors.Default;
				MsgBox.Show(this,"EzTwain4.dll not found.  Please run the setup file in your images folder.");
				return;
			}
			if(IsDisposed) {
				return;//Possibly the form was being closed as the user clicked the scan button. 
			}
			if(ComputerPrefs.LocalComputer.ScanDocSelectSource) {
				if(!EZTwain.SelectImageSource(this.Handle)) {//dialog to select source
					Cursor=Cursors.Default;
					return;//User clicked cancel.
				}
			}
			EZTwain.SetHideUI(!ComputerPrefs.LocalComputer.ScanDocShowOptions);
			if(!EZTwain.OpenDefaultSource()) {//if it can't open the scanner successfully
				Cursor=Cursors.Default;
				MsgBox.Show(this,"Default scanner could not be opened.  Check that the default scanner works from Windows Control Panel and from Windows Fax and Scan.");
				return;
			}
			EZTwain.SetResolution(ComputerPrefs.LocalComputer.ScanDocResolution);
			if(ComputerPrefs.LocalComputer.ScanDocGrayscale) {
				EZTwain.SetPixelType(1);//8-bit grayscale - only set if scanner dialog will not show
			}
			else {
				EZTwain.SetPixelType(2);//24-bit color
			}
			EZTwain.SetJpegQuality(ComputerPrefs.LocalComputer.ScanDocQuality);
			EZTwain.SetXferMech(EZTwain.XFERMECH_MEMORY);
			Cursor=Cursors.Default;
			handleDIB=EZTwain.Acquire(this.Handle);//This is where the options dialog would come up. The settings above will not populate this window.
			int errorCode=EZTwain.LastErrorCode();
			if(errorCode!=0) {
				if(errorCode==(int)EZTwainErrorCode.EZTEC_USER_CANCEL) {//19
																																//message="\r\nScanning cancelled.";//do nothing
					return;
				}
				else if(errorCode==(int)EZTwainErrorCode.EZTEC_JPEG_DLL) {//22
					MessageBox.Show("Missing dll\r\n\r\nRequired file EZJpeg.dll is missing.");
					return;
				}
				else if(errorCode==(int)EZTwainErrorCode.EZTEC_0_PAGES) {//38
																																 //message="\r\nScanning cancelled.";//do nothing
					return;
				}
				else if(errorCode==(int)EZTwainErrorCode.EZTEC_NO_PDF) {//43
					MessageBox.Show("Missing dll\r\n\r\nRequired file EZPdf.dll is missing.");
					return;
				}
				else if(errorCode==(int)EZTwainErrorCode.EZTEC_DEVICE_PAPERJAM) {//76
					MessageBox.Show("Paper jam\r\n\r\nPlease check the scanner document feeder and ensure there path is clear of any paper jams.");
					return;
				}
				//else if(errorCode==(int)EZTwainErrorCode.EZTEC_DS_FAILURE) {//5
				//message="Duplex failure\r\n\r\nDuplex mode without scanner options window failed. Try enabling the scanner options window or disabling duplex mode.";
				//The error message above is flat out wrong, at least sometimes.  In many cases, it's a harmless failure to disable, and scan was actually successful.
				//}
				//return;//Error messages should not normally block continuation.
			}
			if(handleDIB==(IntPtr)0) {
				MsgBox.Show(EZTwain.LastErrorText());
				return;
			}
			double xdpi=EZTwain.DIB_XResolution(handleDIB);
			double ydpi=EZTwain.DIB_XResolution(handleDIB);
			IntPtr handleBitmap=EZTwain.DIB_ToDibSection(handleDIB);
			try {
				bitmapScanned=Bitmap.FromHbitmap(handleBitmap);//Sometimes throws 'A generic error occurred in GDI+.'
			}
			catch(Exception ex) {
				FriendlyException.Show(Lan.g(this,"Error scanning")+": "+ex.Message,ex);
				return;
			}			
			bitmapScanned.SetResolution((float)xdpi,(float)ydpi);
			try {
				Clipboard.SetImage(bitmapScanned);//We do this because a customer requested it, and some customers probably use it.
			}
			catch {
				//Rarely, setting the clipboard image fails, in which case we should ignore the failure because most people do not use this feature.
			}
			Document doc=SaveScan(bitmapScanned,imgType,patientScanned,defNumCategory);
			bitmapScanned.Dispose();
			if(handleDIB!=IntPtr.Zero) {
				EZTwain.DIB_Free(handleDIB);
			}
			Cursor=Cursors.Default;
			if(doc!=null && IsScanShown(patientScanned)) {
				FillImageSelector(false);//Reload and keep new document selected.
				SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Document,doc.DocNum));
				WhenSelected(() => ShowInfoOfNew(GetDocumentShowing(0)??doc));
			}
		}

		private void ToolBarScanDoc_Click(object sender,EventArgs e){
			ToolBarScan_Click(ImageType.Document);
		}

		private void ToolBarScanMulti_Click(object sender,EventArgs e) {
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			if(!Security.IsAuthorized(EnumPermType.ImageCreate)) {
				return;
			}
			if(!TryBeginScan(out Patient patientScanned,out long defNumCategory)) {
				return;
			}
			string tempFile=PrefC.GetRandomTempFile(".pdf");
			try {
				Twain.ActivateEZTwain();
			}
			catch {
				Cursor=Cursors.Default;
				MsgBox.Show(this,"EzTwain4.dll not found.  Please run the setup file in your images folder.");
				return;
			}
			if(IsDisposed) {
				return;//Possibly the form was being closed as the user clicked the scan button. 
			}
			if(ComputerPrefs.LocalComputer.ScanDocSelectSource) {
				if(!EZTwain.SelectImageSource(this.Handle)) {
					return;//User clicked cancel.
				}
			}
			//EZTwain.LogFile(7);//Writes at level 7 (very detailed) in the C:\eztwain.log text file. Useful for getting help from EZTwain support on their forum.
			EZTwain.SetHideUI(!ComputerPrefs.LocalComputer.ScanDocShowOptions);
			EZTwain.PDF_SetCompression((int)this.Handle,(int)ComputerPrefs.LocalComputer.ScanDocQuality);
			if(!EZTwain.OpenDefaultSource()) {//if it can't open the scanner successfully
				MsgBox.Show(this,"Default scanner could not be opened.  Check that the default scanner works from Windows Control Panel and from Windows Fax and Scan.");
				Cursor=Cursors.Default;
				return;
			}
			bool duplexEnabled=EZTwain.EnableDuplex(ComputerPrefs.LocalComputer.ScanDocDuplex);//This line seems to cause problems.
			if(ComputerPrefs.LocalComputer.ScanDocGrayscale) {
				EZTwain.SetPixelType(1);//8-bit grayscale
			}
			else {
				EZTwain.SetPixelType(2);//24-bit color
			}
			EZTwain.SetResolution(ComputerPrefs.LocalComputer.ScanDocResolution);
			EZTwain.AcquireMultipageFile(this.Handle,tempFile);//This is where the options dialog will come up if enabled. This will ignore and override the settings above.
			int errorCode=EZTwain.LastErrorCode();
			if(errorCode!=0) {
				if(errorCode==(int)EZTwainErrorCode.EZTEC_USER_CANCEL) {//19
					//message="\r\nScanning cancelled.";//do nothing
					return;
				}
				else if(errorCode==(int)EZTwainErrorCode.EZTEC_JPEG_DLL) {//22
					MessageBox.Show("Missing dll\r\n\r\nRequired file EZJpeg.dll is missing.");
					return;
				}
				else if(errorCode==(int)EZTwainErrorCode.EZTEC_0_PAGES) {//38
					//message="\r\nScanning cancelled.";//do nothing
					return;
				}
				else if(errorCode==(int)EZTwainErrorCode.EZTEC_NO_PDF) {//43
					MessageBox.Show("Missing dll\r\n\r\nRequired file EZPdf.dll is missing.");
					return;
				}
				else if(errorCode==(int)EZTwainErrorCode.EZTEC_DEVICE_PAPERJAM) {//76
					MessageBox.Show("Paper jam\r\n\r\nPlease check the scanner document feeder and ensure the path is clear of any paper jams.");
					return;
				}
				//else if(errorCode==(int)EZTwainErrorCode.EZTEC_DS_FAILURE) {//5
					//message="Duplex failure\r\n\r\nDuplex mode without scanner options window failed. Try enabling the scanner options window or disabling duplex mode.";
					//The error message above is flat out wrong, at least sometimes.  In many cases, it's a harmless failure to disable, and scan was actually successful.
				//}
				MessageBox.Show(Lan.g(this,"Unable to scan. Please make sure you can scan using other software. Error: "+errorCode+" "+EZTwain.LastErrorText()));
				//return;//Error messages should not normally block continuation.
			}
			NodeTypeAndKey nodeTypeAndKey=null;
			bool copied=true;
			Document doc=null;
			try {
				doc=_funcScanSave(tempFile,defNumCategory,patientScanned);
			}
			catch(Exception ex) {
				MessageBox.Show(ImagesInDatabase.GetTextNotSaved(ex,"",Lan.g(this,"Unable to copy file, May be in use: ")+ex.Message)
					+"\r\n\r\n"+Lan.g(this,"The scanned pages stay on this computer until the program is closed. Import them from:")+"\r\n"+tempFile);
				copied = false;
			}
			if(copied && !IsScanShown(patientScanned)) {
				DeleteScanFile(tempFile);
				return;
			}
			if(copied) {
				FillImageSelector(false);
				SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Document,doc.DocNum));
				if(IsReadThroughApi) {
					WhenSelected(() => ShowInfoOfNew(GetDocumentShowing(0)??doc));
					ImageStore.TryDeleteFile(tempFile,actInUseException:(msg) => MsgBox.Show(msg));
					return;
				}
				FrmDocInfo frmDocInfo=new FrmDocInfo(_patient,doc,isDocCreate:true);
				frmDocInfo.ShowDialog();//some of the fields might get changed, but not the filename 
				if(frmDocInfo.IsDialogCancel) {
					DeleteDocument(false,false,doc);
				}
				else {
					nodeTypeAndKey=new NodeTypeAndKey(EnumImageNodeType.Document,doc.DocNum);
					SetDocumentShowing(0,doc.Copy());
				}
			}
			if(copied) {//else they would have to be scanned again
				ImageStore.TryDeleteFile(tempFile
					,actInUseException:(msg) => MsgBox.Show(msg)//Informs user when a 'file is in use' exception occurs.
				);
			}
			//Reselect the last successfully added node when necessary. js This code seems to be copied from import multi.  Simplify it.
			if(doc!=null && !new NodeTypeAndKey(EnumImageNodeType.Document,doc.DocNum).Equals(nodeTypeAndKey)) {
				SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Document,doc.DocNum));
			}
			FillImageSelector(true);
		}

		private void ToolBarScanPhoto_Click(object sender,EventArgs e){
			ToolBarScan_Click(ImageType.Photo);
		}

		private void ToolBarScanXRay_Click(object sender,EventArgs e){
			ToolBarScan_Click(ImageType.Radiograph);
		}

		private void ToolBarSign_Click(object sender,EventArgs e){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			if(_listFormImageFloats.Count==0 && controlImageDock.ControlImageDisplay_==null){
				MsgBox.Show(this,"No image selected.");//just in case
				return;
			}
			if(!controlImageDock.IsImageFloatSelected){
				MsgBox.Show(this,"Signature and note only works if the docked image is selected first.");
				return;
			}
			if(imageSelector.GetSelectedType()!=EnumImageNodeType.Document){
				return;
			}
			//24.4: ImageSignatureCreate to sign an unsigned image, SignedImageEdit to change or remove a signature.
			if(!ImageSignaturePermissions.IsAuthorizedToSign(GetDocumentShowing(0))) {
				return;
			}
			//Show the underlying panel note box while the signature is being filled.
			panelNote.Visible=true;
			LayoutControls();
			//Display the document signature form.
			FrmDocSign frmDocSign=new FrmDocSign(GetDocumentShowing(0),_patient);//Updates our local document and saves changes to db also.
			Point pointLocal=new Point(panelSplitter.Left,Height);
			Point pointScreen=PointToScreen(pointLocal);
			frmDocSign.PointLLStart=pointScreen;
			frmDocSign.ShowDialog();
			FillImageSelector(true);
			//Adjust visibility of panel note based on changes made to the signature above.
			SetPanelNoteVisibility();
			//Resize controls in our window to adjust for a possible change in the visibility of the panel note control.
			LayoutControls();
			//Update the signature and note with the new data.
			FillSignature();
		}

		public void ToolBarUnmount_Click(){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			if(!IsMountShowing()){
				//should never happen
				MsgBox.Show(this,"Only for mounts.");
				return;
			}
			if(!IsMountItemSelected()){
				MsgBox.Show(this,"Please select an image in the mount first.");
				return;
			}
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return;//shouldn't happen
			}
			int idx=controlImageDisplay.GetIdxSelectedInMount();
			bool isUnmounted=false;
			if(ImageSaveL.Save(() => isUnmounted=MountRegroup.Unmount(GetMountShowing(),controlImageDisplay.GetListMountItems()[idx],controlImageDisplay.GetDocumentShowing(idx)))
				==EnumImageSaved.Gone)
			{
				FillImageSelector(true);
			}
			if(!isUnmounted){
				return;//no permission, or refused: the message was shown and nothing changed
			}
			NodeTypeAndKey nodeTypeAndKey=controlImageDisplay.GetNodeTypeAndKey();
			SelectTreeNode1(nodeTypeAndKey);
		}

		#region Camera session (IMG-P4b)
		private void contextMenuCamera_Opened(object sender,System.Windows.RoutedEventArgs e){
			List<MountDef> listMountDefs;
			try{
				listMountDefs=new ImagingCapture.Photo.OdPhotoStore().GetPhotoMountDefs();
			}
			catch(Exception ex){
				ex.DoNothing();//no database: the menu still offers quick photos
				listMountDefs=new List<MountDef>();
			}
			FillCameraMenu((WpfControls.UI.ContextMenu)sender,listMountDefs);
		}

		///<summary>The Camera menu: a new photo mount of each photo mount definition (owner design: photo series), Quick photos, and the Video
		///window.</summary>
		private void FillCameraMenu(WpfControls.UI.ContextMenu contextMenuCamera,List<MountDef> listMountDefs){
			contextMenuCamera.ClearMenuItemsClickEvent();
			contextMenuCamera.Items.Clear();
			if(ImageShareCalls.IsServed()){
				contextMenuCamera.Add(Lan.g(this,"Same views as last time"),menuCameraSameViews_Click);
				contextMenuCamera.AddSeparator();
			}
			for(int i=0;i<listMountDefs.Count;i++){
				contextMenuCamera.Add(listMountDefs[i].Description,menuCameraMount_Click,listMountDefs[i]);
			}
			if(listMountDefs.Count==0){
				WpfControls.UI.MenuItem menuItemNone=new WpfControls.UI.MenuItem(Lan.g(this,"No photo mounts (Setup, Imaging, Devices, Add standard templates)"));
				menuItemNone.IsEnabled=false;
				contextMenuCamera.Add(menuItemNone);
			}
			contextMenuCamera.AddSeparator();
			contextMenuCamera.Add(Lan.g(this,"Quick photos"),menuCameraQuick_Click);
			int countUnsaved=ImagingCapture.Photo.PhotoQuarantine.List().Count;
			if(countUnsaved>0){
				contextMenuCamera.Add(Lan.g(this,"Unsaved photos")+" ("+countUnsaved+")...",menuCameraUnsaved_Click);
			}
			contextMenuCamera.AddSeparator();
			contextMenuCamera.Add(Lan.g(this,"Video window (single photos)..."),menuCameraVideo_Click);
		}

		private void menuCameraMount_Click(object sender,System.Windows.RoutedEventArgs e){
			MountDef mountDef=((System.Windows.FrameworkElement)sender).Tag as MountDef;
			if(mountDef!=null){
				StartCameraSession(mountDef);
			}
		}

		private void menuCameraQuick_Click(object sender,System.Windows.RoutedEventArgs e){
			StartCameraSession(null);
		}

		///<summary>Files the photos a camera session could not save (IMG-P4b-3), each to the patient it was taken for: into its slot when that is
		///still empty, else unmounted. Needs ImageCreate.</summary>
		private void menuCameraUnsaved_Click(object sender,System.Windows.RoutedEventArgs e){
			if(!Security.IsAuthorized(EnumPermType.ImageCreate)){
				return;
			}
			List<ImagingCapture.Photo.PhotoUnsaved> listPhotos=ImagingCapture.Photo.PhotoQuarantine.List();
			if(listPhotos.Count==0){
				return;
			}
			string patients=string.Join("\r\n",listPhotos.GroupBy(x => x.PatNum).Select(x => x.First().PatientName+" (PatNum "+x.Key+"): "+x.Count()));
			if(!MsgBox.Show(MsgBoxButtons.OKCancel,Lan.g(this,"File the unsaved photos to the patients they were taken for?")+"\r\n\r\n"+patients)){
				return;
			}
			ImagingCapture.Photo.OdPhotoStore odPhotoStore=new ImagingCapture.Photo.OdPhotoStore();
			List<string> listErrors=new List<string>();
			int countFiled=0;
			for(int i=0;i<listPhotos.Count;i++){
				string error=ImagingCapture.Photo.PhotoQuarantine.FileOne(odPhotoStore,listPhotos[i],out bool isFiled,out bool isWaiting);
				if(isWaiting){
					listErrors.Add(error);//the server is away: the others would wait for it too
					break;
				}
				if(isFiled){
					countFiled++;
				}
				if(error!=""){
					listErrors.Add(System.IO.Path.GetFileName(listPhotos[i].PathImage)+(isFiled ? " ("+Lan.g(this,"filed")+")" : "")+": "+error);
				}
			}
			string result=Lan.g(this,"Photos filed")+": "+countFiled+(listErrors.Count==0 ? "" : "\r\n"+Lan.g(this,"Problems")+":\r\n"+string.Join("\r\n",listErrors));
			if(_patient!=null && listPhotos.Any(x => x.PatNum==_patient.PatNum)){
				FillImageSelector(true);
			}
			MsgBox.Show(result);
		}

		private void controlCameraSession_EventFullScreenToggle(object sender,EventArgs e){
			ControlCameraSession controlCameraSession=_controlCameraSession;
			if(controlCameraSession==null || controlCameraSession!=sender){
				return;
			}
			if(_formCameraFullScreen!=null){
				ExitCameraFullScreen();
				return;
			}
			//The session in its own window (owner, 2026-11-26, replacing design C1's borderless full screen): an ordinary window with the
			//Windows title bar, minimise, maximise and close, so it can be dragged to another monitor (the one facing the patient) and maximised
			//there. It opens maximised on the monitor the module is on, as full screen did; owned by the main window, not topmost.
			Form form=new Form();
			form.FormBorderStyle=FormBorderStyle.Sizable;
			form.StartPosition=FormStartPosition.Manual;
			Rectangle rectangleWorking=System.Windows.Forms.Screen.FromControl(this).WorkingArea;
			form.Bounds=new Rectangle(rectangleWorking.X+rectangleWorking.Width/8,rectangleWorking.Y+rectangleWorking.Height/8,
				rectangleWorking.Width*3/4,rectangleWorking.Height*3/4);//the size it restores to
			form.WindowState=FormWindowState.Maximized;
			form.ShowInTaskbar=true;
			form.Text=Lan.g(this,"Camera");
			form.BackColor=Color.Black;
			form.FormClosing+=(senderForm,eClosing) => {
				if(_formCameraFullScreen==form && eClosing.CloseReason==CloseReason.UserClosing){
					eClosing.Cancel=true;//the window's X and Alt+F4 go back to the module; End ends the session
					BeginInvoke((Action)ExitCameraFullScreen);
				}
			};
			Controls.Remove(controlCameraSession);
			controlCameraSession.Dock=DockStyle.Fill;
			form.Controls.Add(controlCameraSession);
			UiPlainWindow.Attach(form);//DASH-THEME: the look and title bar of the program's windows (docs/specs/dash-theme.md)
			_formCameraFullScreen=form;
			form.Show(FindForm());
			controlCameraSession.Focus();
		}

		///<summary>Puts the session back into the module and closes the full-screen window.</summary>
		private void ExitCameraFullScreen(){
			Form form=_formCameraFullScreen;
			if(form==null){
				return;
			}
			_formCameraFullScreen=null;
			ControlCameraSession controlCameraSession=_controlCameraSession;
			if(controlCameraSession!=null && controlCameraSession.Parent==form){
				form.Controls.Remove(controlCameraSession);
				controlCameraSession.Dock=DockStyle.None;
				Controls.Add(controlCameraSession);
				LayoutControls();
				controlCameraSession.Focus();
			}
			form.Close();
			form.Dispose();
		}

		///<summary>UI-ORG-1: ends the module's camera session, if one runs (one program at a time can use the camera), before Setup > Imaging > Camera
		///opens the camera for its settings.</summary>
		public void EndCameraSession(){
			_controlCameraSession?.End();
		}

		private void menuCameraVideo_Click(object sender,System.Windows.RoutedEventArgs e){
			_controlCameraSession?.End();//one program at a time can use the camera
			ToolBarVideo_Click(sender,EventArgs.Empty);
		}

		///<summary>The Camera button (and Ctrl+Shift+P): a photo mount of today that is selected and has an empty photo slot is filled on;
		///otherwise what Setup's "Camera button opens" says (IMG-CAMBUTTON, docs/specs/imaging-camera-button.md: quick photos by default, the last
		///session used, or a particular photo mount layout; a layout that is gone starts quick photos and is logged). CameraButtonDecision decides.
		///</summary>
		private void ToolBarCamera_Click(object sender,EventArgs e){
			if(_patient==null || _patient.PatNum==0){
				return;
			}
			ImagingCapture.Photo.OdPhotoStore odPhotoStore=new ImagingCapture.Photo.OdPhotoStore();
			ImagingCapture.Photo.PhotoMountState photoMountStateSelected=null;
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay!=null && controlImageDisplay.GetNodeTypeAndKey().NodeType==EnumImageNodeType.Mount){
				ImagingCapture.Photo.PhotoMountState photoMountState=odPhotoStore.GetMountState(controlImageDisplay.GetNodeTypeAndKey().PriKey);
				if(photoMountState!=null && photoMountState.Mount.DateCreated.Date==DateTime.Today && photoMountState.ListSlots.Any(x => !x.IsFilled)){
					photoMountStateSelected=photoMountState;
				}
			}
			List<MountDef> listMountDefs=new List<MountDef>();
			if(photoMountStateSelected==null && !ImageSaveL.TryRead(() => listMountDefs=odPhotoStore.GetPhotoMountDefs())){
				return;
			}
			ImagingCapture.Photo.CameraButtonChoice cameraButtonChoice=ImagingCapture.Photo.CameraButtonSetting.Get();
			ImagingCapture.Photo.CameraButtonStart cameraButtonStart=ImagingCapture.Photo.CameraButtonDecision.Decide(cameraButtonChoice,
				_mountDefNumCameraLast,listMountDefs.Select(x => x.MountDefNum).ToList(),photoMountStateSelected!=null);
			switch(cameraButtonStart.Kind){
				case ImagingCapture.Photo.CameraButtonStartKind.ContinueSelected:
					if(Security.IsAuthorized(EnumPermType.ImageCreate)){
						StartCameraSessionCore(photoMountStateSelected.Mount,photoMountStateSelected.Mount.DocCategory);
					}
					return;
				case ImagingCapture.Photo.CameraButtonStartKind.NewPhotoMount:
					StartCameraSession(listMountDefs.First(x => x.MountDefNum==cameraButtonStart.MountDefNum));
					return;
				default:
					if(cameraButtonStart.IsFallback){
						Logger.WriteLine("IMG-CAMBUTTON: the photo mount layout MountDefNum "+cameraButtonChoice.MountDefNum
							+" that Setup's Camera button opens is not a photo mount layout any more; quick photos started.","Imaging");
					}
					StartCameraSession(null);
					return;
			}
		}

		///<summary>Starts a camera session: a new photo mount of mountDef for today, or quick photos when mountDef is null. Needs ImageCreate.
		///</summary>
		private void StartCameraSession(MountDef mountDef){
			if(_patient==null || _patient.PatNum==0){
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ImageCreate)){
				return;
			}
			//Every camera photo goes to the camera photo category, asked for once when it is not set (owner, 2026-12-03).
			long defNumCategory=GetCameraCategoryOrAsk();
			if(defNumCategory==0){
				return;
			}
			if(mountDef==null){
				_mountDefNumCameraLast=0;
				StartCameraSessionCore(null,defNumCategory);
				return;
			}
			_mountDefNumCameraLast=mountDef.MountDefNum;
			Mount mount;
			try{
				mount=new ImagingCapture.Photo.OdPhotoStore().CreateMount(mountDef,_patient.PatNum,defNumCategory);
			}
			catch(Exception ex){
				MessageBox.Show(Lan.g(this,"The photo mount could not be made")+": "+ex.Message);
				return;
			}
			RememberLayout(mount,mountDef);
			FillImageSelector(false);
			SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Mount,mount.MountNum));
			WhenSelected(() => {
				StartCameraSessionCore(mount,mount.DocCategory);
				if(_controlCameraSession!=null){
					_mountNumCameraCreated=mount.MountNum;
				}
			});
		}

		///<summary>Covers the module with the session for mount (null: quick photos) and opens the camera once it is painted.</summary>
		private void StartCameraSessionCore(Mount mount,long defNumCategory,List<ImagingCapture.Photo.PhotoSlot> listSlotsViews=null){
			_controlCameraSession?.End();
			_mountNumCameraCreated=0;
			if(_formLauncherVideo!=null && !_formLauncherVideo.IsNullDisposedOrNotVis()){
				_formLauncherVideo.Close();//the Video window would hold the camera
			}
			ControlCameraSession controlCameraSession=new ControlCameraSession(new ImagingCapture.Photo.OdPhotoStore(),x => LayoutManager.Scale(x));
			controlCameraSession.SetLayoutManager(LayoutManager);
			controlCameraSession.EarlierPhotos=GetEarlierPhotos(mount);
			string error=listSlotsViews!=null ? controlCameraSession.StartViews(_patient,listSlotsViews,defNumCategory) : controlCameraSession.Start(_patient,mount,defNumCategory);
			if(error!=""){
				controlCameraSession.Dispose();
				MessageBox.Show(error);
				return;
			}
			controlCameraSession.EventEnded+=controlCameraSession_EventEnded;
			controlCameraSession.EventFullScreenToggle+=controlCameraSession_EventFullScreenToggle;
			controlCameraSession.EventFiledLater+=(senderSession,waitingSettled) => TellSettled(new List<ImagingCapture.Recovery.WaitingSettled> { waitingSettled });
			_controlCameraSession=controlCameraSession;
			Controls.Add(controlCameraSession);
			LayoutControls();
			controlCameraSession.Focus();
			controlCameraSession.Update();
			BeginInvoke((Action)controlCameraSession.OpenCamera);
		}

		///<summary>The session ended: the module shows again with the mount it filled, or the last quick photo, selected. After a patient change the
		///module is refreshed for the new patient instead.</summary>
		private void controlCameraSession_EventEnded(object sender,CameraSessionEndedEventArgs e){
			ControlCameraSession controlCameraSession=(ControlCameraSession)sender;
			controlCameraSession.EventEnded-=controlCameraSession_EventEnded;
			controlCameraSession.EventFullScreenToggle-=controlCameraSession_EventFullScreenToggle;
			if(_controlCameraSession==controlCameraSession){
				ExitCameraFullScreen();//back into the module before it is removed
			}
			if(_controlCameraSession==controlCameraSession){
				_controlCameraSession=null;
			}
			long mountNumCreated=_mountNumCameraCreated;
			_mountNumCameraCreated=0;
			bool isMountRemoved=false;
			if(mountNumCreated!=0 && e.MountNum==mountNumCreated && e.CountShotsLeft==0 && e.CountKept==0){//kept photos are filed into its slots//no photo, or all deleted again (retakes stay in the mount)
				isMountRemoved=RemoveEmptyCameraMount(mountNumCreated,controlCameraSession.Patient?.PatNum??0);
			}
			BeginInvoke((Action)(() => {
				Controls.Remove(controlCameraSession);
				controlCameraSession.Dispose();
				if(e.IsPatientChange || e.IsModuleLeft || _patient==null){
					return;
				}
				if(isMountRemoved){
					FillImageSelector(false);
					return;
				}
				FillImageSelector(false);
				if(e.MountNum!=0){
					SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Mount,e.MountNum));
					WhenSelected(ThumbnailRefresh);
				}
				else if(e.DocNumLast!=0){
					SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Document,e.DocNumLast));
				}
			}));
		}

		///<summary>The photo mount a session made and left without a photo (no camera, or ended at once) is deleted again, so no empty mount of
		///today stays behind. Only when nothing at all is in it. True when deleted.</summary>
		private bool RemoveEmptyCameraMount(long mountNum,long patNum){
			try{
				if(IsReadThroughApi){//the API looks whether it is empty
					return OpenPmsDentalBusiness.Api.ImagesArea.MountSaves.Discard(mountNum,"CameraSessionEmpty");
				}
				List<MountItem> listMountItems=MountItems.GetItemsForMount(mountNum);
				if(Documents.GetDocumentsForMountItems(listMountItems).Any(x => x!=null)){
					return false;
				}
				Mount mount=Mounts.GetByNum(mountNum);
				if(mount.MountNum==0){
					return false;
				}
				if(OpenPmsDentalBusiness.Api.ImagesArea.ImagesCalls.IsOn()){//MA-ROUTE-IMAGES: logged by the API
					return OpenPmsDentalBusiness.Api.ImagesArea.MountSaves.Discard(mountNum,"CameraSessionEmpty");
				}
				Mounts.Delete(mount);
				SecurityLogs.MakeLogEntry(EnumPermType.ImageCreate,patNum,"Mount removed again: "+mount.Description+", the camera session ended without a photo");
				return true;
			}
			catch(Exception ex){
				ex.DoNothing();//the empty mount stays; it can be deleted by hand
				return false;
			}
		}

		///<summary>Ctrl+Shift+P (photo) anywhere in the module starts the camera (design section 1 named Ctrl+Shift+C, which is Lists, Contacts).
		///</summary>
		protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
			if(keyData==(Keys.Control|Keys.Shift|Keys.P) && _controlCameraSession==null){
				ToolBarCamera_Click(this,EventArgs.Empty);
				return true;
			}
			return base.ProcessCmdKey(ref msg,keyData);
		}
		#endregion Camera session (IMG-P4b)

		private void ToolBarVideo_Click(object sender,EventArgs e){
			//If no patient selected, then this button is disabled
			if(!Security.IsAuthorized(EnumPermType.ImageCreate)) {
				return;
			}
			if(GetCameraCategoryOrAsk()==0){//the Video window's photos go to the camera photo category too
				return;
			}
			if(_formLauncherVideo is null){
				_formLauncherVideo=new FormLauncher(EnumFormName.FormVideo);
				_formLauncherVideo.SetEvent("BitmapCaptured",formVideo_BitmapCaptured);
			}
			if(_formLauncherVideo.IsNullDisposedOrNotVis()){
				PreselectFirstItem();
				//still might not be one selected, so test each time
				_formLauncherVideo.Show();
				LayoutControls();
				return;
			}
			_formLauncherVideo.RestoreAndFront();
		}
		#endregion Methods - Event Handlers Toolbars

		#region Methods - Private
		public static EnumImgDeviceControlType ConvertToImgDeviceControlType(EnumImgDeviceType imgDeviceType){
			switch(imgDeviceType){
				default:
				case EnumImgDeviceType.TwainRadiograph:
					return EnumImgDeviceControlType.Twain;
				case EnumImgDeviceType.XDR:
					return EnumImgDeviceControlType.XDR;
				case EnumImgDeviceType.TwainMulti:
					return EnumImgDeviceControlType.TwainMulti;
			}
		}

		///<summary>This creates a ControlImageDisplay and attaches the many events. It does not attach it to a parent floater or dock. It does not fill it with any image.</summary>
		private ControlImageDisplay CreateControlImageDisplay(){
			ControlImageDisplay controlImageDisplay=new ControlImageDisplay();
			controlImageDisplay.ImageSelector_=imageSelector;
			controlImageDisplay.EventEnableToolBarButtons+=(sender,toolBarButtonState)=>EnableToolBarButtons(toolBarButtonState);
			controlImageDisplay.EventPicturesLoaded+=(sender,e)=>ControlImageDisplay_PicturesLoaded((ControlImageDisplay)sender);
			controlImageDisplay.EventFillTree+=(sender,keepSelection)=>FillImageSelector(keepSelection);
			controlImageDisplay.EventSelectTreeNode+=(sender,nodeTypeAndKey)=>{
				if(nodeTypeAndKey is null){
					nodeTypeAndKey=controlImageDisplay.GetNodeTypeAndKey();
				}
				SelectTreeNode1(nodeTypeAndKey);
			};
			controlImageDisplay.EventSetCropPanEditAdj+=(sender,cropPanAdj)=>SetCropPanAdj(cropPanAdj);
			controlImageDisplay.EventSetDrawMode+=(sender,drawMode)=>SetDrawMode(drawMode);
			controlImageDisplay.EventSetWindowingSlider+=FormImageFloat_SetWindowingSlider;
			controlImageDisplay.EventViewerOpened+=(sender,formImageViewer)=>_listFormImageViewersPair.Add(formImageViewer);
			controlImageDisplay.EventThumbnailNeedsRefresh+=(sender,e)=>ThumbnailRefresh();
			//this one now goes through ControlImageDock:
			//controlImageDisplay.EventLaunchFloater+=(sender,e)=>LaunchFloater((ControlImageDisplay)sender,300,300,500,500);
			//events moved to constructor because they only need to be called once
			controlImageDisplay.EventResetZoomSlider+=(sender,zoomSliderState)=>{
				zoomSlider.SetValueInitialFit(zoomSliderState.SizeCanvas,zoomSliderState.SizeImage,zoomSliderState.DegreesRotated);
				((ControlImageDisplay)sender).ZoomSliderValue=zoomSlider.Value;
			};
			controlImageDisplay.EventZoomSliderSetByWheel+=(sender,deltaZoom)=>{
				zoomSlider.SetByWheel(deltaZoom);
				((ControlImageDisplay)sender).ZoomSliderValue=zoomSlider.Value;
			};
			controlImageDisplay.EventZoomSliderSetValueAndMax+=(sender,newVal)=>zoomSlider.SetValueAndMax(newVal);
			//The double-click arrives in the middle of the mouse sequence, so the window opens once it is finished.
			controlImageDisplay.FuncCanUndo=() => _formImageEnhance!=null && !_formImageEnhance.IsDisposed;
			controlImageDisplay.EventUndoRequested+=(sender,isRedo)=>{
				if(_formImageEnhance!=null && !_formImageEnhance.IsDisposed){
					_formImageEnhance.UndoRedo(isRedo);
				}
			};
			controlImageDisplay.EventWindowDragged+=(sender,e)=>{
				if(_formImageEnhance!=null && !_formImageEnhance.IsDisposed){
					_formImageEnhance.SyncWindowFromImage();
				}
			};
			controlImageDisplay.EventEnhanceRequested+=(sender,idx)=>BeginInvoke(new Action(() => ShowEnhance((ControlImageDisplay)sender)));
			controlImageDisplay.EventViewerRequested+=(sender,idx)=>BeginInvoke(new Action(() => ShowImageViewer((ControlImageDisplay)sender,idx)));
			controlImageDisplay.EventRetakeRequested+=(sender,idx)=>RetakeInMount((ControlImageDisplay)sender,idx);//FB-1
			InitRegroupDisplay(controlImageDisplay);//FB-2b-2
			InitReadsDisplay(controlImageDisplay);//READS-IMAGES
			//controlImageDisplay.IsImageFloatDockedChanged+=FormImageFloat_IsImageFloatDockedChanged;
			return controlImageDisplay;
		}

		///<summary>Opens the image viewer window on the image at idx of controlImageDisplay, or shows that image in the window already open (one window is reused). It opens maximised, with its Enhance side bar (owner, 2026-12-18, IMG-VIEW2): on the monitor it was last on, else the module's.</summary>
		private void ShowImageViewer(ControlImageDisplay controlImageDisplay,int idx){
			if(controlImageDisplay==null || controlImageDisplay.IsDisposed || !controlImageDisplay.GetViewerIndexes().Contains(idx)){
				return;
			}
			if(_formImageViewer==null || _formImageViewer.IsDisposed){
				_formImageViewer=new FormImageViewer();
				_formImageViewer.SetStartBounds(controlImageDisplay);
				_formImageViewer.SetSource(controlImageDisplay,idx);
				if(_formImageViewer.IsDisposed){
					return;//nothing to show after all
				}
				_formImageViewer.ShowMaximised();
				return;
			}
			_formImageViewer.SetSource(controlImageDisplay,idx);
			if(_formImageViewer.WindowState==FormWindowState.Minimized){
				_formImageViewer.WindowState=FormWindowState.Maximized;//as it opens
			}
			_formImageViewer.Activate();
		}

		///<summary>Deletes the specified document from the database and refreshes the tree view. Set securityCheck false when creating a new document that might get cancelled.  Document is passed in because it might not be in the tree if the image folder it belongs to is now hidden.</summary>
		private void DeleteDocument(bool isVerbose,bool doSecurityCheck,Document document) {
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return;
			}
			controlImageDisplay.DeleteDocument(isVerbose,doSecurityCheck,document);
		}

		///<summary>Enables or disables all the buttons in both toolbars to handle situation where no patient is selected.</summary>
		private void EnableToolBarsPatient(bool enable) {
			toolBarMain.SetEnabledAll(enable);
			//Acquire button?
			for(int i=0;i<toolBarPaint.Buttons.Count;i++) {
				toolBarPaint.Buttons[i].Enabled=enable;
			}
			toolBarPaint.Invalidate();
			windowingSlider.IsEnabled=enable;
			zoomSlider.IsEnabled=enable;
			windowingSlider.Draw();
		}

		///<summary>Not technically all.  There are some buttons that we never disable such as import, scan, acquire, etc.</summary>
		private void DisableAllToolBarButtons(bool enablePrint=false) {
			bool enable=false;
			ToolBarButtonState toolBarButtonState=new ToolBarButtonState(print:enablePrint, delete:enable, info:enable, sign:enable, export:enable, copy:enable, brightAndContrast:enable, zoom:enable, zoomOne:enable, crop:enable, pan:enable, adj:enable, size:enable, flip:enable, rotateL:enable, rotateR:enable, rotate180:enable,draw:enable, unmount:enable);
			EnableToolBarButtons(toolBarButtonState);
		}

		///<summary>Defined this way to force future programming to consider which tools are enabled and disabled for every possible tool in the menu.  To prevent bugs, you must always use named arguments.  Called when user clicks on Crop/Pan/Mount buttons, clicks Tree, or clicks around on a mount.</summary>
		///<summary>SPEED step 3: the last picture of an image or mount is there: what SelectTreeNode1 did with the pictures while they were still coming.</summary>
		private void ControlImageDisplay_PicturesLoaded(ControlImageDisplay controlImageDisplay){
			ControlImageDisplay controlImageDisplaySelected=GetControlImageDisplaySelected();
			if(controlImageDisplaySelected!=controlImageDisplay){
				if(controlImageDisplaySelected==null){
					return;
				}
				//Another window was selected meanwhile: the buttons and sliders are that one's.
				controlImageDisplaySelected.EnableToolBarButtons();
				controlImageDisplaySelected.SetWindowingSlider();
				ZoomSliderState zoomSliderState=controlImageDisplaySelected.ZoomSliderStateInitial;
				if(zoomSliderState!=null){
					zoomSlider.SetValueInitialFit(zoomSliderState.SizeCanvas,zoomSliderState.SizeImage,zoomSliderState.DegreesRotated);
					zoomSlider.SetValueAndMax(controlImageDisplaySelected.ZoomSliderValue);
				}
				return;
			}
			controlImageDisplay.EnableToolBarButtons();
			controlImageDisplay.SetWindowingSlider();
			EnableMenuItemTreePrintHelper(controlImageDisplay);
			if(IsMountShowing()){
				unmountedBar.SetObjects(controlImageDisplay.GetUmountedObjs());
			}
			if(!controlImageDisplay.DidLaunchFromChartModule){//else the list may show another patient
				ThumbnailRefresh();
			}
		}

		private void EnableToolBarButtons(ToolBarButtonState toolBarButtonState){
			//bool print, bool delete, bool info, bool sign, bool export, bool copy, bool brightAndContrast, bool zoom, bool zoomOne, bool crop, bool pan, bool adj, bool size, bool flip, bool rotateL,bool rotateR, bool rotate180) {
			//Some buttons don't show here because they are always enabled as long as there is a patient,
			//including Scan, Import, Paste, Templates, Mounts
			toolBarMain.SetEnabled(TB.Print.ToString(),toolBarButtonState.Print);
			imageSelector.PrintOptionEnabled=toolBarButtonState.Print;
			toolBarMain.SetEnabled(TB.Delete.ToString(),toolBarButtonState.Delete);
			toolBarMain.SetEnabled(TB.Info.ToString(),toolBarButtonState.Info);
			//Teeth is for one image, as Flip is: a single image or a selected mount item.
			toolBarMain.SetEnabled(TB.Teeth.ToString(),toolBarButtonState.Flip);
			toolBarMain.SetEnabled(TB.Enhance.ToString(),toolBarButtonState.Flip);
			//The Enhance window follows the selection (IMG-P3b).
			if(_formImageEnhance!=null && !_formImageEnhance.IsDisposed){
				_formImageEnhance.SetTarget(GetControlImageDisplaySelected());
			}
			toolBarMain.SetEnabled(TB.Sign.ToString(),toolBarButtonState.Sign);
			toolBarMain.SetEnabled(TB.Export.ToString(),toolBarButtonState.Export);
			toolBarMain.SetEnabled(TB.Copy.ToString(),toolBarButtonState.Copy);
			windowingSlider.IsEnabled=toolBarButtonState.BrightAndContrast;
			windowingSlider.Draw();
			zoomSlider.IsEnabled=toolBarButtonState.Zoom;
			if(toolBarPaint.Buttons.Count==0) {
				return;//must be launching a floater from ControlChart prior to initializing this module.
			}
			toolBarPaint.Buttons[TB.ZoomOne.ToString()].Enabled=toolBarButtonState.ZoomOne;
			toolBarPaint.Buttons[TB.Crop.ToString()].Enabled=toolBarButtonState.Crop;
			toolBarPaint.Buttons[TB.Pan.ToString()].Enabled=toolBarButtonState.Pan;
			toolBarPaint.Buttons[TB.Adj.ToString()].Enabled=toolBarButtonState.Adj;
			toolBarPaint.Buttons[TB.Size.ToString()].Enabled=toolBarButtonState.Size;
			toolBarPaint.Buttons[TB.Flip.ToString()].Enabled=toolBarButtonState.Flip;
			toolBarPaint.Buttons[TB.RotateR.ToString()].Enabled=toolBarButtonState.RotateR;
			toolBarPaint.Buttons[TB.RotateL.ToString()].Enabled=toolBarButtonState.RotateL;
			toolBarPaint.Buttons[TB.Rotate180.ToString()].Enabled=toolBarButtonState.Rotate180;
			toolBarPaint.Buttons[TB.DrawTool.ToString()].Enabled=toolBarButtonState.Draw;
			toolBarPaint.Buttons[TB.Unmount.ToString()].Enabled=toolBarButtonState.Unmount;
			toolBarPaint.Invalidate();
			//toolBarMount buttons are always visible
		}

		///<summary>Fills the panelnote control with the current document signature when the panelnote is visible and when a valid document is currently selected.</summary>
		private void FillSignature() {
			if(!IsDocumentShowing()){
				return;
			}
			textNote.Text="";
			sigBox.ClearTablet();
			try {
				TopazWrapper.ClearTopaz(_sigBoxTopaz);
			}
			catch(Helper32Exception ex) when(ex.Failure!=Helper32Failure.Remote) {
				ex.DoNothing();//The 32-bit helper that runs Topaz's control failed (S3a-14); a Topaz signature below says so.
			}
			if(!panelNote.Visible) {
				return;
			}
			textNote.Text=GetDocumentShowing(0).Note;
			if(_textInvalidSigBeforeTopaz!=null) {
				labelInvalidSig.Text=_textInvalidSigBeforeTopaz;
				_textInvalidSigBeforeTopaz=null;
			}
			labelInvalidSig.Visible=false;
			sigBox.Visible=true;
			sigBox.SetTabletState(0);//never accepts input here
			if(IsReadThroughApi && !string.IsNullOrEmpty(GetDocumentShowing(0).Signature)) {
				if(!TryGetSignatureKeys(GetDocumentShowing(0))) {
					return;//this is called again
				}
				if(_signatureKeys.IsFailed) {//not called invalid
					sigBox.Visible=false;
					_textInvalidSigBeforeTopaz=labelInvalidSig.Text;
					labelInvalidSig.Text=Lan.g(this,"The signature cannot be checked now.");
					labelInvalidSig.Visible=true;
					return;
				}
			}
			//Topaz box is not supported in Unix, since the required dll is Windows native.
			if(GetDocumentShowing(0).SigIsTopaz) {
				if(GetDocumentShowing(0).Signature!=null && GetDocumentShowing(0).Signature!="") {
					if(_sigBoxTopaz==null) {//Topaz's software is not installed, so the signature can be neither shown nor checked here.
						sigBox.Visible=false;
						_textInvalidSigBeforeTopaz=labelInvalidSig.Text;
						labelInvalidSig.Text=Lan.g(this,TopazWrapper.NOT_INSTALLED_MESSAGE);
						labelInvalidSig.Visible=true;
						return;
					}
					//if(allowTopaz) {
					sigBox.Visible=false;
					_sigBoxTopaz.Visible=true;
					try {
						TopazWrapper.ClearTopaz(_sigBoxTopaz);
						TopazWrapper.SetTopazCompressionMode(_sigBoxTopaz,0);
						TopazWrapper.SetTopazEncryptionMode(_sigBoxTopaz,0);
						TopazWrapper.SetTopazKeyString(_sigBoxTopaz,"0000000000000000");//Clear out the key string
						string keystring=GetSignatureKey(GetDocumentShowing(0));
						TryDecryptionForTopaz(keystring);
						if(TopazWrapper.GetTopazNumberOfTabletPoints(_sigBoxTopaz)==0) {
							keystring=GetSignatureKey(GetDocumentShowing(0),includeFileInHash:false);
							TryDecryptionForTopaz(keystring);
						}
						if(TopazWrapper.GetTopazNumberOfTabletPoints(_sigBoxTopaz)==0) {
							labelInvalidSig.Visible=true;
						}
					}
					catch(Helper32Exception ex) when(ex.Failure!=Helper32Failure.Remote) {
						//The 32-bit helper that runs Topaz's control failed (S3a-14): Topaz could not check the signature, so it is not called invalid.
						_sigBoxTopaz.Visible=false;
						_textInvalidSigBeforeTopaz=labelInvalidSig.Text;
						labelInvalidSig.Text=Lan.g(this,"Topaz signature pad software could not be reached:")+" "+ex.Message;
						labelInvalidSig.Visible=true;
					}
					//}
				}
			}
			else {//not topaz
				if(GetDocumentShowing(0).Signature!=null && GetDocumentShowing(0).Signature!="") {
					sigBox.Visible=true;
					if(_sigBoxTopaz!=null) {
						_sigBoxTopaz.Visible=false;
					}
					sigBox.ClearTablet();
					sigBox.SetKeyString(GetSignatureKey(GetDocumentShowing(0)));
					sigBox.SetSigString(GetDocumentShowing(0).Signature);
					//If sig is not showing, then try using hash without raw file data included.
					if(sigBox.NumberOfTabletPoints()==0) {
						sigBox.SetKeyString(GetSignatureKey(GetDocumentShowing(0),includeFileInHash:false));
						sigBox.SetSigString(GetDocumentShowing(0).Signature);
					}
					if(sigBox.NumberOfTabletPoints()==0) {
						labelInvalidSig.Visible=true;
					}
					sigBox.SetTabletState(0);//not accepting input.
				}
			}
		}

		///<summary>Only called by FillSignature.</summary>
		private void TryDecryptionForTopaz(string keystring) {
			TopazWrapper.SetTopazAutoKeyData(_sigBoxTopaz,keystring);
			TopazWrapper.SetTopazEncryptionMode(_sigBoxTopaz,2);//high encryption
			TopazWrapper.SetTopazCompressionMode(_sigBoxTopaz,2);//high compression
			TopazWrapper.SetTopazSigString(_sigBoxTopaz,GetDocumentShowing(0).Signature);
			_sigBoxTopaz.Refresh();
			//If sig is not showing, then setting the Key String to the hashed data. This is the way we used to handle signatures.
			if(TopazWrapper.GetTopazNumberOfTabletPoints(_sigBoxTopaz)==0) {
				TopazWrapper.SetTopazKeyString(_sigBoxTopaz,"0000000000000000");//Clear out the key string
				TopazWrapper.SetTopazKeyString(_sigBoxTopaz,keystring);
				TopazWrapper.SetTopazSigString(_sigBoxTopaz,GetDocumentShowing(0).Signature);
			}
			//If sig is not showing, then try encryption mode 3 for signatures signed with old SigPlusNet.dll.
			if(TopazWrapper.GetTopazNumberOfTabletPoints(_sigBoxTopaz)==0) {
				TopazWrapper.SetTopazEncryptionMode(_sigBoxTopaz,3);//Unknown mode (told to use via TopazSystems)
				TopazWrapper.SetTopazSigString(_sigBoxTopaz,GetDocumentShowing(0).Signature);
			}
			//If sig not showing, then try the ANSI paradigm.
			if(TopazWrapper.GetTopazNumberOfTabletPoints(_sigBoxTopaz)==0) {
				TopazWrapper.FillSignatureANSI(_sigBoxTopaz,keystring,GetDocumentShowing(0).Signature,SignatureBoxWrapper.SigMode.Document);
			}
			//Try reading in the signature using different encodings for keyData.
			if(TopazWrapper.GetTopazNumberOfTabletPoints(_sigBoxTopaz)==0) {
				TopazWrapper.FillSignatureEncodings(_sigBoxTopaz,keystring,GetDocumentShowing(0).Signature,SignatureBoxWrapper.SigMode.Document);
			}
		}

		///<summary>Returns a list of available slots, starting with the one selected.  It will loop back around at the end to fill remaining slots.  Will return null if not enough slots.  But if you supply countNeed -1, then it will give you a list of all available.</summary>
		private List<MountItem> GetAvailSlots(int countNeed=-1){
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return null;
			}
			return controlImageDisplay.GetAvailSlots(countNeed);
		}

		///<summary>Specify 0 when a single document is selected, or specify the idx within a mount.  Pulls from _arrayBitmapsShowing of the selected floater. Can return null.</summary>
		private Bitmap GetBitmapShowing(int idx) {
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return null;
			}
			return controlImageDisplay.GetBitmapShowing(idx);
		}

		///<summary>Gets the DefNum of the category that something new goes to: that of the current selection, which can be a folder itself, or a document within a folder. With nothing selected, or a hidden category, the one for imports of the preferences, or the first in the list.</summary>
		private long GetCurrentCategory() {
			return Defs.GetImageCategoryForNew(imageSelector.GetSelectedCategory());
		}

		///<summary>As GetCurrentCategory, for an image that goes into the mount that shows, if one does: it is in the mount's category, also when that was hidden since.</summary>
		private long GetCategoryForPlace() {
			Mount mount=IsMountShowing() ? GetMountShowing() : null;
			if(mount!=null && Defs.GetHidden(DefCat.ImageCats,mount.DocCategory)) {
				return mount.DocCategory;
			}
			return GetCurrentCategory();
		}

		///<summary>The category of a new mount: the definition's own, unless it has none or it is hidden, else as GetCurrentCategory.</summary>
		private long GetCategoryForNewMount(MountDef mountDef) {
			if(mountDef.DefaultCat==0 || Defs.GetHidden(DefCat.ImageCats,mountDef.DefaultCat)) {
				return GetCurrentCategory();
			}
			return mountDef.DefaultCat;//no matter what they have selected
		}

		///<summary>Specify 0 when a single document is selected, or specify the idx within a mount.  Pulls from _arrayDocumentsShowing of the selected floater. Can return null.</summary>
		private Document GetDocumentShowing(int idx) {
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return null;
			}
			return controlImageDisplay.GetDocumentShowing(idx);
		}

		/// <summary>Returns null if no ControlImageDisplay is currently selected.</summary>
		private ControlImageDisplay GetControlImageDisplaySelected(){
			if(controlImageDock.IsImageFloatSelected){
				return controlImageDock.ControlImageDisplay_;
			}
			FormImageFloat formImageFloat=_listFormImageFloats.FirstOrDefault(x=>x.IsImageFloatSelected);
			if(formImageFloat is null){
				return null;
			}
			return formImageFloat.ControlImageDisplay_;
		}

		///<summary>This is generally within IsMountItemSelected.  Gets _idxSelectedInMount from selected floater.</summary>
		private int GetIdxSelectedInMount(){
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return -1;//shouldn't happen
			}
			return controlImageDisplay.GetIdxSelectedInMount();
		}

		///<summary>Pulls _mountShowing from the selected floater. Can return null.</summary>
		private Mount GetMountShowing() {
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return null;
			}
			return controlImageDisplay.GetMountShowing();
		}
		
		/// <summary>Gets an existing ControlImageDisplay or makes a new one. Always returns a valid ControlImageDisplay.</summary>
		private ControlImageDisplay GetOrMakeControlImageDisplay(){
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay!=null){
				return controlImageDisplay;
			}
			//If no ControlImageDisplay is selected, assume that they want to use the docked one.
			controlImageDisplay=controlImageDock.ControlImageDisplay_;
			if(controlImageDisplay!=null){
				return controlImageDisplay;
			}
			SelectTreeNode1(null);//probably useless, but also harmless
			//make one
			//the code below is a few lines taken from SelectTreeNode1.
			//We may need to add a few more if there are minor bugs
			controlImageDisplay=CreateControlImageDisplay();
			controlImageDisplay.PatientCur=_patient;
			controlImageDisplay.PatFolder=_patFolder;
			controlImageDisplay.ZoomSliderValue=zoomSlider.Value;
			controlImageDock.SetControlImageDisplay(controlImageDisplay);
			controlImageDock.IsImageFloatSelected=true;
			//so now we have a controlImageDisplay with nothing in it. That seems like a bad idea.
			controlImageDock.Select();
			ControlImageDock_GotODFocus(controlImageDock,new EventArgs());//This enables toolbar buttons, etc
			controlImageDisplay.EnableToolBarButtons();
			EnableMenuItemTreePrintHelper(controlImageDisplay);
			return controlImageDisplay;
			//tested all 5 refs:
			//Copy is not enabled
			//Delete is not enabled
			//Import works. Added code to handle the situation where they cancel.
			//Info is not enabled
			//Paste: All three different ways now work, and better than in 24.1. Also tested all three into mount.
		}

		///<summary>Invalidates the color image setting and recalculates.  This is not on a separate thread.  Instead, it's just designed to run no more than about every 300ms, which completely avoids any lockup.</summary>
		private void InvalidateSettingsColor(bool doApplyAdjust=true) {
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return;
			}
			controlImageDisplay.InvalidateSettingsColor(doApplyAdjust);
		}

		///<summary>Returns true if a valid document is showing.  This is very different from testing the property _documentShowing, which would return true for mounts.</summary>
		private bool IsDocumentShowing(){
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return false;
			}
			return controlImageDisplay.IsDocumentShowing();
		}

		///<summary>Returns true if a valid mount is showing.</summary>
		private bool IsMountShowing(){
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return false;
			}
			return controlImageDisplay.IsMountShowing();
		}

		///<summary>Returns true if a valid mountitem is selected and there's a valid bitmap in that location.</summary>
		private bool IsMountItemSelected(){
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return false;
			}
			return controlImageDisplay.IsMountItemSelected();
		}

		private void labelInvalidSig_DoubleClick(object sender, EventArgs e){
			ToolBarSign_Click(this,new EventArgs());
		}

		private void label15_DoubleClick(object sender, EventArgs e){
			ToolBarSign_Click(this,new EventArgs());
		}

		private void label1_DoubleClick(object sender, EventArgs e){
			ToolBarSign_Click(this,new EventArgs());
		}

		///<summary>Resizes all controls in the image module to fit inside the current window, including controls which have varying visibility.</summary>
		public void LayoutControls(){
			//UI-12 slice 16: the module on the grid. The two toolbars stay edge to edge across the top (window chrome); the sliders start
			//UiGrid.PAD from the left with UiGrid.ITEM_GAP between them and the paint toolbar; the tree, the Pearl panel, the image area, the
			//unmounted bar and the note panel keep UiGrid.PAD from the module's edges and UiGrid.SIBLING_GAP between them (they stood edge to
			//edge). The images inside the image area are drawn by its code as before.
			int pad=LayoutManager.Scale(UiGrid.PAD);
			int gap=LayoutManager.Scale(UiGrid.SIBLING_GAP);
			int itemGap=LayoutManager.Scale(UiGrid.ITEM_GAP);
			LayoutManager.Move(elementHostToolBarMain,new Rectangle(0,0,Width,LayoutManager.Scale(25)));
			LayoutManager.Move(elementHostWindowingSlider,new Rectangle(pad,elementHostToolBarMain.Bottom+2,LayoutManager.Scale(154),LayoutManager.Scale(20)));
			LayoutManager.Move(elementHostZoomSlider,new Rectangle(elementHostWindowingSlider.Right+itemGap,elementHostToolBarMain.Bottom,LayoutManager.Scale(231),LayoutManager.Scale(25)));
			LayoutManager.Move(toolBarPaint,new Rectangle(elementHostZoomSlider.Right+itemGap,elementHostToolBarMain.Bottom,Width-(elementHostZoomSlider.Right+itemGap),LayoutManager.Scale(25)));
			int yTop=toolBarPaint.Bottom+pad;
			yTop+=LayoutReady(toolBarPaint.Bottom);
			int yBottom=Height-pad;
			if(_isTreeDockerCollapsed){
				imageSelector.Visible=false;
				panelPearl.Visible=false;
				LayoutManager.Move(panelSplitter,new Rectangle(pad,yTop,10,yBottom-yTop));
				panelSplitter.Invalidate();
			}
			else{
				imageSelector.Visible=true;
				panelPearl.Visible=ShouldPearlPanelShow();
				if(LayoutManager.Scale(_widthTree96)>Width-LayoutManager.Scale(150)){//this is the min set in FormODBase for FormImageFloat
					_widthTree96=Width-LayoutManager.Scale(150);
				}
				int heightPanelPearl=LayoutManager.Scale(70);//its group on the grid: the title, two check boxes a list, the padding (62 before)
				int bottomTree=yBottom;
				if(panelPearl.Visible) {
					bottomTree=yBottom-heightPanelPearl-gap;
				}
				else{
					heightPanelPearl=0;
				}
				LayoutManager.Move(panelPearl,new Rectangle(pad,yBottom-heightPanelPearl,LayoutManager.Scale(_widthTree96),heightPanelPearl));
				LayoutManager.Move(elementHostImageSelector,new Rectangle(pad,yTop,LayoutManager.Scale(_widthTree96),bottomTree-yTop));
				LayoutManager.Move(panelSplitter,new Rectangle(elementHostImageSelector.Right+1,yTop,10,yBottom-yTop));
				panelSplitter.Invalidate();
			}
			int xRight=panelSplitter.Right+1;
			int widthRight=Width-pad-xRight;
			int heightPanelNote=Math.Min(LayoutManager.Scale(97),yBottom-yTop);//UI-12 slice 16: as tall as its content (the captions and the 79 px note and signature boxes), scaled
			if(!panelNote.Visible){
				heightPanelNote=0;
			}
			LayoutManager.Move(panelNote,new Rectangle(xRight,yBottom-heightPanelNote,widthRight,heightPanelNote));
			int bottomArea=yBottom;
			if(panelNote.Visible){
				bottomArea=panelNote.Top-gap;
			}
			int heightUnmountedBar=Math.Min(LayoutManager.Scale(200),bottomArea-yTop);
			if(!elementHostUnmountedBar.Visible){
				heightUnmountedBar=0;
			}
			LayoutManager.Move(elementHostUnmountedBar,new Rectangle(xRight,bottomArea-heightUnmountedBar,widthRight,heightUnmountedBar));
			if(elementHostUnmountedBar.Visible){
				bottomArea=elementHostUnmountedBar.Top-gap;
			}
			int panelMainTop=yTop;
			if(panelImportAuto.Visible){
				LayoutManager.Move(panelImportAuto,new Rectangle(xRight,yTop,widthRight,LayoutManager.Scale(44)));	
				panelMainTop=panelImportAuto.Bottom+gap;
			}
			if(panelDraw.Visible){
				LayoutManager.Move(panelDraw,new Rectangle(xRight,yTop,widthRight,LayoutManager.Scale(25)));	
				panelMainTop=panelDraw.Bottom;//the drawing tools' toolbar stays on the image area's top edge
			}
			LayoutManager.Move(controlImageDock,new Rectangle(xRight,panelMainTop,widthRight,bottomArea-panelMainTop));
			ImagesNoticeLayout();//READS-IMAGES
			if(_controlCameraSession!=null && _controlCameraSession.Parent==this){
				_controlCameraSession.Bounds=new Rectangle(0,0,Width,Height);//the session covers the whole module (design section 2)
				_controlCameraSession.BringToFront();
			}
			//FormOpenDental has minimized, in this case do not set the bounds for FormImageFloat so that it will restore from the taskbar. However, when there is a zoom scale setting in place, we adjust ControlImageJ's font but the parent is not set yet, so this will be null and cause OD to crash.  A null check prevents this.
			if(FindForm()!=null) {
				if(FindForm().WindowState==FormWindowState.Minimized) {
					return;
				}
			}
		}

		protected override void OnHandleDestroyed(EventArgs e){
		
		}

		///<summary>If a mount is showing, and if no item is selected, then this will select the first open item. If one is already selected, but it's occupied, this does not check that.  There is also no guarantee that one will be selected after this because all positions could be full.</summary>
		private void PreselectFirstItem(){
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return;
			}
			controlImageDisplay.PreselectFirstItem();
		}

		///<summary></summary>
		private void RefreshModuleData(long patNum) {
			if(_folderImport!=null && _folderImport.PatNum!=patNum) {
				ImportAutoEnd(FolderImport.TEXT_LEFT);
			}
			if(patNum==0) {
				_familyCur=null;
				_patient=null;
				SelectTreeNode1(null);//Clear selection and image and reset visibilities. Example: clear PDF when switching patients.
				return;
			}
			_familyCur=Patients.GetFamily(patNum);
			_patient=_familyCur.GetPatient(patNum);
			_patFolder="";//not the last patient's when this one's cannot be used, which throws
			try {
				_patFolder=ImageStore.GetPatientFolder(_patient,ImageStore.GetPreferredAtoZpath());//This is where the pat folder gets created if it does not yet exist.
				//SPEED step 2: RefreshModuleScreen fills the list, once, with the missing files in it. Cloud storage shows a window in between, so the list fills here too.
				_isImageSelectorFilledLater=!CloudStorage.IsCloudStorage;
				SelectTreeNode1(null);//needs _patCur, etc.
				_isImageSelectorFilledLater=false;
				if(_patNumLastSecurityLog!=patNum) {
					SecurityLogs.MakeLogEntry(EnumPermType.ImagingModule,patNum,"");
					_patNumLastSecurityLog=patNum;
				}
				if(CloudStorage.IsCloudStorage) {
					ProgressWin progressOD=new ProgressWin();
					progressOD.ActionMain=() =>ImageStore.AddMissingFilesToDatabase(_patient);
					progressOD.ShowDialog();
				}
				else{
					ImageStore.AddMissingFilesToDatabase(_patient);
				}
			}
			catch {
				//The caller says what went wrong. Nothing of the last patient, picture or list, may show behind the message.
				_isImageSelectorFilledLater=false;
				SelectTreeNode1(null);
				FillImageSelector(false);
				throw;
			}
		}

		private void RefreshModuleScreen() {
			UpdateToolbarButtons();
			RefreshModuleLayout();
			FillImageSelector(false);
		}

		private void RefreshModuleLayout() {
			//ClearObjects();
			for(int i=0;i<_listFormImageFloats.Count;i++){
				_listFormImageFloats[i].Font=Font;
				_listFormImageFloats[i].Invalidate();
			}
			UserOdPref userOdPref=UserOdPrefs.GetFirstOrDefault(x=>x.FkeyType==UserOdFkeyType.ImageSelectorWidth && x.UserNum==Security.CurUser.UserNum);
			if(userOdPref is null){
				_widthTree96=228;
			}
			else{
				_widthTree96=PIn.Float(userOdPref.ValueString);
			}
			LayoutControls();//to handle dpi changes
			toolBarPaint.Invalidate();
		}
		
		///<summary>Sets cursor, sets pushed, sets toolBarMount visible/invisible, and hides panelDraw if not Pan. This is called when user clicks on one of these buttons or an event from a floater can trigger it.</summary>
		private void SetCropPanAdj(EnumCropPanAdj cropPanAdj){
			_cropPanAdj=cropPanAdj;
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay!=null){
				controlImageDisplay.SetCropPanAdj(cropPanAdj);
			}
			if(toolBarPaint.Buttons.Count==0){
				return;//must be launching a floater from ControlChart prior to initializing this module.
			}
			toolBarPaint.Buttons[TB.Crop.ToString()].IsTogglePushed=false;
			toolBarPaint.Buttons[TB.Pan.ToString()].IsTogglePushed=false;
			toolBarPaint.Buttons[TB.Adj.ToString()].IsTogglePushed=false;
			switch(cropPanAdj){
				case EnumCropPanAdj.Crop:
					toolBarPaint.Buttons[TB.Crop.ToString()].IsTogglePushed=true;
					if(panelDraw.Visible){
						panelDraw.Visible=false;
						LayoutControls();
					}
					break;
				case EnumCropPanAdj.Pan:
					toolBarPaint.Buttons[TB.Pan.ToString()].IsTogglePushed=true;
					break;
				case EnumCropPanAdj.Adj:
					toolBarPaint.Buttons[TB.Adj.ToString()].IsTogglePushed=true;
					if(panelDraw.Visible){
						panelDraw.Visible=false;
						LayoutControls();
					}
					break;
			}
			toolBarPaint.Invalidate();
		}

		///<summary>Specify 0 when a single document is selected, or specify the idx within a mount.  Sets the element in _arrayDocumentsShowing of the selected floater.</summary>
		private void SetDocumentShowing(int idx,Document document){
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return;
			}
			controlImageDisplay.SetDocumentShowing(idx,document);
		}

		///<summary>Sets cursor, sets which button is pushed, and sets color control. This is called when user clicks on one of these buttons or an event from a floater can trigger it. When using this, always consider that you may also need to call SetCropPanAdj(EnumCropPanAdj.Pan) which also hides panelDraw.</summary>
		private void SetDrawMode(EnumDrawMode drawMode){
			_drawMode=drawMode;
			LayoutToolBarDraw();
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay!=null){
				controlImageDisplay.SetDrawMode(drawMode);
			}
		}

		///<summary>This is generally within IsMountItemSelected.  Sets _idxSelectedInMount within selected floater.</summary>
		private void SetIdxSelectedInMount(int idx){
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return;//shouldn't happen
			}
			controlImageDisplay.SetIdxSelectedInMount(idx);
		}

		///<summary>Sets the panelnote visibility based on the docked image, and whether it has any note or signature data.</summary>
		private void SetPanelNoteVisibility() {
			if(controlImageDock.ControlImageDisplay_==null){//no image is docked.
				panelNote.Visible=false;
				return;
			}
			//FormImageFloat formImageFloat=_listFormImageFloats[0];
			if(!controlImageDock.ControlImageDisplay_.IsDocumentShowing()){
				panelNote.Visible=false;
				return;
			}
			if(!controlImageDock.ControlImageDisplay_.GetDocumentShowing(0).Note.IsNullOrEmpty()){
				panelNote.Visible=true;
				return;
			}
			if(!controlImageDock.ControlImageDisplay_.GetDocumentShowing(0).Signature.IsNullOrEmpty()){
				panelNote.Visible=true;
				return;
			}
			panelNote.Visible=false;
		}

		///<summary>Sets panelUnmounted visibility based on the docked mount, whether it has any unmounted items, and whether we are in the middle of an acquire.</summary>
		private void SetUnmountedBarVisibility(){
			if(controlImageDock.ControlImageDisplay_==null){//no image is docked.
				elementHostUnmountedBar.Visible=false;
				return;
			}
			if(!controlImageDock.ControlImageDisplay_.IsMountShowing()){
				elementHostUnmountedBar.Visible=false;
				return;
			}
			if(_isAcquiring){
				elementHostUnmountedBar.Visible=true;
				return;
			}
			List<WpfControls.UI.UnmountedObj> listUnmountedObjs=controlImageDock.ControlImageDisplay_.GetUmountedObjs();
			if(listUnmountedObjs.Count>0){
				elementHostUnmountedBar.Visible=true;
				return;
			}
			elementHostUnmountedBar.Visible=false;
		}

		private void ShowFilterWindow(){
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return;
			}
			FrmImageFilter frmImageFilter=new FrmImageFilter();
			frmImageFilter.ShowOD=_showDrawingsOD;
			frmImageFilter.ShowDialog();
			if(!frmImageFilter.IsDialogOK){
				return;
			}
			_showDrawingsOD=frmImageFilter.ShowOD;
			controlImageDisplay.SetShowDrawings(_showDrawingsOD,_showDrawingsPearl,_listPearlCategoriesShown);
		}

		private void ThumbnailRefresh(){
			if(IsReadThroughApi){
				Bitmap bitmapShown=GetControlImageDisplaySelected()?.GetSmallPictureShown();
				if(bitmapShown!=null){
					imageSelector.SetThumbnail(bitmapShown);
				}
				return;
			}
			if(IsDocumentShowing()){
				Bitmap bitmapThumb=Documents.GetThumbnail(GetDocumentShowing(0),_patFolder);
				imageSelector.SetThumbnail(bitmapThumb);
			}
			if(IsMountShowing()){
				Bitmap bitmapThumb=Mounts.GetThumbnail(GetMountShowing().MountNum,_patFolder);
				imageSelector.SetThumbnail(bitmapThumb);
			}
		}

		private void ToolBarColor_Click(){
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay is null){
				return;
			}
			using FormImageDrawColor formImageDrawColor=new FormImageDrawColor();
			//Color colorBack=Color.White;
			if(IsMountShowing()){
				formImageDrawColor.IsMount=true;
				formImageDrawColor.ColorBack=GetMountShowing().ColorBack;
			}
			else{
				formImageDrawColor.ColorBack=Color.White;
			}
			formImageDrawColor.ColorFore=_colorFore;
			formImageDrawColor.ColorTextBack=_colorTextBack;//can be transparent
			formImageDrawColor.ShowDialog();
			if(formImageDrawColor.DialogResult!=DialogResult.OK){
				return;
			}
			_colorFore=formImageDrawColor.ColorFore;
			_colorTextBack=formImageDrawColor.ColorTextBack;//can be transparent
			controlImageDisplay.ColorFore=_colorFore;
			controlImageDisplay.ColorTextBack=_colorTextBack;
			LayoutToolBarDraw();//to show the colors to user
		}

		private void ToolBarDraw_Click(){
			//This is not enabled unless formImageFloat.PanelMain is visible (bitmap is showing)
			//or unless a mount is showing.
			if(panelDraw.Visible){//close it, like a toggle
				SetDrawMode(EnumDrawMode.None);
				panelDraw.Visible=false;
				LayoutControls();
				return;
			}
			ImportAutoEnd(FolderImport.TEXT_STOPPED);//both use the place above the image
			SetCropPanAdj(EnumCropPanAdj.Pan);
			panelDraw.Visible=true;
			if(IsMountShowing()){
				_colorFore=GetMountShowing().ColorFore;
				_colorTextBack=GetMountShowing().ColorTextBack;//can be transparent
			}
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			//The toolbar also has the filter of the AI layers, so it opens without the permission to draw, with no tool picked.
			bool canDraw=controlImageDisplay!=null && controlImageDisplay.IsAuthorizedToDraw(suppressMessage:true);
			SetDrawMode(canDraw ? EnumDrawMode.Text : EnumDrawMode.None);//This does LayoutToolBarDraw(), which also sets button colors
			LayoutControls();
		}

		private void ToolBarImportAuto(object sender, EventArgs e){
			if(!Security.IsAuthorized(EnumPermType.ImageCreate)) {
				return;
			}
			if(panelDraw.Visible){
				SetDrawMode(EnumDrawMode.None);
				panelDraw.Visible=false;
			}
			ImportAutoEnd(FolderImport.TEXT_STOPPED);//the panel opens anew, to choose the folder
			PreselectFirstItem();
			textImportAuto.Text=PrefC.GetString(PrefName.AutoImportFolder);
			textImportAuto.ReadOnly=false;
			butBrowse.Visible=true;
			butGoTo.Visible=true;
			butImportStart.Visible=true;
			butImportClose.Text=Lan.g(this,"Close");
			panelImportAuto.Visible=true;
			LayoutControls();
		}

		private void ToolBarMountAcquire_Click(object sender, EventArgs e){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			//If no patient selected, then this button is disabled
			if(!Security.IsAuthorized(EnumPermType.ImageCreate)) {
				return;
			}	
			FrmMountAndAcquire frmMountAndAcquire=new FrmMountAndAcquire();
			frmMountAndAcquire.ShowDialog();
			if(frmMountAndAcquire.IsDialogCancel){
				return;
			}
			MountDef mountDef=frmMountAndAcquire.MountDefSelected;
			if(mountDef!=null){
				long defNumCategory=GetCategoryForNewMount(mountDef);
				Mount mount=null;
				if(!SetupListsL.TrySave(() => mount=Mounts.CreateMountFromDef(mountDef,_patient.PatNum,defNumCategory))) {
					FillImageSelector(false);//when only the answer was lost, the mount is there
					return;
				}
				if(!OpenPmsDentalBusiness.Api.ImagesArea.ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: else logged by the API
					Def defDocCategory=Defs.GetDef(DefCat.ImageCats,mount.DocCategory);
					string logText="Mount Created: "+mount.Description+" with category "
						+defDocCategory?.ItemName;
					SecurityLogs.MakeLogEntry(EnumPermType.ImageCreate,_patient.PatNum,logText);
				}
				FillImageSelector(false);//Thumbnail hasn't been created yet so thumbnail will read "Thumbnail not available"
				SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Mount,mount.MountNum));//Thumbnail is created downstream of this
				WhenSelected(ThumbnailRefresh);//Load new thumbnail into image selector
			}
			ImagingDevice imagingDevice=frmMountAndAcquire.ImagingDeviceSelected;
			if(imagingDevice is null){
				return;
			}
			if(mountDef!=null) {
				WhenSelected(() => AcquireWith(imagingDevice,mountDef));
				return;
			}
			AcquireWith(imagingDevice,mountDef);
		}

		///<summary>Mount / Acquire, once the new mount is shown.</summary>
		private void AcquireWith(ImagingDevice imagingDevice,MountDef mountDef) {
			if(TryAcquireWithCaptureSession(imagingDevice,mountDef)){
				return;//the capture session ran, or refused to start; with [Session] Enabled=0 it returns false and the legacy loop below runs (the rollback)
			}
			//Acquire from here down--------------------------------------------------------------------------------------------
			if(_patient==null) {
				return;
			}
			PreselectFirstItem();
			//Might still not be one selected
			ImagingCapture.Save.AcquireStart acquireStart=MakeAcquireStart();//whose images they are, whatever happens until they come
			_isAcquiring=true;
			SetUnmountedBarVisibility();
			LayoutControls();
			//Below here was previously in the Start button--------------------------------------------------------------------
			if(imagingDevice.DeviceType==EnumImgDeviceType.TwainMulti){
				if(!IsMountShowing()){
					MessageBox.Show(Lan.g(this,"Please create an empty mount first."));
					return;
				}
			}
			try {
				Twain.ActivateEZTwain();//Activate EZTWAIN license
			}
			catch {
				Cursor=Cursors.Default;
				MsgBox.Show(this,"EzTwain4.dll not found.  Please run the setup file in your images folder.");
				return;
			}
			if(imagingDevice.ShowTwainUI) {
				EZTwain.SetHideUI(false);//This is required even though it's the default because it remembers previous flag passed in.
			}
			else {
				EZTwain.SetHideUI(true);
			}
			if(imagingDevice.DeviceType==EnumImgDeviceType.TwainMulti) {
				AcquireMulti(imagingDevice,acquireStart);
				if(IsMountShowing() && GetMountShowing().AdjModeAfterSeries) {
					SetCropPanAdj(EnumCropPanAdj.Adj);
					LayoutControls();
				}
				return;
			}
			//formHidden will be passed with .Acquire(), prevents ControlImages from being disabled
			Form formHidden=new Form();
			formHidden.ShowInTaskbar=false;
			formHidden.WindowState=FormWindowState.Minimized;
			formHidden.Show();
			while(true){
				Bitmap bitmap=null;
				try {
					if(imagingDevice.DeviceType==EnumImgDeviceType.TwainRadiograph) {
						if(!EZTwain.OpenSource(imagingDevice.TwainName)) {//Sets which TWAIN UI to open, must be done with each scan or it reverts back to default
							throw new Exception("Imaging Device unavailable.");
						}
						IntPtr handleDIB=EZTwain.Acquire(formHidden.Handle,acquireStart.PatNum);//Synchronous blocking call. This is where the options dialog would come up.
						int errorCode=EZTwain.LastErrorCode();
						if(errorCode==(int)EZTwainErrorCode.EZTEC_USER_CANCEL) {//19, user cancelled
							EZTwain.DIB_Free(handleDIB);
							throw new Exception("");
						}
						if(handleDIB==IntPtr.Zero) {//nothing captured
							if(errorCode==0 //user closed TWAIN UI
								|| errorCode==(int)EZTwainErrorCode.EZTEC_DS_FAILURE) { //5
								throw new Exception("");
							}
							throw new Exception(EZTwain.LastErrorText());
						}
						IntPtr handleBitmap=EZTwain.DIB_ToDibSection(handleDIB);//DIB_ToDibSection will free the DIB
						try {
							bitmap=Bitmap.FromHbitmap(handleBitmap);//Sometimes throws 'A generic error occurred in GDI+.'
							//FromHbitmap makes a copy of the GDI bitmap, so we need to immediately delete the GDI bitmap.
						}
						catch(Exception ex) {
							Twain.DeleteObject(handleBitmap);//delete the GDI bitmap
							bitmap?.Dispose();
							throw new Exception("Error: "+ex.Message);
						}
						Twain.DeleteObject(handleBitmap);//delete the GDI bitmap
					}
				}
				catch(Exception ex) {
					if(ex.Message!="") {//If user cancels, there is no text
						MessageBox.Show(ex.Message);
					}
					//when user cancels, we will keep panelUnmounted open so that they can do things like retake
					break;
				}
				if(!PlaceAcquiredBitmapInUI(bitmap,imagingDevice,acquireStart)){
					break;
				}
				if(!IsMountShowing()){//single
					break;
				}
			}
			formHidden.Close();
			if(!IsMountShowing()){
				return;
			}
			if(GetMountShowing().AdjModeAfterSeries){
				SetCropPanAdj(EnumCropPanAdj.Adj);
				LayoutControls();
			}
		}

		///<summary></summary>
		private void AcquireMulti(ImagingDevice imagingDevice,ImagingCapture.Save.AcquireStart acquireStart) {
			if(!EZTwain.OpenSource(imagingDevice.TwainName)) {
				return;
			}
			EZTwain.SetMultiTransfer(true);
			if(!imagingDevice.ShowTwainUI) {
				EZTwain.SetHideUI(true);
			}
			bool isDexis=false;
			if(imagingDevice.Description.ToLower().Contains("dexis")) {
				//Dexis GxTwain will import images to mounts in the reverse order that it displayed them.
				//Example: images 1, 2, and 3 will get placed in a list.
				//Then, for example, if current mount position is 3, 
				//they would be imported in order 3, 2, 1 into mount positions 3, 4, 5.
				//This lets the bitmap loading code know to look for the next available mount slot starting at the MountItem with the largest ItemOrder instead of the smallest.
				isDexis=true;
			}
			List<Bitmap> listBitMapsDexis=new List<Bitmap>();
			Form formHidden=new Form();
			formHidden.ShowInTaskbar=false;
			formHidden.WindowState=FormWindowState.Minimized;
			formHidden.Show();
			while(true) {
				IntPtr hdib=EZTwain.Acquire(formHidden.Handle,acquireStart.PatNum);
				if(hdib==IntPtr.Zero) {
					break;
				}
				Bitmap bitmap=(Bitmap)EZTwain.DIB_ToImage(hdib);
				if(bitmap==null) {//one that cannot be read does not take the others with it; its copy is in this computer's journal
					MessageBox.Show(EZTwain.LastErrorText());
				}
				else if(isDexis) {
					//make a copy to avoid complications with DIB_Free
					listBitMapsDexis.Add((Bitmap)bitmap.Clone());
					bitmap?.Dispose();
				}
				else {//Not Dexis so images are ordered correctly
					PlaceAcquiredBitmapInUI(bitmap,imagingDevice,acquireStart);
				}
				EZTwain.DIB_Free(hdib);
				if(EZTwain.IsDone()) {
					break;
				}
			}
			formHidden.Close();
			//if not Dexis, this list will be empty and not run
			for(int i=listBitMapsDexis.Count-1;i >= 0;i--) {//Iterate through the list backwords to correctly place the mounts
				PlaceAcquiredBitmapInUI(listBitMapsDexis[i],imagingDevice,acquireStart);
			}
			EZTwain.CloseSource();
			//when user cancels, we will keep panelAcquire open so that they can do things like retake
			LayoutControls();
		}
		
		///<summary>Returns true if successful. Returns false if it failed or if no more images should be acquired.</summary>
		private bool PlaceAcquiredBitmapInUI(Bitmap bitmap,ImagingDevice imagingDevice,ImagingCapture.Save.AcquireStart acquireStart) {
			if(bitmap is null){
				return false;
			}
			if(!IsAcquireStartShown(acquireStart)) {//a log-off, a Windows lock or another patient since: never at whoever is shown now
				SaveForAcquireStart(bitmap,imagingDevice,acquireStart);
				return false;
			}
			//An X-ray that cannot be saved is kept on this computer.
			OpenPmsDentalBusiness.Api.ImagesArea.CaptureFiled captureFiled=null;
			Document document;
			string messageUnsaved;
			if(OpenPmsDentalBusiness.Api.ImagesArea.ImagesCalls.IsOn()){//MA-ROUTE-IMAGES: in its place, in one save
				captureFiled=ImagingCapture.Save.UnsavedImageKeeper.FileXray(bitmap,GetCaptureUnsaved(imagingDevice),out messageUnsaved);
				document=captureFiled?.Document;
			}
			else{
				document=ImagingCapture.Save.UnsavedImageKeeper.SaveXray(bitmap,
					() => ImageStore.Import(bitmap,GetCategoryForPlace(),ImageType.Radiograph,_patient,mimeType:"image/tiff",doPrintHeading:true),
					() => GetCaptureUnsaved(imagingDevice),out messageUnsaved);
			}
			if(document==null || messageUnsaved!="") {//also one that is in the chart into which this patient was merged
				bitmap?.Dispose();
				MessageBox.Show(messageUnsaved);
				return false;
			}
			if(!IsMountShowing()){//single
				FillImageSelector(false);//Reload and keep new document selected.
				SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum));
				if(OpenPmsDentalBusiness.Bridges.Pearl.DoAutoUploadForImageCategory(document.DocCategory)) {
					OpenPmsDentalBusiness.Bridges.Pearl pearl=OpenPmsDentalBusiness.Bridges.Pearl.SetupPearlForSendingSingle(_patient,document,bitmap);
					pearl?.SendOnThread();
				}
				bitmap?.Dispose();
				return true;
			}
			//From here down is mount======================================================================================
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();//will always succeed because we verified in IsMountShowing
			if(captureFiled==null && (IsMountItemSelected() //They shouldn't have selected an occupied spot.
				|| GetIdxSelectedInMount()==-1))
			{
				//We will try to find an unoccupied spot.
				List<MountItem> listMountItemsAvail2=GetAvailSlots(1);
				if(listMountItemsAvail2 is null){//no more available slots, so start saving in unmounted area
					SetIdxSelectedInMount(-1);
				}
				else{
					MountItem mountItem2=controlImageDisplay.GetListMountItems().FirstOrDefault(x=>x.MountItemNum==listMountItemsAvail2[0].MountItemNum);
					if(mountItem2==null){//should not be possible
						return false;
					}
					SetIdxSelectedInMount(controlImageDisplay.GetListMountItems().IndexOf(mountItem2));
				}
			}
			MountItem mountItem=null;
			if(captureFiled!=null){
				mountItem=ShowPlace(controlImageDisplay,captureFiled.MountItem,document,bitmap);
			}
			else if(GetIdxSelectedInMount()==-1){
				mountItem=new MountItem();
				mountItem.MountNum=GetMountShowing().MountNum;
				mountItem.ItemOrder=-1;//unmounted
				mountItem.Width=100;//arbitrary; it will scale
				mountItem.Height=100;
				MountItems.Insert(mountItem);
				WpfControls.UI.UnmountedObj unmountedObj=new WpfControls.UI.UnmountedObj();
				unmountedObj.MountItem_=mountItem;
				unmountedObj.Document_=document;
				unmountedObj.SetBitmap(new Bitmap(bitmap));
				unmountedBar.AddObject(unmountedObj);
			}
			else{
				mountItem=controlImageDisplay.GetListMountItems()[GetIdxSelectedInMount()];
			}
			controlImageDisplay.DocumentAcquiredForMount(document,bitmap,mountItem,GetMountShowing().FlipOnAcquire);
			if(OpenPmsDentalBusiness.Bridges.Pearl.DoAutoUploadForImageCategory(document.DocCategory)) {
				OpenPmsDentalBusiness.Bridges.Pearl pearl=OpenPmsDentalBusiness.Bridges.Pearl.SetupPearlForSendingSingle(_patient,document,bitmap,mountItem:mountItem);
				pearl?.SendOnThread();
			}
			bitmap?.Dispose();
			//Decide if we are done----------------------------------------------------------------
			if(imagingDevice.DeviceType==EnumImgDeviceType.TwainMulti) {
				//any extras will go in unmounted.  Take them all.
				return true;
			}
			List<MountItem> listMountItemsAvail=GetAvailSlots(1);
			if(listMountItemsAvail is null){
				//no more available slots, so we are done
				SetIdxSelectedInMount(-1);
				//unmounted bar will stay visible, so no change to _isAquiring
				LayoutControls();
				return false;
			}
			return true;//ready for another
		}

		///<summary>What is kept with an X-ray of the plain Mount/Acquire loop that could not be saved: the patient, and the slot it would have gone into, chosen as PlaceAcquiredBitmapInUI chooses it.</summary>
		private ImagingDeviceManager.Capture.CaptureUnsaved GetCaptureUnsaved(ImagingDevice imagingDevice){
			ImagingDeviceManager.Capture.CaptureUnsaved captureUnsaved=new ImagingDeviceManager.Capture.CaptureUnsaved {
				PatNum=_patient.PatNum,PatientName=_patient.GetNameLF(),DocCategory=GetCategoryForPlace(),ImagingDeviceNum=imagingDevice.ImagingDeviceNum,
				Source=imagingDevice.TwainName,Slot="Single image",
			};
			ODException.SwallowAnyException(() => {//whatever is wrong with the slot, the X-ray is kept for its patient
				if(!IsMountShowing()){
					return;
				}
				captureUnsaved.MountNum=GetMountShowing().MountNum;
				captureUnsaved.Slot="Unmounted";
				MountItem mountItem;
				if(IsMountItemSelected() || GetIdxSelectedInMount()==-1){
					mountItem=GetAvailSlots(1)?.FirstOrDefault();
				}
				else{
					mountItem=GetControlImageDisplaySelected().GetListMountItems()[GetIdxSelectedInMount()];
				}
				if(mountItem==null){
					return;
				}
				captureUnsaved.MountItemNum=mountItem.MountItemNum;
				captureUnsaved.SlotItemOrder=mountItem.ItemOrder;
				captureUnsaved.ToothNumbers=mountItem.ToothNumbers;
				captureUnsaved.Slot="Slot "+mountItem.ItemOrder+(string.IsNullOrEmpty(mountItem.ToothNumbers) ? "" : " (teeth "+mountItem.ToothNumbers+")");
			});
			return captureUnsaved;
		}

		/// <summary>Enables or disables menuItemTreePrint depending if the showing document is a PDF or not</summary>
		private void EnableMenuItemTreePrintHelper(ControlImageDisplay controlImageDisplay) {
			if(controlImageDisplay==null || controlImageDisplay.GetDocumentShowing(0)==null) {
				return;
			}
			if(Path.GetExtension(GetDocumentShowing(0).FileName).ToLower()==".pdf"){ 
				menuItemTreePrint.Enabled=false; //pdf printing is handled in Adobe, so users don't need the menu option
			}
			else {
				menuItemTreePrint.Enabled=true;
			}
		}

		///<summary>Enables toolbar buttons if a patient is selected, otherwise disables them.</summary>
		private void UpdateToolbarButtons() {
			if(this.Enabled && _patient!=null) {
				//Enable tools which must always be accessible when a valid patient is selected.
				EnableToolBarsPatient(true);
				DisableAllToolBarButtons(enablePrint:true);//Disable item specific tools until item chosen.
			}
			else {
				EnableToolBarsPatient(false);//Disable entire menu (besides select patient).
			}
		}

		///<summary>Returns whether the docked Pearl panel should be shown or hidden. Only true when Pearl enabled and Pearl results exist for any currently shown image.</summary>
		private bool ShouldPearlPanelShow() {
			if(!Programs.IsEnabled(ProgramName.Pearl)) {
				return false;
			}
			ControlImageDisplay controlImageDisplay=GetControlImageDisplaySelected();
			if(controlImageDisplay==null) {
				return false;
			}
			List<Document> listDocuments=new List<Document>();
			if(IsDocumentShowing()) {
				Document document=GetDocumentShowing(0);
				listDocuments.Add(document);
			}
			else if(IsMountShowing()) {
				List<MountItem> listMountItems=controlImageDisplay.GetListMountItems();
				for(int i=0;i<listMountItems.Count;i++) {
					Document document=GetDocumentShowing(i);
					if(document!=null) {
						listDocuments.Add(document);
					}
				}
			}
			//Check for any received PearlRequests for the shown documents.
			for(int i=0;i<listDocuments.Count;i++) {
				if(listDocuments[i]!=null && GetAnalysis(listDocuments[i].DocNum)?.RequestStatus==EnumPearlStatus.Received) {
					//V-PEARL1: show the annotation controls, not a status left over from the image shown before.
					labelAIProcessing.Visible=false;
					checkPearlShow.Visible=true;
					checkPearlToothParts.Visible=true;
					butPearlLayers.Visible=true;
					return true;
				}
			}
			//If no AI ImageDraws found for the document/mount, look for a PearlRequest to see if any images are currently processing.
			bool isProcessing=false;
			if(IsDocumentShowing()) {
				PearlRequest pearlRequest=GetAnalysis(listDocuments[0].DocNum);
				if(PearlRequests.HasStatusToShow(pearlRequest)) {//V-PEARL1: also timed out, upload or processing failed, no results, rejected.
					isProcessing=true;
					labelAIProcessing.Text=PearlRequests.GetStatusText(pearlRequest.RequestStatus);
				}
			}
			else if(IsMountShowing()) {
				for(int i=0;i<listDocuments.Count;i++) {
					PearlRequest pearlRequest=GetAnalysis(listDocuments[i].DocNum);
					if(PearlRequests.HasStatusToShow(pearlRequest)) {//V-PEARL1: also timed out, upload or processing failed, no results, rejected.
						isProcessing=true;
						labelAIProcessing.Text=PearlRequests.GetStatusText(pearlRequest.RequestStatus);
						break;
					}
				}
			}
			if(isProcessing) {
				labelAIProcessing.Visible=true;
				checkPearlShow.Visible=false;
				checkPearlToothParts.Visible=false;
				butPearlLayers.Visible=false;
				return true;
			}
			return false;
		}
		#endregion Methods - Private

		#region Methods - Native
		[DllImport("user32.dll", SetLastError=true)]
		private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

		[DllImport("user32.dll")]
		private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

		[DllImport("user32.dll")] 
		static extern bool MoveWindow(IntPtr Handle, int x, int y, int w, int h, bool repaint);

		[DllImport("user32.dll")]
		static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

		#endregion Methods - Native
	}


	#region External
	public class ToolBarButtonState{
		public bool Print;
		public bool Delete;
		public bool Info;
		public bool Sign;
		public bool Export;
		public bool Copy;
		public bool BrightAndContrast;
		public bool Zoom;
		public bool ZoomOne;
		public bool Crop;
		public bool Pan;
		public bool Adj;
		public bool Size;
		public bool Flip;
		public bool RotateL;
		public bool RotateR;
		public bool Rotate180;
		public bool Draw;
		public bool Unmount;

		public ToolBarButtonState(bool print, bool delete, bool info, bool sign, bool export, bool copy, bool brightAndContrast, bool zoom, bool zoomOne, bool crop, bool pan, bool adj, bool size, bool flip, bool rotateL,bool rotateR, bool rotate180, bool draw,bool unmount)
			{
				Print=print;
				Delete=delete;
				Info=info;
				Sign=sign;
				Export=export;
				Copy=copy;
				BrightAndContrast=brightAndContrast;
				Zoom=zoom;
				ZoomOne=zoomOne;
				Crop=crop;
				Pan=pan;
				Adj=adj;
				Size=size;
				Flip=flip;
				RotateL=rotateL;
				RotateR=rotateR;
				Rotate180=rotate180;
				Draw=draw;
				Unmount=unmount;
		}
	}

	public class ZoomSliderState{
		public System.Windows.Size SizeCanvas;
		public System.Windows.Size SizeImage;
		public float DegreesRotated;

		public ZoomSliderState(System.Windows.Size sizeCanvas,System.Windows.Size sizeImage,float degreesRotated){
			SizeCanvas=sizeCanvas;
			SizeImage=sizeImage;
			DegreesRotated=degreesRotated;
		}
	}

	public class EventArgsImageClick{
		public long PatNum;
		public long MountNum;
		public long DocNum;

		public EventArgsImageClick(long patNum,long mountNum,long docNum){
			PatNum=patNum;
			MountNum=mountNum;
			DocNum=docNum;
		}
	}

	///<summary>3 States.</summary>
	public enum EnumCropPanAdj{
		///<summary>Looks like arrow. Only for docs, not mounts.</summary>
		Crop,
		///<summary>Looks like a hand.</summary>
		Pan,
		///<summary>Cursor is 4 arrows.</summary>
		Adj
	}

	///<summary></summary>
	public enum EnumDrawMode{
		///<summary>This is used in FormImageFloat to indicate that the draw toolbar is not present.  By setting to none, we can accurately test the others without also checking toolbar visibility. Unlike ToothChart, there is no Pointer because we don't generally select objects in images.</summary>
		None,
		///<summary>We allow dragging. User can double click on a text object to edit/delete and single click on an empty spot to add.</summary>
		Text,
		///<summary>No dialog or selection of lines. Eraser and change color affect lines. Click to start a line, second click to end a line.  Or, click and drag, with mouse up finishing the line. To extend a line, click on the last point, then second click to end. No other way to extend a line or add points.</summary>
		Line,
		///<summary>This is a sub-mode of Line. This allows dragging points instead of creating a new line. It also allows adding new points in the middle of a line. The shift key changes the hover cursor to indicate "delete" when over a point.</summary>
		LineEditPoints,
		///<summary>Freehand.</summary>
		Pen,
		///<summary></summary>
		Eraser,
		///<summary></summary>
		ChangeColor,
		///<summary>A sub-mode of Line.</summary>
		LineMeasure,
		///<summary>A sub-mode of Line.</summary>
		LineSetScale,
		///<summary>Always filled. Works just like pen.</summary>
		Polygon
	}

	public enum EnumLoadBitmapType{
		///<summary>Load into _arrayBitmapsShowing[idx] for each item in mount when SelectTreeNode.</summary>
		OnlyIdx,
		///<summary>Load into _arrayBitmapsShowing[idx] and _bitmapRaw when mount image is resized. When using single images rather than mounts, this is the only enum option used, including for SelectTreeNode and cropping.</summary>
		IdxAndRaw,
		///<summary>Load image into _bitmapRaw every time user selects new mount item, but not from disk if no bright/contr yet.</summary>
		OnlyRaw
	}
	#endregion External

}


//Claim payment and preauthorization EOBs and EHR amendments are not shown in this module: their window, FormImages, is built on this module's
//parts (S0-6 of the .NET 10 move, which also removed the old pre-2020 Images module).

//Features that we might add soon:
//Drag mount item, check mouse position to allow longer drags within single position.
//context menu in main panel (see ContrImages.menuMountItem_Opening)
//Yellow outline pixel width could be better: fixed instead of variable
//Switch to Direct2D for hardware speed and effects



