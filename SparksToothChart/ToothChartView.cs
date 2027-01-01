// VIEW-DRAG (docs/specs/tooth-chart-view.md): from where the teeth of the chart on the screen are seen. Only arithmetic: no window, no picture, nothing saved.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Drawing;
using SparksToothChart.Wpf3D;

namespace SparksToothChart {
	///<summary>How the chart on the screen is seen: tilted and turned by the right mouse button, its front rows from the tongue side by a button, and larger by the wheel. Belongs to one ToothChartWrapper, on its UI thread. Prints, sheets, saved pictures and the dashboard are always the
	///normal view: they build their scene without one.</summary>
	public sealed class ToothChartView {
		///<summary>Degrees. Tilt above zero brings the chewing surfaces of both arches to the front; below it, the roots.</summary>
		public const float TILT_MAXIMUM=75f;
		public const float TILT_MINIMUM=-20f;
		///<summary>Degrees to each side.</summary>
		public const float TURN_MAXIMUM=70f;
		///<summary>An angle smaller than this when the button is let go was no more than an unsteady hand, and is none.</summary>
		public const float DEGREES_SNAP=4f;
		///<summary>A drag over the whole height tilts by this much, one over the whole width turns by this much, at every size of the chart.</summary>
		public const float DEGREES_OF_HEIGHT=120f;
		public const float DEGREES_OF_WIDTH=160f;
		public const float ZOOM_MAXIMUM=4f;
		///<summary>One notch of the wheel.</summary>
		public const float ZOOM_NOTCH=1.25f;
		///<summary>Nearer to the usual size than this is the usual size.</summary>
		private const float ZOOM_SNAP=1.05f;
		private float _tilt;
		private float _turn;
		private bool _isTongueSide;
		private float _zoom=1;
		///<summary>Where the part that is seen begins, as a share of the whole chart's width and height.</summary>
		private PointF _pointPart=PointF.Empty;
		private Point _pointMoveStart;
		private PointF _pointPartMoveStart;
		private Point _pointDragStart;
		private float _tiltDragStart;
		private float _turnDragStart;
		private bool _isLowerArchDragged;

		public float Tilt {
			get {
				return _tilt;
			}
		}

		///<summary>Above zero, the front of the teeth goes to the right.</summary>
		public float Turn {
			get {
				return _turn;
			}
		}

		///<summary>The teeth are seen from another side than the normal one. What was drawn on the picture by hand does not belong there then.</summary>
		public bool IsAngleChanged {
			get {
				return _tilt!=0 || _turn!=0 || _isTongueSide;
			}
		}

		///<summary>The front rows are seen from the tongue. Mirrored, as the lingual rows of the graphical perio chart: each tooth keeps its place, and its mesial side is still the one toward the middle.</summary>
		public bool IsTongueSide {
			get {
				return _isTongueSide;
			}
			set {
				_isTongueSide=value;
			}
		}

		///<summary>1 for the usual size.</summary>
		public float Zoom {
			get {
				return _zoom;
			}
		}

		public bool IsZoomed {
			get {
				return _zoom>1;
			}
		}

		public bool IsChanged {
			get {
				return IsAngleChanged || IsZoomed;
			}
		}

		public void SetAngles(float tilt,float turn) {
			_tilt=Math.Max(TILT_MINIMUM,Math.Min(TILT_MAXIMUM,tilt));
			_turn=Math.Max(-TURN_MAXIMUM,Math.Min(TURN_MAXIMUM,turn));
		}

		public void Reset() {
			SetAngles(0,0);
			_isTongueSide=false;
			_zoom=1;
			_pointPart=PointF.Empty;
		}

		#region Dragging
		///<summary>The arch on which the drag begins follows the hand: an upper tooth pushed up, and a lower tooth pulled down, show their chewing surface. The other arch does the same, mirrored.</summary>
		public void StartDrag(Point point,Size size) {
			_pointDragStart=point;
			_tiltDragStart=_tilt;
			_turnDragStart=_turn;
			_isLowerArchDragged=GetPointUnzoomed(point,size).Y>=size.Height/2;
		}

		///<summary>Measured from where the drag began, so that a hand that goes past a limit and comes back finds the angle where it was.</summary>
		public void DragTo(Point point,Size size) {
			if(size.Width<1 || size.Height<1) {
				return;
			}
			float down=(float)(point.Y-_pointDragStart.Y)/size.Height;
			float right=(float)(point.X-_pointDragStart.X)/size.Width;
			SetAngles(_tiltDragStart+DEGREES_OF_HEIGHT*(_isLowerArchDragged ? down : -down),_turnDragStart+DEGREES_OF_WIDTH*right);
		}

		public void EndDrag() {
			SetAngles(Math.Abs(_tilt)<DEGREES_SNAP ? 0 : _tilt,Math.Abs(_turn)<DEGREES_SNAP ? 0 : _turn);
		}
		#endregion Dragging

		#region Zooming
		///<summary>Larger by so many notches of the wheel, or smaller when negative. What is under the point stays under it. False when nothing changed: it was as large or as small as it gets.</summary>
		public bool ZoomAt(Point point,Size size,float notches) {
			float zoom=Math.Max(1,Math.Min(ZOOM_MAXIMUM,_zoom*(float)Math.Pow(ZOOM_NOTCH,notches)));
			if(zoom<ZOOM_SNAP) {
				zoom=1;
			}
			if(zoom==_zoom || size.Width<1 || size.Height<1) {
				return false;
			}
			float x=(float)point.X/size.Width;
			float y=(float)point.Y/size.Height;
			SetPart(new PointF(_pointPart.X+x/_zoom-x/zoom,_pointPart.Y+y/_zoom-y/zoom),zoom);
			return true;
		}

		public void StartMove(Point point) {
			_pointMoveStart=point;
			_pointPartMoveStart=_pointPart;
		}

		///<summary>The zoomed chart goes with the hand, as far as its edge.</summary>
		public void MoveTo(Point point,Size size) {
			if(size.Width<1 || size.Height<1) {
				return;
			}
			SetPart(new PointF(_pointPartMoveStart.X-(float)(point.X-_pointMoveStart.X)/size.Width/_zoom,_pointPartMoveStart.Y-(float)(point.Y-_pointMoveStart.Y)/size.Height/_zoom),_zoom);
		}

		private void SetPart(PointF pointPart,float zoom) {
			_zoom=zoom;
			float last=1-1/zoom;
			_pointPart=new PointF(Math.Max(0,Math.Min(last,pointPart.X)),Math.Max(0,Math.Min(last,pointPart.Y)));
		}

		///<summary>The size of the whole zoomed chart, of which size is seen.</summary>
		public Size GetSizeZoomed(Size size) {
			return new Size((int)Math.Round(size.Width*_zoom),(int)Math.Round(size.Height*_zoom));
		}

		///<summary>The part of the whole zoomed chart that is seen.</summary>
		public Rectangle GetPart(Size size) {
			Size sizeZoomed=GetSizeZoomed(size);
			int x=Math.Max(0,Math.Min(sizeZoomed.Width-size.Width,(int)Math.Round(_pointPart.X*sizeZoomed.Width)));
			int y=Math.Max(0,Math.Min(sizeZoomed.Height-size.Height,(int)Math.Round(_pointPart.Y*sizeZoomed.Height)));
			return new Rectangle(new Point(x,y),size);
		}

		///<summary>Where the point would be on the chart at its usual size, which is what the chart's data measures by.</summary>
		public Point GetPointUnzoomed(Point point,Size size) {
			if(!IsZoomed) {
				return point;
			}
			Rectangle rectangle=GetPart(size);
			return new Point((int)((rectangle.X+point.X)/_zoom),(int)((rectangle.Y+point.Y)/_zoom));
		}
		#endregion Zooming

		#region For the scene
		///<summary>Of a tooth in the front row, around its own middle, after the movements it has in the patient's chart and before its place in the row.</summary>
		public ChartMatrix GetRotationFacial(bool isMaxillary) {
			ChartMatrix turn=ChartMatrix.RotationY(ToRadians(_turn));
			if(_isTongueSide) {
				turn=ChartMatrix.Scaling(1,1,-1)*turn;
			}
			return turn*GetRotationRow(isMaxillary);
		}

		///<summary>Of what belongs to the front row but to no one tooth: a space maintainer's bar. It cannot turn around one tooth's middle.</summary>
		public ChartMatrix GetRotationRow(bool isMaxillary) {
			return ChartMatrix.RotationX(ToRadians(isMaxillary ? -_tilt : _tilt));
		}

		///<summary>Of a tooth in the row of chewing surfaces, before it is laid down to show its chewing surface: it turns around its own length as in the front row. It does not tilt: it is tilted already, and would
		///run into the numbers. From the tongue side it turns the other way, so that the side of the tooth which comes to the front is the same in both rows.</summary>
		public ChartMatrix GetRotationOcclusal() {
			return ChartMatrix.RotationY(ToRadians(_isTongueSide ? -_turn : _turn));
		}

		private static float ToRadians(float degrees) {
			return (float)(degrees*Math.PI/180);
		}
		#endregion For the scene
	}
}
