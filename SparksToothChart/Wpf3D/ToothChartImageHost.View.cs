// VIEW-DRAG (docs/specs/tooth-chart-view.md): the chart on the screen turned with the right mouse button, zoomed with the wheel and moved with it. While the hand moves, the quick picture (ToothQuickRenderer) is shown; the chart's own comes after it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace SparksToothChart.Wpf3D {
	public partial class ToothChartImageHost {
		///<summary>A quick picture that takes longer than this, in milliseconds, is followed by coarser ones until the hand rests.</summary>
		private const int MILLISECONDS_PICTURE_SLOW=45;
		///<summary>So long after the wheel's last notch the chart's own picture is asked for.</summary>
		private const int MILLISECONDS_WHEEL_RESTS=250;
		///<summary>How the chart is seen, the wrapper's; null where nobody can change it (every chart but the Chart module's and the big one): then every button chooses teeth, as ever.</summary>
		[Browsable(false)]
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		internal ToothChartView View;
		///<summary>The view has changed; true while the hand still moves it.</summary>
		internal Action<bool> ActionViewChanged;
		///<summary>The right button was pressed and let go without a move, at this point.</summary>
		internal Action<Point> ActionRightClick;
		///<summary>Back to the normal view was asked for by a double-click.</summary>
		internal Action ActionViewReset;
		///<summary>At the foot of the chart, how it is seen and what it does not show like that; empty for none. Only on the screen, never in a picture.</summary>
		private string _textOfView="";
		private string _textOfHidden="";
		private Rectangle[] _arrayTaken=new Rectangle[0];
		private bool _isViewPressed;
		private bool _isViewDragging;
		///<summary>The wheel is held and moves the zoomed chart.</summary>
		private bool _isViewMoved;
		///<summary>Runs while the wheel turns; null before its first notch.</summary>
		private Timer _timerWheel;
		private Cursor _cursorBeforeMove;
		private bool _isResetAfterMouseUp;
		private Point _pointViewPressed;
		private int _fineness=ToothQuickRenderer.FINENESS_USUAL;
		///<summary>What is seen at each point of _sceneSeen.</summary>
		private ToothQuickPicture _pictureSeen;
		private ToothScene _sceneSeen;

		///<summary>The view changes under the hand: turned, moved, or zoomed a moment ago.</summary>
		internal bool IsViewMoving {
			get {
				return _isViewDragging || _isViewMoved || _timerWheel?.Enabled==true;
			}
		}

		///<summary>IsViewMoving, for tests.</summary>
		[Browsable(false)]
		public bool IsViewMovingForTests {
			get {
				return IsViewMoving;
			}
		}

		///<summary>arrayTaken: where buttons stand over the chart.</summary>
		internal void SetTexts(string textOfView,string textOfHidden,Rectangle[] arrayTaken) {
			if(_textOfView==textOfView && _textOfHidden==textOfHidden && _arrayTaken.SequenceEqual(arrayTaken)) {
				return;
			}
			_arrayTaken=arrayTaken;
			_textOfView=textOfView;
			_textOfHidden=textOfHidden;
			Invalidate();
		}

		#region Mouse of the view
		///<summary>The press begins a turn or a click for the menu; also called by the wrapper for a press that the live view got.</summary>
		internal void StartViewPress(Point location) {
			_isViewPressed=true;
			_isViewDragging=false;
			_pointViewPressed=location;
		}

		///<summary>True when the press is not for the teeth.</summary>
		private bool View_MouseDown(MouseEventArgs e) {
			if(View==null) {
				return false;
			}
			if(e.Button==MouseButtons.Right) {
				if(!_toothChartMouse.IsMouseDown && !_isViewMoved) {
					StartViewPress(e.Location);
				}
				return true;
			}
			if(e.Button==MouseButtons.Middle && View.IsZoomed && !_toothChartMouse.IsMouseDown && !_isViewPressed) {
				_isViewMoved=true;
				_fineness=ToothQuickRenderer.FINENESS_USUAL;
				_cursorBeforeMove=Cursor;
				Cursor=Cursors.SizeAll;
				View.StartMove(e.Location);
				return true;
			}
			if(e.Button!=MouseButtons.Left || _isViewPressed || _isViewMoved) {
				return true;
			}
			View_LookAt(e.Location);
			_isResetAfterMouseUp=e.Clicks==2 && View.IsChanged && IsBackground(e.Location);
			return false;
		}

		private bool View_MouseMove(MouseEventArgs e) {
			if(View==null) {
				return false;
			}
			if(_isViewMoved) {
				View.MoveTo(e.Location,Size);
				ActionViewChanged?.Invoke(true);
				return true;
			}
			if(!_isViewPressed) {
				View_LookAt(e.Location);
				return false;
			}
			if(!_isViewDragging) {
				Size sizeDrag=SystemInformation.DragSize;//a hand that shakes while it clicks turns nothing
				if(Math.Abs(e.X-_pointViewPressed.X)<sizeDrag.Width && Math.Abs(e.Y-_pointViewPressed.Y)<sizeDrag.Height) {
					return true;
				}
				if(TcData==null || TcData.CursorTool!=CursorTool.Pointer) {
					return true;//what is drawn is drawn on the normal view
				}
				_isViewDragging=true;
				_fineness=ToothQuickRenderer.FINENESS_USUAL;
				View.StartDrag(_pointViewPressed,Size);
			}
			View.DragTo(e.Location,Size);
			ActionViewChanged?.Invoke(true);
			return true;
		}

		private bool View_MouseUp(MouseEventArgs e) {
			if(View==null) {
				return false;
			}
			if(e.Button==MouseButtons.Right && _isViewPressed) {
				bool isClick=!_isViewDragging;
				EndViewPress();
				if(isClick) {
					ActionRightClick?.Invoke(e.Location);
				}
				return true;
			}
			if(e.Button==MouseButtons.Middle && _isViewMoved) {
				EndViewMove();
				return true;
			}
			return e.Button!=MouseButtons.Left || !_toothChartMouse.IsMouseDown;
		}

		private void EndViewMove() {
			_isViewMoved=false;
			Cursor=_cursorBeforeMove;
			ActionViewChanged?.Invoke(false);
		}

		protected override void OnMouseWheel(MouseEventArgs e) {
			if(View==null) {
				base.OnMouseWheel(e);
				return;
			}
			if(e is HandledMouseEventArgs handledMouseEventArgs) {
				handledMouseEventArgs.Handled=true;//nothing under the chart scrolls meanwhile
			}
			ZoomView(e.Location,e.Delta);
		}

		///<summary>delta: the wheel's, 120 for a notch; also called by the wrapper for a wheel that turned over the live view.</summary>
		internal void ZoomView(Point location,int delta) {
			if(TcData==null || TcData.CursorTool!=CursorTool.Pointer || _isViewPressed || _isViewMoved || _toothChartMouse.IsMouseDown
				|| !View.ZoomAt(location,Size,(float)delta/SystemInformation.MouseWheelScrollDelta))
			{
				return;
			}
			if(_timerWheel==null) {
				_timerWheel=new Timer { Interval=MILLISECONDS_WHEEL_RESTS };
				_timerWheel.Tick+=(sender,e) => {
					_timerWheel.Stop();
					ActionViewChanged?.Invoke(false);
				};
			}
			if(!_timerWheel.Enabled) {
				_fineness=ToothQuickRenderer.FINENESS_USUAL;
			}
			_timerWheel.Stop();
			_timerWheel.Start();
			ActionViewChanged?.Invoke(true);
		}

		private void EndViewPress() {
			bool isDragged=_isViewDragging;
			_isViewPressed=false;
			_isViewDragging=false;
			if(isDragged) {
				View.EndDrag();
				ActionViewChanged?.Invoke(false);
			}
		}

		///<summary>The mouse was taken away in the middle of a turn (another window came up): the view stays where it is.</summary>
		protected override void OnMouseCaptureChanged(EventArgs e) {
			base.OnMouseCaptureChanged(e);
			if(_isViewPressed && !Capture) {
				EndViewPress();
			}
			if(_isViewMoved && !Capture) {
				EndViewMove();
			}
		}

		///<summary>Both clicks of the double-click have done what a click does, so the teeth are chosen as before it.</summary>
		private void View_AfterMouseUp() {
			if(_isResetAfterMouseUp) {
				_isResetAfterMouseUp=false;
				ActionViewReset?.Invoke();
			}
		}
		#endregion Mouse of the view

		#region What is seen
		///<summary>The chart's data, and with it the shared mouse class, measure by the chart at its usual size.</summary>
		private Point GetPointOfData(Point location) {
			return View==null ? location : View.GetPointUnzoomed(location,Size);
		}

		///<summary>Tells the shared mouse class which tooth is seen at the point, when the chart is not seen as usual.</summary>
		private void View_LookAt(Point location) {
			if(!View.IsChanged || _sceneShown==null) {
				_toothChartMouse.FuncGetToothSeen=null;
				return;
			}
			_toothChartMouse.FuncGetToothSeen=() => GetPictureSeen().GetToothAt(location);
		}

		private bool IsBackground(Point location) {
			return _sceneShown!=null && GetPictureSeen().IsBackgroundAt(location);
		}

		///<summary>Made when the mouse first asks about the scene that is shown.</summary>
		private ToothQuickPicture GetPictureSeen() {
			if(_pictureSeen==null || (_sceneSeen!=_sceneShown && !_sceneShown.IsSame3DLayer(_sceneSeen))) {//a tooth that was chosen changes only its number
				_pictureSeen=ToothQuickRenderer.Render(_sceneShown);
			}
			_sceneSeen=_sceneShown;
			return _pictureSeen;
		}

		///<summary>Shows the scene at once, drawn quickly. Whatever the renderer still makes of an older one is dropped.</summary>
		internal void ShowQuickly(ToothScene scene,ToothScene scenePending) {
			if(IsDisposed || scene==null || scene.Size.Width<1 || scene.Size.Height<1) {
				return;
			}
			_generationRender++;
			_isRenderInFlight=false;
			_sceneWaiting=null;
			_scenePendingWaiting=null;
			_sceneRequested=scene;
			_scenePendingRequested=scenePending;
			Stopwatch stopwatch=Stopwatch.StartNew();
			ToothQuickPicture picture=ToothQuickRenderer.Render(scene,_fineness);
			if(scenePending!=null) {
				picture=picture.MixWith(ToothQuickRenderer.Render(scenePending,_fineness));
			}
			Bitmap bitmapNew=picture.ToBitmap();
			if(stopwatch.ElapsedMilliseconds>MILLISECONDS_PICTURE_SLOW) {
				_fineness=1;
			}
			Bitmap bitmapOld=_bitmapShown;
			_bitmapShown=bitmapNew;
			_sceneShown=scene;
			bitmapOld?.Dispose();
			Invalidate();
			Update();//the next move of the mouse would be read before the picture is painted
		}

		///<summary>At the chart's foot, or at its head between the buttons: where no watch and no text of a tooth stands.</summary>
		private void View_PaintText(Graphics g) {
			if(View==null || TcData==null || _sceneShown==null || (_textOfView=="" && _textOfHidden=="")) {
				return;
			}
			List<Rectangle> listTaken=new List<Rectangle>(_arrayTaken);
			foreach(string text in new[] { _textOfView,_textOfHidden }) {
				if(text=="") {
					continue;
				}
				const TextFormatFlags flags=TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine;
				Size size=new Size(TextRenderer.MeasureText(g,text,Font,Size,flags).Width,Font.Height);
				int gap=Font.Height/3;
				int yFoot=Height-size.Height-gap/2;
				int xRight=Width-size.Width-Font.Height-gap;//the Chart module's grip for the chart's size is in the corner
				int xMiddle=(Width-size.Width)/2;
				List<Rectangle> listPlaces=new List<Rectangle>();
				foreach(Point point in new[] { new Point(gap,yFoot),new Point(xRight,yFoot),new Point(gap,gap/2),new Point(xRight,gap/2),new Point(xMiddle,yFoot),new Point(xMiddle,gap/2) }) {
					listPlaces.Add(new Rectangle(point,size));
				}
				if(text==_textOfHidden) {
					listPlaces.Reverse(0,2);
				}
				Rectangle rectangle=ToothChartViewPlaces.GetFree(_sceneShown,listPlaces,listTaken);
				listTaken.Add(rectangle);
				bool isOverTeeth=View.IsZoomed || rectangle.X==xMiddle;
				TextRenderer.DrawText(g,text,Font,rectangle.Location,TcData.ColorText,isOverTeeth ? Color.FromArgb(255,TcData.ColorBackground) : Color.Empty,flags);
			}
		}
		#endregion What is seen
	}
}
