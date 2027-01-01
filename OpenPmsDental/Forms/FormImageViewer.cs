using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	///<summary>The image viewer window. A double-click on an image in the Imaging module (a filled mount slot, a single image, or an image in the tree) opens that one image here. It opens maximised, an ordinary window that can be restored, moved to another monitor and closed (owner, 2026-12-18, IMG-VIEW2, replacing "never maximised" of 2026-11-22), with a side bar: the zoom, and the Enhance controls (ControlImageEnhance, as the Enhance window has them), which save to the image as the Enhance window saves. A double-click on the image or Esc closes it, and the mount then selects the image last shown. Left and Right step through the mount's images, the wheel zooms at the pointer, a drag pans and Home fits the image again. The image shows as the module shows it (rotation, flip, crop, brightness/contrast, drawings). One window is reused for every double-click.</summary>
	public class FormImageViewer:FormODBase {
		#region Fields - Private
		///<summary>The image surface. The window's two controls are made in code (BuildControls), so the window has no designer file for the UI
		///rollout's designer scans.</summary>
		private ControlDoubleBuffered canvas;
		///<summary>The line over the image: its place in the mount, when it was taken, its teeth, and the keys.</summary>
		private Label labelInfo;
		///<summary>IMG-VIEW2: the side bar on the right: the zoom rows, then the Enhance controls.</summary>
		private Panel panelBar;
		private ControlImageEnhance controlImageEnhance;
		private TrackBar trackZoom;
		private Label labelZoomValue;
		private UI.Button butZoomFit;
		private UI.Button butZoom100;
		private UI.Button butZoomOut;
		private UI.Button butZoomIn;
		///<summary>True while the zoom slider is set in code, so its event does nothing.</summary>
		private bool _isFillingZoom;
		///<summary>Bounds of the last viewer window closed in its normal state, this run of the program. Empty until then.</summary>
		private static Rectangle _rectangleLast=Rectangle.Empty;
		private Bitmap _bitmap;
		private ControlImageDisplay _controlImageDisplay;
		///<summary>Index in the source's documents of the image showing; -1 for none.</summary>
		private int _idxShowing=-1;
		///<summary>SetImage showed an image that is not in the module: the window never reloads from a source.</summary>
		private bool _isStandalone;
		private bool _isPanning;
		///<summary>True from SetSource until the next Activated, which then needs no second render of the image just loaded.</summary>
		private bool _isJustLoaded;
		///<summary>The source's indexes the window can show, in viewing order.</summary>
		private List<int> _listIdxs=new List<int>();
		private NodeTypeAndKey _nodeTypeAndKeySource;
		private Point _pointMouseDown;
		///<summary>The image centre's offset from the canvas centre, in canvas pixels.</summary>
		private PointF _pointFPan;
		private PointF _pointFPanMouseDown;
		///<summary>1 is the image fitted to the canvas.</summary>
		private float _zoom=1;
		private const float ZOOM_MAX=32;
		private const float ZOOM_MIN=0.25f;
		private const float ZOOM_STEP=1.2f;
		#endregion Fields - Private

		#region Constructor
		public FormImageViewer() {
			BuildControls();
			InitializeLayoutManager();
			Lan.F(this);
		}

		///<summary>Makes the window's controls: the info line docked at the top (8 px side padding, the grid's container padding) and the image
		///surface filling the rest.</summary>
		private void BuildControls(){
			SuspendLayout();
			labelInfo=new Label();
			labelInfo.Dock=DockStyle.Top;
			labelInfo.Name="labelInfo";
			labelInfo.Padding=new Padding(UiGrid.PAD,0,UiGrid.PAD,0);
			labelInfo.Size=new Size(800,30);
			labelInfo.TabIndex=0;
			labelInfo.TextAlign=ContentAlignment.MiddleLeft;
			labelInfo.Font=UiTheme.FontBody;
			labelInfo.ForeColor=UiTheme.TextSecondary;
			labelInfo.BackColor=UiTheme.SurfaceSubtle;
			canvas=new ControlDoubleBuffered();
			canvas.Dock=DockStyle.Fill;
			canvas.Name="canvas";
			canvas.TabIndex=1;
			canvas.Paint+=canvas_Paint;
			canvas.MouseDoubleClick+=canvas_MouseDoubleClick;
			canvas.MouseDown+=canvas_MouseDown;
			canvas.MouseMove+=canvas_MouseMove;
			canvas.MouseUp+=canvas_MouseUp;
			canvas.MouseWheel+=canvas_MouseWheel;
			canvas.Resize+=canvas_Resize;
			BuildBar();
			ClientSize=new Size(800+panelBar.Width,Math.Max(550,labelInfo.Height+controlImageEnhance.Bottom));//the restore size holds the bar
			Controls.Add(canvas);
			Controls.Add(panelBar);
			Controls.Add(labelInfo);
			Name="FormImageViewer";
			ShowIcon=false;
			Text="Image";
			Activated+=FormImageViewer_Activated;
			FormClosing+=FormImageViewer_FormClosing;
			FormClosed+=FormImageViewer_FormClosed;
			ResumeLayout(false);
		}

		///<summary>IMG-VIEW2: the side bar, docked on the right, on the UI-12 grid: Zoom (its slider and the size it shows at), the Fit, 100%, - and +
		///buttons, a section gap, then the Enhance controls.</summary>
		private void BuildBar(){
			panelBar=new Panel { Dock=DockStyle.Right,Name="panelBar",BackColor=UiTheme.SurfaceSubtle };
			int x=UiGrid.PAD;
			int y=UiGrid.PAD;
			const int widthLabel=76;//the Enhance rows' label column, so the zoom slider lines up with theirs
			const int widthValue=44;
			Label labelZoom=new Label { Location=new Point(x,y),Size=new Size(widthLabel,UiGrid.FIELD_HEIGHT),Text="Zoom",TextAlign=ContentAlignment.MiddleRight,
				Name="labelZoom" };
			panelBar.Controls.Add(labelZoom);
			trackZoom=new TrackBar { AutoSize=false,TickStyle=TickStyle.None,Name="trackZoom",SmallChange=1,LargeChange=2 };
			trackZoom.Location=new Point(labelZoom.Right+UiGrid.LABEL_GAP,y);
			trackZoom.Size=new Size(ControlImageEnhance.WIDTH_CONTENT-widthLabel-UiGrid.LABEL_GAP-UiGrid.ITEM_GAP-widthValue,UiGrid.FIELD_HEIGHT);
			trackZoom.Minimum=GetZoomStep(ZOOM_MIN);
			trackZoom.Maximum=GetZoomStep(ZOOM_MAX);
			trackZoom.Value=0;
			trackZoom.ValueChanged+=trackZoom_ValueChanged;
			panelBar.Controls.Add(trackZoom);
			labelZoomValue=new Label { Location=new Point(trackZoom.Right+UiGrid.ITEM_GAP,y),Size=new Size(widthValue,UiGrid.FIELD_HEIGHT),
				TextAlign=ContentAlignment.MiddleRight,Name="labelZoomValue",ForeColor=UiTheme.TextSecondary };
			panelBar.Controls.Add(labelZoomValue);
			y+=UiGrid.PITCH;
			int xButton=trackZoom.Left;
			butZoomFit=AddBarButton("butZoomFit","Fit",ref xButton,y,(s,a) => ResetZoom());
			butZoom100=AddBarButton("butZoom100","100%",ref xButton,y,(s,a) => ZoomToActualSize());
			butZoomOut=AddBarButton("butZoomOut","-",ref xButton,y,(s,a) => ZoomAt(1/ZOOM_STEP,new Point(canvas.Width/2,canvas.Height/2)));
			butZoomIn=AddBarButton("butZoomIn","+",ref xButton,y,(s,a) => ZoomAt(ZOOM_STEP,new Point(canvas.Width/2,canvas.Height/2)));
			y+=26+UiGrid.SECTION_GAP;
			controlImageEnhance=new ControlImageEnhance { Location=new Point(0,y),Name="controlImageEnhance" };
			controlImageEnhance.EventPreviewed+=controlImageEnhance_EventPreviewed;
			panelBar.Controls.Add(controlImageEnhance);
			panelBar.Width=controlImageEnhance.Width;
		}

		private UI.Button AddBarButton(string name,string text,ref int x,int y,EventHandler eventHandlerClick){
			int width=text.Length>2 ? 52 : 32;
			UI.Button button=new UI.Button { Location=new Point(x,y),Size=new Size(width,26),Name=name,Text=text,TabStop=true };
			button.Click+=eventHandlerClick;
			panelBar.Controls.Add(button);
			x+=width+UiGrid.ITEM_GAP;
			return button;
		}
		#endregion Constructor

		#region Methods - Public
		///<summary>Shows the image at idx of controlImageDisplay. Called for every double-click, also while the window is open.</summary>
		public void SetSource(ControlImageDisplay controlImageDisplay,int idx){
			if(_controlImageDisplay!=null){
				_controlImageDisplay.Disposed-=controlImageDisplay_Disposed;
			}
			if(_controlImageDisplay!=null){
				_controlImageDisplay.EventAdjustSaved-=controlImageDisplay_EventAdjustSaved;
			}
			_controlImageDisplay=controlImageDisplay;
			_controlImageDisplay.Disposed+=controlImageDisplay_Disposed;
			_controlImageDisplay.EventAdjustSaved+=controlImageDisplay_EventAdjustSaved;
			_nodeTypeAndKeySource=controlImageDisplay.GetNodeTypeAndKey();
			ShowIdx(idx);
			//The Activated that follows (Show, or Activate on reuse) needs no second render; an active window gets no Activated.
			_isJustLoaded=Form.ActiveForm!=this;
		}

		///<summary>IMG-DISP-2 (Image Info's Open, design 4.9): shows one image that is not in the module, such as the 16-bit original of an X-ray in a
		///hidden category. The window owns bitmap from now on and disposes it; it has no source, so the module's keys (Enhance, teeth) do nothing.</summary>
		public void SetImage(Bitmap bitmap,string text){
			_isStandalone=true;
			controlImageEnhance.SetTarget(null,-1);//nothing in the module to change
			_bitmap?.Dispose();
			_bitmap=bitmap;
			_listIdxs=new List<int>();
			_idxShowing=-1;
			_zoom=1;
			_pointFPan=PointF.Empty;
			Text=Lan.g(this,"Image");
			labelInfo.Text=text??"";
			FillZoom();
			canvas.Invalidate();
		}

		///<summary>IMG-VIEW2 (owner, 2026-12-18): shows the window, then maximises it, on the monitor of its start bounds (SetStartBounds). A form
		///maximised before it is shown would open on the primary monitor (FormODBase's notes), not the one the program or the last viewer was on.</summary>
		public void ShowMaximised(){
			Show();
			WindowState=FormWindowState.Maximized;
		}

		///<summary>Places a window that is not showing yet: the last bounds used this run if they are still on a screen, otherwise about two thirds of the screen the Imaging module is on, centred on it.</summary>
		public void SetStartBounds(Control controlOnScreen){
			StartPosition=FormStartPosition.Manual;
			if(!_rectangleLast.IsEmpty && Array.Exists(System.Windows.Forms.Screen.AllScreens,x => x.WorkingArea.IntersectsWith(_rectangleLast))){
				Bounds=_rectangleLast;
				return;
			}
			Rectangle rectangleArea=System.Windows.Forms.Screen.FromControl(controlOnScreen).WorkingArea;
			int width=rectangleArea.Width*2/3;
			int height=rectangleArea.Height*2/3;
			Bounds=new Rectangle(rectangleArea.Left+(rectangleArea.Width-width)/2,rectangleArea.Top+(rectangleArea.Height-height)/2,width,height);
		}
		#endregion Methods - Public

		#region Methods - Event Handlers
		private void canvas_MouseDoubleClick(object sender,MouseEventArgs e) {
			if(e.Button!=MouseButtons.Left){
				return;
			}
			Close();
		}

		private void canvas_MouseDown(object sender,MouseEventArgs e) {
			if(e.Button!=MouseButtons.Left){
				return;
			}
			_isPanning=true;
			_pointMouseDown=e.Location;
			_pointFPanMouseDown=_pointFPan;
		}

		private void canvas_MouseMove(object sender,MouseEventArgs e) {
			if(!_isPanning){
				return;
			}
			_pointFPan=new PointF(_pointFPanMouseDown.X+e.X-_pointMouseDown.X,_pointFPanMouseDown.Y+e.Y-_pointMouseDown.Y);
			canvas.Invalidate();
		}

		private void canvas_MouseUp(object sender,MouseEventArgs e) {
			_isPanning=false;
		}

		private void canvas_MouseWheel(object sender,MouseEventArgs e) {
			ZoomAt(e.Delta>0 ? ZOOM_STEP : 1/ZOOM_STEP,e.Location);
		}

		private void canvas_Paint(object sender,PaintEventArgs e) {
			Graphics g=e.Graphics;
			g.Clear(canvas.BackColor);
			if(_bitmap==null){
				//The background is the mount's colour (often black) or white, so the note takes the theme's text colour that reads on it.
				Color colorText=canvas.BackColor.GetBrightness()<0.5f ? UiTheme.TextOnAccent : UiTheme.TextSecondary;
				TextRenderer.DrawText(g,Lan.g(this,"This image is not loaded."),UiTheme.FontBody,canvas.ClientRectangle,colorText,
					TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
				return;
			}
			float scale=GetScaleFit()*_zoom;
			g.InterpolationMode=InterpolationMode.HighQualityBicubic;
			g.PixelOffsetMode=PixelOffsetMode.HighQuality;
			g.TranslateTransform(canvas.Width/2f+_pointFPan.X,canvas.Height/2f+_pointFPan.Y);
			g.ScaleTransform(scale,scale);
			g.DrawImage(_bitmap,-_bitmap.Width/2f,-_bitmap.Height/2f,_bitmap.Width,_bitmap.Height);
		}

		private void canvas_Resize(object sender,EventArgs e) {
			FillZoom();
			canvas.Invalidate();
		}

		///<summary>IMG-VIEW2: a preview of the bar's Enhance controls (not saved yet) shows here at once; the module's display already has it.</summary>
		private void controlImageEnhance_EventPreviewed(object sender,EventArgs e) {
			if(!IsSourceValid() || _idxShowing<0){
				return;
			}
			_bitmap?.Dispose();
			_bitmap=_controlImageDisplay.GetViewerBitmap(_idxShowing);
			canvas.Invalidate();
			canvas.Update();//drawn inside the timed preview, so a slow image paces the slider (FB-4d)
		}

		private void trackZoom_ValueChanged(object sender,EventArgs e) {
			if(_isFillingZoom){
				return;
			}
			float zoomNew=Math.Max(ZOOM_MIN,Math.Min(ZOOM_MAX,(float)Math.Pow(ZOOM_STEP,trackZoom.Value)));
			ZoomAt(zoomNew/_zoom,new Point(canvas.Width/2,canvas.Height/2));
		}

		private void controlImageDisplay_Disposed(object sender,EventArgs e) {
			//The image left the module (another image was opened in its place, or the patient changed).
			if(!IsDisposed && !Disposing){
				CloseLater();
			}
		}

		private void controlImageDisplay_EventAdjustSaved(object sender,EventArgs e) {
			if(!IsDisposed){
				ShowIdx(_idxShowing,keepZoom:true);
			}
		}

		private void FormImageViewer_Activated(object sender,EventArgs e) {
			//Picks up changes made in the module while this window was in the background, such as a rotation or brightness.
			if(_isStandalone){
				return;//SetImage: nothing in the module to follow
			}
			if(_isJustLoaded){
				_isJustLoaded=false;
				return;
			}
			ShowIdx(_idxShowing,keepZoom:true);
		}

		private void FormImageViewer_FormClosing(object sender,FormClosingEventArgs e) {
			controlImageEnhance.FlushPending();//a change still waiting is saved
			//The normal bounds, also when closed maximised: the next viewer opens maximised on the monitor this one was on.
			_rectangleLast=WindowState==FormWindowState.Normal ? Bounds : RestoreBounds;
			if(IsSourceValid()){
				_controlImageDisplay.SelectFromViewer(_idxShowing);
			}
		}

		private void FormImageViewer_FormClosed(object sender,FormClosedEventArgs e) {
			if(_controlImageDisplay!=null){
				_controlImageDisplay.Disposed-=controlImageDisplay_Disposed;
				_controlImageDisplay.EventAdjustSaved-=controlImageDisplay_EventAdjustSaved;
			}
			_bitmap?.Dispose();
			_bitmap=null;
		}
		#endregion Methods - Event Handlers

		#region Methods - Private
		///<summary>Closes the window once the current message is handled. A window that was never shown has no handle yet and is disposed at once.</summary>
		private void CloseLater(){
			if(IsDisposed || Disposing){
				return;
			}
			if(!IsHandleCreated){
				//Never shown, so FormClosed will not run its clean-up.
				if(_controlImageDisplay!=null){
					_controlImageDisplay.Disposed-=controlImageDisplay_Disposed;
				}
				Dispose();
				return;
			}
			OpeningWindow.CloseLater(this);
		}

		private float GetScaleFit(){
			if(_bitmap==null || _bitmap.Width==0 || _bitmap.Height==0){
				return 1;
			}
			return Math.Min((float)canvas.Width/_bitmap.Width,(float)canvas.Height/_bitmap.Height);
		}

		///<summary>False when the image has left the module, so the window has nothing to show.</summary>
		private bool IsSourceValid(){
			if(_controlImageDisplay==null || _controlImageDisplay.IsDisposed){
				return false;
			}
			return _controlImageDisplay.GetNodeTypeAndKey().IsMatching(_nodeTypeAndKeySource);
		}

		protected override bool ProcessCmdKey(ref Message msg,Keys keyData) {
			switch(keyData){
				case Keys.Escape:
					Close();
					return true;
			}
			if(panelBar.ContainsFocus && IsKeyForTheBar(keyData)){
				return base.ProcessCmdKey(ref msg,keyData);//IMG-VIEW2: a slider of the bar has the focus: the arrows and Home move it
			}
			switch(keyData){
				case Keys.Left:
					Step(-1);
					return true;
				case Keys.Right:
					Step(1);
					return true;
				case Keys.Home:
					ResetZoom();
					return true;
				case Keys.A:
					//Enhance (IMG-P3b): IMG-VIEW2 has the Enhance controls in the side bar; A puts the focus on them (a save shows here: EventAdjustSaved).
					if(IsSourceValid()){
						controlImageEnhance.Focus();
					}
					return true;
				case Keys.Control|Keys.Z:
				case Keys.Control|Keys.Y:
					//IMG-P3c: the Enhance controls' undo and redo, on the image this window shows (the bar's)
					if(IsSourceValid()){
						controlImageEnhance.UndoRedo(keyData==(Keys.Control|Keys.Y));
					}
					return true;
				case Keys.T:
					//The teeth of the image showing (imaging design P2): the module's picker saves them; this window then shows the new teeth.
					if(IsSourceValid()){
						_controlImageDisplay.EditTeeth(_idxShowing);
						ShowIdx(_idxShowing,keepZoom:true);
					}
					return true;
				case Keys.Add:
				case Keys.Oemplus:
					ZoomAt(ZOOM_STEP,new Point(canvas.Width/2,canvas.Height/2));
					return true;
				case Keys.Subtract:
				case Keys.OemMinus:
					ZoomAt(1/ZOOM_STEP,new Point(canvas.Width/2,canvas.Height/2));
					return true;
			}
			return base.ProcessCmdKey(ref msg,keyData);
		}

		private void ResetZoom(){
			_zoom=1;
			_pointFPan=PointF.Empty;
			FillZoom();
			canvas.Invalidate();
		}

		///<summary>IMG-VIEW2: the keys a focused control of the side bar keeps (a slider's arrows, Home and End, a button's Space).</summary>
		private static bool IsKeyForTheBar(Keys keyData){
			switch(keyData){
				case Keys.Left:
				case Keys.Right:
				case Keys.Up:
				case Keys.Down:
				case Keys.Home:
				case Keys.End:
				case Keys.PageUp:
				case Keys.PageDown:
					return true;
			}
			return false;
		}

		///<summary>IMG-VIEW2: the zoom slider's step for a zoom (1 is the image fitted; each step is ZOOM_STEP, as the wheel's).</summary>
		private static int GetZoomStep(float zoom){
			return (int)Math.Round(Math.Log(zoom)/Math.Log(ZOOM_STEP));
		}

		///<summary>IMG-VIEW2: the zoom slider and the size the image shows at (100% is one image pixel to one screen pixel).</summary>
		private void FillZoom(){
			if(trackZoom==null){
				return;
			}
			_isFillingZoom=true;
			trackZoom.Value=Math.Max(trackZoom.Minimum,Math.Min(trackZoom.Maximum,GetZoomStep(_zoom)));
			_isFillingZoom=false;
			labelZoomValue.Text=_bitmap==null ? "" : ((int)Math.Round(GetScaleFit()*_zoom*100)).ToString()+"%";
			bool isImage=_bitmap!=null;
			foreach(Control control in new Control[] { trackZoom,butZoomFit,butZoom100,butZoomOut,butZoomIn }){
				control.Enabled=isImage;
			}
		}

		///<summary>IMG-VIEW2: one image pixel to one screen pixel, centred.</summary>
		private void ZoomToActualSize(){
			float scaleFit=GetScaleFit();
			if(_bitmap==null || scaleFit<=0){
				return;
			}
			_zoom=Math.Max(ZOOM_MIN,Math.Min(ZOOM_MAX,1/scaleFit));
			_pointFPan=PointF.Empty;
			FillZoom();
			canvas.Invalidate();
		}

		///<summary>Loads the image at idx from the source. Closes the window when the image has left the module. With keepZoom, the zoom and pan stay when idx is the image already showing.</summary>
		private void ShowIdx(int idx,bool keepZoom=false){
			if(!IsSourceValid()){
				CloseLater();
				return;
			}
			_listIdxs=_controlImageDisplay.GetViewerIndexes();
			if(_controlImageDisplay.IsLoadingPictures && !_listIdxs.Contains(idx)){
				return;//its picture is coming again (SPEED step 3): what shows stays
			}
			if(_listIdxs.Count==0){
				CloseLater();
				return;
			}
			if(!_listIdxs.Contains(idx)){
				idx=_listIdxs[0];
			}
			if(!keepZoom || idx!=_idxShowing){
				_zoom=1;
				_pointFPan=PointF.Empty;
			}
			_idxShowing=idx;
			//IMG-VIEW2: the side bar's Enhance controls change this image; the module previews only its selected image, so it selects it first.
			_controlImageDisplay.SelectFromViewer(idx);
			controlImageEnhance.SetTarget(_controlImageDisplay,idx);
			_bitmap?.Dispose();
			_bitmap=_controlImageDisplay.GetViewerBitmap(idx);
			canvas.BackColor=_controlImageDisplay.GetViewerBackColor();
			Text=_controlImageDisplay.GetViewerTitle();
			List<string> listParts=new List<string>();
			if(_listIdxs.Count>1){
				listParts.Add(Lan.g(this,"Image")+" "+(_listIdxs.IndexOf(idx)+1)+" "+Lan.g(this,"of")+" "+_listIdxs.Count);
			}
			string details=_controlImageDisplay.GetViewerText(idx);
			if(details!=""){
				listParts.Add(details);
			}
			if(_listIdxs.Count>1){
				listParts.Add(Lan.g(this,"Left/Right: previous/next image"));
			}
			listParts.Add(Lan.g(this,"Wheel: zoom, Home: fit"));
			listParts.Add(Lan.g(this,"T: teeth"));
			listParts.Add(Lan.g(this,"Double-click or Esc: close"));
			labelInfo.Text=string.Join("   |   ",listParts);
			FillZoom();
			canvas.Invalidate();
		}

		///<summary>Moves to the previous (-1) or next (1) image of the mount. Stops at the first and last.</summary>
		private void Step(int direction){
			int pos=_listIdxs.IndexOf(_idxShowing)+direction;
			if(pos<0 || pos>_listIdxs.Count-1){
				return;
			}
			ShowIdx(_listIdxs[pos]);
		}

		///<summary>Multiplies the zoom by factor, keeping the image point under pointCanvas where it is.</summary>
		private void ZoomAt(float factor,Point pointCanvas){
			if(_bitmap==null){
				return;
			}
			float zoomNew=Math.Max(ZOOM_MIN,Math.Min(ZOOM_MAX,_zoom*factor));
			float ratio=zoomNew/_zoom;
			PointF pointFFromCentre=new PointF(pointCanvas.X-canvas.Width/2f,pointCanvas.Y-canvas.Height/2f);
			_pointFPan=new PointF(pointFFromCentre.X-(pointFFromCentre.X-_pointFPan.X)*ratio,pointFFromCentre.Y-(pointFFromCentre.Y-_pointFPan.Y)*ratio);
			_zoom=zoomNew;
			FillZoom();
			canvas.Invalidate();
		}
		#endregion Methods - Private
	}
}
