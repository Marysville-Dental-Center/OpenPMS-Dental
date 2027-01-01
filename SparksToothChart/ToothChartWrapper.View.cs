// VIEW-DRAG (docs/specs/tooth-chart-view.md): the chart on the screen can be tilted and turned with the right mouse button, and zoomed with the wheel. Only what is shown changes, and only on the screen: GetBitmap, the pictures made in the
// background, prints, sheets and the 2D chart never ask this file anything. Nothing is saved.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;
using SparksToothChart.Wpf3D;

namespace SparksToothChart {
	public partial class ToothChartWrapper {
		private readonly ToothChartView _view=new ToothChartView();
		private bool _isViewChangeable;
		private string _textOfView="";
		private string _textOfHidden="";
		private Rectangle[] _arrayTaken=new Rectangle[0];

		///<summary>The view has changed, by the mouse or by ResetView; also while the mouse still turns it.</summary>
		[Category("Action"),Description("Occurs when the chart on the screen is turned, or is back in its normal view.")]
		public event EventHandler ViewChanged=null;
		///<summary>The right button was clicked on a chart whose view can be changed; the point is the wrapper's.</summary>
		[Category("Action"),Description("Occurs when the right button is clicked without a drag.")]
		public event MouseEventHandler RightClicked=null;

		///<summary>True for a chart that a person looks at and can turn: the Chart module's and the big one. Its right button then turns the teeth and chooses none. False for every other.</summary>
		[DefaultValue(false)]
		public bool IsViewChangeable {
			get {
				return _isViewChangeable;
			}
			set {
				_isViewChangeable=value;
				View_Attach();
				if(!value) {
					ResetView();
				}
			}
		}

		///<summary>False in the simple 2D chart, which has pictures of the teeth and no models.</summary>
		[Browsable(false)]
		public bool IsViewAvailable {
			get {
				return _isViewChangeable && _engine==ToothChartEngine.Wpf3D;
			}
		}

		///<summary>How the chart is seen. To be changed through the wrapper only.</summary>
		[Browsable(false)]
		public ToothChartView View {
			get {
				return _view;
			}
		}

		///<summary>Whether something was drawn or written on the picture by hand, which a turned chart does not show.</summary>
		[Browsable(false)]
		public bool HasDrawings {
			get {
				return tcData.DrawingSegmentList.Count>0 || tcData.ListFreeTexts.Count>0;
			}
		}

		///<summary>What stands on the chart on the screen in the program's words: how the teeth are seen, and what is hidden meanwhile. Empty for none. arrayTaken: where buttons stand over the chart.</summary>
		public void SetTextsOfView(string textOfView,string textOfHidden,params Rectangle[] arrayTaken) {
			_arrayTaken=arrayTaken;
			_textOfView=textOfView??"";
			_textOfHidden=textOfHidden??"";
			toothChartImageHost?.SetTexts(_textOfView,_textOfHidden,_arrayTaken);
		}

		///<summary>The normal view again, at once.</summary>
		public void ResetView() {
			if(!_view.IsChanged) {
				return;
			}
			_view.Reset();
			View_Changed(false);
		}

		///<summary>The front rows from the tongue side, or from the front again; what was tilted and turned stays so.</summary>
		public void SetTongueSide(bool isTongueSide) {
			if(_view.IsTongueSide==isTongueSide || !IsViewAvailable || tcData.CursorTool!=CursorTool.Pointer) {//what is drawn is drawn on the normal view
				return;
			}
			_view.IsTongueSide=isTongueSide;
			View_Changed(false);
		}

		///<summary>The chart starts again, perhaps as the simple 2D one: the normal view, and whoever shows the view's buttons looks again whether there is one.</summary>
		private void View_ResetWithEngine() {
			_view.Reset();
			ViewChanged?.Invoke(this,EventArgs.Empty);
		}

		///<summary>For a new image host, and when IsViewChangeable changes.</summary>
		private void View_Attach() {
			if(toothChartImageHost==null) {
				return;
			}
			toothChartImageHost.View=_isViewChangeable ? _view : null;
			toothChartImageHost.ActionViewChanged=View_Changed;
			toothChartImageHost.ActionViewReset=ResetView;
			toothChartImageHost.ActionRightClick=View_RightClicked;
			if(toothChartWpfView!=null) {
				View_AttachLiveView(toothChartWpfView);
			}
			toothChartImageHost.SetTexts(_textOfView,_textOfHidden,_arrayTaken);
		}

		///<summary>isMoving: the hand still turns the chart. Then the quick picture is all there is time for; after it the chart draws itself as it always does.</summary>
		private void View_Changed(bool isMoving) {
			ViewChanged?.Invoke(this,EventArgs.Empty);//first, so that the line at the foot is that of the picture
			if(_engine!=ToothChartEngine.Wpf3D || toothChartImageHost==null || !IsShownForWpf()) {
				return;
			}
			if(toothChartWpfView!=null && _view.IsChanged) {
				View_LeaveLiveView();
			}
			if(toothChartWpfView==null) {
				View_ShowQuickly();
			}
			if(!isMoving) {
				_isWpfScreenStale=true;
				PostWpfRebuildIfShown();
			}
		}

		private void View_AttachLiveView(ToothChartWpfView toothChartWpfViewTo) {
			toothChartWpfViewTo.ActionViewPressed=_isViewChangeable ? View_StartFromLiveView : (Action<Point>)null;
			toothChartWpfViewTo.ActionViewWheel=_isViewChangeable ? View_WheelFromLiveView : (Action<Point,int>)null;
		}

		///<summary>The wheel turned over the live view: as a press there.</summary>
		private void View_WheelFromLiveView(Point location,int delta) {
			if(delta<=0 || tcData.CursorTool!=CursorTool.Pointer) {
				return;//the live view is there only in the normal view, which gets no smaller
			}
			try {
				BeginInvoke(new Action(() => {
					if(IsDisposed || toothChartImageHost==null) {
						return;
					}
					if(toothChartWpfView!=null) {
						View_LeaveLiveView();
					}
					toothChartImageHost.ZoomView(location,delta);
				}));
			}
			catch(InvalidOperationException ex) {
				ex.DoNothing();//the handle went away with the wheel
			}
		}

		private void View_RightClicked(Point point) {
			if(IsWpfLiveViewWanted()) {
				PostWpfRebuildIfShown();//a press on the live view that turned nothing: it comes back
			}
			RightClicked?.Invoke(this,new MouseEventArgs(MouseButtons.Right,1,point.X,point.Y,0));
		}

		private void View_ShowQuickly() {
			toothChartImageHost.ShowQuickly(BuildViewScene(tcData),BuildPendingScene());
		}

		///<summary>For the screen only.</summary>
		private ToothScene BuildViewScene(ToothChartData toothChartData) {
			return ToothSceneBuilder.Build(toothChartData,_view);
		}

		///<summary>The quick live view draws in WPF and has no time for a drag either: as for what waits (SetPending), the image host takes its place, and the live view comes back with the normal view.</summary>
		private void View_LeaveLiveView() {
			DisposeWpfLiveView();
			toothChartImageHost.ClearImage();
			toothChartImageHost.Visible=true;
		}

		///<summary>The right button went down on the live view. The image host takes over once WPF has done with the press, and with it the mouse until the button is let go.</summary>
		private void View_StartFromLiveView(Point location) {
			if(!_isViewChangeable) {
				return;
			}
			try {
				BeginInvoke(new Action(() => {
					if(IsDisposed || toothChartWpfView==null || (MouseButtons & MouseButtons.Right)==0) {
						if(!IsDisposed) {//a click that was over sooner
							View_RightClicked(location);
						}
						return;
					}
					View_LeaveLiveView();
					View_ShowQuickly();
					toothChartImageHost.StartViewPress(location);
					toothChartImageHost.Capture=true;
				}));
			}
			catch(InvalidOperationException ex) {
				ex.DoNothing();//the handle went away with the press
			}
		}
	}
}
