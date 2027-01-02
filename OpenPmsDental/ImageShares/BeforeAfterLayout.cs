// The before and after control: where its parts lie in a given size, and how its line moves. Nothing here draws or needs a window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;

namespace OpenPmsDental.ImageShares {
	public enum BeforeAfterView {
		///<summary>One over the other, the before at the left of the line. As the patient sees it.</summary>
		Slider,
		///<summary>Both frames beside each other.</summary>
		Beside,
		///<summary>Both whole pictures beside each other, to mark the same places in both.</summary>
		Points
	}

	public enum BeforeAfterSide {
		Before,
		After
	}

	///<summary>What the mouse and the arrow keys move in place of the line.</summary>
	public enum MovingPart {
		After,
		Before,
		///<summary>Both alike, under the frame: so the frame is chosen.</summary>
		Both
	}

	///<summary>The places of the labels and the pictures in a control of that size. heightLine is one line of its text, in pixels: everything else follows it, so it grows with the screen's scale.</summary>
	public sealed class BeforeAfterLayout {
		public BeforeAfterView View { get; }
		///<summary>In Slider both are the same.</summary>
		public RectangleF FrameBefore { get; }
		public RectangleF FrameAfter { get; }
		public Rectangle LabelBefore { get; }
		public Rectangle LabelAfter { get; }
		public float KnobRadius { get; }
		public float LineWidth { get; }

		public BeforeAfterLayout(BeforeAfterView view,Size size,int heightLine,double aspectBefore,double aspectAfter) {
			View=view;
			KnobRadius=heightLine*1.1f;
			LineWidth=Math.Max(2f,heightLine/7f);
			int gap=Math.Max(2,heightLine/4);
			int top=heightLine+2*gap;
			if(view==BeforeAfterView.Slider) {
				RectangleF rectangle=Fit(new RectangleF(0,top,size.Width,size.Height-top),aspectBefore);
				FrameBefore=rectangle;
				FrameAfter=rectangle;
				int half=(int)rectangle.Width/2;
				LabelBefore=new Rectangle((int)rectangle.X,(int)rectangle.Y-top+gap,half,heightLine);
				LabelAfter=new Rectangle((int)rectangle.Right-half,(int)rectangle.Y-top+gap,half,heightLine);
				return;
			}
			int between=heightLine/2;
			int width=Math.Max(0,(size.Width-between)/2);
			FrameBefore=Fit(new RectangleF(0,top,width,size.Height-top),aspectBefore);
			FrameAfter=Fit(new RectangleF(size.Width-width,top,width,size.Height-top),aspectAfter);
			LabelBefore=new Rectangle((int)FrameBefore.X,(int)FrameBefore.Y-top+gap,(int)FrameBefore.Width,heightLine);
			LabelAfter=new Rectangle((int)FrameAfter.X,(int)FrameAfter.Y-top+gap,(int)FrameAfter.Width,heightLine);
		}

		///<summary>The largest rectangle of that shape in the middle of the place, on whole pixels.</summary>
		private static RectangleF Fit(RectangleF place,double aspectRatio) {
			if(place.Width<1 || place.Height<1) {
				return new RectangleF(place.X,place.Y,0,0);
			}
			double width=Math.Min(place.Width,place.Height*aspectRatio);
			double height=width/aspectRatio;
			return new RectangleF((int)(place.X+(place.Width-width)/2),(int)(place.Y+(place.Height-height)/2),(int)width,(int)height);
		}

		public RectangleF GetFrame(BeforeAfterSide side) {
			return side==BeforeAfterSide.Before ? FrameBefore : FrameAfter;
		}

		///<summary>The line's place on the screen for a percentage.</summary>
		public float GetLine(double position) {
			return FrameBefore.X+(float)(FrameBefore.Width*position/100);
		}

		///<summary>The percentage for a place on the screen; beyond the frame its nearer end.</summary>
		public double GetPosition(int x) {
			return FrameBefore.Width<1 ? 50 : Math.Clamp((x-FrameBefore.X)*100d/FrameBefore.Width,0,100);
		}

		///<summary>The picture that lies there, or null beside both. In Slider it depends on the line.</summary>
		public BeforeAfterSide? GetSide(Point point,double position) {
			if(View==BeforeAfterView.Slider) {
				if(!FrameBefore.Contains(point)) {
					return null;
				}
				return point.X<GetLine(position) ? BeforeAfterSide.Before : BeforeAfterSide.After;
			}
			if(FrameBefore.Contains(point)) {
				return BeforeAfterSide.Before;
			}
			return FrameAfter.Contains(point) ? BeforeAfterSide.After : (BeforeAfterSide?)null;
		}

		///<summary>A place on the screen in parts of the frame's width, from its middle.</summary>
		public (double u,double v) ToFrame(BeforeAfterSide side,Point point) {
			RectangleF rectangle=GetFrame(side);
			return ((point.X-rectangle.X-rectangle.Width/2d)/rectangle.Width,(point.Y-rectangle.Y-rectangle.Height/2d)/rectangle.Width);
		}

		///<summary>The corner of the frame within reach of a point, 0 to 3 from the upper left clockwise, or -1.</summary>
		public int GetCorner(Point point) {
			PointF[] arrayCorners=GetCorners(FrameBefore);
			for(int i=0;i<4;i++) {
				if(Math.Abs(point.X-arrayCorners[i].X)<=KnobRadius && Math.Abs(point.Y-arrayCorners[i].Y)<=KnobRadius) {
					return i;
				}
			}
			return -1;
		}

		public static PointF[] GetCorners(RectangleF rectangle) {
			return new[] { rectangle.Location,new PointF(rectangle.Right,rectangle.Y),new PointF(rectangle.Right,rectangle.Bottom),new PointF(rectangle.X,rectangle.Bottom) };
		}

		///<summary>The frame while its corner is dragged to a point: the corner across stays. isFree: any shape, else it keeps its own.</summary>
		public RectangleF GetCut(int corner,Point point,bool isFree) {
			PointF across=GetCorners(FrameBefore)[(corner+2)%4];
			bool isLeft=corner==0 || corner==3;
			bool isTop=corner<2;
			float smallest=FrameBefore.Width/10;
			float width=Math.Max(smallest,isLeft ? across.X-point.X : point.X-across.X);
			float height=Math.Max(smallest,isTop ? across.Y-point.Y : point.Y-across.Y);
			if(!isFree) {
				float aspectRatio=FrameBefore.Width/FrameBefore.Height;
				width=Math.Max(width,height*aspectRatio);
				height=width/aspectRatio;
			}
			return new RectangleF(isLeft ? across.X-width : across.X,isTop ? across.Y-height : across.Y,width,height);
		}

		///<summary>Where a key moves the line to, or null for a key that does not.</summary>
		public static double? GetPositionAfter(Keys keyData,double position) {
			switch(keyData) {
				case Keys.Left:
					return Math.Max(0,position-1);
				case Keys.Right:
					return Math.Min(100,position+1);
				case Keys.Control|Keys.Left:
				case Keys.PageDown:
					return Math.Max(0,position-10);
				case Keys.Control|Keys.Right:
				case Keys.PageUp:
					return Math.Min(100,position+10);
				case Keys.Home:
					return 0;
				case Keys.End:
					return 100;
				default:
					return null;
			}
		}
	}
}
