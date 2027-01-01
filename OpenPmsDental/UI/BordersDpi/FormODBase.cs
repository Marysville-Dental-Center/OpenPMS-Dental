using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using Microsoft.Win32;
using OpenPmsDental.UI;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	//Jordan is the only one allowed to alter this file.
	//Be aware that all the controls on the form get automatically moved into base.PanelClient at runtime.  X,Y positions are still the same as in the original designer because controls have always used Form.ClientRectangle for 0,0 rather than the exterior of the form itself.  If you need the parent form from inside a control for some reason, you must use control.TopLevelControl instead of control.Parent.  Any unique problems (there are many) or questions should be worked out with Jordan.

	///<summary>Most forms in OD inherit from this base form.  Handles custom border drawing, signal processing, and dpi awareness. See notes at top of this file.</summary>
	public class FormODBase : Form,IWindowContent {
		#region Fields - Public
		///<summary>Set to true to use traditional MS borders for all forms.</summary>
		public static bool AreBordersMS;
		///<summary>This can be set to false to stop the client area for the window from re-calculating multiple times on windows that need to load a large amount of controls. Currently only used for FormClaimEdit which was calculating client area 20 times. Most other windows, even complex ones, only calculate 2-3 times.</summary>
		public bool DoCalculateClientArea=true;
		///<summary>This gets set to true when the NoDpi.txt file is found. It only applies to UIManager, not LayoutManager.</summary>
		public static bool IsDpiSystem;
		///<summary></summary>
		public bool IsUsingFormMaker;
		///<summary></summary>
		public bool UsingUIManager;
		#endregion Fields - Public

		#region Fields - Private
		///<summary>The given action to run after filter input is commited for _waitFilterMs. Runs entirely on the UI thread.</summary>
		private Action _actionFilter;
		///<summary></summary>
		private DateTime _dateTimeLastModified=DateTime.MaxValue;
		///<summary>Default 1 second. The number of milliseconds to wait after the last user input on one of the specified filter controls to wait before calling _actionFilter.</summary>
		protected int _waitFilterMs=1000;
		///<summary>If this is set in an inherited form, then the font of the title will be a different size.  This avoids touching form.Font because of ambient property complexities.</summary>
		protected Font _fontTitle=null;
		///<summary>Only true if FormClosed has been called by the system.</summary>
		private bool _hasClosed=false;
		///<summary>True when form has been shown by the system. Shown occurs last in the forms construction life cycle. The Shown event is only raised the first time a form is displayed.</summary>
		private bool _hasShown=false;
		///<summary>The icon this form had at the end of FormODBase's constructor. OnHandleCreated sets the program icon only on a form that still has it.</summary>
		private Icon _iconAtConstruction;
		//<summary>Property backer</summary>
		//private bool _isImageFloatDocked=false;
		//<summary></summary>
		//private bool _isImageFloatDragging=false;
		///<summary>Property backer</summary>
		private bool _isImageFloatSelected=false;
		///<summary>List of controls in the form that are used to filter something in the form.</summary>
		private List<Control> _listControlsFilter=new List<Control>();
		///<summary>Each form adds itself to this list. When signals come in, they can then be passed off to each open form.  This will soon be changed. We will move this out of FormODBase and into a helper class. Forms that are interested in signals (there are only 17) will subscribe. This pulls us away from using inheritance and also allows it to work with the new WPF forms.</summary>
		public static List<FormODBase> ListODFormsSubscribed=new List<FormODBase>();
		///<summary>The thread that is run to check if filter controls have had their changes commited.  If a single control is considered to have commited changes then the thread will only fire the _actionFilter once and then will wait for more input.</summary>
		private ODThread _threadFilter;	
		#endregion Fields - Private

		#region Fields - Private - Drawing, Border, Dpi
		//The office's three Misc Colors for the title bar (11 to 13), Open Dental's stock values until FormOpenDental sets them. FramePainter turns
		//them into the frame's colours item by item: a stock item gives its token (UI-3, section 6 of docs/specs/ui-refresh-plan.md).
		private static Color _colorBorder=Color.FromArgb(65,94,154);//the stock Main Border, the old title bar blue
		private static Color _colorBorderText=Color.White;
		private static Color _colorBorderOutline=Color.Black;
		///<summary>This is the size and location of the Form when mouse down, based in pixels. If multiple screens, it's coordinates of the entire combined desktop.</summary>
		protected Rectangle _rectangleOnDesktopMouseDown;
		///<summary>When using UIManager, this is the container for the canvas and all controls. It replaces PanelClient and the client area of the form.</summary>
		public ElementHost ElementHostUI;
		///<summary>If isMouseDown, then one of these is used to specify where.</summary>
		protected EnumMouseDownRegion _enumMouseDownRegion;
		///<summary>Dispose handled automatically when this form closes.</summary>
		private FormSnap _formSnap;
		///<summary>Set to true to use the traditional MS layout engine instead of the OD LayoutManager for a single form. Used for internal tools that the customers will not see, like Job Manager. Downsides: no high dpi support, no scaling, no retention of "restore down" size.</summary>
		private bool IsLayoutMS;
		private bool _isDraggingTitle;
		private bool _isHotX;
		private bool _isHotMax;
		private bool _isHotMin;
		///<summary>This handles the layout and fonts of all the controls on this form instead of using the default MS layout.  Required for high dpi support.  Layout is based on dock or anchor, just like always.  The client area of the window is now called PanelClient, which contains all the controls on the form.  Do not add or move any controls manually.  Use LayoutManager.Add() and .Move().</summary>
		protected LayoutManagerForms LayoutManager;
		///<summary>All controls are placed into this container panel.  This represents the "client area" of the form.  This is used for all combinations of IsLayoutMS and AreBordersMS. If UsingUIManager, then this is not used and remains null.</summary>
		public Panel PanelClient=null;//Panel is not double buffered, so it can't support drawing directly on it. Better to add a ControlDoubleBuffered or PanelOD for those situations.
		///<summary>This panel is the same size as the form.  This is where all painting and mouse events happen.  The only reason we need to do this instead of painting directly on the form is because of a MS bug. The bug treats large portions of the window as the LowerR drag handle when the window is moved over to a high dpi screen.  This is very easy to duplicate on any simple new project, and it misbehaves across all situations, the only reqirements being high dpi with a dialog. We also use this panel with UIManager, but we cover up the L,R, and B.</summary>
		public PanelSubclassBorder PanelBorders;
		///<summary>In screen coordinates.  Prevents drawing events unless mouse moves.</summary>
		protected Point _pointMouseScreenPrevious;
		///<summary>In screen coordinates.  For dragging.</summary>
		protected Point _pointMouseDownScreen;
		private Rectangle _rectangleButtons;
		///<summary>Everything the caption buttons paint (FramePaintResult.RectangleButtonsPaint): what a hover change repaints.</summary>
		private Rectangle _rectangleButtonsPaint;
		private Rectangle _rectangleButX;
		private Rectangle _rectangleButMax;
		protected Rectangle _rectangleButMin;
		///<summary>Where the mouse hovers and clicks the caption buttons (FramePaintResult.RectangleHitX, Max and Min): the button rectangles above
		///and their painted fills, the top resize edge of a normal window left out.</summary>
		private Rectangle _rectangleHitX;
		private Rectangle _rectangleHitMax;
		private Rectangle _rectangleHitMin;
		///<summary>This tracks when we hover over the maximize button to trigger the snap window. Disposed.</summary>
		private System.Windows.Forms.Timer timerHoverSnap;
		private ToolTip _toolTipBorderButtons;
		protected UIManager _uIManager;
		//<summary>Um is short for UIManager. This is how programmers interact with all controls on a form.</summary>
		//protected Um _um;
		///<summary>Keeps track of window state changes.  We use it to restore minimized forms to their previous state.</summary>
		private FormWindowState _windowStateOld;
		#endregion Fields - Private - Drawing, Border, Dpi

		#region Designer
		//InitializeComponent can't be in this base class because it causes changed in the inherited designer form, like center screen.

		///<summary></summary>
		protected override void Dispose(bool disposing){
			if(disposing){
				timerHoverSnap?.Dispose();
				ListODFormsSubscribed.Remove(this);//DRAWING-HANDLES: also a window that is disposed without being closed; it would stay in memory, and get signals
			}
			base.Dispose(disposing);
		}
		#endregion Designer

		#region Constructor
		///<summary>UI-PLAIN: the shared looks (CodeBase's UiLooks) take this window's scale and the program's zoom from the program before any
		///window paints them.</summary>
		static FormODBase() {
			LayoutManagerForms.SetLooksScale();
		}

		public FormODBase() {
			#region Designer Properties
			//these properties show as default values in the extended designer UIs
			//==Jordan is the only one who edits these because there are undocumented touchy consequences
			//Anything that's done in the Load below will show in the designer of derived forms.
			//For example, a property value here will be interpreted as a default in derived forms, meaning the designer will not preserve the value.
			//As another example, ClientSize can interfere with max size or min size
			this.AutoScaleMode=AutoScaleMode.None;//AutoScaleMode.Font is a huge problem.  Causes double resize.
			//this.ClientSize=new System.Drawing.Size(974,696);
			this.DoubleBuffered=true;
			this.KeyPreview=true;
			//this.MinimumSize=new Size(50,50);//An absurdly minimal size that still very nicely prevents windows from sizing to zero.
			this.Name="Form";
			this.StartPosition=FormStartPosition.CenterScreen;
			this.Text="Form";
			this.BackColor=UiTheme.Surface;//the window background token (UI-3, section 3.6), was ColorOD.Background
			this.Font=(Font)UiTheme.FontBody.Clone();//fixes a lot of scaling issues. The body token (UI-2a-1): Microsoft Sans Serif 8.25 until UI-2b.
			#endregion
			this.Shown+=new EventHandler(this.ODForm_Shown);
			this.FormClosing+=new FormClosingEventHandler(this.ODForm_FormClosing);
			_toolTipBorderButtons=new ToolTip();
			_toolTipBorderButtons.ShowAlways=true;//even if form is disabled
			timerHoverSnap=new Timer();
			timerHoverSnap.Interval=400;//try to get this from Windows
			timerHoverSnap.Tick += timerHoverSnap_Tick;
			//Before the derived form's InitializeComponent, so this is Windows Forms' default icon (see OnHandleCreated).
			_iconAtConstruction=this.Icon;
		}
		#endregion Constructor

		#region Events
		///<summary></summary>
		protected void OnCloseXClicked() {
			CancelEventArgs cancelEventArgs=new CancelEventArgs();
			if(cancelEventArgs.Cancel){
				return;
			}
			DialogResult=DialogResult.Cancel;
			Close();//closes even if it's not a dialog
		}
		#endregion Events

		#region Properties
		[Description("Jordan-Written to force this to always be treated as None, regardless of what it shows.")]
		[Category("Layout")]
		[DefaultValue(AutoScaleMode.None)]
		public new AutoScaleMode AutoScaleMode { 
			//AutoScaleMode is an older dpi scaling feature of WinForms.  It was terrible and we ignore it.  In at least one case, having this set to Font caused form resizing issues.  The way this is written forces all forms to be None.  The designer of older forms might still show Font, but that's harmless and ignored.
			get{
				return AutoScaleMode.None;
			}
			set{
				base.AutoScaleMode=AutoScaleMode.None;
			}
		}

		public new Rectangle ClientRectangle{
			get{
				if(PanelClient==null){
					return base.ClientRectangle;
				}
				return PanelClient.ClientRectangle;
			}
		}

		[Browsable(false)]
		//still gets serialized, of course
		public new Size ClientSize{
			get{
				if(UsingUIManager){
					if(ElementHostUI==null){
						return base.ClientSize;
					}
					return ElementHostUI.Size;
				}
				if(PanelClient==null){
					return base.ClientSize;
				}
				return PanelClient.ClientSize;//this is used when measuring for manual layout
			}
			set{
				base.ClientSize=value;//This is only used in designer-generated initialization code
			}
		}

		///<summary>Default true.</summary>
		[Category("OD")]
		[Description("Default true.")]
		[DefaultValue(true)]
		public bool EscClosesWindow{get;set; }=true;

		/*This is probably a bad idea because it hides too much from the programmers.
		public new Control.ControlCollection Controls{
			get{
				if(panelClient==null){
					return base.Controls;
				}
				return panelClient.Controls;
			}
		}*/

			/*
		///<summary></summary>
		[Category("Layout")]
		[Description("Determines the position of a form when it first appears.")]
		[DefaultValue(FormStartPosition.CenterScreen)]
		public new FormStartPosition StartPosition{ get; set;	}*/

		///<summary>True when form has been shown by the system. Used for filter controls and for closing open forms. Number of references is incorrect because called by reflection in FormOpenDental.</summary>
		[Browsable(false)]
		public bool HasShown {
			//Jordan This will not be duplicated in WPF. 
			//This was a hack for the problem of windows not showing if progress was open.
			//But the root cause of that was using multiple threads for the UI, which is never allowed.
			//We will instead purge all of those old progress bars asap.
			get {
				return _hasShown;
			}
		}

		///<summary>Only true if FormClosed has been called by the system.  No references, but used in IsDisposedOrClosed via reflection.</summary>
		[Browsable(false)]
		public bool HasClosed {
			get {
				return _hasClosed;
			}
		}

		///<summary>Set to true for Kiosk to block user from dragging or clicking.</summary>
		[Category("OD")]
		[Description("Set to true for Kiosk to block user from dragging or clicking.")]
		[DefaultValue(false)]
		public bool IsBorderLocked {get;set;}=false;

		/*
		//no, a lot more needs to happen.
		///<summary>True if this form is docked.  Docking is discussed at the top of FormImageFloat.</summary>
		[Browsable(false)]
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public bool IsImageFloatDocked {
			get{
				return _isImageFloatDocked;
			}
			set{
				if(value){//true
					ShowInTaskbar=false;
				}
				else{//false
					ShowInTaskbar=true;
				}
				_isImageFloatDocked=value;
				IsImageFloatDockedChanged?.Invoke(this,new EventArgs());
			}
		}*/

		///<summary>True if this form is the "selected" image float.  Only one should be selected at a time.  Any image float that is not selected will have the title bar turn white to indicate so.</summary>
		[Browsable(false)]
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public bool IsImageFloatSelected {
			//We use this instead of the built-in focus/active paradigm because we want the form/image to be selected even when it doesn't have focus.
			//Active means that it or one of its children has focus, so it's nearly identical to focus, but works better for forms where children have actual focus.
			get{
				return _isImageFloatSelected;
			}
			set{
				_isImageFloatSelected=value;
				PanelBorders?.Invalidate();
				ApplyDwmFrame();//the selected and unselected frames have their own outline colours
			}
		}

		///<summary</summary>
		[Category("Appearance")]
		[Description("The text associated with the control.")]
		[DefaultValue("")]
		public override string Text{
			get{
				return base.Text;
			}
			set{
				base.Text=value;
				PanelBorders?.Invalidate();
			}
		}
		#endregion Properties

		#region Methods - Event Handlers
		///<summary>Fires first for all FormClosing events of this form.</summary>
		private void ODForm_FormClosing(object sender,FormClosingEventArgs e) {
			//FormClosed event added to list of closing events as late as possible.
			//This allows the implementing form to set another FormClosing event to be fired before our base event here. 
			//(Jordan-This is worded wrong. Base.FormClosing will still fire before Derived.FormClosing. Maybe they meant FormClosed?)
			//The advantage is that HasClosed will only be true if ALL FormClosing events have fired for this form.
			this.FormClosed+=new FormClosedEventHandler(this.ODForm_FormClosed);
		}

		private void ODForm_FormClosed(object sender,FormClosedEventArgs e) {
			CrashReport.Note("Window closed: "+GetType().Name);//FB-1
			if(_threadFilter!=null) {
				_threadFilter.QuitAsync();//It's fine if our thread loop finishes, it protects against unhandled exceptions.
				_threadFilter=null;
				//We don't want an enumeration exception here so don't clear _listFilterControls. It will get garbage collected anyways.
			}
			_hasClosed=true;
		}

		#region Closing
		//Every handler of the closing runs in ClosingWindow: with the OpenPMS API away the window can always be left.
#pragma warning disable WFDEV004//OnClosing and OnClosed raise the events that many windows still use
		protected override void OnClosing(System.ComponentModel.CancelEventArgs e) {
			ClosingWindow.Raise(this,e,() => base.OnClosing(e));
		}

		protected override void OnClosed(EventArgs e) {
			ClosingWindow.RaiseClosed(this,e,() => base.OnClosed(e));
		}
#pragma warning restore WFDEV004

		protected override void OnFormClosing(FormClosingEventArgs e) {
			if(IsDisposed) {//The log-off took it away (FormODBase.DisposeWindow) after its handlers ran. ShowDialog asks once more: one that says no again, or fails as there is no handle, kept it waiting for a window that is gone.
				e.Cancel=false;
				return;
			}
			ClosingWindow.Raise(this,e,() => base.OnFormClosing(e));
		}

		protected override void OnFormClosed(FormClosedEventArgs e) {
			ClosingWindow.RaiseClosed(this,e,() => base.OnFormClosed(e));
		}
		#endregion Closing

		///<summary>Every window shows the program icon (BrandAssets.AppIcon, branding/app.ico, embedded once in this exe), set here, after
		///InitializeComponent, instead of a copy in each form's .resx. A form that set an icon of its own before its handle was created keeps it, and so
		///does a form whose handle is created again later (FormOpenDental paints the light signals on its icon).</summary>
		protected override void OnHandleCreated(EventArgs e) {
			if(!DesignMode && ReferenceEquals(this.Icon,_iconAtConstruction)) {
				this.Icon=BrandAssets.AppIcon;
			}
			base.OnHandleCreated(e);
			//UI-3: Windows 11's rounded corners and a Windows-drawn border in the outline colour, by default; FramePainter.ENV_DWM_CORNERS=off turns them off.
			ApplyDwmFrame();
		}

		///<summary>Whether the window stays open when its Load gets no answer from the OpenPMS API. For one whose closing means more than its own end.</summary>
		protected virtual bool IsKeptWithoutAnswer => false;

		void IWindowContent.DisableContent() {
			if(PanelClient!=null) {
				PanelClient.Enabled=false;
				return;
			}
			foreach(Control control in Controls) {
				if(control!=PanelBorders) {//it draws the X
					control.Enabled=false;
				}
			}
		}

		private void RaiseLoad(EventArgs e) {
			OpeningWindow.Raise(this,IsKeptWithoutAnswer,() => base.OnLoad(e));
		}

		protected override void OnLoad(EventArgs e){
			if(DesignMode){
				return;
			}
			CrashReport.Note("Window opened: "+GetType().Name);//FB-1: the last actions before a crash
			if(UsingUIManager && IsDpiSystem){
				RaiseLoad(e);
				return;
			}
			bool isMaximized=false;
			if(WindowState==FormWindowState.Maximized){
				isMaximized=true;
			}
			ShowShadows();//Adds shadows to both modal (borderless) and non-modal (sizable with 0 border).
			if(!ControlBox){
				if(ODBuild.IsDebug()){
					//Some day I might do this:
					//throw new ApplicationException("Control box (Close button at upper right) required on this form (and all forms in OD).  If you want an exception to this rule, ask Jordan.");
				}
			}
			/*
			if(this.StartPosition==FormStartPosition.CenterScreen && WindowState==FormWindowState.Normal && Location==new Point(0,0)){
				//We might need something similar to this for highdpi, multiple screens, etc.
				Rectangle rectangleWorkingArea=System.Windows.Forms.Screen.FromHandle(this.Handle).WorkingArea;
				this.Location=new Point(
					rectangleWorkingArea.X+rectangleWorkingArea.Width/2-Width/2,
					rectangleWorkingArea.Y+rectangleWorkingArea.Height/2-Height/2
					);
			}*/
			//BackColor=ODColorTheme.FormBackColor; .Control
			if(LayoutManager==null){
				if(ODBuild.IsDebug()){
					throw new Exception("Programmer needs to add InitializeLayoutManager() in constructor for this form: "+this.Name+". Add it right after InitializeComponent().");
				}
				else{
					RaiseLoad(e);
					return;
				}
			}
			//if(WindowState==FormWindowState.Maximized){
				//isMaximized=true;//handled above
				//WindowState=FormWindowState.Normal;//for our border resizing commands to work
				//looked into setting RestoreBounds, but that looks hard
				//If you desire certain restore bounds, use LayoutManager.ScaleSize(Size) in the Form_Load event. Example FormEmailInbox. 
			//}
			//use WndProc to reduce border to 0 while still keeping the sizable border style
			if(!isMaximized){
				LayoutManager.SetPanelClient(this);//UsingUIManager short cuts out of this
				//For Maximized forms, we do this in the constructor (InitializeLayoutManager).  See notes there. 
				//There is an annoying Windows behavior that has always existed and that we've always struggled with:
				//Forms that are Maximized AND non-modal (Show()) have an annoying behavior where they open on the primary screen instead of Owner screen.
				//Not a problem for dialogs because those have a parent and can be set CenterParent.
				//We can always override it by changing bounds from the owner.  That's completely outside the scope of FormODBase.
			}
			if(!AreBordersMS && PanelBorders is null){
				//this handles edge case for tablet, when maximized changes at a different spot. Need to retest.
				LayoutManager.SetPanelClient(this);
			}
			PanelBorders.SendToBack();
			PanelBorders.Paint+=PanelBorders_Paint;
			PanelBorders.MouseDoubleClick+=PanelBorders_MouseDoubleClick;
			PanelBorders.MouseLeave+=PanelBorders_MouseLeave;
			PanelBorders.MouseDown+=PanelBorders_MouseDown;
			PanelBorders.MouseMove+=PanelBorders_MouseMove;
			PanelBorders.MouseUp+=PanelBorders_MouseUp;
			PanelBorders.EventMaxClick+=PanelBorders_EventMaxClick;
			PanelBorders.EventMouseMoveMax+=PanelBorders_EventMouseMoveMax;
			PanelBorders.EventMouseLeave+=PanelBorders_EventMouseLeave;
			//Fix dpi:
			System.Windows.Forms.Screen screen=System.Windows.Forms.Screen.FromControl(this);//automatically returns screen that contains largest portion of this form
			int dpiScreen=Dpi.GetScreenDpi(screen);//extern DllImport
			if(!IsLayoutMS){
				LayoutManager.SetScaleMS((float)dpiScreen/96f);//example 1.5
			}
			if(isMaximized){
				//Main form handled here.  Db connection not needed because no Zoom when maximized.
				//WindowState=FormWindowState.Maximized;
			}
			else{
				int widthBorder=(int)Math.Round(8+(5*(LayoutManager.GetScaleMS()-1)),MidpointRounding.AwayFromZero);
				int widthNew = LayoutManager.Scale(LayoutManager.SizeClientOriginal.Width)+widthBorder*2;//includes Zoom
				int heightNew = LayoutManager.Scale(LayoutManager.SizeClientOriginal.Height)+widthBorder+LayoutManager.GetHeightTitleBar();
				Rectangle boundsNew = Bounds;
				//if(StartPosition!=FormStartPosition.Manual){//this sort of helped, but size was still wrong. Better to just set size/pos in load event handler.
				boundsNew.X-=(widthNew-Width)/2;
				boundsNew.Y-=(heightNew-Height)/2;
				boundsNew.Width=widthNew;
				boundsNew.Height=heightNew;
				Bounds=boundsNew;
			}
			LayoutManager.LayoutFormBoundsAndFonts(this);//This is needed to lay out hidden tab controls
			RaiseLoad(e);
		}

		protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {
			//PreviewKeyDown didn't work for some reason even though KeyPreview is true.
			if(keyData==Keys.Escape){
				if(EscClosesWindow){
					Close();
				}
			}
			return base.ProcessCmdKey(ref msg,keyData);
		}

		private void ODForm_Shown(object sender,EventArgs e) {
			_hasShown=true;//Occurs after Load(...)
			this.FormClosed+=delegate {
				ListODFormsSubscribed.Remove(this);
			};
			ListODFormsSubscribed.Add(this);
			//This form has just invoked the "Shown" event which probably means it is important and needs to actually show to the user.
			//There are times in the application that a progress window (e.g. splash screen) will be showing to the user and a new form is trying to show.
			//Therefore, forcefully invoke "Activate" if there is a progress window currently on the screen.
			//Invoking Activate will cause the new form to show above the progress window (if TopMost=false) even though it is in another thread.
			if(ODProgress.FormProgressActive!=null) {
				this.Activate();
			}
		}

		protected override void OnResize(EventArgs e){
			//Even when we draw our own border, this gets fired automatically from the WndProc message.
			base.OnResize(e);
			if(LayoutManager!=null && Controls.Contains(PanelClient)){
				if(Bounds.X<-30000 || Bounds.Y<-30000){//When minimized, loc seems to be -32000,-32000
					return;
				}
				LayoutManager.LayoutFormBoundsAndFonts(this);
			}
			if(UsingUIManager && ElementHostUI!=null){
				_uIManager.LayoutFormBoundsAndFonts();
			}
			if(WindowState!=FormWindowState.Minimized) {
				_windowStateOld=WindowState;
			}
			PanelBorders?.Invalidate();
		}

		protected override void OnResizeBegin(EventArgs e){
			//Even when we draw our own border, this gets fired automatically from the WndProc message.
			base.OnResizeBegin(e);
		}

		protected override void OnResizeEnd(EventArgs e){
			//This also normally fires on MouseUp when moving a form.
			//Because we draw our own border, we manually fire this from MouseUp.
			base.OnResizeEnd(e);
			if(LayoutManager!=null && Controls.Contains(PanelClient)){
				if(Bounds.X<-30000 || Bounds.Y<-30000){//When minimized, loc seems to be -32000,-32000
					return;
				}
				LayoutManager.LayoutFormBoundsAndFonts(this);
			}
			PanelBorders?.Invalidate();
		}

		private void timerHoverSnap_Tick(object sender, EventArgs e){
			//check one more time to make sure we are still actually hovering over the maximize button
			//But this check isn't working for some reason
			//Point pointMouse=PointToClient(Control.MousePosition);
			//if(!_rectangleButMin.Contains(pointMouse)){
			//	timerHoverSnap.Enabled=false;
			//	return;
			//}
			timerHoverSnap.Enabled=false;
			//The code below works fine, but is incomplete, so this feature will be hidden for now
			return;
			if(_formSnap!=null && !_formSnap.IsDisposed){
				_formSnap.Show();
				return;
			}
			_formSnap=new FormSnap();
//todo: close when lose focus.
//todo: close when this form closes.
			_formSnap.PointAnchor=new Point(
				Location.X+_rectangleButMax.Right-_rectangleButMax.Width/2,
				Location.Y+_rectangleButMax.Bottom);
			_formSnap.Show();//not a dialog.  They can click elsewhere
		}
		#endregion Methods - Event Handlers

		#region Methods - Public
		///<summary>UI-13: the scale of this window and its controls (its monitor's dpi times the program's zoom, LayoutManager.ScaleMy), for the
		///shared looks that paint the stock controls (UiLooks.GetScale). 0 before the window has its LayoutManager.</summary>
		public float GetScaleMy(){
			if(LayoutManager==null){
				return 0;
			}
			return LayoutManager.ScaleMy();
		}

		///<summary>UI-CAL: this window's LayoutManager (null before InitializeLayoutManager), for a control the window does not lay out that draws at
		///its scale: the stock date pickers' drop-down calendar (LayoutManagerForms.CreateDropCalendar).</summary>
		public LayoutManagerForms GetLayoutManager(){
			return LayoutManager;
		}

		public void CenterFormOnMonitor(){
			Rectangle rectangleWorkingArea=System.Windows.Forms.Screen.FromHandle(this.Handle).WorkingArea;
			this.Location=new Point(
				rectangleWorkingArea.X+rectangleWorkingArea.Width/2-Width/2,
				rectangleWorkingArea.Y+rectangleWorkingArea.Height/2-Height/2
				);
		}

		///<summary>Sets the entire form into "read only" mode by disabling all controls on the form. Pass in any controls that should stay enabled. This can be used to stop users from clicking items they do not have permission for.</summary>
		public void DisableAllExcept(params Control[] enabledControls) {
			foreach(Control ctrl in PanelClient.Controls) {
				if(enabledControls.Contains(ctrl)) {
					continue;
				}
				//Attempt to disable the control.
				try {
					ctrl.Enabled=false;
				}
				catch(Exception ex) {
					//Some controls do not support being disabled.  E.g. the WebBrowser control will throw an exception here.
					ex.DoNothing();
				}
			}
		}

		///<summary>For a window that the log-off closed and that is still there: it goes, so that whoever opened it goes on. From any thread. One that has closed by itself meanwhile is gone already: that must
		///not stop the log-off.</summary>
		public static void DisposeWindow(Form form) {
			try {
				form.Invoke(form.Dispose);
			}
			catch(InvalidOperationException) when(form.IsDisposed || !form.IsHandleCreated) {//no handle any more, or none yet
				Logger.WriteLine("A window was closed already when the log-off closed it: "+form.GetType().Name,"LogOff");
			}
		}

		///<summary>For the log-off, which closes what is open: waits until the window was shown, which comes right after its Load, or is closed, and no longer than millisecondsMax. A window whose Load failed
		///is never shown (HasShown): waiting for it without an end kept the user signed in. For a window without HasShown it doesn't wait.</summary>
		public static void WaitUntilShown(Form form,int millisecondsMax=5000) {
			System.Reflection.PropertyInfo propertyInfo=form.GetType().GetProperty("HasShown");
			if(propertyInfo==null) {
				return;
			}
			System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
			while(!(bool)propertyInfo.GetValue(form) && !IsDisposedOrClosed(form) && stopwatch.ElapsedMilliseconds<millisecondsMax) {
				System.Threading.Thread.Sleep(100);
			}
		}

		///<summary>Returns true if the form passed in has been disposed or if it extends ODForm and HasClosed is true.</summary>
		public static bool IsDisposedOrClosed(Form form) {
			if(form.IsDisposed) {//Usually the system will set IsDisposed to true after a form has closed.
				return true;
			}
			if(form.GetType().GetProperty("HasClosed")!=null) {//Is a Form and has property HasClosed => Assume is an ODForm.
				//Difficult to compare type to ODForm, because it is a template class.
				if((bool)form.GetType().GetProperty("HasClosed").GetValue(form)) {
					return true;
				}
			}
			return false;
		}

		///<summary>If form is minimized, this restores it to either normal or maximized, depending on previous state.</summary>
		public void Restore() {
			if(WindowState==FormWindowState.Minimized) {
				WindowState=_windowStateOld;
			}
		}

		///<summary>Before minimizing or maximizing a window, we need to reduce width and height by 16 and 39 pixels.  This allows the subsequent restore to be the correct size.  Otherwise, window gets slightly bigger with each restore.</summary>
		//public void ShrinkWindowBeforeMinMax() {
		//	if(AreBordersMS){// || UsingUIManager) {
		//		return;//No need to shrink when we don't control the layout
		//	}
		//	//Size=new Size(Width-16,Height-39);//these numbers are the MS border widths.
		//	Size=new Size(Width,Height-31);
		//}
		#endregion Methods - Public

		#region Border Drawing
		///<summary>When maximized, this is the additional inset of panelClient on all 4 sides to compensate for the perimeter getting cut off. This doesn't get scaled.</summary>
		protected int MaxInset(){
			/*if(UsingUIManager){
				return 0;
			}
			if(WindowState==FormWindowState.Maximized){
				return LayoutManager.MaxInset;
			}*/
			//Deprecated
			return 0;
		}

		/*
		public struct MARGINS{
			public int leftWidth;
			public int rightWidth;
			public int topHeight;
			public int bottomHeight;
		}

		
		[DllImport("dwmapi.dll")]
		public static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS pMarInset);

		[DllImport("dwmapi.dll")]
		public static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int attrSize);

		//Window styles fit the 32-bit entry points in either bitness (GetWindowLong/SetWindowLong with GWL_STYLE or GWL_EXSTYLE). A pointer-
		//sized value needs SetWindowLongPtr/GetWindowLongPtr, which only 64-bit user32 exports: in a 32-bit process winuser.h maps those names
		//to SetWindowLong/GetWindowLong, so a declaration must choose by bitness (see ImagingDeviceManager's NativeMethods.SetWindowLongPtr).
		[DllImport("user32.dll", EntryPoint="SetWindowLong")]
		private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
		private int GWL_STYLE=-16;//window style
		private int GWL_EXSTYLE=-20;//extended window style
		private int WS_BORDER=0x008;//Thin line border
		private int WS_THICKFRAME=0x0004;
		private int WS_DLGFRAME=0x004;//dialog box with no titlebar
		private int WS_VSCROLL=0x002;

		[DllImport("user32.dll", EntryPoint="GetWindowLong")]
		private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

		[DllImport("user32.dll", SetLastError=true)]
		static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, Int32 uFlags);
		private int SWP_FRAMECHANGED=0x0020;
		private int SWP_NOMOVE=0x0002;
		private int SWP_NOSIZE=0x0001;
		private int SWP_NOZORDER=0x0004;
		private int SWP_NOOWNERZORDER=0x0200;*/

		public void ShowShadows(){
			//Deprecated
			/*
			if(UsingUIManager){
				//https://stackoverflow.com/questions/2398746/removing-window-border
				//int lStyle = GetWindowLong(Handle, GWL_STYLE);
				//int lStyleNew=lStyle | WS_DLGFRAME;
				//SetWindowLong(Handle,GWL_STYLE,lStyleNew);
				//SetWindowPos(Handle, IntPtr.Zero, 0,0,0,0, SWP_FRAMECHANGED | SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOOWNERZORDER);
				return;
			}
			if(AreBordersMS){
				return;
			}
			//If this is put at top of constructor, it won't work for dialogs. Not sure why.  Works well in Load, for now.
			int DWMWA_NCRENDERING_POLICY=2;//sets the non-client rendering policy
			int DWMNCRP_ENABLED=2;//The non-client area rendering is enabled; the window style (borderless) is ignored.
			DwmSetWindowAttribute(this.Handle,DWMWA_NCRENDERING_POLICY,ref DWMNCRP_ENABLED, 4);
			MARGINS margins = new MARGINS(){
				bottomHeight = 1,//this pixel of intrusion is not noticed because it's covered by our bottom border.
				leftWidth = 0,
				rightWidth = 0,
				topHeight = 0
			};
			DwmExtendFrameIntoClientArea(this.Handle, ref margins);//creates a tiny border to trigger DWM*/
		}

		///<summary>This method or InitializeUIManager must be present on every form that derives from ODForm.  It should be immediately after InitializeComponent.  LayoutManager is responsible for layout of all controls instead of using the default MS layout.  "isLayoutMS" can be set to true for this form.  Downside: no high dpi support.  Exclusively used for internal tools that the customers will not see.  is96dpi must be used only in conjunction with Dpi.SetUnaware(), and Jordan should be involved.</summary>
		protected void InitializeLayoutManager(bool isLayoutMS=false,bool is96dpi=false){
			IsLayoutMS=isLayoutMS;
			LayoutManager=new LayoutManagerForms(this,isLayoutMS,is96dpi);
			//UI-12: every single-line input draws the combo box's frame.
			UiInputFrame.AttachTree(this);
			if(LayoutManager!=null){
				if(WindowState==FormWindowState.Maximized){
					LayoutManager.SetPanelClient(this);
					//Doing it here instead of in Load eliminates the obvious flicker from the form resizing.
					//But there's a downside: A resize prior to the load is new behavior, and a lot of existing code does things upon resize that assumes certain objects
					//have been initialized.  Those new bugs are easy enough to fix (test for null, initialize in declaration, etc), but we would rather avoid them.  
					//So, for non-maximized forms we do this over in the Load, where it won't cause new bugs.
				}
			}
			
		}

		private void PanelBorders_Paint(object sender, PaintEventArgs e){
			if(DesignMode){
				return;
			}
			if(UsingUIManager){
				if(ElementHostUI==null){
					return;
				}
			}
			else{
				if(PanelClient==null){
					return;
				}
			}
			PaintFrame(e.Graphics);//no dispose ref
		}

		///<summary>Paints the window frame into the PanelBorders' Graphics with the shared FramePainter (UI-3), the same painter FormFrame calls, and
		///keeps the caption button rectangles for the mouse handling. Public for the frame tests, which paint a window that is never shown.</summary>
		public void PaintFrame(Graphics g){
			FramePaintArgs framePaintArgs=GetFramePaintArgs();
			if(framePaintArgs==null){
				return;
			}
			FrameColors frameColors=FramePainter.GetColors(framePaintArgs.FrameLook,_colorBorder,_colorBorderOutline,_colorBorderText);
			FramePaintResult framePaintResult=FramePainter.Paint(g,framePaintArgs,frameColors);
			_rectangleButX=framePaintResult.RectangleButX;
			_rectangleHitX=framePaintResult.RectangleHitX;
			if(ControlBox && MaximizeBox){
				_rectangleButMax=framePaintResult.RectangleButMax;
				_rectangleHitMax=framePaintResult.RectangleHitMax;
				if(PanelBorders!=null){
					PanelBorders.RectangleButMax=_rectangleHitMax;//the snap layouts' hit test: the same area as the hover
				}
			}
			if(ControlBox && MinimizeBox){
				_rectangleButMin=framePaintResult.RectangleButMin;
				_rectangleHitMin=framePaintResult.RectangleHitMin;
			}
			_rectangleButtons=framePaintResult.RectangleButtons;
			_rectangleButtonsPaint=framePaintResult.RectangleButtonsPaint;
		}

		///<summary>True when the point (PanelBorders coordinates) is on a caption button's hit area (_rectangleHitX, Max or Min).</summary>
		private bool IsOnCaptionButton(Point point){
			return _rectangleHitX.Contains(point)
				|| (MaximizeBox && _rectangleHitMax.Contains(point))
				|| (MinimizeBox && _rectangleHitMin.Contains(point));
		}

		///<summary>The frame look this window paints: a floating image window's selected or unselected frame, or the ordinary window frame.</summary>
		private EnumFrameLook GetFrameLook(){
			if(this.GetType()==typeof(FormImageFloat)){
				//The floating image windows show which one is selected; the office's colours do not apply to them.
				return IsImageFloatSelected ? EnumFrameLook.ImageFloatSelected : EnumFrameLook.ImageFloatUnselected;
			}
			return EnumFrameLook.Window;
		}

		///<summary>The colour Windows is asked to draw this window's 1 px border in (DWMWA_BORDER_COLOR): the outline the painter uses for its look
		///and the office's Misc Colors. Public for the frame tests.</summary>
		public Color GetDwmBorderColor(){
			return FramePainter.GetColors(GetFrameLook(),_colorBorder,_colorBorderOutline,_colorBorderText).Outline;
		}

		///<summary>Asks Windows for the rounded corners and the border in GetDwmBorderColor (FramePainter.ApplyDwmCorners: only with the program's
		///own frame and the corners on). When the handle is made, and again when the outline colour changes (SetBorderColor,
		///IsImageFloatSelected). Nothing before the handle is made or from another thread.</summary>
		private void ApplyDwmFrame(){
			if(DesignMode || !IsHandleCreated || InvokeRequired){
				return;
			}
			FramePainter.ApplyDwmCorners(Handle,AreBordersMS,GetDwmBorderColor());
		}

		///<summary>Repaints the caption buttons after a hover change: all they paint, from the title bar's top row (_rectangleButtonsPaint). The hit
		///rectangle _rectangleButtons starts 5 px lower, and invalidating only it left the top of the hover fill unpainted on screen.</summary>
		private void InvalidateCaptionButtons(){
			PanelBorders?.Invalidate(_rectangleButtonsPaint);
		}

		///<summary>What FramePainter needs to paint this window's frame, from its LayoutManager (or UIManager) and its title bar state. Null for a
		///window of no size.</summary>
		public FramePaintArgs GetFramePaintArgs(){
			if(Width<1 || Height<1){
				return null;
			}
			FramePaintArgs framePaintArgs=new FramePaintArgs();
			framePaintArgs.Width=Width;
			framePaintArgs.Height=Height;
			framePaintArgs.Text=this.Text;
			framePaintArgs.ControlBox=ControlBox;
			framePaintArgs.MaximizeBox=MaximizeBox;
			framePaintArgs.MinimizeBox=MinimizeBox;
			framePaintArgs.IsMaximized=WindowState==FormWindowState.Maximized;
			framePaintArgs.ShowIcon=ShowIcon;
			framePaintArgs.Icon=Icon;
			framePaintArgs.IsHotX=_isHotX;
			framePaintArgs.IsHotMax=_isHotMax;
			framePaintArgs.IsHotMin=_isHotMin;
			framePaintArgs.FrameLook=GetFrameLook();
			framePaintArgs.IsMainWindowTitle=_fontTitle!=null;
			framePaintArgs.HeightTitleBar=GetHeightTitleBar();
			framePaintArgs.WidthBorder=WidthBorder();
			framePaintArgs.MaxInset=MaxInset();
			framePaintArgs.Scale=Scale;
			framePaintArgs.ScaleF=ScaleF;
			//Title font: had trouble with the font getting bigger each time drawn. There's bad logic somewhere, so we will ignore Font.
			framePaintArgs.TitleFonts=FramePainter.GetTitleFonts(this,ScaleFontODZoom,ScaleMS);
			//What the screen shows of the PanelBorders: where the caption buttons' hover fills start and end.
			if(PanelBorders!=null){
				float scaleMS=UsingUIManager ? _uIManager.GetScaleMS() : LayoutManager.GetScaleMS();
				framePaintArgs.RectangleOnScreen=FramePainter.GetRectangleOnScreen(Size,framePaintArgs.IsMaximized,scaleMS,PanelBorders.Bounds);
			}
			return framePaintArgs;
		}

		///<summary>DASH-THEME (docs/specs/dash-theme.md): the colours of an ordinary window's frame from the office's Misc Colors, as this class
		///paints them; the plain windows the program shows (UiPlainFrame.FuncGetWindowColors: the dashboard's, the progress windows) take them too.</summary>
		public static FrameColors GetWindowFrameColors(){
			return FramePainter.GetColors(EnumFrameLook.Window,_colorBorder,_colorBorderOutline,_colorBorderText);
		}

		///<summary>Takes one of the 3 border colors at a time: the office's Misc Colors item, kept as it is. FramePainter gives the token for an item
		///that holds Open Dental's stock value, and the office's colour for one it changed (UI-3, section 6).</summary>
		protected void SetBorderColor(DefCatMiscColors defCatMiscColors,Color color){
			if(defCatMiscColors==DefCatMiscColors.MainBorder){
				_colorBorder=color;
			}
			if(defCatMiscColors==DefCatMiscColors.MainBorderOutline){
				_colorBorderOutline=color;
			}
			if(defCatMiscColors==DefCatMiscColors.MainBorderText){
				_colorBorderText=color;
			}
			PanelBorders?.Invalidate();
			//The colours are every window's (static): Windows' border of each open window takes the new outline, this one first.
			ApplyDwmFrame();
			foreach(Form form in Application.OpenForms.Cast<Form>().ToList()){
				if(form is FormODBase formODBase && !ReferenceEquals(formODBase,this)){
					formODBase.ApplyDwmFrame();
				}
			}
		}
		#endregion Border Drawing

		#region Border Mouse
		private void PanelBorders_MouseDoubleClick(object sender, MouseEventArgs e){
			base.OnMouseDoubleClick(e);
			if(WindowState==FormWindowState.Maximized){
				return;
			}
			if(UsingUIManager){
				if(e.Y>_uIManager.GetHeightTitleBar()){
					return;
				}
			}
			else{
				if(e.Y>LayoutManager.GetHeightTitleBar()){
					return;
				}
			}
			if(e.X>_rectangleButtons.X-2){
				return;
			}
			if(Cursor.Current==Cursors.SizeNS) {//The up-down arrows are showing, in this case only maximize the height of the window
				System.Windows.Forms.Screen screen=System.Windows.Forms.Screen.FromHandle(this.Handle);
				Bounds=new Rectangle(this.Location.X,0,Size.Width,screen.WorkingArea.Height);
				return;
			}
			WindowState=FormWindowState.Maximized;
		}

		///<summary>If isMouseDown, then one of these is used to specify where.</summary>
		protected enum EnumMouseDownRegion{
			///<summary>Dragging entire form</summary>
			Title,
			Buttons,
			///<summary>Resizing top edge.</summary>
			Top,
			Left,
			Right,
			Bottom,
			UL,
			UR,
			LL,
			LR
		}

		private void PanelBorders_EventMaxClick(object sender,EventArgs e) {
			System.Windows.Forms.Screen screen=System.Windows.Forms.Screen.FromHandle(this.Handle);
			if(WindowState==FormWindowState.Maximized){ //restore down
				WindowState=FormWindowState.Normal;
				if(Location==new Point(0,0)){
					Location=new Point(screen.WorkingArea.X+screen.WorkingArea.Width/2-Width/2,screen.WorkingArea.Y+screen.WorkingArea.Height/2-Height/2);
				}
				if(Location.Y<screen.Bounds.Y){
					Location=new Point(Location.X,screen.WorkingArea.Y);
				}
			}
			else{//maximize
				WindowState=FormWindowState.Maximized;
			}
			OnResizeEnd(new EventArgs());
		}

		private void PanelBorders_EventMouseMoveMax(object sender,EventArgs e) {
			_isHotMax=true;
			PanelBorders.Invalidate();
		}

		private void PanelBorders_EventMouseLeave(object sender,EventArgs e) {
			_isHotMax=false;
			PanelBorders.Invalidate();
		}

		protected void PanelBorders_MouseDown(object sender, MouseEventArgs e){
			if(IsBorderLocked){
				return;
			}
			int widthBorder=5;
			if(!UsingUIManager){
				widthBorder=LayoutManager.WidthBorder();
			}
			if(WindowState==FormWindowState.Maximized && IsOnCaptionButton(e.Location)){
				//A maximized window has no resize edges: a caption button's whole fill is the button, from the screen's top row.
				_enumMouseDownRegion=EnumMouseDownRegion.Buttons;
			}
			else if(e.X<MaxInset()+widthBorder+2 && e.Y<MaxInset()+widthBorder+2){//UL corner
				_enumMouseDownRegion=EnumMouseDownRegion.UL;
			}
			else if(e.X>Width-widthBorder-MaxInset()-1 && e.Y<MaxInset()+widthBorder+2){//UR corner
				_enumMouseDownRegion=EnumMouseDownRegion.UR;
			}
			else if(e.X<MaxInset()+widthBorder+2 && e.Y>Height-widthBorder-MaxInset()-3){//LL corner
				_enumMouseDownRegion=EnumMouseDownRegion.LL;
			}
			else if(e.X>Width-widthBorder-MaxInset()-3 && e.Y>Height-widthBorder-MaxInset()-3){//LR corner
				_enumMouseDownRegion=EnumMouseDownRegion.LR;
			}
			else if(e.X<MaxInset()+widthBorder+1){//left
				_enumMouseDownRegion=EnumMouseDownRegion.Left;
			}
			else if(e.X>Width-widthBorder-MaxInset()-1){//right
				_enumMouseDownRegion=EnumMouseDownRegion.Right;
			}
			else if(e.Y>Height-widthBorder-MaxInset()-1){//bottom
				_enumMouseDownRegion=EnumMouseDownRegion.Bottom;
			}
			else if(e.Y<MaxInset()+widthBorder){//top
				_enumMouseDownRegion=EnumMouseDownRegion.Top;
			}
			else if(e.X>_rectangleButtons.X-2){
				_enumMouseDownRegion=EnumMouseDownRegion.Buttons;
			}
			else{
				_enumMouseDownRegion=EnumMouseDownRegion.Title;
			}
			_pointMouseDownScreen=PanelBorders.PointToScreen(e.Location);
			_pointMouseScreenPrevious=PanelBorders.PointToScreen(e.Location);//required, see notes in MouseMove
			_rectangleOnDesktopMouseDown=DesktopBounds;
		}

		private void PanelBorders_MouseLeave(object sender, EventArgs e){
			Cursor=Cursors.Default;
			_isHotX=false;
			_isHotMax=false;
			_isHotMin=false;
			_toolTipBorderButtons.SetToolTip(this,"");
			PanelBorders.Invalidate();
		}

		private void PanelBorders_MouseMove(object sender, MouseEventArgs e){
			if(UsingUIManager){
				if(_uIManager==null){
					return;
				}
			}
			else{
				if(LayoutManager==null){
					return;
				}
			}
			if(IsBorderLocked){
				return;
			}
			MouseButtons mouseButtons=Control.MouseButtons;//introducing variables for debugging
			Point pointMouse=Control.MousePosition;
			if(Control.MouseButtons==MouseButtons.Left){//mouse is down
				if(_pointMouseScreenPrevious==new Point(0,0)){
					//Handles some edge cases:
					//1. If any combobox is open, and user clicks on title.  MouseMove registers with no MouseDown. Can't remember how 0,0 gets set to handle this.  Maybe this was only tested on a window that had not been dragged.
					//2. If FormImageFloat, user clicks Windows button in title, mouseUp does not register. User then clicks title to hide the menu, and that's when MouseMove fires. To get around this, 0,0 gets set in FormImageFloat.PanelBorders_MouseDown.
					return;
				}
				if(_pointMouseScreenPrevious==Control.MousePosition){//no actual mouse movement
					return;
				}
			}
			#region Cursors
			int widthBorder=5;
			if(!UsingUIManager){
				LayoutManager.WidthBorder();//5, scaled
			}
			if(WindowState==FormWindowState.Maximized && IsOnCaptionButton(e.Location)){
				Cursor=Cursors.Default;//no resize edge on a maximized window's caption buttons
			}
			else if(e.X<MaxInset()+widthBorder+2 && e.Y<MaxInset()+widthBorder+2){//UL corner
				Cursor=Cursors.SizeNWSE;
			}
			else if(e.X>Width-widthBorder-MaxInset()-1 && e.Y<MaxInset()+widthBorder+2){//UR corner
				Cursor=Cursors.SizeNESW;
			}
			else if(e.X<MaxInset()+widthBorder+2 && e.Y>Height-widthBorder-MaxInset()-3){//LL corner
				Cursor=Cursors.SizeNESW;
			}
			else if(e.X>Width-widthBorder-MaxInset()-3 && e.Y>Height-widthBorder-MaxInset()-3){//LR corner
				Cursor=Cursors.SizeNWSE;
			}
			else if(e.X<MaxInset()+widthBorder+1){//left
				Cursor=Cursors.SizeWE;
			}
			else if(e.X>Width-widthBorder-MaxInset()-1){//right
				Cursor=Cursors.SizeWE;
			}
			else if(e.Y<MaxInset()+widthBorder){//&& e.X<_rectangleButtons.X){//top
				Cursor=Cursors.SizeNS;
			}
			else if(e.Y>Height-widthBorder-MaxInset()-1){//bottom
				Cursor=Cursors.SizeNS;
			}
			else{
				Cursor=Cursors.Default;
			}
			#endregion Cursors
			#region Button Hover Effects
			timerHoverSnap.Enabled=false;//we will turn it back on if we are within the max button
			if(_rectangleHitX.Contains(e.Location)){
				if(!_isHotX){//first time
					_toolTipBorderButtons.InitialDelay=1000;
					_toolTipBorderButtons.SetToolTip(this,Lans.g(this,"Close"));
					_isHotX=true;
					_isHotMax=false;
					_isHotMin=false;
					InvalidateCaptionButtons();
				}
			}
			else if(MaximizeBox && _rectangleHitMax.Contains(e.Location)){
				if(!_isHotMax){
					_toolTipBorderButtons.InitialDelay=1000;
					if(WindowState==FormWindowState.Maximized){
						_toolTipBorderButtons.SetToolTip(this,Lans.g(this,"Restore Down"));
					}
					else{
						_toolTipBorderButtons.SetToolTip(this,Lans.g(this,"Maximize"));
					}
					_isHotMax=true;
					_isHotX=false;
					_isHotMin=false;
					InvalidateCaptionButtons();
				}
				//timerHoverSnap.Enabled=false;//was already done above
				timerHoverSnap.Enabled=true;
			}
			else if(MinimizeBox && _rectangleHitMin.Contains(e.Location)){
				if(!_isHotMin){
					_toolTipBorderButtons.InitialDelay=1000;
					_toolTipBorderButtons.SetToolTip(this,Lans.g(this,"Minimize"));
					_isHotMin=true;
					_isHotX=false;
					_isHotMax=false;
					InvalidateCaptionButtons();
				}
			}
			else{
				if(_isHotX || _isHotMax || _isHotMin){
					_toolTipBorderButtons.SetToolTip(this,"");
					_isHotX=false;
					_isHotMax=false;
					_isHotMin=false;
					InvalidateCaptionButtons();
				}
			}
			//PanelBorders.Invalidate(false);//this causes flicker for the entire form, especially listbox. Whether true or false.
			//But putting PanelBorders.Invalidate() after SetDesktopBounds below does not cause flicker
			#endregion Button Hover Effects
			/*#region Taskbar
			//This section has been replaced by the more general solution MouseWatcher.cs
			if(WindowState==FormWindowState.Maximized && e.Y>=Height-16){
				//Check if e.y is at 1080 pixels, or the bottom of the screen
				//Jordan-I don't understand this math, but the comments are here for future use.
				//Example: FormODBase's height=1096, which is 1080 + 8 on top and 8 on bottom for boarders, and FormODBase.Bounds.Y's starting location is -8 which means it's bottom location is 1088.
				//PanelBorders.Height=1081, starting location is 7 therefore the bottom location is 1088 as well
				//MouseMove will fire at e.y=1080 inside of PanelBorders as this is technically 1088 inside of FormODBase
				//Equation=e.Y picked up at 1080 and must be greater than or equal to FormODBase.Height 1096-16 pixels (-8 for top and bottom)
				//Over in LayoutManagerForms.LayoutFormBoundsAndFonts, PanelClient and PanelBorders get set to allow this section to be hit.
				IntPtr hWnd=FindWindow("Shell_TrayWnd", "");
				if(hWnd!=IntPtr.Zero){
					APPBARDATA appBarData = new APPBARDATA();
					appBarData.cbSize = Marshal.SizeOf(appBarData);
					uint uState=(uint)SHAppBarMessage(ABM_GETSTATE,ref appBarData);
					//I'm not going to bother testing which edge it's on.  If it's hidden, we assume lower edge.  So hidden on other edges probably won't work.
					if(uState==ABS_AUTOHIDE){
						BringWindowToTop(hWnd);
					}
				}
			}
			#endregion Taskbar*/
			if(Control.MouseButtons!=MouseButtons.Left){
				return;
			}
			#region Dragging
			_pointMouseScreenPrevious=Control.MousePosition;
			Point pointDelta =new Point(Control.MousePosition.X-_pointMouseDownScreen.X,Control.MousePosition.Y-_pointMouseDownScreen.Y);
			if(WindowState==FormWindowState.Maximized){
				if(_enumMouseDownRegion==EnumMouseDownRegion.Title){
					//ignore small drags in title because user was probably just clicking and we don't want to trigger a "restore down" from _isMaximized
					if(Math.Abs(pointDelta.X)<3 && Math.Abs(pointDelta.Y)<3){
						return;
					}
					//recalc so that new window will be centered on the mouse instead of jumping to 0,0
					_rectangleOnDesktopMouseDown.X=_rectangleOnDesktopMouseDown.X+MaxInset()+e.X-RestoreBounds.Width/2;
					_rectangleOnDesktopMouseDown.Y+=MaxInset();
				}
				else if(_enumMouseDownRegion==EnumMouseDownRegion.Buttons){
					//Don't restore down.  Ignore any drag.
					return;
				}
				else{
					//ignore restoreBounds.  An improvement will be to set RestoreBounds with WinProc.
					//But not many people will try to resize a maximized window, so there's no rush
					_rectangleOnDesktopMouseDown.X+=MaxInset();
					_rectangleOnDesktopMouseDown.Y+=MaxInset();
					_rectangleOnDesktopMouseDown.Width-=MaxInset()*2;
					_rectangleOnDesktopMouseDown.Height-=MaxInset()*2;
				}
				WindowState=FormWindowState.Normal;
			}
			Rectangle rectangleNew=Rectangle.Empty;
			if(_enumMouseDownRegion==EnumMouseDownRegion.UL){
				rectangleNew=new Rectangle(_rectangleOnDesktopMouseDown.X+pointDelta.X,_rectangleOnDesktopMouseDown.Y+pointDelta.Y,
					_rectangleOnDesktopMouseDown.Width-pointDelta.X,_rectangleOnDesktopMouseDown.Height-pointDelta.Y);
			}
			if(_enumMouseDownRegion==EnumMouseDownRegion.UR){
				rectangleNew=new Rectangle(_rectangleOnDesktopMouseDown.X,_rectangleOnDesktopMouseDown.Y+pointDelta.Y,
					_rectangleOnDesktopMouseDown.Width+pointDelta.X,_rectangleOnDesktopMouseDown.Height-pointDelta.Y);
			}
			if(_enumMouseDownRegion==EnumMouseDownRegion.LL){
				rectangleNew=new Rectangle(_rectangleOnDesktopMouseDown.X+pointDelta.X,_rectangleOnDesktopMouseDown.Y,
					_rectangleOnDesktopMouseDown.Width-pointDelta.X,_rectangleOnDesktopMouseDown.Height+pointDelta.Y);
			}
			if(_enumMouseDownRegion==EnumMouseDownRegion.LR){
				rectangleNew=new Rectangle(_rectangleOnDesktopMouseDown.X,_rectangleOnDesktopMouseDown.Y,
					_rectangleOnDesktopMouseDown.Width+pointDelta.X,_rectangleOnDesktopMouseDown.Height+pointDelta.Y);
			}
			if(_enumMouseDownRegion==EnumMouseDownRegion.Left){
				rectangleNew=new Rectangle(_rectangleOnDesktopMouseDown.X+pointDelta.X,_rectangleOnDesktopMouseDown.Y,
					_rectangleOnDesktopMouseDown.Width-pointDelta.X,_rectangleOnDesktopMouseDown.Height);
			}
			if(_enumMouseDownRegion==EnumMouseDownRegion.Right){
				rectangleNew=new Rectangle(_rectangleOnDesktopMouseDown.X,_rectangleOnDesktopMouseDown.Y,
					_rectangleOnDesktopMouseDown.Width+pointDelta.X,_rectangleOnDesktopMouseDown.Height);
				//PanelBorders.Invalidate(_rectangleButtons);
				//PanelBorders.Invalidate(new Rectangle(Width-_widthBorder-1,0,_widthBorder+2,Height));
				//We could get fancy like above, but it was found that a simple PanelBorders.Invalidate() works the same.
			}
			if(_enumMouseDownRegion==EnumMouseDownRegion.Top){
				//NativeMethods.SetWindowPos_Move(Handle,_desktopBoundsMouseDown.X,_desktopBoundsMouseDown.Y+pointDelta.Y,
				//	_desktopBoundsMouseDown.Width,_desktopBoundsMouseDown.Height-pointDelta.Y);
				//Height=_desktopBoundsMouseDown.Height-pointDelta.Y;
				//OnLayout();
				//PanelBorders.Invalidate();
				rectangleNew=new Rectangle(_rectangleOnDesktopMouseDown.X,_rectangleOnDesktopMouseDown.Y+pointDelta.Y,
					_rectangleOnDesktopMouseDown.Width,_rectangleOnDesktopMouseDown.Height-pointDelta.Y);
				//Application.DoEvents();
				//The problem here is that the OK/Close buttons bounce around too much.
			}
			if(_enumMouseDownRegion==EnumMouseDownRegion.Bottom){
				rectangleNew=new Rectangle(_rectangleOnDesktopMouseDown.X,_rectangleOnDesktopMouseDown.Y,
					_rectangleOnDesktopMouseDown.Width,_rectangleOnDesktopMouseDown.Height+pointDelta.Y);
			}
			if(_enumMouseDownRegion==EnumMouseDownRegion.Title){
				if(WindowState==FormWindowState.Maximized){
					//ignore small drags in title because user was probably just clicking and we don't want to trigger a "restore down" from _isMaximized
					if(Math.Abs(pointDelta.X)<3 && Math.Abs(pointDelta.Y)<3){
						return;
					}
					//recalc so that new window will be centered on the mouse instead of jumping to 0,0
					_rectangleOnDesktopMouseDown.X=_rectangleOnDesktopMouseDown.X+e.X-RestoreBounds.Width/2;
					WindowState=FormWindowState.Normal;
				}
				//Can't change W or H here, or dragging to screen with different dpi will fail.
				SetDesktopLocation(_rectangleOnDesktopMouseDown.X+pointDelta.X,_rectangleOnDesktopMouseDown.Y+pointDelta.Y);
				//this does get hit sometimes on a simple click in the title bar, probably because window resize or similar.  We handle that later.
				_isDraggingTitle=true;
			}
			if(rectangleNew!=Rectangle.Empty){
				if(rectangleNew.Width<150){
					rectangleNew.Width=150;//without this, it will go down to 135, but not sure where that limit is coded.
				}
				if(UsingUIManager){
					if(rectangleNew.Height<_uIManager.GetHeightTitleBar()+widthBorder){
						rectangleNew.Height=_uIManager.GetHeightTitleBar()+widthBorder;
					}
				}
				else{
					if(rectangleNew.Height<LayoutManager.GetHeightTitleBar()+widthBorder){
						rectangleNew.Height=LayoutManager.GetHeightTitleBar()+widthBorder;
					}
				}
				SetDesktopBounds(rectangleNew.X,rectangleNew.Y,rectangleNew.Width,rectangleNew.Height);
			}
			//NativeMethods.SendMessage_SETREDRAW(Handle,true);
			//PanelBorders.Invalidate();//Doesn't work well enough. 
Refresh();
			//panelClient.Refresh();//Looked worse than form.Refresh, actually.
			//Application.DoEvents();//Without this, there are huge drag artifacts, especially dragging top downward
			//Jordan 2024-11-07-The above line was causing stack overflow. Artifacts seem better than that, but there might not be any.
			//ResumeLayout();//doesn't help
			//OnResize(new EventArgs());
			#endregion Dragging
		}

		private void PanelBorders_MouseUp(object sender, MouseEventArgs e){
			int minute=DateTime.Now.Minute;//for setting breakpoints
			if(IsBorderLocked){
				return;
			}
			//variables for debugging-----------------------------------------------------------------------------
			System.Windows.Forms.Screen screen=System.Windows.Forms.Screen.FromHandle(this.Handle);
			Point pointMouse=Control.MousePosition;//screen coordinates
			Point pointDesktop=Location;//desktop 
			Rectangle rectangleWorking=screen.WorkingArea;//in screen coords, smaller than screen,Loc in screen coords, size in false 96dpi
			Rectangle rectangleBounds=screen.Bounds;//Loc in screen coords, size in false 96dpi
			//----------------------------------------------------------------------------------------------------
			if(_isDraggingTitle){
				//Because 20.3 is not dpi aware, we do not have access to true screen size.
				_isDraggingTitle=false;
				Point pointDelta =new Point(Control.MousePosition.X-_pointMouseDownScreen.X,Control.MousePosition.Y-_pointMouseDownScreen.Y);
				if(Bounds.Top<screen.Bounds.Top+1 && MaximizeBox && (Math.Abs(pointDelta.X)>3 || Math.Abs(pointDelta.Y)>3)){
					//snap to top to maximize. Only allow if there's a Maximize button.
					WindowState=FormWindowState.Maximized;
				}
				else if(screen.Primary && pointMouse.X==screen.WorkingArea.Right-1){
					//snap to right
					Bounds=new Rectangle(screen.WorkingArea.Left+screen.WorkingArea.Width/2,screen.WorkingArea.Top,screen.WorkingArea.Width/2,screen.WorkingArea.Height);					
				}
				else if(screen.Primary && Control.MousePosition.X==screen.WorkingArea.Left){
					//snap to left
					Bounds=new Rectangle(screen.WorkingArea.Left,screen.WorkingArea.Top,screen.WorkingArea.Width/2,screen.WorkingArea.Height);
				}
				OnResizeEnd(new EventArgs());
				return;
			}
			if(_enumMouseDownRegion!=EnumMouseDownRegion.Buttons){
				//an ordinary border drag resize
				//Mouse up can easily be over a button at this point because of drag to different monitor dpi or minimum size limit.
				OnResizeEnd(new EventArgs());
				return;
			}
			if(_rectangleHitX.Contains(e.Location)){
				OnCloseXClicked();
				return;
			}
			if(_rectangleHitMax.Contains(e.Location) && MaximizeBox){
				/*This won't happen because of PanelBorders WndProc
				if(WindowState==FormWindowState.Maximized){ //restore down
					WindowState=FormWindowState.Normal;
					if(Location==new Point(0,0)){
						Location=new Point(screen.WorkingArea.X+screen.WorkingArea.Width/2-Width/2,screen.WorkingArea.Y+screen.WorkingArea.Height/2-Height/2);
					}
					if(Location.Y<screen.Bounds.Y){
						Location=new Point(Location.X,screen.WorkingArea.Y);
					}
				}
				else{//maximize
					if(this.GetType().ToString()=="FormImageFloat" && IsImageFloatLocked){
						MsgBox.Show(this,"PDFs cannot be undocked.  Double click to open in PDF viewer.");
						return;
					}
					//Windows will not reliably restore the size after maximize.  It gets bigger each time.  We need to trick it by resizing the window before maximizing.
					//This does not cause any flicker
					ShrinkWindowBeforeMinMax();
					if(this.GetType().ToString()=="FormImageFloat"){
						IsImageFloatDocked=false;
						IsImageFloatLocked=false;
					}
					WindowState=FormWindowState.Maximized;
				}
				OnResizeEnd(new EventArgs());*/
				return;
			}
			if(_rectangleHitMin.Contains(e.Location) && MinimizeBox){
				WindowState=FormWindowState.Minimized;
				OnResizeEnd(new EventArgs());
				return;
			}
			//The help button (?), which opened Open Dental's online manual, was removed.
		}
		#endregion Border Mouse

		#region UIManagerTransition
		private int GetHeightTitleBar(){
			if(UsingUIManager){
				return _uIManager.GetHeightTitleBar();
			}
			return LayoutManager.GetHeightTitleBar();
		}

		private int Scale(float val96){
			if(UsingUIManager){
				return _uIManager.Scale(val96);
			}
			return LayoutManager.Scale(val96);
		}

		private float ScaleF(float val96){
			if(UsingUIManager){
				return _uIManager.ScaleF(val96);
			}
			return LayoutManager.ScaleF(val96);
		}

		private float ScaleFontODZoom(float val96){
			if(UsingUIManager){
				return _uIManager.ScaleFontODZoom(val96);
			}
			return LayoutManager.ScaleFontODZoom(val96);
		}

		private float ScaleMS(float val96){
			if(UsingUIManager){
				return _uIManager.ScaleMS(val96);
			}
			return LayoutManager.ScaleMS(val96);
		}

		private int WidthBorder(){
			if(UsingUIManager){
				return _uIManager.Scale(15);//this was obtained by trial and error
				//Its only effect is the spacing to the right of the X close button.
			}
			return LayoutManager.Scale(15);
			//return LayoutManager.WidthBorder();
		}
		#endregion UIManagerTransition

		#region WndProc
		[StructLayout(LayoutKind.Sequential)]
		private struct RECT{
			public int Left, Top, Right, Bottom;

			public RECT(Rectangle rectangle){
				Left = rectangle.Left;
				Top = rectangle.Top;
				Right = rectangle.Right;
				Bottom = rectangle.Bottom;
			}

			public Rectangle ToRectangle(){
				return Rectangle.FromLTRB(Left, Top, Right, Bottom);
			}
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct WINDOWPOS{
			public IntPtr hWnd, hWndInsertAfter;
			public int x, y, cx, cy, flags;
		}

		private const int WM_DPICHANGED=0x02E0;
		private const int WM_NCCALCSIZE = 0x83;
		private const int WM_WINDOWPOSCHANGED=0x0047;
		private const int WM_WINDOWPOSCHANGING=0x0046;//70
		private const int SWP_NOZORDER=0x0004; 
		private const int WM_ACTIVATE=0x0006;

		[StructLayout(LayoutKind.Sequential)]
		private struct NCCALCSIZE_PARAMS{
			//All rect coords relative to screen origin.
			public RECT rgrc0;//Starts as new coords of window after move or resize.  Returns new client rectangle.
			public RECT rgrc1;//Starts as old coords of window before resize.  Returns destination rectangle. We don't use.
			public RECT rgrc2;//Starts as client area before move or resize.  Returns source rectangle. We don't use.
			public WINDOWPOS lppos;
		}

		protected override void WndProc(ref Message m) {
			#region WM_DPICHANGED
			if (m.Msg==WM_DPICHANGED){
				if(UsingUIManager){
					if(_uIManager==null){
						base.WndProc(ref m);
						return;
					}
				}
				else{//using LM
					if(LayoutManager==null){
						base.WndProc(ref m);
						return;
					}
				}
				if(AreBordersMS){
					base.WndProc(ref m);
					LayoutManager.LayoutFormBoundsAndFonts(this);
					return;
				}
				//This is fired by Windows when moving forms between screens and when user changes resolution, etc.
				//We override the auto dpi scaling, which is just awful.  We'll handle it.
				//Use the suggested form size.  MS accurately generates the new bounds when moving between monitors, 
				//except that it doesn't take into account our computerpref.Zoom.
				//?Marshal.AllocHGlobal(Marshal.SizeOf(rectSuggested));
				RECT rectSuggested=(RECT)Marshal.PtrToStructure(m.LParam,typeof(RECT));
				//?Marshal.FreeHGlobal(pRect);
				//DeviceDpi is also unreliable.  Main form reports 96, while some controls on the same form are aware that they are at higher dpi.
				//We can't override that in MS controls, so we don't have total control.
				//RescaleConstantsForDpi seems like it was a failed MS attempt at solving some of this.
				//So we use our own variable: ScaleMy
				int dpiHiLo=m.WParam.ToInt32();
					//(uint)Marshal.PtrToStructure(m.WParam,typeof(uint));
				int dpi=dpiHiLo & 0xffff;//just grab the 2 low bytes
				//The above is not redundant because this form is unaware of DeviceDpi
				//valScreen/ScaleMy();
				SizeF size96Old;
				if(UsingUIManager){
					size96Old=new SizeF(_uIManager.UnscaleF(Width),_uIManager.UnscaleF(Height));
					_uIManager.SetScaleMS(dpi/96f);//example 1.5
				}
				else{
					size96Old=new SizeF(LayoutManager.UnscaleF(Width),LayoutManager.UnscaleF(Height));
					LayoutManager.SetScaleMS(dpi/96f);//example 1.5
				}
				if(WindowState==FormWindowState.Maximized){
					//don't try to resize. This gets hit when user changes resolution or scale of a monitor
					if(UsingUIManager){
						_uIManager.LayoutFormBoundsAndFonts();
					}
					else{
						LayoutManager.LayoutFormBoundsAndFonts(this);
					}
				}
				else{
					Rectangle rectangle=new Rectangle(rectSuggested.Left,rectSuggested.Top,rectSuggested.Right-rectSuggested.Left,rectSuggested.Bottom-rectSuggested.Top);
					if(ComputerPrefs.IsLocalComputerNull()){
						//This WndProc can be hit very early, before a db connection, if starting on a high dpi monitor.  
						//We can't get computerpref now, because then it won't be retrieved later, when we do have a db connection.
					}
					else{
						if(ComputerPrefs.LocalComputer.Zoom!=0){
							//make slight adjustments to the suggested rectangle to include Zoom
							int widthNew,heightNew;
							if(UsingUIManager){
								widthNew=_uIManager.Scale(size96Old.Width);
								heightNew=_uIManager.Scale(size96Old.Height);
							}
							else{
								widthNew=LayoutManager.Scale(size96Old.Width);
								heightNew=LayoutManager.Scale(size96Old.Height);
							}
							//todo: We shouldn't be changing the rectangle, but it's just a small amount.
							//https://learn.microsoft.com/en-us/windows/win32/hidpi/high-dpi-desktop-application-development-on-windows
							rectangle.X-=(widthNew-rectangle.Width)/2;
							rectangle.Y-=(heightNew-rectangle.Height)/2;
							rectangle.Width=widthNew;
							rectangle.Height=heightNew;
						}
					}
					//This line triggers a series of resize events
					Bounds=rectangle;
				}
				PanelBorders?.Invalidate();
				return;
			}
			#endregion WM_DPICHANGED
			#region WM_NCCALCSIZE
			if (m.Msg==WM_NCCALCSIZE){//client area calculation.
				if(AreBordersMS){
					base.WndProc(ref m);
					return;
				}
				if(UsingUIManager) {
					if(IsDpiSystem){
						base.WndProc(ref m);
						return;
					}
					if(m.WParam.Equals(IntPtr.Zero)) {//wParam false
						base.WndProc(ref m);
						return;
					}
					//wParam true
							//base.WndProc(ref m);
					NCCALCSIZE_PARAMS ncCalcSizeParams = (NCCALCSIZE_PARAMS)m.GetLParam(typeof(NCCALCSIZE_PARAMS));
					Rectangle rectangle = ncCalcSizeParams.rgrc0.ToRectangle();//Starts as new coords of window after move or resize.
					//I verified that rectangle==this.Bounds, as it should.
					//Lots of trial and error went into this, but it does match MS now
					//Just like MS, the top resize is within the titlebar, not in the outside shadow.
					//We are leaving an 8 pixel border on L,R,B to show the shadow and allow dragging.
					//See notes in Load
					int widthBorder=(int)Math.Round(8+(5*(_uIManager.GetScaleMS()-1)),MidpointRounding.AwayFromZero);
					rectangle=new Rectangle(rectangle.X+widthBorder,rectangle.Y,rectangle.Width-widthBorder*2,rectangle.Height-widthBorder);
					ncCalcSizeParams.rgrc0 = new RECT(rectangle);
					Marshal.StructureToPtr(ncCalcSizeParams,m.LParam,true);//return screen coords of new window client area
					return;//end of UIManager
				}
				//For layoutManager, we previously filled the entire window, but no more.
				if(LayoutManager==null){
					base.WndProc(ref m);
					return;
				}
				if(m.WParam.Equals(IntPtr.Zero)){//wParam false. Application does not need to indicate the valid part of the client area.
					base.WndProc(ref m);
					return;
					//RECT rect=(RECT)m.GetLParam(typeof(RECT));//contains proposed window rectangle
					//Rectangle rectangle=rect.ToRectangle();
					//rectangle.Inflate(-8,-8);//Leaving this very rough. When it gets hit, it's always followed by multiple hits to wParam=true
					//Marshal.StructureToPtr(new RECT(rectangle), m.LParam, true);//return screen coords of new window client area
					//m.Result = IntPtr.Zero;//always for wParam false
				}
				//wParam true, so we're supposed to indicate valid client area
				//Copied from the UsingUIManager section above
				if(DoCalculateClientArea) {
					NCCALCSIZE_PARAMS ncCalcSizeParams2 = (NCCALCSIZE_PARAMS)m.GetLParam(typeof(NCCALCSIZE_PARAMS));
					Rectangle rectangle2 = ncCalcSizeParams2.rgrc0.ToRectangle();//Starts as new coords of window after move or resize.
					int widthBorder2=(int)Math.Round(8+(5*(LayoutManager.GetScaleMS()-1)),MidpointRounding.AwayFromZero);
					rectangle2=new Rectangle(rectangle2.X+widthBorder2,rectangle2.Y,rectangle2.Width-widthBorder2*2,rectangle2.Height-widthBorder2);
					ncCalcSizeParams2.rgrc0 = new RECT(rectangle2);
					Marshal.StructureToPtr(ncCalcSizeParams2,m.LParam,true);//return screen coords of new window client area
				}
				return;
				//else{//wParam true, so we're supposed to indicate valid client area
					/*
					if(WindowState!=FormWindowState.Maximized){
						m.Result = IntPtr.Zero;//this indicates that client should be same size as window if we don't process NCCALCSIZE_PARAMS
						return;
					}
					NCCALCSIZE_PARAMS ncCalcSizeParams=(NCCALCSIZE_PARAMS)m.GetLParam(typeof(NCCALCSIZE_PARAMS));
					Rectangle rectangle=ncCalcSizeParams.rgrc0.ToRectangle();//Starts as new coords of window after move or resize.
					//I verified that rectangle==this.Bounds, as it should.
					//But it's entirely unclear why we are enlarging rectangle (Bounds) instead of our client rectangle, as documentation says we should.
					//Chosing the new size requires the following understanding:
					//If you SetWindowTheme(Handle,string.Empty,string.Empty); in OnHandleCreated, you will see that a non-themed window has a thick 8 px border.
					//This border is actually still present in a modern theme as an invisible area outside the window. A separate shadow hints at its presence.
					//Enlarging the rectangle to the left, for example, does not move the apparent client rect at all but does shrink the sizing handle outside the window.
					//So what's really happening is that the client rectangle is indeed enlarging, and the 1px border is following it.
					//If the rectangle is enlarged until it apparently fills the window, the exterior sizing handle is reduced to nothing.
					//At that point, the shadow also disappears, so we have to manually add it back.
					//Getting this rectangle to the exact pixel to match MS is tough.  Rounding didn't work. Trunc didn't work.
					//rectangle=new Rectangle(rectangle.X-(int)LayoutManager.ScaleF(8),rectangle.Y-(int)LayoutManager.ScaleF(31),rectangle.Width+(int)LayoutManager.ScaleF(16),rectangle.Height+(int)LayoutManager.ScaleF(39));
					//rectangle=new Rectangle(rectangle.X-8,rectangle.Y-31,rectangle.Width+16,rectangle.Height+39);
					rectangle=new Rectangle(rectangle.X+8,rectangle.Y+31,rectangle.Width-16,rectangle.Height-39);
					//I'm assuming for now that all computers are the same here.  This assumption is because non-themed window works same as modern theme.
					ncCalcSizeParams.rgrc0 = new RECT(rectangle);
					Marshal.StructureToPtr(ncCalcSizeParams, m.LParam, true);//return screen coords of new window client area*/
					//m.Result = IntPtr.Zero;//this indicates that client should be same size as window if we don't process NCCALCSIZE_PARAMS
					//base.WndProc(ref m);
				//}
				//return;
				//To learn more about WM_NCCALCSIZE:
				//https://stackoverflow.com/questions/2135068/how-to-set-the-size-of-the-non-client-area-of-a-win32-window-native
			}
			#endregion WM_NCCALCSIZE
			#region WM_WINDOWPOSCHANGED
			if(m.Msg==WM_WINDOWPOSCHANGED) {
				//This is a workaround needed to make Windows 11 Snap Layout function properly when the window was maximized because of a Microsoft bug that wasn't fixed until .Net 7 https://github.com/dotnet/winforms/issues/6153.
				System.Reflection.FieldInfo restoredBoundsSpecified = typeof(Form).GetField("restoredWindowBoundsSpecified",System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
				if(restoredBoundsSpecified!=null) {
					restoredBoundsSpecified.SetValue(this,BoundsSpecified.None);
				}
			}
			#endregion WM_WINDOWPOSCHANGED
			base.WndProc(ref m);
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct APPBARDATA{
			public int cbSize; // initialize this field using: Marshal.SizeOf(typeof(APPBARDATA));
			public IntPtr hWnd;
			public uint uCallbackMessage;
			public uint uEdge;
			public RECT rect;
			public IntPtr lParam;//LPARAM, pointer-sized (the structure is 36 bytes in a 32-bit process, 48 in a 64-bit one)
		}

		[DllImport("shell32.dll")]
		private static extern IntPtr SHAppBarMessage(uint dwMessage,[In] ref APPBARDATA pData);

		private uint ABM_GETSTATE=4;
		private uint ABS_AUTOHIDE=1;

		[DllImport("user32.dll", SetLastError = true)]
		private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

		[DllImport("user32.dll", SetLastError=true)]
		static extern bool BringWindowToTop(IntPtr hWnd);
		#endregion WndProc

		#region Signal Processing
		public void ProcessSignals(List<Signalod> listSignals) {
			Logger.LogAction("ODForm.ProcessSignals",LogPath.Signals,() => ProcessSignalODs(listSignals),this.GetType().Name);
		}

		///<summary>Override this if your form cares about signal processing.</summary>
		public virtual void ProcessSignalODs(List<Signalod> listSignals) {
		}
		#endregion Signal Processing

		#region Filtering
		///<summary>This introduces a delay between when a filter control is changed and when an action is taken. For example, when searching for a patient, each keystroke changes the filter criteria for the LName, and this makes sure that the grid won't be refreshed more than once per second. Call before form is Shown. Adds the given controls to the list of filter controls. We will loop through all the controls in the list to identify the first control that has had its filter change commited for _waitFilterMs.  Once a filter is commited, the filter action will be invoked and the thread will wait for the next filter change to start the thread again.  Controls which are not text-based will commit immediately and will not use a thread (ex checkboxes). _waitFilterMs: The number of milliseconds to wait after the last user input on one of the specified filter controls to wait before calling _actionFilter. The action runs on the UI thread which means it's safe. But it also means that any db call also runs on the UI thread, so we didn't gain anything at all by implmenting threading.</summary>
		protected void SetFilterControlsAndAction(Action action,int waitFilterMs,params Control[] arrayControls) {
			SetFilterControlsAndAction(action,arrayControls);
			_waitFilterMs=waitFilterMs;
		}

		///<summary>This introduces a delay between when a filter control is changed and when an action is taken. For example, when searching for a patient, each keystroke changes the filter criteria for the LName, and this makes sure that the grid won't be refreshed more than once per second. Call before form is Shown. Adds the given controls to the list of filter controls. We will loop through all the controls in the list to identify the first control that has had its filter change commited for _waitFilterMs.  Once a filter is commited, the filter action will be invoked and the thread will wait for the next filter change to start the thread again.  Controls which are not text-based will commit immediately and will not use a thread (ex checkboxes). _waitFilterMs: The number of milliseconds to wait after the last user input on one of the specified filter controls to wait before calling _actionFilter. The action runs on the UI thread which means it's safe. But it also means that any db call also runs on the UI thread, so we didn't gain anything at all by implmenting threading.</summary>
		protected void SetFilterControlsAndAction(Action action,params Control[] arrayControls) {
			if(HasShown) {
				return;
			}
			_actionFilter=action;
			foreach(Control control in arrayControls) {
				//Keep the following if/else block in alphabetical order to it is easy to see which controls are supported.
				if(control.GetType().IsSubclassOf(typeof(System.Windows.Forms.CheckBox)) || control.GetType()==typeof(System.Windows.Forms.CheckBox)) {
					System.Windows.Forms.CheckBox checkbox = (System.Windows.Forms.CheckBox)control;
					checkbox.CheckedChanged+=Control_FilterCommitImmediate;
				}
				else if(control.GetType()==typeof(UI.CheckBox)) {
					UI.CheckBox checkbox = (UI.CheckBox)control;
					checkbox.CheckedChanged+=Control_FilterCommitImmediate;
				}
				else if(control.GetType().IsSubclassOf(typeof(System.Windows.Forms.ComboBox)) || control.GetType()==typeof(System.Windows.Forms.ComboBox)) {
					System.Windows.Forms.ComboBox comboBox = (System.Windows.Forms.ComboBox)control;
					comboBox.SelectionChangeCommitted+=Control_FilterCommitImmediate;
				}
				else if(control.GetType().IsSubclassOf(typeof(ODDateRangePicker)) || control.GetType()==typeof(ODDateRangePicker)) {
					ODDateRangePicker dateRangePicker = (ODDateRangePicker)control;
					dateRangePicker.CalendarSelectionChanged+=Control_FilterCommitImmediate;
				}
				else if(control.GetType().IsSubclassOf(typeof(ODDatePicker)) || control.GetType()==typeof(ODDatePicker)) {
					ODDatePicker datePicker = (ODDatePicker)control;
					datePicker.DateTextChanged+=Control_FilterChange;
				}
				else if(control.GetType().IsSubclassOf(typeof(TextBoxBase)) || control.GetType()==typeof(TextBoxBase)) {
					//This includes TextBox and RichTextBox, therefore also includes ODtextBox, ValidNum, ValidNumber, ValidDouble.
					control.TextChanged+=Control_FilterChange;
				}
				else if(control.GetType().IsSubclassOf(typeof(System.Windows.Forms.ListBox)) || control.GetType()==typeof(System.Windows.Forms.ListBox)) {
					control.MouseUp+=Control_FilterChange;
				}
				else if(control.GetType().IsSubclassOf(typeof(ComboBoxClinicPicker)) || control.GetType()==typeof(ComboBoxClinicPicker)) {
					((ComboBoxClinicPicker)control).SelectionChangeCommitted+=Control_FilterCommitImmediate;
				}
				else if(control.GetType().IsSubclassOf(typeof(UI.ComboBox)) || control.GetType()==typeof(UI.ComboBox)) {
					((UI.ComboBox)control).SelectionChangeCommitted+=Control_FilterCommitImmediate;
				}
				else if(control.GetType().IsSubclassOf(typeof(UI.ListBox)) || control.GetType()==typeof(UI.ListBox)) {
					//if we make any changes here, we should also consider the same code in Wpf FilterControlsAndAction
					((UI.ListBox)control).MouseUp+=Control_FilterCommitImmediate;
				}
				else {
					throw new NotImplementedException("Filter control of type "+control.GetType().Name+" is undefined.  Define it in ODForm.AddFilterControl().");
				}
				_listControlsFilter.Add(control);
			}
		}
		
		///<summary>A typical try-get, with an additional check to see if the form is disposed or control is disposed.</summary>
		private bool IsControlValid(Control control) {
			if(this.Disposing || this.IsDisposed || control.IsDisposed) {
				return false;
			}
			return true;
		}

		///<summary>Commits the filter action immediately.</summary>
		private void Control_FilterCommitImmediate(object sender,EventArgs e) {
			if(!HasShown) {
				//Form has not finished the Load(...) function.
				//Odds are the form is initializing a filter in the form load and the TextChanged, CheckChanged, etc fired prematurely.
				return;
			}
			_dateTimeLastModified=DateTime.Now;
			FilterActionCommit();//Immediately commit checkbox changes.
		}

		///<summary>Commits the filter action according to the delayed interval and input wakeup algorithm which uses _waitFilterMs.</summary>
		private void Control_FilterChange(object sender,EventArgs e) {
			if(!HasShown) {
				//Form has not finished the Load(...) function.
				//Odds are the form is initializing a filter in the form load and the TextChanged, CheckChanged, etc fired prematurely.
				return;
			}
			Control control=(Control)sender;
			if(!IsControlValid(control)) {
				return;
			}
			if(IsDisposedOrClosed(this)) {
				//FormClosed even has already occurred.  Can happen if a control in _listFilterControls has a filter action subscribed to an event that occurs after the 
				//FormClosed event, ex CellLeave in FormQueryParser triggers TextBox.TextChanged when closing via shortcut keys (Alt+O).
				return;
			}
			_dateTimeLastModified=DateTime.Now;
			if(_threadFilter==null) {//Ignore if we are already running the thread to perform a refresh.
				//The thread does not ever run in a form where the user has not modified the filters.
				#region Init _threadFilter      
				this.FormClosed+=new FormClosedEventHandler(this.ODForm_FormClosed); //Wait until closed event so inheritor has a chance to cancel closing event.
				//No need to add thread waiting. We will take care of this with _waitFilterMs within our own thread when it runs.
				_threadFilter=new ODThread(1,((t)=> { ThreadCheckFilterChangeCommitted(t); })); 
				_threadFilter.Name="ODFormFilterThread_"+Name;
				//Do not add an exception handler here. It would inadvertantly swallow real exceptions as thrown by the Main thread.
				_threadFilter.Start(false);//We will quit the thread ourselves so we can track other variables.
				#endregion
			}
			else {
				_threadFilter.Wakeup();
			}
		}
		
		///<summary>The thread belonging to Control_FilterChange.</summary>
		private void ThreadCheckFilterChangeCommitted(ODThread thread) {
			//Might be running after FormClosing()
			foreach(Control control in _listControlsFilter) {
				if(thread.HasQuit) {//In case the thread is executing when the user closes the form and QuitSync() is called in FormClosing().
					return;
				}
				if(!IsControlValid(control)) {//Just in case.
					continue;
				}
				double diff=(DateTime.Now-_dateTimeLastModified).TotalMilliseconds;
				if(diff<=_waitFilterMs) {//Time elapsed is less than specified time.
					continue;//Check again later.
				}
				FilterActionCommit();
				thread.Wait(int.MaxValue);//Wait forever... or until Control_FilterChange(...) wakes the thread up or until form is closed.
				break;//Do not check other controls since we just called the filters action.
			}
		}

		///<summary>The action always runs on the UI thread.</summary>
		private void FilterActionCommit() {
			Exception ex=null;
			//Synchronously invoke the "Refresh"/filter action function for the form on the main thread and invoke to prevent thread access violation exceptions.
			this.InvokeIfNotDisposed(()=> {
				//Only invoke if action handler has been set.
				try {
					_actionFilter?.Invoke();
				}
				catch(Exception e) {
					//Simply throwing here would replace the stack trace with this thread's stack. 
					//Provide this exception as the inner exception below once we are out of the main thread's invoke to preserve both.
					ex=e;
				}
			});
			//Throw any errors that happened within the worker delegate while we were in a threaded context.
			ODException.TryThrowPreservedCallstack(ex);
		}



		#endregion Filtering

		private void InitializeComponent() {
			this.SuspendLayout();
			// 
			// FormODBase
			// 
			this.BackColor = System.Drawing.SystemColors.Control;
			this.ClientSize = new System.Drawing.Size(284, 261);
			this.Name = "FormODBase";
			this.ResumeLayout(false);

		}
	}
}


#region Ignore these notes
//There are many ways to draw a window border.  Here are a few possibilities:
//1.(How we do it) Put all controls into a PanelClient that is slightly smaller than the form.  Eliminate MS borders.  
//  Add PanelBorder, filling the form, behind PanelClient.  This is where drawing and mouse happens.
//  Downsides: Any control.Parent would fail if it's assuming a form, but there aren't many. Switch to control.TopLevelControl, which is guaranteed to be the form.
//  Manual layout uses ClientSize, so ClientSize.get was tweaked to hide the base version and instead use the PanelClient.ClientSize.
//  Flicker when resizing seems to be an unsolvable problem.  People don't resize very often, and many of my favorite UIs flicker when resizing.  So we will live with it.
//  I'm pretty sure there are some Win32 tweaks we can add to remove the kinds of flicker caused by multiple resizes.
//2.Same as above, except draw directly on main form.  This was not possible due to a bug in MS, as described in PanelBorder above.
//3.(Worked but decided against it) Added 4 docked panels to sides to push in any docked controls.  Move all non-docked controls down and right on load. 
//  Downsides: Any manual layoutcould no longer use 0,0 as origin and would be different than it was in designer.
//  Flicker was same as #1.
//  Finally, controls could spill over onto border.
//4.(Worked but decided against it) Overrode WndProc to assign a sizable border.  
//  https://www.codeproject.com/Tips/1081558/Custom-Border-Windows-Style
//  Had same flicker as 1 and 2.  Didn't give me enough control over exact boundaries and behaviors.
//5. Use WndProc to gain access to non-client area for drawing
//  http://geekswithblogs.net/kobush/articles/CustomBorderForms.aspx
//  No code example available.  He says his solution is buggy.
//6. Windows Style Builder? Seems like old tech.
//7. Wrap the WinForm in a WPF form. This would probably work, but probably wouldn't solve the flicker.

//2020-05-05- Issues for later:
//ODProgress and Help both have UI in a separate thread from the main OD thread.
//This is bad.  Both should be deprecated and rewritten.
//ODProgress has tentacles, including ODMessageBox and various code inside this class.
//As long as ODProgress exists, none of the related code can be damaged.
//Another issue to be aware of is how OD forces closing.
//It must force various open windows to close, 
//so there is a fair amount of code scattered around that tries to close windows and then kills them.
//This code will generally stay in place since it's good.
//Signal processing code doesn't really need to be in this class, so we might move it eventually.
//This would allow more forms to process signals, even if they didn't inherit from FormODBase.
//For example, our internal tools.



#endregion Ignore these notes