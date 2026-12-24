// The golden pictures (docs/develop/golden-pictures.md): made-up images, the settings of a document for each, and the picture the program makes of
// them for a claim or an e-mail, before any JPEG step. The files are in tests\GoldenPictures, one .json per picture, laid out for another program
// that must make the same pictures. Here: the images, the cases, the files, and the comparison. Synthetic images only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using ImagingCapture.Dicom;
using ImagingDeviceManager.Capture;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Tests.Golden {
	///<summary>One golden picture: an image, what is stored for its document, and which picture of it is meant.</summary>
	public sealed class GoldenCase {
		///<summary>The name of the .json and .png files.</summary>
		public string Name;
		///<summary>The image file, beside the .json.</summary>
		public string Source;
		///<summary>False: the picture of a claim. True, ordinary images only: the picture for an e-mail, a sheet or a report.</summary>
		public bool IsEmail;
		///<summary>The crop, rotation, flip and window as stored.</summary>
		public Document Document=new Document { FileName="",Description="",Note="",ToothNumbers="" };
		///<summary>The saved filters.</summary>
		public ImageAdjustSettings Filters=new ImageAdjustSettings();

		public bool IsDicom => Source.EndsWith(".dcm",StringComparison.Ordinal);
	}

	public static class GoldenPictures {
		///<summary>Set to the commit the program is built from, the tests write the files anew instead of comparing with them.</summary>
		public const string ENV_WRITE="OPMS_GOLDEN_PICTURES_COMMIT";

		///<summary>The commit when the files are to be written, else null.</summary>
		public static string GetCommitToWrite() {
			string commit=(Environment.GetEnvironmentVariable(ENV_WRITE)??"").Trim();
			return commit=="" ? null : commit;
		}

		///<summary>tests\GoldenPictures of the source tree above the test assembly.</summary>
		public static string GetFolder() {
			DirectoryInfo directoryInfo=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
			while(directoryInfo!=null) {
				if(File.Exists(Path.Combine(directoryInfo.FullName,"tests","ImagingCaptureTests","ImagingCaptureTests.csproj"))) {
					return Path.Combine(directoryInfo.FullName,"tests","GoldenPictures");
				}
				directoryInfo=directoryInfo.Parent;
			}
			throw new DirectoryNotFoundException("The source tree was not found above "+AppDomain.CurrentDomain.BaseDirectory);
		}

		#region Images
		///<summary>The sizes of the images for turning and flipping: even and odd each way.</summary>
		public static readonly Size[] ArraySizesTurn={ new Size(14,10),new Size(15,11),new Size(14,11),new Size(15,10) };

		///<summary>The grey of the turning images: another one for every pixel, so that a picture tells which pixel went where, or that none did (0).
		///</summary>
		public static int GetTurnGrey(Size size,int x,int y) {
			return 60+y*size.Width+x;
		}

		public static string GetTurnSource(Size size) {
			return "src-turn-"+size.Width+"x"+size.Height+".dcm";
		}

		///<summary>Every image, by its file name.</summary>
		public static Dictionary<string,Func<byte[]>> GetSources() {
			Dictionary<string,Func<byte[]>> dictSources=new Dictionary<string,Func<byte[]>>();
			foreach(Size size in ArraySizesTurn) {
				dictSources[GetTurnSource(size)]=() => MakeDicom(size.Width,size.Height,16,(x,y) => GetTurnGrey(size,x,y)*256);
			}
			//Ramps in both directions, over the whole range of their bits.
			dictSources["src-ramp16.dcm"]=() => MakeDicom(200,150,16,(x,y) => Ramp(x,y,200,150,65535));
			dictSources["src-ramp14.dcm"]=() => MakeDicom(200,150,14,(x,y) => Ramp(x,y,200,150,16383));
			dictSources["src-ramp12.dcm"]=() => MakeDicom(200,150,12,(x,y) => Ramp(x,y,200,150,4095));
			dictSources["src-check16.dcm"]=() => MakeDicom(160,121,16,(x,y) => (x/8+y/8)%2==0 ? 9000 : 52000);
			//A soft shape with noise over it, odd both ways.
			dictSources["src-noise16.dcm"]=() => { uint seed=12345; return MakeDicom(161,121,16,(x,y) => Shape(x,y,161,121)*200+Next(ref seed)%9000); };
			dictSources["src-noise12.dcm"]=() => { uint seed=54321; return MakeDicom(160,120,12,(x,y) => Shape(x,y,160,120)*13+Next(ref seed)%600); };
			dictSources["src-grey8.png"]=() => { uint seed=777; return MakePng(160,120,true,(x,y,c) => Shape(x,y,160,120)*200/256+Next(ref seed)%30+10); };
			dictSources["src-colour8.png"]=() => {
				uint seed=999;
				return MakePng(121,90,false,(x,y,c) => (c==0 ? 255-x*2 : c==1 ? Shape(x,y,121,90)*220/256 : y*2+40)/2+60+Next(ref seed)%20);
			};
			return dictSources;
		}

		private static int Ramp(int x,int y,int width,int height,int max) {
			return (int)(((long)x*3*(height-1)+(long)y*(width-1))*max/(4L*(width-1)*(height-1)));
		}

		///<summary>0 to 255: light in the middle, darker outwards, with a hard edge.</summary>
		private static int Shape(int x,int y,int width,int height) {
			int dx=(2*x-width)*100/width;
			int dy=(2*y-height)*100/height;
			int distance=dx*dx+dy*dy;//0 in the middle, 10000 at an edge
			return distance>7000 ? 25 : 255-distance/50;
		}

		///<summary>The next number of a fixed row (a linear congruential generator), the same everywhere.</summary>
		private static int Next(ref uint seed) {
			seed=unchecked(seed*1664525u+1013904223u);
			return (int)(seed>>17);
		}

		///<summary>A DICOM file as the X-ray session writes it, with no time or number in it that differs from one run to the next.</summary>
		private static byte[] MakeDicom(int width,int height,int bits,Func<int,int,int> funcSample) {
			ushort[] arrayPixels=new ushort[width*height];
			for(int y=0;y<height;y++) {
				for(int x=0;x<width;x++) {
					arrayPixels[y*width+x]=(ushort)Math.Max(0,Math.Min((1<<bits)-1,funcSample(x,y)));
				}
			}
			DateTime dateTime=new DateTime(2026,1,2,3,4,5);
			DicomWriteResult dicomWriteResult=DicomIntraOralWriter.Write(new DicomIntraOralImage {
				Width=width,Height=height,Pixels=arrayPixels,XDpi=1270,YDpi=1270,PixelFlavor=AcquiredImage.PixelFlavorChocolate,EffectiveBits=bits,
				Target=new IntraOralTarget { HasMountSlot=true,ToothNumbers="3",DegreesRotated=0 },InstanceNumber=1,
				StudyInstanceUid="1.2.3.4.1",SeriesInstanceUid="1.2.3.4.2",SopInstanceUid="1.2.3.4.3",StudyDateTime=dateTime,ReceivedAt=dateTime,CreatedAt=dateTime,
			});
			Assert.IsTrue(dicomWriteResult.IsWritten,dicomWriteResult.Error);
			Assert.AreEqual(bits==12 ? 12 : 16,dicomWriteResult.BitsStored,"Bits Stored");
			return dicomWriteResult.Bytes;
		}

		///<summary>An 8-bit PNG as the program writes one, grey or in colour (channels B, G, R).</summary>
		private static byte[] MakePng(int width,int height,bool isGrey,Func<int,int,int,int> funcSample) {
			int channels=isGrey ? 1 : 3;
			byte[] arrayPixels=new byte[width*height*channels];
			for(int i=0;i<arrayPixels.Length;i++) {
				arrayPixels[i]=(byte)Math.Max(0,Math.Min(255,funcSample(i/channels%width,i/channels/width,i%channels)));
			}
			return ImagingCapture.Save.PngEncoder.Encode(width,height,arrayPixels,isGrey,96,96);
		}
		#endregion Images

		#region Cases
		private static void Add(List<GoldenCase> listCases,string name,string source,Action<Document> actionDocument=null,Action<ImageAdjustSettings> actionFilters=null,
			bool isEmail=false)
		{
			GoldenCase goldenCase=new GoldenCase { Name=name,Source=source,IsEmail=isEmail };
			actionDocument?.Invoke(goldenCase.Document);
			actionFilters?.Invoke(goldenCase.Filters);
			listCases.Add(goldenCase);
		}

		private static void SetWindow(Document document,int min,int max) {
			document.WindowingMin=min;
			document.WindowingMax=max;
		}

		private static void SetCrop(Document document,int x,int y,int width,int height,bool isOld=false) {
			document.CropX=x;
			document.CropY=y;
			document.CropW=width;
			document.CropH=height;
			document.IsCropOld=isOld;
		}

		private static void SetTurn(Document document,float degrees,bool isFlipped) {
			document.DegreesRotated=degrees;
			document.IsFlipped=isFlipped;
		}

		private static void SetAll(ImageAdjustSettings settings) {
			settings.Gamma=1.3;
			settings.Sharpen=50;
			settings.Smooth=ImageSmooth.Low;
			settings.IsAutoContrast=true;
			settings.IsInverted=true;
		}

		///<summary>The filters, each alone and all together, with the name of each.</summary>
		private static List<KeyValuePair<string,Action<ImageAdjustSettings>>> GetFilters() {
			List<KeyValuePair<string,Action<ImageAdjustSettings>>> listFilters=new List<KeyValuePair<string,Action<ImageAdjustSettings>>>();
			void AddFilter(string name,Action<ImageAdjustSettings> action) {
				listFilters.Add(new KeyValuePair<string,Action<ImageAdjustSettings>>(name,action));
			}
			AddFilter("gamma-1.6",x => x.Gamma=1.6);
			AddFilter("gamma-0.6",x => x.Gamma=0.6);
			AddFilter("sharpen-40",x => x.Sharpen=40);
			AddFilter("sharpen-100",x => x.Sharpen=100);
			AddFilter("smooth-1",x => x.Smooth=ImageSmooth.Low);
			AddFilter("smooth-2",x => x.Smooth=ImageSmooth.High);
			AddFilter("autocontrast",x => x.IsAutoContrast=true);
			AddFilter("inverted",x => x.IsInverted=true);
			AddFilter("all",SetAll);
			return listFilters;
		}

		public static List<GoldenCase> GetCases() {
			List<GoldenCase> listCases=new List<GoldenCase>();
			//1. Every quarter turn, with and without flip, of even and odd sizes; every pixel has its own grey.
			foreach(Size size in ArraySizesTurn) {
				foreach(int degrees in new[] { 0,90,180,270 }) {
					foreach(bool isFlipped in new[] { false,true }) {
						Add(listCases,GetTurnName(size,degrees,isFlipped),GetTurnSource(size),x => SetTurn(x,degrees,isFlipped));
					}
				}
			}
			//2. The crop of a version before 21.4, from the upper left corner of the image as it is stored.
			foreach(int degrees in new[] { 0,90,180,270 }) {
				foreach(bool isFlipped in new[] { false,true }) {
					Add(listCases,"cropold-"+degrees+(isFlipped ? "-flip" : ""),"src-ramp16.dcm",x => { SetTurn(x,degrees,isFlipped); SetCrop(x,30,20,90,50,isOld:true); });
				}
			}
			Add(listCases,"cropold-90-flip-odd","src-noise16.dcm",x => { SetTurn(x,90,true); SetCrop(x,31,20,71,43,isOld:true); });
			Add(listCases,"cropold-30","src-ramp16.dcm",x => { SetTurn(x,30,false); SetCrop(x,30,20,90,50,isOld:true); });
			//3. DICOM: no settings, and windows.
			foreach(string source in new[] { "ramp16","ramp14","ramp12","check16","noise16","noise12" }) {
				Add(listCases,"none-"+source,"src-"+source+".dcm");
			}
			foreach(string source in new[] { "ramp16","ramp12" }) {
				foreach(int[] arrayWindow in new[] { new[] { 0,255 },new[] { 50,200 },new[] { 800,3200 },new[] { 0,4095 },new[] { 40,0 },new[] { 100,100 },new[] { 200,50 },
					new[] { 50,300 } })
				{
					Add(listCases,"window-"+arrayWindow[0]+"-"+arrayWindow[1]+"-"+source,"src-"+source+".dcm",x => SetWindow(x,arrayWindow[0],arrayWindow[1]));
				}
			}
			//4. DICOM: other angles and crops.
			Add(listCases,"angle-30","src-check16.dcm",x => SetTurn(x,30,false));
			Add(listCases,"angle-352.5-flip","src-noise16.dcm",x => SetTurn(x,352.5f,true));
			Add(listCases,"crop-even","src-ramp16.dcm",x => SetCrop(x,10,-5,80,60));
			Add(listCases,"crop-odd","src-noise16.dcm",x => SetCrop(x,-7,9,81,61));
			Add(listCases,"crop-beyond-the-edge","src-ramp16.dcm",x => SetCrop(x,70,40,100,90));
			Add(listCases,"crop-90","src-ramp16.dcm",x => { SetTurn(x,90,false); SetCrop(x,10,-5,60,80); });
			Add(listCases,"crop-270-flip-window","src-check16.dcm",x => { SetTurn(x,270,true); SetCrop(x,5,12,61,80); SetWindow(x,20,220); });
			Add(listCases,"crop-15-flip","src-check16.dcm",x => { SetTurn(x,15,true); SetCrop(x,3,-4,90,70); });
			//5. DICOM: the filters.
			foreach(KeyValuePair<string,Action<ImageAdjustSettings>> filter in GetFilters()) {
				Add(listCases,"filter-"+filter.Key+"-noise16","src-noise16.dcm",null,filter.Value);
			}
			Add(listCases,"filter-autocontrast-ramp16","src-ramp16.dcm",null,x => x.IsAutoContrast=true);
			Add(listCases,"filter-all-window-noise12","src-noise12.dcm",x => SetWindow(x,50,200),SetAll);
			Add(listCases,"filter-all-window-crop-90-flip","src-noise16.dcm",x => { SetWindow(x,30,230); SetTurn(x,90,true); SetCrop(x,6,3,70,90); },SetAll);
			//6. Ordinary images, for a claim and for an e-mail.
			foreach(bool isEmail in new[] { false,true }) {
				string use=isEmail ? "email-" : "claim-";
				Add(listCases,use+"none-grey8","src-grey8.png",null,null,isEmail);
				foreach(int[] arrayWindow in new[] { new[] { 0,300 },new[] { 50,300 },new[] { 50,200 },new[] { 0,255 },new[] { 40,0 },new[] { 100,100 } }) {
					Add(listCases,use+"window-"+arrayWindow[0]+"-"+arrayWindow[1]+"-grey8","src-grey8.png",x => SetWindow(x,arrayWindow[0],arrayWindow[1]),null,isEmail);
				}
				Add(listCases,use+"window-30-180-colour8","src-colour8.png",x => SetWindow(x,30,180),null,isEmail);
				Add(listCases,use+"flip-90-colour8","src-colour8.png",x => SetTurn(x,90,true),null,isEmail);
				Add(listCases,use+"window-crop-20-flip-colour8","src-colour8.png",x => { SetWindow(x,30,180); SetTurn(x,20,true); SetCrop(x,4,-6,70,50); },null,isEmail);
				Add(listCases,use+"cropold-90-flip-grey8","src-grey8.png",x => { SetTurn(x,90,true); SetCrop(x,30,20,70,40,isOld:true); },null,isEmail);
				Add(listCases,use+"filter-all-window-grey8","src-grey8.png",x => SetWindow(x,50,200),SetAll,isEmail);
				Add(listCases,use+"filter-all-colour8","src-colour8.png",null,SetAll,isEmail);
			}
			foreach(KeyValuePair<string,Action<ImageAdjustSettings>> filter in GetFilters().Where(x => x.Key!="all")) {
				Add(listCases,"claim-filter-"+filter.Key+"-colour8","src-colour8.png",null,filter.Value);
			}
			Add(listCases,"claim-filter-inverted-window-0-300-grey8","src-grey8.png",x => SetWindow(x,0,300),x => x.IsInverted=true);
			Assert.AreEqual(listCases.Count,listCases.Select(x => x.Name).Distinct().Count(),"Every case has its own name.");
			return listCases;
		}

		public static string GetTurnName(Size size,int degrees,bool isFlipped) {
			return "turn-"+size.Width+"x"+size.Height+"-"+degrees+(isFlipped ? "-flip" : "");
		}
		#endregion Cases

		#region Files
		///<summary>The case as its .json file says it: the settings under their column names, only those that are not neutral.</summary>
		public static string GetJson(GoldenCase goldenCase,string commit) {
			List<string> listLines=new List<string> { Quote("Source")+": "+Quote(goldenCase.Source) };
			void AddNumber(string name,double value,double neutral) {
				if(value!=neutral) {
					listLines.Add(Quote(name)+": "+value.ToString("0.####",CultureInfo.InvariantCulture));
				}
			}
			void AddFlag(string name,bool value) {
				if(value) {
					listLines.Add(Quote(name)+": true");
				}
			}
			if(goldenCase.IsEmail) {
				listLines.Add(Quote("Use")+": "+Quote("Email"));
			}
			AddNumber("CropX",goldenCase.Document.CropX,0);
			AddNumber("CropY",goldenCase.Document.CropY,0);
			AddNumber("CropW",goldenCase.Document.CropW,0);
			AddNumber("CropH",goldenCase.Document.CropH,0);
			AddFlag("IsCropOld",goldenCase.Document.IsCropOld);
			AddNumber("DegreesRotated",goldenCase.Document.DegreesRotated,0);
			AddFlag("IsFlipped",goldenCase.Document.IsFlipped);
			AddNumber("WindowingMin",goldenCase.Document.WindowingMin,0);
			AddNumber("WindowingMax",goldenCase.Document.WindowingMax,0);
			AddNumber("Gamma",goldenCase.Filters.Gamma,1);
			AddNumber("Sharpen",goldenCase.Filters.Sharpen,0);
			AddNumber("Smooth",(int)goldenCase.Filters.Smooth,0);
			AddFlag("IsAutoContrast",goldenCase.Filters.IsAutoContrast);
			AddFlag("IsInverted",goldenCase.Filters.IsInverted);
			//What another renderer may do otherwise. GDI+ takes a picture flipped at 0 or 90 degrees one pixel aside from every other, or not, by its size (golden-pictures.md, "By the size").
			if(goldenCase.Document.IsFlipped && (goldenCase.Document.DegreesRotated==0 || goldenCase.Document.DegreesRotated==90)
				&& IsEdge(GetSourceSize(goldenCase.Source)))
			{
				AddNumber("ShiftX",1,0);
				AddNumber("ShiftY",goldenCase.Document.DegreesRotated==90 ? 1 : 0,0);
			}
			//At any other angle another renderer blends and ends the picture a little otherwise. For its test only: the program's own is exact for all.
			if(goldenCase.Document.DegreesRotated%90!=0) {
				AddNumber("GreyTolerance",2,0);
				AddFlag("IsOutlineFree",true);
			}
			listLines.Add(Quote("ProgramCommit")+": "+Quote(commit));
			return "{\n  "+string.Join(",\n  ",listLines)+"\n}\n";
		}

		private static readonly Dictionary<string,Size> _dictSizes=new Dictionary<string,Size>();

		private static Size GetSourceSize(string source) {
			if(!_dictSizes.TryGetValue(source,out Size size)) {
				using(MemoryStream memoryStream=new MemoryStream(GetSources()[source]())) {
					if(source.EndsWith(".dcm",StringComparison.Ordinal)) {
						BitmapDicom bitmapDicom=DicomHelper.GetFromStream(memoryStream);
						size=new Size(bitmapDicom.Width,bitmapDicom.Height);
					}
					else {
						using(Bitmap bitmap=new Bitmap(memoryStream)) {
							size=bitmap.Size;
						}
					}
				}
				_dictSizes[source]=size;
			}
			return size;
		}

		///<summary>What GDI+ does with an image of this size when it is flipped, told by the program itself: true for "edge", false for "middle"
		///(golden-pictures.md).</summary>
		private static bool IsEdge(Size size) {
			using(Bitmap bitmap=new Bitmap(size.Width,size.Height))
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.Clear(Color.Black);
				int xMark=size.Width/2;
				g.FillRectangle(Brushes.White,xMark,0,1,size.Height);
				using(Bitmap bitmapFlipped=ImageHelper.ApplyDocumentSettingsToImage(new Document { IsFlipped=true },bitmap,ImageSettingFlags.FLIP)) {
					int xMiddle=2*(size.Width/2)-xMark;//where the marked column is with "middle"
					bool isMiddle=bitmapFlipped.GetPixel(xMiddle,size.Height/2).R>128;
					Assert.AreNotEqual(isMiddle,bitmapFlipped.GetPixel(xMiddle-1,size.Height/2).R>128,"One of the two for "+size);
					return !isMiddle;
				}
			}
		}

		private static string Quote(string text) {
			return "\""+text+"\"";
		}

		///<summary>The commit an existing .json names.</summary>
		public static string ReadCommit(string pathJson) {
			string text=File.ReadAllText(pathJson);
			string key=Quote("ProgramCommit")+": \"";
			int idx=text.IndexOf(key,StringComparison.Ordinal);
			Assert.IsTrue(idx>0,"No ProgramCommit in "+Path.GetFileName(pathJson));
			return text.Substring(idx+key.Length,text.IndexOf('"',idx+key.Length)-idx-key.Length);
		}

		///<summary>Compares the program's picture of each case with its file, or writes the files. funcPicture makes the picture from the case and the
		///bytes of its image.</summary>
		public static void CompareOrWrite(IEnumerable<GoldenCase> cases,Func<GoldenCase,byte[],Bitmap> funcPicture) {
			string folder=GetFolder();
			string commit=GetCommitToWrite();
			List<string> listFailures=new List<string>();
			foreach(GoldenCase goldenCase in cases) {
				string pathJson=Path.Combine(folder,goldenCase.Name+".json");
				string pathPicture=Path.Combine(folder,goldenCase.Name+".png");
				string pathSource=Path.Combine(folder,goldenCase.Source);
				if(commit!=null) {
					Directory.CreateDirectory(folder);
					File.WriteAllBytes(pathSource,GetSources()[goldenCase.Source]());
				}
				using(Bitmap bitmap=funcPicture(goldenCase,File.ReadAllBytes(pathSource))) {
					Assert.IsNotNull(bitmap,goldenCase.Name);
					if(commit!=null) {
						bitmap.SetResolution(96,96);//the file does not depend on the screen
						bitmap.Save(pathPicture,ImageFormat.Png);
						File.WriteAllText(pathJson,GetJson(goldenCase,commit),new UTF8Encoding(false));
					}
					if(File.ReadAllText(pathJson)!=GetJson(goldenCase,ReadCommit(pathJson))) {
						listFailures.Add(goldenCase.Name+": the .json is not the case.");
					}
					using(Bitmap bitmapGolden=new Bitmap(pathPicture)) {
						string difference=GetDifference(bitmapGolden,bitmap);
						if(difference!="") {
							listFailures.Add(goldenCase.Name+": "+difference);
						}
					}
				}
			}
			Assert.AreEqual(0,listFailures.Count,string.Join("\r\n",listFailures));
		}

		///<summary>"" when both have the same size and the same red, green, blue and alpha in every pixel.</summary>
		public static string GetDifference(Bitmap bitmapGolden,Bitmap bitmap) {
			if(bitmapGolden.Size!=bitmap.Size) {
				return "the size is "+bitmap.Size+", not "+bitmapGolden.Size;
			}
			byte[] arrayGolden=GetBytes(bitmapGolden);
			byte[] arrayBytes=GetBytes(bitmap);
			int count=0;
			string first="";
			for(int i=0;i<arrayBytes.Length;i+=4) {
				if(arrayBytes[i]==arrayGolden[i] && arrayBytes[i+1]==arrayGolden[i+1] && arrayBytes[i+2]==arrayGolden[i+2] && arrayBytes[i+3]==arrayGolden[i+3]) {
					continue;
				}
				count++;
				if(first=="") {
					first="first at "+i/4%bitmap.Width+","+i/4/bitmap.Width+": BGRA "+string.Join(" ",arrayBytes.Skip(i).Take(4))+", not "+string.Join(" ",arrayGolden.Skip(i).Take(4));
				}
			}
			return count==0 ? "" : count+" pixels differ, "+first;
		}

		private static byte[] GetBytes(Bitmap bitmap) {
			BitmapData bitmapData=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
			try {
				byte[] arrayBytes=new byte[bitmap.Width*bitmap.Height*4];
				for(int y=0;y<bitmap.Height;y++) {
					Marshal.Copy(IntPtr.Add(bitmapData.Scan0,y*bitmapData.Stride),arrayBytes,y*bitmap.Width*4,bitmap.Width*4);
				}
				return arrayBytes;
			}
			finally {
				bitmap.UnlockBits(bitmapData);
			}
		}
		#endregion Files
	}
}
