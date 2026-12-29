// PictureFile: a picture's file is read and written by .NET, so that its path can be longer than GDI+ takes and the file stays free. The long folder of a practice is in StoredFileNameDbTests.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ImagingTests {
	[TestClass]
	public class PictureFileTests {
		private string _folder="";

		[TestInitialize]
		public void TestInitialize() {
			_folder=Path.Combine(Path.GetTempPath(),"picturefile_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_folder);
		}

		[TestCleanup]
		public void TestCleanup() {
			Directory.Delete(_folder,true);
		}

		private static ImageCodecInfo GetEncoder(string mimeType) {
			return ImageCodecInfo.GetImageEncoders().First(x => x.MimeType==mimeType);
		}

		///<summary>By name: a JPEG with a resolution of its own, a PNG of 48 bits a pixel, a GIF, a BMP and a TIFF of two pages.</summary>
		private List<string> MakeFiles() {
			using Bitmap bitmap=new Bitmap(60,40,PixelFormat.Format24bppRgb);
			bitmap.SetResolution(300,150);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.Clear(Color.Teal);
				g.FillRectangle(Brushes.White,5,5,20,10);
			}
			string Get(string name) => Path.Combine(_folder,name);
			bitmap.Save(Get("a.jpg"),ImageFormat.Jpeg);
			bitmap.Save(Get("a.gif"),ImageFormat.Gif);
			bitmap.Save(Get("a.bmp"),ImageFormat.Bmp);
			using(Bitmap bitmapDeep=new Bitmap(30,20,PixelFormat.Format48bppRgb)) {
				bitmapDeep.Save(Get("deep.png"),ImageFormat.Png);
			}
			using(Bitmap bitmapPage=new Bitmap(60,40)) {
				bitmapPage.SetPixel(3,4,Color.Red);
				using EncoderParameters encoderParameters=new EncoderParameters(1);
				encoderParameters.Param[0]=new EncoderParameter(Encoder.SaveFlag,(long)EncoderValue.MultiFrame);
				bitmap.Save(Get("pages.tif"),GetEncoder("image/tiff"),encoderParameters);
				encoderParameters.Param[0]=new EncoderParameter(Encoder.SaveFlag,(long)EncoderValue.FrameDimensionPage);
				bitmap.SaveAdd(bitmapPage,encoderParameters);
				encoderParameters.Param[0]=new EncoderParameter(Encoder.SaveFlag,(long)EncoderValue.Flush);
				bitmap.SaveAdd(encoderParameters);
			}
			return new List<string> { Get("a.jpg"),Get("a.gif"),Get("a.bmp"),Get("deep.png"),Get("pages.tif") };
		}

		[TestMethod]
		public void Open_IsThePictureAsGdiGivesItFromThePath_AndTheFileIsFree() {
			foreach(string path in MakeFiles()) {
				string name=Path.GetFileName(path);
				using Bitmap bitmap=PictureFile.Open(path);
				GC.Collect();
				GC.WaitForPendingFinalizers();//what the picture is read from lives as long as the picture
				GC.Collect();
				using(Bitmap bitmapByPath=new Bitmap(path)) {
					Assert.AreEqual(bitmapByPath.Size,bitmap.Size,name);
					Assert.AreEqual(bitmapByPath.PixelFormat,bitmap.PixelFormat,name);
					Assert.AreEqual(bitmapByPath.HorizontalResolution,bitmap.HorizontalResolution,name);
					Assert.AreEqual(bitmapByPath.VerticalResolution,bitmap.VerticalResolution,name);
					Assert.AreEqual(bitmapByPath.RawFormat,bitmap.RawFormat,name);
					CollectionAssert.AreEqual(bitmapByPath.PropertyIdList,bitmap.PropertyIdList,name);
					FrameDimension frameDimension=new FrameDimension(bitmapByPath.FrameDimensionsList[0]);
					int countFrames=bitmapByPath.GetFrameCount(frameDimension);
					Assert.AreEqual(name=="pages.tif" ? 2 : 1,countFrames,name);
					Assert.AreEqual(countFrames,bitmap.GetFrameCount(frameDimension),name);
					for(int i=0;i<countFrames;i++) {
						bitmapByPath.SelectActiveFrame(frameDimension,i);
						bitmap.SelectActiveFrame(frameDimension,i);
						Assert.AreEqual(bitmapByPath.GetPixel(3,4),bitmap.GetPixel(3,4),name+", frame "+i);
						Assert.AreEqual(bitmapByPath.GetPixel(10,8),bitmap.GetPixel(10,8),name+", frame "+i);
					}
				}
				File.Delete(path);
				Assert.IsFalse(File.Exists(path),name);
				Assert.AreEqual(bitmap.Size,new Bitmap(bitmap).Size,"Still there without its file: "+name);
			}
		}

		[TestMethod]
		public void Open_WhatIsNoPicture_ThrowsWhatIsNotOpenedKnows() {
			string pathText=Path.Combine(_folder,"text.png");
			File.WriteAllText(pathText,"no picture");
			string pathEmpty=Path.Combine(_folder,"empty.png");
			File.WriteAllBytes(pathEmpty,Array.Empty<byte>());
			string pathInUse=Path.Combine(_folder,"use.png");
			using FileStream fileStream=new FileStream(pathInUse,FileMode.Create,FileAccess.Write,FileShare.None);
			foreach(string path in new[] { pathText,pathEmpty,pathInUse,Path.Combine(_folder,"gone.png"),Path.Combine(_folder,"no folder","gone.png"),_folder }) {
				foreach(Action action in new Action[] { () => PictureFile.Open(path),() => PictureFile.OpenAnyImage(path) }) {
					Exception exception=Assert.Throws<Exception>(action,path);
					Assert.IsTrue(PictureFile.IsNotOpened(exception),path+": "+exception.GetType().Name);
				}
			}
			Assert.IsFalse(PictureFile.IsNotOpened(new InvalidOperationException()));
		}

		[TestMethod]
		public void Save_WritesTheFileThatGdiWrites() {
			using EncoderParameters encoderParameters=new EncoderParameters(1);
			encoderParameters.Param[0]=new EncoderParameter(Encoder.Quality,80L);
			foreach(string path in MakeFiles()) {
				using Bitmap bitmap=PictureFile.Open(path);
				using Bitmap bitmapInMemory=new Bitmap(bitmap);//has no format of its own: PNG
				string pathGdi=Path.Combine(_folder,"gdi.out");
				string pathSaved=Path.Combine(_folder,"saved.out");
				foreach((string what,Action actionGdi,Action actionSave) in new (string,Action,Action)[] {
					("its own format",() => bitmap.Save(pathGdi),() => PictureFile.Save(bitmap,pathSaved)),
					("of no format",() => bitmapInMemory.Save(pathGdi),() => PictureFile.Save(bitmapInMemory,pathSaved)),
					("as JPEG",() => bitmapInMemory.Save(pathGdi,ImageFormat.Jpeg),() => PictureFile.Save(bitmapInMemory,pathSaved,ImageFormat.Jpeg)),
					("with a quality",() => bitmapInMemory.Save(pathGdi,GetEncoder("image/jpeg"),encoderParameters),
						() => PictureFile.Save(bitmapInMemory,pathSaved,GetEncoder("image/jpeg"),encoderParameters)),
				}) {
					File.WriteAllBytes(pathSaved,new byte[100000]);//a longer file of that name is replaced whole
					actionGdi();
					actionSave();
					CollectionAssert.AreEqual(File.ReadAllBytes(pathGdi),File.ReadAllBytes(pathSaved),Path.GetFileName(path)+", "+what);
				}
			}
		}

		///<summary>The background of a text drawing in a PDF. It was measured with the screen's resolution: a fifth too large at 125%, almost half at 150%.</summary>
		[TestMethod]
		public void ATextInAPdf_IsMeasuredTheSameOnEveryScreen() {
			using Font font=new Font(FontFamily.GenericSansSerif,60);
			using Bitmap bitmap=new Bitmap(1,1);
			bitmap.SetResolution(72,72);//a pixel is a point
			using Graphics g=Graphics.FromImage(bitmap);
			foreach(string str in new[] { "Sample","A longer sample text of a drawing" }) {
				SizeF sizeFExpected=g.MeasureString(str,font);
				SizeF sizeF=ImageHelper.MeasureTextInPoints(str,font);
				Assert.AreEqual(sizeFExpected.Width,sizeF.Width,sizeFExpected.Width*0.015,str);
				Assert.AreEqual(sizeFExpected.Height,sizeF.Height,sizeFExpected.Height*0.015,str);
			}
			string source=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","User Controls","ControlImageDisplay.cs")));
			int idxStart=source.IndexOf("private void DrawDrawingPDF(",StringComparison.Ordinal);
			StringAssert.Contains(source.Substring(idxStart,source.IndexOf("ImageDrawType.Pen",idxStart,StringComparison.Ordinal)-idxStart),"ImageHelper.MeasureTextInPoints(str,font)");
		}

		///<summary>GDI+ is not asked to open or write a path anywhere in the program.</summary>
		[TestMethod]
		public void NothingElseGivesGdiAPath() {
			Regex regex=new Regex(@"\b(Image|Bitmap)\.FromFile\(|new Bitmap\((?!bitmap|image|bmp)[\w.]*([pP]ath|[fF]ile|[fF]ileName)\w*(\[\w+\])?\)|\b_?(bitmap|bmp|image)\w*\.Save\((?!memoryStream|stream|ms\b)");
			string root=Path.GetDirectoryName(TestDb.FindRepoFile("CLAUDE.md"))!;
			List<string> listFound=new List<string>();
			foreach(string project in new[] { "OpenPmsDental","OpenPmsDentalBusiness" }) {
				foreach(string path in Directory.EnumerateFiles(Path.Combine(root,project),"*.cs",SearchOption.AllDirectories)) {
					string pathRelative=Path.GetRelativePath(root,path);
					if(pathRelative.Contains(@"\obj\") || pathRelative.Contains(@"\bin\") || Path.GetFileName(path)=="PictureFile.cs") {
						continue;
					}
					string source=Regex.Replace(File.ReadAllText(path),@"/\*.*?\*/","",RegexOptions.Singleline);
					listFound.AddRange(source.Split('\n').Where(x => !x.TrimStart().StartsWith("//",StringComparison.Ordinal) && regex.IsMatch(x)).Select(x => pathRelative+": "+x.Trim()));
				}
			}
			Assert.AreEqual("",string.Join("\r\n",listFound));
		}
	}
}
