// The before and after control: what is drawn, from two pictures and where the frame lies on each.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using CodeBase;

namespace OpenPmsDental.ImageShares {
	///<summary>What the control shows. Image: the whole picture as the server drew it, null while it is not there. The pictures belong to whoever set them.</summary>
	public sealed class BeforeAfterPicture {
		public Image? Image { get; set; }
		public ComparisonFrame Frame { get; set; }=ComparisonFrame.Whole();
		///<summary>"Before - 11/3/2026": above the picture, never on it.</summary>
		public string Label { get; set; }="";
		///<summary>For the view Points, in parts of the whole picture's width and height.</summary>
		public IReadOnlyList<(double x,double y)> Marks { get; set; }=Array.Empty<(double x,double y)>();
	}

	public static class BeforeAfterPainter {
		///<summary>The view Points shows whole pictures, mirrored as the frame has them, so that the same tooth is at the same side in both.</summary>
		public static ComparisonFrame GetFrameShown(BeforeAfterView view,BeforeAfterPicture picture) {
			return view==BeforeAfterView.Points ? ComparisonFrame.Whole(picture.Frame.IsFlipped) : picture.Frame;
		}

		public static double GetAspectShown(BeforeAfterView view,BeforeAfterPicture picture,double aspectRatio) {
			return view==BeforeAfterView.Points && picture.Image!=null ? picture.Image.Width/(double)picture.Image.Height : aspectRatio;
		}

		///<summary>colorGround is the control's own; what a picture does not fill is black, as the patient would see it.</summary>
		public static void Draw(Graphics g,BeforeAfterLayout layout,BeforeAfterPicture before,BeforeAfterPicture after,double position,bool isFocused,Font font,Color colorGround,MovingPart? movingPart,RectangleF? cut=null) {
			g.Clear(colorGround);
			if(layout.FrameBefore.Width<1) {
				return;
			}
			if(layout.View==BeforeAfterView.Slider) {
				DrawPicture(g,layout,BeforeAfterSide.After,after,layout.FrameAfter);
				RectangleF rectangleBefore=layout.FrameBefore;
				rectangleBefore.Width=layout.GetLine(position)-rectangleBefore.X;
				if(rectangleBefore.Width>0) {
					DrawPicture(g,layout,BeforeAfterSide.Before,before,rectangleBefore);
				}
				if(movingPart!=null) {
					DrawThirds(g,layout.FrameBefore);
				}
				if(before.Image!=null && after.Image!=null) {//else there is nothing to slide
					DrawLine(g,layout,position,isFocused);
				}
				if(movingPart==MovingPart.Both) {
					DrawCorners(g,layout,cut??layout.FrameBefore,cut!=null);
				}
			}
			else {
				DrawPicture(g,layout,BeforeAfterSide.Before,before,layout.FrameBefore);
				DrawPicture(g,layout,BeforeAfterSide.After,after,layout.FrameAfter);
				if(movingPart!=null && layout.View==BeforeAfterView.Beside) {
					DrawThirds(g,layout.FrameBefore);
					DrawThirds(g,layout.FrameAfter);
				}
			}
			DrawLabel(g,before.Label,layout.LabelBefore,font,colorGround,isRight:false,movingPart==MovingPart.Before || movingPart==MovingPart.Both);
			DrawLabel(g,after.Label,layout.LabelAfter,font,colorGround,isRight:layout.View==BeforeAfterView.Slider,movingPart==MovingPart.After || movingPart==MovingPart.Both);
			if(layout.View==BeforeAfterView.Points) {
				DrawMarks(g,layout,BeforeAfterSide.Before,before,font);
				DrawMarks(g,layout,BeforeAfterSide.After,after,font);
			}
		}

		///<summary>Half before and half after, with a line between: small, to know a view again. In the place as large as its shape allows.</summary>
		public static void DrawSmall(Graphics g,RectangleF place,double aspectRatio,BeforeAfterPicture before,BeforeAfterPicture after) {
			float width=(float)Math.Min(place.Width,place.Height*aspectRatio);
			float height=(float)(width/aspectRatio);
			RectangleF frame=new RectangleF(place.X+(place.Width-width)/2,place.Y+(place.Height-height)/2,width,height);
			float middle=frame.X+frame.Width/2;
			DrawPicture(g,after.Frame,frame,after,new RectangleF(middle,frame.Y,frame.Right-middle,frame.Height));
			DrawPicture(g,before.Frame,frame,before,new RectangleF(frame.X,frame.Y,middle-frame.X,frame.Height));
			using Pen pen=new Pen(Color.White);
			g.DrawLine(pen,middle,frame.Y,middle,frame.Bottom);
		}

		private static void DrawPicture(Graphics g,BeforeAfterLayout layout,BeforeAfterSide side,BeforeAfterPicture picture,RectangleF rectangleClip) {
			DrawPicture(g,GetFrameShown(layout.View,picture),layout.GetFrame(side),picture,rectangleClip);
		}

		private static void DrawPicture(Graphics g,ComparisonFrame comparisonFrame,RectangleF rectangleFrame,BeforeAfterPicture picture,RectangleF rectangleClip) {
			GraphicsState graphicsState=g.Save();
			try {
				g.SetClip(rectangleClip);
				g.Clear(Color.Black);
				if(picture.Image==null) {
					return;
				}
				using Matrix matrix=comparisonFrame.GetMatrix(picture.Image.Size,rectangleFrame);
				g.InterpolationMode=InterpolationMode.HighQualityBilinear;
				g.PixelOffsetMode=PixelOffsetMode.Half;
				g.MultiplyTransform(matrix);
				g.DrawImage(picture.Image,new Rectangle(0,0,picture.Image.Width,picture.Image.Height));//the size is said: a picture's own resolution counts for nothing
			}
			finally {
				g.Restore(graphicsState);
			}
		}

		///<summary>The line over the whole height, and the knob in its lower part, where it covers the least of the teeth.</summary>
		private static void DrawLine(Graphics g,BeforeAfterLayout layout,double position,bool isFocused) {
			RectangleF frame=layout.FrameBefore;
			float x=layout.GetLine(position);
			float width=layout.LineWidth;
			using Brush brushLight=new SolidBrush(Color.White);
			using Brush brushDark=new SolidBrush(Color.Black);
			g.FillRectangle(brushDark,x-width/2-1,frame.Y,width+2,frame.Height);
			g.FillRectangle(brushLight,x-width/2,frame.Y,width,frame.Height);
			SmoothingMode smoothingMode=g.SmoothingMode;
			g.SmoothingMode=SmoothingMode.AntiAlias;
			float radius=Math.Min(layout.KnobRadius,frame.Height/6);
			PointF middle=new PointF(x,frame.Bottom-radius*2);
			RectangleF knob=new RectangleF(middle.X-radius,middle.Y-radius,radius*2,radius*2);
			g.FillEllipse(brushLight,knob);
			using(Pen penKnob=new Pen(isFocused ? UiTheme.Accent : Color.Black,isFocused ? width : width/2)) {
				g.DrawEllipse(penKnob,knob);
			}
			using(Pen penArrow=new Pen(Color.Black,Math.Max(1.5f,width*0.7f)) { StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round }) {
				foreach(int side in new[] { -1,1 }) {
					g.DrawLines(penArrow,new[] { new PointF(middle.X+side*radius*0.25f,middle.Y-radius*0.35f),new PointF(middle.X+side*radius*0.6f,middle.Y),new PointF(middle.X+side*radius*0.25f,middle.Y+radius*0.35f) });
				}
			}
			g.SmoothingMode=smoothingMode;
		}

		///<summary>Helping lines at the thirds, light over dark so that they are seen on anything.</summary>
		private static void DrawThirds(Graphics g,RectangleF frame) {
			using Pen penDark=new Pen(Color.FromArgb(90,Color.Black));
			using Pen penLight=new Pen(Color.FromArgb(150,Color.White));
			for(int i=1;i<3;i++) {
				float x=(int)(frame.X+frame.Width*i/3);
				float y=(int)(frame.Y+frame.Height*i/3);
				g.DrawLine(penDark,x+1,frame.Y,x+1,frame.Bottom-1);
				g.DrawLine(penLight,x,frame.Y,x,frame.Bottom-1);
				g.DrawLine(penDark,frame.X,y+1,frame.Right-1,y+1);
				g.DrawLine(penLight,frame.X,y,frame.Right-1,y);
			}
		}

		///<summary>The four corners to take hold of; while one is dragged the frame as it will be.</summary>
		private static void DrawCorners(Graphics g,BeforeAfterLayout layout,RectangleF frame,bool isCutting) {
			using Pen penDark=new Pen(Color.Black,layout.LineWidth+2);
			using Pen penLight=new Pen(Color.White,layout.LineWidth);
			if(isCutting) {
				g.DrawRectangle(penDark,frame.X,frame.Y,frame.Width,frame.Height);
				g.DrawRectangle(penLight,frame.X,frame.Y,frame.Width,frame.Height);
				return;
			}
			float length=layout.KnobRadius;
			float inset=layout.LineWidth;
			PointF[] arrayCorners=BeforeAfterLayout.GetCorners(RectangleF.Inflate(frame,-inset,-inset));
			for(int i=0;i<4;i++) {
				float wayX=i==0 || i==3 ? length : -length;
				float wayY=i<2 ? length : -length;
				PointF[] arrayPoints={ new PointF(arrayCorners[i].X+wayX,arrayCorners[i].Y),arrayCorners[i],new PointF(arrayCorners[i].X,arrayCorners[i].Y+wayY) };
				g.DrawLines(penDark,arrayPoints);
				g.DrawLines(penLight,arrayPoints);
			}
		}

		private static void DrawLabel(Graphics g,string text,Rectangle rectangle,Font font,Color colorGround,bool isRight,bool isMoving) {
			TextRenderer.DrawText(g,text,font,rectangle,isMoving ? UiTheme.Accent : UiTheme.Text,colorGround,
				TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|(isRight ? TextFormatFlags.Right : TextFormatFlags.Left));
		}

		///<summary>A numbered ring around each place that was marked.</summary>
		private static void DrawMarks(Graphics g,BeforeAfterLayout layout,BeforeAfterSide side,BeforeAfterPicture picture,Font font) {
			if(picture.Image==null) {
				return;
			}
			ComparisonFrame frame=GetFrameShown(layout.View,picture);
			RectangleF rectangle=layout.GetFrame(side);
			SmoothingMode smoothingMode=g.SmoothingMode;
			g.SmoothingMode=SmoothingMode.AntiAlias;
			float radius=layout.KnobRadius*0.7f;
			for(int i=0;i<picture.Marks.Count;i++) {
				(double u,double v)=frame.ToFrame(picture.Marks[i].x*picture.Image.Width,picture.Marks[i].y*picture.Image.Height,picture.Image.Size);
				float x=(float)(rectangle.X+rectangle.Width/2+u*rectangle.Width);
				float y=(float)(rectangle.Y+rectangle.Height/2+v*rectangle.Width);
				using(Pen penDark=new Pen(Color.Black,layout.LineWidth+2)) {
					g.DrawEllipse(penDark,x-radius,y-radius,radius*2,radius*2);
				}
				using(Pen penLight=new Pen(Color.White,layout.LineWidth)) {
					g.DrawEllipse(penLight,x-radius,y-radius,radius*2,radius*2);
				}
				string number=(i+1).ToString(CultureInfo.InvariantCulture);
				Size size=TextRenderer.MeasureText(g,number,font,Size.Empty,TextFormatFlags.NoPadding);
				TextRenderer.DrawText(g,number,font,new Point((int)(x+radius+layout.LineWidth+1),(int)(y-size.Height/2f)),Color.White,Color.Black,TextFormatFlags.NoPadding);
			}
			g.SmoothingMode=smoothingMode;
		}
	}
}
