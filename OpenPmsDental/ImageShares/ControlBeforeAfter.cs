// The slider between a before and an after (docs/specs/share-images.md, section 5). It draws two pictures by where the frame lies on each, so it can show a change before the server has drawn it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental.ImageShares {
	public sealed class FrameDraggedEventArgs:EventArgs {
		///<summary>Since the last event, in parts of the frame's width.</summary>
		public double U { get; set; }
		public double V { get; set; }
	}

	///<summary>A corner of the frame was dragged and let go: the new frame, seen from the one before.</summary>
	public sealed class FrameCutEventArgs:EventArgs {
		///<summary>Its middle, in parts of the width before.</summary>
		public double U { get; set; }
		public double V { get; set; }
		///<summary>How much wider it is than before.</summary>
		public double Factor { get; set; }
		public double AspectRatio { get; set; }
	}

	public sealed class PointMarkedEventArgs:EventArgs {
		public BeforeAfterSide Side { get; set; }
		///<summary>In parts of the whole picture's width and height.</summary>
		public double X { get; set; }
		public double Y { get; set; }
	}

	public sealed class ControlBeforeAfter:Control {
		///<summary>An arrow key moves a picture by this much of the frame's width.</summary>
		private const double STEP=0.0025;
		private double _position=50;
		private double _aspectRatio=4/3d;
		private BeforeAfterView _view;
		private MovingPart? _movingPart;
		///<summary>The corner that is dragged, or -1, and the frame as it will be.</summary>
		private int _cornerHeld=-1;
		private RectangleF? _cut;
		///<summary>While a picture is dragged: where the pointer was at the last event.</summary>
		private Point _pointDrag;
		private bool _isMouseDown;
		///<summary>While a picture can be moved: the line was taken hold of instead.</summary>
		private bool _isLineHeld;

		public BeforeAfterPicture Before { get; }=new BeforeAfterPicture();
		public BeforeAfterPicture After { get; }=new BeforeAfterPicture();
		public event EventHandler? PositionChanged;
		///<summary>Only while Moving is set.</summary>
		public event EventHandler<FrameDraggedEventArgs>? FrameDragged;
		///<summary>Only while Moving is Both.</summary>
		public event EventHandler<FrameCutEventArgs>? FrameCut;
		///<summary>The button was let go: what was dragged is one step.</summary>
		public event EventHandler? DragEnded;
		///<summary>A corner may be dragged to any shape.</summary>
		public bool IsShapeFree { get; set; }
		///<summary>The wheel over a picture that can be moved: 1 larger, -1 smaller, for each notch.</summary>
		public event EventHandler<int>? ZoomTurned;
		///<summary>Only in the view Points.</summary>
		public event EventHandler<PointMarkedEventArgs>? PointMarked;

		public ControlBeforeAfter() {
			DoubleBuffered=true;
			ResizeRedraw=true;
			SetStyle(ControlStyles.Selectable|ControlStyles.UserMouse|ControlStyles.AllPaintingInWmPaint|ControlStyles.Opaque,true);
			TabStop=true;
			AccessibleRole=AccessibleRole.Slider;
		}

		///<summary>Where the line is, in percent from the left: 0 shows only the after.</summary>
		public double Position {
			get { return _position; }
			set {
				double position=Math.Clamp(value,0,100);
				if(position==_position) {
					return;
				}
				_position=position;
				Invalidate();
				AccessibilityNotifyClients(AccessibleEvents.ValueChange,-1);
				PositionChanged?.Invoke(this,EventArgs.Empty);
			}
		}

		///<summary>The frame's width divided by its height.</summary>
		public double AspectRatio {
			get { return _aspectRatio; }
			set {
				_aspectRatio=value;
				Invalidate();
			}
		}

		public BeforeAfterView View {
			get { return _view; }
			set {
				_view=value;
				Invalidate();
			}
		}

		///<summary>What the mouse and the arrow keys move instead of the line; null for the line.</summary>
		public MovingPart? Moving {
			get { return _movingPart; }
			set {
				_movingPart=value;
				Invalidate();
			}
		}

		public BeforeAfterLayout GetLayout() {
			return new BeforeAfterLayout(_view,ClientSize,Font.Height,BeforeAfterPainter.GetAspectShown(_view,Before,_aspectRatio),BeforeAfterPainter.GetAspectShown(_view,After,_aspectRatio));
		}

		///<summary>After a picture, a frame, a label or a mark was set.</summary>
		public void ShowChange() {
			AccessibleName=Before.Label+" | "+After.Label;
			Invalidate();
		}

		protected override void OnPaint(PaintEventArgs e) {
			BeforeAfterPainter.Draw(e.Graphics,GetLayout(),Before,After,_position,Focused && ShowFocusCues,Font,BackColor,_movingPart,_cut);
		}

		protected override void OnGotFocus(EventArgs e) {
			base.OnGotFocus(e);
			Invalidate();
		}

		protected override void OnLostFocus(EventArgs e) {
			base.OnLostFocus(e);
			Invalidate();
		}

		protected override bool IsInputKey(Keys keyData) {
			Keys keyCode=keyData & Keys.KeyCode;
			return keyCode==Keys.Left || keyCode==Keys.Right || keyCode==Keys.Up || keyCode==Keys.Down || base.IsInputKey(keyData);
		}

		protected override void OnKeyDown(KeyEventArgs e) {
			base.OnKeyDown(e);
			if(!e.Handled) {
				e.Handled=PressKey(e.KeyData);
			}
		}

		///<summary>False for a key that does nothing here.</summary>
		public bool PressKey(Keys keyData) {
			if(_view==BeforeAfterView.Points) {
				return false;
			}
			if(_movingPart!=null) {
				double step=(keyData & Keys.Control)==Keys.Control ? STEP*10 : STEP;
				(double u,double v)=(keyData & Keys.KeyCode) switch {
					Keys.Left => (-step,0d),
					Keys.Right => (step,0d),
					Keys.Up => (0d,-step),
					Keys.Down => (0d,step),
					_ => (0d,0d)
				};
				if(u!=0 || v!=0) {
					FrameDragged?.Invoke(this,new FrameDraggedEventArgs { U=u,V=v });
					return true;
				}
			}
			double? position=_view==BeforeAfterView.Slider ? BeforeAfterLayout.GetPositionAfter(keyData,_position) : null;
			if(position==null) {
				return false;
			}
			Position=position.Value;
			return true;
		}

		protected override void OnMouseDown(MouseEventArgs e) {
			base.OnMouseDown(e);
			if(e.Button==MouseButtons.Left) {
				Focus();
				Press(e.Location);
			}
		}

		protected override void OnMouseMove(MouseEventArgs e) {
			base.OnMouseMove(e);
			if(_isMouseDown) {
				Drag(e.Location);
				return;
			}
			BeforeAfterLayout layout=GetLayout();
			Cursor=Cursors.Default;
			if(layout.GetSide(e.Location,_position)!=null) {
				if(_view==BeforeAfterView.Points) {
					Cursor=Cursors.Cross;
				}
				else if(_movingPart==MovingPart.Both && _view==BeforeAfterView.Slider && layout.GetCorner(e.Location)>=0) {
					Cursor=layout.GetCorner(e.Location)%2==0 ? Cursors.SizeNWSE : Cursors.SizeNESW;
				}
				else if(_view==BeforeAfterView.Slider && (_movingPart==null || IsAtLine(layout,e.Location))) {
					Cursor=Cursors.SizeWE;
				}
				else if(_movingPart!=null) {
					Cursor=Cursors.SizeAll;
				}
			}
		}

		protected override void OnMouseUp(MouseEventArgs e) {
			base.OnMouseUp(e);
			Release();
		}

		protected override void OnMouseCaptureChanged(EventArgs e) {
			base.OnMouseCaptureChanged(e);
			if(!Capture) {
				_isMouseDown=false;
				_cornerHeld=-1;
				_cut=null;
			}
		}

		///<summary>The button was let go. A corner that was dragged makes the new frame.</summary>
		public void Release() {
			if(!_isMouseDown) {
				return;
			}
			_isMouseDown=false;
			RectangleF? cut=_cut;
			_cornerHeld=-1;
			_cut=null;
			if(cut!=null) {
				RectangleF frame=GetLayout().FrameBefore;
				RectangleF frameNew=cut.Value;
				FrameCut?.Invoke(this,new FrameCutEventArgs { U=(frameNew.X+frameNew.Width/2-frame.X-frame.Width/2)/frame.Width,V=(frameNew.Y+frameNew.Height/2-frame.Y-frame.Height/2)/frame.Width,
					Factor=frameNew.Width/frame.Width,AspectRatio=frameNew.Width/(double)frameNew.Height });
				Invalidate();
			}
			DragEnded?.Invoke(this,EventArgs.Empty);
		}

		///<summary>The left button went down there: the line jumps to it, a picture is taken hold of, or a place is marked. Beside the pictures nothing happens.</summary>
		public void Press(Point point) {
			BeforeAfterLayout layout=GetLayout();
			BeforeAfterSide? side=layout.GetSide(point,_position);
			if(side==null) {
				return;
			}
			if(_view==BeforeAfterView.Points) {
				BeforeAfterPicture picture=side==BeforeAfterSide.Before ? Before : After;
				if(picture.Image==null) {
					return;
				}
				(double u,double v)=layout.ToFrame(side.Value,point);
				(double x,double y)=BeforeAfterPainter.GetFrameShown(_view,picture).ToPicture(u,v,picture.Image.Size);
				PointMarked?.Invoke(this,new PointMarkedEventArgs { Side=side.Value,X=Math.Clamp(x/picture.Image.Width,0,1),Y=Math.Clamp(y/picture.Image.Height,0,1) });
				return;
			}
			_isMouseDown=true;
			_pointDrag=point;
			_cornerHeld=_movingPart==MovingPart.Both && _view==BeforeAfterView.Slider ? layout.GetCorner(point) : -1;
			if(_cornerHeld>=0) {
				return;
			}
			_isLineHeld=_view==BeforeAfterView.Slider && (_movingPart==null || IsAtLine(layout,point));
			if(_isLineHeld) {
				Position=layout.GetPosition(point.X);
			}
		}

		///<summary>The pointer moved with the button down, also beyond the control.</summary>
		public void Drag(Point point) {
			if(!_isMouseDown) {
				return;
			}
			BeforeAfterLayout layout=GetLayout();
			if(_cornerHeld>=0) {
				_cut=layout.GetCut(_cornerHeld,point,IsShapeFree);
				Invalidate();
				return;
			}
			if(_isLineHeld) {
				Position=layout.GetPosition(point.X);
				return;
			}
			if(_movingPart==null) {
				return;
			}
			double width=layout.FrameBefore.Width;//both frames are as large
			if(width<1 || point==_pointDrag) {
				return;
			}
			FrameDraggedEventArgs frameDraggedEventArgs=new FrameDraggedEventArgs { U=(point.X-_pointDrag.X)/width,V=(point.Y-_pointDrag.Y)/width };
			_pointDrag=point;
			FrameDragged?.Invoke(this,frameDraggedEventArgs);
		}

		private bool IsAtLine(BeforeAfterLayout layout,Point point) {
			return Math.Abs(point.X-layout.GetLine(_position))<=layout.KnobRadius/2;
		}

		protected override void OnMouseWheel(MouseEventArgs e) {
			base.OnMouseWheel(e);
			if(_movingPart!=null && _view!=BeforeAfterView.Points && e.Delta!=0) {
				ZoomTurned?.Invoke(this,Math.Sign(e.Delta));
			}
		}

		protected override AccessibleObject CreateAccessibilityInstance() {
			return new SliderAccessible(this);
		}

		///<summary>For a screen reader: a slider with the percentage as its value, which it may set.</summary>
		private sealed class SliderAccessible:ControlAccessibleObject {
			private readonly ControlBeforeAfter _control;

			public SliderAccessible(ControlBeforeAfter control):base(control) {
				_control=control;
			}

			public override string? Value {
				get {
					int percent=(int)Math.Round(_control.Position);
					return percent==0 ? Lans.g("ImageShares","Only After") : percent==100 ? Lans.g("ImageShares","Only Before") : percent.ToString(CultureInfo.CurrentCulture)+"%";
				}
				set {
					if(double.TryParse((value??"").TrimEnd('%',' '),NumberStyles.Float,CultureInfo.CurrentCulture,out double position)) {
						_control.Position=position;
					}
				}
			}
		}
	}
}
