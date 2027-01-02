// Made-up answers for the windows Before and After and Share with Patient, and made-up drawings of teeth: no photo of a person, no database, no server.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OpenPmsDental.ImageShares;

namespace UiRefreshTests.ImageShares {
	internal sealed class FakeImageSharing:IImageSharing {
		public static readonly Size SizeBefore=new Size(800,600);
		public static readonly Size SizeAfter=new Size(900,600);
		///<summary>Where the same drawing lies in the after picture: a little smaller, turned and moved.</summary>
		public static readonly ComparisonFrame FrameBefore=new ComparisonFrame(0.5,0.5,0.8,0,false);
		public static readonly ComparisonFrame FrameAfter=new ComparisonFrame(0.52,0.47,0.62,4,false);

		public readonly List<(long patNum,List<ShareItem> listItems,bool isNotify,Guid key)> ListSaves=new List<(long,List<ShareItem>,bool,Guid)>();
		public readonly List<IReadOnlyList<MarkedPlace>> ListLinedUp=new List<IReadOnlyList<MarkedPlace>>();
		///<summary>Thrown by the next save, once.</summary>
		public Exception? ExceptionNext;
		///<summary>When set, LineUpAsync ends with this.</summary>
		public TaskCompletionSource<Comparison>? LineUpWaiting;
		public bool HasPictures=true;
		///<summary>Images that were cropped or turned meanwhile: each has another version, and a save that gives back the old one is refused.</summary>
		public readonly HashSet<long> HashSetChanged=new HashSet<long>();
		///<summary>The saves among ListSaves that were refused because an image had changed.</summary>
		public int CountRefused;
		///<summary>Every picture of a before and after that was asked for.</summary>
		public readonly List<long> ListPictures=new List<long>();
		///<summary>Those that don't come, as long as they are in here.</summary>
		public readonly HashSet<long> HashSetMissing=new HashSet<long>();
		///<summary>What ReadAsync answers.</summary>
		public BeforeAfterData? DataNow;
		///<summary>When set, a save ends with this.</summary>
		public TaskCompletionSource<bool>? SaveWaiting;
		private long _num=900;

		public static Comparison MakeComparison(long num=41,bool isSure=true,long setNum=0,string title="Your upper front tooth",long docNumBefore=58) {
			return new Comparison {
				ComparisonNum=num,Version="v1",State=isSure ? ComparisonState.Ready : ComparisonState.ToLookAt,SetNum=setNum,Title=title,StartAt=47,
				Before=new ComparisonSide(docNumBefore,"Before",new DateTime(2026,11,3,9,0,0),SizeBefore,FrameBefore) { SourceVersion="etag-"+docNumBefore },
				After=new ComparisonSide(docNumBefore+3,"After",new DateTime(2026,12,15,10,30,0),SizeAfter,FrameAfter) { SourceVersion="etag-"+(docNumBefore+3) },
				LinedUpBy=ComparisonLinedUpBy.Server,IsSure=isSure,Doubt=isSure ? ComparisonDoubt.None : ComparisonDoubt.AnotherAngle
			};
		}

		///<summary>As the server answers it now.</summary>
		private Comparison AsNow(Comparison comparison) {
			return comparison.With(x => {
				x.Before=x.Before.With(y => y.SourceVersion=GetSourceVersion(y.DocNum));
				x.After=x.After.With(y => y.SourceVersion=GetSourceVersion(y.DocNum));
			});
		}

		private string GetSourceVersion(long docNum) {
			return (HashSetChanged.Contains(docNum) ? "changed-" : "etag-")+docNum;
		}

		public static BeforeAfterData MakeData(params Comparison[] arrayComparisons) {
			return new BeforeAfterData(new SharePatient(912,"Ines Demo",47),new[] { new PortalReader(912,"Ines Demo",true,NoticeWay.Email) },arrayComparisons,Array.Empty<SharedImage>());
		}

		public static ShareRights AllRights => new ShareRights(true,true,true);

		public Task<Comparison> LineUpAsync(long patNum,long docNumBefore,long docNumAfter,IReadOnlyList<MarkedPlace> listMarkedPlaces,CancellationToken cancellationToken) {
			ListLinedUp.Add(listMarkedPlaces);
			if(LineUpWaiting!=null) {
				return LineUpWaiting.Task;
			}
			return Task.FromResult(AsNow(MakeComparison(0)).With(x => x.LinedUpBy=listMarkedPlaces.Count>0 ? ComparisonLinedUpBy.Points : ComparisonLinedUpBy.Server));
		}

		public Task<BeforeAfterData?> ReadAsync(long patNum,CancellationToken cancellationToken) {
			return Task.FromResult(DataNow);
		}

		public Task<Image> GetPictureAsync(long docNum,CancellationToken cancellationToken) {
			ListPictures.Add(docNum);
			if(!HasPictures || HashSetMissing.Contains(docNum)) {
				return Task.FromException<Image>(new InvalidOperationException("The server is not answering."));
			}
			return Task.FromResult<Image>(DrawSmile(isAfter:docNum%10==1));
		}

		public Task<(Image image,string sourceVersion)> GetForPatientAsync(ImageToShare imageToShare,CancellationToken cancellationToken) {
			if(!HasPictures) {
				return Task.FromException<(Image,string)>(new InvalidOperationException("The server is not answering."));
			}
			return Task.FromResult<(Image,string)>((imageToShare.Description.Contains("Smile") ? DrawSmile(true) : DrawXray(),"etag-"+imageToShare.DocNum+"-"+imageToShare.MountNum));
		}

		public async Task<SharesSaved> SaveAsync(long patNum,IReadOnlyList<ShareItem> listShareItems,bool isNotify,Guid idempotencyKey,CancellationToken cancellationToken) {
			ListSaves.Add((patNum,listShareItems.ToList(),isNotify,idempotencyKey));
			if(SaveWaiting!=null) {
				await SaveWaiting.Task;
			}
			if(ExceptionNext!=null) {
				Exception exception=ExceptionNext;
				ExceptionNext=null;
				throw exception;
			}
			if(listShareItems.Any(x => x.Comparison!=null && !AsNow(x.Comparison).Equals(x.Comparison))) {
				CountRefused++;
				throw new SourceChangedException("changed");
			}
			List<SharedImage> listShares=new List<SharedImage>();
			List<Comparison> listComparisons=new List<Comparison>();
			foreach(ShareItem shareItem in listShareItems) {
				Comparison? comparison=shareItem.Comparison;
				if(comparison!=null) {
					comparison=comparison.With(x => {
						x.ComparisonNum=x.ComparisonNum==0 ? ++_num : x.ComparisonNum;
						x.Version="v2";
					});
					listComparisons.Add(comparison);
				}
				if(shareItem.Do==ShareDo.Share) {
					listShares.Add(new SharedImage { ShareNum=++_num,ComparisonNum=comparison?.ComparisonNum??shareItem.ComparisonNum,DocNum=shareItem.DocNum,MountNum=shareItem.MountNum,
						DateTimeShared=new DateTime(2026,12,28,11,0,0),SharedBy="Fran Dummy" });
				}
				if(shareItem.Do==ShareDo.Stop) {
					listShares.Add(new SharedImage { ShareNum=shareItem.ShareNum,IsEnded=true });
				}
			}
			return new SharesSaved(listShares,listComparisons);
		}

		///<summary>A drawing of a smile. The after is the same drawing, seen from a little farther, turned and moved as FrameAfter says, in other light and with the chipped tooth whole.</summary>
		public static Bitmap DrawSmile(bool isAfter) {
			Size size=isAfter ? SizeAfter : SizeBefore;
			Bitmap bitmap=new Bitmap(size.Width,size.Height);
			using Graphics g=Graphics.FromImage(bitmap);
			g.SmoothingMode=SmoothingMode.AntiAlias;
			g.Clear(isAfter ? Color.FromArgb(232,196,168) : Color.FromArgb(214,172,140));
			//Drawn in the frame's own places: 1 wide, its middle at 0, and laid on the picture by the frame.
			ComparisonFrame frame=isAfter ? FrameAfter : FrameBefore;
			PointF[] arrayFrame={ new PointF(-0.5f,-0.5f),new PointF(0.5f,-0.5f),new PointF(-0.5f,0.5f) };
			PointF[] arrayPicture=arrayFrame.Select(x => { (double px,double py)=frame.ToPicture(x.X,x.Y,size); return new PointF((float)px,(float)py); }).ToArray();
			using Matrix matrix=new Matrix(new RectangleF(-0.5f,-0.5f,1,1),arrayPicture);
			g.MultiplyTransform(matrix);
			using Brush brushLips=new SolidBrush(Color.FromArgb(200,118,108));
			using Brush brushMouth=new SolidBrush(Color.FromArgb(92,42,42));
			using Brush brushTooth=new SolidBrush(isAfter ? Color.FromArgb(244,238,222) : Color.FromArgb(230,218,190));
			g.FillEllipse(brushLips,-0.42f,-0.2f,0.84f,0.42f);
			g.FillEllipse(brushMouth,-0.34f,-0.12f,0.68f,0.26f);
			for(int i=0;i<6;i++) {
				float x=-0.27f+i*0.09f;
				float height=i==2 || i==3 ? 0.15f : 0.12f;
				if(i==3 && !isAfter) {//the chipped corner
					g.FillPolygon(brushTooth,new[] { new PointF(x,-0.09f),new PointF(x+0.082f,-0.09f),new PointF(x+0.082f,0f),new PointF(x+0.03f,-0.09f+height),new PointF(x,-0.09f+height) });
					continue;
				}
				g.FillRectangle(brushTooth,x,-0.09f,0.082f,height);
			}
			return bitmap;
		}

		public static Bitmap DrawXray() {
			Bitmap bitmap=new Bitmap(800,600);
			using Graphics g=Graphics.FromImage(bitmap);
			g.SmoothingMode=SmoothingMode.AntiAlias;
			g.Clear(Color.FromArgb(28,28,28));
			for(int i=0;i<3;i++) {
				using Brush brushCrown=new SolidBrush(Color.FromArgb(200,200,200));
				using Brush brushRoot=new SolidBrush(Color.FromArgb(150,150,150));
				g.FillEllipse(brushCrown,80+i*230,90,190,180);
				g.FillPolygon(brushRoot,new[] { new PointF(100+i*230,220),new PointF(250+i*230,220),new PointF(205+i*230,520),new PointF(150+i*230,520) });
			}
			return bitmap;
		}
	}
}
