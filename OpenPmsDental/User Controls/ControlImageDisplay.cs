using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SecurityArea;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDental.UI;
using System.Drawing.Imaging;
using CodeBase.Controls;
using KnowledgeRequestNotification;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using Microsoft.Web.WebView2.Core;
using System.Threading.Tasks;
using ImagingCapture.Video;

namespace OpenPmsDental {
	///<summary>This is the control that shows the actual image or mount for the imaging module. It is always nested either inside FormImageFloat or in ControlImageDock.</summary>
	public partial class ControlImageDisplay:UserControl {
/*
ControlImageDisplay is always nested either inside FormImageFloat or in ControlImageDock.
There is always only one ControlImageDock, which stays permanently present in ControlImages.
There can be 0 or many FormImageFloats, all kept in a list in ControlImages. This list never contains a docked image.
When user drags to "undock" an image, what really happens is that a new FormImageFloat is created, and the ControlImageDisplay is moved over to it.

How zoom works (or at least once we thoroughly debug it)
There is a control at the top of ControlImages called ZoomSlider.
It's nested inside an ElementHost, but that's really irrelevant and is just part of the gradual conversion over to WPF.
ZoomSlider has 2 events that get raised when the user clicks or drags on it.
Those events have event handlers in ControlImages: zoomSlider_EventResetTranslation and zoomSlider_EventZoomed which then communicate with controlImageDisplay.
To pass the zoom from ControlImages down into controlImageDisplay, we generally set controlImageDisplay.ZoomSliderValue.
It can go the other way also. ControlImageDisplay has 3 zoom events: EventResetZoomSlider, EventZoomSliderSetByWheel, and EventZoomSliderSetValueAndMax.
There are 3 tiny corresponding event handlers in ControlImages which communicate with both zoomSlider and controlImageDisplay to change the zoom.
Here is the desired behavior:
1. Switching between images in any fashion never changes zoom.
2. Zoom resets if dragged to another monitor with a different dpi.
3. Zoom does not reset if popping a floater by dragging.
4. Other forms of dragging do not reset zoom.
5. Mouse wheel over an image selects that image and accurately starts adjusting the zoom.
*/
		#region Fields - Public
		///<summary>Color for drawing lines and text.</summary>
		public Color ColorFore;
		///<summary>Color for background of text. Can be transparent.</summary>
		public Color ColorTextBack;
		///<summary>Tracks when this form was launched from the Chart Module to prevent specific behavior when deleted.</summary>
		public bool DidLaunchFromChartModule;
		///<summary>For a few things, an actual reference to the imageSelector of the parent is handy.</summary>
		public WpfControls.UI.ImageSelector ImageSelector_;
		public LayoutManagerForms LayoutManager=new LayoutManagerForms();
		///<summary>The currently selected node type, key, and category.  This is specific to each window.  Can be null if nothing selected, which will cause pasted items to go to DefaultImageCategoryImportFolder pref if a DefNum exists, first category otherwise.</summary>
		private NodeTypeKeyCat _nodeTypeKeyCatSelected;
		///<summary></summary>
		public string PatFolder="";
		public Patient PatientCur=null;
		public bool IsPrinting=false;
		public bool ShowError=false;
		///<summary>Takes a deleted document (its DocNum) off the statements it was the copy of. A test puts its own here.</summary>
		public Action<long> ActionDetachFromStatements=Statements.DetachDocFromStatements;
		#endregion Fields - Public
		
		#region Fields - Private
		///<summary>Typically just one bitmap at idx 0.  Windowing (brightness/contrast) has already been applied. Does not have applied crop, flip, rotation, mount translation, global translation, or zoom.  If it's a mount, there is one for each mount position, and some can be null.</summary>
		private Bitmap[] _bitmapArrayShowing;
		///<summary>Typically just one document at idx 0.  For mounts, there is one for each mount position, which all start out null.</summary>
		private Document[] _documentArrayShowing;
		///<summary>This contains the raw image data for a single selected doc or mount item.  Used for Dicom instead of the usual _bitmapRaw.  Can be null.</summary>
		private BitmapDicom _bitmapDicomRaw;
		///<summary>Why the DICOM file of the last LoadBitmap is not shown, for the user (DicomHelper.GetNotReadMessage); "" when it is shown, is not
		///DICOM, or is missing.</summary>
		private string _dicomNotShownMessage="";
		///<summary>Only used when a single doc or mount item is selected.  This is the raw image that is the basis for BrightContrast adjustments.  Mount image might be scaled but it won't have any color adj.  If scaled, it's the same ratio as original.  We use width to calc scale, since height could be off by a partial pixel.  Does not have applied crop, flip, rotation, etc.  If the current selected bitmap is a Dicom image, then see _arrayDicomRaw instead.</summary>
		private Bitmap _bitmapRaw;
		///<summary></summary>
		private EnumCropPanAdj _cropPanAdj;
		private Cursor _cursorCrosshair;
		private Cursor _cursorLineAdd;
		private Cursor _cursorLineMove;
		private Cursor _cursorLinePoint;
		private Cursor _cursorLineSubtract;
		private Cursor _cursorMeasure;
		///<summary>Looks like an open hand.</summary>
		private Cursor _cursorPan;
		private Cursor _cursorScale;
		private DateTime _dateTimeMouseDownPanel;
		private EnumDrawMode _drawMode;
		///<summary>Used in Line mode and in Line Point editing. The index within _listImageDraws that we are editing.</summary>
		private int _idxImageDraw;
		///<summary>Only for Line Point editing. The index within the imageDraw.DrawingSegment.</summary>
		private int _idxPoint;
		///<summary>The index of the currently selected item within a mount. 0-indexed.  Frequently -1 to indicate no selection. No relation to mountItem.ItemOrder.</summary>
		private int _idxSelectedInMount=-1;
		///<summary>IMG-VIEW2: the slot outlined while a single image is dragged over it from the image list; -1 for none.</summary>
		private int _idxDropHighlight=-1;
		///<summary>Will normally be -1.</summary>
		private int _idxTextMouseDown=-1;
		private bool _isDraggingMount=false;
		///<summary>FB-1: in viewing mode (Pan), the mount slot whose image the left button went down on, or -1. Dragging it further than a
		///few pixels moves the image to another slot (or swaps it with the image there) instead of panning; a click still selects.</summary>
		private int _idxPanDragFrom=-1;
		///<summary>FB-1: the image of _idxPanDragFrom is being dragged in viewing mode.</summary>
		private bool _isPanSlotDragging;
		private bool _isLineExtending;
		///<summary>Todo: let Esc key cancel out of this.</summary>
		private bool _isLineStarted;
		private bool _isMouseDownPanel;
		private bool _isDraggingText;
		///<summary>This is the label that goes on panelHover</summary>
		private Label labelHover;
		///<summary>All the ImageDraw rows for this document or mount.</summary>
		private List<ImageDraw> _listImageDraws;
		///<summary>If a mount is currently selected, this is the list of the mount items on it. This is pulled from the database, and then the other two lists (_bitmapArrayShowing and _documentArrayShowing) are set to match this in length so that all three have a 1:1:1 relationship.</summary>
		private List<MountItem> _listMountItems=null;
		///<summary>For drawings and polygons.  This is just a temporary list while the mouse is down.  All points are in bitmap or mount coords. As the mouse is moved this list gets longer. On mouse up, it gets saved to the db, this list of points gets cleared, and panel invalidated.</summary>
		private List<PointF> _listPointFsDrawing=new List<PointF>();
		///<summary>Keeps track of the currently selected mount object (only when a mount is selected).</summary>
		private Mount _mountShowing=null;
		///<summary>For Pearl hover effect. Could be a window, but panel was slightly faster and easier. No logic for crashing into bounds. They can pan.</summary>
		private PanelOD panelHover;
		///<summary>When dragging mount bitmap, this is the current point of the bitmap, in mount coordinates.</summary>
		private Point _pointDragNow;
		///<summary>When dragging mount item, this is the starting point of the center of the mount item where raw image will draw, in mount coordinates.</summary>
		private Point _pointDragStart;
		///<summary>A temporary point where text measurement will show. Also see _stringMeasure.</summary>
		private Point _pointMeasureText;
		private Point _pointMouseDown=new Point(0,0);
		///<summary>Location of text in our memory object in list changes as we drag. Update goes to db on mouse up. Because the original point gets lost, this point is needed in order to calulate new text location.</summary>
		private Point _pointTextOriginal;
		///<summary>This translation is added to the bitmaps showing, based on user drags.  It's in bitmap/mount coords, not screen coords.</summary>
		private Point _pointTranslation;
		///<summary>When mouse down, this is recorded as the _pointTranslation for delta purposes while dragging.</summary>
		private Point _pointTranslationOld;
		///<summary>In panel coords.</summary>
		private Rectangle _rectangleCrop;
		///<summary>Does not control showing drawings for Pearl or any other external source.</summary>
		private bool _showDrawingsOD;
		///<summary>Indicates whether Pearl drawings should be shown.</summary>
		private bool _showDrawingsPearl;
		///<summary>List of Pearl types that are toggled to display. Set as local copy of ControlImages._listPearlCategoriesShown.</summary>
		private List<OpenPmsDentalBusiness.Pearl.EnumCategoryOD> _listPearlCategoriesShown=new List<OpenPmsDentalBusiness.Pearl.EnumCategoryOD>();
		///<summary>Temporary text that will show for measurement. Also see _pointMeasureText.</summary>
		private string _stringMeasure;
		///<summary>Displays PDFs.</summary>
		private ODWebView2 _odWebView2=null;
		///<summary>Plays a video document in place of the image (IMG-P4d). Hidden otherwise.</summary>
		private ControlVideoPlayer _controlVideoPlayer;
		///<summary>The saved adjust filters (IMG-P3) of the documents showing, by DocNum; null for a document without any. Read once per document
		///(a mount's in one query) and emptied by ClearObjects.</summary>
		private Dictionary<long,ImageAdjustSettings> _dictAdjustSettings=new Dictionary<long,ImageAdjustSettings>();
		///<summary>SPEED step 3: loads the pictures of this window in the background. ClearObjects gives up what is still loading.</summary>
		private readonly PictureLoader<PictureRead> _pictureLoader=new PictureLoader<PictureRead>(new WindowsFormsSynchronizationContext());
		///<summary>The mount's images (DocNum) whose pictures are still coming: their places are not empty.</summary>
		private readonly HashSet<long> _hashSetDocNumsComing=new HashSet<long>();
		///<summary>What waits for the pictures (RunWhenPicturesLoaded).</summary>
		private readonly List<Action> _listActionsWhenLoaded=new List<Action>();
		///<summary>IMG-P3c, the viewing aids: the magnifier's zoom (0 off, 2 or 4; the M key), the spot enhancer (the S key) and its radius in
		///panel pixels (Ctrl+wheel), the last pointer position over the image, and showing the selected image's original (the O key).</summary>
		private int _magnifierZoom;
		private bool _isSpotEnhance;
		private int _spotRadius=80;
		private Point _pointMouseLast;
		private bool _isMouseInPanel;
		private bool _isShowingOriginal;
		///<summary>IMG-P3c, right-drag brightness/contrast: where the right button went down, whether it has dragged, the window and the bars'
		///values at the start, the row before.</summary>
		private Point _pointRightDown;
		private bool _isRightDown;
		private bool _isRightDragging;
		private int _brightnessDragStart;
		private int _contrastDragStart;
		private Document _documentDragOld;
		///<summary>The right-click menu's Teeth item (imaging design P2), made in code after Info.</summary>
		private ToolStripMenuItem _menuItemTeeth;
		///<summary>FB-1: "Retake X-ray..." on a mount slot that holds an image: ControlImages starts the capture session for that slot.</summary>
		private ToolStripMenuItem _menuItemRetake;
		///<summary>FB-2b-2: "Save as Single Image" on a mount slot that holds an image, and "Split into Single Images" on a mount with no slot
		///selected (docs/specs/fb2-blockouts-and-mounts.md, 5.1). Disabled with the reason where they do not apply.</summary>
		private ToolStripMenuItem _menuItemSaveSingle;
		private ToolStripMenuItem _menuItemSplit;
		///<summary>The browser that prints PDFs (PrintPDF), in no window. Disposed with this control. Null until the first print.</summary>
		private ODWebView2 _odWebView2Print=null;
		///<summary>PRINT-LOG: what the file of CreatePDF holds, for the lines of the audit trail once it is printed.</summary>
		private readonly List<PrintedItem> _listPrintedItems=new List<PrintedItem>();
		///<summary>The location of the file that <see cref="_odWebView2" /> has navigated to.</summary>
		private string _odWebView2FilePath=null;
		///<summary>This is needed as we switch betwen windows, in order to set the zoomSlider.</summary>
		private ZoomSliderState _zoomSliderStateInitial;
		///<summary>Property backer.</summary>
		private int _zoomSliderValue;
		#endregion Fields - Private

		#region Constructor
		public ControlImageDisplay() {
			InitializeComponent();
			_cursorPan=new Cursor(GetType(),"CursorPalm.cur");
			panelMain.Cursor=_cursorPan;
			panelMain.MouseWheel += panelMain_MouseWheel;//here because not browsable in designer
			panelMain.MouseCaptureChanged+=(sender,e) => {
				if(_isRightDragging && !panelMain.Capture){
					EndRightDrag();//IMG-P3c: a lost capture (Alt+Tab, a popup) ends a right-drag, saved, with the menu back
				}
			};
			panelMain.ContextMenuStrip=menuPanelMain;
			//Teeth (imaging design P2): made in code, after Info, so the designer file is unchanged.
			_menuItemTeeth=new ToolStripMenuItem("Teeth...");
			_menuItemTeeth.Name="menuItemTeeth";
			_menuItemTeeth.Click+=menuPanelMain_Click;
			menuPanelMain.Items.Insert(menuPanelMain.Items.IndexOf(menuItemInfo)+1,_menuItemTeeth);
			_menuItemRetake=new ToolStripMenuItem("Retake X-ray...");
			_menuItemRetake.Name="menuItemRetake";
			_menuItemRetake.Click+=menuPanelMain_Click;
			menuPanelMain.Items.Insert(menuPanelMain.Items.IndexOf(_menuItemTeeth)+1,_menuItemRetake);
			menuPanelMain.Opening+=menuPanelMain_OpeningRetake;
			_menuItemSaveSingle=new ToolStripMenuItem("Save as Single Image");
			_menuItemSaveSingle.Name="menuItemSaveSingle";
			_menuItemSaveSingle.Click+=menuPanelMain_Click;
			menuPanelMain.Items.Add(_menuItemSaveSingle);
			_menuItemSplit=new ToolStripMenuItem("Split into Single Images");
			_menuItemSplit.Name="menuItemSplit";
			_menuItemSplit.Click+=menuPanelMain_Click;
			menuPanelMain.Items.Add(_menuItemSplit);
			menuPanelMain.ShowItemToolTips=true;//the reason a disabled item does not apply
			_odWebView2=new ODWebView2();//Include a WebView2 object for loading .pdf files.
			_odWebView2.Visible=false;
			_odWebView2.Dock=DockStyle.Fill;
			_odWebView2.DoBlockNavigation=true;
			LayoutManager.Add(_odWebView2,this);
			_controlVideoPlayer=new ControlVideoPlayer(x => LayoutManager.Scale(x));
			_controlVideoPlayer.Visible=false;
			_controlVideoPlayer.Dock=DockStyle.Fill;
			_controlVideoPlayer.EventFrameSaved+=(sender,docNum) => EventFillTree?.Invoke(this,true);
			_controlVideoPlayer.EventThumbnailSaved+=(sender,e) => ThumbnailRefresh();
			LayoutManager.Add(_controlVideoPlayer,this);
			_cursorCrosshair=new Cursor(GetType(),"CursorCrosshair.cur");
			_cursorLineAdd=new Cursor(GetType(),"CursorLineAdd.cur");
			_cursorLineMove=new Cursor(GetType(),"CursorLinePoint.cur");
			_cursorLinePoint=new Cursor(GetType(),"CursorLinePoint2.cur");
			_cursorLineSubtract=new Cursor(GetType(),"CursorLineSubtract.cur");
			_cursorMeasure=new Cursor(GetType(),"CursorMeasure.cur");
			_cursorScale=new Cursor(GetType(),"CursorScale.cur");
			panelHover=new PanelOD();
			panelHover.Size=new Size(200,200);
			panelHover.Visible=false;
			LayoutManager.Add(panelHover,panelMain);
			labelHover=new Label();
			labelHover.Size=new Size(190,190);//10 pixels of margin all around
			labelHover.Location=new Point(3,3);
			labelHover.Anchor=AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom;
			LayoutManager.Add(labelHover,panelHover);
		}
		#endregion Constructor

		#region Events
		public event EventHandler<ToolBarButtonState> EventEnableToolBarButtons;
		///<summary>SPEED step 3: the last of the pictures that were loading in the background is there.</summary>
		public event EventHandler EventPicturesLoaded;
		///<summary>Use this to trigger a FillTree in the parent. Bool true to keep selection, or false to not select anything.</summary>
		public event EventHandler<bool> EventFillTree;
		///<summary>With the various nested WPF and Winforms controls, focus wasn't working reliably, so this is an alternative built from scratch.</summary>
		public event EventHandler EventGotODFocus;
		///<summary>Use this to trigger a SelectTreeNode in the parent. When refreshing a mount, it must be done at parent level instead of here in order to include unmounted bar, etc. Pass null to reselect current node.</summary>
		public event EventHandler<NodeTypeAndKey> EventSelectTreeNode;
		///<summary>A double-click on an image asks for the image viewer window (owner, 2026-11-22). The int is the image's index in this display (0 for a single image). ControlImages opens or reuses the window.</summary>
		public event EventHandler<int> EventViewerRequested;
		///<summary>FB-1: "Retake X-ray..." on the mount slot at this index (its image is taken again with the capture session).</summary>
		public event EventHandler<int> EventRetakeRequested;
		///<summary>FB-2b-2: "Save as Single Image" on the mount slot at this index.</summary>
		public event EventHandler<int> EventSaveAsSingleRequested;
		///<summary>FB-2b-2: "Split into Single Images" on the mount showing.</summary>
		public event EventHandler EventSplitRequested;
		///<summary>The A key, here or in the image viewer window, asks for the Enhance window on the image at this index (IMG-P3b).</summary>
		public event EventHandler<int> EventEnhanceRequested;
		///<summary>An image's brightness/contrast or filters were saved (IMG-P3b): the image viewer window shows them.</summary>
		public event EventHandler EventAdjustSaved;
		///<summary>Ctrl+Z (false) or Ctrl+Y (true) on the image: the Enhance window's undo or redo (IMG-P3c).</summary>
		public event EventHandler<bool> EventUndoRequested;
		///<summary>True when Ctrl+Z/Ctrl+Y have somewhere to go (the Enhance window is open); otherwise the keys are left alone, for example for a
		///PDF's own undo. Set by ControlImages.</summary>
		public Func<bool> FuncCanUndo;
		///<summary>A right-drag saved a new window for the selected image (IMG-P3c): the Enhance window shows it.</summary>
		public event EventHandler EventWindowDragged;
		///<summary>This event bubbles up to the parent, which then sets the property here.</summary>
		public event EventHandler<EnumCropPanAdj> EventSetCropPanEditAdj;
		///<summary>This event bubbles up to the parent, which then calls SetDrawMode() here.</summary>
		public event EventHandler<EnumDrawMode> EventSetDrawMode;
		///<summary>This event is fired from SetWindowingSlider, which makes the decisions about the windowing for what's showing.  The event bubbles up to the parent to set windowingSlider min and max.  But there is no property here to affect.  Separately, the parent can call SetWindowingSlider, which will then also fire this event like normal. Finally, in windowingSlider_Scroll, the parent directly sets min and max on the document within this window.</summary>
		public event EventHandler<WindowingEventArgs> EventSetWindowingSlider;
		///<summary>This event bubbles up to the parent, which then sets the property here.  This sets the zoom slider so that the middle tick will be at the "fit" zoom.  This is needed any time the image is rotated or cropped, or if the form size changes.</summary>
		public event EventHandler<ZoomSliderState> EventResetZoomSlider;
		///<summary>This event is fired when the thumbnail needs to be refreshed.</summary>
		public event EventHandler EventThumbnailNeedsRefresh;
		///<summary>This event bubbles up to the parent, which then sets the property here.</summary>
		public event EventHandler<float> EventZoomSliderSetByWheel;
		///<summary>If you use this event, you must also set the ZoomSliderValue.</summary>
		public event EventHandler<int> EventZoomSliderSetValueAndMax;
		#endregion Events

		#region Properties
		///<summary>When SetZoomSlider is called, the "fit" zoom is calculated and stored here. Then, EventSetZoomSlider is raised, which causes the parent to set the zoom here. This is all repeated any time image is rotated or cropped or if form size changes.</summary>
		public ZoomSliderState ZoomSliderStateInitial{
			get{
				return _zoomSliderStateInitial;
			}
			set{
				_zoomSliderStateInitial=value;
			}
		}

		///<summary>This allows the value to flow down into this window.  To send zoom setting up to parent and zoomSlider, there are a 3 events.</summary>
		public int ZoomSliderValue{
			get{
				return _zoomSliderValue;
			}
			set{
				_zoomSliderValue=value;
				panelMain.Invalidate();
			}
		}
		#endregion Properties

		#region Methods - Public
		///<summary>A window with an image of this patient was opened beside the module, which closes it when another patient is chosen.</summary>
		public event EventHandler<FormImageViewer> EventViewerOpened;

		///<summary>IMG-DISP-2: Image Info's Open (design 4.9): the other image of a pair in the image viewer, its own window, rendered as Claim
		///attachments render a document (a DICOM through its stored window), so it opens even when its category is hidden. It says whose image it is.</summary>
		public void OpenDocumentInViewer(Document document) {
			if(document==null) {
				return;
			}
			Bitmap bitmap=IsReadThroughApi ? GetBitmapRouted(document)
				: ClaimAttachDicomL.GetBitmapForDocument(this,document,ImageStore.GetPatientFolder(PatientCur,ImageStore.GetPreferredAtoZpath()),doIncludeDrawings:true);
			if(bitmap==null) {
				return;
			}
			ShowInViewer(bitmap,document);
		}

		private void ShowInViewer(Bitmap bitmap,Document document) {
			FormImageViewer formImageViewer=new FormImageViewer();
			formImageViewer.SetStartBounds(this);
			formImageViewer.SetImage(bitmap,(PatientCur==null ? "" : PatientCur.GetNameLF()+": ")+Defs.GetName(DefCat.ImageCats,document.DocCategory)+", "+document.DateCreated.ToShortDateString()
				+(string.IsNullOrEmpty(document.Description) ? "" : ", "+document.Description));
			formImageViewer.Show();
			EventViewerOpened?.Invoke(this,formImageViewer);
		}

		///<summary>IMG-DISP-2 (design 4.9, owner 2026-12-02 Q4): the other images of the pairs of listDocuments, which a delete takes along, after
		///the same checks a delete of them would make (ImageDelete for each one's date, signed images, task and lab attachments). Null when one may not
		///be deleted: the message says which and why, and nothing is deleted.</summary>
		private List<Document> GetPartnersToDelete(List<Document> listDocuments) {
			List<Document> listPartners;
			if(IsReadThroughApi) {
				listPartners=GetPartnersRouted(listDocuments);
				if(listPartners==null) {
					return null;
				}
			}
			else try {
				listPartners=DocumentPairs.GetPartners(listDocuments);
			}
			catch(Exception ex) {
				ex.DoNothing();//no pair table yet: no partners
				return new List<Document>();
			}
			foreach(Document documentPartner in listPartners) {
				string what=Lan.g(this,"The other image of this X-ray")+" ("+Defs.GetName(DefCat.ImageCats,documentPartner.DocCategory)+", "
					+documentPartner.DateCreated.ToShortDateString()+")";
				if(!Security.IsAuthorized(EnumPermType.ImageDelete,documentPartner.DateCreated,suppressMessage:true)) {
					MessageBox.Show(what+" "+Lan.g(this,"may not be deleted by you (Image Delete for its date), so neither image was deleted."));
					return null;
				}
				if(!ImageSignaturePermissions.IsAuthorizedToDelete(documentPartner)) {
					return null;
				}
				if(IsReadThroughApi) {
					continue;//what it is attached to the API says, before it deletes anything
				}
				TaskAttachment taskAttachment=TaskAttachments.GetOneByDocNum(documentPartner.DocNum);
				if(taskAttachment!=null) {
					MessageBox.Show(what+" "+Lan.g(this,"is attached to")+" "+new StoredTextNamer().GetShownOne(RecordKind.Task,taskAttachment.TaskNum,isShort:false)+". "+Lan.g(this,"Detach it first; neither image was deleted."));//NAMES-2: the task by name
					return null;
				}
				if(EhrLabImages.GetFirstLabForDocNum(documentPartner.DocNum)!=null) {
					MessageBox.Show(what+" "+Lan.g(this,"is attached to a lab order. Detach it first; neither image was deleted."));
					return null;
				}
			}
			return listPartners;
		}

		///<summary>SP-STMT: those of the documents that are the copy of a statement; most images are of none. Null with the reason shown when the OpenPMS API, which takes them off their statements, can't be used:
		///nothing is deleted then.</summary>
		private List<long> GetDocNumsOfStatements(IEnumerable<Document> documents) {
			try {
				return Statements.GetDocNumsToDetach(documents.Select(x => x.DocNum));
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				MessageBox.Show(this,GetTextAfter(Lan.g(this,"Nothing can be deleted now."),ex));
				return null;
			}
		}

		///<summary>SP-STMT: takes the deleted ones of the documents off their statements (Statements.DetachDeletedDocs), after the delete.</summary>
		private void DetachFromStatements(List<long> listDocNums) {
			try {
				Statements.DetachDeletedDocs(listDocNums,ActionDetachFromStatements);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				MessageBox.Show(this,Lan.g(this,"The document is deleted, but its statement still refers to it.")+"\r\n"+ex.Message);
			}
		}

		///<summary>Deletes the specified document from the database and refreshes the tree view. Set securityCheck false when creating a new document that might get cancelled.  Document is passed in because it might not be in the tree if the image folder it belongs to is now hidden.</summary>
		public void DeleteDocument(bool isVerbose,bool doSecurityCheck,Document document) {
			if(!TryDelete(isVerbose,doSecurityCheck,document)) {
				return;
			}
			if(IsDocumentShowing()){
				EventFillTree?.Invoke(this,false);
				ClearObjects();
				_listImageDraws=IsReadThroughApi ? new List<ImageDraw>() : ImageDraws.RefreshForDoc(document.DocNum);
				SelectTreeNode2(null);
				ThumbnailRefresh();
				panelMain.Invalidate();
			}
			if(IsMountItemSelected()){
				//need to review with more situations.  What if item isn't filled yet?
				_documentArrayShowing[_idxSelectedInMount]=null;
				_bitmapArrayShowing[_idxSelectedInMount]=null;
				RefreshDraws();
				ThumbnailRefresh();
				panelMain.Invalidate();
			}
		}

		///<summary>An image in the unmounted bar of the mount that shows: the permissions, the questions and the entries of the Audit Trail of Delete. False when it stays; why was said.</summary>
		public bool DeleteUnmounted(Document document) {
			return TryDelete(isVerbose:true,doSecurityCheck:true,document,question:"Permanently delete the image selected below?");
		}

		///<summary>Without what shows the document. question: in place of the one for what is selected. False when nothing was deleted; why was said.</summary>
		private bool TryDelete(bool isVerbose,bool doSecurityCheck,Document document,string question="") {
			if(doSecurityCheck) {
				//24.4: a signed image also needs SignedImageEdit.
				if(!ImageSignaturePermissions.IsAuthorizedToDelete(document)) {
					return false;
				}
			}
			TaskAttachment taskAttachment=IsReadThroughApi ? null : TaskAttachments.GetOneByDocNum(document.DocNum);//READS-IMAGES: what it is attached to the API says, before it deletes anything
			if(taskAttachment!=null) {
				MessageBox.Show(Lan.g(this,"This document is attached to")+" "+new StoredTextNamer().GetShownOne(RecordKind.Task,taskAttachment.TaskNum,isShort:false)+". "+Lan.g(this,"Detach document from this task before deleting the document."));//NAMES-2: the task by name
				return false;
			}
			EhrLab ehrLab=IsReadThroughApi ? null : EhrLabImages.GetFirstLabForDocNum(document.DocNum);
			if(ehrLab!=null) {
				string dateStr=ehrLab.ObservationDateTimeStart.PadRight(8,'0').Substring(0,8);//stored in DB as yyyyMMddhhmmss-zzzz
				DateTime dateTime=PIn.Date(dateStr.Substring(4,2)+"/"+dateStr.Substring(6,2)+"/"+dateStr.Substring(0,4));
				MessageBox.Show(Lan.g(this,"This image is attached to a lab order for this patient on "+dateTime.ToShortDateString()+". "+Lan.g(this,"Detach image from this lab order before deleting the image.")));
				return false;
			}
			//EnableAllToolBarButtons(false);
			List<Document> listPartners=new List<Document>();
			if(doSecurityCheck) {
				listPartners=GetPartnersToDelete(new List<Document> { document });
				if(listPartners==null) {
					return false;
				}
			}
			if(isVerbose && listPartners.Count>0) {
				//IMG-DISP-2: deleting either image of a pair always deletes both (owner, 2026-12-02); the one question names both.
				bool isOriginal=IsOriginalOfPair(document.DocNum);
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,isOriginal ? "Delete this 16-bit original and its display image, the X-ray staff work with?"
					: "Delete this X-ray and its 16-bit original?"))
				{
					return false;
				}
			}
			else if(isVerbose) {
				if(question!="") {
					if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,question)) {
						return false;
					}
				}
				else if(IsMountItemSelected()){
					if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete item from within the mount?")) {
						return false;
					}
				}
				else if(document.ImgType.In(ImageType.Document,ImageType.File)){
					if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete document?")) {
						return false;
					}
				}
				else{
					if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete image?")) {
						return false;
					}
				}
			}
			List<long> listDocNumsOfStatements=GetDocNumsOfStatements(new[] { document }.Concat(listPartners));
			if(listDocNumsOfStatements==null) {
				return false;
			}
			if(_controlVideoPlayer?.Document!=null && _controlVideoPlayer.Document.DocNum==document.DocNum) {
				_controlVideoPlayer.StopAndRelease();//the video being shown is open in the player: let go of it, after the checks and the question
			}
			//SelectTreeNode(null);//Release access to current image so it may be properly deleted.
			Document[] documentArray=new[] { document }.Concat(listPartners).ToArray();
			try {
				ImageStore.DeleteDocuments(documentArray,PatFolder,isCancelled:!isVerbose && !doSecurityCheck);//without both: Item Info of a new document was closed without saving
			}
			catch(Exception ex) {  //Image could not be deleted, in use.
				MessageBox.Show(this,GetTextAfter(Lan.g(this,"The image was not deleted."),ex));
				DetachFromStatements(listDocNumsOfStatements);//of a pair the other image may be gone
				EventFillTree?.Invoke(this,true);
				return false;//it is still there, and stays on the screen
			}
			if(IsDocumentShowing()){
				LeaveView();
			}
			DetachFromStatements(listDocNumsOfStatements);
			return true;
		}

		public void DocumentAcquiredForMount(Document document,Bitmap bitmap,MountItem mountItem,bool flipOnAcquire){
			//_bitmapDicomRaw=bitmapDicom;
			Document documentOld=document.Copy();
			document.MountItemNum=mountItem.MountItemNum;
			if(flipOnAcquire){
				document.IsFlipped=true;
			}
			document.DegreesRotated=mountItem.RotateOnAcquire;
			document.ToothNumbers=mountItem.ToothNumbers;
			if(ImagesCalls.IsOn()){//MA-ROUTE-IMAGES: filed in its place already
				DocumentSaves.PutBack(document,documentOld);
			}
			else{
				Documents.Update(document,documentOld);
			}
			if(mountItem.ItemOrder==-1){//unmounted
				//this is a little clumsy. Will convert all these arrays to list when time.
				List<Document> listDocuments=_documentArrayShowing.ToList();
				listDocuments.Add(document);
				_documentArrayShowing=listDocuments.ToArray();
				List<Bitmap> listBitmaps=_bitmapArrayShowing.ToList();
				listBitmaps.Add(new Bitmap(bitmap));
				_bitmapArrayShowing=listBitmaps.ToArray();
				_listMountItems.Add(mountItem);
				//not going to apply bright/contrast because it's an acquire. Doubt it's needed.
				return;
			}
			//The following lines are from LoadBitmap(OnlyIdx), but optimized for the situation when we already have the bitmap
			SetDocumentShowing(_idxSelectedInMount,document);
			SetBitmapShowing(_idxSelectedInMount,new Bitmap(bitmap));
			//_bitmapRaw: don't load this because it would waste time.  Instead, deselect after loop.
			ImageHelper.ApplyColorSettings(GetBitmapShowing(_idxSelectedInMount),
				GetDocumentShowing(_idxSelectedInMount).WindowingMin,GetDocumentShowing(_idxSelectedInMount).WindowingMax);
			ThumbnailRefresh();
			panelMain.Invalidate();
		}

		///<summary>Sets appropriate toolBarButtons for document vs mount vs none/category. Works by firing off EventEnableToolBarButtons so ControlImages can actually do the work.</summary>
		public void EnableToolBarButtons(){
			ToolBarButtonState toolBarButtonState;
			if(IsLoadingPictures){
				//Everything that works on the pictures waits for the last one. EventPicturesLoaded enables it.
				toolBarButtonState=new ToolBarButtonState(print:false, delete:false, info:false, sign:false, export:false, copy:false, brightAndContrast:false, zoom:true, zoomOne:false, crop:false, pan:true, adj:false, size:false, flip:false, rotateL:false, rotateR:false, rotate180:false, draw:false, unmount:false);
				EventEnableToolBarButtons?.Invoke(this,toolBarButtonState);
			}
			else if(IsDocumentShowing()){
				bool doShowPrint=panelMain.Visible;
				bool doShowExport=!GetDocumentShowing(0).FileName.IsNullOrEmpty();
				toolBarButtonState=new ToolBarButtonState(print:doShowPrint, delete:true, info:true, sign:true, export:doShowExport, copy:panelMain.Visible, brightAndContrast:panelMain.Visible, zoom:panelMain.Visible, zoomOne:false, crop:panelMain.Visible, pan:panelMain.Visible, adj:false, size:panelMain.Visible, flip:panelMain.Visible, rotateL:panelMain.Visible, rotateR:panelMain.Visible, rotate180:panelMain.Visible,draw:panelMain.Visible, unmount:false);
				EventEnableToolBarButtons?.Invoke(this,toolBarButtonState);
			}
			else if(IsMountShowing()){
				if(_idxSelectedInMount==-1){//entire mount
					toolBarButtonState=new ToolBarButtonState(print:true, delete:true, info:true, sign:false, export:true, copy:true, brightAndContrast:false, zoom:true, zoomOne:false, crop:false, pan:true, adj:true, size:false, flip:false, rotateL:false, rotateR:false, rotate180:false,draw:true, unmount:false);
					EventEnableToolBarButtons?.Invoke(this,toolBarButtonState);
				}
				else{//individual image
					toolBarButtonState=new ToolBarButtonState(print:true, delete:true, info:true, sign:false, export:true, copy:true, brightAndContrast:true, zoom:true, zoomOne:true, crop:false, pan:true, adj:true, size:true, flip:true, rotateL:true, rotateR:true, rotate180:true,draw:true, unmount:true);
					EventEnableToolBarButtons?.Invoke(this,toolBarButtonState);
				}
			}
			else{
				//none or category
				//All false.  This is also done in ControlImagesJ.DisableAllToolBarButtons() when module is selected.
				toolBarButtonState=new ToolBarButtonState(print:false, delete:false, info:false, sign:false, export:false, copy:false, brightAndContrast:false, zoom:false, zoomOne:false, crop:false, pan:true, adj:false, size:false, flip:false, rotateL:false, rotateR:false, rotate180:false, draw:false, unmount:false);
				EventEnableToolBarButtons?.Invoke(this,toolBarButtonState);
			}
		}

		///<summary></summary>
		public void formVideo_BitmapCapturedMount(object sender, Bitmap bitmap, Document document){
			if(IsMountItemSelected()){
				//user must have clicked onto an occupied position in the middle of a series.
				MessageBox.Show(Lan.g(this,"Please select an empty mount position first."));
				return;
			}
			if(_idxSelectedInMount==-1){
				//user must have clicked outside mount to deselect
				MessageBox.Show(Lan.g(this,"Please select an empty mount position first."));
				return;
			}
			Document documentOld=document.Copy();
			document.MountItemNum=_listMountItems[_idxSelectedInMount].MountItemNum;
			Mount mount=GetMountShowing();
			if(mount.FlipOnAcquire){
				document.IsFlipped=true;
			}
			document.DegreesRotated=_listMountItems[_idxSelectedInMount].RotateOnAcquire;
			document.ToothNumbers=_listMountItems[_idxSelectedInMount].ToothNumbers;
			if(ImagesCalls.IsOn()){//MA-ROUTE-IMAGES: filed in its place already
				DocumentSaves.PutBack(document,documentOld);
			}
			else{
				Documents.Update(document,documentOld);
			}
			//The following lines are from LoadBitmap(OnlyIdx), but optimized for the situation when we already have the bitmap
			_documentArrayShowing[_idxSelectedInMount]=document;
			SetBitmapShowing(_idxSelectedInMount,new Bitmap(bitmap));
			//_bitmapRaw: don't load this because it would waste time.  Instead, deselect after loop.
			ImageHelper.ApplyColorSettings(GetBitmapShowing(_idxSelectedInMount),
				_documentArrayShowing[_idxSelectedInMount].WindowingMin,_documentArrayShowing[_idxSelectedInMount].WindowingMax);
			bitmap?.Dispose();
			//Select next slot position, in preparation for next image.-------------------------------------------------
			List<MountItem> listMountItemsAvail=GetAvailSlots(1);
			if(listMountItemsAvail is null){//no more available slots, so we are done
				_idxSelectedInMount=-1;
				panelMain.Invalidate();
				return;
			}
			MountItem mountItem=_listMountItems.FirstOrDefault(x=>x.MountItemNum==listMountItemsAvail[0].MountItemNum);
			if(mountItem==null){//should not be possible
				return;
			}
			_idxSelectedInMount=_listMountItems.IndexOf(mountItem);
			panelMain.Invalidate();
			//wait for next event to fire
		}

		///<summary>Returns a list of available slots, starting with the one selected.  It will loop back around at the end to fill remaining slots.  Will return null if not enough slots.  But if you supply countNeed -1, then it will give you a list of all available.</summary>
		public List<MountItem> GetAvailSlots(int countNeed=-1){
			//make a list of all the empty mount slots
			List<MountItem> listMountItemsAvail=new List<MountItem>();
			int idxItem=_idxSelectedInMount;
			if(idxItem==-1){
				idxItem=0;
			}
			//idxItem could be in the middle of _listMountItems.  
			while(idxItem<_listMountItems.Count){
				if(_documentArrayShowing[idxItem]!=null){
					//occupied
					idxItem++;
					continue;
				}
				if(_listMountItems[idxItem].ItemOrder==0){
					//text items are not available 
					idxItem++;
					continue;
				}
				listMountItemsAvail.Add(_listMountItems[idxItem]);
				idxItem++;
			}
			if(_idxSelectedInMount>0){//Second loop to catch items lower than the first loop
				idxItem=0;
				while(idxItem<_idxSelectedInMount){
					if(_documentArrayShowing[idxItem]!=null){
						idxItem++;
						continue;
					}
					if(_listMountItems[idxItem].ItemOrder==0){
						idxItem++;
						continue;
					}
					listMountItemsAvail.Add(_listMountItems[idxItem]);
					idxItem++;
				}
			}
			if(countNeed!=-1 && listMountItemsAvail.Count<countNeed){
				return null;
			}
			return listMountItemsAvail;
		}

		///<summary>Specify 0 when a single document is selected, or specify the idx within a mount.  Pulls from _arrayBitmapsShowing. Can return null. Windowing (brightness and contrast) is already applied.</summary>
		public Bitmap GetBitmapShowing(int idx) {
			if(_bitmapArrayShowing==null){
				return null;
			}
			if(idx>_bitmapArrayShowing.Length-1){
				return null;
			}
			return _bitmapArrayShowing[idx];
		}

		///<summary>Specify 0 when a single document is selected, or specify the idx within a mount.  Pulls from _documentArrayShowing. Can return null. It is optional to use this instead of using _documentArrayShowing directly. The advantage is that's it's safer in certain situations where _documentArrayShowing might be null or length might be incorrect.</summary>
		public Document GetDocumentShowing(int idx) {
			if(_documentArrayShowing==null){
				return null;
			}
			if(idx>_documentArrayShowing.Length-1){
				return null;
			}
			return _documentArrayShowing[idx];
		}

		public int GetIdxSelectedInMount(){
			return _idxSelectedInMount;
		}

		///<summary>SPEED step 3: true from the choice of an image or a mount until its last picture is there.</summary>
		public bool IsLoadingPictures{
			get{ return _pictureLoader.IsLoading; }
		}

		///<summary>Runs the action when the last picture is there; at once when none is coming. Never when something else is chosen before.</summary>
		public void RunWhenPicturesLoaded(Action action){
			if(!IsLoadingPictures){
				action();
				return;
			}
			_listActionsWhenLoaded.Add(action);
		}


		public List<Bitmap> GetListBitmaps(){
			return _bitmapArrayShowing.ToList();
		}

		public List<MountItem> GetListMountItems(){
			return _listMountItems;
		}

		///<summary>Returns null if no mount showing.</summary>
		public Mount GetMountShowing(){
			//When inside this form, it's better to just directly use _mountShowing.
			if(!IsMountShowing()){
				return null;
			}
			return _mountShowing;
		}

		///<summary></summary>
		public NodeTypeAndKey GetNodeTypeAndKey(){
			if(_nodeTypeKeyCatSelected==null){
				return new NodeTypeAndKey(EnumImageNodeType.None,0);
			}
			return new NodeTypeAndKey(_nodeTypeKeyCatSelected.ImageNodeType,_nodeTypeKeyCatSelected.PriKey);
		}

		///<summary></summary>
		public EnumImageNodeType GetSelectedType(){
			if(_nodeTypeKeyCatSelected==null){
				return EnumImageNodeType.None;
			}
			return _nodeTypeKeyCatSelected.ImageNodeType;
		}

		///<summary></summary>
		public long GetSelectedPriKey(){
			if(_nodeTypeKeyCatSelected==null){
				return 0;
			}
			return _nodeTypeKeyCatSelected.PriKey;
		}

		public List<WpfControls.UI.UnmountedObj> GetUmountedObjs(){
			List<WpfControls.UI.UnmountedObj> listUnmountedObjs=new List<WpfControls.UI.UnmountedObj>();
			for(int i=0;i<_listMountItems.Count;i++){
				if(_listMountItems[i].ItemOrder!=-1){
					continue;
				}
				WpfControls.UI.UnmountedObj unmountedObj=new WpfControls.UI.UnmountedObj();
				unmountedObj.MountItem_=_listMountItems[i];
				unmountedObj.Document_=_documentArrayShowing[i];//could be null
				if(_bitmapArrayShowing[i]!=null) {//could be null
					unmountedObj.SetBitmap(_bitmapArrayShowing[i]);
				}
				listUnmountedObjs.Add(unmountedObj);
			}
			return listUnmountedObjs;
		}

		///<summary>Invalidates the color image setting and recalculates.  This is not on a separate thread.  Instead, it's just designed to run no more than about every 300ms, which completely avoids any lockup.</summary>
		///<param name="doApplyAdjust">False shows brightness/contrast only, without the saved filters: the fast preview while a slider moves
		///(IMG-P3b). The next call with true shows them.</param>
		public void InvalidateSettingsColor(bool doApplyAdjust=true) {
			//IMG-P3c: any re-render (a slider, a preview, a save) ends showing the original, so a thumbnail or a viewer never takes it.
			_isShowingOriginal=false;
			if(IsDocumentShowing()){
				//if((imageSettingFlags & ImageSettingFlags.COLORFUNCTION) !=0 || (imageSettingFlags & ImageSettingFlags.CROP) !=0){
				//We don't do any flip, rotate, or crop here
				GetBitmapShowing(0)?.Dispose();
				if(_bitmapRaw!=null){
					SetBitmapShowing(0,ImageHelper.CopyWithBrightContrast(GetDocumentShowing(0),_bitmapRaw));
				}
				if(_bitmapDicomRaw!=null){
					//IMG-P3c-2: a DICOM image's filters with its window (noise reduction and sharpening on the 16-bit data); ApplyAdjust skips DICOM
					SetBitmapShowing(0,ImageAdjust.WindowDicom(_bitmapDicomRaw,GetDocumentShowing(0).WindowingMin,GetDocumentShowing(0).WindowingMax,
						doApplyAdjust ? GetAdjustSettings(GetDocumentShowing(0)) : null));
				}
				if(doApplyAdjust){
					ApplyAdjust(0);
				}
				panelMain.Invalidate();
			}
			if(IsMountItemSelected()){
				_bitmapArrayShowing[_idxSelectedInMount]?.Dispose();
				if(_bitmapRaw!=null){
					_bitmapArrayShowing[_idxSelectedInMount]=ImageHelper.CopyWithBrightContrast(_documentArrayShowing[_idxSelectedInMount],_bitmapRaw);
				}
				if(_bitmapDicomRaw!=null){
					Bitmap bitmapTemp=ImageAdjust.WindowDicom(_bitmapDicomRaw,_documentArrayShowing[_idxSelectedInMount].WindowingMin,
						_documentArrayShowing[_idxSelectedInMount].WindowingMax,doApplyAdjust ? GetAdjustSettings(_documentArrayShowing[_idxSelectedInMount]) : null);
					_bitmapArrayShowing[_idxSelectedInMount]=new Bitmap(bitmapTemp);
					bitmapTemp.Dispose();//this is not efficient
				}
				if(doApplyAdjust){
					ApplyAdjust(_idxSelectedInMount);
				}
				panelMain.Invalidate();
				//eventually: only invalidate the rectangle of single mount item
			}
		}

		///<summary>Returns true if a bitmap is showing.  False for mounts.</summary>
		public bool IsBitmapShowing(){
			if(GetSelectedType()!=EnumImageNodeType.Document){
				return false;
			}
			if(GetDocumentShowing(0)==null){
				return false;
			}
			if(GetBitmapShowing(0)==null){
				return false;
			}
			return true;
		}

		///<summary>Returns true if a valid document is showing.</summary>
		public bool IsDocumentShowing(){
			if(GetSelectedType()!=EnumImageNodeType.Document){
				return false;
			}
			if(GetDocumentShowing(0)==null){
				return false;
			}
			return true;
		}

		///<summary>Returns true if a valid mount is showing.</summary>
		public bool IsMountShowing(){
			if(GetSelectedType()!=EnumImageNodeType.Mount){
				return false;
			}
			if(_mountShowing==null){
				return false;
			}
			return true;
		}

		///<summary>Returns true if a valid mountitem is selected and there's a valid bitmap in that location.</summary>
		public bool IsMountItemSelected(){
			if(!IsMountShowing()){
				return false;
			}
			if(_idxSelectedInMount==-1){
				return false;
			}
			if(_documentArrayShowing[_idxSelectedInMount]==null){
				return false;
			}
			return true;
		}

		///<summary>This raises EventFillTree. It's a bit convoluted, but the FillTree event then bubbles up to ControlImages, where it calls FillImageSelector, the tree on the left.</summary>
		public void OnFillTree(bool keepSelection){
			EventFillTree?.Invoke(this,keepSelection);
		}

		public void Parent_KeyDown(Keys keys){
			//because FormImageFloat_KeyDown would not be reliable enough on its own. This form might not have focus.
			if(keys==Keys.ShiftKey){
				//FormImageFloat_KeyDown(this,new KeyEventArgs(keys));//this bubbled up, and then down, creating infinite loop. So, instead:
				Point pointInPanel=panelMain.PointToClient(Control.MousePosition);
				MouseEventArgs mouseEventArgs=new MouseEventArgs(MouseButtons.Left,1,pointInPanel.X,pointInPanel.Y,0);
				panelMain_MouseMove(this,mouseEventArgs);//to trigger the minus sign
			}
		}

		public void PdfPrintPreview(){
			//WebView2 has its own built-in pdf preview that is shown when clicking 'Print'.
			//It prints by itself and does not tell whether it did, so the audit trail says previewed.
			PrintLog.Write(PrintedItem.OfImage(PrintedKind.ImagePdf,GetDocumentShowing(0),isPreviewed:true));
		}

		///<summary>If a mount is showing, and if no item is selected, then this will select the first open item. If one is already selected, but it's occupied, this does not check that.  There is also no guarantee that one will be selected after this because all positions could be full.</summary>
		public void PreselectFirstItem(){
			if(!IsMountShowing()){
				return;
			}
			if(_idxSelectedInMount!=-1){//already selected
				return;
			}
			for(int i=0;i<_documentArrayShowing.Length;i++){
				if(_listMountItems[i].ItemOrder==0){
					//don't select text items
					continue;
				}
				if(_documentArrayShowing[i]==null){
					_idxSelectedInMount=i;//preselect the first item available
					break;
				}
			}
			panelMain.Invalidate();
			//still might not be one selected
		}

		public void printDocument_PrintPage(object sender,System.Drawing.Printing.PrintPageEventArgs e) {
			using IDisposable drawing=DrawForPaper();
			Graphics g=e.Graphics;
			g.InterpolationMode=InterpolationMode.HighQualityBicubic;
			g.CompositingQuality=CompositingQuality.HighQuality;
			g.SmoothingMode=SmoothingMode.HighQuality;
			g.PixelOffsetMode=PixelOffsetMode.HighQuality;
			using Font fontTitle=new Font(FontFamily.GenericSansSerif,12,FontStyle.Bold);
			using Font fontSubTitles=new Font(FontFamily.GenericSansSerif,10);
			int xTitle;
			int yTitle;
			string str;
			int widthStr;
			if(IsDocumentShowing()){
				Document document=GetDocumentShowing(0);
				xTitle=e.MarginBounds.X+e.MarginBounds.Width/2;
				yTitle=e.MarginBounds.Top;
				//Job 20502 added this info for all patient images
				//Job 35304 removed this info except for xrays because some people found it annoying
				//Job 50474 added this info back for toothchart.
				//Job 51614 removed this for Perio, Graphical Perio, and toothcharts.
				//Job 52144 PrintHeading was added via an enhancement so that user can control per image.
				if(document.PrintHeading) {
					str=PatientCur.GetNameLF();
					widthStr=(int)g.MeasureString(str,fontTitle).Width;
					g.DrawString(str,fontTitle,Brushes.Black,xTitle-widthStr/2,yTitle);
					yTitle+=fontTitle.Height+4;
					str="DOB: "+Patients.GetBirthdateForPrint(PatientCur);
					widthStr=(int)g.MeasureString(str,fontSubTitles).Width;
					g.DrawString(str,fontSubTitles,Brushes.Black,xTitle-widthStr/2,yTitle);
					yTitle+=fontSubTitles.Height;
					str=document.DateCreated.ToShortDateString();
					widthStr=(int)g.MeasureString(str,fontSubTitles).Width;
					g.DrawString(str,fontSubTitles,Brushes.Black,xTitle-widthStr/2,yTitle);
					yTitle+=fontSubTitles.Height;
					if(document.ProvNum!=0) {
						str=Providers.GetFormalName(document.ProvNum);
						widthStr=(int)g.MeasureString(str,fontSubTitles).Width;
						g.DrawString(str,fontSubTitles,Brushes.Black,xTitle-widthStr/2,yTitle);
						yTitle+=fontSubTitles.Height;
					}
					if(document.Description!="") {
						str=document.Description;
						widthStr=(int)g.MeasureString(str,fontSubTitles).Width;
						g.DrawString(str,fontSubTitles,Brushes.Black,xTitle-widthStr/2,yTitle);
						yTitle+=fontSubTitles.Height;
					}
					if(document.ToothNumbers!="") {
						str=Lan.g(this,"Tooth numbers: ") +document.ToothNumbers;
						widthStr=(int)g.MeasureString(str,fontSubTitles).Width;
						g.DrawString(str,fontSubTitles,Brushes.Black,xTitle-widthStr/2,yTitle);
						yTitle+=fontSubTitles.Height;
					}
				}
				yTitle+=20;
				Rectangle rectangleAvail=new Rectangle(e.MarginBounds.X,yTitle,e.MarginBounds.Width,e.MarginBounds.Height-yTitle);
				//translate to center of drawing area (and center of crop area)
				g.TranslateTransform(rectangleAvail.X+rectangleAvail.Width/2,rectangleAvail.Y+rectangleAvail.Height/2);				
				float scaleFactor;
				if(GetDocumentShowing(0).CropW==0){//no crop
					scaleFactor=ImageTools.CalcScaleFit(rectangleAvail.Size,GetBitmapShowing(0).Size,GetDocumentShowing(0).DegreesRotated);
				}
				else{
					scaleFactor=ImageTools.CalcScaleFit(rectangleAvail.Size,new Size(GetDocumentShowing(0).CropW,GetDocumentShowing(0).CropH),GetDocumentShowing(0).DegreesRotated);
				}
				g.ScaleTransform(scaleFactor,scaleFactor);
				//We are now at center of page and crop area, and working in image coords
				DrawDocument(g);
				e.HasMorePages=false;
				return;
			}
			if(!IsMountShowing()){
				e.HasMorePages=false;
				return;
			}
			//mount from here down-------------------------------------------------------------------------------
			if(_idxSelectedInMount>-1 && _documentArrayShowing[_idxSelectedInMount]!=null) {
				//Single mount item
				xTitle=e.MarginBounds.X+e.MarginBounds.Width/2;
				yTitle=e.MarginBounds.Top;
				if(_documentArrayShowing[_idxSelectedInMount].PrintHeading) {
					str=PatientCur.GetNameLF();
					widthStr=(int)g.MeasureString(str,fontTitle).Width;
					g.DrawString(str,fontTitle,Brushes.Black,xTitle-widthStr/2,yTitle);
					yTitle+=fontTitle.Height+4;
					str="DOB: "+Patients.GetBirthdateForPrint(PatientCur);
					widthStr=(int)g.MeasureString(str,fontSubTitles).Width;
					g.DrawString(str,fontSubTitles,Brushes.Black,xTitle-widthStr/2,yTitle);
					yTitle+=fontSubTitles.Height;
					str=_documentArrayShowing[_idxSelectedInMount].DateCreated.ToShortDateString();
					widthStr=(int)g.MeasureString(str,fontSubTitles).Width;
					g.DrawString(str,fontSubTitles,Brushes.Black,xTitle-widthStr/2,yTitle);
					yTitle+=fontSubTitles.Height;
					if(_documentArrayShowing[_idxSelectedInMount].ProvNum!=0){
						str=Providers.GetFormalName(_documentArrayShowing[_idxSelectedInMount].ProvNum);
						widthStr=(int)g.MeasureString(str,fontSubTitles).Width;
						g.DrawString(str,fontSubTitles,Brushes.Black,xTitle-widthStr/2,yTitle);
						yTitle+=fontSubTitles.Height;
					}
					if(_documentArrayShowing[_idxSelectedInMount].Description!=""){
						str=_documentArrayShowing[_idxSelectedInMount].Description;
						widthStr=(int)g.MeasureString(str,fontSubTitles).Width;
						g.DrawString(str,fontSubTitles,Brushes.Black,xTitle-widthStr/2,yTitle);
						yTitle+=fontSubTitles.Height;
					}
					if(_documentArrayShowing[_idxSelectedInMount].ToothNumbers!=""){
						str=Lan.g(this,"Tooth numbers: ") +_documentArrayShowing[_idxSelectedInMount].ToothNumbers;
						widthStr=(int)g.MeasureString(str,fontSubTitles).Width;
						g.DrawString(str,fontSubTitles,Brushes.Black,xTitle-widthStr/2,yTitle);
						yTitle+=fontSubTitles.Height;
					}
				}
				yTitle+=20;
				Rectangle rectangleAvail=new Rectangle(e.MarginBounds.X,yTitle,e.MarginBounds.Width,e.MarginBounds.Height-yTitle);
				//translate to center of drawing area (and center of mount item)
				g.TranslateTransform(rectangleAvail.X+rectangleAvail.Width/2,rectangleAvail.Y+rectangleAvail.Height/2);
				float scaleMount=ImageTools.CalcScaleFit(
					sizeCanvas: rectangleAvail.Size,
					sizeImage: new Size(_listMountItems[_idxSelectedInMount].Width,_listMountItems[_idxSelectedInMount].Height),
					degreesRotated: 0);//the mount item itself is not rotated
				g.ScaleTransform(scaleMount,scaleMount);
				//we are now at center of page/mount item and in mount scale 
				//Move from center of mount item to UL of mount item
				g.TranslateTransform(-_listMountItems[_idxSelectedInMount].Width/2,-_listMountItems[_idxSelectedInMount].Height/2);
				DrawMountOne(g,_idxSelectedInMount,translateToItemPos:false);
				g.SetClip(new Rectangle(0,0,_listMountItems[_idxSelectedInMount].Width,_listMountItems[_idxSelectedInMount].Height));
				//translate from UL of mount item to UL of mount
				g.TranslateTransform(-_listMountItems[_idxSelectedInMount].Xpos,-_listMountItems[_idxSelectedInMount].Ypos);
				DrawDrawings(0,g);
				e.HasMorePages=false;
				return;
			}
			//entire mount from here down----------------------------------------------------------------------------------------------------------------------------
			g.TranslateTransform(e.MarginBounds.X+e.MarginBounds.Width/2,e.MarginBounds.Y+e.MarginBounds.Height/2);//Center of page
			int heightTitle=55;
			bool isWide=false;
			if((double)_mountShowing.Width/(_mountShowing.Height+heightTitle) > (double)e.MarginBounds.Width/e.MarginBounds.Height){
				isWide=true;
			}
			float scale;
			if(isWide){//print landscape
				g.RotateTransform(90);
				scale=ImageTools.CalcScaleFit(new Size(e.MarginBounds.Height,e.MarginBounds.Width-heightTitle),new Size(_mountShowing.Width,_mountShowing.Height),0);
			}
			else{
				scale=ImageTools.CalcScaleFit(new Size(e.MarginBounds.Width,e.MarginBounds.Height-heightTitle),new Size(_mountShowing.Width,_mountShowing.Height),0);
			}
			//Title------------------------------------------
			//GraphicsState graphicsStateCenter=g.Save();//if we want to use translation instead of x y math.
			xTitle=0;//from center
			if(isWide){
				yTitle=(int)(-_mountShowing.Height*scale/2)-heightTitle;
			}
			else{
				yTitle=(int)(-_mountShowing.Height*scale/2)-heightTitle;//same for now, but might change
			}
			str=PatientCur.GetNameLF();
			widthStr=(int)g.MeasureString(str,fontTitle).Width;
			g.DrawString(str,fontTitle,Brushes.Black,xTitle-widthStr/2,yTitle);
			yTitle+=fontTitle.Height+4;
			str="DOB: "+Patients.GetBirthdateForPrint(PatientCur);
			widthStr=(int)g.MeasureString(str,fontSubTitles).Width;
			g.DrawString(str,fontSubTitles,Brushes.Black,xTitle-widthStr/2,yTitle);
			yTitle+=fontSubTitles.Height;
			str=_mountShowing.DateCreated.ToShortDateString();
			widthStr=(int)g.MeasureString(str,fontSubTitles).Width;
			g.DrawString(str,fontSubTitles,Brushes.Black,xTitle-widthStr/2,yTitle);
			yTitle+=fontSubTitles.Height;
			if(_mountShowing.ProvNum!=0){
				str=Providers.GetFormalName(_mountShowing.ProvNum);
				widthStr=(int)g.MeasureString(str,fontSubTitles).Width;
				g.DrawString(str,fontSubTitles,Brushes.Black,xTitle-widthStr/2,yTitle);
				yTitle+=fontSubTitles.Height;
			}
			if(_mountShowing.Description!=""){
				str=_mountShowing.Description;
				widthStr=(int)g.MeasureString(str,fontSubTitles).Width;
				g.DrawString(str,fontSubTitles,Brushes.Black,xTitle-widthStr/2,yTitle);
				yTitle+=fontSubTitles.Height;
			}
			//g.Restore(graphicsStateCenter);
			//Image-----------------------------------------
			g.TranslateTransform(0,heightTitle);
			g.ScaleTransform(scale,scale);
			DrawMount(g);
			e.HasMorePages=false;
		}

		/// <summary>Document must be an image. Draws the header followed by the image on xgraphics within the printable area specified. Used for PDFs. Logic is similar to the print document section of printDocument_PrintPage.</summary>
		public void DrawHeaderAndImageToPDF(Document document,Rectangle rectanglePrintArea,XGraphics xg,XFont xFontTitle,XFont xFontSubTitle) {
			int xTitle;
			int yTitle;
			string str;
			int widthStr;
			xTitle=rectanglePrintArea.X+rectanglePrintArea.Width/2;
			yTitle=rectanglePrintArea.Top;
			//Job 20502 added this info for all patient images
			//Job 35304 removed this info except for xrays because some people found it annoying
			//Job 50474 added this info back for toothchart.
			//Job 51614 removed this for Perio, Graphical Perio, and toothcharts.
			//Job 52144 PrintHeading was added via an enhancement so that user can control per image.
			if(document.PrintHeading) {
				str=PatientCur.GetNameLF();
				widthStr=(int)xg.MeasureString(str,xFontTitle).Width;
				XBrush xbrush=Brushes.Black;
				xg.DrawString(str,xFontTitle,xbrush,GraphicsHelper.PixelsToPoints(xTitle-widthStr/2),GraphicsHelper.PixelsToPoints(yTitle));
				yTitle+=xFontTitle.Height+4;
				str="DOB: "+Patients.GetBirthdateForPrint(PatientCur);
				widthStr=(int)xg.MeasureString(str,xFontTitle).Width;
				xg.DrawString(str,xFontTitle,xbrush,GraphicsHelper.PixelsToPoints(xTitle - widthStr / 2),GraphicsHelper.PixelsToPoints(yTitle));
				yTitle+=xFontTitle.Height;
				str=document.DateCreated.ToShortDateString();
				widthStr=(int)xg.MeasureString(str,xFontTitle).Width;
				xg.DrawString(str,xFontTitle,xbrush,GraphicsHelper.PixelsToPoints(xTitle - widthStr / 2),GraphicsHelper.PixelsToPoints(yTitle));
				yTitle+=xFontTitle.Height;
				if(document.ProvNum!=0) {
					str=Providers.GetFormalName(document.ProvNum);
					widthStr=(int)xg.MeasureString(str,xFontTitle).Width;
					xg.DrawString(str,xFontTitle,xbrush,GraphicsHelper.PixelsToPoints(xTitle-widthStr/2),GraphicsHelper.PixelsToPoints(yTitle));
					yTitle+=xFontTitle.Height;
				}
				if(document.Description!="") {
					str=document.Description;
					widthStr=(int)xg.MeasureString(str,xFontTitle).Width;
					xg.DrawString(str,xFontTitle,xbrush,GraphicsHelper.PixelsToPoints(xTitle-widthStr/2),GraphicsHelper.PixelsToPoints(yTitle));
					yTitle+=xFontTitle.Height;
				}
				if(document.ToothNumbers!="") {
					str=Lan.g(this,"Tooth numbers: ") +document.ToothNumbers;
					widthStr=(int)xg.MeasureString(str,xFontTitle).Width;
					xg.DrawString(str,xFontTitle,xbrush,GraphicsHelper.PixelsToPoints(xTitle - widthStr / 2),GraphicsHelper.PixelsToPoints(yTitle));
					yTitle+=xFontTitle.Height;
				}
			}
			yTitle+=(int)GraphicsHelper.PixelsToPoints(20);
			Rectangle rectangleAvail=new Rectangle(rectanglePrintArea.X,yTitle,rectanglePrintArea.Width,rectanglePrintArea.Height-yTitle);
			xg.TranslateTransform(GraphicsHelper.PixelsToPoints(rectangleAvail.X+rectangleAvail.Width/2),
				GraphicsHelper.PixelsToPoints(rectangleAvail.Y+rectangleAvail.Height/2));
			float scaleFactor;
			if(document.CropW==0) {//no crop
				scaleFactor=ImageTools.CalcScaleFit(rectangleAvail.Size,
					new Size(GetBitmapShowing(0).Width,GetBitmapShowing(0).Height),document.DegreesRotated);
			}
			else {
				scaleFactor=ImageTools.CalcScaleFit(rectangleAvail.Size,new Size(document.CropW,document.CropH),document.DegreesRotated);
			}
			xg.ScaleTransform(scaleFactor,scaleFactor);
			//We are now at center of page and crop area, and working in image coords
			DrawImageToPDF(document,xg);
		}

		/// <summary>Prints the file at the given filepath using WebView2. Async because we need to await for webview2 to initialize itself.</summary>
		public async void PrintPDF(string filePath) {
			if(filePath.IsNullOrEmpty() || !filePath.ToLower().EndsWith(".pdf")) {
				return;
			}
			//S0-F: printing has a browser of its own, kept in _odWebView2Print and closed with this control. It used to replace _odWebView2, the PDF
			//viewer this control shows, with a browser in no window that nothing ever closed: it ran until the program ended, and the viewer then
			//showed nothing.
			if(_odWebView2Print==null || _odWebView2Print.IsDisposed || _odWebView2Print.CoreWebView2==null) {
				_odWebView2Print?.Dispose();
				_odWebView2Print=new ODWebView2();
				ODWebView2 odWebView2Print=_odWebView2Print;
				//One message when the browser cannot start: Init's own for the WebView2 Runtime, this one for anything else.
				bool isInitialized=await WebView2L.TryInit(odWebView2Print,"Error printing PDFs.",() => {
					odWebView2Print.NavigationCompleted+=odWebView2_NavigationCompleted;
					return System.Threading.Tasks.Task.CompletedTask;
				});
				if(!isInitialized || odWebView2Print.IsDisposed) {
					return;
				}
			}
			IsPrinting=true;
			//Open the PDF in WebView2 so that we can print.
			_odWebView2Print.SetScriptEnabled(ImageHelper.IsPdfJavascriptAllowed());//JavaScript in PDFs only when the preference allows it, read for every PDF.
			_odWebView2Print.ODWebView2Navigate(filePath);
		}

		private async void odWebView2_NavigationCompleted(object sender,CoreWebView2NavigationCompletedEventArgs e) {
			//If we get here, the document has loaded in webview2 so print it.
			try {
				await odWebView2_Print();
			}
			catch {
				ShowError=true;
			}
		}

		/// <summary>Prints the top-level PDF in _odWebView2 using the default printer. https://learn.microsoft.com/en-us/microsoft-edge/webview2/how-to/print?tabs=dotnetcsharp</summary>
		private async Task<bool> odWebView2_Print() {
			//Create default print settings, from the control's own environment: a new environment without a user data folder would put its
			//profile next to the exe, in the installation folder, which users cannot write to.
			CoreWebView2PrintSettings printerSettings=_odWebView2Print.CoreWebView2.Environment.CreatePrintSettings();
			//Print the current document
			CoreWebView2PrintStatus printStatus=await _odWebView2Print.CoreWebView2.PrintAsync(printerSettings);
			if(printStatus==CoreWebView2PrintStatus.Succeeded) {
				_listPrintedItems.ForEach(PrintLog.Write);
			}
			_listPrintedItems.Clear();
			IsPrinting=false;
			try {
				File.Delete(_odWebView2Print.Source.AbsolutePath);//delete the temp file so printing doesn't cause their AtoZ folder to bloat.
			}
			catch(Exception ex) {
				ex.DoNothing();
			}
			return true;
		}

		/// <summary>Creates one PDF with pages for all the documents passed in. Saves the PDF as a temp file and returns that full path to that temp file. Accepted file types are PDF and images. Mounts are not supported at this time.</summary>
		public string CreatePDF(List<Document> listDocumentsCategory,Dictionary<long,ImageViewData> dictViews=null) {//dictViews: by DocNum, where images are read through the OpenPMS API
			_listPrintedItems.Clear();
			string filePath=GetPatFolderNow();
			//Create the pdf
			//Assume 8.5 x 11 sheet with Margins(25,40,800,1020). This mirrors default printing logic for single images.
			Rectangle rectangle=new Rectangle(25,40,800,1020);
			using PdfDocument pdfDocument=new PdfDocument();
			PdfDocument pdfDocumentPage=new PdfDocument();
			#region PDFs
			List<Document> listDocumentsPDF=listDocumentsCategory.FindAll(x => x.FileName.ToLower().EndsWith(".pdf"));
			for(int i=0;i<listDocumentsPDF.Count;i++) {
				if(IsReadThroughApi) {
					byte[] arrayBytes=ImageFiles.GetBytes(listDocumentsPDF[i]);
					if(arrayBytes.Length==0) {
						ShowError=true;
						continue;
					}
					pdfDocumentPage=PdfReader.Open(new MemoryStream(arrayBytes),PdfDocumentOpenMode.Import);//nothing to dispose
				}
				else {
					string pathPdf=StoredFiles.TryGetPath(filePath,listDocumentsPDF[i]);
					if(pathPdf==null) {
						ShowError=true;
						continue;
					}
					pdfDocumentPage=PdfReader.Open(pathPdf,PdfDocumentOpenMode.Import);
				}
				for(int j=0;j<pdfDocumentPage.PageCount;j++) {
					pdfDocument.AddPage(pdfDocumentPage.Pages[j]);
				}
				_listPrintedItems.Add(PrintedItem.OfImage(PrintedKind.ImagePdf,listDocumentsPDF[i]));
			}
			pdfDocumentPage.Dispose();
			#endregion
			#region Images
			XGraphics xg;
			using Font fontTitle=new Font(FontFamily.GenericSansSerif,12,FontStyle.Bold);
			using Font fontSubTitle=new Font(FontFamily.GenericSansSerif,10);
			XFont xFontTitle=new XFont(fontTitle.Name,fontTitle.Size,XFontStyleEx.Bold);
			XFont xFontSubTitle=new XFont(fontSubTitle.Name,fontSubTitle.Size);
			//Only image printing is supported at this time
			List<Document> listDocuments=listDocumentsCategory.FindAll(x => x.MountItemNum == 0 && ImageHelper.IsPicture(x.FileName));
			_mountShowing=null;//Tells the drawing logic explicitly that we're working with a document.
			for(int i=0;i<listDocuments.Count;i++) {
				xg=XGraphics.FromPdfPage(pdfDocument.AddPage());
				bool isDicom=ImageHelper.IsDicomPath(listDocuments[i].FileName);//through its window, with its filters, as on the screen
				_bitmapArrayShowing=new Bitmap[1];
				MemoryStream memoryStream=null;
				try {
					_bitmapArrayShowing[0]=isDicom ? ImageHelper.LoadBitmap(listDocuments[i],filePath,IsReadThroughApi ? dictViews[listDocuments[i].DocNum].GetAdjust(listDocuments[i].DocNum)?.ToSettings()
							: DocumentAdjusts.GetSettings(listDocuments[i]))
						: IsReadThroughApi ? ImageStore.OpenImage(listDocuments[i],"") : ImageHelper.GetBitmapPDF(StoredFiles.GetPath(filePath,listDocuments[i]),memoryStream);
				}
				catch {
					//File IO exception most likely, can't load bitmap
					ShowError=true;
					continue;
				}
				if(_bitmapArrayShowing[0]==null) {//a DICOM file that is missing or in a format this version does not open
					ShowError=true;
					continue;
				}
				_documentArrayShowing=new Document[1];
				_documentArrayShowing[0]=listDocuments[i];
				if(IsReadThroughApi) {
					_listImageDraws=CopyDrawings(dictViews[listDocuments[i].DocNum]);
					TakeAdjusts(dictViews[listDocuments[i].DocNum]);
				}
				else {
					_listImageDraws=ImageDraws.RefreshForDoc(listDocuments[i].DocNum);
				}
				_nodeTypeKeyCatSelected=new NodeTypeKeyCat();
				_nodeTypeKeyCatSelected.ImageNodeType=EnumImageNodeType.Document;
				if(!isDicom) {
					ImageHelper.ApplyColorSettings(_bitmapArrayShowing[0],listDocuments[i].WindowingMin,listDocuments[i].WindowingMax);
				}
				//IMG-P3, as the screen shows it. The PDF loader keeps the file's pixel format (an 8-bit greyscale JPEG), so a filtered 32-bit copy.
				Bitmap bitmapFiltered=isDicom ? null : ImageAdjust.ApplyToCopy(_bitmapArrayShowing[0],GetAdjustSettings(listDocuments[i]));
				if(bitmapFiltered!=null){
					_bitmapArrayShowing[0].Dispose();
					_bitmapArrayShowing[0]=bitmapFiltered;
				}
				_documentArrayShowing[0]=listDocuments[i];
				DrawHeaderAndImageToPDF(listDocuments[i],rectangle,xg,xFontTitle,xFontSubTitle);
				_listPrintedItems.Add(PrintedItem.OfImage(PrintedKind.Image,listDocuments[i]));
				if(memoryStream!=null) {
					memoryStream.Dispose();
					memoryStream=null;
				}
				ClearObjects();
				xg.Dispose();
			}
			#endregion
			string path=ODFileUtils.CreateRandomFile(IsReadThroughApi ? PrefC.GetTempFolderPath() : filePath,".pdf");
			try {
				pdfDocument.Save(path);
			}
			catch {
				ShowError=true;
			}
			return path;
		}

		///<summary>Must run ClearObjects before calling this.</summary>
		public void SelectTreeNode2(NodeTypeAndKey nodeTypeAndKey,string localPathImportedCloud="") {
			CancelLoadingPictures();
			_pointTranslation=new Point();
			panelMain.Visible=true;
			if(_odWebView2!=null) {
				_odWebView2.Visible=false;
			}
			if(_controlVideoPlayer!=null) {
				_controlVideoPlayer.Stop();//closes the file
				_controlVideoPlayer.Visible=false;
			}
			if(nodeTypeAndKey is null){
				return;
			}
			_nodeTypeKeyCatSelected=new NodeTypeKeyCat();
			_nodeTypeKeyCatSelected.ImageNodeType=nodeTypeAndKey.NodeType;
			_nodeTypeKeyCatSelected.PriKey=nodeTypeAndKey.PriKey;
			if(nodeTypeAndKey.NodeType==EnumImageNodeType.None){
				//
			}
			if(nodeTypeAndKey.NodeType==EnumImageNodeType.Category){
				_nodeTypeKeyCatSelected.DefNumCategory=nodeTypeAndKey.PriKey;
			}
			if(nodeTypeAndKey.NodeType==EnumImageNodeType.Document){
				Document document=GetDocumentShowing(0);
				if(document==null) {
					return;
				}
				if(!IsReadThroughApi) {
					_listImageDraws=ImageDraws.RefreshForDoc(document.DocNum);
				}
				else if(!TakeRowsOfView(EnumImageNodeType.Document)) {
					return;
				}
				_nodeTypeKeyCatSelected.DefNumCategory=document.DocCategory;
				_bitmapArrayShowing=new Bitmap[1]; 
				if(!IsCloud && (ImageHelper.HasImageExtension(document.FileName) || ImageHelper.IsDicomPath(document.FileName))) {
					EventSetCropPanEditAdj?.Invoke(this,EnumCropPanAdj.Pan);//now, not when the picture is there: the user may have chosen another mode by then
					LoadDocumentInBackground(document,nodeTypeAndKey);
					panelMain.Invalidate();
					return;
				}
				if(IsCloud) {
					ProgressWin progressOD=new ProgressWin();
					progressOD.ActionMain=() =>	LoadBitmap(0,EnumLoadBitmapType.IdxAndRaw);
					progressOD.StartingMessage=Lan.g("ContrImages","Downloading...");
					progressOD.ShowDialog();
					if(progressOD.IsCancelled){
						return;
					}
				}
				else{
					LoadBitmap(0,EnumLoadBitmapType.IdxAndRaw);
				}
				ShowLoadedDocument(document,nodeTypeAndKey,localPathImportedCloud);
				EventSetCropPanEditAdj?.Invoke(this,EnumCropPanAdj.Pan);
			}
			if(nodeTypeAndKey.NodeType==EnumImageNodeType.Mount){
				bool isThere=true;
				if(IsReadThroughApi){
					isThere=TakeRowsOfView(EnumImageNodeType.Mount);
				}
				else{
					_mountShowing=Mounts.GetByNum(nodeTypeAndKey.PriKey);
					isThere=_mountShowing.MountNum!=0;
				}
				if(!isThere){//gone: nothing shows, and it is no longer what is selected. ControlImages.SetDocumentOrMount says so.
					_mountShowing=null;
					_nodeTypeKeyCatSelected=null;
					panelMain.Invalidate();
					return;
				}
				_nodeTypeKeyCatSelected.DefNumCategory=_mountShowing.DocCategory;
				if(!IsReadThroughApi){
					_listImageDraws=ImageDraws.RefreshForMount(_mountShowing.MountNum);
					_listMountItems=MountItems.GetItemsForMount(_mountShowing.MountNum);
					_documentArrayShowing=Documents.GetDocumentsForMountItems(_listMountItems);
				}
				_idxSelectedInMount=-1;//No selection to start.
				//_arrayBitmapsRaw=ImageStore.OpenImages(_arrayDocumentsShowing,_patFolder,localPathImportedCloud);
				_bitmapArrayShowing=new Bitmap[_documentArrayShowing.Length]; 
				if(!IsCloud){
					EventSetCropPanEditAdj?.Invoke(this,EnumCropPanAdj.Pan);
					SetZoomSliderToFit();//the mount's size is known
					LoadMountInBackground();
					panelMain.Invalidate();
					return;
				}
				List<int> listMissingMountNums=new List<int>();//List to count missing images not found in the A-Z folder
				Dictionary<int,string> dictDicomNotShown=new Dictionary<int,string>();//why a DICOM item that was found is not shown
				Cursor=Cursors.WaitCursor;
				for(int i=0;i<_documentArrayShowing.Length;i++){
					if(_documentArrayShowing[i]==null){
						_bitmapArrayShowing[i]=null;
						continue;
					}
					//this will flicker since it will be a series of progress bars.  Improve later if needed.
					ProgressWin progressWin=new ProgressWin();
					progressWin.ActionMain=() =>	LoadBitmap(i,EnumLoadBitmapType.OnlyIdx);
					progressWin.StartingMessage=Lan.g("ContrImages","Downloading...");
					progressWin.ShowDialog();
					if(progressWin.IsCancelled){
						Cursor=Cursors.Default;
						return;//not sure if we need to do any cleanup
					}
					if(_bitmapArrayShowing[i]==null) {
						listMissingMountNums.Add(i);
						if(_dicomNotShownMessage!="") {
							dictDicomNotShown[i]=_dicomNotShownMessage;
						}
					}
					else{
						ImageHelper.ConvertCropIfNeeded(_documentArrayShowing[i],_bitmapArrayShowing[i]);
					}
				}
				ShowMissingInMount(listMissingMountNums,dictDicomNotShown);
				EnableToolBarButtons();
				CreateMountThumbnail();
				EventSetCropPanEditAdj?.Invoke(this,EnumCropPanAdj.Pan);
				Cursor=Cursors.Default;
			}
			SetZoomSliderToFit();
			panelMain.Invalidate();
		}

		///<summary>SPEED step 3: a single picture, read in the background. The window shows it, or says why not, when it is there.</summary>
		private void LoadDocumentInBackground(Document document,NodeTypeAndKey nodeTypeAndKey){
			Document documentRead=document.Copy();
			string patFolder=PatFolder;
			ImageAdjustSettings imageAdjustSettings=GetAdjustSettings(document);
			PictureRead pictureRead=null;
			string messageNotRead="";
			_pictureLoader.Start(new List<Func<CancellationToken,PictureRead>> { x => ReadPicture(documentRead,patFolder,imageAdjustSettings,isMount:false,EnumLoadBitmapType.IdxAndRaw) },
				(idx,picture,ex) => {
					pictureRead=picture;
					messageNotRead=GetMessageNotRead(ex,document);
				},
				() => {
					document=GetDocumentShowing(0);//its data may have been changed meanwhile
					if(document==null){
						pictureRead?.Dispose();
						return;
					}
					_dicomNotShownMessage="";
					if(pictureRead!=null){
						_dicomNotShownMessage=pictureRead.DicomNotShownMessage;
						SetBitmapShowing(0,pictureRead.BitmapShowing);
						_bitmapRaw=pictureRead.BitmapRaw;
						_bitmapDicomRaw=pictureRead.BitmapDicomRaw;
					}
					ShowLoadedDocument(document,nodeTypeAndKey,"",messageNotRead);
					if(IsDisposed || GetDocumentShowing(0)?.DocNum!=document.DocNum){//a message was shown, and meanwhile something else was chosen
						return;
					}
					SetZoomSliderToFit();
					panelMain.Invalidate();
					OnPicturesLoaded();
				});
			EnableToolBarButtons();
		}

		///<summary>SPEED step 3: the pictures of the mount showing, several at once. Each appears in the place that holds its document by then, unless that place has a picture already: an X-ray
		///taken meanwhile is newer.</summary>
		private void LoadMountInBackground(HashSet<long> hashSetDocNums=null){//hashSetDocNums: only these, where the others are there already
			Mount mount=_mountShowing;
			string patFolder=PatFolder;
			List<long> listDocNums=new List<long>();
			List<Func<CancellationToken,PictureRead>> listLoads=new List<Func<CancellationToken,PictureRead>>();
			foreach(Document document in _documentArrayShowing.Where(x => x!=null && (hashSetDocNums==null || hashSetDocNums.Contains(x.DocNum)))){
				Document documentRead=document.Copy();
				ImageAdjustSettings imageAdjustSettings=GetAdjustSettings(document);//all of the mount's with the first
				listDocNums.Add(document.DocNum);
				listLoads.Add(x => ReadPicture(documentRead,patFolder,imageAdjustSettings,isMount:true,EnumLoadBitmapType.OnlyIdx));
			}
			_hashSetDocNumsComing.UnionWith(listDocNums);
			List<int> listIdxsMissing=new List<int>();
			Dictionary<int,string> dictReasons=new Dictionary<int,string>();
			_pictureLoader.Start(listLoads,(i,picture,ex) => {
				_hashSetDocNumsComing.Remove(listDocNums[i]);
				int idx=Array.FindIndex(_documentArrayShowing,x => x!=null && x.DocNum==listDocNums[i]);
				if(idx==-1 || _bitmapArrayShowing[idx]!=null){
					picture?.Dispose();
					return;
				}
				if(picture?.BitmapShowing==null){
					string reason=picture==null ? GetMessageNotRead(ex,_documentArrayShowing[idx]) : picture.DicomNotShownMessage;
					picture?.Dispose();
					listIdxsMissing.Add(idx);
					if(reason!=""){
						dictReasons[idx]=reason;
					}
					panelMain.Invalidate();//its position number
					return;
				}
				_bitmapArrayShowing[idx]=picture.BitmapShowing;
				ImageHelper.ConvertCropIfNeeded(_documentArrayShowing[idx],_bitmapArrayShowing[idx]);
				if(idx==_idxSelectedInMount){//selected before its picture was there
					LoadBitmap(idx,EnumLoadBitmapType.OnlyRaw);
				}
				panelMain.Invalidate();
			},() => {
				int idxSelected=_idxSelectedInMount;
				_idxSelectedInMount=-1;//no yellow outline in the thumbnail
				CreateMountThumbnail();
				_idxSelectedInMount=idxSelected;
				panelMain.Invalidate();
				OnPicturesLoaded();
				if(!IsDisposed && _mountShowing==mount){
					listIdxsMissing.Sort();
					ShowMissingInMount(listIdxsMissing,dictReasons);//last: while the message shows, the mount is complete
				}
			});
			EnableToolBarButtons();
		}

		private void OnPicturesLoaded(){
			EventPicturesLoaded?.Invoke(this,EventArgs.Empty);
			List<Action> listActions=_listActionsWhenLoaded.ToList();
			_listActionsWhenLoaded.Clear();
			listActions.ForEach(x => x());
		}

		///<summary>Why a picture could not be read, for the user: an image kept in the database says it itself (cut, for example). Otherwise "", as for a file that is missing or broken.</summary>
		private static string GetMessageNotRead(Exception ex,Document document){
			if(ex==null){
				return "";
			}
			if(ex is ImageInDatabaseException){
				return ex.Message;
			}
			if(GetMessageNotNow(ex)!=""){//READS-IMAGES
				return GetMessageNotNow(ex);
			}
			Logger.LogToPath("The picture of document "+document.DocNum+" could not be read: "+ex.GetType().Name,LogPath.Threads,LogPhase.Unspecified);
			return "";
		}

		///<summary>After the picture of a single document was loaded, or could not be, or there is none (a PDF, a video).</summary>
		private void ShowLoadedDocument(Document document,NodeTypeAndKey nodeTypeAndKey,string localPathImportedCloud,string messageNotRead=""){
			//_bitmapRaw will always be null for PDFs
			//Diverges slightly from the normal use of this event, in that it is fired from SelectTreeNode() rather than ModuleSelected.  Appropriate
			//here because this is the only data in ContrImages that might affect the PatientDashboard, and there is no "LoadData" in this Module.
			ODEvent.Fire(ODEventType.ModuleSelected
				,new PatientDashboardDataEventArgs() {
					Pat=PatientCur,
					ListDocuments=_documentArrayShowing.ToList(),
					BitmapImagesModule=_bitmapRaw
				}
			);
			DownloadDocumentNoteFile(nodeTypeAndKey);
			if(_bitmapRaw==null && _bitmapDicomRaw==null) {
				panelMain.Visible=false;
				if(ImageHelper.HasImageExtension(document.FileName) || ImageHelper.IsDicomPath(document.FileName)) {
					string srcFileName=IsReadThroughApi ? document.FileName : StoredFiles.TryGetPath(PatFolder,document);
					if(messageNotRead!="") {
						MessageBox.Show(messageNotRead);
					}
					else if(_dicomNotShownMessage!="") {
						MessageBox.Show(_dicomNotShownMessage+"\r\n"+document.FileName);
					}
					else if(srcFileName==null && PatFolder!="") {
						MessageBox.Show(StoredFiles.TextNotUsed);
					}
					else if(IsFileThere(document)) {
						MessageBox.Show(Lan.g(this,"File found but cannot be opened, probably because it's too big:")+srcFileName);
					}
					else {
						MessageBox.Show(Lan.g(this,"File not found")+": " + srcFileName);
					}
				}
				else if(Path.GetExtension(document.FileName).ToLower()==".pdf") {
					if(PrefC.GetBool(PrefName.PdfLaunchWindow)) {
						//opened by a double click
					}
					else if(IsReadThroughApi) {
						LoadPdfRouted(document);
					}
					else {
						LoadPdf(PatFolder,document.FileName,localPathImportedCloud,"Downloading Document...");
					}
				}
				else if(VideoMedia.IsVideoPath(document.FileName)) {
					ShowVideo(document,localPathImportedCloud);//IMG-P4d: played here, not in an outside player
				}
			}
			ImageHelper.ConvertCropIfNeeded(document,_bitmapRaw);
			SetWindowingSlider();
			EnableToolBarButtons();
			CreateDocumentThumbnail();//The thumbnail created here will remain even after an import is cancelled
		}

		///<summary>Whether the file of a picture that was not shown was found.</summary>
		private bool IsFileThere(Document document){
			if(document==null){
				return false;
			}
			return IsReadThroughApi ? ImageFiles.IsRead(document) : File.Exists(StoredFiles.TryGetPath(PatFolder,document));
		}

		///<summary>Names the pictures of the mount that could not be loaded, by position; dictReasons says why, where that is known.</summary>
		private void ShowMissingInMount(List<int> listIdxsMissing,Dictionary<int,string> dictReasons){
			if(listIdxsMissing.Count==0){
				return;
			}
			string errorMessage=Lan.g(this,"Files not found for mount:")+"\r\n";
			for(int m=0;m<listIdxsMissing.Count;m++) {
				errorMessage+=Lan.g(this,"Mount position ")+(listIdxsMissing[m]+1)+": "+_documentArrayShowing[listIdxsMissing[m]]?.FileName;
				if(dictReasons.TryGetValue(listIdxsMissing[m],out string reason)) {
					errorMessage+=" ("+reason+")";
				}
				else if(IsFileThere(_documentArrayShowing[listIdxsMissing[m]])) {
					errorMessage+=" ("+Lan.g(this,"the file is there, but it cannot be opened")+")";
				}
				if(m!=listIdxsMissing.Count-1) {
					errorMessage+="\r\n";
				}
			}
			MsgBox.Show(errorMessage);
		}

		///<summary>One of these 3 states is active at any time.  This allows the value to flow down into this window.  To send cropPanAdj up to parent, use the event.</summary>
		public void SetCropPanAdj(EnumCropPanAdj cropPanAdj){
			_cropPanAdj=cropPanAdj;
			switch(_cropPanAdj){
				case EnumCropPanAdj.Crop:
					panelMain.Cursor=Cursors.Arrow;
					break;
				case EnumCropPanAdj.Pan:
					panelMain.Cursor=_cursorPan;
					break;
				case EnumCropPanAdj.Adj:
					panelMain.Cursor=Cursors.SizeAll;
					break;
			}
			panelMain.Invalidate();
		}

		///<summary>Specify 0 when a single document is selected, or specify the idx within a mount.  Sets the value of the element in _arrayDocumentsShowing.</summary>
		public void SetDocumentShowing(int idx,Document document){
			if(IsMountShowing()){
				//should be correct length
			}
			else{
				//this covers documents as well as nothing showing
				if(_documentArrayShowing==null || _documentArrayShowing.Length!=1){
					_documentArrayShowing=new Document[1];
				}
			}
			if(_documentArrayShowing.Length>0 && idx<_documentArrayShowing.Length) {
				_documentArrayShowing[idx]=document;
			}
		}

		///<summary>One of these 6 modes is active at any time.  This allows the value to flow down into this window.  Also see EventSetDrawMode, which bubbles requests up to the parent.</summary>
		public void SetDrawMode(EnumDrawMode drawMode){
			_drawMode=drawMode;
			switch(_drawMode){
				case EnumDrawMode.None:
					_idxTextMouseDown=-1;
					panelMain.Cursor=_cursorPan;
					break;
				case EnumDrawMode.Text:
					panelMain.Cursor=Cursors.IBeam;
					break;
				case EnumDrawMode.Line:
					panelMain.Cursor=_cursorCrosshair;
					break;
				case EnumDrawMode.LineEditPoints:
					panelMain.Cursor=_cursorLinePoint;
					break;
				case EnumDrawMode.LineMeasure:
					panelMain.Cursor=_cursorMeasure;
					ToolBarMeasure_Click();
					break;
				case EnumDrawMode.LineSetScale:
					panelMain.Cursor=_cursorScale;
					ToolBarSetScale_Click();
					break;
				case EnumDrawMode.Pen:
				case EnumDrawMode.Polygon://for now, just use the pen
					using(MemoryStream memoryStream=new MemoryStream(Properties.Resources.Pen)){
						panelMain.Cursor=new Cursor(memoryStream);
					}
					break;
				case EnumDrawMode.Eraser:
					using(MemoryStream memoryStream=new MemoryStream(Properties.Resources.EraseCircle)){
						panelMain.Cursor=new Cursor(memoryStream);
					}
					break;
				case EnumDrawMode.ChangeColor:
					using(MemoryStream memoryStream=new MemoryStream(Properties.Resources.ColorChanger)){
						panelMain.Cursor=new Cursor(memoryStream);
					}
					break;
			}
			panelMain.Invalidate();
		}

		public void SetIdxSelectedInMount(int idx){
			if(_documentArrayShowing is null){
				return;
			}
			SetShowingOriginal(false);//IMG-P3c
			if(idx > _documentArrayShowing.Length-1){
				return;
			}
			_idxSelectedInMount=idx;
			panelMain.Invalidate();
		}

		#region Methods - Public - Drop into a mount (IMG-VIEW2)
		///<summary>The index of the mount's slot (not its text items or unmounted area) under a point on the screen, or -1: no mount, or not over a
		///slot of it.</summary>
		public int HitTestSlotAtScreen(Point pointScreen){
			if(!IsMountShowing() || IsDisposed){
				return -1;
			}
			Point pointClient=panelMain.PointToClient(pointScreen);
			if(!panelMain.ClientRectangle.Contains(pointClient)){
				return -1;
			}
			int idx=HitTestInMount(pointClient.X,pointClient.Y);
			if(idx<0 || _listMountItems[idx].ItemOrder<1){
				return -1;
			}
			return idx;
		}

		///<summary>The mount item at idx of the mount showing, or null.</summary>
		public MountItem GetMountItemShowing(int idx){
			if(!IsMountShowing() || _listMountItems==null || idx<0 || idx>_listMountItems.Count-1){
				return null;
			}
			return _listMountItems[idx];
		}

		///<summary>The index of a mount item in the mount showing, or -1.</summary>
		public int GetIdxOfMountItem(long mountItemNum){
			if(!IsMountShowing() || _listMountItems==null){
				return -1;
			}
			return _listMountItems.FindIndex(x => x.MountItemNum==mountItemNum);
		}

		///<summary>Outlines the slot at idx while an image is dragged over it (-1: none).</summary>
		public void SetDropHighlight(int idx){
			if(idx==_idxDropHighlight){
				return;
			}
			_idxDropHighlight=idx;
			panelMain.Invalidate();
		}
		#endregion Methods - Public - Drop into a mount (IMG-VIEW2)

		#region Methods - Public - Image viewer window
		///<summary>The image viewer window's background: the mount's background colour, or white behind a single image, as this display paints them.</summary>
		public Color GetViewerBackColor(){
			if(IsMountShowing()){
				return _mountShowing.ColorBack;
			}
			return Color.White;
		}

		///<summary>The image at idx as this display shows it, at the image's full resolution: rotated, flipped and cropped, with its brightness/contrast and the drawings shown on it. Null when it is not loaded. The caller disposes it.</summary>
		public Bitmap GetViewerBitmap(int idx){
			using IDisposable drawing=DrawForScreen();//PII-MASK
			if(_documentArrayShowing==null || _bitmapArrayShowing==null || idx<0 || idx>_documentArrayShowing.Length-1 || idx>_bitmapArrayShowing.Length-1){
				return null;
			}
			Document document=_documentArrayShowing[idx];
			Bitmap bitmapShowing=_bitmapArrayShowing[idx];
			if(document==null || bitmapShowing==null){
				return null;
			}
			Size size;
			if(document.CropW>0 && document.CropH>0){
				size=new Size(document.CropW,document.CropH);
			}
			else{
				size=ImageHelper.CalcSizeFit(bitmapShowing.Width,bitmapShowing.Height,document.DegreesRotated);
			}
			if(size.Width<1 || size.Height<1){
				return null;
			}
			Bitmap bitmap;
			try{
				bitmap=new Bitmap(size.Width,size.Height);
			}
			catch(ArgumentException){
				return null;//too large for GDI+ (as LoadBitmap allows for); the viewer says the image is not loaded
			}
			using Graphics g=Graphics.FromImage(bitmap);
			g.InterpolationMode=InterpolationMode.HighQualityBicubic;
			//to the centre of the crop area, in image coordinates, as Copy does
			g.TranslateTransform(size.Width/2f,size.Height/2f);
			if(!IsMountShowing()){
				DrawDocument(g);//including drawings
				return bitmap;
			}
			ImageHelper.DrawDocument(g,document,bitmapShowing,new List<ImageDraw>());
			//The mount's drawings are in mount coordinates. Map the mount item onto this bitmap, the way DrawMountOne maps the image onto the item, and draw them on top.
			MountItem mountItem=_listMountItems[idx];
			float scale;
			if(document.CropW>0 && document.CropH>0){
				scale=(float)mountItem.Width/document.CropW;
			}
			else{
				scale=ImageTools.CalcScaleFit(new Size(mountItem.Width,mountItem.Height),bitmapShowing.Size,document.DegreesRotated);
			}
			if(scale<=0){
				return bitmap;
			}
			g.ResetTransform();
			g.ResetClip();
			g.TranslateTransform(size.Width/2f,size.Height/2f);
			g.ScaleTransform(1/scale,1/scale);
			g.TranslateTransform(-(mountItem.Xpos+mountItem.Width/2f),-(mountItem.Ypos+mountItem.Height/2f));
			DrawDrawings(0,g);
			return bitmap;
		}

		///<summary>The indexes the image viewer window can show, in viewing order: the mount's filled image slots by item order, or 0 for a single image. Empty when nothing can be shown.</summary>
		public List<int> GetViewerIndexes(){
			List<int> listIdxs=new List<int>();
			if(IsMountShowing()){
				if(_listMountItems==null || _documentArrayShowing==null || _bitmapArrayShowing==null){
					return listIdxs;
				}
				for(int i=0;i<_listMountItems.Count && i<_documentArrayShowing.Length && i<_bitmapArrayShowing.Length;i++){
					//Text items have ItemOrder 0 and the unmounted images -1: neither is a slot of the mount.
					if(_listMountItems[i].ItemOrder<1 || _documentArrayShowing[i]==null || _bitmapArrayShowing[i]==null){//and empty slots
						continue;
					}
					listIdxs.Add(i);
				}
				return listIdxs.OrderBy(x => _listMountItems[x].ItemOrder).ToList();
			}
			if(IsBitmapShowing()){
				listIdxs.Add(0);
			}
			return listIdxs;
		}

		///<summary>The image viewer window's line under its title for the image at idx: when it was taken (mount items) and its teeth. Can be empty.</summary>
		public string GetViewerText(int idx){
			Document document=GetDocumentShowing(idx);
			if(document==null){
				return "";
			}
			List<string> listParts=new List<string>();
			if(IsMountShowing()){
				listParts.Add(Lan.g(this,"Taken")+" "+document.DateCreated.ToShortDateString());
			}
			if(document.ToothNumbers!=""){
				string label=document.ToothNumbers.Contains(",") ? Lan.g(this,"Teeth") : Lan.g(this,"Tooth");
				listParts.Add(label+": "+Tooth.DisplayRange(document.ToothNumbers));
			}
			return string.Join(", ",listParts);
		}

		///<summary>The image viewer window's title: the patient, then the mount's or the image's date and description, as the module's title shows them.</summary>
		public string GetViewerTitle(){
			string text=PatientCur==null ? "" : PatientCur.GetNameFL();
			if(IsMountShowing()){
				return text+" - "+_mountShowing.DateCreated.ToShortDateString()+": "+_mountShowing.Description;
			}
			Document document=GetDocumentShowing(0);
			if(document!=null){
				return text+" - "+document.DateCreated.ToShortDateString()+": "+document.Description;
			}
			return text;
		}

		///<summary>When the image viewer window closes, the mount selects the image it showed last, as a click on that image would.</summary>
		public void SelectFromViewer(int idx){
			if(!IsMountShowing() || _documentArrayShowing==null || idx<0 || idx>_documentArrayShowing.Length-1){
				return;
			}
			SetShowingOriginal(false);//IMG-P3c: the image leaving the selection gets its window and filters back
			if(_idxSelectedInMount!=idx){
				_idxSelectedInMount=idx;
				LoadBitmap(idx,EnumLoadBitmapType.OnlyRaw);
			}
			EnableToolBarButtons();
			SetWindowingSlider();
			panelMain.Invalidate();
		}
		#endregion Methods - Public - Image viewer window

		#region Methods - Public - Adjust filters
		///<summary>The saved adjust filters (IMG-P3) of document, or null when it has none. Read from the database once per document showing.</summary>
		public ImageAdjustSettings GetAdjustSettings(Document document){
			if(document==null || document.DocNum==0){
				return null;
			}
			if(!_dictAdjustSettings.TryGetValue(document.DocNum,out ImageAdjustSettings imageAdjustSettings)){
				if(IsReadThroughApi){//READS-IMAGES: with the answer; one that was taken here since is without any
					_dictAdjustSettings[document.DocNum]=_imageViewDataShown?.GetAdjust(document.DocNum)?.ToSettings();
				}
				else if(IsMountShowing() && _documentArrayShowing!=null){
					//a mount's documents in one query
					List<long> listDocNums=_documentArrayShowing.Where(x => x!=null && x.DocNum>0 && !_dictAdjustSettings.ContainsKey(x.DocNum))
						.Select(x => x.DocNum).Distinct().ToList();
					if(!listDocNums.Contains(document.DocNum)){
						listDocNums.Add(document.DocNum);
					}
					List<DocumentAdjust> listDocumentAdjusts=DocumentAdjusts.GetForDocs(listDocNums);
					foreach(long docNum in listDocNums){
						_dictAdjustSettings[docNum]=listDocumentAdjusts.FirstOrDefault(x => x.DocNum==docNum)?.ToSettings();
					}
				}
				else{
					_dictAdjustSettings[document.DocNum]=DocumentAdjusts.GetForDoc(document.DocNum)?.ToSettings();
				}
				imageAdjustSettings=_dictAdjustSettings[document.DocNum];
			}
			return imageAdjustSettings;
		}

		///<summary>True when document has no adjust filter, so the picture showing is only its brightness/contrast.</summary>
		public bool IsAdjustNeutral(Document document){
			ImageAdjustSettings imageAdjustSettings=GetAdjustSettings(document);
			return imageAdjustSettings==null || imageAdjustSettings.IsNeutral();
		}

		///<summary>Applies the saved adjust filters of the document at idx to its picture showing, after brightness/contrast.</summary>
		private void ApplyAdjust(int idx){
			if(_documentArrayShowing==null || _bitmapArrayShowing==null || idx<0 || idx>_documentArrayShowing.Length-1 || idx>_bitmapArrayShowing.Length-1){
				return;
			}
			if(_documentArrayShowing[idx]?.FileName!=null && ImageHelper.IsDicomPath(_documentArrayShowing[idx].FileName)){
				return;//IMG-P3c-2: a DICOM image is filtered with its window (ImageAdjust.WindowDicom), not after it
			}
			ImageAdjust.Apply(_bitmapArrayShowing[idx],GetAdjustSettings(_documentArrayShowing[idx]));
		}
		///<summary>The selected image: a selected mount item, or 0 for a single image; -1 for none (the Teeth button and the Enhance window).</summary>
		///<summary>Asks for the Enhance window on the image at idx (the image viewer window's A key).</summary>
		public void RequestEnhance(int idx){
			EventEnhanceRequested?.Invoke(this,idx);
		}

		public int GetSelectedImageIdx(){
			return GetTeethIdx();
		}

		///<summary>True when the user may change the image at idx: Image Edit, and Signed Image Edit for a signed image, as the module's other edits.</summary>
		public bool CanEditImage(int idx,bool suppressMessage){
			Document document=GetDocumentShowing(idx);
			if(document==null){
				return false;
			}
			return ImageSignaturePermissions.IsAuthorizedToEdit(document,suppressMessage);
		}

		///<summary>Owner, 2026-12-22: true when the user may draw on what is showing, that is add, change or delete a drawing: Image Edit, and Signed Image Edit for a signed image or a mount that holds one, as the module's other edits.</summary>
		public bool IsAuthorizedToDraw(bool suppressMessage=false){
			if(IsMountShowing()){
				return ImageSignaturePermissions.IsAuthorizedToEditMount(_mountShowing,_documentArrayShowing,suppressMessage);
			}
			return CanEditImage(0,suppressMessage);
		}

		///<summary>BUGS-IMAGES 9: the module's brightness and contrast slider was let go: the window is saved as the Enhance window saves it. Without the permission the message says so and the image shows its saved window again.</summary>
		public void SaveWindowFromSlider(){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			int idx=GetSelectedImageIdx();
			Document document=GetDocumentShowing(idx);
			if(document==null){
				return;
			}
			bool isSaved=CanEditImage(idx,suppressMessage:false) && TrySaveAdjust(() => ImageEnhance.SaveWindow(document,PatFolder,IsReadThroughApi ? _imageViewDataShown?.GetDocument(document.DocNum) : null),out _);
			if(!isSaved){
				Document documentSaved=IsReadThroughApi ? _imageViewDataShown?.GetDocument(document.DocNum) : Documents.GetByNum(document.DocNum,doReturnNullIfNotFound:true);
				if(documentSaved!=null){
					document.WindowingMin=documentSaved.WindowingMin;
					document.WindowingMax=documentSaved.WindowingMax;
				}
				SetWindowingSlider();
			}
			InvalidateSettingsColor();
			if(isSaved && !IsMountShowing()){
				ThumbnailRefresh();//We will not update the mount thumbnail for such a minor change
			}
		}

		///<summary>Shows the selected image at idx with this window and these filters, without saving (the Enhance window's preview). doFilter false
		///shows brightness/contrast only.</summary>
		public void PreviewAdjust(int idx,int windowingMin,int windowingMax,ImageAdjustSettings imageAdjustSettings,bool doFilter){
			Document document=GetDocumentShowing(idx);
			if(document==null || idx!=GetSelectedImageIdx()){
				return;
			}
			document.WindowingMin=windowingMin;
			document.WindowingMax=windowingMax;
			_dictAdjustSettings[document.DocNum]=imageAdjustSettings?.Copy();
			InvalidateSettingsColor(doFilter);
			SetWindowingSlider();
		}

		///<summary>Saves document as the Enhance window set it (ImageEnhance.Save, which checks the permission again), then shows it: the cache of
		///its filters, the single image's thumbnail (a mount's is left, as the windowing slider leaves it), the module's slider, the image viewer
		///window. By document, not by index, so a change waiting while the selection moved still goes to its own image. False when nothing was
		///saved (no permission). isFailed: with the OpenPMS API, that it could not be saved now, and the user was told; the change can be saved later.</summary>
		public bool SaveAdjust(Document document,Document documentOld,ImageAdjustSettings settingsOld,ImageAdjustSettings settingsNew,out bool isFailed){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			isFailed=false;
			if(_isShowingOriginal){
				InvalidateSettingsColor();//IMG-P3c: the thumbnail is made from the picture showing, never the original
			}
			if(!TrySaveAdjust(() => ImageEnhance.Save(document,documentOld,settingsOld,settingsNew,PatientCur.PatNum,PatFolder),out isFailed)){
				return false;
			}
			_dictAdjustSettings[document.DocNum]=settingsNew?.Copy();
			if(!IsMountShowing()){
				ThumbnailRefresh();
			}
			SetWindowingSlider();
			panelMain.Invalidate();
			EventAdjustSaved?.Invoke(this,EventArgs.Empty);
			return true;
		}

		///<summary>The histogram of the picture showing at idx (after brightness/contrast and filters), 256 bins of the grey value, from a copy at
		///half the size; null when there is none.</summary>
		public int[] GetHistogram(int idx){
			if(_bitmapArrayShowing==null || idx<0 || idx>_bitmapArrayShowing.Length-1 || _bitmapArrayShowing[idx]==null){
				return null;
			}
			Bitmap bitmap=_bitmapArrayShowing[idx];
			int[] arrayHistogram=new int[256];
			using(Bitmap bitmapSmall=new Bitmap(bitmap,Math.Max(1,bitmap.Width/2),Math.Max(1,bitmap.Height/2))){
				System.Drawing.Imaging.BitmapData bitmapData=bitmapSmall.LockBits(new Rectangle(0,0,bitmapSmall.Width,bitmapSmall.Height),
					System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
				try{
					int stride=Math.Abs(bitmapData.Stride);
					byte[] arrayBytes=new byte[stride*bitmapSmall.Height];
					System.Runtime.InteropServices.Marshal.Copy(bitmapData.Scan0,arrayBytes,0,arrayBytes.Length);
					for(int y=0;y<bitmapSmall.Height;y++){
						for(int x=0;x<bitmapSmall.Width;x++){
							int i=y*stride+x*4;
							arrayHistogram[(arrayBytes[i]+arrayBytes[i+1]+arrayBytes[i+2])/3]++;
						}
					}
				}
				finally{
					bitmapSmall.UnlockBits(bitmapData);
				}
			}
			return arrayHistogram;
		}

		///<summary>D4: an "Adjusted" tag on each image whose saved filters change what it shows (brightness/contrast alone do not count). On the
		///screen only: not in prints or copies. Drawn in screen pixels from the current transform (the mount's top left after DrawMount).</summary>
		private void DrawAdjustedTags(Graphics g){
			List<PointF> listPointFs=new List<PointF>();//bottom right corner of each tagged image, in the panel
			if(IsMountShowing() && _listMountItems!=null && _documentArrayShowing!=null){
				using System.Drawing.Drawing2D.Matrix matrix=g.Transform;
				for(int i=0;i<_listMountItems.Count && i<_documentArrayShowing.Length;i++){
					if(_listMountItems[i].ItemOrder<1 || _documentArrayShowing[i]==null || IsAdjustNeutral(_documentArrayShowing[i])){
						continue;
					}
					PointF[] arrayPointFs={ new PointF(_listMountItems[i].Xpos+_listMountItems[i].Width,_listMountItems[i].Ypos+_listMountItems[i].Height) };
					matrix.TransformPoints(arrayPointFs);
					listPointFs.Add(arrayPointFs[0]);
				}
			}
			else if(IsDocumentShowing() && !IsAdjustNeutral(GetDocumentShowing(0))){
				listPointFs.Add(new PointF(panelMain.Width,panelMain.Height));
			}
			if(_isShowingOriginal){
				//IMG-P3c: the selected image shows its original (the O key)
				System.Drawing.Drawing2D.Matrix matrixSaved=g.Transform;
				g.ResetTransform();
				string textOriginal=Lan.g(this,"Original (O to return)");
				Size sizeOriginal=TextRenderer.MeasureText(textOriginal,UiTheme.FontBody);
				Rectangle rectangleOriginal=new Rectangle(6,6,sizeOriginal.Width+6,sizeOriginal.Height+2);
				using SolidBrush solidBrushOriginal=new SolidBrush(UiTheme.Accent);
				g.FillRectangle(solidBrushOriginal,rectangleOriginal);
				TextRenderer.DrawText(g,textOriginal,UiTheme.FontBody,rectangleOriginal,UiTheme.TextOnAccent,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
				g.Transform=matrixSaved;
				matrixSaved.Dispose();
			}
			if(listPointFs.Count==0){
				return;
			}
			g.ResetTransform();
			string text=Lan.g(this,"Adjusted");
			Size sizeText=TextRenderer.MeasureText(text,UiTheme.FontBody);
			using SolidBrush solidBrushBack=new SolidBrush(UiTheme.Warning);
			foreach(PointF pointF in listPointFs){
				Rectangle rectangle=new Rectangle((int)pointF.X-sizeText.Width-10,(int)pointF.Y-sizeText.Height-6,sizeText.Width+6,sizeText.Height+2);
				g.FillRectangle(solidBrushBack,rectangle);
				TextRenderer.DrawText(g,text,UiTheme.FontBody,rectangle,UiTheme.TextOnAccent,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
			}
		}
		///<summary>Ctrl+Z/Ctrl+Y need the Enhance window's history; the image viewer window and the module route them here too.</summary>
		public void RequestUndo(bool isRedo){
			EventUndoRequested?.Invoke(this,isRedo);
		}

		///<summary>Saves this window and these filters for every image of the mount (the Enhance window's All in mount, IMG-P3c). windowingMax 0
		///with windowingMin 0 leaves each image's window (and a DICOM image's window always stays). Each image is saved through ImageEnhance.Save,
		///which checks its permission; returns how many were saved.</summary>
		public int ApplyAdjustToMount(int windowingMin,int windowingMax,ImageAdjustSettings imageAdjustSettings){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			if(!IsMountShowing() || _listMountItems==null || _documentArrayShowing==null){
				return 0;
			}
			SetShowingOriginal(false);
			int countSaved=0;
			List<int> listIdxs=GetViewerIndexes();
			foreach(int idx in listIdxs){
				Document document=_documentArrayShowing[idx];
				Document documentOld=document.Copy();
				ImageAdjustSettings settingsOld=GetAdjustSettings(document)??new ImageAdjustSettings();
				bool isDicom=ImageHelper.IsDicomPath(document.FileName);
				if(!isDicom && !(windowingMin==0 && windowingMax==0)){
					document.WindowingMin=windowingMin;
					document.WindowingMax=windowingMax;
				}
				if(!TrySaveAdjust(() => ImageEnhance.Save(document,documentOld,settingsOld,imageAdjustSettings,PatientCur.PatNum,PatFolder),out bool isFailed)){
					document.WindowingMin=documentOld.WindowingMin;
					document.WindowingMax=documentOld.WindowingMax;
					if(isFailed){//said once, not for each image
						break;
					}
					continue;
				}
				_dictAdjustSettings[document.DocNum]=imageAdjustSettings?.Copy();
				LoadBitmap(idx,EnumLoadBitmapType.OnlyIdx);
				countSaved++;
			}
			if(_idxSelectedInMount>-1){
				LoadBitmap(_idxSelectedInMount,EnumLoadBitmapType.OnlyRaw);
			}
			SetWindowingSlider();
			panelMain.Invalidate();
			EventAdjustSaved?.Invoke(this,EventArgs.Empty);
			return countSaved;
		}

		///<summary>Shows the selected image's original (the O key, IMG-P3c): the file as it is, without brightness/contrast and without filters (a
		///DICOM image keeps its window, which is how it is read). On the screen only; nothing is saved. Ends with false, or any click.</summary>
		private void SetShowingOriginal(bool isShowingOriginal){
			if(isShowingOriginal==_isShowingOriginal){
				return;
			}
			if(isShowingOriginal){
				_isShowingOriginal=true;
				ShowOriginalPicture();
				return;
			}
			InvalidateSettingsColor();//ends it, and shows the image with its window and filters
		}

		private void ShowOriginalPicture(){
			int idx=GetTeethIdx();
			Document document=GetDocumentShowing(idx);
			if(document==null || _bitmapArrayShowing==null || idx>_bitmapArrayShowing.Length-1){
				return;
			}
			Bitmap bitmapOriginal=null;
			if(_bitmapRaw!=null){
				bitmapOriginal=new Bitmap(_bitmapRaw);
			}
			else if(_bitmapDicomRaw!=null){
				bitmapOriginal=DicomHelper.ApplyWindowing(_bitmapDicomRaw,document.WindowingMin,document.WindowingMax);
			}
			if(bitmapOriginal==null){
				return;
			}
			_bitmapArrayShowing[idx]?.Dispose();
			_bitmapArrayShowing[idx]=bitmapOriginal;
			panelMain.Invalidate();
		}

		///<summary>A right-drag on the selected image (IMG-P3c): sideways changes contrast, up and down brightness, previewed without the filters
		///(as the slider). False when this is not a brightness/contrast drag (no image selected, a DICOM image, no permission, or not moved far
		///enough yet), so the move goes on to the usual handling.</summary>
		private bool RightDrag(Point point){
			if(_drawMode!=EnumDrawMode.None || _cropPanAdj==EnumCropPanAdj.Crop){
				return false;//drawing and cropping keep the right button as they use it
			}
			int idx=GetTeethIdx();
			Document document=GetDocumentShowing(idx);
			if(document==null || (ImageHelper.IsDicomPath(document.FileName))){
				return false;
			}
			if(_bitmapArrayShowing==null || idx>_bitmapArrayShowing.Length-1 || _bitmapArrayShowing[idx]==null){
				return false;//not an image showing (a missing file, a PDF)
			}
			if(!_isRightDragging){
				if(Math.Abs(point.X-_pointRightDown.X)<5 && Math.Abs(point.Y-_pointRightDown.Y)<5){
					return true;//the right button is this drag's: no pan by it in the meantime
				}
				if(!CanEditImage(idx,suppressMessage:true)){
					_isRightDown=false;
					return false;
				}
				_isRightDragging=true;
				panelMain.ContextMenuStrip=null;//no menu on this release (MouseUp puts it back)
				_documentDragOld=document.Copy();
				ImageEnhance.FromWindowing(document.WindowingMin,document.WindowingMax,out _brightnessDragStart,out _contrastDragStart);
			}
			int brightness=_brightnessDragStart-(point.Y-_pointRightDown.Y)/2;
			int contrast=_contrastDragStart+(point.X-_pointRightDown.X)/3;
			ImageEnhance.ToWindowing(brightness,contrast,out int windowingMin,out int windowingMax);
			document.WindowingMin=windowingMin;
			document.WindowingMax=windowingMax;
			InvalidateSettingsColor(doApplyAdjust:false);
			SetWindowingSlider();
			return true;
		}

		///<summary>The end of a right-drag: the filters again, and the new window saved (ImageEnhance.Save checks the permission again).</summary>
		private void RightDragEnd(){
			int idx=GetTeethIdx();
			Document document=GetDocumentShowing(idx);
			if(document==null || _documentDragOld==null){
				_documentDragOld=null;
				return;
			}
			//Only the window: the filters as saved (the Enhance window may be previewing a change it saves itself).
			ImageAdjustSettings imageAdjustSettingsSaved=GetAdjustStored(document.DocNum)?.ToSettings();
			bool isSaved=TrySaveAdjust(() => ImageEnhance.Save(document,_documentDragOld,imageAdjustSettingsSaved,imageAdjustSettingsSaved,PatientCur.PatNum,PatFolder),out _);
			if(!isSaved){
				document.WindowingMin=_documentDragOld.WindowingMin;
				document.WindowingMax=_documentDragOld.WindowingMax;
			}
			_documentDragOld=null;
			InvalidateSettingsColor();
			SetWindowingSlider();
			if(!isSaved){
				return;
			}
			if(!IsMountShowing()){
				ThumbnailRefresh();
			}
			EventWindowDragged?.Invoke(this,EventArgs.Empty);
			EventAdjustSaved?.Invoke(this,EventArgs.Empty);
		}

		///<summary>Ends a right-drag that is running (saved) and puts the panel's menu back: on the release, on another button, on a lost capture.
		///isRestoringMenuLater: on the right release, whose WM_CONTEXTMENU follows at once, so the menu comes back after it.</summary>
		private void EndRightDrag(bool isRestoringMenuLater=false){
			bool wasDragging=_isRightDragging;
			_isRightDown=false;
			_isRightDragging=false;
			if(wasDragging){
				RightDragEnd();
			}
			if(panelMain.ContextMenuStrip==menuPanelMain){
				return;
			}
			if(isRestoringMenuLater){
				BeginInvoke(new Action(() => panelMain.ContextMenuStrip=menuPanelMain));
			}
			else{
				panelMain.ContextMenuStrip=menuPanelMain;
			}
		}

		///<summary>The view's transform from the panel to the picture, as panelMain_Paint sets it.</summary>
		private void ApplyViewTransform(Graphics g){
			g.TranslateTransform(panelMain.Width/2,panelMain.Height/2);
			float scaleFactor=ZoomSliderValue/100f;
			g.ScaleTransform(scaleFactor,scaleFactor);
			g.TranslateTransform(_pointTranslation.X,_pointTranslation.Y);
		}

		///<summary>Draws the picture as the panel shows it, under g's current transform (which the caller sets up from the panel's pixels).</summary>
		private void DrawPictureForAid(Graphics g){
			ApplyViewTransform(g);
			if(IsDocumentShowing() && GetBitmapShowing(0)!=null){
				DrawDocument(g);
			}
			if(IsMountShowing()){
				DrawMount(g);
			}
		}

		///<summary>IMG-P3c, the viewing aids at the pointer, on the screen only: the magnifier (a circle of the picture at 2x or 4x, drawn again at
		///that scale, so it is sharp) and the spot enhancer (a circle with its grey values stretched to the full range, ImageAdjust.StretchContrast).
		///</summary>
		private void DrawViewingAids(Graphics g){
			if(!_isMouseInPanel || (_magnifierZoom==0 && !_isSpotEnhance)){
				return;
			}
			g.ResetTransform();
			g.ResetClip();
			if(_isSpotEnhance){
				Rectangle rectangleSpot=new Rectangle(_pointMouseLast.X-_spotRadius,_pointMouseLast.Y-_spotRadius,2*_spotRadius,2*_spotRadius);
				using Bitmap bitmapSpot=new Bitmap(rectangleSpot.Width,rectangleSpot.Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
				using(Graphics graphicsSpot=Graphics.FromImage(bitmapSpot)){
					graphicsSpot.Clear(IsMountShowing() ? _mountShowing.ColorBack : Color.White);
					graphicsSpot.TranslateTransform(-rectangleSpot.X,-rectangleSpot.Y);
					DrawPictureForAid(graphicsSpot);
				}
				ImageAdjust.StretchContrast(bitmapSpot);
				using(System.Drawing.Drawing2D.GraphicsPath graphicsPath=new System.Drawing.Drawing2D.GraphicsPath()){
					graphicsPath.AddEllipse(rectangleSpot);
					g.SetClip(graphicsPath);
					g.DrawImage(bitmapSpot,rectangleSpot);
					g.ResetClip();
				}
				using Pen penSpot=new Pen(UiTheme.Warning,2);
				g.DrawEllipse(penSpot,rectangleSpot);
			}
			if(_magnifierZoom>0){
				int radius=LayoutManager.Scale(90);
				Rectangle rectangleLoupe=new Rectangle(_pointMouseLast.X-radius,_pointMouseLast.Y-radius,2*radius,2*radius);
				//Into its own bitmap first: DrawDocument and DrawMountOne set clips of their own, which would replace the circle's.
				using Bitmap bitmapLoupe=new Bitmap(rectangleLoupe.Width,rectangleLoupe.Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
				using(Graphics graphicsLoupe=Graphics.FromImage(bitmapLoupe)){
					graphicsLoupe.Clear(IsMountShowing() ? _mountShowing.ColorBack : Color.White);
					graphicsLoupe.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
					graphicsLoupe.TranslateTransform(-rectangleLoupe.X,-rectangleLoupe.Y);
					//scale about the pointer, then the view's own transform
					graphicsLoupe.TranslateTransform(_pointMouseLast.X,_pointMouseLast.Y);
					graphicsLoupe.ScaleTransform(_magnifierZoom,_magnifierZoom);
					graphicsLoupe.TranslateTransform(-_pointMouseLast.X,-_pointMouseLast.Y);
					DrawPictureForAid(graphicsLoupe);
				}
				using(System.Drawing.Drawing2D.GraphicsPath graphicsPath=new System.Drawing.Drawing2D.GraphicsPath()){
					graphicsPath.AddEllipse(rectangleLoupe);
					g.SetClip(graphicsPath);
					g.DrawImage(bitmapLoupe,rectangleLoupe);
					g.ResetClip();
				}
				using Pen penLoupe=new Pen(UiTheme.Accent,2);
				g.DrawEllipse(penLoupe,rectangleLoupe);
			}
			if(_isShowingOriginal){
				//nothing more: the tag below says so
			}
		}
		#endregion Methods - Public - Adjust filters

		#region Methods - Public - Teeth
		///<summary>Opens the tooth picker for the image at idx (a mount item, or 0 for a single image) and saves its teeth, and with the picker's
		///check box the slot's teeth in this mount too (imaging design P2). Needs ImageEdit, and SignedImageEdit for a signed image; logged like
		///the other edits here. Called by the Teeth button, the right-click menu, the T key and the image viewer window.</summary>
		public void EditTeeth(int idx){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			Document document=GetDocumentShowing(idx);
			if(document==null){
				return;
			}
			if(!ImageSignaturePermissions.IsAuthorizedToEdit(document)) {
				return;
			}
			MountItem mountItem=null;
			if(IsMountShowing() && _listMountItems!=null && idx<_listMountItems.Count){
				mountItem=_listMountItems[idx];
			}
			ToothNumberingNomenclature toothNumberingNomenclature=(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers);
			using FormToothPicker formToothPicker=new FormToothPicker(document.ToothNumbers,mountItem?.ToothNumbers,toothNumberingNomenclature);
			formToothPicker.PointAnchor=Cursor.Position;//beside the pointer, kept on the screen (placed in its Load, after the dpi sizing)
			if(formToothPicker.ShowDialog()!=DialogResult.OK){
				return;
			}
			string toothNumbersNew=formToothPicker.ToothNumbers;
			if(ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: the image and its slot in one save
				if(!SaveTeethRouted(document,mountItem,toothNumbersNew,formToothPicker.IsSlotChanged)) {
					return;
				}
			}
			else if(toothNumbersNew!=document.ToothNumbers){
				Document documentOld=document.Copy();
				document.ToothNumbers=toothNumbersNew;
				Documents.Update(document,documentOld);
				string logText="Document Edited: "+document.FileName+" teeth changed from '"+Tooth.DisplayRange(documentOld.ToothNumbers)+"' to '"
					+Tooth.DisplayRange(toothNumbersNew)+"'";
				SecurityLogs.MakeLogEntry(EnumPermType.ImageEdit,PatientCur.PatNum,logText);
				ImageSignaturePermissions.LogSignedImageEdited(document,"teeth changed");
			}
			if(formToothPicker.IsSlotChanged && mountItem!=null && mountItem.ToothNumbers!=toothNumbersNew){
				string logTextSlot="Mount Edited: "+_mountShowing.Description+", slot "+mountItem.ItemOrder+" teeth changed from '"
					+Tooth.DisplayRange(mountItem.ToothNumbers)+"' to '"+Tooth.DisplayRange(toothNumbersNew)+"'";
				mountItem.ToothNumbers=toothNumbersNew;
				MountItems.Update(mountItem);
				SecurityLogs.MakeLogEntry(EnumPermType.ImageEdit,PatientCur.PatNum,logTextSlot);
			}
			if(!IsMountShowing()){
				EventFillTree?.Invoke(this,true);//a single image's teeth are in the title
			}
			panelMain.Invalidate();
		}

		///<summary>The Teeth button and the right-click menu's Teeth: the selected mount item, or the single image showing.</summary>
		public void ToolBarTeeth_Click(){
			int idx=GetTeethIdx();
			if(idx>-1){
				EditTeeth(idx);
			}
		}

		///<summary>The image whose teeth the Teeth button changes: the selected mount item (0 for a single image), or -1 for none.</summary>
		private int GetTeethIdx(){
			if(IsMountItemSelected()){
				return _idxSelectedInMount;
			}
			if(IsDocumentShowing()){
				return 0;
			}
			return -1;
		}
		#endregion Methods - Public - Teeth

		public void SetMountShowing(Mount mount){
			_mountShowing=mount;
		}

		public void SetShowDrawings(bool showOD,bool showPearl,List<OpenPmsDentalBusiness.Pearl.EnumCategoryOD> listEnumCategoryODs){
			_showDrawingsOD=showOD;
			_showDrawingsPearl=showPearl;
			if(!Programs.IsEnabled(ProgramName.Pearl)) {
				_showDrawingsPearl=false;
			}
			_listPearlCategoriesShown=listEnumCategoryODs;
			if(!IsReadThroughApi && IsBitmapShowing()) {//READS-IMAGES: else they are here, and come by themselves
				_listImageDraws=ImageDraws.RefreshForDoc(GetDocumentShowing(0).DocNum);
			}
			if(!IsReadThroughApi && IsMountShowing()) {
				_listImageDraws=ImageDraws.RefreshForMount(GetMountShowing().MountNum);
			}
			panelMain.Invalidate();
		}

		///<summary>This is the part of the flow for taking the current windowing settings for a doc and passing them up to parent so that the slider matches.  Dragging the slider skips all this and the parent sets the windowing directly.</summary>
		public void SetWindowingSlider() {
			WindowingEventArgs windowingEventArgs=new WindowingEventArgs();
			if(IsDocumentShowing()){
				if(GetDocumentShowing(0).WindowingMax==0) {//default
					windowingEventArgs.MinVal=0;
					windowingEventArgs.MaxVal=255;
				}
				else {
					windowingEventArgs.MinVal=GetDocumentShowing(0).WindowingMin;
					windowingEventArgs.MaxVal=GetDocumentShowing(0).WindowingMax;
				}
			}
			else if(IsMountItemSelected()){
				if(_documentArrayShowing[_idxSelectedInMount].WindowingMax==0) {//default
					windowingEventArgs.MinVal=0;
					windowingEventArgs.MaxVal=255;
				}
				else {
					windowingEventArgs.MinVal=_documentArrayShowing[_idxSelectedInMount].WindowingMin;
					windowingEventArgs.MaxVal=_documentArrayShowing[_idxSelectedInMount].WindowingMax;
				}
			}
			else{
				windowingEventArgs.MinVal=0;
				windowingEventArgs.MaxVal=255;
			}
			EventSetWindowingSlider?.Invoke(this,windowingEventArgs);
		}

		///<summary>This sets the zoom slider so that the middle tick will be at the "fit" zoom.  This is needed any time the image is rotate or cropped, or if the form size changes.</summary>
		public void SetZoomSliderToFit(){
			LayoutManager.MoveSize(panelMain,ClientSize);//LayoutManager didn't seem to be doing this in some cases.
			if(_odWebView2!=null) {
				LayoutManager.MoveSize(_odWebView2,ClientSize);
			}
			if(IsDocumentShowing()){
				if(_bitmapRaw==null && _bitmapDicomRaw==null){
					//pdf. It will be disabled anyway
					ZoomSliderStateInitial=new ZoomSliderState(new System.Windows.Size(panelMain.Width,panelMain.Height), new System.Windows.Size(panelMain.Width,panelMain.Height),0);//100
					EventResetZoomSlider?.Invoke(this,ZoomSliderStateInitial);
					return;
				}
				if(_bitmapRaw!=null){
					System.Windows.Size sizeImage=new System.Windows.Size(_bitmapRaw.Width,_bitmapRaw.Height);
					if(GetDocumentShowing(0).CropW>0){
						sizeImage=new System.Windows.Size(GetDocumentShowing(0).CropW,GetDocumentShowing(0).CropH);
					}
					ZoomSliderStateInitial=new ZoomSliderState(new System.Windows.Size(panelMain.Width,panelMain.Height), sizeImage,GetDocumentShowing(0).DegreesRotated);
					EventResetZoomSlider?.Invoke(this,ZoomSliderStateInitial);
				}
				if(_bitmapDicomRaw!=null){
					System.Windows.Size sizeImage=new System.Windows.Size(_bitmapDicomRaw.Width,_bitmapDicomRaw.Height);
					if(GetDocumentShowing(0).CropW>0){
						sizeImage=new System.Windows.Size(GetDocumentShowing(0).CropW,GetDocumentShowing(0).CropH);
					}
					ZoomSliderStateInitial=new ZoomSliderState(new System.Windows.Size(panelMain.Width,panelMain.Height),
						sizeImage,GetDocumentShowing(0).DegreesRotated);
					EventResetZoomSlider?.Invoke(this,ZoomSliderStateInitial);
				}
			}
			if(IsMountShowing()){
				ZoomSliderStateInitial=new ZoomSliderState(new System.Windows.Size(panelMain.Width,panelMain.Height), new System.Windows.Size(_mountShowing.Width,_mountShowing.Height),0);
				EventResetZoomSlider?.Invoke(this,ZoomSliderStateInitial);
			}
		}

		///<summary>Copies the image as shown, drawings included.</summary>
		public void ToolBarCopy_Click(object sender, EventArgs e){
			CopyToClipboard(includeDrawings:true);
		}

		///<summary>Copies the image with its crop, rotation, flip and brightness/contrast, but without drawings, text, measurements or AI annotations. PDFs and other files that are not images are copied like plain Copy.</summary>
		public void ToolBarCopyWithoutDrawings_Click(object sender,EventArgs e){
			CopyToClipboard(includeDrawings:false);
		}

		///<summary>Whose images these are: the database's name, or the address of the Middle Tier or of the OpenPMS API.</summary>
		private static string GetPracticeForClipboard() {
			if(IsReadThroughApi) {
				return OpenPmsDentalBusiness.Api.ApiConnection.GetAddressText();
			}
			return RemotingClient.MiddleTierRole==MiddleTierRole.ClientDirect ? DataConnectionBase.DataConnection.GetDatabaseName() : RemotingClient.ServerURI;
		}

		///<summary>Up to three objects will end up on clipboard: 1:NodeTypeAndKey with the database name (NodeTypeAndKeyClipboard), 2:Bitmap(if it's an image type), 3:FileDrop. For images, the filedrop will point to a temp copy of the saved bitmap.  For non-images, filedrop will point to the original file. With includeDrawings false, the bitmap and the file have no drawings. Pasting inside this program uses NodeTypeAndKey, which says whether the drawings were left out.</summary>
		private void CopyToClipboard(bool includeDrawings){
			//not enabled when pdf selected
			NodeTypeAndKey nodeTypeAndKey=null;
			Bitmap bitmapCopy=null;
			string fileName="";
			string dbNameOrUri=GetPracticeForClipboard();//Used to prevent issues with copying images across different databases.
			Cursor=Cursors.WaitCursor;
			Document documentCopied=IsMountItemSelected() ? GetDocumentShowing(_idxSelectedInMount) : IsMountShowing() ? null : GetDocumentShowing(0);
			if(documentCopied!=null && !PathInside.IsFileName(documentCopied.FileName)) {//the file on the clipboard is named after it
				Cursor=Cursors.Default;
				MsgBox.Show(this,"Unable to copy, the image could not be opened.");
				return;
			}
			if(IsMountItemSelected()){
				if(ImageHelper.HasImageExtension(GetDocumentShowing(_idxSelectedInMount).FileName) || ImageHelper.IsDicomPath(GetDocumentShowing(_idxSelectedInMount).FileName))
				{
					//normal images and dicom will have the bitmap and filedrop pulled from the screen
					nodeTypeAndKey=new NodeTypeAndKey(EnumImageNodeType.Document,_documentArrayShowing[_idxSelectedInMount].DocNum);
					bitmapCopy=new Bitmap(_listMountItems[_idxSelectedInMount].Width,_listMountItems[_idxSelectedInMount].Height);
					using Graphics g=Graphics.FromImage(bitmapCopy);
					//translate to center of drawing area (and center of mount item)
					g.TranslateTransform(bitmapCopy.Width/2,bitmapCopy.Height/2);
					float scaleMount=ImageTools.CalcScaleFit(
						sizeCanvas: bitmapCopy.Size,
						sizeImage: new Size(_listMountItems[_idxSelectedInMount].Width,_listMountItems[_idxSelectedInMount].Height),
						degreesRotated: 0);//the mount item itself is not rotated
					g.ScaleTransform(scaleMount,scaleMount);
					//we are now at center of page/mount item and in mount scale 
					//Move from center of mount item to UL of mount item
					g.TranslateTransform(-_listMountItems[_idxSelectedInMount].Width/2,-_listMountItems[_idxSelectedInMount].Height/2);
					DrawMountOne(g,_idxSelectedInMount,translateToItemPos:false);
					g.SetClip(new Rectangle(0,0,_listMountItems[_idxSelectedInMount].Width,_listMountItems[_idxSelectedInMount].Height));
					//translate from UL of mount item to UL of mount
					g.TranslateTransform(-_listMountItems[_idxSelectedInMount].Xpos,-_listMountItems[_idxSelectedInMount].Ypos);
					if(includeDrawings){
						DrawDrawings(0,g);
					}
					//file is always copy of image instead of original file, even for dicom.  NodeTypeAndKey still allows true dicom copy/paste.
					fileName=Path.GetTempPath()+ImageCopyRules.GetFileName(_documentArrayShowing[_idxSelectedInMount].FileName,isMountItem:true);
					PictureFile.Save(bitmapCopy,fileName,System.Drawing.Imaging.ImageFormat.Png);
				}
				else{
					//other files such as pdf will lack a bitmapCopy
					fileName=IsReadThroughApi ? GetCopyForClipboard(GetDocumentShowing(_idxSelectedInMount))
						: StoredFiles.GetPath(ImageStore.GetPatientFolder(PatientCur,ImageStore.GetPreferredAtoZpath()),GetDocumentShowing(_idxSelectedInMount));
					if(fileName==null) {
						Cursor=Cursors.Default;
						return;
					}
				}
			}
			else if(IsMountShowing()){
				nodeTypeAndKey=new NodeTypeAndKey(EnumImageNodeType.Mount,_mountShowing.MountNum);
				//Bitmap and file are a composite image of the mount for external paste.
				//NodeTypeAndKey still allows for copying the mount itself, along with all attached mount items, if within OD.
				bitmapCopy=new Bitmap(_mountShowing.Width,_mountShowing.Height);
				using Graphics g=Graphics.FromImage(bitmapCopy);
				g.TranslateTransform(bitmapCopy.Width/2,bitmapCopy.Height/2);//Center of image
				DrawMount(g,includeDrawings);
				fileName=Path.GetTempPath()+PatientCur.LName+PatientCur.FName+".jpg";
				PictureFile.Save(bitmapCopy,fileName);
			}
			else if(IsDocumentShowing()){
				nodeTypeAndKey=new NodeTypeAndKey(EnumImageNodeType.Document,GetDocumentShowing(0).DocNum);
				if(ImageHelper.HasImageExtension(GetDocumentShowing(0).FileName) || ImageHelper.IsDicomPath(GetDocumentShowing(0).FileName)){
					fileName=Path.GetTempPath()+GetDocumentShowing(0).FileName;
					if(!MustDrawForCopy(GetDocumentShowing(0),includeDrawings)) {//Do a file copy since no changes were made
						if(IsReadThroughApi) {
							fileName=GetCopyForClipboard(GetDocumentShowing(0));
							if(fileName==null) {
								Cursor=Cursors.Default;
								return;
							}
						}
						else {
							string filePathSource=Documents.GetPath(GetDocumentShowing(0).DocNum);
							while(File.Exists(fileName)) {
								Random random=new Random();
								fileName=Path.GetDirectoryName(fileName)+"\\"+Path.GetFileNameWithoutExtension(fileName)+random.Next(9)+Path.GetExtension(fileName);
							}
							File.Copy(filePathSource,fileName);
						}
					}
					else{
						fileName=Path.GetTempPath()+ImageCopyRules.GetFileName(GetDocumentShowing(0).FileName,isMountItem:false);
						bitmapCopy=ImageHelper.CopyWithCropRotate(GetDocumentShowing(0),GetBitmapShowing(0));
						if(bitmapCopy==null) {//the file is missing, or a DICOM in a format this version does not open
							Cursor=Cursors.Default;
							MsgBox.Show(this,"Unable to copy, the image could not be opened.");
							return;
						}
						using Graphics g = Graphics.FromImage(bitmapCopy);
						//Rectangle rectangleAvail=new Rectangle(e.MarginBounds.X,yTitle,e.MarginBounds.Width,e.MarginBounds.Height-yTitle);
						//translate to center of drawing area (and center of crop area)
						g.TranslateTransform(bitmapCopy.Width/2,bitmapCopy.Height/2);
						//We are now at center of page and crop area, and working in image coords
						DrawDocument(g,includeDrawings);//including drawings unless Copy without drawings
						ImageStore.SaveBitmapJpg(bitmapCopy,fileName,quality:40);//60% compression
					}
				}
				else{
					//other files such as pdf will lack a bitmapCopy
					fileName=IsReadThroughApi ? GetCopyForClipboard(GetDocumentShowing(0))
						: StoredFiles.GetPath(ImageStore.GetPatientFolder(PatientCur,ImageStore.GetPreferredAtoZpath()),GetDocumentShowing(0));
					if(fileName==null) {
						Cursor=Cursors.Default;
						return;
					}
				}
			}
			else{
				Cursor=Cursors.Default;
				MsgBox.Show(this,"Please make a selection before copying");
				return;
			}
			if(nodeTypeAndKey==null && bitmapCopy==null && fileName=="") {
				Cursor=Cursors.Default;
				MsgBox.Show(this,"Error.");
				return;
			}
			System.Windows.DataObject dataObject=new System.Windows.DataObject();
			if(nodeTypeAndKey!=null){
				nodeTypeAndKey.IsWithoutDrawings=!includeDrawings;
				//A JSON string with the database under the program's own format, read back by the paste; no BinaryFormatter (S3a-M2).
				NodeTypeAndKeyClipboard.SetData(dataObject,nodeTypeAndKey,dbNameOrUri);
			}
			if(bitmapCopy!=null){
				dataObject.SetData(DataFormats.Bitmap,bitmapCopy);
			}
			if(fileName!=""){
				string[] stringArray=new string[1];
				stringArray[0]=fileName;
				dataObject.SetData(DataFormats.FileDrop,stringArray);
			}
			OpenPmsDentalBusiness.Api.ApiAuditLine apiAuditLine=new OpenPmsDentalBusiness.Api.ApiAuditLine { Kind="ImageCopied",IsWithoutDrawings=includeDrawings ? (bool?)null : true };
			if(IsMountItemSelected()) {
				apiAuditLine.DocNum=_documentArrayShowing[_idxSelectedInMount].DocNum;
			}
			else if(IsMountShowing()) {
				apiAuditLine.MountNum=_mountShowing.MountNum;
			}
			else {
				apiAuditLine.DocNum=GetDocumentShowing(0).DocNum;
			}
			if(!SecurityAreaL.TrySave(() => AuditTrailLines.EnterBefore(apiAuditLine))) {//READS-SETUP: without the line nothing is copied
				Cursor=Cursors.Default;
				bitmapCopy?.Dispose();
				return;
			}
			try {
				_actionSetClipboard(dataObject);
			}
			catch(Exception ex) {
				MsgBox.Show(this,"Could not copy contents to the clipboard.  Please try again.");
				ex.DoNothing();
				return;
			}
			if(bitmapCopy!=null) {
				bitmapCopy.Dispose();
				bitmapCopy=null;
			}
			long patNum=0;
			if(PatientCur!=null) {
				patNum=PatientCur.PatNum;
			}
			Cursor=Cursors.Default;
			if(AuditTrailLines.IsOn()) {
				return;//told before
			}
			if(IsMountItemSelected()){
				SecurityLogs.MakeLogEntry(EnumPermType.Copy,patNum,ImageCopyRules.GetLogText("Patient image "+_documentArrayShowing[_idxSelectedInMount].FileName+" copied to clipboard",includeDrawings));
			}
			else if(IsMountShowing()){
				SecurityLogs.MakeLogEntry(EnumPermType.Copy,patNum,ImageCopyRules.GetLogText("Patient mount "+_mountShowing.Description+" copied to clipboard",includeDrawings));
			}
			else if(IsDocumentShowing()){
				SecurityLogs.MakeLogEntry(EnumPermType.Copy,patNum,ImageCopyRules.GetLogText("Patient image "+GetDocumentShowing(0).FileName+" copied to clipboard",includeDrawings));
			}
		}

		public void ToolBarDelete_Click(object sender,EventArgs e){
			if(GetSelectedType()==EnumImageNodeType.None || ImageSelector_.GetSelectedType()==EnumImageNodeType.None){
				MsgBox.Show(this,"No item is currently selected");
				return;
			}
			if(IsMountShowing() && !IsMountItemSelected() && _idxSelectedInMount!=-1 && _documentArrayShowing.Any(x => x!=null)) {//somebody who chose a slot means the image in it, and not all the others
				MsgBox.Show(this,"The selected place in the mount has no image, so nothing was deleted. To delete the whole mount, select it in the list first, so that no place in it is selected.");
				return;
			}
			//can't get to here if category selected
			NodeTypeAndKey nodeTypeAndKeyAbove=ImageSelector_.GetItemAbove();//always successful
			if(IsDocumentShowing()){
				DeleteDocument(true,true,GetDocumentShowing(0));//security is inside this method
				EventSelectTreeNode?.Invoke(this,nodeTypeAndKeyAbove);
				return;
			}
			if(IsMountItemSelected()){
				DeleteDocument(true,true,_documentArrayShowing[_idxSelectedInMount]);
				return;
			}
			if(!IsMountShowing()){
				return;
			}
			bool isEmpty=true;
			List<Document> listDocumentsShowing=_documentArrayShowing.Where(x => x!=null).ToList();
			Document[] documentArrayInMountDb=null;
			if(!ImageSaveL.TryRead(() => documentArrayInMountDb=ImageRecords.GetDocumentsInMount(_mountShowing.MountNum,PatientCur.PatNum).ToArray())) {
				return;
			}
			for(int i=0;i<documentArrayInMountDb.Length;i++) {
				if(documentArrayInMountDb[i]==null){
					continue;
				}
				isEmpty=false;
				Document document=listDocumentsShowing.Find(x=> x.DocNum==documentArrayInMountDb[i].DocNum);
				if(document!=null){//this document from db is showing to user, so no concurrency issue.
					continue;
				}
				MsgBox.Show(this,"This mount is currently open on another workstation.  Please refresh the Imaging Module and try again.");
				return;
			}
			List<Sheet> listSheets=IsReadThroughApi ? new List<Sheet>() : Sheets.GetForMount(_mountShowing.MountNum);//READS-IMAGES: the API says it, before it deletes anything
			if(listSheets.Count>0){//as for an image (ImageStore.DeleteDocuments)
				MessageBox.Show(Lan.g(this,"Cannot delete mount, it is referenced by sheets with the following dates")+":\r\n"
					+string.Join("\r\n",listSheets.Select(x => x.DateTimeSheet.ToShortDateString())));
				return;
			}
			List<long> listDocNumsOfStatements=new List<long>();
			if(!isEmpty){
				if(!Security.IsAuthorized(EnumPermType.ImageDelete,_mountShowing.DateCreated)) {
					return;
				}
				//24.4: a mount whose items include a signed image also needs SignedImageEdit.
				if(!ImageSignaturePermissions.IsAuthorizedForSigned(_documentArrayShowing)) {
					return;
				}
				//IMG-DISP-2: the 16-bit originals of the mount's X-rays go with them (owner, 2026-12-02), after their own checks.
				List<Document> listPartners=GetPartnersToDelete(_documentArrayShowing.Where(x => x!=null).ToList());
				if(listPartners==null) {
					return;
				}
				string question=listPartners.Count==0 ? Lan.g(this,"Delete the entire mount and all images?")
					: Lan.g(this,"Delete the entire mount and all images, with the 16-bit originals of its X-rays")+" ("+listPartners.Count+")?";
				if(!MsgBox.Show(MsgBoxButtons.YesNo,question)){
					return;
				}
				listDocNumsOfStatements=GetDocNumsOfStatements(_documentArrayShowing.Where(x => x!=null).Concat(listPartners));//overkill
				if(listDocNumsOfStatements==null) {
					return;
				}
				try {
					if(!ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: else they go with the mount, below
						ImageStore.DeleteDocuments(_documentArrayShowing.Concat(listPartners).ToArray(),PatFolder);
						DetachFromStatements(listDocNumsOfStatements);
					}
				}
				catch(Exception ex) {  //Image could not be deleted, in use.
					MessageBox.Show(this,GetTextAfter(Lan.g(this,"The mount was not deleted."),ex));
					DetachFromStatements(listDocNumsOfStatements);//those that are gone
					return;
				}
			}
			if(ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: all of it in one save, logged by the API
				if(TryDeleteMountRouted()) {
					LeaveView();
					DetachFromStatements(listDocNumsOfStatements);
					EventFillTree?.Invoke(this,false);
					EventSelectTreeNode?.Invoke(this,nodeTypeAndKeyAbove);
				}
				return;
			}
			_listImageDraws=ImageDraws.RefreshForMount(_mountShowing.MountNum);
			Mounts.Delete(_mountShowing);
			ImageStore.DeleteThumbnailOfDeletedMount(_mountShowing,PatFolder);//S0-F
			Def defDocCategory = Defs.GetDef(DefCat.ImageCats,_mountShowing.DocCategory);
			string logText = "Mount Deleted: "+_mountShowing.Description+" with category "
				+defDocCategory?.ItemName;
			SecurityLogs.MakeLogEntry(EnumPermType.ImageDelete,PatientCur.PatNum,logText);
			EventFillTree?.Invoke(this,false);
			EventSelectTreeNode?.Invoke(this,nodeTypeAndKeyAbove);
		}

		public void ToolBarExport_Click(bool doExportAsTiff=false){
			if(IsDocumentShowing()){
				if(!Security.IsAuthorized(EnumPermType.ImageExport,GetDocumentShowing(0).DateCreated)) {
					return;
				}		
				bool isTiff = Path.GetExtension(GetDocumentShowing(0).FileName)==".tiff" || Path.GetExtension(GetDocumentShowing(0).FileName)==".tif";
				SaveFileDialog saveFileDialog=new SaveFileDialog();
				saveFileDialog.Title="Export a Document";
				saveFileDialog.Filter="All Files|*.*|JPEG|*.jpeg|TIFF|*.tiff|PNG|*.png|GIF|*.gif|BMP|*.bmp";
				if(doExportAsTiff) {
					if(isTiff) {
						saveFileDialog.FileName=GetDocumentShowing(0).FileName;
					}
					else {
						MessageBox.Show(this,"Only allowed when the source file is a .tiff or .tif.");
						return;
					}
				}
				else {//not trying to export as tiff
					if(isTiff) {
						string newFileName=GetDocumentShowing(0).FileName.Replace(Path.GetExtension(GetDocumentShowing(0).FileName), ".jpg");
						saveFileDialog.FileName=newFileName;
					}
					else {
						saveFileDialog.FileName=GetDocumentShowing(0).FileName;
					}
				}
				if(ImageHelper.IsDicomPath(GetDocumentShowing(0).FileName)) {
					saveFileDialog.Filter=ImageExportRules.FILTER_DICOM;
					saveFileDialog.FileName=ImageExportRules.GetSuggestedName(GetDocumentShowing(0).FileName);
				}
				if(GetVideoTrim(GetDocumentShowing(0))!=null) {
					saveFileDialog.FileName=Path.ChangeExtension(saveFileDialog.FileName,".mp4");//a trimmed video is written as MP4 (IMG-TRIM)
				}
				saveFileDialog.DefaultExt=Path.GetExtension(saveFileDialog.FileName);
				if(_funcShowSaveDialog(saveFileDialog)!=DialogResult.OK) {
					return;
				}
				if(!SecurityAreaL.TrySave(() => AuditTrailLines.EnterBefore(new OpenPmsDentalBusiness.Api.ApiAuditLine { Kind="ImageExported",DocNum=GetDocumentShowing(0).DocNum }))) {
					return;
				}
				string trimNote="";
				if(ImageExportRules.IsPicture(GetDocumentShowing(0).FileName,saveFileDialog.FileName)){
					using Bitmap bitmapCopy=ImageHelper.CopyWithCropRotate(GetDocumentShowing(0),GetBitmapShowing(0));
					if(bitmapCopy==null){
						MessageBox.Show(Lan.g(this,"Unable to export, file not found."));
						return;
					}
					using Graphics g=Graphics.FromImage(bitmapCopy);
					//Rectangle rectangleAvail=new Rectangle(e.MarginBounds.X,yTitle,e.MarginBounds.Width,e.MarginBounds.Height-yTitle);
					//translate to center of drawing area (and center of crop area)
					g.TranslateTransform(bitmapCopy.Width/2,bitmapCopy.Height/2);
					//We are now at center of page and crop area, and working in image coords
					DrawDocument(g);//including drawings
					ImageStore.SaveBitmap(bitmapCopy,saveFileDialog.FileName,quality:90);
				}
				else{
					//other files such as pdf will lack a bitmapCopy
					//a trimmed video is written from its trim (IMG-TRIM)
					if(!ExportFile(GetDocumentShowing(0),saveFileDialog.FileName,out trimNote)) {
						return;
					}
				}				
				ShowExportDone();
				Def defDocCategory=Defs.GetDef(DefCat.ImageCats,GetDocumentShowing(0).DocCategory);
				string logText="Document Exported: "+GetDocumentShowing(0).FileName+trimNote+" with category "
					+defDocCategory?.ItemName+" to "+Path.GetDirectoryName(saveFileDialog.FileName);
				if(!AuditTrailLines.IsOn()) {//else told before the file was written
					SecurityLogs.MakeLogEntry(EnumPermType.ImageExport,PatientCur.PatNum,logText,GetDocumentShowing(0).DocNum,GetDocumentShowing(0).DateTStamp);
				}
				return;
			}
			if(IsMountItemSelected()){
				if(!Security.IsAuthorized(EnumPermType.ImageExport,_documentArrayShowing[_idxSelectedInMount].DateCreated)) {
					return;
				}	
				bool isTiff = Path.GetExtension(_documentArrayShowing[_idxSelectedInMount].FileName)==".tiff" || Path.GetExtension(_documentArrayShowing[_idxSelectedInMount].FileName)==".tif";
				SaveFileDialog saveFileDialog=new SaveFileDialog();
				saveFileDialog.Title="Export Image";
				saveFileDialog.Filter="All Files|*.*|JPEG|*.jpeg|TIFF|*.tiff|PNG|*.png|GIF|*.gif|BMP|*.bmp";
				if(doExportAsTiff) {
					if(isTiff) {
						saveFileDialog.FileName=_documentArrayShowing[_idxSelectedInMount].FileName;
					}
					else {
						MessageBox.Show(this,"Only allowed when the source file is a .tiff or .tif.");
						return;
					}
				}
				else {//not trying to export as tiff
					if(isTiff) {
						string newFileName=GetDocumentShowing(_idxSelectedInMount).FileName.Replace(Path.GetExtension(GetDocumentShowing(_idxSelectedInMount).FileName), ".jpg");
						saveFileDialog.FileName=newFileName;
					}
					else {
						saveFileDialog.FileName=GetDocumentShowing(_idxSelectedInMount).FileName;
					}
				}
				if(ImageHelper.IsDicomPath(_documentArrayShowing[_idxSelectedInMount].FileName)) {
					saveFileDialog.Filter=ImageExportRules.FILTER_DICOM;
					saveFileDialog.FileName=ImageExportRules.GetSuggestedName(_documentArrayShowing[_idxSelectedInMount].FileName);
				}
				if(GetVideoTrim(_documentArrayShowing[_idxSelectedInMount])!=null) {
					saveFileDialog.FileName=Path.ChangeExtension(saveFileDialog.FileName,".mp4");//a trimmed video is written as MP4 (IMG-TRIM)
				}
				saveFileDialog.DefaultExt=Path.GetExtension(saveFileDialog.FileName);
				if(_funcShowSaveDialog(saveFileDialog)!=DialogResult.OK) {
					return;
				}
				if(!SecurityAreaL.TrySave(() => AuditTrailLines.EnterBefore(new OpenPmsDentalBusiness.Api.ApiAuditLine { Kind="ImageExported",DocNum=_documentArrayShowing[_idxSelectedInMount].DocNum,MountNum=_mountShowing.MountNum }))) {
					return;
				}
				string trimNote="";
				if(ImageExportRules.IsPicture(GetDocumentShowing(_idxSelectedInMount).FileName,saveFileDialog.FileName))
				{
					//normal images and dicom will have the bitmap pulled from the screen
					using Bitmap bitmapCopy=new Bitmap(_listMountItems[_idxSelectedInMount].Width,_listMountItems[_idxSelectedInMount].Height);
					using Graphics g=Graphics.FromImage(bitmapCopy);
					//translate to center of drawing area (and center of mount item)
					g.TranslateTransform(bitmapCopy.Width/2,bitmapCopy.Height/2);
					float scaleMount=ImageTools.CalcScaleFit(
						sizeCanvas: bitmapCopy.Size,
						sizeImage: new Size(_listMountItems[_idxSelectedInMount].Width,_listMountItems[_idxSelectedInMount].Height),
						degreesRotated: 0);//the mount item itself is not rotated
					g.ScaleTransform(scaleMount,scaleMount);
					//we are now at center of page/mount item and in mount scale 
					//Move from center of mount item to UL of mount item
					g.TranslateTransform(-_listMountItems[_idxSelectedInMount].Width/2,-_listMountItems[_idxSelectedInMount].Height/2);
					DrawMountOne(g,_idxSelectedInMount,translateToItemPos:false);
					g.SetClip(new Rectangle(0,0,_listMountItems[_idxSelectedInMount].Width,_listMountItems[_idxSelectedInMount].Height));
					//translate from UL of mount item to UL of mount
					g.TranslateTransform(-_listMountItems[_idxSelectedInMount].Xpos,-_listMountItems[_idxSelectedInMount].Ypos);
					DrawDrawings(0,g);
					ImageStore.SaveBitmap(bitmapCopy,saveFileDialog.FileName,quality:90);
				}
				else{
					//shouldn't be pdfs, etc in mounts, but just in case:
					//a trimmed video is written from its trim (IMG-TRIM)
					if(!ExportFile(_documentArrayShowing[_idxSelectedInMount],saveFileDialog.FileName,out trimNote)) {
						return;
					}
				}
				ShowExportDone();
				Def defDocCategory=Defs.GetDef(DefCat.ImageCats,_documentArrayShowing[_idxSelectedInMount].DocCategory);
				string logText="Document Exported: "+_documentArrayShowing[_idxSelectedInMount].FileName+trimNote+" within mount "
					+_mountShowing.Description+" with category "+defDocCategory?.ItemName+" to "+Path.GetDirectoryName(saveFileDialog.FileName);
				if(!AuditTrailLines.IsOn()) {//else told before the file was written
					SecurityLogs.MakeLogEntry(EnumPermType.ImageExport,PatientCur.PatNum,logText,_documentArrayShowing[_idxSelectedInMount].DocNum,
						_documentArrayShowing[_idxSelectedInMount].DateTStamp);
				}
				return;
			}
			if(IsMountShowing()){
				if(!Security.IsAuthorized(EnumPermType.ImageExport,_mountShowing.DateCreated)) {
					return;
				}
				if(doExportAsTiff) {
					MessageBox.Show(this,"Not available for mounts. Export will be jpg.");
					return;
				}
				SaveFileDialog saveFileDialog=new SaveFileDialog();
				saveFileDialog.Title="Export Mount";
				saveFileDialog.FileName= Documents.GenerateUniqueFileName(".jpg",PatientCur);//_documentShowing.FileName;
				saveFileDialog.DefaultExt=".jpg";
				if(_funcShowSaveDialog(saveFileDialog)!=DialogResult.OK) {
					return;
				}
				if(!SecurityAreaL.TrySave(() => AuditTrailLines.EnterBefore(new OpenPmsDentalBusiness.Api.ApiAuditLine { Kind="ImageExported",MountNum=_mountShowing.MountNum }))) {
					return;
				}
				Bitmap bitmapExport=new Bitmap(_mountShowing.Width,_mountShowing.Height);
				Graphics g=Graphics.FromImage(bitmapExport);
				g.TranslateTransform(bitmapExport.Width/2,bitmapExport.Height/2);//Center of image
				DrawMount(g);
				g.Dispose();
				try {
					PictureFile.Save(bitmapExport,saveFileDialog.FileName);
				}
				catch(Exception ex) {
					MessageBox.Show(Lan.g(this,"Unable to export file, May be in use")+": " + ex.Message);
					return;
				}
				bitmapExport.Dispose();
				ShowExportDone();
				Def defDocCategory=Defs.GetDef(DefCat.ImageCats,_mountShowing.DocCategory);
				string logText="Mount Exported: "+_mountShowing.Description+" with category "
					+defDocCategory?.ItemName+" to "+Path.GetDirectoryName(saveFileDialog.FileName);
				if(!AuditTrailLines.IsOn()) {//else told before the file was written
					SecurityLogs.MakeLogEntry(EnumPermType.ImageExport,PatientCur.PatNum,logText);
				}
				return;
			}
		}

		public void ToolBarFlip_Click(){
			if(IsDocumentShowing()) {
				if(!ImageSignaturePermissions.IsAuthorizedToEdit(GetDocumentShowing(0))) {
					return;
				}	
				Document documentOld=GetDocumentShowing(0).Copy();
				GetDocumentShowing(0).IsFlipped=!GetDocumentShowing(0).IsFlipped;
				//Document is always flipped and then rotated when drawn, but we want to flip it
				//horizontally no matter what orientation it's in right now
				//This helps with exactly these two situations.  I don't think anyone cares about 92 degrees, for example.
				if(GetDocumentShowing(0).DegreesRotated==90){
					GetDocumentShowing(0).DegreesRotated=270;
				}
				else if(GetDocumentShowing(0).DegreesRotated==270){
					GetDocumentShowing(0).DegreesRotated=90;
				}
				if(!SaveGesture(GetDocumentShowing(0),documentOld,DocumentGesture.Flip,-1,"flipped horizontally")) {
					return;
				}
			}
			if(IsMountItemSelected()){ 
				if(!ImageSignaturePermissions.IsAuthorizedToEdit(_documentArrayShowing[_idxSelectedInMount])) {
					return;
				}	
				Document documentOld=_documentArrayShowing[_idxSelectedInMount].Copy();
				_documentArrayShowing[_idxSelectedInMount].IsFlipped=!_documentArrayShowing[_idxSelectedInMount].IsFlipped;
				if(_documentArrayShowing[_idxSelectedInMount].DegreesRotated==90){
					_documentArrayShowing[_idxSelectedInMount].DegreesRotated=270;
				}
				else if(_documentArrayShowing[_idxSelectedInMount].DegreesRotated==270){
					_documentArrayShowing[_idxSelectedInMount].DegreesRotated=90;
				}
				if(!SaveGesture(_documentArrayShowing[_idxSelectedInMount],documentOld,DocumentGesture.Flip,_idxSelectedInMount,"flipped horizontally")) {
					return;
				}
			}
			ThumbnailRefresh();
			panelMain.Invalidate();
		}

		public void ToolBarImport_Click(object sender,EventArgs e){
			if(!Security.IsAuthorized(EnumPermType.ImageCreate)) {
				return;
			}
			//"Alternate" appended to hook name because "ToolBarImport_Click_Start" already exists in ToolBarImportSingle()
			if(Plugins.HookMethod(this,"ContrImages.ToolBarImport_Click_Start_Alternate",PatientCur)) {
				EventFillTree?.Invoke(this,true);
				return;
			}
			if(IsMountShowing()){
				ToolBarImportMount();
			}
			else{//including nothing selected
				ToolBarImportSingle();
			}
		}

		public void ToolBarInfo_Click(object sender,EventArgs e){
			if(IsMountItemSelected()){
				if(_documentArrayShowing[_idxSelectedInMount]==null){
					return;//silent fail is fine
				}
				FrmDocInfo frmDocInfo=new FrmDocInfo(PatientCur,_documentArrayShowing[_idxSelectedInMount]);
				frmDocInfo.IsMountItem=true;
				frmDocInfo.ActionOpenDocument=OpenDocumentInViewer;//IMG-DISP-2: the other image of a pair
				frmDocInfo.ShowDialog();
				LoadBitmap(_idxSelectedInMount,EnumLoadBitmapType.IdxAndRaw);
				panelMain.Invalidate();
				return;
			}
			if(IsMountShowing()) {
				FrmMountEdit frmMountEdit=new FrmMountEdit();
				frmMountEdit.MountCur=_mountShowing;
				frmMountEdit.TextMask=GetTextMask();
				frmMountEdit.ShowDialog();
				//Always reload because layout could have changed
				Cursor=Cursors.WaitCursor;//because it can take a few seconds to reload.
				EventFillTree?.Invoke(this,true);
				EventSelectTreeNode?.Invoke(this,null);
				Cursor=Cursors.Default;
				return;
			}
			if(IsDocumentShowing()) {
				FrmDocInfo frmDocInfo=new FrmDocInfo(PatientCur,GetDocumentShowing(0));
				frmDocInfo.ActionOpenDocument=OpenDocumentInViewer;//IMG-DISP-2: the other image of a pair
				frmDocInfo.ShowDialog();
				if(frmDocInfo.IsDialogCancel) {
					return;
				}
				EventFillTree?.Invoke(this,true);
			}
		}

		public void ToolBarTasks_Click(object sender,EventArgs e) {
			if(!IsDocumentShowing()) {
				return;
			}
			List<long> listTaskNums=null;
			if(!ImageSaveL.TryRead(() => listTaskNums=TaskAttachments.GeyManyByDocNum(GetDocumentShowing(0).DocNum).Select(x => x.TaskNum).ToList())) {
				return;
			}
			if(listTaskNums.IsNullOrEmpty()) {
				//No TaskNums found for the selected document. Pass null to FormTaskSearch to display no tasks.
				listTaskNums=null;
			}
			using FormTaskSearch formTaskSearch=new FormTaskSearch(listTaskNums);
			formTaskSearch.ShowDialog();
		}

		///<summary>Copy/paste that's entirely within OD will use PK of mount or doc in order to preserve windowing, rotation, crop etc.  Paste from outside OD prefers a bitmap.  If no bitmap, then it will use a filedrop which could include multiple files.</summary>
		public void ToolBarPaste_Click(object sender,EventArgs e){
			if(!Security.IsAuthorized(EnumPermType.ImageCreate)) {
				return;
			}
			IDataObject iDataObject=null;
			NodeTypeAndKey nodeTypeAndKey=null;
			string dbNameOrUriCopied="";
			try {
				iDataObject=Clipboard.GetDataObject();
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
				return;
			}
			if(iDataObject==null){
				MsgBox.Show(this,"Clipboard is empty.");
				return;
			}
			//Only the program's own format is read (NodeTypeAndKeyClipboard): no object of another program or format is deserialized.
			try {
				nodeTypeAndKey=NodeTypeAndKeyClipboard.GetData(iDataObject,out dbNameOrUriCopied);
			}
			catch(Exception ex) {//Bad data under the program's format from another program: no key, never an error out of the paste (lead fix at S3a-M2's merge).
				ex.DoNothing();
				nodeTypeAndKey=null;
			}
			string dbNameOrUri=GetPracticeForClipboard();
			if(dbNameOrUri==dbNameOrUriCopied && nodeTypeAndKey!=null){
				ToolBarPasteTypeAndKey(nodeTypeAndKey);
				ThumbnailRefresh();
				return;
			}
			Bitmap bitmapPaste=ODClipboard.GetImage();
			string[] stringArrayfileNames=null;
			if(bitmapPaste==null) {//if no bitmap on clipboard, try to get file names
				try {
					stringArrayfileNames=ODClipboard.GetFileDropList();
				}
				catch(Exception ex) {
					ex.DoNothing();//do nothing here, fileNames should remain null and a message box will show below if necessary
				}
			}
			if(bitmapPaste==null && stringArrayfileNames.IsNullOrEmpty()){
				MsgBox.Show(this,"No bitmap or file present on clipboard");
				return;
			}
			Cursor=Cursors.WaitCursor;
			if(IsMountShowing()){
				if(bitmapPaste!=null){
					if(_idxSelectedInMount==-1 || _documentArrayShowing[_idxSelectedInMount]!=null){
						Cursor=Cursors.Default;
						MessageBox.Show(Lan.g(this,"Please select an empty mount item, first."));
						return;
					}
					Document doc=null;
					try {
						doc=ImageStore.Import(bitmapPaste,GetCurrentCategory(),ImageType.Photo,PatientCur,actionFields:x => SetSlot(x,_listMountItems[_idxSelectedInMount]));//Makes log
					}
					catch(Exception ex) {
						Cursor=Cursors.Default;
						MessageBox.Show(ImagesInDatabase.GetTextNotSaved(ex,"",Lan.g(this,"Unable to paste bitmap: ")+ex.Message));
						return;
					}
					if(OpenPmsDentalBusiness.Bridges.Pearl.DoAutoUploadForImageCategory(doc.DocCategory)) {
						OpenPmsDentalBusiness.Bridges.Pearl pearl=OpenPmsDentalBusiness.Bridges.Pearl.SetupPearlForSendingSingle(PatientCur,doc,bitmapPaste,mountItem:_listMountItems[_idxSelectedInMount]);
						pearl?.SendOnThread();//Mount showing, importing single image
					}
					Cursor=Cursors.Default;
					EventSelectTreeNode?.Invoke(this,null);
				}
				else{//fileNames
					//fileDrop supports multiple files, and we don't care if they've selected a mount item.
					List<MountItem> listAvail=GetAvailSlots(stringArrayfileNames.Length);
					if(listAvail==null){
						MsgBox.Show("Not enough slots in the mount for the number of files selected.");
						Cursor=Cursors.Default;
						return;
					}
					for(int i=0;i<stringArrayfileNames.Length;i++) {
						Document doc=null;
						try {
							//fileName is full path
							if(CloudStorage.IsCloudStorage) {
								ProgressWin progressOD=new ProgressWin();
								progressOD.ActionMain=() => doc=ImageStore.Import(stringArrayfileNames[i],GetCurrentCategory(),PatientCur,actionFields:x => SetSlot(x,listAvail[i]));
								progressOD.ShowDialog();
								if(progressOD.IsCancelled){
									Cursor=Cursors.Default;
									return;//cleanup?
								}
							}
							else{
								doc=ImageStore.Import(stringArrayfileNames[i],GetCurrentCategory(),PatientCur,actionFields:x => SetSlot(x,listAvail[i]));//Makes log
							}
						}
						catch(Exception ex) {
							Cursor=Cursors.Default;
							MessageBox.Show(ImagesInDatabase.GetTextNotSaved(ex,stringArrayfileNames[i],Lan.g(this,"Unable to copy file, May be in use: ")+ex.Message+": "+stringArrayfileNames[i]));
							continue;
						}
						if(OpenPmsDentalBusiness.Bridges.Pearl.DoAutoUploadForImageCategory(doc.DocCategory)) {
							OpenPmsDentalBusiness.Bridges.Pearl pearl = OpenPmsDentalBusiness.Bridges.Pearl.SetupPearlForSendingSingle(PatientCur,doc,filePath:stringArrayfileNames[i],mountItem:listAvail[i]);
							pearl?.SendOnThread();//Mount showing, importing multiple images
						}
					}//for					
					Cursor=Cursors.Default;
					EventSelectTreeNode?.Invoke(this,null);
				}//end of filenames
				ThumbnailRefresh();
				return;
			}//mount
			//Everything below this line is for one or more documents not in a mount=============================================================================================
			//But we cannot test for this. Needs to work for cat selected, nothing selected, existing doc selected, etc.
			Document document=null;
			nodeTypeAndKey=null;
			if(bitmapPaste!=null){
				try {
					document=ImageStore.Import(bitmapPaste,GetCurrentCategory(),ImageType.Photo,PatientCur);//Makes log entry
				}
				catch(Exception ex) {
					Cursor=Cursors.Default;
					MessageBox.Show(ImagesInDatabase.GetTextNotSaved(ex,"",Lan.g(this,"Error saving document.")));
					return;
				}
				bool keepSelection=false;
				EventFillTree?.Invoke(this,keepSelection);
				EventSelectTreeNode?.Invoke(this,new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum));
				FrmDocInfo frmDocInfo = new FrmDocInfo(PatientCur,document,isDocCreate: true);
				frmDocInfo.ShowDialog();//some of the fields might get changed, but not the filename
				if(frmDocInfo.IsDialogCancel) {
					DeleteDocument(false,false,document);
				}
				else {
					if(document.ImgType==ImageType.Photo) {
						ODEvent.Fire(ODEventType.Patient,PatientCur);//Possibly updated the patient picture.
					}
					nodeTypeAndKey=new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum);
					SetDocumentShowing(0,document.Copy());
				}
				if(OpenPmsDentalBusiness.Bridges.Pearl.DoAutoUploadForImageCategory(document.DocCategory)) {
					OpenPmsDentalBusiness.Bridges.Pearl pearl=OpenPmsDentalBusiness.Bridges.Pearl.SetupPearlForSendingSingle(PatientCur,document,bitmapPaste);
					pearl?.SendOnThread();//Not mount, importing single image
				}
			}
			else{//files
				for(int i=0;i<stringArrayfileNames.Length;i++) {
					try {
						//fileNames contains full paths
						if(CloudStorage.IsCloudStorage) {
							//this will flicker because multiple progress bars.  Improve later.
							ProgressWin progressOD=new ProgressWin();
							progressOD.ActionMain=() => document=ImageStore.Import(stringArrayfileNames[i],GetCurrentCategory(),PatientCur);
							progressOD.ShowDialog();
							if(progressOD.IsCancelled){
								return;
							}
						}
						else{
							document=ImageStore.Import(stringArrayfileNames[i],GetCurrentCategory(),PatientCur);//Makes log
						}
					}
					catch(Exception ex) {
						MessageBox.Show(ImagesInDatabase.GetTextNotSaved(ex,stringArrayfileNames[i],Lan.g(this,"Unable to copy file, May be in use: ")+ex.Message+": "+stringArrayfileNames[i]));
						continue;
					}
					if(stringArrayfileNames.Length>1){
						//only show dialog if pasting in a single file. 
						//For multiple files, repeated dialogs is annoying. They can always edit after the fact.
						if(OpenPmsDentalBusiness.Bridges.Pearl.DoAutoUploadForImageCategory(document.DocCategory)) {
							OpenPmsDentalBusiness.Bridges.Pearl pearl=OpenPmsDentalBusiness.Bridges.Pearl.SetupPearlForSendingSingle(PatientCur,document,filePath:stringArrayfileNames[i]);
							pearl?.SendOnThread();//Not mount, importing single image as part of multiple (will repeat on loop)
						}
						nodeTypeAndKey=new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum);
						continue;
					}
					bool keepSelection=false;
					EventFillTree?.Invoke(this,keepSelection);
					EventSelectTreeNode?.Invoke(this,new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum));
					FrmDocInfo frmDocInfo=new FrmDocInfo(PatientCur,document,isDocCreate:true);
					frmDocInfo.ShowDialog();//some of the fields might get changed, but not the filename
					if(frmDocInfo.IsDialogCancel) {
						DeleteDocument(false,false,document);
					}
					else {
						if(document.ImgType==ImageType.Photo) {
							ODEvent.Fire(ODEventType.Patient,PatientCur);//Possibly updated the patient picture.
						}
						nodeTypeAndKey=new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum);
						//SetDocumentShowing(0,document.Copy());
					}
				}//for
			}//files
			//these two lines are needed in case they change the category
			EventFillTree?.Invoke(this,false);
			//Select the last successful document that was saved.
			EventSelectTreeNode?.Invoke(this,nodeTypeAndKey);
		}

		///<summary>This is used when pasting and a previous OD image was copied to the pinboard. BUGS-IMAGES 1: the copy keeps everything of the original but its signature (ImageTransfer), its drawings too unless it was copied without them.</summary>
		public void ToolBarPasteTypeAndKey(NodeTypeAndKey nodeTypeAndKey){
			//Always single item, not series.
			bool doCopyDrawings=!nodeTypeAndKey.IsWithoutDrawings;
			if(nodeTypeAndKey.NodeType==EnumImageNodeType.Document){//pasting from document
				if(IsMountShowing()){//into mount
					if(_idxSelectedInMount==-1 || _documentArrayShowing[_idxSelectedInMount]!=null){
						//Cursor=Cursors.Default;
						MessageBox.Show(Lan.g(this,"If pasting into a mount, please select an empty mount item, first."));
						return;
					}
				}
				Document documentOriginal=null;
				if(!ImageSaveL.TryRead(() => documentOriginal=ImageRecords.GetDocument(nodeTypeAndKey.PriKey,PatientCur.PatNum)??new Document())) {
					return;
				}
				//READS-IMAGES: whose it is, is all that a copy made by the API needs
				Patient patientOriginal=!IsReadThroughApi ? Patients.GetPat(documentOriginal.PatNum) : documentOriginal.PatNum==PatientCur.PatNum ? PatientCur : new Patient { PatNum=documentOriginal.PatNum };
				if(patientOriginal==null || patientOriginal.PatNum==0) {
					MsgBox.Show(this,"Cannot paste content, invalid patient attached to the copied content.");
					return;
				}
				//we could be pasting into the same patient or a different patient.
				Document document;
				try {
					document=ImageTransfer.CopyDocument(documentOriginal,patientOriginal,PatientCur,GetCurrentCategory(),
						IsMountShowing() ? _listMountItems[_idxSelectedInMount] : null,doCopyDrawings,x => MsgBox.Show(x));
				}
				catch(Exception ex) {
					FriendlyException.Show(Lan.g(this,"Cannot paste content.")+" "+ex.Message,ex);
					return;
				}
				if(IsMountShowing()){//into mount
					EventSelectTreeNode?.Invoke(this,new NodeTypeAndKey(EnumImageNodeType.Mount,_mountShowing.MountNum));
				}
				else{
					bool keepSelection=false;
					EventFillTree?.Invoke(this,keepSelection);
					EventSelectTreeNode?.Invoke(this,new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum));
					FrmDocInfo frmDocInfo = new FrmDocInfo(PatientCur,document,isDocCreate: true);
					frmDocInfo.ShowDialog();//some of the fields might get changed, but not the filename
					if(frmDocInfo.IsDialogCancel) {
						DeleteDocument(isVerbose:false,doSecurityCheck:false,document);
						//Refresh tree after cancelling paste
						EventFillTree?.Invoke(this,false);
						ClearObjects();
						SelectTreeNode2(null);
						panelMain.Invalidate();
						return;
					}
					else {
						nodeTypeAndKey=new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum);
						SetDocumentShowing(0,document.Copy());
						//these two lines are needed in case they change the category
						EventFillTree?.Invoke(this,true);
						EventSelectTreeNode?.Invoke(this,new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum));
					}
					//EventFillTree?.Invoke(this,false);
					//ClearObjects();
					//SelectTreeNode2(new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum));
				}
			}
			else if(nodeTypeAndKey.NodeType==EnumImageNodeType.Mount){
				Mount mountOriginal=null;
				if(!ImageSaveL.TryRead(() => mountOriginal=ImageRecords.GetMount(nodeTypeAndKey.PriKey,PatientCur.PatNum))) {
					return;
				}
				if(mountOriginal==null) {
					MsgBox.Show(this,"Cannot paste content.");
					return;
				}
				Mount mount;
				try {
					mount=ImageTransfer.CopyMount(mountOriginal,PatientCur,Defs.GetImageCategoryForNew(GetCurrentCategory()),doCopyDrawings,x => MsgBox.Show(x));
				}
				catch(Exception ex) {
					FriendlyException.Show(Lan.g(this,"Cannot paste content.")+" "+ex.Message,ex);
					return;
				}
				EventFillTree?.Invoke(this,false);
				EventSelectTreeNode?.Invoke(this,new NodeTypeAndKey(EnumImageNodeType.Mount,mount.MountNum));
			}
		}

		public void ToolBarRotateL_Click(){
			if(IsDocumentShowing()) {
				if(!ImageSignaturePermissions.IsAuthorizedToEdit(GetDocumentShowing(0))) {
					return;
				}	
				if(GetDocumentShowing(0).CropW>0
					&& (GetDocumentShowing(0).CropX!=0 || GetDocumentShowing(0).CropY!=0))//but if cropped and centered,then we do allow rotate.
				{
					MsgBox.Show(this,"Remove crop before attempting to change rotation.");
					return;
				}
				Document documentOld=GetDocumentShowing(0).Copy();
				GetDocumentShowing(0).DegreesRotated-=90;
				while(GetDocumentShowing(0).DegreesRotated<0) {
					GetDocumentShowing(0).DegreesRotated+=360;
				}
				if(!SaveGesture(GetDocumentShowing(0),documentOld,DocumentGesture.RotateLeft,-1,"rotated left 90 degrees")) {
					return;
				}
				SetZoomSliderToFit();
			}
			if(IsMountItemSelected()) {
				if(!ImageSignaturePermissions.IsAuthorizedToEdit(_documentArrayShowing[_idxSelectedInMount])) {
					return;
				}
				if(_documentArrayShowing[_idxSelectedInMount].CropW>0
					&& (_documentArrayShowing[_idxSelectedInMount].CropX!=0 || _documentArrayShowing[_idxSelectedInMount].CropY!=0))
				{
					MsgBox.Show(this,"Remove crop before attempting to change rotation.");
					return;
				}
				Document documentOld=_documentArrayShowing[_idxSelectedInMount].Copy();
				if(_documentArrayShowing[_idxSelectedInMount].CropW != 0){
					//x and y are zero, and we will leave them alone
					//just swap the width and height
					int w=_documentArrayShowing[_idxSelectedInMount].CropH;
					_documentArrayShowing[_idxSelectedInMount].CropH=_documentArrayShowing[_idxSelectedInMount].CropW;
					_documentArrayShowing[_idxSelectedInMount].CropW=w;
				}
				_documentArrayShowing[_idxSelectedInMount].DegreesRotated-=90;
				while(_documentArrayShowing[_idxSelectedInMount].DegreesRotated<0) {
					_documentArrayShowing[_idxSelectedInMount].DegreesRotated+=360;
				}
				if(!SaveGesture(_documentArrayShowing[_idxSelectedInMount],documentOld,DocumentGesture.RotateLeft,_idxSelectedInMount,"rotated left 90 degrees")) {
					return;
				}
				//probably not necessary with existing crop because scale hasn't changed.
				LoadBitmap(_idxSelectedInMount,EnumLoadBitmapType.IdxAndRaw);
			}
			ThumbnailRefresh();
			panelMain.Invalidate();
		}

		public void ToolBarRotateR_Click(){
			if(IsDocumentShowing()) {
				if(!ImageSignaturePermissions.IsAuthorizedToEdit(GetDocumentShowing(0))) {
					return;
				}
				if(GetDocumentShowing(0).CropW>0
					&& (GetDocumentShowing(0).CropX!=0 || GetDocumentShowing(0).CropY!=0))//but if cropped and centered,then we do allow rotate.
				{
					MsgBox.Show(this,"Remove crop before attempting to change rotation.");
					return;
				}
				Document documentOld=GetDocumentShowing(0).Copy();
				GetDocumentShowing(0).DegreesRotated+=90;
				GetDocumentShowing(0).DegreesRotated%=360;
				if(!SaveGesture(GetDocumentShowing(0),documentOld,DocumentGesture.RotateRight,-1,"rotated right 90 degrees")) {
					return;
				}
				SetZoomSliderToFit();
			}
			if(IsMountItemSelected()) {
				if(!ImageSignaturePermissions.IsAuthorizedToEdit(_documentArrayShowing[_idxSelectedInMount])) {
					return;
				}	
				if(_documentArrayShowing[_idxSelectedInMount].CropW>0
					&& (_documentArrayShowing[_idxSelectedInMount].CropX!=0 || _documentArrayShowing[_idxSelectedInMount].CropY!=0))
				{
					MsgBox.Show(this,"Remove crop before attempting to change rotation.");
					return;
				}
				Document documentOld=_documentArrayShowing[_idxSelectedInMount].Copy();
				if(_documentArrayShowing[_idxSelectedInMount].CropW != 0){
					//x and y are zero, and we will leave them alone
					//just swap the width and height
					int w=_documentArrayShowing[_idxSelectedInMount].CropH;
					_documentArrayShowing[_idxSelectedInMount].CropH=_documentArrayShowing[_idxSelectedInMount].CropW;
					_documentArrayShowing[_idxSelectedInMount].CropW=w;
				}
				_documentArrayShowing[_idxSelectedInMount].DegreesRotated+=90;
				_documentArrayShowing[_idxSelectedInMount].DegreesRotated%=360;
				if(!SaveGesture(_documentArrayShowing[_idxSelectedInMount],documentOld,DocumentGesture.RotateRight,_idxSelectedInMount,"rotated right 90 degrees")) {
					return;
				}
				LoadBitmap(_idxSelectedInMount,EnumLoadBitmapType.IdxAndRaw);
			}
			ThumbnailRefresh();
			panelMain.Invalidate();
		}

		public void ToolBarRotate180_Click(){
			if(IsDocumentShowing()){
				if(!ImageSignaturePermissions.IsAuthorizedToEdit(GetDocumentShowing(0))) {
					return;
				}
				if(GetDocumentShowing(0).CropW>0
					&& (GetDocumentShowing(0).CropX!=0 || GetDocumentShowing(0).CropY!=0))//but if cropped and centered,then we do allow rotate.
				{
					MsgBox.Show(this,"Remove crop before attempting to change rotation.");
					return;
				}
				Document documentOld=GetDocumentShowing(0).Copy();
				if(GetDocumentShowing(0).DegreesRotated>=180){
					GetDocumentShowing(0).DegreesRotated-=180;
				}
				else{
					GetDocumentShowing(0).DegreesRotated+=180;
				}
				if(!SaveGesture(GetDocumentShowing(0),documentOld,DocumentGesture.Rotate180,-1,"rotated 180 degrees")) {
					return;
				}
				SetZoomSliderToFit();
			}
			if(IsMountItemSelected()) {
				if(!ImageSignaturePermissions.IsAuthorizedToEdit(_documentArrayShowing[_idxSelectedInMount])) {
					return;
				}	
				if(_documentArrayShowing[_idxSelectedInMount].CropW>0
					&& (_documentArrayShowing[_idxSelectedInMount].CropX!=0 || _documentArrayShowing[_idxSelectedInMount].CropY!=0))
				{
					MsgBox.Show(this,"Remove crop before attempting to change rotation.");
					return;
				}
				Document documentOld=_documentArrayShowing[_idxSelectedInMount].Copy();
				if(_documentArrayShowing[_idxSelectedInMount].DegreesRotated>=180){
					_documentArrayShowing[_idxSelectedInMount].DegreesRotated-=180;
				}
				else{
					_documentArrayShowing[_idxSelectedInMount].DegreesRotated+=180;
				}
				if(!SaveGesture(_documentArrayShowing[_idxSelectedInMount],documentOld,DocumentGesture.Rotate180,_idxSelectedInMount,"rotated 180 degrees")) {
					return;
				}
				//LoadBitmap(_idxSelectedInMount,EnumLoadBitmapType.IdxAndRaw);//no change to scale
			}
			ThumbnailRefresh();
			panelMain.Invalidate();
		}

		public void ToolBarSize_Click(){
			if(IsDocumentShowing()){
				if(!ImageSignaturePermissions.IsAuthorizedToEdit(_documentArrayShowing[0])) {
					return;
				}	
				if(GetDocumentShowing(0)==null){
					return;
				}
				FrmDocumentSize frmDocumentSize=new FrmDocumentSize();
				frmDocumentSize.DocumentCur=GetDocumentShowing(0);
				if(_bitmapDicomRaw!=null) {
					frmDocumentSize.SizeRaw=new Size(_bitmapDicomRaw.Width,_bitmapDicomRaw.Height);
				}
				else {
					frmDocumentSize.SizeRaw=_bitmapRaw.Size;
				}
				frmDocumentSize.ShowDialog();
				////the form will change DocumentCur and save it
				if(frmDocumentSize.IsDialogOK) {
					EventFillTree?.Invoke(this,true);
					EventSelectTreeNode?.Invoke(this,null);
					if(!ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: else the API logged the window's save
						Def defDocCategory=Defs.GetDef(DefCat.ImageCats,_documentArrayShowing[0].DocCategory);
						string logText="Document Edited: "+_documentArrayShowing[0].FileName+" with category "
							+defDocCategory?.ItemName+" was adjusted using the Size button";
						SecurityLogs.MakeLogEntry(EnumPermType.ImageEdit,PatientCur.PatNum,logText);
						ImageSignaturePermissions.LogSignedImageEdited(_documentArrayShowing[0],"was adjusted using the Size button");//24.4
					}
				}
			}
			if(IsMountItemSelected()){
				if(!ImageSignaturePermissions.IsAuthorizedToEdit(_documentArrayShowing[_idxSelectedInMount])) {
					return;
				}	
				if(_documentArrayShowing[_idxSelectedInMount]==null){
					return;
				}
				Document documentOld=_documentArrayShowing[_idxSelectedInMount].Copy();
				FrmDocumentSizeMount frmDocumentSizeMount=new FrmDocumentSizeMount();
				frmDocumentSizeMount.DocumentCur=_documentArrayShowing[_idxSelectedInMount];
				frmDocumentSizeMount.SizeRaw=_bitmapArrayShowing[_idxSelectedInMount].Size;
				frmDocumentSizeMount.SizeMount=new Size(_listMountItems[_idxSelectedInMount].Width,_listMountItems[_idxSelectedInMount].Height);
				frmDocumentSizeMount.ShowDialog();
				//the form will change DocumentCur and save it
				if(frmDocumentSizeMount.IsDialogOK){
					MoveFindings(documentOld,_idxSelectedInMount,_idxSelectedInMount);
					LoadBitmap(_idxSelectedInMount,EnumLoadBitmapType.IdxAndRaw);
					if(!ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES
						Def defDocCategory=Defs.GetDef(DefCat.ImageCats,_documentArrayShowing[_idxSelectedInMount].DocCategory);
						string logText="Document Edited: "+_documentArrayShowing[_idxSelectedInMount].FileName+" within mount "
							+_mountShowing.Description+" with category "+defDocCategory?.ItemName+" was adjusted using the Size button";
						SecurityLogs.MakeLogEntry(EnumPermType.ImageEdit,PatientCur.PatNum,logText);
						ImageSignaturePermissions.LogSignedImageEdited(_documentArrayShowing[_idxSelectedInMount],"was adjusted using the Size button");//24.4
					}
				}
			}
			ThumbnailRefresh();
			panelMain.Invalidate();
			//ignore mount without selected item because the button shouldn't be enabled
		}

		public void ToolBarZoomOne_Click(){
			if(_idxSelectedInMount==-1){
				return;
			}
			_pointTranslation=new Point(
				_mountShowing.Width/2-_listMountItems[_idxSelectedInMount].Xpos-_listMountItems[_idxSelectedInMount].Width/2,
				_mountShowing.Height/2-_listMountItems[_idxSelectedInMount].Ypos-_listMountItems[_idxSelectedInMount].Height/2);
			int oldZoom=ZoomSliderValue;
			float newZoom=ImageTools.CalcScaleFit(new Size(panelMain.Width,panelMain.Height),
				new Size(_listMountItems[_idxSelectedInMount].Width,_listMountItems[_idxSelectedInMount].Height),0);
			int intZoom=(int)(newZoom*95);//convert from fraction to percent and fit in bounds with some padding
			EventZoomSliderSetValueAndMax?.Invoke(this,intZoom);
			ZoomSliderValue=intZoom;
			panelMain.Invalidate();
		}

		public void ResetTranslation(){
			_pointTranslation=new Point(0,0);
			panelMain.Invalidate();
		}
		#endregion Methods - Public

		#region Methods - Event Handlers
		private void ControlImageDisplay_KeyDown(object sender,KeyEventArgs e) {
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			//There's another keyDown event in FormImageFloat
			if(e.KeyCode==Keys.Escape){
				if(_isLineStarted){
					_listImageDraws.RemoveAt(_listImageDraws.Count-1);
					_isLineStarted=false;
					_listPointFsDrawing.Clear();
					panelMain.Invalidate();
					_isMouseDownPanel=false;//no necessary
				}
			}
			if(e.KeyCode==Keys.ShiftKey){
				//this is also triggered from Parent_KeyDown in case this window does not have focus
				Point pointInPanel=panelMain.PointToClient(Control.MousePosition);
				MouseEventArgs mouseEventArgs=new MouseEventArgs(MouseButtons.Left,1,pointInPanel.X,pointInPanel.Y,0);
				panelMain_MouseMove(this,mouseEventArgs);//to trigger the minus sign
			}
		}

		private void ControlImageDisplay_KeyUp(object sender,KeyEventArgs e) {
			if(e.KeyCode==Keys.ShiftKey){
				Point pointInPanel=panelMain.PointToClient(Control.MousePosition);
				MouseEventArgs mouseEventArgs=new MouseEventArgs(MouseButtons.Left,1,pointInPanel.X,pointInPanel.Y,0);
				panelMain_MouseMove(this,mouseEventArgs);//to trigger the minus sign to go away
			}
		}

		///<summary>FB-1: Retake X-ray... shows only on a mount slot with an image, and not from the Chart module's image window.</summary>
		private void menuPanelMain_OpeningRetake(object sender,CancelEventArgs e) {
			if(IsLoadingPictures){
				e.Cancel=true;//its commands work on the pictures
				return;
			}
			_menuItemRetake.Visible=!DidLaunchFromChartModule && IsMountShowing() && _idxSelectedInMount>-1
				&& _idxSelectedInMount<_listMountItems.Count && _listMountItems[_idxSelectedInMount].ItemOrder>0
				&& _documentArrayShowing[_idxSelectedInMount]!=null;
			//FB-2b-2: shown always, disabled with the reason when it does not apply.
			string reasonSingle="";
			string reasonSplit="";
			if(DidLaunchFromChartModule){
				reasonSingle=reasonSplit="Use the Imaging module to change a mount.";
			}
			else if(!IsMountShowing()){
				reasonSingle=reasonSplit="Only for an image in a mount.";
			}
			else{
				bool isSlotWithImage=_idxSelectedInMount>-1 && _idxSelectedInMount<_listMountItems.Count && _documentArrayShowing[_idxSelectedInMount]!=null;
				if(!isSlotWithImage){
					reasonSingle="Select an image in the mount first.";
				}
				if(_idxSelectedInMount>-1){
					reasonSplit="Click outside the slots first: Split takes every image out of the mount.";
				}
				else if(_documentArrayShowing==null || _documentArrayShowing.All(x => x==null)){
					reasonSplit="The mount holds no image.";
				}
			}
			_menuItemSaveSingle.Enabled=reasonSingle=="";
			_menuItemSaveSingle.ToolTipText=reasonSingle;
			_menuItemSplit.Enabled=reasonSplit=="";
			_menuItemSplit.ToolTipText=reasonSplit;
		}

		private void menuPanelMain_Click(object sender,System.EventArgs e) {
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			if(GetSelectedType()==EnumImageNodeType.None){
				return;//Probably the user has no patient or tree object selected
			}
			//By menu item rather than by position, so inserting an item does not shift the others.
			ToolStripMenuItem menuItem=(ToolStripMenuItem)sender;
			if(menuItem==menuItemCopy) {
				ToolBarCopy_Click(this,new EventArgs());
			}
			else if(menuItem==menuItemCopyWithoutDrawings) {
				ToolBarCopyWithoutDrawings_Click(this,new EventArgs());
			}
			else if(menuItem==menuItemPaste) {
				ToolBarPaste_Click(this,new EventArgs());
			}
			else if(menuItem==menuItemFlipHoriz) {
				ToolBarFlip_Click();
			}
			else if(menuItem==menuItemRotateLeft) {
				ToolBarRotateL_Click();
			}
			else if(menuItem==menuItemRotateRight) {
				ToolBarRotateR_Click();
			}
			else if(menuItem==menuItemRotate180) {
				ToolBarRotate180_Click();
			}
			else if(menuItem==menuItemDelete) {
				ToolBarDelete_Click(this,new EventArgs());
			}
			else if(menuItem==_menuItemRetake) {
				if(IsMountShowing() && _idxSelectedInMount>-1) {
					int idxRetake=_idxSelectedInMount;
					BeginInvoke(new Action(() => EventRetakeRequested?.Invoke(this,idxRetake)));//after the menu has closed
				}
			}
			else if(menuItem==menuItemInfo) {
				ToolBarInfo_Click(this,new EventArgs());
			}
			else if(menuItem==_menuItemTeeth) {
				ToolBarTeeth_Click();
			}
			else if(menuItem==menuItemTasks) {
				ToolBarTasks_Click(this,new EventArgs());
			}
			else if(menuItem==_menuItemSaveSingle) {
				if(IsMountShowing() && _idxSelectedInMount>-1) {
					int idxSingle=_idxSelectedInMount;
					BeginInvoke(new Action(() => EventSaveAsSingleRequested?.Invoke(this,idxSingle)));//after the menu has closed
				}
			}
			else if(menuItem==_menuItemSplit) {
				if(IsMountShowing()) {
					BeginInvoke(new Action(() => EventSplitRequested?.Invoke(this,EventArgs.Empty)));
				}
			}
		}

		private void panelMain_DragEnter(object sender,DragEventArgs e) {
			//WARNING: this will not fire if debugging while VS is in Admin mode
			if(IsMountShowing()){
				if(e.Data.GetDataPresent(DataFormats.FileDrop)){
					e.Effect=DragDropEffects.Copy;
				}
			}
			//ignore any other data
			//maybe pay attention to images later?  Although I don't know how you would drag an image in.
		}

		private void panelMain_DragDrop(object sender,DragEventArgs e) {
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			if(!IsMountShowing()){
				return;
			}
			if(!e.Data.GetDataPresent(DataFormats.FileDrop)) {
				return;
			}
			string[] stringArrayFiles=(string[])e.Data.GetData(DataFormats.FileDrop);
			if(stringArrayFiles.Length==0){
				return;
			}
			Point pointOver=panelMain.PointToClient(new Point(e.X,e.Y));
			_idxSelectedInMount=HitTestInMount(pointOver.X,pointOver.Y);
			List<MountItem> listMountItemsAvail=GetAvailSlots(stringArrayFiles.Length);
			if(listMountItemsAvail==null){
				MsgBox.Show(this,"Not enough slots in the mount for the number of files selected.");
				return;
			}
			for(int i=0;i<stringArrayFiles.Length;i++) {
				if(!ImageStore.HasImageExtension(stringArrayFiles[i])){
					MsgBox.Show(stringArrayFiles[i]+" "+Lan.g(this,"cannot be imported because it's not an image."));
					return;
				}
			}
			Document document=null;
			for(int i=0;i<stringArrayFiles.Length;i++) {
				try {
					//stringArrayFiles contains full paths
					if(CloudStorage.IsCloudStorage) {
						//this will flicker because multiple progress bars.  Improve later.
						ProgressWin progressOD=new ProgressWin();
						progressOD.ActionMain=() => document=ImageStore.Import(stringArrayFiles[i],GetCurrentCategory(),PatientCur,actionFields:x => SetSlot(x,listMountItemsAvail[i]),documentOrigin:DocumentOrigin.MountDrop);
						progressOD.ShowDialog();
						if(progressOD.IsCancelled){
							return;
						}
					}
					else{
						document=ImageStore.Import(stringArrayFiles[i],GetCurrentCategory(),PatientCur,actionFields:x => SetSlot(x,listMountItemsAvail[i]),documentOrigin:DocumentOrigin.MountDrop);//Makes log
					}
				}
				catch(Exception ex) {
					MessageBox.Show(ImagesInDatabase.GetTextNotSaved(ex,stringArrayFiles[i],Lan.g(this,"Unable to copy file, May be in use: ")+ex.Message+": "+stringArrayFiles[i]));
					continue;
				}
				if(OpenPmsDentalBusiness.Bridges.Pearl.DoAutoUploadForImageCategory(document.DocCategory)) {
					OpenPmsDentalBusiness.Bridges.Pearl pearl=OpenPmsDentalBusiness.Bridges.Pearl.SetupPearlForSendingSingle(PatientCur,document,filePath:stringArrayFiles[i],mountItem:listMountItemsAvail[i]);
					pearl?.SendOnThread();
				}
			}//for
			EventSelectTreeNode?.Invoke(this,null);
		}

		private void panelMain_MouseDoubleClick(object sender,MouseEventArgs e) {
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			if(_drawMode==EnumDrawMode.Text){
				if(_idxTextMouseDown==-1 || !IsAuthorizedToDraw()){
					return;
				}
				//double click inside existing text
				FrmImageDrawEdit frmImageDrawEdit=new FrmImageDrawEdit();
				frmImageDrawEdit.ImageDrawCur=_listImageDraws[_idxTextMouseDown];
				frmImageDrawEdit.TextMask=GetTextMask();
				frmImageDrawEdit.ZoomVal=ZoomSliderValue;
				if(IsBitmapShowing()){
					frmImageDrawEdit.SizeBitmap.Width=GetBitmapShowing(0).Size.Width;
					frmImageDrawEdit.SizeBitmap.Height=GetBitmapShowing(0).Size.Height;
				}
				else if(IsMountShowing()){
					frmImageDrawEdit.SizeBitmap=new System.Windows.Size(_mountShowing.Width,_mountShowing.Height);
				}
				//else should not happen 
				frmImageDrawEdit.ShowDialog();
				if(frmImageDrawEdit.IsDialogOK){
					RefreshDrawsAfter(frmImageDrawEdit);
					//if(formImageDrawEdit.WasDeleted){//could work, but not standard pattern
					//	_listImageDraws.RemoveAt(_idxTextSelected);
					//}
				}
				_idxTextMouseDown=-1;
				panelMain.Invalidate();
				return;
			}
			//From here down is an ordinary double-click. On an image it opens the image viewer window, never Item Info (owner, 2026-11-22).
			//Item Info stays on the Info button, the right-click menu and Alt+Enter; Info with no mount item selected edits the mount.
			if(e.Button!=MouseButtons.Left){
				return;
			}
			if(IsMountShowing()){
				//The slot under the pointer, not the selection: in the drawing modes a click does not change the selection.
				int idxHit=HitTestInMount(e.X,e.Y);
				if(idxHit>-1){
					//An empty slot does nothing.
					if(GetViewerIndexes().Contains(idxHit)){
						EventViewerRequested?.Invoke(this,idxHit);
					}
					return;
				}
				if(_idxSelectedInMount==-1){
					int idx=HitTestInMount(e.X,e.Y,includeText:true);
					if(idx>-1){//double clicked on text
						//As Layout, the other way to it, does (owner, 2026-12-27).
						if(!ImageSignaturePermissions.IsAuthorizedToEditMount(_mountShowing,GetDocumentsForPermission())){
							return;
						}
						FrmMountItemEdit frmMountItemEdit=new FrmMountItemEdit();
						frmMountItemEdit.MountItemCur=_listMountItems[idx];
						frmMountItemEdit.TextMask=GetTextMask();
						frmMountItemEdit.ShowDialog();
						if(frmMountItemEdit.IsMountGone){
							EventFillTree?.Invoke(this,true);
						}
						if(frmMountItemEdit.IsDialogOK){
							panelMain.Invalidate();
						}
					}
				}
				//A double-click on the mount's background does nothing.
				return;
			}
			if(IsBitmapShowing()){
				EventViewerRequested?.Invoke(this,0);
			}
		}

		///<summary>Alt+Enter opens Item Info, as the Info button does, now that a double-click opens the image viewer window.</summary>
		protected override bool ProcessCmdKey(ref Message msg,Keys keyData) {
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			if(IsLoadingPictures){
				return base.ProcessCmdKey(ref msg,keyData);
			}
			if(keyData==(Keys.Alt|Keys.Enter)){
				ToolBarInfo_Click(this,EventArgs.Empty);
				return true;
			}
			if(keyData==Keys.T && GetTeethIdx()>-1){
				ToolBarTeeth_Click();
				return true;
			}
			if(keyData==Keys.A && GetTeethIdx()>-1){
				EventEnhanceRequested?.Invoke(this,GetTeethIdx());
				return true;
			}
			//IMG-P3c, the viewing aids: M cycles the magnifier (2x, 4x, off), S the spot enhancer, O the selected image's original.
			if(keyData==Keys.M && (IsDocumentShowing() || IsMountShowing())){
				_magnifierZoom=_magnifierZoom==0 ? 2 : (_magnifierZoom==2 ? 4 : 0);
				panelMain.Invalidate();
				return true;
			}
			if(keyData==Keys.S && (IsDocumentShowing() || IsMountShowing())){
				_isSpotEnhance=!_isSpotEnhance;
				panelMain.Invalidate();
				return true;
			}
			if(keyData==Keys.O && GetTeethIdx()>-1){
				SetShowingOriginal(!_isShowingOriginal);
				return true;
			}
			if((keyData==(Keys.Control|Keys.Z) || keyData==(Keys.Control|Keys.Y)) && FuncCanUndo!=null && FuncCanUndo()){
				EventUndoRequested?.Invoke(this,keyData==(Keys.Control|Keys.Y));
				return true;
			}
			return base.ProcessCmdKey(ref msg,keyData);
		}

		private void panelMain_MouseDown(object sender, MouseEventArgs e){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			//int idxT=HitTestText(e.Location);
			//PointF pointF=ControlPointToBitmapPointF(e.Location);
			//MsgBox.Show(idxT.ToString());
			//return;
			EventGotODFocus?.Invoke(this,new EventArgs());
			if(_isShowingOriginal){
				SetShowingOriginal(false);//IMG-P3c: a click can select another image
			}
			EndRightDrag();//another button during a right-drag ends it (saved), and the menu comes back
			_isRightDown=e.Button==MouseButtons.Right;
			_isRightDragging=false;
			_pointRightDown=e.Location;
			if(IsDocumentShowing() && _cropPanAdj==EnumCropPanAdj.Crop) {
				if(!ImageSignaturePermissions.IsAuthorizedToEdit(_documentArrayShowing[0])) {
					return;
				}
			}
			for(int i=0;i<menuPanelMain.Items.Count;i++) {
				//If no document or mount selected, context menu will not be visible
				if(IsDocumentShowing() || IsMountShowing()) {
					//Disable these context menu items when opening this from the chart module
					if(DidLaunchFromChartModule && ListTools.In(menuPanelMain.Items[i],menuItemDelete,menuItemPaste)) {
						menuPanelMain.Items[i].Visible=false;
					}
					else {
						menuPanelMain.Items[i].Visible=true;
					}
				}
				else{ 
					menuPanelMain.Items[i].Visible=false;//if no menu items visible, menu won't even show
				}
			}
			if(!IsDocumentShowing() && !IsMountShowing()) {
				return;
			}
			if(IsLoadingPictures && (e.Button!=MouseButtons.Left || _drawMode!=EnumDrawMode.None || _cropPanAdj!=EnumCropPanAdj.Pan)) {
				return;//until the pictures are there: move the view and select, nothing that works on a picture
			}
			if(_drawMode!=EnumDrawMode.None && !IsAuthorizedToDraw(suppressMessage:e.Button==MouseButtons.Right)){//a right-click opens the menu
				//Every drawing is added, changed or deleted by a mouse down (or what follows it), so this one check covers all the tools.
				return;
			}
			_pointMouseDown=e.Location;  
			_isMouseDownPanel=true;
			_dateTimeMouseDownPanel=DateTime.Now;
			_pointTranslationOld=_pointTranslation;
			_idxPanDragFrom=-1;
			_isPanSlotDragging=false;
			if(e.Button==MouseButtons.Left && _drawMode==EnumDrawMode.None && _cropPanAdj==EnumCropPanAdj.Pan && IsMountShowing()){
				int idxHit=HitTestInMount(e.X,e.Y);
				if(idxHit>-1 && _documentArrayShowing[idxHit]!=null && _bitmapArrayShowing[idxHit]!=null){
					_idxPanDragFrom=idxHit;//FB-1: a drag from here moves the image between slots
				}
			}
			if(_drawMode==EnumDrawMode.Text){
				Point pointCursorInBitmap=ControlPointToBitmapPoint(e.Location);
				int idxText=HitTestText(e.Location);
				if(idxText!=-1){
					//mouse down inside existing text
					_pointTextOriginal=_listImageDraws[idxText].GetTextPoint();
					_idxTextMouseDown=idxText;
					//panelMain.Invalidate();
					//mouse down on an existing text item
					//We've already set our variables. Nothing left to do here.
					return;
				}
				//mouse down on an empty spot
				if(!IsMountShowing() && !IsBitmapShowing()){
					//Maybe this is a pdf or something.
					return;
				}
				//The dialog needs to come up now, but that will happen before the mouse up.
				//Here's how we handle that:
				_isMouseDownPanel=false;
				FrmImageDrawEdit frmImageDrawEdit=new FrmImageDrawEdit();
				frmImageDrawEdit.ImageDrawCur=new ImageDraw();
				//Point pointLoc=new Point();
				frmImageDrawEdit.ImageDrawCur.SetLocAndText(pointCursorInBitmap,"");
				float fontSizeApparent=8;
				frmImageDrawEdit.ImageDrawCur.FontSize=fontSizeApparent/(float)ZoomSliderValue*100f*LayoutManager.ScaleMyFont();
				frmImageDrawEdit.ZoomVal=ZoomSliderValue;
				if(IsMountShowing()){
					frmImageDrawEdit.ImageDrawCur.ColorBack=GetMountShowing().ColorBack;
				}
				else{
					frmImageDrawEdit.ImageDrawCur.ColorBack=Color.White;
				}
				frmImageDrawEdit.ImageDrawCur.ColorDraw=ColorFore;
				frmImageDrawEdit.ImageDrawCur.ColorBack=ColorTextBack;//can be transparent
				frmImageDrawEdit.ImageDrawCur.IsNew=true;
				if(IsBitmapShowing()){
					frmImageDrawEdit.ImageDrawCur.DocNum=GetDocumentShowing(0).DocNum;
					frmImageDrawEdit.SizeBitmap.Width=GetBitmapShowing(0).Size.Width;
					frmImageDrawEdit.SizeBitmap.Height=GetBitmapShowing(0).Size.Height;
				}
				if(IsMountShowing()){
					frmImageDrawEdit.ImageDrawCur.MountNum=_mountShowing.MountNum;
					frmImageDrawEdit.SizeBitmap=new System.Windows.Size(_mountShowing.Width,_mountShowing.Height);

				}
				frmImageDrawEdit.ShowDialog();
				if(frmImageDrawEdit.IsDialogOK){
					RefreshDrawsAfter(frmImageDrawEdit);
					//formImageDrawEdit.ImageDrawCur.IsNew=false;
					//_listImageDraws.Add(formImageDrawEdit.ImageDrawCur);//this could work, but not standard pattern
					panelMain.Invalidate();
				}
				return;
			}
			if(_drawMode==EnumDrawMode.Pen){
				PointF pointFPenInBitmap=ControlPointToBitmapPointF(e.Location);
				_listPointFsDrawing.Add(pointFPenInBitmap);
				ImageDraw imageDraw=new ImageDraw();
				imageDraw.DrawType=ImageDrawType.Pen;
				if(IsBitmapShowing()){
					imageDraw.DocNum=GetDocumentShowing(0).DocNum;
				}
				if(IsMountShowing()){
					imageDraw.MountNum=GetMountShowing().MountNum;
				}
				imageDraw.ColorDraw=ColorFore;
				imageDraw.SetDrawingSegment(_listPointFsDrawing);
				//Gets inserted on MouseUp
				_listImageDraws.Add(imageDraw);
				return;
			}
			if(_drawMode==EnumDrawMode.Line){
				PointF pointFPenInBitmap=ControlPointToBitmapPointF(e.Location);
				if(_isLineStarted){//if this is the second click to finish a line that was already started.
					if(_idxImageDraw==-1) {
						return;
					}
					if(_isLineExtending){
						ImageDraws.Update(_listImageDraws[_idxImageDraw]);
					}
					else{
						ImageDraws.Insert(_listImageDraws[_idxImageDraw]);
					}
					_isLineStarted=false;
					_listPointFsDrawing.Clear();
					_idxImageDraw=-1;
					_isLineExtending=false;
					panelMain.Invalidate();
					return;
				}
				//First click (or drag) from here down.
				//Determine whether they are adding to an existing line.
				float testRadius=3f/(float)ZoomSliderValue*100f;//so the test radius appears the same to the user, regardless of zoom
				for(int i=0;i<_listImageDraws.Count;i++){
					if(_listImageDraws[i].DrawType!=ImageDrawType.Line || !IsDrawingShownAt(_listImageDraws[i],pointFPenInBitmap)){
						continue;
					}
					List<PointF> listPointFs=_listImageDraws[i].GetPoints();
					//Only test the last point. Not allowed to extend from any other point.
					float dist=(float)Math.Sqrt(Math.Pow(pointFPenInBitmap.X-listPointFs[listPointFs.Count-1].X,2)+Math.Pow(pointFPenInBitmap.Y-listPointFs[listPointFs.Count-1].Y,2));
					if(dist>testRadius){
						continue;
					}
					_isLineExtending=true;
					_idxImageDraw=i;
					_listPointFsDrawing=listPointFs;
					_listPointFsDrawing.Add(pointFPenInBitmap);//This is the new point that will be manipulated as we move.
					//imageDraw.SetDrawingSegment(_listPointFsDrawing);//not needed.
					_isLineStarted=true;
					return;
				}
				_isLineExtending=false;
				_listPointFsDrawing.Add(pointFPenInBitmap);
				//add the same point a second time.  This second one is the one that will be manipulated as we move.
				_listPointFsDrawing.Add(pointFPenInBitmap);
				ImageDraw imageDraw=new ImageDraw();
				imageDraw.DrawType=ImageDrawType.Line;
				if(IsBitmapShowing()){
					imageDraw.DocNum=GetDocumentShowing(0).DocNum;
				}
				if(IsMountShowing()){
					imageDraw.MountNum=GetMountShowing().MountNum;
				}
				imageDraw.ColorDraw=ColorFore;
				imageDraw.SetDrawingSegment(_listPointFsDrawing);
				//Gets inserted on second click
				_listImageDraws.Add(imageDraw);
				_idxImageDraw=_listImageDraws.Count-1;
				_isLineStarted=true;
				return;
			}
			if(_drawMode==EnumDrawMode.LineEditPoints){
				PointF pointFPenInBitmap=ControlPointToBitmapPointF(e.Location);
				float testRadius=3f/(float)ZoomSliderValue*100f;//so the test radius appears the same to the user, regardless of zoom
				_idxImageDraw=-1;
				_idxPoint=-1;
				for(int i=0;i<_listImageDraws.Count;i++){
					if(_listImageDraws[i].DrawType!=ImageDrawType.Line || !IsDrawingShownAt(_listImageDraws[i],pointFPenInBitmap)){
						continue;
					}
					List<PointF> listPointFs=_listImageDraws[i].GetPoints();
					//test individual points
					for(int p=0;p<listPointFs.Count;p++) {
						float dist=(float)Math.Sqrt(Math.Pow(pointFPenInBitmap.X-listPointFs[p].X,2)+Math.Pow(pointFPenInBitmap.Y-listPointFs[p].Y,2));
						if(dist>testRadius){
							continue;
						}
						if(IsShiftDown()){//subtract the point
							if(_listImageDraws[i].ImageAnnotVendor==EnumImageAnnotVendor.Pearl && listPointFs.Count==2){
								return;//bug 81: this would delete the whole line, and an AI finding is never deleted by hand, as with the eraser
							}
							listPointFs.RemoveAt(p);
							if(listPointFs.Count==1){//delete the whole line
								ImageDraws.Delete(_listImageDraws[i].ImageDrawNum);
								_listImageDraws.RemoveAt(i);
								panelMain.Cursor=_cursorLinePoint;
								panelMain.Invalidate();
								return;
							}
							_listImageDraws[i].SetDrawingSegment(listPointFs);
							ImageDraws.Update(_listImageDraws[i]);
							panelMain.Cursor=_cursorLinePoint;
							panelMain.Invalidate();
						}
						else{//start dragging the point
							_idxImageDraw=i;
							_idxPoint=p;
						}
						return;
					}
					//No end points were hit, so test line segments
					if(IsShiftDown()){
						continue;//they can only delete points, not add points
					}
					for(int p=1;p<listPointFs.Count;p++) {
						if(!HitTestLine(listPointFs[p-1],listPointFs[p],pointFPenInBitmap,testRadius)){
							continue;
						}
						//add a point
						listPointFs.Insert(p,pointFPenInBitmap);
						_listImageDraws[i].SetDrawingSegment(listPointFs);
						_idxImageDraw=i;
						_idxPoint=p;	
						panelMain.Cursor=_cursorLineMove;
						panelMain.Invalidate();
						return;					
					}
				}
				return;
			}
			if(_drawMode==EnumDrawMode.LineMeasure){
				if(_stringMeasure.IsNullOrEmpty()){
					return;
				}
				PointF pointFPenInBitmap=ControlPointToBitmapPointF(e.Location);
				FrmImageDrawEdit frmImageDrawEdit=new FrmImageDrawEdit();
				frmImageDrawEdit.ImageDrawCur=new ImageDraw();
				frmImageDrawEdit.ImageDrawCur.SetLocAndText(Point.Round(pointFPenInBitmap),_stringMeasure);
				float fontSizeApparent=9;
				frmImageDrawEdit.ImageDrawCur.FontSize=fontSizeApparent/(float)ZoomSliderValue*100f*LayoutManager.ScaleMyFont();
				frmImageDrawEdit.ZoomVal=ZoomSliderValue;
				if(IsMountShowing()){
					frmImageDrawEdit.ImageDrawCur.ColorBack=GetMountShowing().ColorBack;
				}
				else{
					frmImageDrawEdit.ImageDrawCur.ColorBack=Color.White;
				}
				frmImageDrawEdit.ImageDrawCur.ColorDraw=ColorFore;
				frmImageDrawEdit.ImageDrawCur.ColorBack=ColorTextBack;//can be transparent
				frmImageDrawEdit.ImageDrawCur.IsNew=true;
				if(IsBitmapShowing()){
					frmImageDrawEdit.ImageDrawCur.DocNum=GetDocumentShowing(0).DocNum;
					frmImageDrawEdit.SizeBitmap.Width=GetBitmapShowing(0).Size.Width;
					frmImageDrawEdit.SizeBitmap.Height=GetBitmapShowing(0).Size.Height;
				}
				if(IsMountShowing()){
					frmImageDrawEdit.ImageDrawCur.MountNum=_mountShowing.MountNum;
					frmImageDrawEdit.SizeBitmap=new System.Windows.Size(_mountShowing.Width,_mountShowing.Height);
				}
				frmImageDrawEdit.ShowDialog();
				if(frmImageDrawEdit.IsDialogCancel){
					return;
				}
				RefreshDrawsAfter(frmImageDrawEdit);
				//_listImageDraws.Add(formImageDrawEdit.ImageDrawCur);//this could work, but not standard pattern
				_stringMeasure="";
				_isMouseDownPanel=false;
				panelMain.Invalidate();
				EventSetDrawMode?.Invoke(this,EnumDrawMode.Text);
				return;
			}
			if(_drawMode==EnumDrawMode.LineSetScale){
				PointF pointFPenInBitmap=ControlPointToBitmapPointF(e.Location);
				float testRadius=3f/(float)ZoomSliderValue*100f;//so the test radius appears the same to the user, regardless of zoom
				for(int i=0;i<_listImageDraws.Count;i++){
					if(_listImageDraws[i].DrawType!=ImageDrawType.Line || !IsDrawingShownAt(_listImageDraws[i],pointFPenInBitmap)){
						continue;
					}
					List<PointF> listPointFs=_listImageDraws[i].GetPoints();
					for(int p=1;p<listPointFs.Count;p++) {
						if(!HitTestLine(listPointFs[p-1],listPointFs[p],pointFPenInBitmap,testRadius)){
							continue;
						}
						FrmImageScale frmImageScale=new FrmImageScale();
						frmImageScale.Pixels=CalcLengthLine(listPointFs);
						frmImageScale.ShowDialog();
						if(frmImageScale.IsDialogCancel){
							return;
						}
						//see if we have an existing scale to replace
						ImageDraw imageDraw=null;
						for(int j=0;j<_listImageDraws.Count;j++){
							if(_listImageDraws[j].DrawType==ImageDrawType.ScaleValue){
								imageDraw=_listImageDraws[j];
								break;
							}
						}
						if(imageDraw==null){
							imageDraw=new ImageDraw();
							imageDraw.DrawType=ImageDrawType.ScaleValue;
							if(IsBitmapShowing()){
								imageDraw.DocNum=GetDocumentShowing(0).DocNum;
							}
							if(IsMountShowing()){
								imageDraw.MountNum=_mountShowing.MountNum;
							}
							imageDraw.SetScale(frmImageScale.ScaleVal,frmImageScale.Decimals,frmImageScale.StringUnits);
							ImageDraws.Insert(imageDraw);
							_listImageDraws.Add(imageDraw);
						}
						else{//existing scale
							imageDraw.SetScale(frmImageScale.ScaleVal,frmImageScale.Decimals,frmImageScale.StringUnits);
							ImageDraws.Update(imageDraw);
						}							
						_isMouseDownPanel=false;
						return;
					}
				}
				return;
			}
			if(_drawMode==EnumDrawMode.Eraser){
				PointF pointFPenInBitmap=ControlPointToBitmapPointF(e.Location);
				EraseAt(pointFPenInBitmap);
				return;
			}
			if(_drawMode==EnumDrawMode.ChangeColor){
				PointF pointFPenInBitmap=ControlPointToBitmapPointF(e.Location);
				ChangeColorAt(pointFPenInBitmap);
				return;
			}
			if(_drawMode==EnumDrawMode.Polygon){
				PointF pointFPenInBitmap=ControlPointToBitmapPointF(e.Location);
				_listPointFsDrawing.Add(pointFPenInBitmap);
				ImageDraw imageDraw=new ImageDraw();
				imageDraw.DrawType=ImageDrawType.Polygon;
				if(IsBitmapShowing()){
					imageDraw.DocNum=GetDocumentShowing(0).DocNum;
				}
				if(IsMountShowing()){
					imageDraw.MountNum=GetMountShowing().MountNum;
				}
				imageDraw.ColorDraw=ColorFore;
				imageDraw.SetDrawingSegment(_listPointFsDrawing);
				//Gets inserted on MouseUp
				_listImageDraws.Add(imageDraw);
				return;
			}
			if(!IsMountShowing()){
				return;
			}
			//Mount showing from here down================================================================================================================
			if(e.Button==MouseButtons.Right){
				//normally, we select mount item on mouse up, but for right click, we must do it here
				int idxSelectedInMountOld=_idxSelectedInMount;
				_idxSelectedInMount=HitTestInMount(e.X,e.Y);
				if(_idxSelectedInMount!=idxSelectedInMountOld){
					LoadBitmap(_idxSelectedInMount,EnumLoadBitmapType.OnlyRaw);
				}
				EnableToolBarButtons();
				_isDraggingMount=false;
				panelMain.Invalidate();
				SetWindowingSlider();
			}
			//If no item in mount selected, mimic toolbar option availability
			if(_idxSelectedInMount==-1 && e.Button==MouseButtons.Right)	{
				//Copy
				menuItemPaste.Visible=false;//Paste
				menuItemFlipHoriz.Visible=false;//Flip Horizontally
				menuItemRotateLeft.Visible=false;//Rotate Left
				menuItemRotateRight.Visible=false;//Rotate Right
				menuItemRotate180.Visible=false;//Rotate 180
				menuItemDelete.Visible=false;//Delete
				//Info
				_menuItemTeeth.Visible=false;//no image selected
			}
			else {
				//Disable these context menu items when opening this from the chart module
				if(!DidLaunchFromChartModule) {
					menuItemPaste.Visible=true;
					menuItemDelete.Visible=true;
				}
				menuItemFlipHoriz.Visible=true;
				menuItemRotateLeft.Visible=true;
				menuItemRotateRight.Visible=true;
				menuItemRotate180.Visible=true;
			}
			//Mounts cannot be attached to tasks, therefore we can hide the tasks menu item.
			menuItemTasks.Visible=false;//Find Tasks
			//if(_panCropMount==EnumPanCropMount.Pan/Adj){
				//handled on mouse up
			//}
			if(_cropPanAdj==EnumCropPanAdj.Adj){
				if(!Security.IsAuthorized(EnumPermType.ImageEdit,_mountShowing.DateCreated)) {
					_isMouseDownPanel=false;
					return;
				}
				Point pointRaw=ControlPointToBitmapPoint(e.Location);
				int idxSelectedInMountOld=_idxSelectedInMount;
				_idxSelectedInMount=-1;
				for(int i=0;i<_listMountItems.Count;i++){
					Rectangle rect=new Rectangle(_listMountItems[i].Xpos,_listMountItems[i].Ypos,_listMountItems[i].Width,_listMountItems[i].Height);
					if(rect.Contains(pointRaw)){
						_idxSelectedInMount=i;
					}
				}
				if(_idxSelectedInMount!=idxSelectedInMountOld){
					LoadBitmap(_idxSelectedInMount,EnumLoadBitmapType.OnlyRaw);
				}
				EnableToolBarButtons();
				if(_idxSelectedInMount>-1){//individual image
					if(_documentArrayShowing[_idxSelectedInMount]!=null){
						_isDraggingMount=true;
						//float scaleFactor=zoomSlider.Value/100f;
						//To handle rotation, crop, etc, always measure from center of mount position.  Crop is not involved until mouse up.
						_pointDragNow=new Point(_listMountItems[_idxSelectedInMount].Xpos+_listMountItems[_idxSelectedInMount].Width/2,
							_listMountItems[_idxSelectedInMount].Ypos+_listMountItems[_idxSelectedInMount].Height/2);
						_pointDragStart=_pointDragNow;
					}
				}
				panelMain.Invalidate();
			}
		}

		private void panelMain_MouseLeave(object sender,EventArgs e) {
			panelHover.Visible=false;
			_isMouseInPanel=false;
			if(_magnifierZoom>0 || _isSpotEnhance){
				panelMain.Invalidate();
			}
		}

		private void panelMain_MouseMove(object sender, MouseEventArgs e){
			//IMG-P3c: the viewing aids follow the pointer; a right-drag changes brightness/contrast.
			_pointMouseLast=e.Location;
			_isMouseInPanel=true;
			if(_magnifierZoom>0 || _isSpotEnhance){
				panelMain.Invalidate();
			}
			if(_isRightDown && (e.Button & MouseButtons.Right)!=0 && RightDrag(e.Location)){
				return;
			}
			//panelMain.Focus();//otherwise, the buttons in the parent form might have focus and then the shift key won't fire
			//That didn't work.  It resulted in automatic floater selection, which is bad.
			//New plan: pass the shift event down from the module.
			if(GetSelectedType()==EnumImageNodeType.None){
				return;
			}
			if(GetSelectedType()==EnumImageNodeType.Category){
				return;
			}
			EnumImageNodeType imageNodeType=GetSelectedType();//for debugging
			Point pointCursorInBitmap=ControlPointToBitmapPoint(e.Location);
			if(_drawMode==EnumDrawMode.Text){
				if(_isMouseDownPanel) {//dragging
					if(_idxTextMouseDown==-1){
						return;
					}
					_isDraggingText=true;
					Point pointDownInBitmap=ControlPointToBitmapPoint(_pointMouseDown);
					Point pointNew=new Point(
						x:Math.Max(0,_pointTextOriginal.X+pointCursorInBitmap.X-pointDownInBitmap.X),//never lost beyond the upper or left edge
						y:Math.Max(0,_pointTextOriginal.Y+pointCursorInBitmap.Y-pointDownInBitmap.Y));
					_listImageDraws[_idxTextMouseDown].SetLoc(pointNew);
					//Will be saved to db on mouse up.
					panelMain.Invalidate();
				}
				else{//not dragging. Just change cursor.
					panelMain.Cursor=Cursors.IBeam;
					int idxText=HitTestText(e.Location);
					if(idxText!=-1){
						panelMain.Cursor=Cursors.SizeAll;
					}
				}
				return;
			}
			if(_drawMode==EnumDrawMode.Pen
				|| _drawMode==EnumDrawMode.Polygon)
			{
				if(!_isMouseDownPanel) {
					return;
				}
				PointF pointFPenInBitmap=ControlPointToBitmapPointF(e.Location);
				PointF pointFLast=new PointF();
				if(_listPointFsDrawing.Count>0){
					pointFLast=_listPointFsDrawing[_listPointFsDrawing.Count-1];
				}
				float dist=Math.Abs(pointFLast.X-pointFPenInBitmap.X)+Math.Abs(pointFLast.Y-pointFPenInBitmap.Y);
				if(dist<3){
					return;//to minimize db size
				}
				_listPointFsDrawing.Add(pointFPenInBitmap);
				_listImageDraws[_listImageDraws.Count-1].SetDrawingSegment(_listPointFsDrawing);
				panelMain.Invalidate();
				return;
			}
			if(_drawMode==EnumDrawMode.Line){
				PointF pointFPenInBitmap=ControlPointToBitmapPointF(e.Location);
				if(!_isLineStarted){
					float testRadius=3f/(float)ZoomSliderValue*100f;//so the test radius appears the same to the user, regardless of zoom
					panelMain.Cursor=_cursorCrosshair;
					for(int i=0;i<_listImageDraws.Count;i++){
						if(_listImageDraws[i].DrawType!=ImageDrawType.Line || !IsDrawingShownAt(_listImageDraws[i],pointFPenInBitmap)){
							continue;
						}
						List<PointF> listPointFs=_listImageDraws[i].GetPoints();
						//Only test the last point. Not allowed to extend from any other point.
						float dist=(float)Math.Sqrt(Math.Pow(pointFPenInBitmap.X-listPointFs[listPointFs.Count-1].X,2)+Math.Pow(pointFPenInBitmap.Y-listPointFs[listPointFs.Count-1].Y,2));
						if(dist>testRadius){
							continue;
						}
						panelMain.Cursor=_cursorLineAdd;//indicate to user that they can add a point here.
						return;
					}
					return;
				}
				if(_isMouseDownPanel) {
					//They are dragging their line. No code difference in the mouse move.
				}
				//we want to show the potential line, so manipulate the last point.
				_listPointFsDrawing[_listPointFsDrawing.Count-1]=pointFPenInBitmap;
				if(_listImageDraws!=null && _idxImageDraw!=-1 && _listImageDraws.Count>_idxImageDraw) {//ensure big enough list for index
					_listImageDraws[_idxImageDraw].SetDrawingSegment(_listPointFsDrawing); 
				}
				panelMain.Invalidate();
				return;
			}
			if(_drawMode==EnumDrawMode.LineEditPoints){
				PointF pointFPenInBitmap=ControlPointToBitmapPointF(e.Location);
				if(_isMouseDownPanel) {
					if(_idxImageDraw==-1 || _idxPoint==-1){
						return;
					}
					List<PointF> listPointFs=_listImageDraws[_idxImageDraw].GetPoints();
					listPointFs[_idxPoint]=pointFPenInBitmap;
					_listImageDraws[_idxImageDraw].SetDrawingSegment(listPointFs);
					panelMain.Invalidate();
					return;
				}
				//From here down, we are just changing the cursor as needed
				float testRadius=3f/(float)ZoomSliderValue*100f;//so the test radius appears the same to the user, regardless of zoom
				panelMain.Cursor=_cursorLinePoint;
				for(int i=0;i<_listImageDraws.Count;i++){
					if(_listImageDraws[i].DrawType!=ImageDrawType.Line || !IsDrawingShownAt(_listImageDraws[i],pointFPenInBitmap)){
						continue;
					}
					List<PointF> listPointFs2=_listImageDraws[i].GetPoints();
					//First, test end points
					for(int p=0;p<listPointFs2.Count;p++) {
						float dist=(float)Math.Sqrt(Math.Pow(pointFPenInBitmap.X-listPointFs2[p].X,2)+Math.Pow(pointFPenInBitmap.Y-listPointFs2[p].Y,2));
						if(dist<testRadius){
							if(IsShiftDown()){
								panelMain.Cursor=_cursorLineSubtract;
							}
							else{
								panelMain.Cursor=_cursorLineMove;//indicating they can move this point
							}
							return;
						}
					}
					//No end points were hit, so test line segments
					if(IsShiftDown()){
						continue;//they can only delete points, not add points
					}
					for(int p=1;p<listPointFs2.Count;p++) {
						if(!HitTestLine(listPointFs2[p-1],listPointFs2[p],pointFPenInBitmap,testRadius)){
							continue;
						}
						panelMain.Cursor=_cursorLineAdd;//indicating they can add an intermediate point		
						return;					
					}
				}
				return;
			}			
			if(_drawMode==EnumDrawMode.LineMeasure){
				PointF pointFPenInBitmap=ControlPointToBitmapPointF(e.Location);
				float testRadius=3f/(float)ZoomSliderValue*100f;//so the test radius appears the same to the user, regardless of zoom
				Point pointShift=new Point((int)(17f/(float)ZoomSliderValue*100f),(int)(4f/(float)ZoomSliderValue*100f));
				string stringMeasure="";
				for(int i=0;i<_listImageDraws.Count;i++){
					if(_listImageDraws[i].DrawType!=ImageDrawType.Line || !IsDrawingShownAt(_listImageDraws[i],pointFPenInBitmap)){
						continue;
					}
					if(!stringMeasure.IsNullOrEmpty()){
						break;//we already found one
					}
					List<PointF> listPointFs2=_listImageDraws[i].GetPoints();
					for(int p=1;p<listPointFs2.Count;p++) {
						if(!HitTestLine(listPointFs2[p-1],listPointFs2[p],pointFPenInBitmap,testRadius)){
							continue;
						}
						float length=CalcLengthLine(listPointFs2);
						//Find the scale
						ImageDraw imageDrawScale=null;
						for(int j=0;j<_listImageDraws.Count;j++){
							if(_listImageDraws[j].DrawType==ImageDrawType.ScaleValue){
								imageDrawScale=_listImageDraws[j];
								break;
							}
						}
						//imageDrawScale is guaranteed to have a value because we checked this in ToolBarMeasure_Click().
						float scaleVal=imageDrawScale.GetScale();
						string stringUnits=imageDrawScale.GetScaleUnits();
						int decimalPlaces=imageDrawScale.GetDecimals();
						float lengthScaled=length/scaleVal;
						stringMeasure=lengthScaled.ToStringNetFx("f"+decimalPlaces.ToString());
						if(!stringUnits.IsNullOrEmpty()){
							stringMeasure+=" "+stringUnits;
						}
						_pointMeasureText=new Point((int)pointFPenInBitmap.X+pointShift.X,(int)pointFPenInBitmap.Y+pointShift.Y);
						break;					
					}
				}
				if(_stringMeasure != stringMeasure){
					_stringMeasure=stringMeasure;
					panelMain.Invalidate();
				}
				return;
			}
			if(_drawMode==EnumDrawMode.LineSetScale){
				return;
			}
			if(_drawMode==EnumDrawMode.Eraser){
				if(!_isMouseDownPanel) {
					return;
				}
				PointF pointFPenInBitmap=ControlPointToBitmapPointF(e.Location);
				EraseAt(pointFPenInBitmap);
				return;
			}
			if(_drawMode==EnumDrawMode.ChangeColor){
				if(!_isMouseDownPanel) {
					return;
				}
				PointF pointFPenInBitmap=ControlPointToBitmapPointF(e.Location);
				ChangeColorAt(pointFPenInBitmap);
				return;
			}
			if(_cropPanAdj==EnumCropPanAdj.Pan && !_isMouseDownPanel){
				//hover effect
				PointF pointFPenInBitmap=ControlPointToBitmapPointF(e.Location);//either bitmap coords or mount coords
				int idxHover=HitTestHover(pointFPenInBitmap);
				if(idxHover==-1){
					panelHover.Visible=false;
				}
				else{
					//panelHover was initialized in the ctor at set visible false
					if(!panelHover.Visible){
						//just the first time that it's made visible.
						panelHover.Visible=true;
						Color colorBack=Color.FromArgb(255,_listImageDraws[idxHover].ColorDraw);
						panelHover.BackColor=colorBack;//Set to fully opaque
						using Graphics g=panelHover.CreateGraphics();
						//In the pixels of the screen already, as the label is drawn: only the margins are scaled.
						SizeF sizeF=g.MeasureString(_listImageDraws[idxHover].Details,labelHover.Font,LayoutManager.Scale(300));
						Size sizePanel=new Size((int)sizeF.Width+LayoutManager.Scale(11),(int)sizeF.Height+LayoutManager.Scale(11));
						LayoutManager.MoveSize(panelHover,sizePanel);
						labelHover.Text=_listImageDraws[idxHover].Details;
						//Set text color to white on darker background colors. See https://stackoverflow.com/a/19360086/.
						labelHover.ForeColor=Color.Black;
						if(colorBack.R*2 + colorBack.G*7 + colorBack.B<500) {
							labelHover.ForeColor=Color.White;
						}
					}
					//this needs to be done whether or not it was already visible
					panelHover.Location=new Point(e.X+LayoutManager.Scale(15),e.Y+LayoutManager.Scale(5));
				}
			}
			if(!_isMouseDownPanel) {
				return;
			}
			float scaleTrans=(float)100/ZoomSliderValue;//example, 200%, 100/200=.5, indicating .5 bitmap pixels for each screen pixel
			if(_cropPanAdj==EnumCropPanAdj.Crop) {
				Rectangle rectangle1=new Rectangle(Math.Min(e.Location.X,_pointMouseDown.X), Math.Min(e.Location.Y,_pointMouseDown.Y),
					Math.Abs(e.Location.X-_pointMouseDown.X),	Math.Abs(e.Location.Y-_pointMouseDown.Y));
				Rectangle rectangle2=new Rectangle(0,0,panelMain.Width-1,panelMain.Height-1);
				_rectangleCrop=Rectangle.Intersect(rectangle1,rectangle2);
				panelMain.Invalidate();
			}
			if(_cropPanAdj==EnumCropPanAdj.Pan && _idxPanDragFrom>-1){
				//FB-1: drag an image to another slot in viewing mode, as in Adjust mode, without changing its crop.
				if(!_isPanSlotDragging){
					if(Math.Abs(e.X-_pointMouseDown.X)<LayoutManager.Scale(6) && Math.Abs(e.Y-_pointMouseDown.Y)<LayoutManager.Scale(6)){
						return;//not a drag yet
					}
					_isPanSlotDragging=true;
					if(_idxSelectedInMount!=_idxPanDragFrom){
						_idxSelectedInMount=_idxPanDragFrom;
						LoadBitmap(_idxSelectedInMount,EnumLoadBitmapType.OnlyRaw);
						EnableToolBarButtons();
					}
					_isDraggingMount=true;
					MountItem mountItemFrom=_listMountItems[_idxPanDragFrom];
					_pointDragStart=new Point(mountItemFrom.Xpos+mountItemFrom.Width/2,mountItemFrom.Ypos+mountItemFrom.Height/2);
				}
				_pointDragNow=new Point(
					_pointDragStart.X+(ControlPointToBitmapPoint(e.Location).X-ControlPointToBitmapPoint(_pointMouseDown).X),
					_pointDragStart.Y+(ControlPointToBitmapPoint(e.Location).Y-ControlPointToBitmapPoint(_pointMouseDown).Y));
				panelMain.Invalidate();
				return;
			}
			if(_cropPanAdj==EnumCropPanAdj.Pan){
				//scaleTrans=1;
				int xTrans=(int)(_pointTranslationOld.X+(e.Location.X-_pointMouseDown.X)*scaleTrans);
				int yTrans=(int)(_pointTranslationOld.Y+(e.Location.Y-_pointMouseDown.Y)*scaleTrans);
				_pointTranslation=new Point(xTrans,yTrans);
				panelMain.Invalidate();
			}
			if(_cropPanAdj==EnumCropPanAdj.Adj){
				if(_idxSelectedInMount==-1 || _documentArrayShowing[_idxSelectedInMount]==null){
					return;
				}
				int xTrans=(int)(_pointDragStart.X+(ControlPointToBitmapPoint(e.Location).X-ControlPointToBitmapPoint(_pointMouseDown).X));
				int yTrans=(int)(_pointDragStart.Y+(ControlPointToBitmapPoint(e.Location).Y-ControlPointToBitmapPoint(_pointMouseDown).Y));
				_pointDragNow=new Point(xTrans,yTrans);
				//Rectangle rectClip=new Rectangle(0,0,200,200);
				//panelMain.Invalidate(rectClip);
				panelMain.Invalidate();
			}
		}

		private void panelMain_MouseUp(object sender, MouseEventArgs e){
			using IDisposable saves=SavesOfShown();//READS-IMAGES
			if(e.Button==MouseButtons.Right && _isRightDragging){
				//The mouse-down state the right button set (pan, a mount item's drag) ends here, as the usual path below would end it.
				_isMouseDownPanel=false;
				_isDraggingMount=false;
				EndRightDrag(isRestoringMenuLater:true);
				return;
			}
			_isRightDown=false;
			if(GetSelectedType()==EnumImageNodeType.None){
				return;
			}
			if(GetSelectedType()==EnumImageNodeType.Category){
				return;
			}
			bool isClick=false;
			if(Math.Abs(e.Location.X-_pointMouseDown.X) <3 
				&& Math.Abs(e.Location.Y-_pointMouseDown.Y) <3
				&& _dateTimeMouseDownPanel.AddMilliseconds(600) > DateTime.Now)//anything longer than a 600 ms mouse down becomes a drag
			{
				isClick=true;
			}
			if(_drawMode==EnumDrawMode.Text){
				if(!_isMouseDownPanel) {
					return;
				}
				if(_idxTextMouseDown!=-1){//releasing from a drag, click, or double click
					if(_isDraggingText){//excludes the click and double click
						_isDraggingText=false;
						ImageDraws.Update(_listImageDraws[_idxTextMouseDown]);
						_idxTextMouseDown=-1;
						panelMain.Invalidate();
						ThumbnailRefresh();
					}
				}
				_isMouseDownPanel=false;
				return;
			}
			if(_drawMode==EnumDrawMode.Pen
				|| _drawMode==EnumDrawMode.Polygon)
			{
				if(!_isMouseDownPanel) {
					return;
				}
				if(_listPointFsDrawing.Count<2){
					_listImageDraws.RemoveAt(_listImageDraws.Count-1);
				}
				else{
					ImageDraws.Insert(_listImageDraws[_listImageDraws.Count-1]);
					//no point doing a refresh from db, though
				}
				panelMain.Invalidate();
				ThumbnailRefresh();
				_listPointFsDrawing.Clear();
				_isMouseDownPanel=false;
				return;
			}
			if(_drawMode==EnumDrawMode.Line){
				if(Math.Abs(_pointMouseDown.X-e.Location.X)+Math.Abs(_pointMouseDown.Y-e.Location.Y)<3){
					//treat this as the mouse up of a click
					//_isLineStarted will remain true, allowing the second click to end the line
				}
				else{//treat this as the mouse up of a drag
					if(_idxImageDraw==-1) {
						return; //Clicking and dragging to fast
					}
					if(_isLineExtending){
						ImageDraws.Update(_listImageDraws[_idxImageDraw]);
					}
					else{
						ImageDraws.Insert(_listImageDraws[_idxImageDraw]);
					}
					_isLineStarted=false;//it won't respond to a second click
					_isLineExtending=false;
					_listPointFsDrawing.Clear();
					panelMain.Invalidate();
					ThumbnailRefresh();
				}
				_isMouseDownPanel=false;
				return;
			}
			if(_drawMode==EnumDrawMode.LineEditPoints){
				_isMouseDownPanel=false;
				if(_idxImageDraw==-1 || _idxPoint==-1){
					return;
				}
				ImageDraws.Update(_listImageDraws[_idxImageDraw]);
				_idxImageDraw=-1;
				_idxPoint=-1;
				return;
			}
			if(_drawMode==EnumDrawMode.LineMeasure){
				_isMouseDownPanel=false;
				return;
			}
			if(_drawMode==EnumDrawMode.LineSetScale){
				_isMouseDownPanel=false;
				return;
			}
			if(_drawMode==EnumDrawMode.Eraser){
				ThumbnailRefresh();
			}
			if(_drawMode==EnumDrawMode.ChangeColor) {
				//do nothing
			}
			_isMouseDownPanel=false;
			if(_isPanSlotDragging){
				//FB-1: the end of a drag between slots in viewing mode.
				int idxFrom=_idxPanDragFrom;
				_isPanSlotDragging=false;
				_idxPanDragFrom=-1;
				_isDraggingMount=false;
				MoveImageToSlot(idxFrom,HitTestInMount(_pointDragNow.X,_pointDragNow.Y,isMountCoords:true));
				panelMain.Invalidate();
				return;
			}
			_idxPanDragFrom=-1;
			if(GetSelectedType()==EnumImageNodeType.Mount && isClick	&& _cropPanAdj==EnumCropPanAdj.Pan){//Adj is handled on mouse down 
				//user clicked on a mount item to highlight it
				int idxSelectedInMountOld=_idxSelectedInMount;
				_idxSelectedInMount=HitTestInMount(e.X,e.Y);
				if(_idxSelectedInMount!=idxSelectedInMountOld){
					LoadBitmap(_idxSelectedInMount,EnumLoadBitmapType.OnlyRaw);
				}
				EnableToolBarButtons();
				_isDraggingMount=false;
				panelMain.Invalidate();
				SetWindowingSlider();
				return;
			}
			//Dragging a mount item:
			if(GetSelectedType()==EnumImageNodeType.Mount && !isClick && _cropPanAdj==EnumCropPanAdj.Adj && _isDraggingMount){
				SetWindowingSlider();
				//Calc where the center of the dragged image is, in mount coords, assuming it was same size as mount rect.
				//This won't work perfectly if the mount has gaps between items, so we might need to add a supplemental check for that. Or not.
				//Point pointCenter=new Point(_pointDragNow.X+_listMountItems[_idxSelectedInMount].Width/2,_pointDragNow.Y+_listMountItems[_idxSelectedInMount].Height/2);
				int idxNewPos=HitTestInMount(_pointDragNow.X,_pointDragNow.Y,true);//pointCenter.X,pointCenter.Y);
				if(idxNewPos==-1){
					_isDraggingMount=false;
					panelMain.Invalidate();
					return;
				}
				//24.4: moving a signed image within the mount, or swapping it with one, edits it, so it also needs SignedImageEdit.
				Document documentSwapped=(idxNewPos==_idxSelectedInMount ? null : _documentArrayShowing[idxNewPos]);
				if(!ImageSignaturePermissions.IsAuthorizedForSigned(new List<Document> { _documentArrayShowing[_idxSelectedInMount],documentSwapped })) {
					_isDraggingMount=false;
					panelMain.Invalidate();
					return;
				}
				Document documentOld=_documentArrayShowing[_idxSelectedInMount].Copy();
				int idxOldPos=_idxSelectedInMount;
				if(idxNewPos!=_idxSelectedInMount && _documentArrayShowing[idxNewPos]!=null){
					//user dragged to an occupied spot, so swap
					if(ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: both in one save
						_isDraggingMount=false;
						if(TryPlaceRouted(_documentArrayShowing[idxOldPos],documentOld,_listMountItems[idxNewPos],_documentArrayShowing[idxNewPos],null,idxOldPos)) {
							SwapShown(idxOldPos,idxNewPos);
							ThumbnailRefresh();
						}
						panelMain.Invalidate();
						return;
					}
					//to keep it simple, we're going to reset to no crop when we swap them
					long mountItemNumOldPos=_documentArrayShowing[_idxSelectedInMount].MountItemNum;
					_documentArrayShowing[_idxSelectedInMount].MountItemNum=_listMountItems[idxNewPos].MountItemNum;
					_documentArrayShowing[_idxSelectedInMount].CropX=0;
					_documentArrayShowing[_idxSelectedInMount].CropY=0;
					_documentArrayShowing[_idxSelectedInMount].CropW=0;
					_documentArrayShowing[_idxSelectedInMount].CropH=0;
					_documentArrayShowing[_idxSelectedInMount].ToothNumbers=ImageTeeth.GetTeethAfterMove(_documentArrayShowing[_idxSelectedInMount].ToothNumbers,
						_listMountItems[_idxSelectedInMount].ToothNumbers,_listMountItems[idxNewPos].ToothNumbers);//the new slot's teeth (owner, design D6)
					Documents.Update(_documentArrayShowing[_idxSelectedInMount],documentOld);
					Document documentSwappedOld=_documentArrayShowing[idxNewPos].Copy();
					_documentArrayShowing[idxNewPos].MountItemNum=mountItemNumOldPos;
					_documentArrayShowing[idxNewPos].CropX=0;
					_documentArrayShowing[idxNewPos].CropY=0;
					_documentArrayShowing[idxNewPos].CropW=0;
					_documentArrayShowing[idxNewPos].CropH=0;
					_documentArrayShowing[idxNewPos].ToothNumbers=ImageTeeth.GetTeethAfterMove(_documentArrayShowing[idxNewPos].ToothNumbers,
						_listMountItems[idxNewPos].ToothNumbers,_listMountItems[_idxSelectedInMount].ToothNumbers);
					Documents.Update(_documentArrayShowing[idxNewPos],documentSwappedOld);
					Bitmap bitmapOldPos=_bitmapArrayShowing[_idxSelectedInMount];//no dispose, just ref
					_bitmapArrayShowing[_idxSelectedInMount]=_bitmapArrayShowing[idxNewPos];
					_bitmapArrayShowing[idxNewPos]=bitmapOldPos;
					Document documentOldPos=_documentArrayShowing[_idxSelectedInMount];
					_documentArrayShowing[_idxSelectedInMount]=_documentArrayShowing[idxNewPos];
					_documentArrayShowing[idxNewPos]=documentOldPos;
					MoveFindings(documentOld,idxOldPos,idxNewPos);
					MoveFindings(documentSwappedOld,idxNewPos,idxOldPos);
					_isDraggingMount=false;
					ThumbnailRefresh();
					panelMain.Invalidate();
					return;
				}
				//calculate the distance of drag that happened, in mount coords.
				int xDrag=ControlPointToBitmapPoint(e.Location).X-ControlPointToBitmapPoint(_pointMouseDown).X;
				int yDrag=ControlPointToBitmapPoint(e.Location).Y-ControlPointToBitmapPoint(_pointMouseDown).Y;
				if(idxNewPos!=_idxSelectedInMount){
					bool movedPosNoCrop=false;//moving to a new mount position, but no crop was specified, then don't add one
					_documentArrayShowing[_idxSelectedInMount].MountItemNum=_listMountItems[idxNewPos].MountItemNum;
					_documentArrayShowing[_idxSelectedInMount].ToothNumbers=ImageTeeth.GetTeethAfterMove(_documentArrayShowing[_idxSelectedInMount].ToothNumbers,
						_listMountItems[_idxSelectedInMount].ToothNumbers,_listMountItems[idxNewPos].ToothNumbers);
					if(_documentArrayShowing[_idxSelectedInMount].CropW==0 || _documentArrayShowing[_idxSelectedInMount].CropH==0){
						movedPosNoCrop=true;
					}
					if(!ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: else with its crop, below
						Documents.Update(_documentArrayShowing[_idxSelectedInMount],documentOld);
					}
					else if(movedPosNoCrop && !TryPlaceRouted(_documentArrayShowing[idxOldPos],documentOld,_listMountItems[idxNewPos],null,null,idxOldPos)) {
						DocumentSaves.PutBack(_documentArrayShowing[idxOldPos],documentOld);
						_isDraggingMount=false;
						panelMain.Invalidate();
						return;
					}
					_bitmapArrayShowing[idxNewPos]=_bitmapArrayShowing[_idxSelectedInMount];
					_bitmapArrayShowing[_idxSelectedInMount]=null;
					_documentArrayShowing[idxNewPos]=_documentArrayShowing[_idxSelectedInMount];
					_documentArrayShowing[_idxSelectedInMount]=null;
					//reference point for drag needs to be relative to new mountitem instead of old mountitem, or crop xy gets set wrong
					xDrag+=_listMountItems[_idxSelectedInMount].Xpos+_listMountItems[_idxSelectedInMount].Width/2
						-(_listMountItems[idxNewPos].Xpos+_listMountItems[idxNewPos].Width/2);
					yDrag+=_listMountItems[_idxSelectedInMount].Ypos+_listMountItems[_idxSelectedInMount].Height/2
						-(_listMountItems[idxNewPos].Ypos+_listMountItems[idxNewPos].Height/2);
					_idxSelectedInMount=idxNewPos;
					if(movedPosNoCrop){//not adding crop, so nothing else to do
						MoveFindings(documentOld,idxOldPos,_idxSelectedInMount);
						_isDraggingMount=false;
						ThumbnailRefresh();
						panelMain.Invalidate();
						return;
					}
					//It's now in new idx, but we still need to fix the crop below
				}
				//if no existing crop, we need to define width and height.
				//It's allowed to have an existing rotation of any arbitrary degree.
				if(_documentArrayShowing[_idxSelectedInMount].CropW==0 || _documentArrayShowing[_idxSelectedInMount].CropH==0){
					Size sizeCrop=ImageHelper.CalcSizeFit(
						widthImage:_bitmapArrayShowing[_idxSelectedInMount].Width,
						heightImage:_bitmapArrayShowing[_idxSelectedInMount].Height,
						degreesRotated:_documentArrayShowing[_idxSelectedInMount].DegreesRotated,
						sizeCanvas:new Size(_listMountItems[_idxSelectedInMount].Width,_listMountItems[_idxSelectedInMount].Height));
					_documentArrayShowing[_idxSelectedInMount].CropW=sizeCrop.Width;
					_documentArrayShowing[_idxSelectedInMount].CropH=sizeCrop.Height;
				}
				//convert the drag to image coords
				float scaleImage;
				if(_documentArrayShowing[_idxSelectedInMount].CropW > 0 && _documentArrayShowing[_idxSelectedInMount].CropH > 0){
					scaleImage=(float)_listMountItems[_idxSelectedInMount].Width/_documentArrayShowing[_idxSelectedInMount].CropW;//example 100/200=.5 because image is smaller
				}
				else{
					//We don't have a real crop, so this handles the math:
					scaleImage=ImageTools.CalcScaleFit(
						sizeCanvas:new Size(_listMountItems[_idxSelectedInMount].Width,_listMountItems[_idxSelectedInMount].Height),//this is for proportions
						sizeImage:_bitmapArrayShowing[_idxSelectedInMount].Size,
						degreesRotated:_documentArrayShowing[_idxSelectedInMount].DegreesRotated);
				}
				xDrag=(int)Math.Round(-xDrag/scaleImage);//drag to R, crop moves left
				yDrag=(int)Math.Round(yDrag/scaleImage);//drag down, crop moves up, which is positive
				_documentArrayShowing[_idxSelectedInMount].CropX+=xDrag;
				_documentArrayShowing[_idxSelectedInMount].CropY+=yDrag;
				//make sure the crop area falls within the image
				//The math below uses GDI, positive is to BR, which is flipped vertically from our normal matrix math.
				//We'll still use 0,0 as center, and we'll keep it visually the same orientation.
				Rectangle rectangleBitmap=new Rectangle(-_bitmapArrayShowing[_idxSelectedInMount].Width/2,//left
					-_bitmapArrayShowing[_idxSelectedInMount].Height/2,//up
					_bitmapArrayShowing[_idxSelectedInMount].Width,
					_bitmapArrayShowing[_idxSelectedInMount].Height);
				Region regionBitmap=new Region(rectangleBitmap);
				Matrix matrixRotate=new Matrix();
				matrixRotate.Rotate(_documentArrayShowing[_idxSelectedInMount].DegreesRotated);
				regionBitmap.Transform(matrixRotate);
				Rectangle rectangleCrop=new Rectangle(
					_documentArrayShowing[_idxSelectedInMount].CropX-_documentArrayShowing[_idxSelectedInMount].CropW/2,
					-_documentArrayShowing[_idxSelectedInMount].CropY-_documentArrayShowing[_idxSelectedInMount].CropH/2,
					_documentArrayShowing[_idxSelectedInMount].CropW,
					_documentArrayShowing[_idxSelectedInMount].CropH);
				bool doRectanglesIntersect=regionBitmap.IsVisible(rectangleCrop);
				if(!doRectanglesIntersect){
					//can't zero out here because image would need to be reloaded and is treated differently when cropW=0
					//So we need to pull the image back in closer without changing crop size.
					_documentArrayShowing[_idxSelectedInMount].CropX=0;
					_documentArrayShowing[_idxSelectedInMount].CropY=0;
				}
				_isDraggingMount=false;
				if(!SaveGesture(_documentArrayShowing[_idxSelectedInMount],documentOld,DocumentGesture.Adjust,_idxSelectedInMount,"was moved using the Adjust button",
					idxFrom:idxOldPos))//from where it was before the drag, with the crop it had then
				{
					return;
				}
				ThumbnailRefresh();
				panelMain.Invalidate();
				return;
			}
			if(GetSelectedType()==EnumImageNodeType.Mount && _cropPanAdj==EnumCropPanAdj.Adj){
				//catches rest of situations not addressed above for mounts
				_isDraggingMount=false;
				SetWindowingSlider();
				panelMain.Invalidate();
			}
			if(_cropPanAdj==EnumCropPanAdj.Crop){
				if(_rectangleCrop.Width<=0 || _rectangleCrop.Height<=0) {
					return;
				}
				Point pointRaw1=new Point(_rectangleCrop.X,_rectangleCrop.Y);
				Point pointRaw2=new Point(_rectangleCrop.X+_rectangleCrop.Width,_rectangleCrop.Y+_rectangleCrop.Height);
				//untangle so that pointCrop1 is always at the upper left
				Rectangle rectangle=new Rectangle(Math.Min(pointRaw1.X,pointRaw2.X), Math.Min(pointRaw1.Y,pointRaw2.Y),
					Math.Abs(pointRaw1.X-pointRaw2.X),	Math.Abs(pointRaw1.Y-pointRaw2.Y));
				PointF pointFCrop1=new PointF(rectangle.X,rectangle.Y);
				PointF pointFCrop2=new PointF(rectangle.Right,rectangle.Bottom);
				//This is a partial copy of code from ControlPointToBitmapPointF, except without the image rotation
				//Again, each step is "opposite".
				Matrix matrix=new Matrix();
				//to center of screen
				matrix.Translate(-panelMain.Width/2,-panelMain.Height/2,MatrixOrder.Append);
				//scale
				matrix.Scale(1f/ZoomSliderValue*100f,1f/ZoomSliderValue*100f,MatrixOrder.Append);//1 if no scale
				//from center of screen to center of crop area (because _pointTranslation is in image coords
				matrix.Translate(-_pointTranslation.X,-_pointTranslation.Y,MatrixOrder.Append);
				//from center of crop area to center image
				//This step is not intuitive because our crop coordinates are positive to UR instead of the LR that we are using here.
				matrix.Translate(GetDocumentShowing(0).CropX,-GetDocumentShowing(0).CropY,MatrixOrder.Append);
				//so now we are at the center of the image and in image coords.
				PointF[] pointFArray={pointFCrop1,pointFCrop2};
				matrix.TransformPoints(pointFArray);
				//I can't find the matrix command for flip vertically, so we'll do that part manually later.
				pointFCrop1=new PointF(pointFArray[0].X,pointFArray[0].Y);
				pointFCrop2=new PointF(pointFArray[1].X,pointFArray[1].Y);
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Crop to Rectangle?")) {
					_rectangleCrop=new Rectangle();
					panelMain.Invalidate();
					return;
				}
				//MessageBox.Show(rectangleCrop.ToString());	
				Document documentOld=GetDocumentShowing(0).Copy();
				float width=pointFCrop2.X-pointFCrop1.X;
				float height=pointFCrop2.Y-pointFCrop1.Y;
				GetDocumentShowing(0).CropX=(int)Math.Round(pointFCrop1.X+width/2);//center
				GetDocumentShowing(0).CropY=(int)Math.Round(-pointFCrop1.Y-height/2);//flip sign here for our center coord system
				GetDocumentShowing(0).CropW=(int)Math.Round(width);
				GetDocumentShowing(0).CropH=(int)Math.Round(height);
				if(!SaveGesture(GetDocumentShowing(0),documentOld,DocumentGesture.Crop,-1,"was changed using the Crop button")) {
					return;
				}
				LoadBitmap(0,EnumLoadBitmapType.IdxAndRaw);
				SetZoomSliderToFit();
				_pointTranslation=new Point();
				_rectangleCrop=new Rectangle();
				panelMain.Invalidate();
				ThumbnailRefresh();
			}
		}

		private void panelMain_Paint(object sender, PaintEventArgs e){
			using IDisposable drawing=DrawForScreen();//PII-MASK
			//consider original image, crop, and zoom
			Graphics g=e.Graphics;//alias
			if(IsMountShowing()){
				g.Clear(_mountShowing.ColorBack);
			}
			else{
				g.Clear(Color.White);
			}
			if(GetDocumentShowing(0)==null && _mountShowing==null){
				return;
			}
			//Center screen:
			g.TranslateTransform(panelMain.Width/2,panelMain.Height/2);
			//because of order, scaling is center of panel instead of center of image.
			float scaleFactor=ZoomSliderValue/100f;
			g.ScaleTransform(scaleFactor,scaleFactor);
			//and the user translation must be in image coords rather than panel coords
			g.TranslateTransform(_pointTranslation.X,_pointTranslation.Y);
			try{
				if(IsDocumentShowing() && GetBitmapShowing(0)!=null){
					DrawDocument(g);
				}
				if(IsMountShowing()){
					DrawMount(g);
				}
				DrawAdjustedTags(g);
				DrawViewingAids(g);
			}
			catch{
				//one of the objects above might get damaged in the middle of a paint.
			}
		}

		private void panelMain_MouseWheel(object sender, MouseEventArgs e){
			if(_isSpotEnhance && ModifierKeys==Keys.Control){
				//IMG-P3c: Ctrl+wheel sizes the spot enhancer.
				_spotRadius=Math.Max(30,Math.Min(300,_spotRadius+Math.Sign(e.Delta)*15));
				panelMain.Invalidate();
				return;
			}
			if(GetSelectedType()==EnumImageNodeType.None) {
				return;
			}
			if(GetSelectedType()==EnumImageNodeType.Category) {
				return;
			}
			if(_cropPanAdj!=EnumCropPanAdj.Pan){
				return;
			}
			EventGotODFocus?.Invoke(this,new EventArgs());//This handles focus for either docker or floater.
			float deltaZoom=ZoomSliderValue*(float)e.Delta/SystemInformation.MouseWheelScrollDelta/8f;//For example, -15
			EventZoomSliderSetByWheel?.Invoke(this,deltaZoom);
			panelMain.Invalidate();
		}
		#endregion Methods - Event Handlers

		#region Methods - Private
		///<summary>Calculates in pixels, which separately get converted according to scale.</summary>
		private float CalcLengthLine(List<PointF> listPointFs){
			float lengthTotal=0;
			for(int p=1;p<listPointFs.Count;p++){
				float x1=listPointFs[p-1].X;
				float y1=listPointFs[p-1].Y;
				float x2=listPointFs[p].X;
				float y2=listPointFs[p].Y;
				float lengthLine=(float)Math.Sqrt(Math.Pow(x2-x1,2)+Math.Pow(y2-y1,2));
				lengthTotal+=lengthLine;
			}
			return lengthTotal;
		}

		private void ChangeColorAt(PointF pointF){
			float testRadius=5f/(float)ZoomSliderValue*100f;//example: zoomed out, 5/60*100=8.3, so test radius is larger on the image
			float wandXoffset=2f/(float)ZoomSliderValue*100f;
			float wandYoffset=1f/(float)ZoomSliderValue*100f;
			//The wand tip doesn't quite match cursor target, we add 1 or 2
			PointF pointFWandTip=new PointF(pointF.X+wandXoffset,pointF.Y+wandYoffset);
			//look for any lines that intersect the wand.
			//since the line segments are so short, it's sufficient to check end points.
			for(int i=0;i<_listImageDraws.Count;i++) {
				if(!IsDrawingShownAt(_listImageDraws[i],pointF)){
					continue;
				}
				if(_listImageDraws[i].DrawType==ImageDrawType.Pen
					|| _listImageDraws[i].DrawType==ImageDrawType.Line
					|| _listImageDraws[i].DrawType==ImageDrawType.Polygon)
				{
					List<PointF> listPointFs=_listImageDraws[i].GetPoints();
					for(int p=1;p<listPointFs.Count;p++) {
						if(!HitTestLine(listPointFs[p-1],listPointFs[p],pointFWandTip,testRadius)){
							continue;
						}
						if(_listImageDraws[i].ColorDraw==ColorFore){
							return;
						}
						_listImageDraws[i].ColorDraw=ColorFore;
						ImageDraws.Update(_listImageDraws[i]);
						panelMain.Invalidate();
						return;
					}
				}
				if(_listImageDraws[i].DrawType==ImageDrawType.Polygon && _listImageDraws[i].GetPoints().Count>0){
					//This supports changing color of a polygon by clicking in the middle
					List<PointF> listPointFs=_listImageDraws[i].GetPoints();
					using GraphicsPath graphicsPath=new GraphicsPath();
					graphicsPath.AddLines(listPointFs.ToArray());
					Region region=new Region(graphicsPath);
					if(region.IsVisible(pointFWandTip.X,pointFWandTip.Y)){//IsVisible really means contains
						if(_listImageDraws[i].ColorDraw==ColorFore){
							return;
						}
						_listImageDraws[i].ColorDraw=ColorFore;
						ImageDraws.Update(_listImageDraws[i]);
						panelMain.Invalidate();
						return;
					}
				}
				if(_listImageDraws[i].DrawType==ImageDrawType.Text){
					Point pointText=_listImageDraws[i].GetTextPoint();
					string str=GetTextDrawn(_listImageDraws[i],isOnScreen:true);
					using Font font=new Font(FontFamily.GenericSansSerif,_listImageDraws[i].GetFontSize());
					Rectangle rectangleText=new Rectangle(pointText,MeasureTextDrawn(str,font));
					if(!rectangleText.Contains(Point.Round(pointF))){
						continue;
					}
					if(_listImageDraws[i].ColorDraw==ColorFore
						&& _listImageDraws[i].ColorBack==ColorTextBack)
					{
						return;
					}
					_listImageDraws[i].ColorDraw=ColorFore;
					_listImageDraws[i].ColorBack=ColorTextBack;
					ImageDraws.Update(_listImageDraws[i]);
					panelMain.Invalidate();
					return;
				}
			}
		}

		///<summary>SPEED step 3: what is still loading was for the last choice; it is thrown away, not shown.</summary>
		private void CancelLoadingPictures(){
			_pictureLoader.Cancel();
			_hashSetDocNumsComing.Clear();
			_listActionsWhenLoaded.Clear();
		}

		///<summary>Mostly to dispose of the old bitmaps all in one place.</summary>
		public void ClearObjects(){
			CancelLoadingPictures();
			_dictAdjustSettings.Clear();
			_isShowingOriginal=false;//IMG-P3c: the pictures are gone
			_bitmapRaw?.Dispose();
			_bitmapRaw=null;
			if(_bitmapArrayShowing!=null && _bitmapArrayShowing.Length>0){
				for(int i=0;i<_bitmapArrayShowing.Length;i++){
					_bitmapArrayShowing[i]?.Dispose();
					_bitmapArrayShowing[i]=null;
				}
			}
			_bitmapArrayShowing=null;
			SetDocumentShowing(0,null);
			_mountShowing=null;
			panelMain.Invalidate();
		}

		private Point ControlPointToBitmapPoint(Point pointPanel) {
			PointF pointF=ControlPointToBitmapPointF(pointPanel);
			return Point.Round(pointF);
		}

		///<summary>Converts a point in panelMain into a point in _bitmapShowing, with origin at UL.  If mount, then it's coords within entire mount.</summary>
		private PointF ControlPointToBitmapPointF(Point pointPanel) {
			if(!IsDocumentShowing() && !IsMountShowing()) {
				return pointPanel;
			}
			//because we're going backward from all the other rendering, each step is the "opposite".
			Matrix matrix=new Matrix();
			//to center of screen
			matrix.Translate(-panelMain.Width/2,-panelMain.Height/2,MatrixOrder.Append);
			//scale
			matrix.Scale(1f/ZoomSliderValue*100f,1f/ZoomSliderValue*100f,MatrixOrder.Append);//1 if no scale
			//from center of screen to center of crop area (because _pointTranslation is in image coords
			matrix.Translate(-_pointTranslation.X,-_pointTranslation.Y,MatrixOrder.Append);
			if(IsMountShowing()){
				//mounts don't get rotated
				matrix.Translate(_mountShowing.Width/2f,_mountShowing.Height/2f,MatrixOrder.Append);
				PointF[] pointFs2={pointPanel };
				matrix.TransformPoints(pointFs2);
				return pointFs2[0];
			}
			//from center of crop area to center image
			//This step is not intuitive because our crop coordinates are positive to UR instead of the LR that we are using here.
			matrix.Translate(GetDocumentShowing(0).CropX,-GetDocumentShowing(0).CropY,MatrixOrder.Append);
			if(GetBitmapShowing(0) is null){
				return Point.Empty;
			}
			//Rotate around center of image
			matrix.Rotate(-GetDocumentShowing(0).DegreesRotated,MatrixOrder.Append);
			if(GetDocumentShowing(0).IsFlipped){
				Matrix matrixFlip=new Matrix(-1,0,0,1,0,0);
				matrix.Multiply(matrixFlip,MatrixOrder.Append);
			}
			//Translate from center of image to UL corner of image
			matrix.Translate(GetBitmapShowing(0).Width/2,GetBitmapShowing(0).Height/2,MatrixOrder.Append);
			PointF[] pointFArray={pointPanel };
			matrix.TransformPoints(pointFArray);
			return pointFArray[0];
		}

		///<summary>The thumbnail is retrieved in Documents.GetThumbnail.</summary>
		private void CreateDocumentThumbnail(bool isChanged=false) {//isChanged: what is shown was changed here
			using Bitmap bitmap=MakeDocumentThumbnail();
			if(bitmap==null) {
				return;
			}
			if(IsReadThroughApi) {
				KeepSmallPicture(bitmap,isChanged);
				return;
			}
			Document document=GetDocumentShowing(0);
			string pathThumbnails=Path.Combine(PatFolder,"Thumbnails");
			if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ && !Directory.Exists(pathThumbnails)) {
				try {
					Directory.CreateDirectory(pathThumbnails);
				}
				catch{
					return;
				}
			}
			if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ) {
				string fileNameFull=StoredFiles.TryGetThumbnailPath(PatFolder,document);
				if(fileNameFull==null) {
					return;
				}
				if(File.Exists(fileNameFull)) {
					try {
						File.Delete(fileNameFull);
					}
					catch (Exception ex) {
						ex.DoNothing();
					}
				}
				try {
					PictureFile.Save(bitmap,fileNameFull);
				}
				catch(Exception ex) {
					ex.DoNothing();
				}
			}
		}

		///<summary>The single image that is shown, 100 by 100. Null when no picture is shown.</summary>
		private Bitmap MakeDocumentThumbnail() {
			if(!IsDocumentShowing()) {
				return null;
			}
			Document document=GetDocumentShowing(0);
			Bitmap bitmapOriginal=GetBitmapShowing(0);
			if(document==null || bitmapOriginal==null || bitmapOriginal.Height==0) {
				return null;
			}
			Bitmap bitmap=new Bitmap(100,100);
			using Graphics g=Graphics.FromImage(bitmap);
			g.TranslateTransform(50,50);//Center
			g.InterpolationMode=InterpolationMode.HighQualityBicubic;
			g.CompositingQuality=CompositingQuality.HighQuality;
			g.SmoothingMode=SmoothingMode.HighQuality;
			g.PixelOffsetMode=PixelOffsetMode.HighQuality;
			float scale;
			if(document.CropW>0 || document.CropH>0) {//If image is cropped, scale based upon the cropped section
				scale=ImageTools.CalcScaleFit(new Size(100,100),new Size(document.CropW,document.CropH),0);
			}
			else {
				scale=ImageTools.CalcScaleFit(new Size(100,100),new Size(bitmapOriginal.Width,bitmapOriginal.Height),0);
			}
			g.ScaleTransform(scale,scale);
			DrawDocument(g);
			return bitmap;
		}

		///<summary>The thumbnail is retrieved in Mounts.GetThumbnail.</summary>
		private void CreateMountThumbnail(bool isChanged=false){
			using Bitmap bitmap=MakeMountThumbnail();
			if(bitmap==null){
				return;
			}
			if(IsReadThroughApi){
				KeepSmallPicture(bitmap,isChanged);
				return;
			}
			string pathThumbnails=Path.Combine(PatFolder,"Thumbnails");
			if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ && !Directory.Exists(pathThumbnails)) {
				try {
					Directory.CreateDirectory(pathThumbnails);
				} 
				catch{
					return;
				}
			}
			string fileName="Mount"+_mountShowing.MountNum.ToString()+".jpg";
			string fileNameFull=Path.Combine(PatFolder,"Thumbnails",fileName);
			//todo: if storage in db
			if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ) {
				if(File.Exists(fileNameFull)) {
					try {
						File.Delete(fileNameFull);
					}
					catch (Exception ex) {
						ex.DoNothing();
					}
				}
				try {
					PictureFile.Save(bitmap,fileNameFull);
				}
				catch(Exception ex) {
					ex.DoNothing();
				}
			}
		}

		///<summary>The mount that is shown, 100 by 100. Null when it has no size.</summary>
		private Bitmap MakeMountThumbnail(){
			if(_mountShowing.Height==0){
				return null;
			}
			Bitmap bitmap=new Bitmap(100,100);
			using Graphics g=Graphics.FromImage(bitmap);
			g.TranslateTransform(50,50);//Center
			//scale it slightly smaller so that the right pixels won't get cut off
			float scale=ImageTools.CalcScaleFit(new Size(99,99),new Size(_mountShowing.Width,_mountShowing.Height),0);
			g.ScaleTransform(scale,scale);
			DrawMount(g);
			return bitmap;
		}

		///<summary>For API. Downloads the file contained in a document's note field, if there is one to be downloaded. The address, which must be the practice's own server's (NoteFileAddress), is prepended with a "_download_:" prefix or a base64 string with a "_rawBase64_:" prefix, which is removed upon successful download. The new file is saved in the current patient's folder.  </summary>
		private void DownloadDocumentNoteFile(NodeTypeAndKey nodeTypeAndKey) {
			Document document=GetDocumentShowing(0);
			if(document==null) {
				return;
			}
			string downloadPrefix="_download_:";
			string base64Prefix="_rawBase64_:";
			if(IsReadThroughApi) {//READS-IMAGES: the answer says that the note holds a file, and not the note
				if(_imageViewDataShown?.IsNoteFile(document.DocNum)!=true) {
					return;
				}
				Document documentWhole=null;
				if(!ImageSaveL.TryRead(() => documentWhole=DocumentSaves.ReadWhole(document.DocNum))) {
					return;
				}
				document=documentWhole;
			}
			if(!document.Note.StartsWith(downloadPrefix) && !document.Note.StartsWith(base64Prefix)) { //only process notes that contain a url or base64
				return;
			}
			ProgressWin progressOD=new ProgressWin();
			Document documentImported=new Document();
			if(document.Note.StartsWith(downloadPrefix)) {
				Uri uri=NoteFileAddress.GetAllowed(document.Note.Substring(downloadPrefix.Length));
				if(uri==null) {
					MsgBox.Show(this,"The file of this document is not here: its note has the address where it is, outside the practice's server, and Open PMS does not fetch files from there. Please import the file.");
					return;
				}
				string tempFileName=ODFileUtils.CombinePaths(PrefC.GetTempFolderPath(),PatientCur.PatNum.ToString()+Path.GetExtension(uri.AbsolutePath));
				progressOD.StartingMessage=Lan.g(this,"Downloading file from url")+"...";
				progressOD.ActionMain=() => {
					NoteFileAddress.Fetch(uri,tempFileName);
					progressOD.CancellationToken.ThrowIfCancellationRequested();//Cancelled during the download: nothing is imported (S3a-1b).
					if(ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: the document stays, and gets the file
						documentImported=DocumentSaves.ConvertNote(document,ImageFile.Of(tempFileName),Path.GetExtension(tempFileName));
						File.Delete(tempFileName);
						return;
					}
					documentImported=ImageStore.Import(tempFileName,document.DocCategory,PatientCur);
					File.Delete(tempFileName);
				};
			}
      else if(document.Note.StartsWith(base64Prefix)) {
				string base64=document.Note.Substring(base64Prefix.Length);
				string extension=StringTools.SubstringBefore(base64,"_");
				base64=base64.Substring(extension.Length+1); //trim extension from base64 string
				byte[] byteArray=Convert.FromBase64String(base64);
				string tempFileName=ODFileUtils.CombinePaths(PrefC.GetTempFolderPath(),PatientCur.PatNum.ToString()+extension);
				progressOD.StartingMessage=Lan.g(this,"Converting file from base64")+"...";
				progressOD.ActionMain=() => {
					if(ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: the API has the note, and makes the file of it
						documentImported=DocumentSaves.ConvertNote(document,null,"");
						return;
					}
					File.WriteAllBytes(tempFileName,byteArray);
					progressOD.CancellationToken.ThrowIfCancellationRequested();//Cancelled: nothing is imported (S3a-1b).
					documentImported=ImageStore.Import(tempFileName,document.DocCategory,PatientCur);
					File.Delete(tempFileName);
				};
			}
			try {
				progressOD.ShowDialog();
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//MA-ROUTE-IMAGES
				SetupListsL.ShowRefusal(ex);
				if(ex is OpenPmsDentalBusiness.Api.ApiDeletedElsewhereException) {
					EventFillTree?.Invoke(this,true);
				}
				return;
			}
			catch(Exception e) {
				MsgBox.Show(this,"Unable to download file.");
				return;
			}
			if(progressOD.IsCancelled) {
				return;
			}
			if(!ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: else it is the same document
				Documents.Delete(document);
				documentImported.Description=document.Description;
				documentImported.DocCategory=document.DocCategory;
				documentImported.ImgType=document.ImgType;
				documentImported.DateCreated=document.DateCreated;
				documentImported.ToothNumbers=document.ToothNumbers;
				documentImported.ProvNum=document.ProvNum;
				documentImported.PrintHeading=document.PrintHeading;
				Documents.Update(documentImported);
			}
			EventFillTree?.Invoke(this,false);//updates tree to immediately include new file
			NodeTypeAndKey nodeTypeAndKey2=new NodeTypeAndKey(EnumImageNodeType.Document,documentImported.DocNum);
			EventSelectTreeNode?.Invoke(this,nodeTypeAndKey2);
		}

		///<summary>includeDrawings false leaves out the drawings, for Copy without drawings.</summary>
		private void DrawDocument(Graphics g,bool includeDrawings=true){
			Document document=GetDocumentShowing(0);
			//we're at the center of the crop area, and working in image coordinates
			if(document.CropW>0 && document.CropH>0){
				g.SetClip(new Rectangle(-document.CropW/2,-document.CropH/2,document.CropW,document.CropH));
			}
			//Translate from center of crop area to center of image
			//This step is not intuitive because our crop coordinates are positive to UR instead of the LR that we are using here.
			g.TranslateTransform(-document.CropX,document.CropY);
			//rotate around center of image
			g.RotateTransform(document.DegreesRotated);
			if(document.IsFlipped){
				Matrix matrix=new Matrix(-1,0,0,1,0,0);
				g.MultiplyTransform(matrix);
			}
			//Translate from center of image to UL corner of image
			g.TranslateTransform(-GetBitmapShowing(0).Width/2,-GetBitmapShowing(0).Height/2);
			g.DrawImage(GetBitmapShowing(0),0,0,GetBitmapShowing(0).Width,GetBitmapShowing(0).Height);
			if(includeDrawings){
				DrawDrawings(-document.DegreesRotated,g);
			}
			g.ResetClip();
			if(_rectangleCrop.Width>0 && _rectangleCrop.Height>0) {//Drawn last so it's on top.
				g.ResetTransform();//panel coords
				g.DrawRectangle(Pens.Blue,_rectangleCrop);
			}
		}

		/// <summary>Draws an image on the given XGraphics object. Used for PDFs. Logic is similar to DrawDocument with the necessary changes needed to make XGraphics happy.</summary>
		private void DrawImageToPDF(Document document, XGraphics xg) {
			XGraphicsState xGraphicsState=xg.Save();
			//we're at the center of the crop area, and working in image coordinates
			if(document.CropW>0 && document.CropH>0) {
				xg.IntersectClip(new Rectangle((int)GraphicsHelper.PixelsToPoints(-document.CropW/2),(int)GraphicsHelper.PixelsToPoints(-document.CropH/2),
				(int)GraphicsHelper.PixelsToPoints(document.CropW),
				(int)GraphicsHelper.PixelsToPoints(document.CropH)));
			}
			//Translate from center of crop area to center of image
			//This step is not intuitive because our crop coordinates are positive to UR instead of the LR that we are using here.
			xg.TranslateTransform(GraphicsHelper.PixelsToPoints(-document.CropX),GraphicsHelper.PixelsToPoints(document.CropY));
			//rotate around center of image
			xg.RotateTransform(document.DegreesRotated);
			if(document.IsFlipped) {
				Matrix matrix = new Matrix(-1,0,0,1,0,0);
				xg.MultiplyTransform(matrix);
			}
			//Translate from center of image to UL corner of image
			xg.TranslateTransform(GraphicsHelper.PixelsToPoints(-GetBitmapShowing(0).Width/2),
				GraphicsHelper.PixelsToPoints(-GetBitmapShowing(0).Height/2));
			XImage xImage=XImage.FromGdiPlusImage(GetBitmapShowing(0));
			xg.DrawImage(xImage,
				0,
				0,
				GraphicsHelper.PixelsToPoints(xImage.PixelWidth),
				GraphicsHelper.PixelsToPoints(xImage.PixelHeight));
			xImage.Dispose();
			xImage=null;
			DrawDrawings(-document.DegreesRotated,xg:xg);
			xg.Restore(xGraphicsState);
			if(_rectangleCrop.Width>0 && _rectangleCrop.Height>0) {//Drawn last so it's on top.
				xg.Restore(xGraphicsState);//panel coords
				xg.DrawRectangle(Pens.Blue,_rectangleCrop);
			}
		}

		///<summary>Used for drawing on screen in real time and also for drawing to printer. includeDrawings false leaves out the drawings, for Copy without drawings.</summary>
		private void DrawMount(Graphics g,bool includeDrawings=true){
			//we're at center of the mount, and working in mount coordinates
			//translate to UL of mount
			g.TranslateTransform(-_mountShowing.Width/2f,-_mountShowing.Height/2f);
			using SolidBrush solidBrushBack=new SolidBrush(_mountShowing.ColorBack);
			g.FillRectangle(solidBrushBack,0,0,_mountShowing.Width,_mountShowing.Height);
			for(int i=0;i<_listMountItems.Count;i++){
				if(_isDraggingMount && i==_idxSelectedInMount){// && _dateTimeMouseDown.AddMilliseconds(600) < DateTime.Now){//_pointDragStart!=_pointDragNow){
					continue;//we'll paint this one after the loop
				}
				if(_listMountItems[i].ItemOrder==-1){//unmounted
					continue;
				}
				DrawMountOne(g,i);
				DrawMountOneBigNumber(g,i);
			}
			if(_isDraggingMount && _idxSelectedInMount>-1){// && _dateTimeMouseDown.AddMilliseconds(600) < DateTime.Now){//_pointDragStart!=_pointDragNow){
				DrawMountOne(g,_idxSelectedInMount);
			}
			//SELECT * FROM document WHERE patnum=293 AND mountitemnum > 0
			//outlines:
			using Pen penOutline=new Pen(ColorOD.Gray(100));
			for(int i=0;i<_listMountItems.Count;i++){
				if(_listMountItems[i].ItemOrder==-1){//unmounted
					continue;
				}
				g.DrawRectangle(penOutline,_listMountItems[i].Xpos,_listMountItems[i].Ypos,
					_listMountItems[i].Width,_listMountItems[i].Height);//silver is 50% black
			}
			if(includeDrawings){
				DrawDrawings(0,g);
			}
			//yellow outline of selected
			if(_idxSelectedInMount!=-1){
				g.DrawRectangle(Pens.Yellow,_listMountItems[_idxSelectedInMount].Xpos,_listMountItems[_idxSelectedInMount].Ypos,
					_listMountItems[_idxSelectedInMount].Width,_listMountItems[_idxSelectedInMount].Height);
			}
			//IMG-VIEW2: the slot a dragged image would go into: a faint accent fill and a thick two-tone outline (a fiftieth of the mount's shorter
			//side), the light accent inside the strong one, so it reads on a black mount and on a white one
			if(_idxDropHighlight>-1 && _idxDropHighlight<_listMountItems.Count && includeDrawings){
				MountItem mountItemDrop=_listMountItems[_idxDropHighlight];
				float widthPen=Math.Max(2,Math.Min(_mountShowing.Width,_mountShowing.Height)/50f);
				using SolidBrush brushDrop=new SolidBrush(Color.FromArgb(60,UiTheme.AccentSubtle));
				g.FillRectangle(brushDrop,mountItemDrop.Xpos,mountItemDrop.Ypos,mountItemDrop.Width,mountItemDrop.Height);
				using Pen penDrop=new Pen(UiTheme.Accent,widthPen);
				g.DrawRectangle(penDrop,mountItemDrop.Xpos+widthPen/2,mountItemDrop.Ypos+widthPen/2,mountItemDrop.Width-widthPen,mountItemDrop.Height-widthPen);
				using Pen penDropInner=new Pen(UiTheme.AccentSubtle,widthPen/2);
				g.DrawRectangle(penDropInner,mountItemDrop.Xpos+widthPen*1.25f,mountItemDrop.Ypos+widthPen*1.25f,mountItemDrop.Width-widthPen*2.5f,
					mountItemDrop.Height-widthPen*2.5f);
			}
		}

		/// <summary>Draws image draws on the passed in graphics object. Set xg if drawing on a PDF, otherwise set g.</summary>
		private void DrawDrawings(float rotateText,Graphics g=null,XGraphics xg=null){
			for(int i=0;i<_listImageDraws.Count;i++){
				if(!IsDrawingShown(_listImageDraws[i],out Rectangle? rectangleSlot)) {
					continue;
				}
				if(g!=null && xg==null) {
					GraphicsState graphicsState=g.Save();
					if(rectangleSlot!=null) {
						g.SetClip(rectangleSlot.Value,CombineMode.Intersect);//within its slot, as the image itself
					}
					DrawDrawing(rotateText,_listImageDraws[i],g);
					g.Restore(graphicsState);
					continue;
				}
				if(g==null && xg!=null) {
					DrawDrawingPDF(rotateText,_listImageDraws[i],xg);
				}
			}
		}

		///<summary>Whether a drawing is on the screen: what is hidden, or has no place in what shows, is neither drawn nor hit by any tool (bug 84). rectangleSlot: the slot it shows
		///within, or null.</summary>
		private bool IsDrawingShown(ImageDraw imageDraw,out Rectangle? rectangleSlot){
			rectangleSlot=null;
			if(!_showDrawingsOD && imageDraw.ImageAnnotVendor==EnumImageAnnotVendor.OpenDental){
				return false;
			}
			if(imageDraw.ImageAnnotVendor==EnumImageAnnotVendor.Pearl){//This is an AI drawing
				if(!Programs.IsEnabled(ProgramName.Pearl)) {//AI program is disabled
					return false;
				}
				if(!_showDrawingsPearl || !_listPearlCategoriesShown.Contains(imageDraw.PearlLayer)) {//AI drawing is hidden
					return false;
				}
			}
			return IsDrawingInPlace(imageDraw,out rectangleSlot);//Don't draw drawings for unmounted documents.
		}

		///<summary>For the hit tests: whether a drawing is on the screen at this point, in bitmap or mount coords. Outside its slot it is not drawn.</summary>
		private bool IsDrawingShownAt(ImageDraw imageDraw,PointF pointF){
			return IsDrawingShown(imageDraw,out Rectangle? rectangleSlot) && (rectangleSlot==null || rectangleSlot.Value.Contains(Point.Round(pointF)));
		}

		///<summary>False for a drawing that has no place in what shows: in a mount the findings of an image that is not in a slot, on a single image one
		///whose points are not in the image's pixels. rectangleSlot: the slot it shows within, or null.</summary>
		private bool IsDrawingInPlace(ImageDraw imageDraw,out Rectangle? rectangleSlot){
			if(IsMountShowing()) {
				return MountRegroup.IsShownInMount(imageDraw,_listMountItems,_documentArrayShowing,out rectangleSlot);
			}
			rectangleSlot=null;
			return imageDraw.MountNum==0;
		}

		/// <summary>Draws one drawing on an XGraphics object. Used for PDFs. This logic is similar to DrawDrawing with the necessary changes needed to draw using XGraphics.</summary>
		private void DrawDrawingPDF(float rotateText,ImageDraw imageDraw,XGraphics xg) {
			if(imageDraw.DrawType==ImageDrawType.Text){
				XGraphicsState graphicsState=xg.Save();
				XPoint xpoint=imageDraw.GetTextPointPDF();
				xg.TranslateTransform(xpoint.X,xpoint.Y);
				using Font font=new Font(FontFamily.GenericSansSerif,imageDraw.GetFontSize());
				string str=GetTextDrawn(imageDraw);
				SizeF sizeF=ImageHelper.MeasureTextInPoints(str,font);
				Rectangle rectangle=new Rectangle(new Point(0,0),new Size((int)sizeF.Width,(int)sizeF.Height));
				xg.RotateTransform(rotateText);
				if(imageDraw.ColorBack!=Color.Empty){
					XBrush xbrushBack=new SolidBrush(imageDraw.ColorBack);
					xg.DrawRectangle(xbrushBack,rectangle);
				}
				XBrush xbrush=new SolidBrush(imageDraw.ColorDraw);
				XFont xfont=ImageHelper.GetXFont(str,font);
				xg.DrawString(str,xfont,xbrush,rectangle,XStringFormats.Center);
				xg.Restore(graphicsState);
			}
			if(imageDraw.DrawType==ImageDrawType.Pen
				|| imageDraw.DrawType==ImageDrawType.Line)
			{
				xg.SmoothingMode=XSmoothingMode.HighQuality;
				List<XPoint> listXPoints=imageDraw.GetPointsForPDF();
				XPen pen=new XPen(imageDraw.ColorDraw,2);//2 pixels wide
				XBrush xbrush=new SolidBrush(imageDraw.ColorDraw);
				for(int p=1;p<listXPoints.Count;p++){//start at the second point.
					xg.DrawLine(pen,listXPoints[p-1],listXPoints[p]);
					RectangleF rectangleF=new RectangleF((float)listXPoints[p].X-1,(float)listXPoints[p].Y-1,2,2);
					xg.DrawEllipse(xbrush,rectangleF);
				}
			}
			if(imageDraw.DrawType==ImageDrawType.Polygon && imageDraw.GetPoints().Count>0){//bug 74
				xg.SmoothingMode=XSmoothingMode.HighQuality;
				List<XPoint> listXPoints=imageDraw.GetPointsForPDF();
				XBrush xbrush=new SolidBrush(imageDraw.ColorDraw);
				xg.DrawPolygon(xbrush,listXPoints.ToArray(),XFillMode.Alternate);
			}
			//for the measurement hover effect:
			if(!_stringMeasure.IsNullOrEmpty()){
				XBrush xbrush=new SolidBrush(ColorTextBack);
				float fontSize=8f/(float)ZoomSliderValue*100f;
				using Font font=new Font(FontFamily.GenericSansSerif,fontSize);
				XFont xfont=ImageHelper.GetXFont(_stringMeasure,font);
				SizeF size=xg.MeasureString(_stringMeasure,font).ToSizeF();
				Rectangle rectangle=new Rectangle(_pointMeasureText,size.ToSize());
				xg.DrawRectangle(xbrush,rectangle);
				XBrush xbrushText=new SolidBrush(ColorFore);
				GraphicsHelper.DrawStringX(xg,_stringMeasure,xfont,xbrush,rectangle,HorizontalAlignment.Left);
				xg.DrawString(_stringMeasure,font,xbrushText,_pointMeasureText);
			}
		}

		/// <summary>Draws one drawing on a Graphics object. Used for images.</summary>
		private void DrawDrawing(float rotateText, ImageDraw imageDraw, Graphics g) {
			if(imageDraw.DrawType==ImageDrawType.Text){
				GraphicsState graphicsState=g.Save();
				Point point=imageDraw.GetTextPoint();
				g.TranslateTransform(point.X,point.Y);
				using Font font=new Font(FontFamily.GenericSansSerif,imageDraw.GetFontSize());
				string str=GetTextDrawn(imageDraw);
				Size size= g.MeasureString(str,font).ToSize();//as large as DrawString draws it, at any scale of the screen
				Rectangle rectangle=new Rectangle(new Point(0,0),size);
				g.RotateTransform(rotateText);
				if(imageDraw.ColorBack!=Color.Empty){
					using SolidBrush brushBack=new SolidBrush(imageDraw.ColorBack);
					g.FillRectangle(brushBack,rectangle);
				}
				using SolidBrush solidBrush=new SolidBrush(imageDraw.ColorDraw);
				g.DrawString(str,font,solidBrush,0,0);
				g.Restore(graphicsState);
			}
			if(imageDraw.DrawType==ImageDrawType.Pen
				|| imageDraw.DrawType==ImageDrawType.Line)
			{
				g.SmoothingMode=SmoothingMode.HighQuality;
				List<PointF> listPointFs=imageDraw.GetPoints();
				using Pen pen=new Pen(imageDraw.ColorDraw,2);//2 pixels wide
				using SolidBrush solidBrush=new SolidBrush(imageDraw.ColorDraw);
				for(int p=1;p<listPointFs.Count;p++){//start at the second point.
					g.DrawLine(pen,listPointFs[p-1],listPointFs[p]);
					RectangleF rectangleF=new RectangleF(listPointFs[p].X-1,listPointFs[p].Y-1,2,2);
					g.FillEllipse(solidBrush,rectangleF);
				}
			}
			if(imageDraw.DrawType==ImageDrawType.Polygon && imageDraw.GetPoints().Count>0){//bug 74: GDI+ refuses one without points, and the whole image was not drawn
				g.SmoothingMode=SmoothingMode.HighQuality;
				List<PointF> listPointFs=imageDraw.GetPoints();
				using SolidBrush solidBrush=new SolidBrush(imageDraw.ColorDraw);
				g.FillPolygon(solidBrush,listPointFs.ToArray());
			}
			//for the measurement hover effect:
			if(!_stringMeasure.IsNullOrEmpty()){
				SolidBrush solidBrushBack=new SolidBrush(ColorTextBack);
				float fontSize=8f/(float)ZoomSliderValue*100f;
				using Font font=new Font(FontFamily.GenericSansSerif,fontSize);
				Size size= g.MeasureString(_stringMeasure,font).ToSize();
				Rectangle rectangle=new Rectangle(_pointMeasureText,size);
				g.FillRectangle(solidBrushBack,rectangle);				
				SolidBrush solidBrushText=new SolidBrush(ColorFore);
				g.DrawString(_stringMeasure,font,solidBrushText,_pointMeasureText);
			}
		}

		private void DrawMountOne(Graphics g,int i,bool translateToItemPos=true){
			GraphicsState graphicsStateMount=g.Save();
			//We are already in mount coords
			if(translateToItemPos){
				//translate from UL of mount to UL of mount item
				g.TranslateTransform(_listMountItems[i].Xpos,_listMountItems[i].Ypos);
			}
			if(_isDraggingMount && i==_idxSelectedInMount){// && _dateTimeMouseDown.AddMilliseconds(600) < DateTime.Now){//_pointDragStart!=_pointDragNow){
				g.TranslateTransform(_pointDragNow.X-_pointDragStart.X,_pointDragNow.Y-_pointDragStart.Y);
				//combined with the centering below, this has the effect of dragging based on center
				//we show the entire image when dragging, so no clip
			}
			else{
				g.SetClip(new Rectangle(0,0,_listMountItems[i].Width,_listMountItems[i].Height));
			}
			if(_listMountItems[i].TextShowing!=""){
				using SolidBrush solidBrushBack=new SolidBrush(_mountShowing.ColorTextBack);
				RectangleF rectangleF=new RectangleF(0,0,_listMountItems[i].Width,_listMountItems[i].Height);
				g.FillRectangle(solidBrushBack,rectangleF);
				using Font font=new Font(FontFamily.GenericSansSerif,LayoutManager.ScaleFontODZoom(_listMountItems[i].FontSize));
				using SolidBrush solidBrushFore=new SolidBrush(_mountShowing.ColorFore);
				string str=GetTextOfItem(_listMountItems[i]);
				str=Patients.ReplacePatient(str,GetPatientOfText(str),isLast:false);//This method makes a db call, but only when the tag that requires it is present.
				str=Mounts.ReplaceMount(str,_mountShowing,isLast:false);
				if(str.Contains("[SubscriberID]")) {//Only make db calls if the tag is used.
					str=InsSubs.ReplaceInsSub(str,GetInsSubForText(),isLast:false);
				}
				Clinic clinic=Clinics.GetClinic(PatientCur.ClinicNum);
				str=Clinics.ReplaceOffice(str,clinic);//finishes the text
				g.DrawString(str,font,solidBrushFore,rectangleF);
				g.Restore(graphicsStateMount);
				return;
			}
			if(_bitmapArrayShowing[i]==null){
				g.Restore(graphicsStateMount);
				return;
			}
			//translate from UL of mount item to center of mount item
			g.TranslateTransform(_listMountItems[i].Width/2f,_listMountItems[i].Height/2f);
			//We are now working in the center of the crop area
			float scale;
			if(_documentArrayShowing[i].CropW > 0 && _documentArrayShowing[i].CropH > 0){
				scale=(float)_listMountItems[i].Width/_documentArrayShowing[i].CropW;//example 100/200=.5 because image needs to be smaller
			}
			else{
				//We don't have a real crop, so this handles the math:
				scale=ImageTools.CalcScaleFit(
					sizeCanvas:new Size(_listMountItems[i].Width,_listMountItems[i].Height),//this is for proportions
					sizeImage:_bitmapArrayShowing[i].Size,
					degreesRotated:_documentArrayShowing[i].DegreesRotated);
			}
			g.ScaleTransform(scale,scale);
			//We are in bitmap coords from here down.
			//Translate from center of crop area to center of image
			//This step is not intuitive because our crop coordinates are positive to UR instead of the LR that we are using here.
			g.TranslateTransform(-_documentArrayShowing[i].CropX,_documentArrayShowing[i].CropY);
			//Rotate and flip
			g.RotateTransform(_documentArrayShowing[i].DegreesRotated);
			if(_documentArrayShowing[i].IsFlipped){
				Matrix matrix=new Matrix(-1,0,0,1,0,0);
				g.MultiplyTransform(matrix);
			}
			//Translate from center of image to UL corner of image
			g.TranslateTransform(-_bitmapArrayShowing[i].Width/2f,-_bitmapArrayShowing[i].Height/2f);
			//g.TranslateTransform(0,-_arrayBitmapsShowing[i].Height/2f);
			//g.InterpolationMode=InterpolationMode.HighQualityBicubic;//smooths image edges, but way too slow
			//Unlikely that anyone will care, but we could always do this just for rotated.  Or we could draw an antialiased rectangle around the edge.
			g.DrawImage(_bitmapArrayShowing[i],0,0,_bitmapArrayShowing[i].Width,_bitmapArrayShowing[i].Height);
			g.Restore(graphicsStateMount);
		}

		private void DrawMountOneBigNumber(Graphics g,int i){
			if(_bitmapArrayShowing[i]!=null){
				return;//only draw on empty spots
			}
			if(_documentArrayShowing[i]!=null && _hashSetDocNumsComing.Contains(_documentArrayShowing[i].DocNum)){
				return;//not empty: its picture is coming
			}
			if(_listMountItems[i].ItemOrder==0){//text item
				return;
			}
			GraphicsState graphicsStateMount=g.Save();
			g.TextRenderingHint=TextRenderingHint.AntiAlias;
			g.TranslateTransform(_listMountItems[i].Xpos,_listMountItems[i].Ypos);//UL of mount position
			g.TranslateTransform(_listMountItems[i].Width/2,_listMountItems[i].Height/2);//center
			//So that they all look the same, we use the short dimension
			float heightFontPoint=_listMountItems[i].Height/15f*(96f/72f);
			if(_listMountItems[i].Width<_listMountItems[i].Height){
				heightFontPoint=_listMountItems[i].Width/15f*(96f/72f);
			}
			using Font font=new Font(FontFamily.GenericSansSerif,heightFontPoint);
			SizeF sizeString=g.MeasureString(_listMountItems[i].ItemOrder.ToString(),font).ToSize();
			g.DrawString(_listMountItems[i].ItemOrder.ToString(),font,Brushes.Gray,-sizeString.Width/2,-sizeString.Height/2);
			g.Restore(graphicsStateMount);
		}

		///<summary>The size of a text's box as DrawDrawing draws it, for what is under the mouse. The font is that of the drawing: neither the screen's scale nor the program's zoom changes it here.</summary>
		private Size MeasureTextDrawn(string str,Font font){
			using Graphics g=panelMain.CreateGraphics();
			return g.MeasureString(str,font).ToSize();
		}

		private void EraseAt(PointF pointF){
			float circleRadius=5f/(float)ZoomSliderValue*100f;//example: zoomed out, 5/60*100=8.3, so eraser circle covers a larger area of image
			float testRadius=6f/(float)ZoomSliderValue*100f;
			int circleDiameter=(int)(12f/(float)ZoomSliderValue*100f);
			PointF pointFCircleCenter=new PointF(pointF.X+circleRadius,pointF.Y+circleRadius);//adjusted because tip is actually at UL of a cursor
			//look for any lines that intersect the "eraser".
			//since the line segments are so short, it's sufficient to check end points.
			for(int i=0;i<_listImageDraws.Count;i++) {
				if(_listImageDraws[i].ImageAnnotVendor==EnumImageAnnotVendor.Pearl || !IsDrawingShownAt(_listImageDraws[i],pointF)) {
					continue;
				}
				if(_listImageDraws[i].DrawType==ImageDrawType.Line
					|| _listImageDraws[i].DrawType==ImageDrawType.Pen
					|| _listImageDraws[i].DrawType==ImageDrawType.Polygon)
				{
					List<PointF> listPointFs=_listImageDraws[i].GetPoints();
					for(int p=1;p<listPointFs.Count;p++) {
						if(!HitTestLine(listPointFs[p-1],listPointFs[p],pointFCircleCenter,testRadius)){
							continue;
						}
						ImageDraws.Delete(_listImageDraws[i].ImageDrawNum);
						_listImageDraws.RemoveAt(i);
						panelMain.Invalidate();
						return;
					}
				}
				if(_listImageDraws[i].DrawType==ImageDrawType.Polygon && _listImageDraws[i].GetPoints().Count>0){
					//This supports deleting a polygon by clicking in the middle
					List<PointF> listPointFs=_listImageDraws[i].GetPoints();
					using GraphicsPath graphicsPath=new GraphicsPath();
					graphicsPath.AddLines(listPointFs.ToArray());
					Region region=new Region(graphicsPath);
					if(region.IsVisible(pointFCircleCenter.X,pointFCircleCenter.Y)){//IsVisible really means contains
						ImageDraws.Delete(_listImageDraws[i].ImageDrawNum);
						_listImageDraws.RemoveAt(i);
						panelMain.Invalidate();
						return;
					}
				}
				if(_listImageDraws[i].DrawType==ImageDrawType.Text){
					Point pointText=_listImageDraws[i].GetTextPoint();
					string str=GetTextDrawn(_listImageDraws[i],isOnScreen:true);
					using Font font=new Font(FontFamily.GenericSansSerif,_listImageDraws[i].GetFontSize());
					Size sizeText=MeasureTextDrawn(str,font);
					//this isn't really the rectangle where the text is.  It's adjusted for the eraser size.
					Rectangle rectangleText=new Rectangle(pointText.X-circleDiameter,pointText.Y-circleDiameter,
						sizeText.Width+circleDiameter,sizeText.Height+circleDiameter);
					if(!rectangleText.Contains(Point.Round(pointF))){
						continue;
					}
					ImageDraws.Delete(_listImageDraws[i].ImageDrawNum);
					_listImageDraws.RemoveAt(i);
					panelMain.Invalidate();
					return;
				}
			}
		}

		///<summary>Gets the DefNum of the category that something new goes to: that of the current selection, unless it is hidden. An image that goes into the mount that shows is in the mount's
		///category, hidden or not.</summary>
		private long GetCurrentCategory() {
			if(_nodeTypeKeyCatSelected==null || _nodeTypeKeyCatSelected.ImageNodeType==EnumImageNodeType.None || _nodeTypeKeyCatSelected.DefNumCategory==0) {//No Image Category selected.
				return Defs.GetImageCategoryForNew(0);
			}
			if(IsMountShowing()) {
				return _nodeTypeKeyCatSelected.DefNumCategory;
			}
			return Defs.GetImageCategoryForNew(_nodeTypeKeyCatSelected.DefNumCategory);
		}

		///<summary>Only for Pearl. Pass in bitmap or mount coords. Looks for polygon or square (Line) that meets criteria for hover. Returns index within _listImageDraws, or -1 if no hit.</summary>
		private int HitTestHover(PointF pointfBitmap){
			//The only Pearl types that have details to hover on are polyAnnotations and boxAnnotations
			if(!Programs.IsEnabled(ProgramName.Pearl)){
				return -1;
			}
			for(int i=0;i<_listImageDraws.Count;i++){
				if(_listImageDraws[i].ImageAnnotVendor!=EnumImageAnnotVendor.Pearl){
					continue;
				}
				if(_listImageDraws[i].Details==""){//nothing to show
					continue;
				}
				if(_listImageDraws[i].DrawType!=ImageDrawType.Polygon
					&& _listImageDraws[i].DrawType!=ImageDrawType.Line)//treat it like a closed polygon for hit test
				{
					continue;
				}
				if(_listImageDraws[i].PearlLayer==OpenPmsDentalBusiness.Pearl.EnumCategoryOD.Measurements || !IsDrawingShownAt(_listImageDraws[i],pointfBitmap)) {
					continue;
				}
				List<PointF> listPointFs=_listImageDraws[i].GetPoints();
				using GraphicsPath graphicsPath=new GraphicsPath();
				graphicsPath.AddLines(listPointFs.ToArray());
				Region region=new Region(graphicsPath);
				if(region.IsVisible(pointfBitmap.X,pointfBitmap.Y)){//IsVisible really means contains
					return i;
				}
			}
			return -1;
		}

		///<summary>After an image of the mount was saved at another place or with another crop, rotation or flip, and the display's arrays say so: its AI
		///findings follow it (MountRegroup.MoveAiDrawings). documentOld: the document as it was, in the slot idxFrom; it is in idxTo now.</summary>
		private void MoveFindings(Document documentOld,int idxFrom,int idxTo){
			if(ImagesCalls.IsOn()){//MA-ROUTE-IMAGES: the API moved them in the image's own save
				RefreshDraws();
				return;
			}
			Bitmap bitmap=_bitmapArrayShowing[idxTo];
			MountRegroup.MoveAiDrawings(documentOld,_listMountItems[idxFrom],_documentArrayShowing[idxTo],_listMountItems[idxTo],
				x => bitmap==null ? ImageStore.GetImageSize(x,PatFolder) : bitmap.Size);
			_listImageDraws=ImageDraws.RefreshForMount(_mountShowing.MountNum);
		}

		///<summary>FB-1: viewing mode's drag and drop between slots. The image of idxFrom moves to idxTo, or the two images swap when idxTo
		///holds one; each moved image loses its crop (it is fitted to its new slot) and gets its new slot's teeth, as Adjust mode's drag does. The
		///same permissions as Adjust mode: ImageEdit for the mount's date, and SignedImageEdit for a signed image. Nothing happens for the same
		///slot, a text item or outside the slots.</summary>
		private void MoveImageToSlot(int idxFrom,int idxTo){
			if(idxFrom<0 || idxTo<0 || idxFrom==idxTo || idxFrom>=_listMountItems.Count || idxTo>=_listMountItems.Count
				|| _documentArrayShowing[idxFrom]==null || _listMountItems[idxTo].ItemOrder<=0)
			{
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ImageEdit,_mountShowing.DateCreated)) {
				return;
			}
			Document documentFrom=_documentArrayShowing[idxFrom];
			Document documentTo=_documentArrayShowing[idxTo];
			if(!ImageSignaturePermissions.IsAuthorizedForSigned(new List<Document> { documentFrom,documentTo })) {
				return;
			}
			Document documentFromOld=documentFrom.Copy();
			if(ImagesCalls.IsOn()) {//MA-ROUTE-IMAGES: both in one save
				if(!TryPlaceRouted(documentFrom,documentFromOld,_listMountItems[idxTo],documentTo,null,idxFrom)) {
					return;
				}
				SwapShown(idxFrom,idxTo);
				SelectAfterMove(idxTo);
				return;
			}
			documentFrom.MountItemNum=_listMountItems[idxTo].MountItemNum;
			documentFrom.CropX=0;
			documentFrom.CropY=0;
			documentFrom.CropW=0;
			documentFrom.CropH=0;
			documentFrom.ToothNumbers=ImageTeeth.GetTeethAfterMove(documentFrom.ToothNumbers,_listMountItems[idxFrom].ToothNumbers,
				_listMountItems[idxTo].ToothNumbers);
			Documents.Update(documentFrom,documentFromOld);
			Document documentToOld=documentTo?.Copy();
			if(documentTo!=null){
				documentTo.MountItemNum=_listMountItems[idxFrom].MountItemNum;
				documentTo.CropX=0;
				documentTo.CropY=0;
				documentTo.CropW=0;
				documentTo.CropH=0;
				documentTo.ToothNumbers=ImageTeeth.GetTeethAfterMove(documentTo.ToothNumbers,_listMountItems[idxTo].ToothNumbers,
					_listMountItems[idxFrom].ToothNumbers);
				Documents.Update(documentTo,documentToOld);
			}
			Bitmap bitmapFrom=_bitmapArrayShowing[idxFrom];//no dispose, just ref
			_bitmapArrayShowing[idxFrom]=_bitmapArrayShowing[idxTo];
			_bitmapArrayShowing[idxTo]=bitmapFrom;
			_documentArrayShowing[idxFrom]=documentTo;
			_documentArrayShowing[idxTo]=documentFrom;
			MoveFindings(documentFromOld,idxFrom,idxTo);
			if(documentTo!=null){
				MoveFindings(documentToOld,idxTo,idxFrom);
			}
			SelectAfterMove(idxTo);
		}

		private void SelectAfterMove(int idxTo){
			_idxSelectedInMount=idxTo;
			LoadBitmap(_idxSelectedInMount,EnumLoadBitmapType.OnlyRaw);
			EnableToolBarButtons();
			SetWindowingSlider();
			ThumbnailRefresh();
		}

		///<summary>Pass in panel or mount coords. Returns index of item in mount, or -1 if no hit.</summary>
		private int HitTestInMount(int x,int y,bool isMountCoords=false,bool includeText=false){
			if(_listMountItems==null){
				return -1;
			}
			Point pointMount;
			if(isMountCoords){
				pointMount=new Point(x,y);
			}
			else{
				pointMount=ControlPointToBitmapPoint(new Point(x,y));
			}
			for(int i=0;i<_listMountItems.Count;i++){
				if(_listMountItems[i].ItemOrder==0){
					if(!includeText){
						continue;
					}
				}
				if(_listMountItems[i].ItemOrder==-1){//unmounted
					continue;
				}
				Rectangle rectangle=new Rectangle(_listMountItems[i].Xpos,_listMountItems[i].Ypos,_listMountItems[i].Width,_listMountItems[i].Height);
				if(rectangle.Contains(pointMount)){
					return i;
				}
			}
			return -1;
		}

		///<summary>Returns true for hit.</summary>
		private bool HitTestLine(PointF pointFEnd1,PointF pointFEnd2,PointF pointFToTest,float testRadius){
			float x1=pointFEnd1.X;
			float y1=pointFEnd1.Y;
			float x2=pointFEnd2.X;
			float y2=pointFEnd2.Y;
			float x0=pointFToTest.X;
			float y0=pointFToTest.Y;
			float lengthLine=(float)Math.Sqrt(Math.Pow(x2-x1,2)+Math.Pow(y2-y1,2));
			float distPointToLine=Math.Abs((x2-x1)*(y1-y0)-(x1-x0)*(y2-y1)) / lengthLine;//this distance is always perpendicular
			if(distPointToLine>testRadius){
				return false;
			}
			//So it's close to the line of infinite length that runs through the two end points.
			//We must now determine if it it's beyond the end points or not.
			//This is done by calculating the maximum distance from the point to either end, which is a triangle hypotenuse.
			float distToEnd1=(float)Math.Sqrt(Math.Pow(x1-x0,2)+Math.Pow(y1-y0,2));
			float distToEnd2=(float)Math.Sqrt(Math.Pow(x2-x0,2)+Math.Pow(y2-y0,2));
			float distMax=(float)Math.Sqrt(Math.Pow(lengthLine,2)+Math.Pow(distPointToLine,2));
			if(distToEnd1<=distMax && distToEnd2<=distMax){
				return true;
			}
			//Intersection point lies outside bounds of the main line, so probably ignore it.
			//But it might be close to an end
			if(distToEnd1>testRadius && distToEnd2>testRadius){
				//nope
				return false;
			}
			//So it's beyond the bounds, but close to an end. 
			return true;
		}
		
		///<summary>Pass in panel coords because of text rotation. Returns index of text item, or -1 if no hit.</summary>
		private int HitTestText(Point pointPanel){
			PointF pointFInBitmap=ControlPointToBitmapPointF(pointPanel);
			for(int i=0;i<_listImageDraws.Count;i++){
				if(_listImageDraws[i].DrawType!=ImageDrawType.Text || !IsDrawingShownAt(_listImageDraws[i],pointFInBitmap)){
					continue;
				}
				//Much of this code is copied from ControlPointToBitmapPoint, which we can't use directly because it's backward.
				//This matrix is only for one purpose: to convert the bitmap point where the text is located to a panel point.
				Matrix matrix=new Matrix();
				//to center of screen
				matrix.Translate(panelMain.Width/2,panelMain.Height/2);
				//scale
				matrix.Scale(ZoomSliderValue/100f,ZoomSliderValue/100f);//1 if no scale
				//we are now at image scale
				//from center of screen to center of crop area (because _pointTranslation is in image coords
				matrix.Translate(_pointTranslation.X,_pointTranslation.Y);
				if(IsDocumentShowing()){
					Document document=GetDocumentShowing(0);
					//from center of crop area to center image
					//This step is not intuitive because our crop coordinates are positive to UR instead of the LR that we are using here.
					matrix.Translate(-document.CropX,document.CropY);
					if(GetBitmapShowing(0) is null){
						continue;
					}
					//Rotate around center of image
					matrix.Rotate(document.DegreesRotated);
					if(document.IsFlipped){
						Matrix matrixFlip=new Matrix(-1,0,0,1,0,0);
						matrix.Multiply(matrixFlip);
					}
					//Translate from center of image to UL corner of image
					matrix.Translate(-GetBitmapShowing(0).Width/2,-GetBitmapShowing(0).Height/2);
				}
				else{
					//mounts don't get rotated
					//from center of mount to UL of mount
					matrix.Translate(-_mountShowing.Width/2f,-_mountShowing.Height/2f);
				}
				Point pointTextInImage=_listImageDraws[i].GetTextPoint();
				PointF[] pointFArray={pointTextInImage };
				matrix.TransformPoints(pointFArray);
				Point pointTextInPanel=Point.Round(pointFArray[0]);
				//Font must be in panel scale rather than image scale
				float sizeFont=_listImageDraws[i].GetFontSize()*ZoomSliderValue/100f;
				using Font font=new Font(FontFamily.GenericSansSerif,sizeFont);
				string str=GetTextDrawn(_listImageDraws[i],isOnScreen:true);
				//Using panel coords, define a rectangle where this text is located.
				Rectangle rectangleText=new Rectangle(pointTextInPanel,MeasureTextDrawn(str,font));
				//See if the point passed in is within that rectangle
				if(rectangleText.Contains(pointPanel)){
					return i;
				}
			}
			return -1;
		}

		///<summary>Loads bitmap from disk, resizes, applies bright/contrast, and saves it to _arrayBitmapsShowing and/or _bitmapRaw.</summary>
		private void LoadBitmap(int idx,EnumLoadBitmapType loadBitmapType){
			_dicomNotShownMessage="";
			if(idx==-1 || _bitmapArrayShowing==null || idx > _bitmapArrayShowing.Length-1){
				return;
			}
			if(_documentArrayShowing[idx]==null){
				return;
			}
			if(loadBitmapType==EnumLoadBitmapType.OnlyIdx || loadBitmapType==EnumLoadBitmapType.IdxAndRaw){
				_bitmapArrayShowing[idx]?.Dispose();
				_bitmapArrayShowing[idx]=null;
			}
			if(loadBitmapType==EnumLoadBitmapType.IdxAndRaw || loadBitmapType==EnumLoadBitmapType.OnlyRaw){
				_bitmapRaw?.Dispose();
				_bitmapRaw=null;
				_bitmapDicomRaw=null;
			}
			if(loadBitmapType==EnumLoadBitmapType.OnlyRaw){
				//The picture showing is the raw image only when neither brightness/contrast nor an adjust filter (IMG-P3) changed it.
				if((_documentArrayShowing[idx].WindowingMax==0 || (_documentArrayShowing[idx].WindowingMax==255 && _documentArrayShowing[idx].WindowingMin==0))
					&& IsAdjustNeutral(_documentArrayShowing[idx]))
				{
					if(_bitmapArrayShowing[idx]==null){
						return;//we should already have an image showing, so this shouldn't happen
					}
					if(ImageHelper.IsDicomPath(_documentArrayShowing[idx].FileName)){
						//This optimization doesn't matter because all dicom images need windowing.  We always get a new one.
						//Obviously, this needs improvement.  We don't want to be reloading images from disk just because user is clicking on item in mount.
					}
					else{
						_bitmapRaw=new Bitmap(_bitmapArrayShowing[idx]);
						return;
					}
				}
			}
			PictureRead pictureRead;
			try{
				pictureRead=ReadPicture(_documentArrayShowing[idx],PatFolder,GetAdjustSettings(_documentArrayShowing[idx]),
					isMount:_nodeTypeKeyCatSelected.ImageNodeType!=EnumImageNodeType.Document,loadBitmapType);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex){//READS-IMAGES
				MessageBox.Show(GetMessageNotNow(ex));
				return;
			}
			_dicomNotShownMessage=pictureRead.DicomNotShownMessage;
			if(pictureRead.BitmapShowing!=null){
				_bitmapArrayShowing[idx]=pictureRead.BitmapShowing;
			}
			if(pictureRead.BitmapRaw!=null){
				_bitmapRaw=pictureRead.BitmapRaw;
			}
			if(ImageHelper.IsDicomPath(_documentArrayShowing[idx].FileName)){
				_bitmapDicomRaw=pictureRead.BitmapDicomRaw;
			}
		}

		///<summary>What ReadPicture made of a file. The pictures belong to the one who takes them.</summary>
		private sealed class PictureRead:IDisposable{
			///<summary>With brightness/contrast and the filters. Null: could not be read.</summary>
			public Bitmap BitmapShowing;
			public Bitmap BitmapRaw;
			public BitmapDicom BitmapDicomRaw;
			///<summary>As _dicomNotShownMessage.</summary>
			public string DicomNotShownMessage="";

			public void Dispose(){
				BitmapShowing?.Dispose();
				BitmapRaw?.Dispose();
			}
		}

		///<summary>Reads the document's file and makes the pictures loadBitmapType asks for. Uses nothing of the window, so it can run on a background thread; document is then a copy.</summary>
		private static PictureRead ReadPicture(Document document,string patFolder,ImageAdjustSettings imageAdjustSettings,bool isMount,EnumLoadBitmapType loadBitmapType){
			PictureRead pictureRead=new PictureRead();
			bool isDicom=ImageHelper.IsDicomPath(document.FileName);
			if(isDicom){
				DicomImageReadResult dicomImageReadResult=ImageStore.OpenBitmapDicomResult(document,patFolder);
				pictureRead.BitmapDicomRaw=dicomImageReadResult.BitmapDicom;
				if(pictureRead.BitmapDicomRaw==null){
					//A missing file keeps its "File not found" message; any other reason (such as a compressed format this version does not open) is said.
					if(dicomImageReadResult.Status!=DicomImageReadStatus.FileError){
						pictureRead.DicomNotShownMessage=DicomHelper.GetNotReadMessage(dicomImageReadResult);
					}
					return pictureRead;
				}
			}
			//Meanwhile the file can be deleted or replaced: someone may delete the picture before it is there.
			using Stream streamFile=isDicom ? null : ImageStore.OpenImageStream(document,patFolder);
			using Bitmap bitmapFile=isDicom ? null : streamFile==null ? ImageStore.OpenImage(document,patFolder) : ImageStore.OpenImage(streamFile,document);
			if(!isDicom && bitmapFile==null){
				return pictureRead;
			}
			if(!isMount){
				//always IdxAndRaw
				//single images simply load up the whole unscaled image. Mounts load the whole image, but maybe at a different scale to match mount scale.
				if(isDicom){
					pictureRead.BitmapShowing=ImageAdjust.WindowDicom(pictureRead.BitmapDicomRaw,document.WindowingMin,document.WindowingMax,imageAdjustSettings);//IMG-P3c-2
					return pictureRead;
				}
				try{
					pictureRead.BitmapShowing=new Bitmap(bitmapFile);//can crash here on a large image (WxHx24 > 250M)
					ImageHelper.ApplyColorSettings(pictureRead.BitmapShowing,document.WindowingMin,document.WindowingMax);
					ImageAdjust.Apply(pictureRead.BitmapShowing,imageAdjustSettings);
					pictureRead.BitmapRaw=new Bitmap(bitmapFile);//or it can crash here
				}
				catch{
					//This happens with large images. Two pictures are held in memory instead of one: the raw one for brightness/contrast.
					//error message will show on return in ShowLoadedDocument because _bitmapRaw==null
				}
				return pictureRead;
			}
			//From here down is mount=================================================================================================
			if(loadBitmapType==EnumLoadBitmapType.OnlyIdx || loadBitmapType==EnumLoadBitmapType.IdxAndRaw){
				if(isDicom){
					using Bitmap bitmapWindowed=ImageAdjust.WindowDicom(pictureRead.BitmapDicomRaw,document.WindowingMin,document.WindowingMax,imageAdjustSettings);//IMG-P3c-2
					pictureRead.BitmapShowing=new Bitmap(bitmapWindowed);
				}
				else{
					pictureRead.BitmapShowing=new Bitmap(bitmapFile);
					ImageHelper.ApplyColorSettings(pictureRead.BitmapShowing,document.WindowingMin,document.WindowingMax);
					ImageAdjust.Apply(pictureRead.BitmapShowing,imageAdjustSettings);//a DICOM image is filtered with its window, not after it
				}
			}
			if((loadBitmapType==EnumLoadBitmapType.IdxAndRaw || loadBitmapType==EnumLoadBitmapType.OnlyRaw) && !isDicom){
				pictureRead.BitmapRaw=new Bitmap(bitmapFile);
				//don't apply color
			}
			return pictureRead;
			//_arrayBitmapsRaw[i].Clone(  //don't ever do it this way. Messes up dpi.
		}

		///<summary>Export of a file that is not an image: the file as it is (ImageStore.Export), except a video with a trim, which is written
		///from its trim start to its trim end as a new MP4 (IMG-TRIM, VideoTrimmer; the stored file is never cut). The trimmed video is an MP4
		///whatever extension pathExport has (the save dialog offers .mp4 for it). trimNote is " (trimmed 0:05 to 0:42)" for the security log, or "". False after telling the user
		///why it failed.</summary>
		private bool ExportFile(Document document,string pathExport,out string trimNote) {
			trimNote="";
			DocumentAdjust documentAdjust=GetVideoTrim(document);
			if(documentAdjust==null && IsReadThroughApi) {
				return TryGetFile(() => ImageFiles.CopyTo(document,pathExport),document);
			}
			if(documentAdjust==null) {
				try {
					ImageStore.Export(pathExport,document,PatientCur);
				}
				catch(Exception ex) {
					MessageBox.Show(Lan.g(this,"Unable to export file, may be in use")+": "+ex.Message);
					return false;
				}
				return true;
			}
			string pathSource="";
			if(IsReadThroughApi && !TryGetFile(() => (pathSource=ImageFiles.MakeCopy(document))!=null,document)) {
				return false;
			}
			if(!IsReadThroughApi) try {
				pathSource=GetLocalMediaPath(document,"");//on this thread: a cloud download shows its own progress
			}
			catch(Exception ex) {
				MessageBox.Show(Lan.g(this,"Unable to export the trimmed video")+": "+ex.Message);
				return false;
			}
			if(!File.Exists(pathSource)) {
				MessageBox.Show(Lan.g(this,"The video file was not found")+": "+document.FileName);
				return false;
			}
			//Every frame of the trim is decoded and encoded again: off the UI thread, with a window that can be cancelled.
			int durationMs=0;
			Exception exceptionTrim=null;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Writing the trimmed video...");
			progressWin.ActionMain=() => {
				try {
					CancellationToken cancellationToken=progressWin.CancellationToken;
					VideoTrimmer.WriteTrimmed(pathSource,pathExport,documentAdjust.TrimStartMs,documentAdjust.TrimEndMs,out durationMs,
						() => cancellationToken.IsCancellationRequested);
				}
				catch(Exception ex) {
					exceptionTrim=ex;
				}
			};
			progressWin.ShowDialog();
			if(progressWin.IsCancelled) {
				return false;
			}
			if(exceptionTrim!=null) {
				MessageBox.Show(Lan.g(this,"Unable to export the trimmed video")+": "+exceptionTrim.Message);
				return false;
			}
			trimNote=" (trimmed "+VideoMedia.FormatTime(documentAdjust.TrimStartMs)+" to "
				+(documentAdjust.TrimEndMs>0 ? VideoMedia.FormatTime(documentAdjust.TrimEndMs) : "the end")+", "+VideoMedia.FormatTime(durationMs)+" long)";
			return true;
		}

		///<summary>The document's documentadjust row when it is a video with a trim (TrimStartMs or TrimEndMs set), else null (IMG-TRIM).</summary>
		private DocumentAdjust GetVideoTrim(Document document) {
			if(document==null || !VideoMedia.IsVideoPath(document.FileName)) {
				return null;
			}
			DocumentAdjust documentAdjust=null;
			try {
				if(IsReadThroughApi && _controlVideoPlayer.Document?.DocNum==document.DocNum) {
					documentAdjust=new DocumentAdjust { DocNum=document.DocNum,TrimStartMs=_controlVideoPlayer.TrimStartMs,TrimEndMs=_controlVideoPlayer.TrimEndMs };//also one just set
				}
				else {
					documentAdjust=GetAdjustStored(document.DocNum);
				}
			}
			catch(Exception ex) {
				ex.DoNothing();//no trim then
			}
			if(documentAdjust==null || (documentAdjust.TrimStartMs<=0 && documentAdjust.TrimEndMs<=0)) {
				return null;
			}
			return documentAdjust;
		}

		///<summary>Stops a video being played (leaving the Imaging module).</summary>
		public void StopVideo() {
			_controlVideoPlayer?.Stop();
		}

		///<summary>Shows a video document in the player (IMG-P4d): the A to Z file, or a copy for cloud or database storage.</summary>
		private void ShowVideo(Document document,string localPathImportedCloud) {
			if(IsReadThroughApi) {
				ShowVideoRouted(document);
				return;
			}
			string pathLocal;
			try {
				pathLocal=GetLocalMediaPath(document,localPathImportedCloud);
			}
			catch(Exception ex) {
				ex.DoNothing();
				pathLocal="";
			}
			panelMain.Visible=false;
			_controlVideoPlayer.Visible=true;
			_controlVideoPlayer.BringToFront();
			_controlVideoPlayer.ShowVideo(document,PatientCur,PatFolder,pathLocal);
		}

		///<summary>A path this computer can read for document: the A to Z file; for cloud storage the imported copy or a download into the temp
		///folder; for database storage a copy written there. As SetPdfFilePath, for any file type.</summary>
		private string GetLocalMediaPath(Document document,string localPathImportedCloud) {
			if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ) {
				return StoredFiles.GetPath(PatFolder,document);
			}
			string pathTemp=ODFileUtils.CombinePaths(PrefC.GetTempFolderPath(),document.DocNum+(PatientCur!=null ? PatientCur.PatNum.ToString() : "")
				+Path.GetExtension(document.FileName));
			if(CloudStorage.IsCloudStorage) {
				if(localPathImportedCloud!="") {
					return localPathImportedCloud;
				}
				if(!ODFileUtils.IsFileInUse(pathTemp)) {
					FileAtoZ.Download(StoredFiles.GetPath(PatFolder,document),pathTemp,"Downloading Video...");
				}
				return pathTemp;
			}
			if(!ODFileUtils.IsFileInUse(pathTemp)) {
				File.WriteAllBytes(pathTemp,ImagesInDatabase.FromRawBase64Document(document.RawBase64));
			}
			return pathTemp;
		}

		///<summary>Displays the PDF in an ODWebView2 control. Downloads the PDF file from the cloud if necessary.</summary>
		private async void LoadPdf(string atoZFolder,string atoZFileName,string localPath,string downloadMessage) {
			try {
				if(_odWebView2!=null) {
					_odWebView2.Visible=true;
				}
				SetPdfFilePath(atoZFolder,atoZFileName,localPath,downloadMessage);
				if(!File.Exists(_odWebView2FilePath)) {
					_odWebView2FilePath="";
					MessageBox.Show(Lan.g(this,"File not found")+": " + atoZFileName);
				}
				else {
					if(_odWebView2.CoreWebView2==null) {
						await _odWebView2.Init();//Throws exception if Microsoft WebView2 Runtime is not installed so need to have in try-catch.
					}
					_odWebView2.SetScriptEnabled(ImageHelper.IsPdfJavascriptAllowed());//JavaScript in PDFs only when the preference allows it, read for every PDF.
					_odWebView2.ODWebView2Navigate(_odWebView2FilePath);
				}
			}
			catch(Exception ex) {
				ex.DoNothing();
				//An exception can happen if they do not have Microsoft WebView2 Runtime installed.
			}
		}

		private void SetPdfFilePath(string atoZFolder,string atoZFileName,string localPath,string downloadMessage) {
			string pdfFilePath="";
			string pathStored=PrefC.AtoZfolderUsed==DataStorageType.InDatabase ? "" : StoredFiles.TryGetPath(atoZFolder,GetDocumentShowing(0));
			if(pathStored==null) {
				_odWebView2FilePath="";//the caller says that there is no file
				return;
			}
			if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ) {
				pdfFilePath=pathStored;
			}
			else if(CloudStorage.IsCloudStorage) {
				if(localPath!="") {
					pdfFilePath=localPath;
				}
				else {
					//Download PDF into temp directory for displaying.
					pdfFilePath=ODFileUtils.CombinePaths(PrefC.GetTempFolderPath(),GetDocumentShowing(0).DocNum+(PatientCur!=null ? PatientCur.PatNum.ToString() : "")+".pdf");
					//Check to see if the PDF already exists in the temp directory and if it's already in use (likely loaded into the webview already).
					if(!ODFileUtils.IsFileInUse(pdfFilePath)) {
						FileAtoZ.Download(pathStored,pdfFilePath,downloadMessage);
					}
				}
			}
			else {
				pdfFilePath=ODFileUtils.CombinePaths(PrefC.GetTempFolderPath(),GetDocumentShowing(0).DocNum+(PatientCur!=null ? PatientCur.PatNum.ToString() : "")+".pdf");
				//Check to see if the PDF already exists in the temp directory and if it's already in use (likely loaded into the webview already).
				if(!ODFileUtils.IsFileInUse(pdfFilePath)) {
					File.WriteAllBytes(pdfFilePath,ImagesInDatabase.FromRawBase64Document(GetDocumentShowing(0).RawBase64));
				}
			}
			_odWebView2FilePath=pdfFilePath;
		}

		///<summary>>Specify 0 when a single document is selected, or specify the idx within a mount.  Sets the element in _arrayBitmapsShowing.</summary>
		private void SetBitmapShowing(int idx,Bitmap bitmap){
			if(IsMountShowing()){
				//should be correct length
			}
			else{
				//this covers documents as well as nothing showing
				if(_bitmapArrayShowing==null || _bitmapArrayShowing.Length!=1){
					_bitmapArrayShowing=new Bitmap[1];
				}
			}
			_bitmapArrayShowing[idx]=bitmap;
		}

		///<summary>Only when clicking on Line Measure in the toolbar.</summary>
		private void ToolBarMeasure_Click(){
			bool hasLine=false;
			bool hasScale=false;
			for(int j=0;j<_listImageDraws.Count;j++){
				if(_listImageDraws[j].DrawType==ImageDrawType.Line){
					hasLine=true;
				}
				if(_listImageDraws[j].DrawType==ImageDrawType.ScaleValue){
					hasScale=true;
				}
			}
			if(!hasLine){
				MsgBox.Show(this,"Draw a line before using measure.");
				EventSetDrawMode(this,EnumDrawMode.Line);
				return;
			}
			if(!hasScale){
				if(IsBitmapShowing()){
					//for mounts, there's no way to add default scale here. It was done when mount was created.
					if(PrefC.GetString(PrefName.ImagingDefaultScaleValue)!=""){
						ImageDraw imageDraw=new ImageDraw();
						imageDraw.DrawType=ImageDrawType.ScaleValue;
						imageDraw.DocNum=GetDocumentShowing(0).DocNum;
						imageDraw.DrawingSegment=PrefC.GetString(PrefName.ImagingDefaultScaleValue);
						if(IsAuthorizedToDraw(suppressMessage:true)){//else only to measure with, until another image is shown
							ImageDraws.Insert(imageDraw);
						}
						_listImageDraws.Add(imageDraw);
						return;
					}
				}
				MsgBox.Show(this,"A scale must be set before using measure.");
				EventSetDrawMode(this,EnumDrawMode.Line);
				return;
			}
		}

		///<summary>Only when clicking on the button in the toolbar.  The window is separately shown when clicking on a line to set scale.</summary>
		private void ToolBarSetScale_Click(){
			if(!IsAuthorizedToDraw()){
				return;
			}
			FrmImageScale frmImageScale=new FrmImageScale();
			//see if we have an existing scale
			ImageDraw imageDraw=null;
			for(int j=0;j<_listImageDraws.Count;j++){
				if(_listImageDraws[j].DrawType==ImageDrawType.ScaleValue){
					imageDraw=_listImageDraws[j];
					break;
				}
			}
			if(IsBitmapShowing()){
				if(imageDraw is null){
					//this works even if no default set
					frmImageScale.StringUnits=MountDefs.GetScaleUnits(PrefC.GetString(PrefName.ImagingDefaultScaleValue));
					frmImageScale.ScaleVal=MountDefs.GetScale(PrefC.GetString(PrefName.ImagingDefaultScaleValue));
					frmImageScale.Decimals=MountDefs.GetDecimals(PrefC.GetString(PrefName.ImagingDefaultScaleValue));
				}
				else{
					frmImageScale.ScaleVal=imageDraw.GetScale();
					frmImageScale.Decimals=imageDraw.GetDecimals();
					frmImageScale.StringUnits=imageDraw.GetScaleUnits();
				}
			}
			if(IsMountShowing()){
				//If the mountDef had a ScaleValue, then it will already have created an ImageDraw when mount created.
				//There's no way to create a default on the fly unless we add a column to mount.
				if(imageDraw!=null){
					frmImageScale.ScaleVal=imageDraw.GetScale();
					frmImageScale.Decimals=imageDraw.GetDecimals();
					frmImageScale.StringUnits=imageDraw.GetScaleUnits();
				}	
			}
			frmImageScale.ShowDialog();
			if(frmImageScale.IsDialogCancel){
				return;
			}
			if(imageDraw is null){
				//make a new one
				imageDraw=new ImageDraw();
				imageDraw.DrawType=ImageDrawType.ScaleValue;
				if(IsBitmapShowing()){
					imageDraw.DocNum=GetDocumentShowing(0).DocNum;
				}
				if(IsMountShowing()){
					imageDraw.MountNum=_mountShowing.MountNum;
				}
				imageDraw.SetScale(frmImageScale.ScaleVal,frmImageScale.Decimals,frmImageScale.StringUnits);
				ImageDraws.Insert(imageDraw);
				_listImageDraws.Add(imageDraw);
			}
			else{//edit the existing
				imageDraw.SetScale(frmImageScale.ScaleVal,frmImageScale.Decimals,frmImageScale.StringUnits);
				ImageDraws.Update(imageDraw);
			}
		}

		private bool IsShiftDown() {
			if(Control.ModifierKeys==Keys.Shift){
				return true;
			}
			return false;
		}

		private void ThumbnailRefresh(){
			if(IsMountShowing()){
				int idxSelected=_idxSelectedInMount;
				_idxSelectedInMount=-1;//so that yellow outline will not show
				CreateMountThumbnail(isChanged:true);
				_idxSelectedInMount=idxSelected;
				EventThumbnailNeedsRefresh?.Invoke(this,new EventArgs());
			}
			if(IsDocumentShowing()){
				CreateDocumentThumbnail(isChanged:true);
				EventThumbnailNeedsRefresh?.Invoke(this,new EventArgs());
			}
		}

		///<summary>Supports multiple file imports, and user doesn't actually need to select a mount item first.</summary>
		private void ToolBarImportMount(){
			string[] stringArrayFileNames;
			OpenFileDialog openFileDialog=new OpenFileDialog();
			openFileDialog.Multiselect=true;
			if(Prefs.GetContainsKey(nameof(PrefName.UseAlternateOpenFileDialogWindow)) && PrefC.GetBool(PrefName.UseAlternateOpenFileDialogWindow)){//Hidden pref, almost always false.
				//We don't know why this makes any difference but people have mentioned this will stop some hanging issues.
				//https://stackoverflow.com/questions/6718148/windows-forms-gui-hangs-when-calling-openfiledialog-showdialog
				openFileDialog.ShowHelp=true;
			}
			openFileDialog.InitialDirectory=PrefC.GetString(PrefName.DefaultImageImportFolder);
			if(openFileDialog.ShowDialog()!=DialogResult.OK) {
				return;
			}
			stringArrayFileNames=openFileDialog.FileNames;
			if(stringArrayFileNames.Length<1) {
				return;
			}
			List<MountItem> listMountItemsAvail=GetAvailSlots(stringArrayFileNames.Length);
			if(listMountItemsAvail==null){
				MsgBox.Show("Not enough slots in the mount for the number of files selected.");
				return;
			}
			Document document=null;
			for(int i=0;i<stringArrayFileNames.Length;i++) {
				try {
					//.FileName is full path
					if(CloudStorage.IsCloudStorage) {
						//this will flicker because multiple progress bars.  Improve later.
						ProgressWin progressOD=new ProgressWin();
						progressOD.ActionMain=() => document=ImageStore.Import(stringArrayFileNames[i],GetCurrentCategory(),PatientCur,actionFields:x => SetSlot(x,listMountItemsAvail[i]));
						progressOD.ShowDialog();
						if(progressOD.IsCancelled){
							return;
						}
					}
					else{
						document=ImageStore.Import(stringArrayFileNames[i],GetCurrentCategory(),PatientCur,actionFields:x => SetSlot(x,listMountItemsAvail[i]));//Makes log
					}
				}
				catch(Exception ex) {
					MessageBox.Show(ImagesInDatabase.GetTextNotSaved(ex,stringArrayFileNames[i],Lan.g(this,"Unable to copy file, May be in use: ")+ex.Message+": "+stringArrayFileNames[i]));
					continue;
				}
				if(OpenPmsDentalBusiness.Bridges.Pearl.DoAutoUploadForImageCategory(document.DocCategory)) {
					OpenPmsDentalBusiness.Bridges.Pearl pearl=OpenPmsDentalBusiness.Bridges.Pearl.SetupPearlForSendingSingle(PatientCur,document,filePath:stringArrayFileNames[i],mountItem:listMountItemsAvail[i]);
					pearl?.SendOnThread();
				}
				//this is all far too complicated:
				//_arrayDocumentsShowing[_idxSelectedInMount]=doc.Copy();
				//_arrayBitmapsRaw[_idxSelectedInMount]=ImageStore.OpenImage(_arrayDocumentsShowing[_idxSelectedInMount],_patFolder,openFileDialog.FileName);
				//_arrayBitmapsShowing[_idxSelectedInMount]=ImageHelper.ApplyDocumentSettingsToImage2(
				//	_arrayDocumentsShowing[_idxSelectedInMount],_arrayBitmapsRaw[_idxSelectedInMount], ImageSettingFlags.CROP | ImageSettingFlags.COLORFUNCTION);
			}
			EventSelectTreeNode?.Invoke(this,null);
			if(stringArrayFileNames.Length==1){
				SelectImported(listMountItemsAvail[0]);
			}
			ThumbnailRefresh();
		}

		///<summary>After the import of one file its place is the selected one. By its number: the unmounted images and the texts of a mount stand before its places in the list, so that
		///ItemOrder isn't the position there.</summary>
		private void SelectImported(MountItem mountItem){
			_idxSelectedInMount=GetIdxOfMountItem(mountItem.MountItemNum);
			panelMain.Invalidate();
		}

		///<summary>Not importing to mount. Supports multiple imports at once.</summary>
		private void ToolBarImportSingle() {
			if(Plugins.HookMethod(this,"ContrImages.ToolBarImport_Click_Start",PatientCur)) {//Named differently for backwards compatibility
				EventFillTree?.Invoke(this,true);
				return;
			}
			string[] stringArrayFileNames;
			OpenFileDialog openFileDialog=new OpenFileDialog();
			openFileDialog.Multiselect=true;
			if(Prefs.GetContainsKey(nameof(PrefName.UseAlternateOpenFileDialogWindow)) && PrefC.GetBool(PrefName.UseAlternateOpenFileDialogWindow)){//Hidden pref, almost always false.
				//We don't know why this makes any difference but people have mentioned this will stop some hanging issues.
				//https://stackoverflow.com/questions/6718148/windows-forms-gui-hangs-when-calling-openfiledialog-showdialog
				openFileDialog.ShowHelp=true;
			}
			openFileDialog.InitialDirectory=PrefC.GetString(PrefName.DefaultImageImportFolder);
			if(openFileDialog.ShowDialog()!=DialogResult.OK) {
				return;
			}
			stringArrayFileNames=openFileDialog.FileNames;
			if(stringArrayFileNames.Length<1) {
				return;
			}
			NodeTypeAndKey nodeTypeAndKey=null;
			Document document=null;
			bool isBlockingNavigation=false;
			isBlockingNavigation=_odWebView2.DoBlockNavigation;
			for(int i=0;i<stringArrayFileNames.Length;i++) {
				try {
					if(CloudStorage.IsCloudStorage) {
						ProgressWin progressOD=new ProgressWin();
						progressOD.ActionMain=() => document=ImageStore.Import(stringArrayFileNames[i],GetCurrentCategory(),PatientCur);
						progressOD.ShowDialog();
						if(progressOD.IsCancelled){
							return;
						}
					}
					else{
						document=ImageStore.Import(stringArrayFileNames[i],GetCurrentCategory(),PatientCur);//Makes log
					}
				}
				catch(Exception ex) {
					MessageBox.Show(ImagesInDatabase.GetTextNotSaved(ex,stringArrayFileNames[i],Lan.g(this,"Unable to copy file, May be in use: ")+ex.Message+": "+stringArrayFileNames[i]));
					continue;
				}
				if(i>0){
					_odWebView2.DoBlockNavigation=false;//Allows previewing of additional PDFs when importing more than one file.
				}
				bool keepSelection=false;
				EventFillTree?.Invoke(this,keepSelection);
				EventSelectTreeNode?.Invoke(this,new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum));
				FrmDocInfo frmDocInfo=new FrmDocInfo(PatientCur,document,isDocCreate:true);
				frmDocInfo.ShowDialog();//some of the fields might get changed, but not the filename
				if(frmDocInfo.IsDialogCancel) {
					DeleteDocument(isVerbose:false,doSecurityCheck:false,document);
					//Refresh tree after cancelling import
					EventFillTree?.Invoke(this,false);
					//Clears the image display after cancelling import
					EventSelectTreeNode?.Invoke(this,null);
					ClearObjects();
					SelectTreeNode2(null);
					panelMain.Invalidate();
				}
				else {
					if(document.ImgType==ImageType.Photo) {
						ODEvent.Fire(ODEventType.Patient,PatientCur);//Possibly updated the patient picture.
					}
					if(OpenPmsDentalBusiness.Bridges.Pearl.DoAutoUploadForImageCategory(document.DocCategory)) {
						OpenPmsDentalBusiness.Bridges.Pearl pearl=OpenPmsDentalBusiness.Bridges.Pearl.SetupPearlForSendingSingle(PatientCur,document,filePath:stringArrayFileNames[i]);
						pearl?.SendOnThread();
					}
					nodeTypeAndKey=new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum);
					SetDocumentShowing(0,document.Copy());
					//these two lines are needed in case they change the category
					EventFillTree?.Invoke(this,true);
					EventSelectTreeNode?.Invoke(this,new NodeTypeAndKey(EnumImageNodeType.Document,document.DocNum));
				}
			}
			_odWebView2.DoBlockNavigation=isBlockingNavigation;//Set back to how it was prior to importing.
			/*todo:
			if(treeMain.SelectedNode!=null) {
				treeMain.SelectedNode.EnsureVisible();
			}*/
		}

		#endregion Methods - Private

		#region Class - Nested
		private class NodeTypeKeyCat{
			public EnumImageNodeType ImageNodeType;
			public long PriKey;
			public long DefNumCategory;
		}

		#endregion Class - Nested
	}

	///<summary></summary>
	public class WindowingEventArgs{
		public int MinVal;
		public int MaxVal;
	}
}

//2024-08-21 Todo
/*
Need to allow category selection like I think older versions did.
Imaging toolbar hover is in wrong place
Other todos

Zoom is a mess. Old behavior was to reset to fit when changing images by clicking, from selector, or even changing focus through windows. 
But this was just a side effect of the need to reset zoom if the window had moved to a new screen with different zoom. 
That was done in FormImageFloat.OnResizeEnd
See the discussion at the top for how it should behave.
Currently, mouse wheel over floater frequently does not change selection in selector, does not unselect docked header, and uses wrong zoom level, although it does zoom the correct image.

Fix stuck mouse when dragging images in this control get interrupted.
Total review and test of KeyDown events, including Ctrl-P to select patient
Wherever controlImageDisplay.SelectTreeNode is used, test if title was getting set properly
When opening the Window dropdown from docked, the tab is smaller width than floaters, and the bottom edge is not perfect.
*/

//2021-10-01-todo:
//(done) Hide device type because XDR is not functional
//Noticed small existing bug in previous versions: When delete an image, it hightlights the one above it, but doesn't show it.

//Todo later, minor issues:
//Image should not jump when starting acquire, but too hard to fix right now.
//Images capture, get rid of stop button?

/*
Old ideas:

//Tabs. Abandoned this idea
//Clicking a new image reuses the current tab, just like Chrome.
//Icon on tab to pin?  Pinned tab won't be reused.
//Maybe no way to unpin.  So there's always one unpinned reusable tab.
//Another icon on tab to close.
//Only a single row of tabs, and they can start to squish if too many.
//Tile could be added later.
//Grab and drag to make floating.
//Create a single dropdown in the lower toolbar called "Windows".  It will have a list of open windows.
//Right click on any tab or window for actions: Pin, Close, Close All But This, 

DockState: abandoned this idea
//Create a single dropdown in the titlebar of each window. It will have a list of options followed by a list of open windows.
//Actions would be Hide Others, Dock This, Cascade All, Tile All, Close Others
//What do we do when cascade and tile are covering up Fill, and we select a new image? 
///<summary>Determines how windows get moved, resized, and hidden.</summary>
	public enum EnumImageDockState{
		///<summary>Shows in taskbar (none of the others do), and does not get automatically moved, resized, or hidden. To create a floater, drag a window from some other state.</summary>
		Float,
		///<summary>Keeps window exactly sized to the available space.  Hides automatically.  Shows in UI as Dock.  There can be multiple Fills, although this would be unusual because the user would have had to click "Dock" on a non-docked window. This is the only state that can accept new images when user clicks in the tree at the left, and if there are multiple, then the top one receives the image. New image replaces existing image, but not for any other state.  If user clicks new image, but no Fill is present, then it creates a new one.</summary>
		Fill,
		///<summary>Keeps the position synched with OD, changes the size to stay within OD by anchoring right and bottom, and hides automatically.  Tabbed would look more modern but would take too long to program.</summary>
		Cascade,
		///<summary>Does extensive math to keep the windows tiled at all times, and hides automatically.</summary>
		Tile
	}*/

