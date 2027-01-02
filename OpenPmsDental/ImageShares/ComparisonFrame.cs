// A before and after (docs/specs/share-images.md, section 5): where its frame lies on one of the two pictures, and the arithmetic of drawing, moving, zooming, turning and mirroring it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace OpenPmsDental.ImageShares {
	///<summary>As ImageComparisonFrame of the OpenPMS API: X and Y are the frame's middle and Width its width, in parts of the whole picture's width and height; Degrees is how the frame is turned on
	///the picture, clockwise, so the picture seems turned the other way around. A place in the frame is (u,v) from its middle, in parts of its width, down is more.</summary>
	public sealed class ComparisonFrame:ShareValue<ComparisonFrame> {
		public double X { get; set; }
		public double Y { get; set; }
		public double Width { get; set; }
		public double Degrees { get; set; }
		public bool IsFlipped { get; set; }
		public const double WidthMin=0.02;
		///<summary>The specification's limit.</summary>
		public const double WidthMax=10;

		public ComparisonFrame(double x,double y,double width,double degrees,bool isFlipped) {
			X=x;
			Y=y;
			Width=width;
			Degrees=degrees;
			IsFlipped=isFlipped;
		}

		///<summary>The whole picture, as it is.</summary>
		public static ComparisonFrame Whole(bool isFlipped=false) {
			return new ComparisonFrame(0.5,0.5,1,0,isFlipped);
		}

		///<summary>What lies at a place of the frame, in pixels of a picture of that size.</summary>
		public (double x,double y) ToPicture(double u,double v,Size sizePicture) {
			double a=IsFlipped ? -u : u;
			(double sin,double cos)=Math.SinCos(Degrees*Math.PI/180);
			double width=Width*sizePicture.Width;
			return (X*sizePicture.Width+width*(a*cos-v*sin),Y*sizePicture.Height+width*(a*sin+v*cos));
		}

		///<summary>The other way: where a pixel of the picture lies in the frame.</summary>
		public (double u,double v) ToFrame(double x,double y,Size sizePicture) {
			(double sin,double cos)=Math.SinCos(Degrees*Math.PI/180);
			double width=Width*sizePicture.Width;
			double dx=(x-X*sizePicture.Width)/width;
			double dy=(y-Y*sizePicture.Height)/width;
			double a=dx*cos+dy*sin;
			return (IsFlipped ? -a : a,dy*cos-dx*sin);
		}

		///<summary>For Graphics.Transform: the picture's pixels to the place on the screen where the frame is drawn. The caller disposes it.</summary>
		public Matrix GetMatrix(Size sizePicture,RectangleF rectangleFrame) {
			(double sin,double cos)=Math.SinCos(Degrees*Math.PI/180);
			double scale=rectangleFrame.Width/(Width*sizePicture.Width);
			double side=IsFlipped ? -scale : scale;
			double x=X*sizePicture.Width;
			double y=Y*sizePicture.Height;
			double left=rectangleFrame.X+rectangleFrame.Width/2d-side*(x*cos+y*sin);
			double top=rectangleFrame.Y+rectangleFrame.Height/2d-scale*(y*cos-x*sin);
			return new Matrix((float)(side*cos),(float)(-scale*sin),(float)(side*sin),(float)(scale*cos),(float)left,(float)top);
		}

		///<summary>The picture was dragged under the frame: to the right by u and down by v, in parts of the frame's width. What was there moves along.</summary>
		public ComparisonFrame Moved(double u,double v,Size sizePicture) {
			(double x,double y)=ToPicture(-u,-v,sizePicture);
			//The middle stays on the picture: one that was dragged away altogether could not be found again.
			return new ComparisonFrame(Math.Clamp(x/sizePicture.Width,0,1),Math.Clamp(y/sizePicture.Height,0,1),Width,Degrees,IsFlipped);
		}

		///<summary>More than 1: the picture becomes larger in the frame, about the frame's middle.</summary>
		public ComparisonFrame Zoomed(double factor) {
			return new ComparisonFrame(X,Y,Math.Clamp(Width/factor,WidthMin,WidthMax),Degrees,IsFlipped);
		}

		///<summary>The picture turns clockwise, as one sees it, about the frame's middle.</summary>
		public ComparisonFrame Turned(double degreesSeen) {
			double degrees=(IsFlipped ? Degrees+degreesSeen : Degrees-degreesSeen)%360;
			if(degrees>180) {
				degrees-=360;
			}
			if(degrees<-180) {
				degrees+=360;
			}
			return new ComparisonFrame(X,Y,Width,degrees,IsFlipped);
		}

		///<summary>Left and right change places about the frame's middle.</summary>
		public ComparisonFrame Flipped() {
			return new ComparisonFrame(X,Y,Width,Degrees,!IsFlipped);
		}

		///<summary>Another frame on the same picture: its middle there, and that much wider, both seen from this frame. Done to both pictures alike they stay lined up.</summary>
		public ComparisonFrame Reframed(double u,double v,double factor,Size sizePicture) {
			(double x,double y)=ToPicture(u,v,sizePicture);
			return new ComparisonFrame(Math.Clamp(x/sizePicture.Width,0,1),Math.Clamp(y/sizePicture.Height,0,1),Math.Clamp(Width*factor,WidthMin,WidthMax),Degrees,IsFlipped);
		}

		///<summary>The part of the frame, 0 to 1, that the picture does not fill and that stays black.</summary>
		public double GetUnfilled(double aspectRatio,Size sizePicture) {
			double v=0.5/aspectRatio;
			List<(double x,double y)> listCorners=new List<(double x,double y)> {
				ToPicture(-0.5,-v,sizePicture),ToPicture(0.5,-v,sizePicture),ToPicture(0.5,v,sizePicture),ToPicture(-0.5,v,sizePicture) };
			double areaFrame=GetArea(listCorners);
			//Cut off, one after the other, what lies beyond each of the picture's four edges.
			listCorners=Cut(listCorners,x => x.x);
			listCorners=Cut(listCorners,x => sizePicture.Width-x.x);
			listCorners=Cut(listCorners,x => x.y);
			listCorners=Cut(listCorners,x => sizePicture.Height-x.y);
			double unfilled=1-GetArea(listCorners)/areaFrame;
			return unfilled<1e-6 ? 0 : Math.Min(1,unfilled);
		}

		///<summary>funcInside: how far a point is inside the edge; negative is outside.</summary>
		private static List<(double x,double y)> Cut(List<(double x,double y)> listCorners,Func<(double x,double y),double> funcInside) {
			List<(double x,double y)> listCut=new List<(double x,double y)>();
			for(int i=0;i<listCorners.Count;i++) {
				(double x,double y) from=listCorners[i];
				(double x,double y) to=listCorners[(i+1)%listCorners.Count];
				double insideFrom=funcInside(from);
				double insideTo=funcInside(to);
				if(insideFrom>=0) {
					listCut.Add(from);
				}
				if((insideFrom>=0)!=(insideTo>=0)) {
					double part=insideFrom/(insideFrom-insideTo);
					listCut.Add((from.x+part*(to.x-from.x),from.y+part*(to.y-from.y)));
				}
			}
			return listCut;
		}

		private static double GetArea(List<(double x,double y)> listCorners) {
			return Math.Abs(listCorners.Select((x,i) => {
				(double x,double y) next=listCorners[(i+1)%listCorners.Count];
				return x.x*next.y-next.x*x.y;
			}).Sum())/2;
		}
	}
}
