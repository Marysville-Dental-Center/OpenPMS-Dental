// FB-3b (docs/specs/fb3-revisions.md, section 3): the tooth chart resized from a grip at its lower right corner, and treatment entry as wide as
// Progress Notes under it. The Chart's layout (the sheet) places the parts as today; then the tooth chart takes the user's ratio of its layout
// size and its neighbours move (ToothChartResize, tested without a window). The ratio is kept per user in ToothChartSize.txt beside the module
// window layouts (FB-2c 5.8). While a second module is shown beside Chart (FB-2c 5.11) the tooth chart is its layout size and the grip hidden.
// FB-4f (docs/specs/fb4-revisions.md, section 9; staff report, 2026-12-19: the drag lags): while the grip is dragged a frame shows the new size,
// and the module is laid out once, when the drag ends.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class ControlChart {
		#region Fields - tooth chart size
		///<summary>The grip at the tooth chart's lower right corner; made once, a child of the module.</summary>
		private Panel _panelToothChartGrip;
		private ToolTip _toolTipToothChartGrip;
		///<summary>The tooth chart's bounds as the layout placed it, before the user's size; empty when the layout has no tooth chart in the module.</summary>
		private Rectangle _rectangleToothChartLayout;
		///<summary>The other parts of the module as the layout placed them, with what ToothChartResize needs of each.</summary>
		private readonly List<(Control control,ToothChartPart part)> _listToothChartParts=new List<(Control control,ToothChartPart part)>();
		///<summary>The layout's controls by sheet field name, kept for laying out again while the grip is dragged.</summary>
		private Dictionary<string,Control> _dictLayoutControls;
		///<summary>The user's ratio of the layout size (1: today's size), read for _userNumToothChart.</summary>
		private double _ratioToothChart=1;
		private long _userNumToothChart;
		///<summary>True while a second module is shown beside Chart: the tooth chart is its layout size and the grip is hidden.</summary>
		private bool _isToothChartHeld;
		private bool _isToothChartDragging;
		///<summary>FB-4f: the frame that shows the tooth chart's new size while the grip is dragged, its four edges (top, bottom, left, right); made
		///at the first drag, children of the module.</summary>
		private Panel[] _arrayPanelsToothChartOutline;
		///<summary>FB-4f: the ratio the frame shows while the grip is dragged, laid out when the drag ends.</summary>
		private double _ratioToothChartDragged;
		///<summary>FB-4f: true once the drag has moved the frame; a click without a move changes nothing.</summary>
		private bool _isToothChartDragMoved;
		#endregion Fields - tooth chart size

		///<summary>Called by the main window when a second module is shown beside Chart or no longer is (FB-2c 5.11).</summary>
		public void ToothChart_SetHeld(bool isHeld) {
			if(_isToothChartHeld==isHeld) {
				return;
			}
			_isToothChartHeld=isHeld;
			if(Visible && IsHandleCreated && _dictLayoutControls!=null) {
				LayoutControls();
			}
		}

		///<summary>After the sheet layout placed the controls: keeps the tooth chart's place and its neighbours', so the user's size is laid out
		///from them (now and while the grip is dragged).</summary>
		private void ToothChart_CaptureLayout(Dictionary<string,Control> dictionaryStringControl) {
			_dictLayoutControls=dictionaryStringControl;
			_listToothChartParts.Clear();
			_rectangleToothChartLayout=Rectangle.Empty;
			if(!dictionaryStringControl.TryGetValue("toothChart",out Control controlChart) || controlChart!=toothChartWrapper
				|| toothChartWrapper.Parent!=this || !ToothChart_IsShown(toothChartWrapper))
			{
				return;
			}
			_rectangleToothChartLayout=toothChartWrapper.Bounds;
			int heightMinimum=LayoutManager.Scale(ToothChartResize.HEIGHT_BOTTOM_PART_MINIMUM_96);
			foreach(Control control in dictionaryStringControl.Values) {
				//A docked control (the image tabs along the foot) is placed by its docking, never moved by the chart.
				if(control==null || control==toothChartWrapper || control.Parent!=this || control.Dock!=DockStyle.None || !ToothChart_IsShown(control)) {
					continue;
				}
				ToothChartPart part=new ToothChartPart {
					Bounds=control.Bounds,
					//The sheet layout fills a part down to the module's foot by its size (Patient Info: anchored Top only, its bottom the module's):
					//such a part keeps its bottom too, as one fixed to the bottom.
					IsAnchoredBottom=(control.Anchor & AnchorStyles.Bottom)==AnchorStyles.Bottom || control.Bottom>=ClientSize.Height-LayoutManager.Scale(4),
					IsAnchoredTop=(control.Anchor & AnchorStyles.Top)==AnchorStyles.Top,
					HeightMinimum=Math.Max(heightMinimum,control.MinimumSize.Height),
				};
				if(control==tabControlProc || control==panelGridProg) {
					part.WidthMinimum=ToothChart_GetColumnWidthMinimum();//FB-4b: narrower as the chart grows, down to what they need
				}
				if(ToothChartResize.GetPlace(_rectangleToothChartLayout,part)!=EnumToothChartPartPlace.Other) {
					_listToothChartParts.Add((control,part));
				}
			}
			ToothChartResize.SetLowestBelowGivesHeight(_rectangleToothChartLayout,_listToothChartParts.ConvertAll(x => x.part));
		}

		///<summary>Whether the layout shows the control. Control.Visible is false for every control while the module itself is hidden (laid out
		///before it is shown, or drawn off screen), so then the sheet layout's own record answers.</summary>
		private bool ToothChart_IsShown(Control control) {
			if(Visible) {
				return control.Visible;
			}
			return _sheetLayoutController.IsShownByLayout(control);
		}

		///<summary>The tooth chart at the user's ratio (or its layout size while held), within the room the module has, and its neighbours moved;
		///then the grip at its corner.</summary>
		private void ToothChart_ApplySize() {
			if(_rectangleToothChartLayout.IsEmpty) {
				_panelToothChartGrip?.Hide();
				return;
			}
			ToothChart_ReadRatioIfNewUser();
			double ratio=1;
			if(!_isToothChartHeld) {
				List<ToothChartPart> listParts=_listToothChartParts.ConvertAll(x => x.part);
				ratio=ToothChartResize.Clamp(_ratioToothChart,ToothChartResize.GetRatioMaximum(_rectangleToothChartLayout,listParts,ClientSize));
			}
			Size sizeChart=ToothChartResize.GetChartSize(_rectangleToothChartLayout.Size,ratio);
			LayoutManager.Move(toothChartWrapper,new Rectangle(_rectangleToothChartLayout.Location,sizeChart));
			foreach((Control control,ToothChartPart part) in _listToothChartParts) {
				Rectangle rectangle=ToothChartResize.GetPartBounds(_rectangleToothChartLayout,part,sizeChart,ClientSize.Width);
				if(control.MinimumSize.Width>rectangle.Width) {
					//FB-4b: the sheet layout's least size is the layout's own size (SheetUtil); the growing chart narrows the part below it
					control.MinimumSize=new Size(rectangle.Width,control.MinimumSize.Height);
				}
				if(control.Bounds!=rectangle) {
					LayoutManager.Move(control,rectangle);
				}
			}
			//FB-4b: Progress Notes narrower than its columns scrolls sideways; at its own width or wider it fills with its last column, as before
			if(gridProg.Parent==panelGridProg) {
				bool isHScroll=gridProg.Width<gridProg.GetIdealWidth();
				if(gridProg.HScrollVisible!=isHScroll) {
					gridProg.HScrollVisible=isHScroll;
				}
			}
			//FB-4b: treatment entry narrower with Progress Notes: the room right of the procedure buttons given up
			if(tabControlProc.Parent==this) {
				ToothChart_SetButtonsWidth(Math.Max(0,tabControlProc.Width-LayoutManager.Scale(WIDTH_TREATMENT_ENTRY_96)));
			}
			//The date slider is anchored left only in its panel: its length follows the panel as wide as the chart (the designer's 5 px at its right),
			//never shorter than its designer length.
			if(trackToothProcDates.Parent==panelToothTrackBar) {
				int widthTrack=Math.Max(LayoutManager.Scale(329),panelToothTrackBar.ClientSize.Width-trackToothProcDates.Left-LayoutManager.Scale(5));
				if(trackToothProcDates.Width!=widthTrack) {
					LayoutManager.MoveWidth(trackToothProcDates,widthTrack);
				}
			}
			ToothChart_PlaceGrip();
		}

		private void ToothChart_PlaceGrip() {
			if(_isToothChartHeld || _rectangleToothChartLayout.IsEmpty) {
				_panelToothChartGrip?.Hide();
				return;
			}
			ToothChart_CreateGrip();
			int size=LayoutManager.Scale(12);
			//FB-4d: through the layout manager, which lays out only the controls it knows (a plain Bounds or Controls.Add made every later layout of
			//the module area throw once Chart had been shown, so a module on the right side stayed blank behind the one on the left).
			LayoutManager.Move(_panelToothChartGrip,new Rectangle(toothChartWrapper.Right-size,toothChartWrapper.Bottom-size,size,size));
			_panelToothChartGrip.Visible=true;
			_panelToothChartGrip.BringToFront();
		}

		private void ToothChart_CreateGrip() {
			if(_panelToothChartGrip!=null) {
				return;
			}
			_panelToothChartGrip=new Panel();
			_panelToothChartGrip.Name="panelToothChartGrip";
			_panelToothChartGrip.BackColor=UiTheme.Surface;
			_panelToothChartGrip.Cursor=Cursors.SizeNWSE;
			_panelToothChartGrip.Paint+=panelToothChartGrip_Paint;
			_panelToothChartGrip.MouseDown+=panelToothChartGrip_MouseDown;
			_panelToothChartGrip.MouseMove+=panelToothChartGrip_MouseMove;
			_panelToothChartGrip.MouseUp+=panelToothChartGrip_MouseUp;
			_panelToothChartGrip.MouseCaptureChanged+=panelToothChartGrip_MouseCaptureChanged;
			_panelToothChartGrip.DoubleClick+=panelToothChartGrip_DoubleClick;
			_toolTipToothChartGrip=new ToolTip();
			_toolTipToothChartGrip.SetToolTip(_panelToothChartGrip,Lan.g(this,"Drag to resize the tooth chart. Double-click for its usual size."));
			LayoutManager.Add(_panelToothChartGrip,this);
		}

		///<summary>Six dots on the diagonal, as a window's size grip.</summary>
		private void panelToothChartGrip_Paint(object sender,PaintEventArgs e) {
			int size=_panelToothChartGrip.ClientSize.Width;
			int dot=Math.Max(2,size/6);
			int step=dot+Math.Max(1,dot/2);
			using SolidBrush solidBrush=new SolidBrush(UiTheme.StrokeStrong);
			for(int row=0;row<3;row++) {
				for(int col=0;col<3-row;col++) {
					int x=size-step*(col+1);
					int y=size-step*(row+1);
					e.Graphics.FillRectangle(solidBrush,x+(step-dot)/2,y+(step-dot)/2,dot,dot);
				}
			}
		}

		private void panelToothChartGrip_MouseDown(object sender,MouseEventArgs e) {
			if(e.Button!=MouseButtons.Left || e.Clicks>1) {
				return;
			}
			//The module may have been resized since its last layout (its anchors moved the parts): lay out again so the drag starts from the
			//places the layout gives now.
			LayoutControls();
			if(_rectangleToothChartLayout.IsEmpty || _isToothChartHeld) {
				return;
			}
			List<ToothChartPart> listParts=_listToothChartParts.ConvertAll(x => x.part);
			_ratioToothChartDragged=ToothChartResize.Clamp(_ratioToothChart,ToothChartResize.GetRatioMaximum(_rectangleToothChartLayout,listParts,ClientSize));
			_isToothChartDragMoved=false;
			_isToothChartDragging=true;
		}

		private void panelToothChartGrip_MouseMove(object sender,MouseEventArgs e) {
			if(!_isToothChartDragging || e.Button!=MouseButtons.Left) {
				return;
			}
			Point pointCorner=PointToClient(_panelToothChartGrip.PointToScreen(e.Location));
			List<ToothChartPart> listParts=_listToothChartParts.ConvertAll(x => x.part);
			double ratioMaximum=ToothChartResize.GetRatioMaximum(_rectangleToothChartLayout,listParts,ClientSize);
			double ratio=ToothChartResize.Clamp(ToothChartResize.GetRatioForCorner(_rectangleToothChartLayout,pointCorner),ratioMaximum);
			if(Math.Abs(ratio-_ratioToothChartDragged)<0.002) {
				return;
			}
			//FB-4f: only the frame moves; laying out the module at each step of the mouse lagged behind the pointer
			_ratioToothChartDragged=ratio;
			_isToothChartDragMoved=true;
			ToothChart_ShowOutline(ratio);
		}

		private void panelToothChartGrip_MouseUp(object sender,MouseEventArgs e) {
			ToothChart_EndDrag();
		}

		///<summary>FB-4f: the grip lost the mouse before it was let go (another window took it): the drag ends as if let go there.</summary>
		private void panelToothChartGrip_MouseCaptureChanged(object sender,EventArgs e) {
			ToothChart_EndDrag();
		}

		///<summary>FB-4f: the frame hidden and, when it moved, the module laid out once at its size, which is kept for the user.</summary>
		private void ToothChart_EndDrag() {
			if(!_isToothChartDragging) {
				return;
			}
			_isToothChartDragging=false;
			ToothChart_HideOutline();
			if(!_isToothChartDragMoved) {
				ToothChart_PlaceGrip();
				return;
			}
			_ratioToothChart=_ratioToothChartDragged;
			LayoutAfterSheet(LayoutSheet_GetMode(),_dictLayoutControls);
			ToothChart_WriteRatio();
		}

		private void ToothChart_HideOutline() {
			if(_arrayPanelsToothChartOutline==null) {
				return;
			}
			for(int i=0;i<_arrayPanelsToothChartOutline.Length;i++) {
				_arrayPanelsToothChartOutline[i].Hide();
			}
		}

		///<summary>FB-4f: the frame at the tooth chart's size for the ratio, over the module, and the grip at its corner.</summary>
		private void ToothChart_ShowOutline(double ratio) {
			Rectangle rectangle=new Rectangle(_rectangleToothChartLayout.Location,ToothChartResize.GetChartSize(_rectangleToothChartLayout.Size,ratio));
			if(_arrayPanelsToothChartOutline==null) {
				_arrayPanelsToothChartOutline=new Panel[4];
				for(int i=0;i<4;i++) {
					Panel panel=new Panel();
					panel.Name="panelToothChartOutline"+i;
					panel.BackColor=UiTheme.Accent;
					panel.Visible=false;
					_arrayPanelsToothChartOutline[i]=panel;
					LayoutManager.Add(panel,this);
				}
			}
			int thickness=Math.Max(2,LayoutManager.Scale(2));
			Rectangle[] arrayEdges=new Rectangle[] {
				new Rectangle(rectangle.Left,rectangle.Top,rectangle.Width,thickness),
				new Rectangle(rectangle.Left,rectangle.Bottom-thickness,rectangle.Width,thickness),
				new Rectangle(rectangle.Left,rectangle.Top,thickness,rectangle.Height),
				new Rectangle(rectangle.Right-thickness,rectangle.Top,thickness,rectangle.Height),
			};
			for(int i=0;i<4;i++) {
				LayoutManager.Move(_arrayPanelsToothChartOutline[i],arrayEdges[i]);
				_arrayPanelsToothChartOutline[i].Visible=true;
				_arrayPanelsToothChartOutline[i].BringToFront();
			}
			int size=LayoutManager.Scale(12);
			LayoutManager.Move(_panelToothChartGrip,new Rectangle(rectangle.Right-size,rectangle.Bottom-size,size,size));
			_panelToothChartGrip.BringToFront();
		}

		private void panelToothChartGrip_DoubleClick(object sender,EventArgs e) {
			_isToothChartDragging=false;
			ToothChart_HideOutline();
			_ratioToothChart=1;
			LayoutAfterSheet(LayoutSheet_GetMode(),_dictLayoutControls);
			ToothChart_WriteRatio();
		}

		///<summary>The treatment entry's own width at 100% (the sheet's ChartModuleTabs), with the procedure buttons at their designer width.</summary>
		private const int WIDTH_TREATMENT_ENTRY_96=524;

		///<summary>FB-4b: the least width of treatment entry and Progress Notes right of the tooth chart: treatment entry's own width, wider when
		///the quick buttons' widest row needs more than the designer's room for them; never under 480 at 100%. FB-4e (staff report, 2026-12-19:
		///Progress Notes got smaller, with a sideways scroll bar): never narrower than Progress Notes' columns, so the chart stops growing there.
		///</summary>
		private int ToothChart_GetColumnWidthMinimum() {
			int widthButtons=LayoutManager.Scale(168);
			widthButtons=Math.Max(widthButtons,panelQuickButtons.GetContentWidth()+LayoutManager.Scale(6));//whichever list shows, never narrower than the quick buttons
			int width=LayoutManager.Scale(WIDTH_TREATMENT_ENTRY_96-168)+widthButtons;
			int widthColumns=gridProg.Parent==panelGridProg ? gridProg.GetIdealWidth()+(panelGridProg.Width-gridProg.Width) : 0;
			return Math.Max(Math.Max(LayoutManager.Scale(480),width),widthColumns);
		}

		///<summary>Treatment entry as wide as Progress Notes under it, when it is right above it at the same left edge (the standard layout); the Or
		///Single Click panel takes the added width. Holds at today's size too (section 3).</summary>
		private void LayoutTreatmentEntryWidth() {
			if(tabControlProc.Parent!=this || panelGridProg.Parent!=this || !ToothChart_IsShown(tabControlProc) || !ToothChart_IsShown(panelGridProg)) {
				return;
			}
			if(Math.Abs(tabControlProc.Left-panelGridProg.Left)>LayoutManager.Scale(2) || tabControlProc.Top>=panelGridProg.Top) {
				return;
			}
			int widthLayout=LayoutManager.Scale(WIDTH_TREATMENT_ENTRY_96);//the treatment entry's own width (the sheet's ChartModuleTabs)
			if(panelGridProg.Width<=widthLayout || tabControlProc.Width==panelGridProg.Width) {
				ToothChart_SetButtonsWidth(Math.Max(0,tabControlProc.Width-widthLayout));
				return;
			}
			LayoutManager.MoveWidth(tabControlProc,panelGridProg.Width);
			ToothChart_SetButtonsWidth(tabControlProc.Width-widthLayout);
		}

		///<summary>The Or Single Click label, the procedure buttons and the quick buttons at their designer width plus the added width.</summary>
		private void ToothChart_SetButtonsWidth(int widthAdded) {
			int width=LayoutManager.Scale(168)+widthAdded;
			if(listViewButtons.Width==width) {
				return;
			}
			LayoutManager.MoveWidth(label13,width);
			LayoutManager.MoveWidth(listViewButtons,width);
			LayoutManager.MoveWidth(panelQuickButtons,width);
			columnHeader1.Width=Math.Max(LayoutManager.Scale(_columnHeaderDefaultSize),listViewButtons.Width-LayoutManager.Scale(10));
		}

		#region The file
		private static string ToothChart_GetFilePath() {
			string folderAppData=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
			if(string.IsNullOrEmpty(folderAppData)) {
				folderAppData=Path.GetTempPath();
			}
			return Path.Combine(folderAppData,ProgramNames.LocalAppDataFolderName,ToothChartResize.FILE_NAME);
		}

		private void ToothChart_ReadRatioIfNewUser() {
			long userNum=Security.CurUser?.UserNum??0;
			if(userNum==_userNumToothChart) {
				return;
			}
			_userNumToothChart=userNum;
			_ratioToothChart=userNum==0 ? 1 : ToothChartResize.Get(ToothChart_ReadFile(),userNum);
		}

		private static Dictionary<long,double> ToothChart_ReadFile() {
			string path=ToothChart_GetFilePath();
			try {
				if(!File.Exists(path) || new FileInfo(path).Length>1_000_000) {
					return new Dictionary<long,double>();
				}
				List<string> listProblems=new List<string>();
				Dictionary<long,double> dictRatios=ToothChartResize.Parse(File.ReadAllText(path),listProblems);
				foreach(string problem in listProblems) {
					Logger.WriteLine("FB-3b: "+ToothChartResize.FILE_NAME+": "+problem+", skipped","ModuleWindows");
				}
				return dictRatios;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				Logger.WriteLine("FB-3b: "+ToothChartResize.FILE_NAME+" was not read: "+ex.GetType().Name,"ModuleWindows");
				return new Dictionary<long,double>();
			}
		}

		///<summary>Keeps the user's ratio, as far as the module allowed it when the grip was let go.</summary>
		private void ToothChart_WriteRatio() {
			if(_userNumToothChart==0) {
				return;
			}
			List<ToothChartPart> listParts=_listToothChartParts.ConvertAll(x => x.part);
			double ratio=ToothChartResize.Clamp(_ratioToothChart,ToothChartResize.GetRatioMaximum(_rectangleToothChartLayout,listParts,ClientSize));
			_ratioToothChart=ratio;
			string path=ToothChart_GetFilePath();
			try {
				Dictionary<long,double> dictRatios=ToothChartResize.Put(ToothChart_ReadFile(),_userNumToothChart,ratio);
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				File.WriteAllText(path,ToothChartResize.Format(dictRatios));
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				Logger.WriteLine("FB-3b: "+ToothChartResize.FILE_NAME+" was not written: "+ex.GetType().Name,"ModuleWindows");
			}
		}
		#endregion The file
	}
}
