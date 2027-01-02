// Whether the camera's live picture lies on the earlier photo of the same view (docs/specs/share-images.md, section 7): a quick look at very small pictures, several times a second. It only decides when a photo is taken;
// how the two are lined up in the end is the server's work. The numbers are one table for every client of the API (docs/specs/share-images.md, section 7): they change there first, and in all of them together.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace OpenPmsDental.ImageShares {
	///<summary>A small gray picture, 0 to 1; -1 where there is no picture.</summary>
	public sealed class GrayPicture {
		///<summary>Enough to tell teeth from gum, and little enough for several looks a second.</summary>
		public const int WidthSmall=128;
		public float[] Values { get; }
		public int Width { get; }
		public int Height { get; }

		public GrayPicture(float[] values,int width,int height) {
			Values=values;
			Width=width;
			Height=height;
		}

		///<summary>The picture drawn at its place in a live picture of that size, made small. The earlier photo and the live picture so have the same size, whatever the cameras were.</summary>
		public static GrayPicture Make(Image image,Size sizeLive) {
			int height=Math.Max(16,(int)Math.Round(WidthSmall*sizeLive.Height/(double)sizeLive.Width));
			Rectangle place=EarlierPhotoOverlay.GetPlace(image.Size,new Rectangle(0,0,WidthSmall,height));
			float[] arrayValues=new float[WidthSmall*height];
			using Bitmap bitmap=new Bitmap(WidthSmall,height,PixelFormat.Format32bppRgb);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.InterpolationMode=InterpolationMode.HighQualityBilinear;
				g.PixelOffsetMode=PixelOffsetMode.Half;
				g.DrawImage(image,place);
			}
			BitmapData bitmapData=bitmap.LockBits(new Rectangle(0,0,WidthSmall,height),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
			byte[] arrayBytes=new byte[bitmapData.Stride*height];
			try {
				Marshal.Copy(bitmapData.Scan0,arrayBytes,0,arrayBytes.Length);
			}
			finally {
				bitmap.UnlockBits(bitmapData);
			}
			for(int y=0;y<height;y++) {
				for(int x=0;x<WidthSmall;x++) {
					int idx=y*bitmapData.Stride+x*4;
					arrayValues[y*WidthSmall+x]=place.Contains(x,y) ? (0.11f*arrayBytes[idx]+0.59f*arrayBytes[idx+1]+0.3f*arrayBytes[idx+2])/255 : -1;
				}
			}
			return new GrayPicture(arrayValues,WidthSmall,height);
		}
	}

	///<summary>How the live picture lies against the earlier one: how far beside it (in parts of the width), turned and larger. Score: 1 is the same picture, 0 has nothing in common.</summary>
	public readonly struct LiveOffset {
		public double X { get; }
		public double Y { get; }
		public double Degrees { get; }
		public double Zoom { get; }
		public double Score { get; }

		public LiveOffset(double x,double y,double degrees,double zoom,double score) {
			X=x;
			Y=y;
			Degrees=degrees;
			Zoom=zoom;
			Score=score;
		}

		public static LiveOffset None => new LiveOffset(0,0,0,1,0);
		public const string HintStill="Hold still...";

		private double Away => Math.Sqrt(X*X+Y*Y);

		///<summary>Each by its own limit: 1 and more is too far off.</summary>
		private double FarAside => Away/0.02;
		private double FarTurned => Math.Abs(Degrees)/2;
		private double FarInSize => Math.Abs(Zoom-1)/0.04;

		///<summary>They lie on each other, as well as a hand can hold a camera.</summary>
		public bool IsMet => Score>0.45 && FarAside<1 && FarTurned<1 && FarInSize<1;

		///<summary>What to do next, for whoever holds the camera: one sentence, for what is furthest off.</summary>
		public string GetHint() {
			if(IsMet) {
				return HintStill;
			}
			double most=Math.Max(FarInSize,Math.Max(FarAside,FarTurned));
			if(Score<0.3 || most<1) {
				return "Bring the teeth onto the faint picture";
			}
			if(most==FarInSize) {
				return Zoom>1 ? "A little closer" : "A little further away";
			}
			return most==FarAside ? "Nearly: move a little" : "Nearly: turn a little";
		}
	}

	///<summary>For one earlier photo. Look may run on any thread, one at a time.</summary>
	public sealed class LiveMatch {
		///<summary>So many looks one after the other have to find the two on each other: who only passes by takes no photo.</summary>
		public const int LooksToTake=3;
		///<summary>The hand is still: the live picture differs from the look before by less, in brightness, on average.</summary>
		private const double StillBelow=0.03;
		///<summary>From the end of one look to the next.</summary>
		public static readonly TimeSpan Interval=TimeSpan.FromMilliseconds(160);
		private readonly Field _fieldEarlier;
		private LiveOffset? _liveOffsetLast;
		private GrayPicture? _grayPictureLast;

		///<summary>Of the last look. The first one has none before it: not still.</summary>
		public bool IsStill { get; private set; }

		public LiveMatch(GrayPicture grayPictureEarlier) {
			_fieldEarlier=new Field(grayPictureEarlier);
		}

		///<summary>Begins where the last look ended, as a hand moves little in between; anew when that had nothing in common.</summary>
		public LiveOffset Look(GrayPicture grayPictureLive) {
			IsStill=_grayPictureLast!=null && GetDifference(_grayPictureLast,grayPictureLive)<StillBelow;
			_grayPictureLast=grayPictureLive;
			Field fieldLive=new Field(grayPictureLive);
			LiveOffset liveOffset=Climb(fieldLive,_liveOffsetLast??LiveOffset.None);
			if(liveOffset.IsMet) {
				liveOffset=GetBetterBeside(fieldLive,liveOffset);
			}
			_liveOffsetLast=liveOffset.Score>0.35 ? liveOffset : (LiveOffset?)null;
			return liveOffset;
		}

		///<summary>In brightness, 0 to 1, on average over what both show. 1 for pictures of another size: another camera mode.</summary>
		private static double GetDifference(GrayPicture grayPicture1,GrayPicture grayPicture2) {
			if(grayPicture1.Values.Length!=grayPicture2.Values.Length) {
				return 1;
			}
			double sum=0;
			int count=0;
			for(int i=0;i<grayPicture1.Values.Length;i++) {
				if(grayPicture1.Values[i]>=0 && grayPicture2.Values[i]>=0) {
					sum+=Math.Abs(grayPicture1.Values[i]-grayPicture2.Values[i]);
					count++;
				}
			}
			return count==0 ? 1 : sum/count;
		}

		///<summary>Teeth are alike: one tooth beside the right place the two agree well too, and from there no small step leads away. So before a photo is taken the places around are tried as well.</summary>
		private LiveOffset GetBetterBeside(Field fieldLive,LiveOffset liveOffset) {
			LiveOffset best=liveOffset;
			for(int j=-2;j<=2;j++) {
				for(int i=-9;i<=9;i++) {
					LiveOffset beside=Measure(fieldLive,liveOffset.X+i*0.02,liveOffset.Y+j*0.03,liveOffset.Degrees,liveOffset.Zoom);
					if(beside.Score>best.Score) {
						best=beside;
					}
				}
			}
			return Math.Abs(best.X-liveOffset.X)+Math.Abs(best.Y-liveOffset.Y)<0.03 ? liveOffset : Climb(fieldLive,best);
		}

		///<summary>From a place to the best one near it: each of the four (two ways each), then smaller steps.</summary>
		private LiveOffset Climb(Field fieldLive,LiveOffset liveOffset) {
			LiveOffset best=Measure(fieldLive,liveOffset.X,liveOffset.Y,liveOffset.Degrees,liveOffset.Zoom);
			double step=1;
			for(int i=0;i<40 && step>1/12d;i++) {
				bool isBetter=false;
				foreach(int way in new[] { 1,-1 }) {
					double s=way*step;
					foreach((double x,double y,double degrees,double zoom) in new[] { (0.04*s,0d,0d,0d),(0d,0.04*s,0d,0d),(0d,0d,3*s,0d),(0d,0d,0d,0.06*s) }) {
						LiveOffset next=Measure(fieldLive,best.X+x,best.Y+y,best.Degrees+degrees,best.Zoom*(1+zoom));
						if(next.Score>best.Score) {
							best=next;
							isBetter=true;
						}
					}
				}
				if(!isBetter) {
					step/=2;
				}
			}
			return best;
		}

		///<summary>How well the edges of the two agree, in place and direction, when the live picture is moved back by this. Light and color matter little so.</summary>
		private LiveOffset Measure(Field live,double x,double y,double degrees,double zoom) {
			Field earlier=_fieldEarlier;
			(double sin,double cos)=Math.SinCos(degrees*Math.PI/180);
			double sumBoth=0;
			double sumEarlier=0;
			double sumLive=0;
			int count=0;
			for(int j=1;j<earlier.Height-1;j++) {
				for(int i=1;i<earlier.Width-1;i++) {
					double dx=i-earlier.Width/2d-x*earlier.Width;
					double dy=j-earlier.Height/2d-y*earlier.Width;
					double u=(dx*cos+dy*sin)/zoom+live.Width/2d;
					double v=(dy*cos-dx*sin)/zoom+live.Height/2d;
					if(u<1 || v<1 || u>=live.Width-2 || v>=live.Height-2) {
						continue;
					}
					int k=(int)u;
					int l=(int)v;
					double a=u-k;
					double b=v-l;
					int p=l*live.Width+k;
					double w00=(1-a)*(1-b);
					double w10=a*(1-b);
					double w01=(1-a)*b;
					double w11=a*b;
					double edgeX=live.X[p]*w00+live.X[p+1]*w10+live.X[p+live.Width]*w01+live.X[p+live.Width+1]*w11;
					double edgeY=live.Y[p]*w00+live.Y[p+1]*w10+live.Y[p+live.Width]*w01+live.Y[p+live.Width+1]*w11;
					double turnedX=edgeX*cos-edgeY*sin;
					double turnedY=edgeX*sin+edgeY*cos;
					double earlierX=earlier.X[j*earlier.Width+i];
					double earlierY=earlier.Y[j*earlier.Width+i];
					sumBoth+=earlierX*turnedX+earlierY*turnedY;
					sumEarlier+=earlierX*earlierX+earlierY*earlierY;
					sumLive+=turnedX*turnedX+turnedY*turnedY;
					count++;
				}
			}
			//Two pictures that hardly overlap may agree by chance: below 60 percent it counts for less.
			double part=Math.Min(1,count/(double)((earlier.Width-2)*(earlier.Height-2))/0.6);
			return new LiveOffset(x,y,degrees,zoom,count==0 ? 0 : sumBoth/Math.Sqrt(sumEarlier*sumLive+1e-9)*part);
		}

		///<summary>The edges of a picture: their direction, and a strength in which a strong one counts little more than a middling one.</summary>
		private sealed class Field {
			public readonly float[] X;
			public readonly float[] Y;
			public readonly int Width;
			public readonly int Height;

			public Field(GrayPicture grayPicture) {
				Width=grayPicture.Width;
				Height=grayPicture.Height;
				X=new float[Width*Height];
				Y=new float[Width*Height];
				float[] arrayValues=Blur(Blur(grayPicture.Values,1),Width);
				double sum=0;
				int count=0;
				for(int j=1;j<Height-1;j++) {
					for(int i=1;i<Width-1;i++) {
						int p=j*Width+i;
						if(arrayValues[p-1]<0 || arrayValues[p+1]<0 || arrayValues[p-Width]<0 || arrayValues[p+Width]<0) {
							continue;//beside the picture
						}
						X[p]=arrayValues[p+1]-arrayValues[p-1];
						Y[p]=arrayValues[p+Width]-arrayValues[p-Width];
						sum+=Math.Sqrt(X[p]*X[p]+Y[p]*Y[p]);
						count++;
					}
				}
				double middling=sum/Math.Max(1,count)*1.5+1e-4;
				for(int p=0;p<X.Length;p++) {
					double strength=Math.Sqrt(X[p]*X[p]+Y[p]*Y[p]);
					float factor=(float)(strength/Math.Sqrt(strength*strength+middling*middling)/(strength+middling));
					X[p]*=factor;
					Y[p]*=factor;
				}
			}

			///<summary>One step along a row (1) or a column (the width): a quarter, a half, a quarter. What is beside the picture stays so.</summary>
			private float[] Blur(float[] arrayValues,int step) {
				float[] arrayBlurred=new float[arrayValues.Length];
				for(int j=0;j<Height;j++) {
					for(int i=0;i<Width;i++) {
						int p=j*Width+i;
						float before=(step==1 ? i>0 : j>0) ? arrayValues[p-step] : arrayValues[p];
						float after=(step==1 ? i<Width-1 : j<Height-1) ? arrayValues[p+step] : arrayValues[p];
						arrayBlurred[p]=before<0 || after<0 || arrayValues[p]<0 ? arrayValues[p] : (before+2*arrayValues[p]+after)/4;
					}
				}
				return arrayBlurred;
			}
		}
	}
}
