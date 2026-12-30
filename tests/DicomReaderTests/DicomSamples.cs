// Sample files for whoever writes another reader of the X-rays this program stores or imports, as the OpenPMS API's: a small DICOM file of each kind, with a made-up
// picture, and beside it the 8-bit picture that this program makes of it for a claim (ClaimAttachDicom.Render), through a stored window, cropped, turned, flipped and
// with the filters of Enhance. Opt-in: OPMS_DICOM_SAMPLE_SET names the folder; samples.tsv there says what each picture is. Without it the tests here check that
// every file can be read and that the set is the same each time it is made. No patient image.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using ImagingCapture.Dicom;
using ImagingDeviceManager.Capture;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using static DicomReaderTests.SyntheticDicom;

namespace DicomReaderTests {
	///<summary>One file of the set.</summary>
	internal sealed class DicomSample {
		public string Name="";
		///<summary>Whose: "capture" for a file this program writes, "import" for one it only reads.</summary>
		public string Source="";
		public string Kind="";
		public byte[] Bytes=Array.Empty<byte>();
	}

	///<summary>What a document's row says of its image.</summary>
	internal sealed class DicomSampleView {
		public string Name="";
		public Document Document=new Document { WindowingMin=0,WindowingMax=255 };
		public ImageAdjustSettings? Settings;
	}

	internal static class DicomSampleSet {
		public const int Width=200;
		public const int Height=160;

		#region The picture
		///<summary>0 to 65535, white is high: a smooth wedge above, a wedge of ten steps below it, a disc, a dark rectangle with a fine grid, a letter F, a little noise, and a white square with a
		///black one in it in the upper left corner. So a turn, a flip, a crop, an inversion and a filter each show.</summary>
		public static ushort Sample16(int x,int y) {
			if(x<16 && y<16) {
				return (ushort)(x>=5 && x<11 && y>=5 && y<11 ? 0 : 65535);
			}
			double value=15000+y*40+((x*7919+y*104729)%997-498)*1.5;
			if(y>=20 && y<42) {
				value=x*65535.0/(Width-1);
			}
			else if(y>=46 && y<68) {
				value=3000+x/20*6700;
			}
			else if((x-45)*(x-45)+(y-115)*(y-115)<27*27) {
				value=47000-((x-45)*(x-45)+(y-115)*(y-115))*12;
			}
			else if(x>=88 && x<138 && y>=90 && y<140) {
				value=(x/3+y/3)%2==0 ? 6000 : 9000;//fine: smoothing and sharpening change it
			}
			else if((x>=155 && x<163 && y>=86 && y<146) || (y>=86 && y<94 && x>=155 && x<190) || (y>=110 && y<118 && x>=155 && x<180)) {
				value=58000;
			}
			return (ushort)Math.Max(0,Math.Min(65535,value));
		}

		///<summary>The picture in so many bits.</summary>
		public static ushort[] Samples(int bits) {
			ushort[] arraySamples=new ushort[Width*Height];
			for(int y=0;y<Height;y++) {
				for(int x=0;x<Width;x++) {
					arraySamples[y*Width+x]=(ushort)(Sample16(x,y)>>(16-bits));
				}
			}
			return arraySamples;
		}

		private static byte[] Samples8() {
			return Samples(8).Select(x => (byte)x).ToArray();
		}

		///<summary>Stored the other way round, as MONOCHROME1 means it: 0 is white.</summary>
		private static ushort[] Reversed(int bits) {
			return Samples(bits).Select(x => (ushort)((1<<bits)-1-x)).ToArray();
		}

		///<summary>Interleaved red, green and blue: the picture with a tint that differs from left to right.</summary>
		private static byte[] SamplesRgb() {
			byte[] arrayGray=Samples8();
			byte[] arrayRgb=new byte[arrayGray.Length*3];
			for(int i=0;i<arrayGray.Length;i++) {
				int x=i%Width;
				arrayRgb[3*i]=(byte)(arrayGray[i]*(Width-x/2)/Width);
				arrayRgb[3*i+1]=arrayGray[i];
				arrayRgb[3*i+2]=(byte)(arrayGray[i]*(Width/2+x/2)/Width);
			}
			return arrayRgb;
		}

		///<summary>PS3.3 C.7.6.3.1.2.</summary>
		private static byte[] ToYbrFull(byte[] arrayRgb) {
			byte[] arrayYbr=new byte[arrayRgb.Length];
			static byte Clamp(double value) => (byte)Math.Max(0,Math.Min(255,Math.Round(value)));
			for(int i=0;i<arrayRgb.Length;i+=3) {
				double r=arrayRgb[i],g=arrayRgb[i+1],b=arrayRgb[i+2];
				arrayYbr[i]=Clamp(0.299*r+0.587*g+0.114*b);
				arrayYbr[i+1]=Clamp(-0.168736*r-0.331264*g+0.5*b+128);
				arrayYbr[i+2]=Clamp(0.5*r-0.418688*g-0.081312*b+128);
			}
			return arrayYbr;
		}
		#endregion The picture

		#region The files
		private static DicomIntraOralImage CaptureImage(int bits,int? effectiveBits) {
			return new DicomIntraOralImage { Width=Width,Height=Height,Pixels=Samples(bits),XDpi=1270,YDpi=1270,PixelFlavor=AcquiredImage.PixelFlavorChocolate,EffectiveBits=effectiveBits,
				Target=new IntraOralTarget { HasMountSlot=true,ToothNumbers="8,9" },StudyInstanceUid=DicomUid.FromName("sample-study"),SeriesInstanceUid=DicomUid.FromName("sample-series"),
				SopInstanceUid=DicomUid.FromName("sample-"+bits),ReceivedAt=new DateTime(2026,12,30,9,30,0),CreatedAt=new DateTime(2026,12,30,9,30,1) };
		}

		private static byte[] Written(DicomWriteResult result) {
			Assert.IsTrue(result.IsWritten,result.Error);
			return result.Bytes;
		}

		private static SynImage Gray(int bitsAllocated,int bitsStored,byte[] pixelBytes,string photometric="MONOCHROME2") {
			return new SynImage { Rows=Height,Columns=Width,BitsAllocated=(ushort)bitsAllocated,BitsStored=(ushort)bitsStored,HighBit=(ushort)(bitsStored-1),Photometric=photometric,PixelBytes=pixelBytes,
				PixelVr=bitsAllocated==8 ? "OB" : "OW" };
		}

		private static SynImage Color(byte[] pixelBytes,string photometric,int planarConfiguration) {
			SynImage synImage=Gray(8,8,pixelBytes,photometric);
			synImage.SamplesPerPixel=3;
			synImage.PlanarConfiguration=(ushort)planarConfiguration;
			return synImage;
		}

		private static SynImage Encapsulated(SynImage synImage,byte[] bytesFrame) {
			synImage.PixelElement=SyntheticDicom.Encapsulated(null,bytesFrame);
			return synImage;
		}

		///<summary>What this program writes for a new X-ray.</summary>
		private static IEnumerable<DicomSample> GetCaptured() {
			foreach((int bits,int? effectiveBits,string kind) in new (int,int?,string)[] { (16,null,"16 bits stored"),(12,12,"12 bits stored"),(14,14,"a 14-bit sensor: 16 bits stored, values to 16383") }) {
				yield return new DicomSample { Name="capture-intraoral-"+bits,Source="capture",Kind="Digital Intra-Oral X-Ray for presentation, "+kind,Bytes=Written(DicomIntraOralWriter.Write(CaptureImage(bits,effectiveBits))) };
			}
		}

		///<summary>What it reads in files that come from elsewhere.</summary>
		private static IEnumerable<DicomSample> GetImported() {
			static DicomSample Sample(string name,string kind,byte[] bytes) => new DicomSample { Name="import-"+name,Source="import",Kind=kind,Bytes=bytes };
			byte[] words16=Words(Samples(16));
			yield return Sample("explicit-8","8 bits",MakeFileIn(Gray(8,8,Samples8()),ExplicitVrLittleEndian));
			yield return Sample("explicit-10","10 bits stored in 16",MakeFileIn(Gray(16,10,Words(Samples(10))),ExplicitVrLittleEndian));
			SynImage synImagePanoramic=Gray(16,14,Words(Samples(14)));
			synImagePanoramic.ListExtra.Add(Text(0x0028,0x1050,"DS","8192"));
			synImagePanoramic.ListExtra.Add(Text(0x0028,0x1051,"DS","16384"));
			yield return Sample("explicit-14","14 bits stored in 16, as panoramic units export; the window in the file is not used",MakeFileIn(synImagePanoramic,ExplicitVrLittleEndian));
			yield return Sample("explicit-mono1-12","MONOCHROME1, 12 bits stored",MakeFileIn(Gray(16,12,Words(Reversed(12)),"MONOCHROME1"),ExplicitVrLittleEndian));
			yield return Sample("explicit-mono1-16","MONOCHROME1, 16 bits stored",MakeFileIn(Gray(16,16,Words(Reversed(16)),"MONOCHROME1"),ExplicitVrLittleEndian));
			SynImage synImageHighBit=Gray(16,12,Words(Samples(12).Select(x => (ushort)(x<<4)).ToArray()));
			synImageHighBit.HighBit=15;
			yield return Sample("explicit-12-highbit15","12 bits stored at the top of 16 (High Bit 15)",MakeFileIn(synImageHighBit,ExplicitVrLittleEndian));
			SynImage synImageSigned=Gray(16,16,Words(Samples(16).Select(x => unchecked((ushort)(x-32768))).ToArray()));
			synImageSigned.PixelRepresentation=1;
			synImageSigned.ListExtra.Add(Text(0x0028,0x1052,"DS","-1024"));
			synImageSigned.ListExtra.Add(Text(0x0028,0x1053,"DS","1"));
			yield return Sample("explicit-signed-16","signed, 16 bits; the rescale in the file is not used",MakeFileIn(synImageSigned,ExplicitVrLittleEndian));
			SynImage synImageFrames=Gray(16,16,words16.Concat(new byte[words16.Length]).ToArray());
			synImageFrames.NumberOfFrames="2";
			yield return Sample("explicit-two-frames","two frames, of which the first is shown",MakeFileIn(synImageFrames,ExplicitVrLittleEndian));
			yield return Sample("implicit-16","16 bits",MakeFileIn(Gray(16,16,words16),ImplicitVrLittleEndian));
			yield return Sample("bigendian-16","16 bits, retired",MakeFileIn(Gray(16,16,words16),ExplicitVrBigEndian));
			yield return Sample("deflated-16","16 bits",MakeFileIn(Gray(16,16,words16),DeflatedExplicitVrLittleEndian));
			yield return Sample("no-preamble-16","16 bits; File Meta Information without preamble and prefix",MakeFileIn(Gray(16,16,words16),ExplicitVrLittleEndian,SynLayout.MetaWithoutPreamble));
			yield return Sample("dataset-only-16","16 bits; no header at all",MakeFileIn(Gray(16,16,words16),ImplicitVrLittleEndian,SynLayout.DatasetOnly));
			yield return Sample("rle-16","16 bits, RLE Lossless",MakeFileIn(Encapsulated(Gray(16,16,words16),RleFrame(words16,Height,Width,1,2,0)),RleLossless));
			yield return Sample("rle-8","8 bits, RLE Lossless",MakeFileIn(Encapsulated(Gray(8,8,Samples8()),RleFrame(Samples8(),Height,Width,1,1,0)),RleLossless));
			yield return Sample("encapsulated-16","16 bits, Encapsulated Uncompressed",MakeFileIn(Encapsulated(Gray(16,16,words16),words16),EncapsulatedUncompressed));
			yield return Sample("jpeg-8","8 bits, JPEG Baseline",MakeFileIn(Encapsulated(Gray(8,8,Samples8()),JpegGray(Samples8(),Width,Height,95)),JpegBaseline));
			yield return Sample("jpeg-color","colour, JPEG Baseline",MakeFileIn(Encapsulated(Color(Samples8(),"YBR_FULL_422",0),JpegRgb(SamplesRgb(),Width,Height,95)),JpegBaseline));
			yield return Sample("rgb-interleaved","colour, shown grey",MakeFileIn(Color(SamplesRgb(),"RGB",0),ExplicitVrLittleEndian));
			yield return Sample("rgb-planar","colour by planes, shown grey",MakeFileIn(Color(ReaderCases.ToPlanar(SamplesRgb(),3),"RGB",1),ExplicitVrLittleEndian));
			yield return Sample("ybr-full","colour, shown grey",MakeFileIn(Color(ToYbrFull(SamplesRgb()),"YBR_FULL",0),ExplicitVrLittleEndian));
			SynImage synImagePalette=Gray(8,8,Samples8(),"PALETTE COLOR");
			ReaderCases.AddPalette(synImagePalette,256,0,16,(color,index) => index*(color==0 ? 200 : color==1 ? 257 : 150));
			yield return Sample("palette-8","colour table of 16 bits, shown grey",MakeFileIn(synImagePalette,ExplicitVrLittleEndian));
		}

		public static List<DicomSample> GetAll() {
			return GetCaptured().Concat(GetImported()).ToList();
		}
		#endregion The files

		#region The pictures
		private static DicomSampleView View(string name,int min,int max,Action<Document>? actionDocument=null,ImageAdjustSettings? settings=null) {
			DicomSampleView view=new DicomSampleView { Name=name,Settings=settings };
			view.Document.WindowingMin=min;
			view.Document.WindowingMax=max;
			actionDocument?.Invoke(view.Document);
			return view;
		}

		///<summary>Every file through the whole range and a narrower window. The two that this program writes besides with everything a row can say.</summary>
		public static List<DicomSampleView> GetViews(DicomSample sample) {
			List<DicomSampleView> listViews=new List<DicomSampleView> { View("full",0,255),View("window-20-200",20,200) };
			if(sample.Name!="capture-intraoral-16" && sample.Name!="capture-intraoral-12") {
				return listViews;
			}
			static void Crop(Document document) {
				(document.CropX,document.CropY,document.CropW,document.CropH)=(-40,30,90,70);
			}
			listViews.Add(View("window-never-set",0,0));
			listViews.Add(View("window-12-bit-scale",800,3200));
			listViews.Add(View("window-one-value",100,100));
			listViews.Add(View("crop",20,200,Crop));
			listViews.Add(View("rotated-90",20,200,x => x.DegreesRotated=90));
			listViews.Add(View("rotated-180",20,200,x => x.DegreesRotated=180));
			listViews.Add(View("rotated-270",20,200,x => x.DegreesRotated=270));
			listViews.Add(View("rotated-12",20,200,x => x.DegreesRotated=12));
			listViews.Add(View("flipped",20,200,x => x.IsFlipped=true));
			listViews.Add(View("rotated-90-flipped",20,200,x => (x.DegreesRotated,x.IsFlipped)=(90,true)));
			listViews.Add(View("crop-rotated-90-flipped",20,200,x => {
				Crop(x);
				(x.DegreesRotated,x.IsFlipped)=(90,true);
			}));
			listViews.Add(View("crop-old",20,200,x => (x.CropX,x.CropY,x.CropW,x.CropH,x.IsCropOld)=(15,20,90,70,true)));
			listViews.Add(View("gamma",20,200,null,new ImageAdjustSettings { Gamma=1.6 }));
			listViews.Add(View("sharpen",20,200,null,new ImageAdjustSettings { Sharpen=60 }));
			foreach(ImageSmooth imageSmooth in Enum.GetValues<ImageSmooth>().Where(x => x!=ImageSmooth.Off)) {
				listViews.Add(View("smooth-"+imageSmooth.ToString().ToLowerInvariant(),20,200,null,new ImageAdjustSettings { Smooth=imageSmooth }));
			}
			listViews.Add(View("auto-contrast",20,200,null,new ImageAdjustSettings { IsAutoContrast=true }));
			listViews.Add(View("inverted",20,200,null,new ImageAdjustSettings { IsInverted=true }));
			listViews.Add(View("everything",20,200,x => {
				Crop(x);
				(x.DegreesRotated,x.IsFlipped)=(90,true);
			},new ImageAdjustSettings { Gamma=1.3,Sharpen=40,Smooth=Enum.GetValues<ImageSmooth>().Last(),IsAutoContrast=true,IsInverted=true }));
			return listViews;
		}

		public static BitmapDicom Read(DicomSample sample) {
			using MemoryStream memoryStream=new MemoryStream(sample.Bytes);
			DicomImageReadResult result=DicomHelper.ReadStreamResult(memoryStream);
			Assert.AreEqual(DicomImageReadStatus.Read,result.Status,sample.Name+": "+result.Reason);
			return result.BitmapDicom;
		}

		///<summary>The grey of each pixel, row by row.</summary>
		public static byte[] GetGrays(Bitmap bitmap) {
			using Bitmap bitmap32=bitmap.Clone(new Rectangle(0,0,bitmap.Width,bitmap.Height),PixelFormat.Format32bppArgb);
			BitmapData bitmapData=bitmap32.LockBits(new Rectangle(0,0,bitmap32.Width,bitmap32.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
			byte[] arrayBytes=new byte[bitmapData.Stride*bitmap32.Height];
			Marshal.Copy(bitmapData.Scan0,arrayBytes,0,arrayBytes.Length);
			bitmap32.UnlockBits(bitmapData);
			return Enumerable.Range(0,bitmap32.Width*bitmap32.Height).Select(x => arrayBytes[x/bitmap32.Width*bitmapData.Stride+x%bitmap32.Width*4+1]).ToArray();
		}
		#endregion The pictures

		///<summary>The files, their pictures and the list, by name.</summary>
		public static SortedDictionary<string,byte[]> Make() {
			SortedDictionary<string,byte[]> dictFiles=new SortedDictionary<string,byte[]>(StringComparer.Ordinal);
			List<string> listLines=new List<string> { string.Join("\t","picture","file","written by","kind","read as","window stored","window an import would store","crop X,Y,W,H","crop of before 21.4","degrees","flipped",
				"gamma","sharpen","smooth","auto contrast","inverted","width","height","SHA-256 of the greys") };
			foreach(DicomSample sample in GetAll()) {
				dictFiles[sample.Name+".dcm"]=sample.Bytes;
				BitmapDicom bitmapDicom=Read(sample);
				DicomHelper.CalculateWindowingOnImport(bitmapDicom);
				foreach(DicomSampleView view in GetViews(sample)) {
					string name=sample.Name+"."+view.Name+".png";
					Document document=view.Document;
					ImageAdjustSettings settings=view.Settings??new ImageAdjustSettings();
					using Bitmap bitmap=ClaimAttachDicom.Render(document,bitmapDicom,view.Settings);
					using MemoryStream memoryStream=new MemoryStream();
					bitmap.Save(memoryStream,ImageFormat.Png);
					dictFiles[name]=memoryStream.ToArray();
					listLines.Add(string.Join("\t",new object[] { name,sample.Name+".dcm",sample.Source=="capture" ? "this program" : "others",sample.Kind,
						bitmapDicom.BitsAllocated+" allocated, "+bitmapDicom.BitsStored+" stored, "+bitmapDicom.PhotometricInterp,document.WindowingMin+"-"+document.WindowingMax,bitmapDicom.WindowingMin+"-"+bitmapDicom.WindowingMax,
						document.CropW==0 ? "" : document.CropX+","+document.CropY+","+document.CropW+","+document.CropH,document.IsCropOld ? "yes" : "",document.DegreesRotated,document.IsFlipped ? "yes" : "",
						settings.Gamma,settings.Sharpen,settings.Smooth,settings.IsAutoContrast ? "yes" : "",settings.IsInverted ? "yes" : "",bitmap.Width,bitmap.Height,Convert.ToHexString(SHA256.HashData(GetGrays(bitmap))) }
						.Select(x => Convert.ToString(x,CultureInfo.InvariantCulture))));
				}
			}
			dictFiles["samples.tsv"]=Encoding.ASCII.GetBytes(string.Join("\n",listLines)+"\n");
			return dictFiles;
		}
	}

	[TestClass]
	public class DicomSamplesTests {
		///<summary>Opt-in: the set for another reader.</summary>
		[TestMethod]
		public void WriteTheSet() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_DICOM_SAMPLE_SET");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_DICOM_SAMPLE_SET names the folder for the sample files.");
			}
			Directory.CreateDirectory(folder!);
			foreach(KeyValuePair<string,byte[]> file in DicomSampleSet.Make()) {
				File.WriteAllBytes(Path.Combine(folder!,file.Key),file.Value);
			}
		}

		[TestMethod]
		public void TheSet_IsTheSameEachTime_AndEveryViewShows() {
			SortedDictionary<string,byte[]> dictFiles=DicomSampleSet.Make();
			SortedDictionary<string,byte[]> dictFilesAgain=DicomSampleSet.Make();
			CollectionAssert.AreEqual(dictFiles.Keys,dictFilesAgain.Keys);
			foreach(string name in dictFiles.Keys) {
				CollectionAssert.AreEqual(dictFiles[name],dictFilesAgain[name],name);
			}
			//Each view of the written file is another picture, so that none of them can be left out unseen.
			List<string> listHashes=Encoding.ASCII.GetString(dictFiles["samples.tsv"]).Split('\n').Where(x => x.StartsWith("capture-intraoral-16.",StringComparison.Ordinal) && !x.Contains("window-never-set"))
				.Select(x => x.Split('\t').Last()).ToList();
			Assert.IsTrue(listHashes.Count>=18,listHashes.Count.ToString());
			Assert.AreEqual(listHashes.Count,listHashes.Distinct().Count());
		}

		///<summary>What a file holds without loss shows the same whatever its encoding.</summary>
		[TestMethod]
		public void TheSamePixels_ShowTheSame_InEveryEncoding() {
			List<DicomSample> listSamples=DicomSampleSet.GetAll();
			byte[] Show(string name) {
				using Bitmap bitmap=ClaimAttachDicom.Render(new Document { WindowingMin=20,WindowingMax=200 },DicomSampleSet.Read(listSamples.Single(x => x.Name==name)));
				Assert.AreEqual((DicomSampleSet.Width,DicomSampleSet.Height),(bitmap.Width,bitmap.Height));
				return DicomSampleSet.GetGrays(bitmap);
			}
			byte[] arrayExpected=Show("capture-intraoral-16");
			foreach(string name in new[] { "import-implicit-16","import-bigendian-16","import-deflated-16","import-no-preamble-16","import-dataset-only-16","import-rle-16","import-encapsulated-16",
				"import-explicit-signed-16","import-explicit-two-frames" }) {
				CollectionAssert.AreEqual(arrayExpected,Show(name),name);
			}
		}
	}
}
