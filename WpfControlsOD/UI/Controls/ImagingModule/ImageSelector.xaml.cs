using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Windows.Threading;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDental.UI;//even though they are in this project

namespace WpfControls.UI{
/*
Jordan is the only one allowed to edit this file.

How to use the ImageSelector control:
Only used once in Imaging module.

*/
	///<summary></summary>
	public partial class ImageSelector : UserControl{
		#region Fields - Public
		#endregion Fields - Public

		#region Fields -Private
		///<summary>The list left its window, and its rows let go of their content: they are made again when it comes back.</summary>
		private bool _areRowsEmptied;
		private ContextMenu contextMenu;
		private Cursor _cursorDrag;
		private DispatcherTimer _dispatcherTimerTreeClick;
		///<summary>If user drags outside the tree and then back in, Windows fires the DragDrop event which we don't want. This variable handles this edge case.</summary>
		private bool _hasDraggedOutsideTheTree;
		///<summary>The index within _listNodeObjTags which is lit up by the hover effect.</summary>
		private int _hoverIndex=-1;
		///<summary>If a msgbox is showing, this gets set to true to prevent the timer from refreshing the selection.</summary>
		private bool _isDragPendingMsgBox;
		///<summary>The only reason we care about mouseDown is for initiating a drag.  Right mouse cannot initiate a drag.</summary>
		private bool _isLeftMouseDownDragging;
		///<summary>When we release capture mouse, it causes a mouse move event that messes up our logic. This allows us to ignore that event for that one line.</summary>
		private bool _ignoreMouseMove;
		///<summary>IMG-VIEW2: the single image pressed while a mount shows, not selected yet (a click selects it on mouse up; a drag takes it to the
		///mount); null when none.</summary>
		private NodeObjTag _nodeObjTagDragOut;
		private Point _pointDragOutStart;
		///<summary>IMG-VIEW2: the pointer moved past the system's drag distance: the press is a drag, not a click.</summary>
		private bool _isDragOutMoving;
		///<summary>This list is passed in.</summary>
		private List<Def> _listDefsImageCats;
		///<summary>This keeps track of which nodes should remain expanded as the user moves between patients, etc.  Sometimes, a node has no children, so it cannot expand, but that will not change the state of this list.  The only actions which affect this list are Collapse All, Expand All, clicking on the +/- buttons, and SetSelected (which expands so that the selected can be seen).  This list is set to all expanded upon startup.</summary>
		private List<long> _listDefNumsExpanded=null;
		///<summary>This is the list of items to draw, including the categories and collapsed items.</summary>
		private List<NodeObjTag> _listNodeObjTags=new List<NodeObjTag>();
		///<summary>Do not compare equivalency.  Only compare type and primary key. Null indicates no selection.  It's a full copy of the original object.</summary>
		private NodeObjTag _nodeObjTagSelected;
		///<summary>FB-2b-2: the other selected items of a multi-selection (Ctrl+click, Shift+click), besides _nodeObjTagSelected, which is the
		///one shown. Empty for a plain selection.</summary>
		private List<NodeObjTag> _listNodeObjTagsMulti=new List<NodeObjTag>();
		///<summary>FB-2b-2: where a Shift+click range starts: the last item clicked without Shift.</summary>
		private NodeObjTag _nodeObjTagAnchor;
		private Patient _patient=null;
		private string _patFolder;
		///<summary>SPEED step 3: the places of the small pictures, from the top, and what loads them.</summary>
		private readonly List<(Image image,NodeObjTag nodeObjTag)> _listThumbnails=new List<(Image image,NodeObjTag nodeObjTag)>();
		private readonly PictureLoader<BitmapImage> _pictureLoader;
		private ToolTip _toolTip;
		///<summary>Tracks the last user to load ContrImages</summary>
		private long _userNumPrev=-1;

		#endregion Fields -Private

		#region Constructor
		public ImageSelector(){
			InitializeComponent();
			FontSize=11.5;
			FontFamily=new FontFamily("Segoe UI");
			_dispatcherTimerTreeClick=new DispatcherTimer();
			_dispatcherTimerTreeClick.Interval = TimeSpan.FromSeconds(1);
			_dispatcherTimerTreeClick.Tick += new System.EventHandler(dispatcherTimerTreeClick_Tick);
			contextMenu=new ContextMenu(this);//but not assigning it to this control because we want to make it show manually
			MenuItem menuItem=new MenuItem("Print",menuItem_Click);
			menuItem.Name="Print";
			contextMenu.Items.Add(menuItem);
			menuItem=new MenuItem("Delete",menuItem_Click);
			menuItem.Name="Delete";
			contextMenu.Items.Add(menuItem);
			menuItem=new MenuItem("Info",menuItem_Click);
			menuItem.Name="Info";
			contextMenu.Items.Add(menuItem);
			menuItem=new MenuItem("Find Tasks",menuItem_Click);
			menuItem.Name="Tasks";
			contextMenu.Items.Add(menuItem);
			//FB-2b-2 (docs/specs/fb2-blockouts-and-mounts.md, 5.1 and 5.3): at the end, after Open Dental's items. Disabled with the reason when
			//they do not apply.
			menuItem=new MenuItem("Split into Single Images",menuItem_Click);
			menuItem.Name="SplitMount";
			ToolTipService.SetShowOnDisabled(menuItem,true);
			contextMenu.Items.Add(menuItem);
			menuItem=new MenuItem("Group into Mount...",menuItem_Click);
			menuItem.Name="GroupIntoMount";
			ToolTipService.SetShowOnDisabled(menuItem,true);
			contextMenu.Items.Add(menuItem);
			//docs/specs/share-images.md: there only while the server has the feature
			menuItem=new MenuItem("Before and After",menuItem_Click);
			menuItem.Name="BeforeAfter";
			contextMenu.Items.Add(menuItem);
			menuItem=new MenuItem("Share with Patient...",menuItem_Click);
			menuItem.Name="Share";
			contextMenu.Items.Add(menuItem);
			_cursorDrag=new Cursor(new MemoryStream(Properties.Resources.CursorDrag));
			_toolTip=new ToolTip();
			_toolTip.SetControlAndAction(this,ToolTipSetString);
			Unloaded+=ImageSelector_Unloaded;
			Loaded+=ImageSelector_Loaded;
			_pictureLoader=new PictureLoader<BitmapImage>(new DispatcherSynchronizationContext(Dispatcher));
			IsKeyboardFocusWithinChanged+=(sender,e) => SetColors();//the selection bar: Accent with focus, SelectionBarNoFocus without
		}
		#endregion Constructor

		#region Events
		///<summary>Occurs after user drags file(s) from a Windows folder into the image selector.</summary>
		[Category("OD")]
		[Description("Occurs after user drags file(s) from a Windows folder into the image selector.")]
		public event EventHandler<DragDropImportEventArgs> DragDropImport;

		///<summary>Occurs after user drags an item to a different category.</summary>
		[Category("OD")]
		[Description("Occurs after user drags an item to a different category.")]
		public event EventHandler<DragEventArgsOD> DraggedToCategory;

		///<summary></summary>
		[Category("OD")]
		[Description("Occurs when an item is double clicked.")]
		public event EventHandler ItemDoubleClick;

		///<summary></summary>
		[Category("OD")]
		[Description("Occurs one second after the current item is clicked again. If the click turns into a double click, then this does not fire. This allows resetting of pan and zoom.")]
		public event EventHandler ItemReselected;

		///<summary>Occurs when user clicks a menu item from the context menu.</summary>
		[Category("OD")]
		[Description("Occurs when user clicks a menu item from the context menu.")]
		public event EventHandler MenuClick;

		///<summary>Occurs when user selects item. Fires even if index does not change.  This allows a refresh action by clicking.  Also fires when a collapse causes deselection.</summary>
		[Category("OD")]
		[Description("Occurs when user selects item. Fires even if index does not change.  This allows a refresh action by clicking.  Also fires when a collapse causes deselection.")]
		public event EventHandler SelectionChangeCommitted;
		///<summary>FB-2b-2: why the selected documents cannot be grouped into a mount, or "" when they can. Set by ControlImages, which knows the
		///files; null leaves Group into Mount enabled for any single images.</summary>
		public Func<List<long>,string> FuncGroupRefusal;
		///<summary>What stands behind an image or a mount, such as "Shared" (docs/specs/share-images.md); "" for nothing. Set before SetData.</summary>
		public Func<EnumImageNodeType,long,string> FuncGetMark;
		///<summary>A row above the categories was clicked (SetAbove): its number.</summary>
		public event EventHandler<long> AboveClicked;
		///<summary>IMG-VIEW2 (docs/specs/imaging-viewer-enhance-and-mount-drop.md, section 2): true while the module shows a mount that a single
		///image can be dragged into. Then pressing on a single image that is not selected waits: a click selects it when the button comes up, as
		///before; a drag leaves the mount showing and reports DocumentDragged. Null: no such drag.</summary>
		public Func<bool> FuncCanDragImageIntoDisplay;
		///<summary>IMG-VIEW2: a single image dragged out of the list (see FuncCanDragImageIntoDisplay): each move, then the drop or the cancel.</summary>
		public event EventHandler<DocumentDragEventArgs> DocumentDragged;
		#endregion Events

		#region Enums
		///<summary>The Icon to show for the row, like folder or xray.</summary>
		private enum EnumIconShow {
			///<summary>0</summary>  
			Folder,
			///<summary>1</summary>  
			Doc,
			///<summary>2</summary>
			Xray,
			///<summary>3</summary>
			Picture,
			///<summary>4</summary>
			File,
			///<summary>5</summary>
			Mount
		}
		#endregion Enums

		#region Properties - Not Browsable
		///<summary>Set to false to hide the right click context menu.</summary>
		[Browsable(false)]
		public bool IsContextVisible {get;set; } =true;

		///<summary>READS-IMAGES: what the images are chosen for, in a window that is not the Images module. Null: the module.</summary>
		[Browsable(false)]
		public ImageAccess Access {get;set;}

		///<summary>Set false to disable the Print option in the right click context menu. True by default.</summary>
		[Browsable(false)]
		[DefaultValue(true)]
		public bool PrintOptionEnabled {get;set;} = true;

		///<summary>Gets or sets the value of the vertical scrollbar.  Does all error checking and invalidates.</summary>
		[Browsable(false)]
		[DefaultValue(0)]
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public int ScrollValue {
			get {
				return (int)scrollViewer.VerticalOffset;
			}
			set {
				scrollViewer.ScrollToVerticalOffset(value);
			}
		}

		///<summary>This property is for convenience. It toggles the Visibility property between Visible and Collapsed.</summary>
		[Browsable(false)]
		public bool Visible{
			get{
				if(Visibility==Visibility.Visible){
					return true;
				}
				return false;//Hidden or Collapsed
			}
			set{
				if(value){
					Visibility=Visibility.Visible;
					return;
				}
				Visibility=Visibility.Collapsed;
			}
		}
		#endregion Properties - Not Browsable

		#region Methods - Public
		///<summary>Clear all images and categories in the case that we switch to a different user and the patient is no longer selected.</summary>
		public void ClearAll() {
			_listNodeObjTags.Clear();
			ComputeRows();
			SetColors();
		}

		///<summary>Also clears any selected item, but categories remain selected.</summary>
		public void CollapseAll(){
			if(_listDefNumsExpanded==null){
				return;
			}
			_listDefNumsExpanded.Clear();
			if(_nodeObjTagSelected!=null){
				if(_nodeObjTagSelected.NodeType==EnumImageNodeType.Category){
					//leave categories selected because they won't disappear.
				}
				else{
					_nodeObjTagSelected=null;
				}
			}
			ComputeRows();
			ScrollValue=0;
			SetColors();
		}

		public void ExpandAll(){
			if(_listDefNumsExpanded==null){
				return;
			}
			_listDefNumsExpanded.Clear();
			List<Def> listDefs=GetCategoriesAndHidden();
			for(int i=0;i<listDefs.Count;i++){
				_listDefNumsExpanded.Add(listDefs[i].DefNum);
			}
			ComputeRows();
			SetColors();
		}

		///<summary>Gets the DefNum category of the current selection. The current selection can be a folder itself, or a document within a folder. If nothing selected, then it returns the DefNum of DefaultImageCategoryImportFolder pref if one exists, DefNum of the first category in the list otherwise. The selected one can be hidden: something new goes to Defs.GetImageCategoryForNew of it.</summary>
		public long GetSelectedCategory(){
			long imageCategoryDefault=Defs.GetImageCategoryForNew(0);
			if(_nodeObjTagSelected==null){
				return imageCategoryDefault;
			}
			if(_nodeObjTagSelected.NodeType==EnumImageNodeType.Document || _nodeObjTagSelected.NodeType==EnumImageNodeType.Mount){
				return _nodeObjTagSelected.DocCategory;
			}
			if(_nodeObjTagSelected.NodeType==EnumImageNodeType.Category) {
				return _nodeObjTagSelected.Def.DefNum;
			}
			return imageCategoryDefault;
		}

		///<summary>Usually used after GetSelectedType so that you know what kind of key it is.  If nothing selected, then returns 0.</summary>
		public long GetSelectedKey(){
			if(_nodeObjTagSelected==null){
				return 0;
			}
			if(_nodeObjTagSelected.NodeType==EnumImageNodeType.Category){
				return _nodeObjTagSelected.Def.DefNum;
			}
			else if(_nodeObjTagSelected.NodeType==EnumImageNodeType.Document){
				return _nodeObjTagSelected.DocNum;
			}
			else if(_nodeObjTagSelected.NodeType==EnumImageNodeType.Mount){
				return _nodeObjTagSelected.MountNum;
			}
			return 0;
		}

		///<summary></summary>
		public EnumImageNodeType GetSelectedType(){
			if(_nodeObjTagSelected==null){
				return EnumImageNodeType.None;
			}
			return _nodeObjTagSelected.NodeType;
		}

		///<summary>This is only used when an item is deleted.  We should switch selection to the item above the deleted item, whether that be another item or a category. Guaranteed to work if starting with a doc/mount because another doc/mount or a category is always above it.</summary>
		public NodeTypeAndKey GetItemAbove(){
			int idxNow=_listNodeObjTags.IndexOf(_listNodeObjTags.FirstOrDefault(x=>x.IsMatching(_nodeObjTagSelected)));
			return new NodeTypeAndKey(_listNodeObjTags[idxNow-1].NodeType,_listNodeObjTags[idxNow-1].GetPriKey());
		}

		///<summary>Loads the expanded image categories for the user on start up or when changing users.</summary>
		public void LoadExpandedPrefs() {
			if(_userNumPrev==Security.CurUser.UserNum) {
				return;//User has not changed.  Maintain expanded nodes.
			}
			CollapseAll();//Start with collapsed nodes
			List<UserOdPref> listUserOdPrefs=UserOdPrefs.GetByUserAndFkeyType(Security.CurUser.UserNum,UserOdFkeyType.ImageCategoryExpanded);//Update override list.
			List<Def> listDefs=GetCategoriesAndHidden();
			for(int i=0;i<listDefs.Count;i++) {
				//Should only be one value with associated Fkey.
				UserOdPref userOdPrefTemp=listUserOdPrefs.FirstOrDefault(x => x.Fkey==listDefs[i].DefNum);
				if(userOdPrefTemp!=null) {//User has a expanded preference for this image category.
					if(!_listDefNumsExpanded.Contains(listDefs[i].DefNum)) {
						_listDefNumsExpanded.Add(listDefs[i].DefNum);
					}				
				}
			}
			_userNumPrev=Security.CurUser.UserNum;//Update the Previous user num.
			ComputeRows();
		}

		///<summary>Pass in the categories that are not hidden. SetData adds the hidden ones that the patient has something in.</summary>
		public void SetCategories(List<Def> listDefsImageCats){
			_listDefsImageCats=listDefsImageCats;
			if(_listDefNumsExpanded!=null){
				return;
			}
			//initialize first time when opening OD
			_listDefNumsExpanded=new List<long>();
			for(int i=0;i<_listDefsImageCats.Count;i++) {
				_listDefNumsExpanded.Add(_listDefsImageCats[i].DefNum);
			}
		}

		///<summary></summary>
		public void SetData(Patient patient,DataTable table,bool keepSelection,string patFolder){
			_patient=patient;
			_patFolder=patFolder;
			_listNodeObjTags=new List<NodeObjTag>();
			//Categories--------------------------------------------------------------------
			List<Def> listDefsShown=GetCategoriesShown(table);
			for(int i=0;i<listDefsShown.Count;i++) {
				NodeObjTag nodeObjTag=new NodeObjTag(listDefsShown[i]);
				nodeObjTag.IconShow=EnumIconShow.Folder;
				if(listDefsShown[i].ItemValue.Contains("M")) {
					nodeObjTag.IsThumbnail=true;
				}
				_listNodeObjTags.Add(nodeObjTag);
			}
			//Docs, etc--------------------------------------------------------------------------
			for(int i=0;i<table.Rows.Count;i++){
				NodeObjTag nodeObjTag=new NodeObjTag(table.Rows[i]);
				nodeObjTag.IconShow=EnumIconShow.Doc;
				if(nodeObjTag.NodeType==EnumImageNodeType.Mount){
					nodeObjTag.IconShow=EnumIconShow.Mount;
				}
				else{//document
					//doc already handled
					//attachment wasn't handled properly in previous versions.  We'll leave it as a doc.
					if(nodeObjTag.ImgType==ImageType.File){
						nodeObjTag.IconShow=EnumIconShow.File;
					}
					if(nodeObjTag.ImgType==ImageType.Photo){
						nodeObjTag.IconShow=EnumIconShow.Picture;
					}
					if(nodeObjTag.ImgType==ImageType.Radiograph){
						nodeObjTag.IconShow=EnumIconShow.Xray;
					}
				}
				NodeObjTag nodeObjTagParent=_listNodeObjTags.FirstOrDefault(x=>x.NodeType==EnumImageNodeType.Category && x.Def.DefNum==nodeObjTag.DocCategory);
				if(nodeObjTagParent==null){
					continue;//should never happen
				}
				if(nodeObjTagParent.Def.ItemValue.Contains("M")) {
					nodeObjTag.IsThumbnail=true;
				}
				int idxInsert=_listNodeObjTags.IndexOf(nodeObjTagParent)+nodeObjTagParent.CountInCategory+1;
				_listNodeObjTags.Insert(idxInsert,nodeObjTag);
				nodeObjTagParent.CountInCategory++;
				//nodeObjTagParent.ExpandCollapse=NodeObjTag.EnumExpandCollapse.Plus;//start out collapsed
				//later:
				//if(treeNode.Tag.Equals(nodeObjTagSelection)) {
				//	SelectTreeNode((NodeObjTag)treeNode.Tag);
				//}
			}
			if(_nodeObjTagSelected!=null && _nodeObjTagSelected.NodeType==EnumImageNodeType.Category){
				_nodeObjTagSelected=_listNodeObjTags.FirstOrDefault(x=>x.IsMatching(_nodeObjTagSelected));
				//if a category was selected, this keeps it selected
			}
			else if(keepSelection){
				//Make sure selection exists. Works with null.
				//Category might have changed from within info window. This pulls updated version. Null ok.
				_nodeObjTagSelected=_listNodeObjTags.FirstOrDefault(x=>x.IsMatching(_nodeObjTagSelected));
				_listNodeObjTagsMulti=_listNodeObjTagsMulti.Select(x => _listNodeObjTags.FirstOrDefault(y => y.IsMatching(x))).Where(x => x!=null).ToList();
			}
			else{
				_nodeObjTagSelected=null;
			}
			if(!keepSelection || _nodeObjTagSelected is null){
				_listNodeObjTagsMulti.Clear();
			}
			ComputeRows();
			scrollViewer.ScrollToVerticalOffset(0);
		}

		///<summary>Similar to the LoadExpandedPrefs() method, but instead of looking at the user prefs we can pass in a specific list of categories to expand.</summary>
		public void SetExpandedCategories(List<long> listDefNumsToExpand) {
			CollapseAll();
			for(int i=0;i<listDefNumsToExpand.Count;i++) {
				if(!_listDefNumsExpanded.Contains(listDefNumsToExpand[i])) {
					_listDefNumsExpanded.Add(listDefNumsToExpand[i]);
				}	
			}
			ComputeRows();
		}

		public void SetSelected(EnumImageNodeType nodeType,long primaryKey){
			if(_nodeObjTagSelected is null || _nodeObjTagSelected.NodeType!=nodeType || _nodeObjTagSelected.GetPriKey()!=primaryKey){
				_listNodeObjTagsMulti.Clear();//another item: a plain selection again (the same one keeps a multi-selection: the module reselects it)
			}
			NodeObjTag nodeObjTag=null;
			if(nodeType==EnumImageNodeType.Category){
				nodeObjTag=_listNodeObjTags.FirstOrDefault(x=>x.NodeType==nodeType && x.Def.DefNum==primaryKey);
			}
			else if(nodeType==EnumImageNodeType.Document){
				nodeObjTag=_listNodeObjTags.FirstOrDefault(x=>x.NodeType==nodeType && x.DocNum==primaryKey);
			}
			else if(nodeType==EnumImageNodeType.Mount){
				nodeObjTag=_listNodeObjTags.FirstOrDefault(x=>x.NodeType==nodeType && x.MountNum==primaryKey);
			}
			if(nodeObjTag is null){
				_nodeObjTagSelected=null;
				SetColors();
				return;
			}
			_nodeObjTagSelected=nodeObjTag.Copy();//We want to keep this even when the list gets cleared
			//expand the category node if it's collapsed
			NodeObjTag nodeObjTagParent=_listNodeObjTags.FirstOrDefault(x=>x.NodeType==EnumImageNodeType.Category && x.Def.DefNum==nodeObjTag.DocCategory);
			if(nodeObjTagParent is null){
				SetColors();
				return;//unknown error
			}
			if(nodeObjTagParent.ExpandCollapse==NodeObjTag.EnumExpandCollapse.Plus){
				//nodeObjTagParent.ExpandCollapse=NodeObjTag.EnumExpandCollapse.Minus;
				_listDefNumsExpanded.Add(nodeObjTagParent.Def.DefNum);
				ComputeRows();
			}
			SetColors();
		}

		///<summary>Sets the thumbnail showing for the current item. Supply 100x100 bitmap. Only needed when current thumbnail needs to be updated.</summary>
		public async void SetThumbnail(System.Drawing.Bitmap bitmap){
			if(_nodeObjTagSelected==null){
				return;
			}
			NodeObjTag nodeObjTag=_listNodeObjTags.Find(x=>x.IsMatching(_nodeObjTagSelected));
			if(nodeObjTag==null){
				return;
			}
			if(!nodeObjTag.IsThumbnail){
				return;
			}
			int index=_listNodeObjTags.IndexOf(nodeObjTag);
			Border border=BorderFromIdx(index);
			if(border is null){
				return;
			}
			if(!(border.Child is System.Windows.Controls.Grid grid)){
				return;//the list was taken out of its window; the row is made again when it comes back
			}
			Image image=(Image)grid.Children.Cast<FrameworkElement>().FirstOrDefault(x=>x.GetType()==typeof(Image));
			if(image is null){
				return;
			}
			BitmapImage bitmapImage =null;
			//LoadThumbnails does not overwrite what we are doing here.
			await System.Threading.Tasks.Task.Run(() => {
				using MemoryStream memoryStream = new MemoryStream();
				bitmap.Save(memoryStream, System.Drawing.Imaging.ImageFormat.Png);
				memoryStream.Position = 0;
				bitmapImage=new BitmapImage();
				bitmapImage.BeginInit();
				bitmapImage.StreamSource = memoryStream;
				bitmapImage.CacheOption = BitmapCacheOption.OnLoad;//makes it load into memory during EndInit
				bitmapImage.EndInit();
				bitmapImage.Freeze(); //for use in another thread
			});
			image.Source=bitmapImage;
			bitmap?.Dispose();
		}
		#endregion Methods - Public

		#region Methods private
		///<summary>The categories that were passed in, and at their places in the setup the hidden ones that this patient has something in.</summary>
		private List<Def> GetCategoriesShown(DataTable table) {
			List<Def> listDefs=_listDefsImageCats.ToList();
			List<long> listDefNumsMissing=table.Rows.OfType<DataRow>().Select(x => PIn.Long(x["DocCategory"].ToString())).Distinct().Where(x => !listDefs.Exists(y => y.DefNum==x)).ToList();
			if(listDefNumsMissing.Count==0) {
				return listDefs;
			}
			List<Def> listDefsAll=Defs.GetDefsForCategory(DefCat.ImageCats);
			for(int i=0;i<listDefsAll.Count;i++) {
				if(!listDefsAll[i].IsHidden || !listDefNumsMissing.Contains(listDefsAll[i].DefNum)) {
					continue;
				}
				List<long> listDefNumsBefore=listDefsAll.Take(i).Select(x => x.DefNum).ToList();
				listDefs.Insert(listDefs.FindLastIndex(x => listDefNumsBefore.Contains(x.DefNum))+1,listDefsAll[i]);
			}
			return listDefs;
		}

		///<summary>For what is remembered from patient to patient: the categories that were passed in, and all that are hidden.</summary>
		private List<Def> GetCategoriesAndHidden() {
			return _listDefsImageCats.Concat(Defs.GetDefsForCategory(DefCat.ImageCats).Where(x => x.IsHidden)).ToList();
		}

		///<summary>False, and the user is told, for a hidden category: images stay in it, and nothing is moved or imported into it.</summary>
		private bool CanFileInto(long defNum) {
			if(!Defs.GetHidden(DefCat.ImageCats,defNum)) {
				return true;
			}
			OpenPmsDental.MsgBox.Show(this,"This category is hidden, so nothing new can be filed in it.");
			return false;
		}

		/// <summary>Pass in an index within _listNodeObjTags.</summary>
		private Border BorderFromIdx(int idx){
			for(int i=0;i<stackPanel.Children.Count;i++){
				if(stackPanel.Children[i] is Border border){
					NodeObjTag nodeObjTag=border.Tag as NodeObjTag;
					if(nodeObjTag is null){
						return null;//won't ever happen
					}
					int index=_listNodeObjTags.IndexOf(nodeObjTag);
					if(index==idx){
						return border;
					}
				}
				if(stackPanel.Children[i] is WrapPanel wrapPanel){
					for(int w=0;w<wrapPanel.Children.Count;w++){
						Border borderW=(Border)wrapPanel.Children[w];
						NodeObjTag nodeObjTag=borderW.Tag as NodeObjTag;
						if(nodeObjTag is null){
							return null;//won't ever happen
						}
						int index=_listNodeObjTags.IndexOf(nodeObjTag);
						if(index==idx){
							return borderW;
						}
					}
				}
			}
			return null;
		}

		private Border BorderFromPoint(Point point){
			Point pointScrollViewer=TranslatePoint(point,scrollViewer);//translate from ImageSelector to ScrollViewer (there are buttons above scrollviewer
			double offset=scrollViewer.VerticalOffset;//example 12 if scrolled down one line
			Point pointRelativeToStack=new Point(pointScrollViewer.X,pointScrollViewer.Y+offset);//example, yRelativeToThis=5, so yRelativeToStack=17.
			for(int i=0;i<stackPanel.Children.Count;i++){
				if(stackPanel.Children[i] is Border border){
					Point pointRelativeToChild=stackPanel.TranslatePoint(pointRelativeToStack,border);//translates from stackPanel to border
					//Example. For the second item, pointRelativeToChild=5, which is within this item.
					if(pointRelativeToChild.Y < 0){
						continue;
					}
					if(pointRelativeToChild.Y > border.ActualHeight){
						continue;
					}
					return border;
				}
				if(stackPanel.Children[i] is WrapPanel wrapPanel){
					for(int w=0;w<wrapPanel.Children.Count;w++){
						Border borderW=(Border)wrapPanel.Children[w];
						Point pointRelativeToChild=stackPanel.TranslatePoint(pointRelativeToStack,borderW);//translates from stackPanel to border
						if(pointRelativeToChild.X < 0 || pointRelativeToChild.Y < 0){
							continue;
						}
						if(pointRelativeToChild.X > borderW.ActualWidth || pointRelativeToChild.Y > borderW.ActualHeight){
							continue;
						}
						return borderW;
					}
				}
			}
			return null;
		}

		///<summary>This is the only place where the ExpandCollapse status of each category gets set.  Then, it computes Xpos, Ypos, Width, and Height of each element, and _heightTotal.  Called when new data is set, after user clicks expand/collapse on any category, or if control is resized.</summary>
		private void ComputeRows(){
			stackPanel.Children.Clear();
			_listThumbnails.Clear();
			for(int i=0;i<_listNodeObjTags.Count;i++){
				if(_listNodeObjTags[i].NodeType!=EnumImageNodeType.Category){
					continue;
				}
				ComputeRowCategory(_listNodeObjTags[i]);
				List<NodeObjTag> listNodeObjTagsDocs=_listNodeObjTags.FindAll(x=>x.NodeType!=EnumImageNodeType.Category && x.DocCategory==_listNodeObjTags[i].Def.DefNum);
				if(_listNodeObjTags[i].ExpandCollapse==NodeObjTag.EnumExpandCollapse.Plus){
					//don't show
					continue;
				}
				if(_listNodeObjTags[i].IsThumbnail){
					ComputeRowsThumbs(listNodeObjTagsDocs);
				}
				else{ 
					ComputeRowsDocs(listNodeObjTagsDocs);
				}
			}
			SetColors();
			LoadThumbnails();
		}

		private void ComputeRowCategory(NodeObjTag nodeObjTag){
			Border border=new Border();
			border.Height=20;
			border.Tag=nodeObjTag;
			bool hasChildren=_listNodeObjTags.Exists(x=>x.NodeType!=EnumImageNodeType.Category && x.DocCategory==nodeObjTag.Def.DefNum);
			if(hasChildren){
				if(_listDefNumsExpanded!=null && _listDefNumsExpanded.Exists(x=>x==nodeObjTag.Def.DefNum)){
					nodeObjTag.ExpandCollapse=NodeObjTag.EnumExpandCollapse.Minus;//expanded
				}
				else{
					nodeObjTag.ExpandCollapse=NodeObjTag.EnumExpandCollapse.Plus;
				}
			}
			else{
				nodeObjTag.ExpandCollapse=NodeObjTag.EnumExpandCollapse.None;
			}
			System.Windows.Controls.Grid grid=new System.Windows.Controls.Grid();
			ColumnDefinition columnDefinition;
			columnDefinition=new ColumnDefinition();
			columnDefinition.Width=new GridLength(18);//+/-
			grid.ColumnDefinitions.Add(columnDefinition);
			columnDefinition=new ColumnDefinition();
			columnDefinition.Width=new GridLength(19);//icon
			grid.ColumnDefinitions.Add(columnDefinition);
			columnDefinition=new ColumnDefinition();
			columnDefinition.Width=new GridLength(1,GridUnitType.Star);//text
			grid.ColumnDefinitions.Add(columnDefinition);
			if(nodeObjTag.ExpandCollapse!=NodeObjTag.EnumExpandCollapse.None){//plus or minus
				Canvas canvas=new Canvas();
				//canvas.SnapsToDevicePixels=true;//Doesn't work in ElementHost or at different zooms, so skip
				canvas.VerticalAlignment=VerticalAlignment.Center;
				canvas.HorizontalAlignment=HorizontalAlignment.Center;
				grid.Children.Add(canvas);
				//The new look (UI-4c-1): the tree's expander (UI-4b-1), a Fluent chevron in TextSecondary where the +/- box was: right while
				//collapsed, down while expanded.
				System.Windows.Shapes.Path pathChevron=new System.Windows.Shapes.Path();
				pathChevron.Name="pathChevron";
				pathChevron.Width=12;
				pathChevron.Height=12;
				Canvas.SetLeft(pathChevron,-6);
				Canvas.SetTop(pathChevron,-6);
				pathChevron.Fill=UiLookLists.BrushTextSecondary;
				if(nodeObjTag.ExpandCollapse==NodeObjTag.EnumExpandCollapse.Plus){
					pathChevron.Data=UiLookLists.GeometryChevronRight;
				}
				else{
					pathChevron.Data=UiLookLists.GeometryChevronDown;
				}
				canvas.Children.Add(pathChevron);
			}
			EnumIcons enumIcons=EnumIcons.ImageSelectorFolder;
			System.Windows.Controls.Grid gridIcon=new System.Windows.Controls.Grid();
			gridIcon.Width=16;
			gridIcon.Height=16;
			gridIcon.HorizontalAlignment=HorizontalAlignment.Left;
			gridIcon.VerticalAlignment=VerticalAlignment.Top;
			System.Windows.Controls.Grid.SetColumn(gridIcon,1);
			grid.Children.Add(gridIcon);
			IconLibrary.DrawWpf(enumIcons,gridIcon);
			TextBlock textBlock=new TextBlock();
			textBlock.Text=nodeObjTag.Description;
			textBlock.Margin=new Thickness(2,0,0,0);
			textBlock.VerticalAlignment=VerticalAlignment.Center;
			System.Windows.Controls.Grid.SetColumn(textBlock,2);
			grid.Children.Add(textBlock);
			Rectangle rectangleLineTop=new Rectangle();
			rectangleLineTop.Height=1;//this is effectively a line, but easier to draw
			rectangleLineTop.VerticalAlignment=VerticalAlignment.Top;
			rectangleLineTop.Fill=UiLookImaging.BrushStrokeStrong;//the category's divider (was gray 110; StrokeStrong by the owner's answer of 2026-11-18, so the groups stay clearly apart)
			System.Windows.Controls.Grid.SetColumnSpan(rectangleLineTop,3);
			grid.Children.Add(rectangleLineTop);
			//lower line probably isn't needed. Individual images will have the own upper line.
			//The only reason we need a lower line is if we have thumbnails below. Work on this later.
			/*
			Rectangle rectangleLineBottom=new Rectangle();
			rectangleLineBottom.Height=1;
			rectangleLineBottom.VerticalAlignment=VerticalAlignment.Bottom;
			rectangleLineBottom.Fill=new SolidColorBrush(OpenPmsDental.ColorOD.Gray_Wpf(210));
			System.Windows.Controls.Grid.SetColumnSpan(rectangleLineBottom,3);
			grid.Children.Add(rectangleLineBottom);*/
			border.Child=grid;
			border.AllowDrop=true;
			border.Drop+=Item_Drop;
			border.MouseLeave+=Item_MouseLeave;
			border.MouseLeftButtonDown+=Item_MouseLeftButtonDown;//also double click
			border.MouseLeftButtonUp+=Item_MouseLeftButtonUp;
			border.MouseMove+=Item_MouseMove;
			border.MouseRightButtonDown+=Item_MouseRightButtonDown;
			border.MouseWheel+=Item_MouseWheel;
			border.Unloaded+=Border_Unloaded;
			stackPanel.Children.Add(border);
		}

		private void ComputeRowsDocs(List<NodeObjTag> listNodeObjTags){
			for(int i=0;i<listNodeObjTags.Count;i++){
				Border border=new Border();
				border.Height=22;
				border.Tag=listNodeObjTags[i];
				System.Windows.Controls.Grid grid=new System.Windows.Controls.Grid();
				ColumnDefinition columnDefinition;
				columnDefinition=new ColumnDefinition();
				columnDefinition.Width=new GridLength(20);//icon
				grid.ColumnDefinitions.Add(columnDefinition);
				columnDefinition=new ColumnDefinition();
				columnDefinition.Width=new GridLength(1,GridUnitType.Star);//text
				grid.ColumnDefinitions.Add(columnDefinition);
				EnumIcons enumIcons=EnumIcons.ImageSelectorDoc;
				switch(listNodeObjTags[i].IconShow){
					//case Folder
					case EnumIconShow.Doc:
						enumIcons=EnumIcons.ImageSelectorDoc;
						break;
					case EnumIconShow.Xray:
						enumIcons=EnumIcons.ImageSelectorXray;
						break;
					case EnumIconShow.Picture:
						enumIcons=EnumIcons.ImageSelectorPhoto;
						break;
					case EnumIconShow.File:
						enumIcons=EnumIcons.ImageSelectorFile;
						break;
					case EnumIconShow.Mount:
						enumIcons=EnumIcons.ImageSelectorMount;
						break;
				}
				System.Windows.Controls.Grid gridIcon=new System.Windows.Controls.Grid();
				gridIcon.Width=16;
				gridIcon.Height=16;
				gridIcon.HorizontalAlignment=HorizontalAlignment.Left;
				gridIcon.VerticalAlignment=VerticalAlignment.Center;
				gridIcon.Margin=new Thickness(2,0,0,0);//clear of the 2 px selection bar (owner, 2026-11-18); 16+2 fits the 20 px icon column
				grid.Children.Add(gridIcon);
				IconLibrary.DrawWpf(enumIcons,gridIcon);
				TextBlock textBlock=new TextBlock();
				System.Windows.Controls.Grid.SetColumn(textBlock,1);
				textBlock.Text=listNodeObjTags[i].DateCreated.ToShortDateString()+": "+listNodeObjTags[i].Description;
				textBlock.Margin=new Thickness(2,0,0,0);
				textBlock.VerticalAlignment=VerticalAlignment.Center;
				grid.Children.Add(textBlock);
				AddMark(grid,textBlock,GetMark(listNodeObjTags[i]));
				Rectangle rectangleLineTop=new Rectangle();
				rectangleLineTop.Height=1;
				rectangleLineTop.VerticalAlignment=VerticalAlignment.Top;
				rectangleLineTop.Fill=UiLookImaging.BrushGridline;//the line between items (was gray 210)
				System.Windows.Controls.Grid.SetColumnSpan(rectangleLineTop,2);
				grid.Children.Add(rectangleLineTop);
				border.Child=grid;
				border.AllowDrop=true;
				border.DragEnter+=Item_DragEnter;
				border.Drop+=Item_Drop;
				border.MouseLeave+=Item_MouseLeave;
				border.MouseLeftButtonDown+=Item_MouseLeftButtonDown;//also double click
				border.MouseLeftButtonUp+=Item_MouseLeftButtonUp;
				border.MouseMove+=Item_MouseMove;
				border.MouseRightButtonDown+=Item_MouseRightButtonDown;
				border.MouseWheel+=Item_MouseWheel;
				border.Unloaded+=Border_Unloaded;
				stackPanel.Children.Add(border);
			}
		}

		private string GetMark(NodeObjTag nodeObjTag){
			return FuncGetMark?.Invoke(nodeObjTag.NodeType,nodeObjTag.GetPriKey())??"";
		}

		///<summary>At the right end of the row; the text before it ends where the mark begins.</summary>
		private static void AddMark(System.Windows.Controls.Grid grid,TextBlock textBlock,string mark){
			if(mark==""){
				return;
			}
			TextBlock textBlockMark=new TextBlock();
			textBlockMark.Name="textBlockMark";
			textBlockMark.Text=mark;
			textBlockMark.Foreground=UiLookImaging.BrushSuccess;
			textBlockMark.HorizontalAlignment=HorizontalAlignment.Right;
			textBlockMark.VerticalAlignment=VerticalAlignment.Center;
			textBlockMark.Margin=new Thickness(0,0,4,0);
			System.Windows.Controls.Grid.SetColumn(textBlockMark,1);
			textBlockMark.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
			textBlock.Margin=new Thickness(textBlock.Margin.Left,0,textBlockMark.DesiredSize.Width+4,0);
			grid.Children.Add(textBlockMark);
		}

		///<summary>Rows above the categories that are no images: a title and, for each, a number, a text and a mark. Nothing to show: no title either. A click raises AboveClicked; they are never selected.</summary>
		public void SetAbove(string title,List<(long num,string text,string mark)> listRows){
			stackPanelAbove.Children.Clear();
			scrollViewerAbove.Visibility=listRows.Count==0 ? Visibility.Collapsed : Visibility.Visible;
			if(listRows.Count==0){
				return;
			}
			TextBlock textBlockTitle=new TextBlock();
			textBlockTitle.Text=title;
			textBlockTitle.FontWeight=FontWeights.SemiBold;
			textBlockTitle.Margin=new Thickness(4,2,0,2);
			stackPanelAbove.Children.Add(textBlockTitle);
			foreach((long num,string text,string mark) in listRows){
				Border border=new Border();
				border.Height=20;
				border.Background=Brushes.Transparent;//the whole row takes the click
				border.Cursor=Cursors.Hand;
				border.ToolTip=text;
				System.Windows.Controls.Grid grid=new System.Windows.Controls.Grid();
				grid.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(20) });
				grid.ColumnDefinitions.Add(new ColumnDefinition());
				TextBlock textBlock=new TextBlock();
				textBlock.Text=text;
				textBlock.TextTrimming=TextTrimming.CharacterEllipsis;
				textBlock.VerticalAlignment=VerticalAlignment.Center;
				System.Windows.Controls.Grid.SetColumn(textBlock,1);
				grid.Children.Add(textBlock);
				AddMark(grid,textBlock,mark);
				border.Child=grid;
				border.MouseEnter+=(sender,e) => border.Background=UiLookLists.BrushRowHover;
				border.MouseLeave+=(sender,e) => border.Background=Brushes.Transparent;
				border.MouseLeftButtonUp+=(sender,e) => AboveClicked?.Invoke(this,num);
				stackPanelAbove.Children.Add(border);
			}
		}

		private void ComputeRowsThumbs(List<NodeObjTag> listNodeObjTags){
			//The entire group of thumbnails goes into one stackpanel cell.
			WrapPanel wrapPanel=new WrapPanel();//this will stretch horizontally to exactly fill the stackpanel cell.
			wrapPanel.Orientation=Orientation.Horizontal;//It will grow vertically as needed to fit the content.
			for(int i=0;i<listNodeObjTags.Count;i++){
				Border border=new Border();
				border.Tag=listNodeObjTags[i];
				border.Width=110;
				border.Height=100+(16*2)+10;
				System.Windows.Controls.Grid grid=new System.Windows.Controls.Grid();
				RowDefinition rowDefinition;
				rowDefinition=new RowDefinition();
				rowDefinition.Height=new GridLength(5+100);//thumbnail
				grid.RowDefinitions.Add(rowDefinition);
				rowDefinition=new RowDefinition();
				rowDefinition.Height=new GridLength(16);//text1
				grid.RowDefinitions.Add(rowDefinition);
				rowDefinition=new RowDefinition();
				rowDefinition.Height=new GridLength(16);//text2
				grid.RowDefinitions.Add(rowDefinition);
				border.Child=grid;
				Image image=new Image();
				//BitmapImage bitmapImage=null;//new BitmapImage();//get from disk
				//image.Source=bitmapImage;
				image.Width=100;
				image.Height=100;
				image.Margin=new Thickness(5);
				_listThumbnails.Add((image,listNodeObjTags[i]));//LoadThumbnails
				grid.Children.Add(image);
				//until the above is working, I'm using a temp rectangle
				/*Rectangle rectangle=new Rectangle();
				rectangle.Fill=Brushes.Silver;
				rectangle.Width=100;
				rectangle.Height=100;
				rectangle.Margin=new Thickness(5);
				grid.Children.Add(rectangle);*/
				TextBlock textBlock=new TextBlock();
				System.Windows.Controls.Grid.SetRow(textBlock,1);
				textBlock.Text=listNodeObjTags[i].DateCreated.ToShortDateString();
				textBlock.VerticalAlignment=VerticalAlignment.Center;
				textBlock.HorizontalAlignment=HorizontalAlignment.Center;
				grid.Children.Add(textBlock);
				TextBlock textBlock2=new TextBlock();
				textBlock2.Name="textBlockDesc";
				System.Windows.Controls.Grid.SetRow(textBlock2,2);
				string mark=GetMark(listNodeObjTags[i]);
				textBlock2.Text=listNodeObjTags[i].Description+(mark=="" ? "" : " ("+mark+")");
				textBlock2.VerticalAlignment=VerticalAlignment.Center;
				textBlock2.HorizontalAlignment=HorizontalAlignment.Center;
				grid.Children.Add(textBlock2);
				border.AllowDrop=true;
				border.DragEnter+=Item_DragEnter;
				border.Drop+=Item_Drop;
				border.MouseLeave+=Item_MouseLeave;
				border.MouseLeftButtonDown+=Item_MouseLeftButtonDown;//also double click
				border.MouseLeftButtonUp+=Item_MouseLeftButtonUp;
				border.MouseMove+=Item_MouseMove;
				border.MouseRightButtonDown+=Item_MouseRightButtonDown;
				border.MouseWheel+=Item_MouseWheel;
				border.Unloaded+=Border_Unloaded;
				wrapPanel.Children.Add(border);
			}
			stackPanel.Children.Add(wrapPanel);
		}

		///<summary>Supply a border item within this control.  Returns idx within _listNodeObjTags. -1 for a row of an older list: SetData has the new list before the rows are made again.</summary>
		private int IndexFromBorder(Border border){
			NodeObjTag nodeObjTag=border.Tag as NodeObjTag;
			if(nodeObjTag is null){
				return -1;//won't ever happen
			}
			return _listNodeObjTags.IndexOf(nodeObjTag);
		}

		///<summary>Gets the index from within _listNodeObjTags at the specified point. Returns -1 if no index can be selected at that point. Pass in the y pos relative to this control. It can fall outside the control when dragging.</summary>
		private int IndexFromPoint(Point point){
			Border border=BorderFromPoint(point);
			if(border is null){
				return -1;
			}
			return IndexFromBorder(border);
		}

		///<summary>SPEED step 3: the small pictures of the rows just made, in the background, several at once and from the top. What was still loading for the rows before (another patient, for
		///example) is given up. The documents' rows come with one question.</summary>
		private void LoadThumbnails(){
			string patFolder=_patFolder;
			long patNum=_patient?.PatNum??0;
			bool isReadThroughApi=ImageFiles.IsOn;//READS-IMAGES
			ImageAccess imageAccess=Access;
			List<(Image image,NodeObjTag nodeObjTag)> listThumbnails=_listThumbnails.FindAll(x => x.nodeObjTag.MountNum>0 || x.nodeObjTag.DocNum>0);
			List<long> listDocNums=listThumbnails.FindAll(x => x.nodeObjTag.DocNum>0).Select(x => x.nodeObjTag.DocNum).ToList();
			Lazy<Dictionary<long,Document>> lazyDocuments=isReadThroughApi ? null : new Lazy<Dictionary<long,Document>>(() => Documents.GetByNums(listDocNums).ToDictionary(x => x.DocNum));
			List<Func<System.Threading.CancellationToken,BitmapImage>> listLoads=new List<Func<System.Threading.CancellationToken,BitmapImage>>();
			foreach((Image image,NodeObjTag nodeObjTag) in listThumbnails){
				if(isReadThroughApi){
					DataRow dataRow=nodeObjTag.DataRow;
					string fileName=GetText(dataRow,ImagesTable.COLUMN_FILE_NAME);
					string hasSmall=GetText(dataRow,ImagesTable.COLUMN_HAS_SMALL);
					string version=GetText(dataRow,ImagesTable.COLUMN_SMALL_VERSION);
					listLoads.Add(x => {
						using IDisposable access=ImageAccess.Use(imageAccess);
						return ToBitmapImage(ImageFiles.GetSmallPicture(nodeObjTag.DocNum,nodeObjTag.MountNum,patNum,fileName,hasSmall,version));
					});
					continue;
				}
				listLoads.Add(x => {
					if(nodeObjTag.DocNum==0){
						return ToBitmapImage(Mounts.GetThumbnail(nodeObjTag.MountNum,patFolder));
					}
					if(!lazyDocuments.Value.TryGetValue(nodeObjTag.DocNum,out Document document)){
						document=new Document();//deleted meanwhile: "not available"
					}
					return ToBitmapImage(Documents.GetThumbnail(document,patFolder));
				});
			}
			_pictureLoader.Start(listLoads,(i,bitmapImage,ex) => {
				if(ex!=null){//the list stays without this small picture
					Logger.LogToPath("A small picture could not be loaded: "+ex.GetType().Name,LogPath.Threads,LogPhase.Unspecified);
					return;
				}
				if(listThumbnails[i].image.Source==null){//else SetThumbnail has put a newer one there
					listThumbnails[i].image.Source=bitmapImage;
				}
			});
		}

		///<summary>READS-IMAGES: a column that only the API's list has.</summary>
		private static string GetText(DataRow dataRow,string column){
			return dataRow!=null && dataRow.Table.Columns.Contains(column) ? dataRow[column].ToString() : "";
		}

		///<summary>READS-IMAGES: a row of the list, null when it is not in it.</summary>
		public DataRow GetRow(EnumImageNodeType nodeType,long key){
			return _listNodeObjTags.FirstOrDefault(x => x.NodeType==nodeType && nodeType!=EnumImageNodeType.Category && x.GetPriKey()==key)?.DataRow;
		}

		///<summary>READS-IMAGES: whether the list of the API says that the image has no small picture, or does not know.</summary>
		public bool IsSmallPictureMissing(EnumImageNodeType nodeType,long key){
			DataRow dataRow=GetRow(nodeType,key);
			return dataRow!=null && GetText(dataRow,ImagesTable.COLUMN_HAS_SMALL)!="1";
		}

		///<summary>For a background thread. Disposes bitmap.</summary>
		private static BitmapImage ToBitmapImage(System.Drawing.Bitmap bitmap){
			using(bitmap){
				using MemoryStream memoryStream=new MemoryStream();
				bitmap.Save(memoryStream,System.Drawing.Imaging.ImageFormat.Png);
				memoryStream.Position=0;
				BitmapImage bitmapImage=new BitmapImage();
				bitmapImage.BeginInit();
				bitmapImage.StreamSource=memoryStream;
				bitmapImage.CacheOption=BitmapCacheOption.OnLoad;//makes it load into memory during EndInit
				bitmapImage.EndInit();
				bitmapImage.Freeze();//for use in another thread
				return bitmapImage;
			}
		}

		///<summary>Save the ExpandAll Categories button setting as a set of user preferences.</summary>
		private void SaveExpandedPrefAll(bool isExpandingAll) {
			//Always delete to remove previous values (prevents duplicates).
			UserOdPrefs.DeleteManyForUserAndFkeyType(Security.CurUser.UserNum,UserOdFkeyType.ImageCategoryExpanded);
			if(isExpandingAll) {
				List<Def> listDefs=Defs.GetDefsForCategory(DefCat.ImageCats);//a hidden one shows for the patients who have images in it
				List<UserOdPref> listUserOdPrefs=new List<UserOdPref>();
				for(int i=0;i<listDefs.Count;i++) {
					UserOdPref userPrefCur=new UserOdPref();
					userPrefCur.UserNum=Security.CurUser.UserNum;
					userPrefCur.Fkey=listDefs[i].DefNum;
					userPrefCur.FkeyType=UserOdFkeyType.ImageCategoryExpanded;
					listUserOdPrefs.Add(userPrefCur);
				}
				if(listDefs.Count>0) {
					UserOdPrefs.InsertMany(listUserOdPrefs);
				}
			}
			OpenPmsDental.DataValid.SetInvalid(InvalidType.UserOdPrefs);
		}

		///<summary>Save the Image Category expanded setting as a user preference.</summary>
		private void SaveExpandedPref(long defNum,bool isExpanding) {
			//Always delete to remove previous value (prevents duplicates).
			UserOdPrefs.DeleteForFkey(Security.CurUser.UserNum,UserOdFkeyType.ImageCategoryExpanded,defNum);
			if(isExpanding) {//Insert a row to save an expanded category.
				UserOdPref userPrefCur=new UserOdPref();//Preference to be inserted to override.
				userPrefCur.UserNum=Security.CurUser.UserNum;
				userPrefCur.Fkey=defNum;
				userPrefCur.FkeyType=UserOdFkeyType.ImageCategoryExpanded;
				UserOdPrefs.Insert(userPrefCur);
			}
			OpenPmsDental.DataValid.SetInvalid(InvalidType.UserOdPrefs);
		}

		///<summary>Sets background colors for all rows, based on selected indices and hover.</summary>
		private void SetColors(){
			for(int i=0;i<stackPanel.Children.Count;i++){
				if(stackPanel.Children[i] is Border border){
					int idx=IndexFromBorder(border);
					NodeObjTag nodeObjTag=(NodeObjTag)border.Tag;
					SetRowLook(border,isSelected:IsSelectedLook(nodeObjTag),isHover:_hoverIndex==idx,
						isCategory:nodeObjTag.NodeType==EnumImageNodeType.Category);
				}
				if(stackPanel.Children[i] is WrapPanel wrapPanel){
					for(int w=0;w<wrapPanel.Children.Count;w++){
						Border borderW=(Border)wrapPanel.Children[w];
						int idx=IndexFromBorder(borderW);
						NodeObjTag nodeObjTag=(NodeObjTag)borderW.Tag;
						SetRowLook(borderW,isSelected:IsSelectedLook(nodeObjTag),isHover:_hoverIndex==idx,
							isCategory:nodeObjTag.NodeType==EnumImageNodeType.Category);
					}
				}
			}
		}

		///<summary>The new look of a row or a thumbnail (UI-4c-1, docs/specs/ui-refresh-plan.md sections 3.2 and 3.6; docs/port-notes/UI-4c.md), as
		///a list's item: selected, AccentSubtle with the 2 px selection bar in its first 2 px (Accent while the selector has keyboard focus,
		///SelectionBarNoFocus without; was a light blue fill alone); RowHover under the mouse; a category SurfaceSubtle (was gray 240); other rows
		///SurfaceRaised. The bar is a rectangle laid over the row's grid, so nothing in the row moves; it starts inside the selector's 1 px outline,
		///which lies over the rows' first pixel, so both of its pixels show, and lies under the row's icon and text.</summary>
		private void SetRowLook(Border border,bool isSelected,bool isHover,bool isCategory){
			EnumUiColor uiColorBack=EnumUiColor.SurfaceRaised;
			if(isSelected){
				uiColorBack=EnumUiColor.AccentSubtle;
			}
			else if(isHover){
				uiColorBack=EnumUiColor.RowHover;
			}
			else if(isCategory){
				uiColorBack=EnumUiColor.SurfaceSubtle;
			}
			border.Background=UiLook.Brush(uiColorBack);
			if(!(border.Child is System.Windows.Controls.Grid grid)){
				return;
			}
			Rectangle rectangleBar=grid.Children.OfType<Rectangle>().FirstOrDefault(x => x.Name=="rectangleSelectionBar");
			if(rectangleBar is null){
				if(!isSelected){
					return;
				}
				rectangleBar=new Rectangle();
				rectangleBar.Name="rectangleSelectionBar";
				rectangleBar.Width=UiLookLists.WIDTH_SELECTION_BAR;
				rectangleBar.HorizontalAlignment=HorizontalAlignment.Left;
				rectangleBar.Margin=new Thickness(borderOutline.BorderThickness.Left,0,0,0);//inside the selector's 1 px outline, which lies over the rows' first pixel
				rectangleBar.VerticalAlignment=VerticalAlignment.Stretch;
				rectangleBar.IsHitTestVisible=false;
				System.Windows.Controls.Grid.SetColumnSpan(rectangleBar,Math.Max(1,grid.ColumnDefinitions.Count));
				System.Windows.Controls.Grid.SetRowSpan(rectangleBar,Math.Max(1,grid.RowDefinitions.Count));
				grid.Children.Insert(0,rectangleBar);//under the row's icon and text: a Fluent icon that starts on the bar's second pixel still shows whole
			}
			rectangleBar.Visibility=isSelected ? Visibility.Visible : Visibility.Collapsed;
			rectangleBar.Fill=UiLookLists.GetSelectionBar(IsKeyboardFocusWithin);
		}

		///<summary>Does a hit test to determine if over text that is too long to fit.  If so, creates appropriate tooltip text.</summary>
		private void ToolTipSetString(FrameworkElement frameworkElement,Point point) {
			_toolTip.SetString(this,GetToolTipText(BorderFromPoint(point)));
		}

		///<summary>The text of the row when it is too long to fit, else "". Also "" for a row that has no content (its Child was taken away) or is not in the list any more.</summary>
		private string GetToolTipText(Border border) {
			if(border is null || !(border.Child is System.Windows.Controls.Grid grid)){
				return "";
			}
			int idx=IndexFromBorder(border);
			if(idx==-1){
				return "";
			}
			if(!_listNodeObjTags[idx].NodeType.In(EnumImageNodeType.Document,EnumImageNodeType.Mount)){
				return "";
			}
			TextBlock textBlock;
			double width;
			if(_listNodeObjTags[idx].IsThumbnail){
				textBlock=grid.Children.OfType<TextBlock>().FirstOrDefault(x => x.Name=="textBlockDesc");
				width=grid.ActualWidth;
			}
			else{
				textBlock=grid.Children.OfType<TextBlock>().FirstOrDefault();
				width=grid.ColumnDefinitions.Count>1 ? grid.ColumnDefinitions[1].ActualWidth : grid.ActualWidth;
			}
			if(textBlock is null || textBlock.ActualWidth<=width){
				return "";
			}
			return textBlock.Text;
		}
		#endregion Methods private

		#region Methods private EventHandlers
		///<summary>A row that was taken off the list lets go of its content. One that still stands in it keeps it: when Windows announces a changed theme (WM_THEMECHANGED),
		///WPF unloads the content of every UserControl and loads it again at once, and this list stays on the screen. Its rows were empty from then on, still at their height, and the next
		///move of the mouse over one failed.</summary>
		private void Border_Unloaded(object sender,RoutedEventArgs e) {
			Border border=(Border)sender;
			DependencyObject parent=border.Parent;
			if(parent is WrapPanel wrapPanel) {//thumbnails
				parent=wrapPanel.Parent;
			}
			if(parent==stackPanel) {
				return;
			}
			border.Child=null;
		}

		private void butCollapse_Click(object sender, EventArgs e){
			CollapseAll();
			SaveExpandedPrefAll(false);
		}

		private void butExpand_Click(object sender, EventArgs e){
			ExpandAll();
			SaveExpandedPrefAll(true);
		}

		///<summary>The whole list leaves its window, usually for good: the rows let go of their content.</summary>
		private void ImageSelector_Unloaded(object sender,RoutedEventArgs e) {
			ScrollBar scrollBarVertical=GetScrollBarVertical();
			if(scrollBarVertical!=null) {
				scrollBarVertical.Template=null;
			}
			for(int i=0;i<stackPanel.Children.Count;i++) {
				if(stackPanel.Children[i] is Border border) {
					border.Child=null;
				}
				if(stackPanel.Children[i] is WrapPanel wrapPanel) {
					foreach(Border borderW in wrapPanel.Children.OfType<Border>()) {
						borderW.Child=null;
					}
				}
			}
			_listThumbnails.Clear();
			_pictureLoader.Cancel();
			_areRowsEmptied=true;
		}

		///<summary>The list is back in a window after it had left one: the scroll bar and the rows as they were.</summary>
		private void ImageSelector_Loaded(object sender,RoutedEventArgs e) {
			if(!_areRowsEmptied) {
				return;//the first time
			}
			_areRowsEmptied=false;
			GetScrollBarVertical()?.ClearValue(TemplateProperty);
			ComputeRows();
		}

		private ScrollBar GetScrollBarVertical() {
			return scrollViewer.Template?.FindName("PART_VerticalScrollBar",scrollViewer) as ScrollBar;
		}

		private void Item_DragEnter(object sender, DragEventArgs e){
			//WARNING: this will not fire if debugging while VS is in Admin mode
			if(e.Data.GetDataPresent(DataFormats.FileDrop)){
				e.Effects=DragDropEffects.Copy;
			}
			//ignore any other data
			//maybe pay attention to images later?  Although I don't know how you would drag an image in.
		}

		private void Item_Drop(object sender, DragEventArgs e){
			if(_hasDraggedOutsideTheTree) {
				//Ignore the edge case where the drag started here in the image selector.
				_hasDraggedOutsideTheTree=false;
				e.Effects=DragDropEffects.None;//nothing left the program
				return;
			}
			int idxItem=IndexFromBorder((Border)sender);
			if(idxItem==-1){
				return;
			}
			if(!e.Data.GetDataPresent(DataFormats.FileDrop)) {
				return;
			}
			List<string> listFileNames=((string[])e.Data.GetData(DataFormats.FileDrop)).ToList();
			if(listFileNames.Count==0){
				return;
			}
			long defNumNew=-1;
			if(_listNodeObjTags[idxItem].NodeType==EnumImageNodeType.Category){
				defNumNew=_listNodeObjTags[idxItem].Def.DefNum;
			}
			if(_listNodeObjTags[idxItem].NodeType==EnumImageNodeType.Document
				|| _listNodeObjTags[idxItem].NodeType==EnumImageNodeType.Mount)
			{
				defNumNew=_listNodeObjTags[idxItem].DocCategory;
			}
			if(defNumNew==-1 || !CanFileInto(defNumNew)) {
				return;
			}
			_nodeObjTagSelected=_listNodeObjTags.FirstOrDefault(x=>x.NodeType==EnumImageNodeType.Category && x.Def.DefNum==defNumNew);
			SetColors();
			SelectionChangeCommitted?.Invoke(this,new EventArgs());
			if(listFileNames.Count==1){
				//no dialog
			}
			else if(!OpenPmsDental.MsgBox.Show(this,OpenPmsDental.MsgBoxButtons.OKCancel,"Copy files into this folder as new documents?")){
				return;
			}
			DragDropImportEventArgs dragDropImportEventArgs=new DragDropImportEventArgs();
			dragDropImportEventArgs.DefNumNew=defNumNew;
			dragDropImportEventArgs.ListFileNames=listFileNames;
			DragDropImport?.Invoke(this,dragDropImportEventArgs);
		}

		private void Item_MouseLeave(object sender, MouseEventArgs e){
			if(_hoverIndex!=-1){
				_hoverIndex=-1;
				SetColors();
			}
			//This doesn't fire when mouse moves out of bounds while dragging.
			//It does fire when button is released, after the mouse up, but that usually doesn't help.
		}

		///<summary>Also handles double click.</summary>
		private void Item_MouseLeftButtonDown(object sender, MouseButtonEventArgs e){
			Point point=e.GetPosition(this);
			Border border=BorderFromPoint(point);
			if(border==null){
				return;
			}
			int idx=IndexFromBorder(border);
			if(idx==-1){
				return;//a row of the list before
			}
			bool isDoubleClick=e.ClickCount==2;
			if(isDoubleClick){
				_dispatcherTimerTreeClick.IsEnabled=false;
				_isLeftMouseDownDragging=false;//Not dragging if double clicked
				ItemDoubleClick?.Invoke(this,new EventArgs());
				return;
			}
			//single click from here down------------------------------------------------------------------
			_hasDraggedOutsideTheTree=false;
			base.OnMouseDown(e);//I think this is old
			//from here down, clicked on a valid row
			//Expand/Collapse============================================================================================
			if(_listNodeObjTags[idx].NodeType==EnumImageNodeType.Category && border.Child is System.Windows.Controls.Grid grid){
				//categories have a grid with 3 columns
				double x=e.GetPosition(border).X;
				bool isFirstCol=x<=grid.ColumnDefinitions[0].ActualWidth;
				if(isFirstCol && _listNodeObjTags[idx].ExpandCollapse!=NodeObjTag.EnumExpandCollapse.None){
					if(_listNodeObjTags[idx].ExpandCollapse==NodeObjTag.EnumExpandCollapse.Minus){
						//Currently expanded, and clicked to collapse
						_listDefNumsExpanded.Remove(_listNodeObjTags[idx].Def.DefNum);
						SaveExpandedPref(_listNodeObjTags[idx].Def.DefNum,false);
						//AfterCollapse?.Invoke(this,_listNodeObjTags[idx].Def.DefNum);
						//_listNodeObjTags[idx].ExpandCollapse=NodeObjTag.EnumExpandCollapse.Plus;
						//collapsing, so none of the children can remain selected
						List<NodeObjTag> _listNodeObjTagChildren=_listNodeObjTags.FindAll(x=>x.DocCategory==_listNodeObjTags[idx].Def.DefNum && x.NodeType!=EnumImageNodeType.Category);
						for(int i=0;i<_listNodeObjTagChildren.Count;i++){
							if(_listNodeObjTagChildren[i].IsMatching(_nodeObjTagSelected)){
								_nodeObjTagSelected=null;
								//SetColors done below
								SelectionChangeCommitted?.Invoke(this,new EventArgs());
							}
						}
					}
					else if(_listNodeObjTags[idx].ExpandCollapse==NodeObjTag.EnumExpandCollapse.Plus){
						//Currently collapsed, and clicked to expand
						//AfterExpand?.Invoke(this,_listNodeObjTags[idx].Def.DefNum);
						//_listNodeObjTags[idx].ExpandCollapse=NodeObjTag.EnumExpandCollapse.Minus;
						_listDefNumsExpanded.Add(_listNodeObjTags[idx].Def.DefNum);
						SaveExpandedPref(_listNodeObjTags[idx].Def.DefNum,true);
					}
					ComputeRows();
					SetColors();
					return;//without having selected anything.
				}
			}
			//Ctrl+click and Shift+click (FB-2b-2): several documents and mounts; the one clicked is shown. No drag from here.
			bool isCtrl=(Keyboard.Modifiers & ModifierKeys.Control)!=0;
			bool isShift=(Keyboard.Modifiers & ModifierKeys.Shift)!=0;
			if((isCtrl || isShift) && _nodeObjTagSelected!=null && _nodeObjTagSelected.NodeType!=EnumImageNodeType.Category){
				SelectWithModifier(idx,isShift);
				return;
			}
			_nodeObjTagAnchor=_listNodeObjTags[idx];
			if(_listNodeObjTagsMulti.Count>0){
				_listNodeObjTagsMulti.Clear();
				SetColors();
			}
			//Select row================================================================================================
			if(_listNodeObjTags[idx].IsMatching(_nodeObjTagSelected)){//On node already selected
				//We refresh on the same node so that user can reset zoom/pan.
				//Can't always refresh immediately because it messes up double click.
				//So we pass off the refresh to a timer that will refresh in one sec.
				//But the timer will be cancelled if the user double clicks.
				//This keeps the UI very fast.
				//But not allowed in cloud storage because they take many seconds and pop up a progress bar that interferes.
				if(CloudStorage.IsCloudStorage){
					_isLeftMouseDownDragging=true;
					return;
				}
				if(_nodeObjTagSelected.NodeType==EnumImageNodeType.Document) {
					Document document=ImageFiles.IsOn ? new Document { DocNum=_nodeObjTagSelected.DocNum,FileName=GetText(_listNodeObjTags[idx].DataRow,ImagesTable.COLUMN_FILE_NAME) }
						: Documents.GetByNum(_nodeObjTagSelected.DocNum,doReturnNullIfNotFound:true);
					if(document==null) {
						return;//The document was deleted by another instance of the program.
					}
					if(System.IO.Path.GetExtension(document.FileName).ToLower()==".pdf") {
						_isLeftMouseDownDragging=true;//Still want to be able to drag a PDF file
						((IInputElement)sender).CaptureMouse();
						return;//no refresh on the same node for pdf
					}
				}
				//if(zoomSlider.Value>1000) {//User clicked many many times on the zoom +.  We need to quickly reset the zoom for them.
				//	timerTreeClick.Interval=1;
				//}
				//else {
				_dispatcherTimerTreeClick.Interval=TimeSpan.FromSeconds(1);
				//}
				_dispatcherTimerTreeClick.IsEnabled=true;
			}
			else {//new node
				if(_listNodeObjTags[idx].NodeType==EnumImageNodeType.Document && FuncCanDragImageIntoDisplay!=null && FuncCanDragImageIntoDisplay()
					&& !CloudStorage.IsCloudStorage && Mouse.LeftButton==MouseButtonState.Pressed)
				{
					//IMG-VIEW2: the mount stays showing until it is clear whether this is a click (select on mouse up) or a drag into the mount.
					_nodeObjTagDragOut=_listNodeObjTags[idx].Copy();
					_pointDragOutStart=point;
					_isDragOutMoving=false;
					((IInputElement)sender).CaptureMouse();
					return;
				}
				_nodeObjTagSelected=_listNodeObjTags[idx].Copy();
				SetColors();
				SelectionChangeCommitted?.Invoke(this,new EventArgs());
			}
			//Drag========================================================================================================
			if(CloudStorage.IsCloudStorage){
				return;//not allowed to drag on a new node. Previously selected node is already handled.
			}
			if(_nodeObjTagSelected is null){
				return;
			}
			if(_nodeObjTagSelected.NodeType==EnumImageNodeType.Category){//can't drag a category
				return;
			}
			//A few lines up in SelectionChangeCommitted, there is a DoEvents that seems to fire a mouse up if single click.
			//Through testing, we determined that we actually need to test the left button at this point.
			if(Mouse.LeftButton!=MouseButtonState.Pressed){
				return;
			}
			_isLeftMouseDownDragging=true;
			((IInputElement)sender).CaptureMouse();
			//However, the drag icon won't show until we actually start moving.
			//And if we don't move very far, nothing happens.			
		}

		private void Item_MouseLeftButtonUp(object sender, MouseButtonEventArgs e){
			_ignoreMouseMove=true;
			//ignoreMouseMove because releasing mouse capture fires MouseMove with left mouse button not pressed.
			((IInputElement)sender).ReleaseMouseCapture();
			_ignoreMouseMove=false;
			Cursor=Cursors.Arrow;
			if(_nodeObjTagDragOut!=null) {
				EndDragOut(e.GetPosition(this));
				return;
			}
			if(DraggedToCategory==null) {//Dragged to category event handler is not defined. Therefore, this event is intentionally unsupported, like in FormImagePickerPatient.
				return;
			}
			if(!_isLeftMouseDownDragging){
				return;
			}
			//_isLeftMouseDownDragging is actually almost always true.
			//It's really synonymous with isMouseDown, so should nearly always be true.
			_isLeftMouseDownDragging=false;
			Point point=e.GetPosition(this);
			Border border=BorderFromPoint(point);
			if(border==null) {//Dragged and dropped onto an empty area
				return;
			}
			int idx=IndexFromBorder(border);
			if(idx==-1){
				return;//a row of the list before
			}
			if(_nodeObjTagSelected==null 
				|| _nodeObjTagSelected.NodeType==EnumImageNodeType.None
				|| _nodeObjTagSelected.NodeType==EnumImageNodeType.Category)
			{
				return;
			}
			long defNumNew=-1;
			if(_listNodeObjTags[idx].NodeType==EnumImageNodeType.Category){
				defNumNew=_listNodeObjTags[idx].Def.DefNum;
			}
			if(_listNodeObjTags[idx].NodeType==EnumImageNodeType.Document
				|| _listNodeObjTags[idx].NodeType==EnumImageNodeType.Mount)
			{
				defNumNew=_listNodeObjTags[idx].DocCategory;
			}
			if(defNumNew==-1 || defNumNew==_nodeObjTagSelected.DocCategory){
				return;
			}
			_isDragPendingMsgBox=true;
			NodeObjTag nodeObjTagDragged=_nodeObjTagSelected;
			if(!CanFileInto(defNumNew) || !OpenPmsDental.MsgBox.Show(this,OpenPmsDental.MsgBoxButtons.YesNo,"Move to different category?")){
				_isDragPendingMsgBox=false;
				return;
			}
			_isDragPendingMsgBox=false;
			if(!nodeObjTagDragged.IsMatching(_nodeObjTagSelected)){
				return;//the list was filled anew while the question was open, and the question was not about what is selected now
			}
			RaiseDraggedToCategory(defNumNew);
		}

		///<summary>The selected image or mount goes into this category.</summary>
		private void RaiseDraggedToCategory(long defNumNew){
			NodeObjTag nodeObjTagDragged=_nodeObjTagSelected;//DraggedToCategory fills the list anew, and what was dragged can be gone from it
			if(nodeObjTagDragged.NodeType==EnumImageNodeType.Document){
				DragEventArgsOD dragEventArgs=new DragEventArgsOD();
				dragEventArgs.DocNum=nodeObjTagDragged.DocNum;
				dragEventArgs.DefNumNew=defNumNew;
				//We leave the current item selected.  It will be reselected automatically, based on type and key, and also refreshed.
				DraggedToCategory?.Invoke(this,dragEventArgs);
				SetSelected(EnumImageNodeType.Document,nodeObjTagDragged.DocNum);
			}
			if(nodeObjTagDragged.NodeType==EnumImageNodeType.Mount){
				DragEventArgsOD dragEventArgs=new DragEventArgsOD();
				dragEventArgs.MountNum=nodeObjTagDragged.MountNum;
				dragEventArgs.DefNumNew=defNumNew;
				DraggedToCategory?.Invoke(this,dragEventArgs);
				SetSelected(EnumImageNodeType.Mount,nodeObjTagDragged.MountNum);
			}
		}

		private void Item_MouseMove(object sender, MouseEventArgs e){
			if(_ignoreMouseMove){
				return;
			}
			Point point=e.GetPosition(this);
			int hoverIndex=IndexFromPoint(point);
			if(_hoverIndex!=hoverIndex){
				_hoverIndex=hoverIndex;
				SetColors();
			}
			if(_nodeObjTagDragOut!=null) {
				MoveDragOut(point);
				return;
			}
			if(!_isLeftMouseDownDragging){
				return;
			}
			if(_nodeObjTagSelected is null){//the list was filled anew without a selection since the mouse went down
				Cursor=Cursors.Arrow;
				_isLeftMouseDownDragging=false;
				return;
			}
			if(Mouse.LeftButton!=MouseButtonState.Pressed){
				//So _isLeftMouseDownDragging is supposedly true, but the mouse button is not down.
				//This can happen when a dialog comes up when user clicks on an item in this control.
				//So as soon as the mouse goes back to this control, we need to reset this.
				Cursor=Cursors.Arrow;
				_isLeftMouseDownDragging=false;
				return;
			}
			Cursor=_cursorDrag;
			Rect rect=new Rect(0,0,ActualWidth,ActualHeight);
			if(rect.Contains(point)){//inside bounds
				return;
			}
			//Moved outside of bounds while dragging==========================================================================
			Cursor=Cursors.Arrow;
			_isLeftMouseDownDragging=false;
			_hasDraggedOutsideTheTree=true;
			if(PrefC.AtoZfolderUsed!=DataStorageType.LocalAtoZ) {
				return;
			}
			if(_nodeObjTagSelected.NodeType==EnumImageNodeType.Document && !IsDragOutAllowed()) {//a mount can't be dragged out by anybody
				return;
			}
			string[] stringArray=new string[0];
			if(_nodeObjTagSelected.NodeType==EnumImageNodeType.Document){
				string filePath;
				if(ImageFiles.IsOn){
					Cursor=Cursors.Wait;
					filePath=null;
					Document document=new Document { DocNum=_nodeObjTagSelected.DocNum,FileName=GetText(_nodeObjTagSelected.DataRow,ImagesTable.COLUMN_FILE_NAME) };
					bool isRead=OpenPmsDental.SetupListsL.TrySave(() => filePath=ImageFiles.MakeNamedCopy(document));
					Cursor=Cursors.Arrow;
					if(!isRead){
						return;
					}
				}
				else{
					string patFolder=ImageStore.GetPatientFolder(_patient,ImageStore.GetPreferredAtoZpath());
					filePath=StoredFiles.TryGetPath(patFolder,Documents.GetByNum(_nodeObjTagSelected.DocNum));
				}
				if(!File.Exists(filePath)) {
					return;
				}
				stringArray=new string[1];
				stringArray[0]=filePath;
			}
			if(_nodeObjTagSelected.NodeType==EnumImageNodeType.Mount){
				//todo: fire an event that will tell ControlImages to save the entire mount to a tempfile of name that we pass
				//but we only want to do this once for each drag, so we will have to count.
				return;
			}
			DataObject dataObject=new DataObject();
			dataObject.SetData(DataFormats.FileDrop,stringArray);
			FrameworkElement frameworkElement=sender as FrameworkElement;
			long docNumDragged=_nodeObjTagSelected.DocNum;
			if(DragDrop.DoDragDrop(frameworkElement,dataObject, DragDropEffects.Copy)!=DragDropEffects.None) {//else it was let go where nobody takes it
				_actionDraggedOut(docNumDragged,_patient==null ? 0 : _patient.PatNum);
			}
		}

		///<summary>An image dragged out of the program is a file somewhere else afterwards, as with Export: the same permission. Without it a message says which one is missing, once for a drag.</summary>
		private bool IsDragOutAllowed() {
			if(Security.IsAuthorized(EnumPermType.ImageExport,_nodeObjTagSelected.DateCreated,suppressMessage:true,suppressLockDateMessage:true)) {
				return true;
			}
			_ignoreMouseMove=true;//as in Item_MouseLeftButtonUp
			Mouse.Capture(null);//the mouse belongs to the message now
			_ignoreMouseMove=false;
			_isDragPendingMsgBox=true;
			try {
				Security.IsAuthorized(EnumPermType.ImageExport,_nodeObjTagSelected.DateCreated);
			}
			finally {
				_isDragPendingMsgBox=false;
			}
			return false;
		}

		///<summary>The line of the audit trail, as Export has one. A field for the tests.</summary>
		private Action<long,long> _actionDraggedOut=(docNum,patNum) => OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines.Enter(new OpenPmsDentalBusiness.Api.ApiAuditLine { Kind="ImageExported",DocNum=docNum },
			() => SecurityLogs.MakeLogEntry(EnumPermType.ImageExport,patNum,"Image dragged out of the Images module",docNum,DateTime.MinValue));

		///<summary>IMG-VIEW2: the pressed single image moves with the pointer: past the drag distance it is a drag, reported at every move; the
		///pointer shows whether the place under it takes the image. The button let go somewhere else (a dialog took the mouse up) gives up.</summary>
		private void MoveDragOut(Point point){
			if(Mouse.LeftButton!=MouseButtonState.Pressed){
				RaiseDragOut(point,isDropped:false,isCancelled:true);
				_nodeObjTagDragOut=null;
				Cursor=Cursors.Arrow;
				return;
			}
			if(!_isDragOutMoving){
				Vector vector=point-_pointDragOutStart;
				if(Math.Abs(vector.X)<SystemParameters.MinimumHorizontalDragDistance && Math.Abs(vector.Y)<SystemParameters.MinimumVerticalDragDistance){
					return;
				}
				_isDragOutMoving=true;
			}
			DocumentDragEventArgs documentDragEventArgs=RaiseDragOut(point,isDropped:false,isCancelled:false);
			Cursor=documentDragEventArgs.IsOverTarget ? _cursorDrag : Cursors.No;
		}

		///<summary>IMG-VIEW2: the button came up. Without a drag it was a click: the image is selected, as a click on it always did. After a drag,
		///the drop goes to the module, which puts the image in the slot under the pointer, or does nothing elsewhere.</summary>
		private void EndDragOut(Point point){
			NodeObjTag nodeObjTag=_nodeObjTagDragOut;
			bool isDrag=_isDragOutMoving;
			_isLeftMouseDownDragging=false;
			if(!isDrag){
				_nodeObjTagDragOut=null;
				_nodeObjTagSelected=nodeObjTag.Copy();
				SetColors();
				SelectionChangeCommitted?.Invoke(this,new EventArgs());
				return;
			}
			RaiseDragOut(point,isDropped:true,isCancelled:false);
			_nodeObjTagDragOut=null;
		}

		private DocumentDragEventArgs RaiseDragOut(Point point,bool isDropped,bool isCancelled){
			Point pointScreen=PointToScreen(point);
			DocumentDragEventArgs documentDragEventArgs=new DocumentDragEventArgs();
			documentDragEventArgs.DocNum=_nodeObjTagDragOut.DocNum;
			documentDragEventArgs.PointScreen=new System.Drawing.Point((int)Math.Round(pointScreen.X),(int)Math.Round(pointScreen.Y));
			documentDragEventArgs.IsDropped=isDropped;
			documentDragEventArgs.IsCancelled=isCancelled;
			DocumentDragged?.Invoke(this,documentDragEventArgs);
			return documentDragEventArgs;
		}

		private void Item_MouseRightButtonDown(object sender, MouseButtonEventArgs e){
			Border border=(Border)sender;
			int idx=IndexFromBorder(border);
			if(idx==-1){
				return;//a row of the list before
			}
			if(_listNodeObjTags[idx].NodeType==EnumImageNodeType.Category){
				return;
			}
			if(_listNodeObjTags[idx].IsMatching(_nodeObjTagSelected)){//On node already selected
				//Do nothing because a large image will cause a pause before menu comes up
			}
			else if(_listNodeObjTagsMulti.Any(x => x.IsMatching(_listNodeObjTags[idx]))){
				//FB-2b-2: a right-click inside a multi-selection keeps it, for Group into Mount
			}
			else{
				_listNodeObjTagsMulti.Clear();
				_nodeObjTagSelected=_listNodeObjTags[idx].Copy();
				SetColors();
				SelectionChangeCommitted?.Invoke(this,new EventArgs());
			}
			if(contextMenu!=null//When using FormImagePickerPatient, the ContextMenu control is not initialized so we need to do a null check to prevent errors.
				&& IsContextVisible)
			{
				contextMenu.PlacementTarget=this;
				//Could add Placement, HorizontalOffset and VerticalOffset to control location.
				contextMenu.IsOpen=true;
			}
			for(int i = 0;i<contextMenu.Items.Count;i++) {
				if(contextMenu.Items[i] is MenuItem menuItem) { 
					if(menuItem.Name=="Print") {
						menuItem.IsEnabled=PrintOptionEnabled;
					}
					else if(menuItem.Name=="Tasks") {
						bool enableTasksMenuItem=_nodeObjTagSelected!=null && _nodeObjTagSelected.MountNum==0;
						//Mounts cannot be attached to tasks so we need to disable the 'Tasks' menu option since it doesn't do anything when a mount is selected.
						menuItem.IsEnabled=enableTasksMenuItem;
					}
					else if(menuItem.Name=="BeforeAfter" || menuItem.Name=="Share") {
						menuItem.Visibility=OpenPmsDentalBusiness.Api.ImagesArea.ImageShareCalls.IsServed() ? Visibility.Visible : Visibility.Collapsed;
					}
					else if(menuItem.Name=="SplitMount" || menuItem.Name=="GroupIntoMount") {
						string reason=menuItem.Name=="SplitMount" ? GetSplitRefusal() : GetGroupRefusal();
						menuItem.IsEnabled=reason=="";
						menuItem.ToolTip=reason=="" ? null : reason;
					}
				}
			}
		}

		private void Item_MouseWheel(object sender, MouseWheelEventArgs e){
			//not necessary. Already built in to the scrollviewer.
		}

		private void dispatcherTimerTreeClick_Tick(object sender, EventArgs e){
			//this timer starts when user clicks on a treenode that's already selected.
			//It gets cancelled if the click turns into a double click.
			if(_isDragPendingMsgBox){
				//A msgbox is showing. Refreshing the selection would hide the msgbox.
				return;
			}
			if(_nodeObjTagSelected==null || _nodeObjTagSelected.NodeType==EnumImageNodeType.None){
				return;
			}
			_dispatcherTimerTreeClick.IsEnabled=false;//only fire once.  Must come before line below or it could go into an infinite loop of msgBoxes.
			ItemReselected?.Invoke(this,new EventArgs());
		}

		private void menuItem_Click(object sender, EventArgs e){
			MenuClick?.Invoke(sender,e);
		}

		///<summary>FB-2b-2: why Split into Single Images does not apply, or "": it needs one mount selected.</summary>
		private string GetSplitRefusal(){
			if(_nodeObjTagSelected is null || _nodeObjTagSelected.NodeType!=EnumImageNodeType.Mount || _listNodeObjTagsMulti.Count>0){
				return "Select one mount to split it into single images.";
			}
			return "";
		}

		///<summary>FB-2b-2: why Group into Mount... does not apply, or "": it needs one or more single images selected.</summary>
		private string GetGroupRefusal(){
			List<NodeTypeAndKey> listNodeTypeAndKeys=GetSelectedMulti();
			if(listNodeTypeAndKeys.Count==0 || listNodeTypeAndKeys.Any(x => x.NodeType!=EnumImageNodeType.Document)){
				return "Select one or more single images (not mounts) to group them into a mount.";
			}
			return FuncGroupRefusal?.Invoke(listNodeTypeAndKeys.Select(x => x.PriKey).ToList())??"";
		}

		///<summary>FB-2b-2: every selected item, documents and mounts, in the list's order (the shown one included). One item for a plain
		///selection; none when nothing or a category is selected.</summary>
		public List<NodeTypeAndKey> GetSelectedMulti(){
			List<NodeTypeAndKey> listNodeTypeAndKeys=new List<NodeTypeAndKey>();
			if(_nodeObjTagSelected is null || _nodeObjTagSelected.NodeType==EnumImageNodeType.Category){
				return listNodeTypeAndKeys;
			}
			for(int i=0;i<_listNodeObjTags.Count;i++){
				if(_listNodeObjTags[i].NodeType!=EnumImageNodeType.Category && IsSelectedLook(_listNodeObjTags[i])){
					listNodeTypeAndKeys.Add(new NodeTypeAndKey(_listNodeObjTags[i].NodeType,_listNodeObjTags[i].GetPriKey()));
				}
			}
			return listNodeTypeAndKeys;
		}

		///<summary>FB-2b-2: true for the shown item and the others of a multi-selection.</summary>
		private bool IsSelectedLook(NodeObjTag nodeObjTag){
			return nodeObjTag.IsMatching(_nodeObjTagSelected) || _listNodeObjTagsMulti.Any(x => x.IsMatching(nodeObjTag));
		}

		///<summary>FB-2b-2: Ctrl+click adds or removes the item; Shift+click selects the range from the anchor, in the list's order, among the
		///items shown (in expanded categories). The item clicked (or, after a removal, the last left) is shown.</summary>
		private void SelectWithModifier(int idx,bool isShift){
			NodeObjTag nodeObjTag=_listNodeObjTags[idx];
			if(nodeObjTag.NodeType==EnumImageNodeType.Category){
				return;
			}
			if(isShift){
				int idxAnchor=_listNodeObjTags.FindIndex(x => x.IsMatching(_nodeObjTagAnchor??_nodeObjTagSelected));
				if(idxAnchor==-1){
					idxAnchor=idx;
				}
				_listNodeObjTagsMulti.Clear();
				for(int i=Math.Min(idx,idxAnchor);i<=Math.Max(idx,idxAnchor);i++){
					if(i!=idx && _listNodeObjTags[i].NodeType!=EnumImageNodeType.Category && _listDefNumsExpanded.Contains(_listNodeObjTags[i].DocCategory)){
						_listNodeObjTagsMulti.Add(_listNodeObjTags[i]);
					}
				}
			}
			else if(IsSelectedLook(nodeObjTag)){
				if(_listNodeObjTagsMulti.Count==0){
					return;//the last selected item stays
				}
				if(nodeObjTag.IsMatching(_nodeObjTagSelected)){
					nodeObjTag=_listNodeObjTagsMulti[_listNodeObjTagsMulti.Count-1];
				}
				_listNodeObjTagsMulti.RemoveAll(x => x.IsMatching(nodeObjTag) || x.IsMatching(_listNodeObjTags[idx]));
				if(!_listNodeObjTags[idx].IsMatching(_nodeObjTagSelected)){
					SetColors();
					return;//removed one that was not shown
				}
			}
			else{
				_listNodeObjTagsMulti.Add(_nodeObjTagSelected);
				_nodeObjTagAnchor=nodeObjTag;
			}
			_nodeObjTagSelected=nodeObjTag.Copy();
			SetColors();
			SelectionChangeCommitted?.Invoke(this,new EventArgs());
		}
		#endregion Methods private EventHandlers

		#region Classes - Nested
		///<summary>Compared to the old pattern, this is essentially a combination of a node and a tag. Holds a variety of data for each node, including raw data from the original query, type, text, images, etc. This really isn't a very good pattern. It looks like this because it was adapted from previous pattern. The preferred pattern would be to just have class level lists of defs, docs, etc.</summary>
		private class NodeObjTag{
			///<summary>How many items are in a category.</summary>
			public int CountInCategory;
			///<summary>Straight from the initial module query at GetTreeListTableForPatient. There are not very many columns, so we just go ahead and expose most of the columns as fields here.</summary>
			public DataRow DataRow=null;
			public DateTime DateCreated;
			///<summary>If this is a category folder, this contains the Def.</summary>
			public Def Def=null;
			///<summary>DefNum that this doc or mount belongs in.</summary>
			public long DocCategory;
			///<summary>Set with initial refresh from DataRow.DocNum</summary>
			public long DocNum=0;
			///<summary></summary>
			public EnumIconShow IconShow;
			///<summary>Only for nodes of type 'Document'.</summary>
			public ImageType ImgType;
			///<summary>This item shows a thumbnail and text instead of just text. Both the category and the items within it get this tag assigned.</summary>
			public bool IsThumbnail;
			///<summary>Only for category nodes.  Only gets set inside of ComputeRows.</summary>
			public EnumExpandCollapse ExpandCollapse;
			///<summary>Set with initial refresh from DataRow.MountNum</summary>
			public long MountNum=0;
			///<summary>Category, Document, or Mount.</summary>
			public EnumImageNodeType NodeType;
			///<summary>The text to display in the tree. For non-category, this is set with initial refresh from DataRow.description.</summary>
			public string Description="";

			public NodeObjTag(Def def){
				NodeType=EnumImageNodeType.Category;
				Def=def;
				Description=Def.ItemName;
				if(Def.IsHidden){
					Description+=" "+Lans.g("Defs","(hidden)");
				}
			}

			public NodeObjTag(DataRow dataRow){
				DataRow=dataRow;
				DocNum=PIn.Long(dataRow["DocNum"].ToString());
				MountNum=PIn.Long(dataRow["MountNum"].ToString());
				DocCategory=PIn.Long(dataRow["DocCategory"].ToString());
				DateCreated=PIn.DateT(dataRow["DateCreated"].ToString());
				Description=PIn.String(dataRow["Description"].ToString());
				if(DocNum!=0){
					NodeType=EnumImageNodeType.Document;
					ImgType=(ImageType)PIn.Int(dataRow["ImgType"].ToString());
				}
				else{//assume mount
					NodeType=EnumImageNodeType.Mount;
				}
			}

			///<summary>The Icon to show for expand/collapse.</summary>
			public enum EnumExpandCollapse {
				///<summary>No children. No icon.</summary>  
				None,
				///<summary>Expanded.</summary>  
				Minus,
				///<summary>Collapsed with children.</summary>
				Plus
			}

			public NodeObjTag Copy(){
				return (NodeObjTag)MemberwiseClone();
			}

			public long GetPriKey(){
				if(NodeType==EnumImageNodeType.None){
					return 0;
				}
				if(NodeType==EnumImageNodeType.Category){
					return Def.DefNum;
				}
				if(NodeType==EnumImageNodeType.Document){
					return DocNum;
				}
				if(NodeType==EnumImageNodeType.Mount){
					return MountNum;
				}
				return 0;
			}

			///<summary>Tests whether the two nodeObjs match, based only on type and pk.</summary>
			public bool IsMatching(NodeObjTag nodeObjTag){
				if(nodeObjTag is null){
					return false;
				}
				if(NodeType!=nodeObjTag.NodeType){
					return false;
				}
				if(NodeType==EnumImageNodeType.Category && Def.DefNum==nodeObjTag.Def.DefNum){
					return true;
				}
				if(NodeType==EnumImageNodeType.Document && DocNum==nodeObjTag.DocNum){
					return true;
				}
				if(NodeType==EnumImageNodeType.Mount && MountNum==nodeObjTag.MountNum){
					return true;
				}
				return false;
			}
		}
		#endregion Classes - Nested
	}
}
