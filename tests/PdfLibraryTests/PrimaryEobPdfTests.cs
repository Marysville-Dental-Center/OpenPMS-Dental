// PRIMARY-EOB (docs/specs/primary-eob-attach.md, sections 1 and 4; docs/port-notes/PRIMARY-EOB.md): the pages of a PDF made in the test with
// PDFsharp, drawn by PDFium through PdfPagePictures (the page count, each picture's size and its white page with the ink on it, a broken file, an
// empty one, the limits of 50 MB, 200 pages and 2000 pixels, several threads at once); and the attachment made from picked pages
// (PrimaryEobs.MakeFile): PDF pages and a picture joined in the order picked, a single picture copied as it is, the shown name. Synthetic pages
// only; no database, no window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace PdfLibraryTests {
	[TestClass]
	public class PrimaryEobPdfTests {
		///<summary>Three pages: letter, letter landscape, and 500 x 700 points; each with a black band across its top third.</summary>
		private static readonly (double width,double height)[] _arrayPageSizes={ (612,792),(792,612),(500,700) };

		private static byte[] MakePdf(int countPages) {
			PdfSharpSetup.Init();
			using PdfDocument pdfDocument=new PdfDocument();
			for(int i=0;i<countPages;i++) {
				(double width,double height)=_arrayPageSizes[i%_arrayPageSizes.Length];
				PdfPage pdfPage=pdfDocument.AddPage();
				pdfPage.Width=XUnit.FromPoint(width);
				pdfPage.Height=XUnit.FromPoint(height);
				using XGraphics xGraphics=XGraphics.FromPdfPage(pdfPage);
				xGraphics.DrawRectangle(XBrushes.Black,0,height/6,width,height/6);
			}
			using MemoryStream memoryStream=new MemoryStream();
			pdfDocument.Save(memoryStream,closeStream:false);
			return memoryStream.ToArray();
		}

		private static byte[] MakePng(int width,int height) {
			using Bitmap bitmap=new Bitmap(width,height);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.Clear(Color.White);
				g.FillRectangle(Brushes.Black,0,0,width,height/3);
			}
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,ImageFormat.Png);
			return memoryStream.ToArray();
		}

		private static void AssertPdfiumPresent() {
			string path=Path.Combine(AppContext.BaseDirectory,"pdfium.dll");
			Assert.IsTrue(File.Exists(path),"pdfium.dll (x64, bblanchon.PDFium.Win32) beside the tests: "+path);
		}

		[TestMethod]
		public void DrawPages_ThreePages_CountSizesAndInk() {
			AssertPdfiumPresent();
			using PdfPagePicturesResult result=PdfPagePictures.DrawPages(MakePdf(3),120,"test");
			Assert.IsTrue(result.IsOpened,result.Failure);
			Assert.AreEqual(3,result.CountPages);
			Assert.AreEqual(3,result.ListBitmaps.Count);
			Assert.AreEqual(new Size(93,120),result.ListBitmaps[0]!.Size,"letter: the long side 120");
			Assert.AreEqual(new Size(120,93),result.ListBitmaps[1]!.Size,"landscape");
			Assert.AreEqual(new Size(86,120),result.ListBitmaps[2]!.Size);
			Bitmap bitmap=result.ListBitmaps[0]!;
			Assert.AreEqual(Color.White.ToArgb(),bitmap.GetPixel(bitmap.Width/2,2).ToArgb(),"the page is white");
			Color colorBand=bitmap.GetPixel(bitmap.Width/2,bitmap.Height/4);
			Assert.IsTrue(colorBand.R<40 && colorBand.G<40 && colorBand.B<40 && colorBand.A==255,"the black band is drawn: "+colorBand);
		}

		[TestMethod]
		public void DrawPage_OnePage_AtThePreviewsSize_AtMost2000() {
			AssertPdfiumPresent();
			byte[] arrayBytes=MakePdf(3);
			using(Bitmap? bitmap=PdfPagePictures.DrawPage(arrayBytes,1,500,"test")) {
				Assert.AreEqual(new Size(500,386),bitmap!.Size);
			}
			using(Bitmap? bitmap=PdfPagePictures.DrawPage(arrayBytes,0,9000,"test")) {
				Assert.AreEqual(2000,Math.Max(bitmap!.Width,bitmap.Height),"no more than 2000 pixels on the long side");
			}
			Assert.IsNull(PdfPagePictures.DrawPage(arrayBytes,3,500,"test"),"no fourth page");
			Assert.IsNull(PdfPagePictures.DrawPage(arrayBytes,-1,500,"test"));
		}

		[TestMethod]
		public void BrokenEmptyAndTooLarge_AResultWithTheReason_NeverAnException() {
			AssertPdfiumPresent();
			using(PdfPagePicturesResult result=PdfPagePictures.DrawPages(System.Text.Encoding.ASCII.GetBytes("%PDF-1.7 not really a PDF"),120,"test")) {
				Assert.IsFalse(result.IsOpened);
				StringAssert.Contains(result.Failure,"PDFium could not open it");
				Assert.AreEqual(0,result.ListBitmaps.Count);
			}
			byte[] arrayBytesCut=MakePdf(2).Take(200).ToArray();
			using(PdfPagePicturesResult result=PdfPagePictures.DrawPages(arrayBytesCut,120,"test")) {
				Assert.IsFalse(result.IsOpened,"a PDF cut short");
			}
			using(PdfPagePicturesResult result=PdfPagePictures.DrawPages(Array.Empty<byte>(),120,"test")) {
				StringAssert.Contains(result.Failure,"empty");
			}
			using(PdfPagePicturesResult result=PdfPagePictures.DrawPages(null,120,"test")) {
				StringAssert.Contains(result.Failure,"empty");
			}
			using(PdfPagePicturesResult result=PdfPagePictures.DrawPages(new byte[PdfPagePictures.MAX_FILE_BYTES+1],120,"test")) {
				StringAssert.Contains(result.Failure,"larger than");
			}
			Assert.AreEqual(50*1024*1024,PdfPagePictures.MAX_FILE_BYTES);
		}

		[TestMethod]
		public void MorePagesThanTheLimit_200Drawn_TheCountKept() {
			AssertPdfiumPresent();
			using PdfPagePicturesResult result=PdfPagePictures.DrawPages(MakePdf(PdfPagePictures.MAX_PAGES+3),8,"test");
			Assert.IsTrue(result.IsOpened,result.Failure);
			Assert.AreEqual(203,result.CountPages);
			Assert.AreEqual(200,result.ListBitmaps.Count);
		}

		[TestMethod]
		public void GetPictureSize_ProportionsKept_Clamped_BadSizesEmpty() {
			Assert.AreEqual(new Size(1545,2000),PdfPagePictures.GetPictureSize(612,792,5000));
			Assert.AreEqual(new Size(1,2000),PdfPagePictures.GetPictureSize(1,100000,2000),"each side at least 1 pixel");
			Assert.AreEqual(new Size(1,1),PdfPagePictures.GetPictureSize(612,792,0));
			Assert.AreEqual(Size.Empty,PdfPagePictures.GetPictureSize(float.NaN,792,120));
			Assert.AreEqual(Size.Empty,PdfPagePictures.GetPictureSize(612,float.PositiveInfinity,120));
			Assert.AreEqual(Size.Empty,PdfPagePictures.GetPictureSize(0,792,120));
			Assert.AreEqual(Size.Empty,PdfPagePictures.GetPictureSize(-612,792,120));
		}

		///<summary>PDFium is not thread-safe: several threads at once each get their pages, one at a time through the lock.</summary>
		[TestMethod]
		public void SeveralThreadsAtOnce_EachGetsItsPages() {
			AssertPdfiumPresent();
			byte[] arrayBytes=MakePdf(3);
			System.Threading.Tasks.Task<int>[] arrayTasks=Enumerable.Range(0,8).Select(x => System.Threading.Tasks.Task.Run(() => {
				using PdfPagePicturesResult result=PdfPagePictures.DrawPages(arrayBytes,60,"test");
				return result.ListBitmaps.Count(y => y!=null);
			})).ToArray();
			System.Threading.Tasks.Task.WaitAll(arrayTasks);
			Assert.IsTrue(arrayTasks.All(x => x.Result==3));
		}

		private static PdfDocument OpenPdf(byte[] arrayBytes) {
			return PdfReader.Open(new MemoryStream(arrayBytes,writable:false),PdfDocumentOpenMode.Import);
		}

		///<summary>Pages 3 and 1 of a PDF and a picture, picked in that order: one PDF of three pages in that order, the picture on a letter page;
		///the shown name PrimaryEOB_2026-12-10_3p.pdf, which the API takes as the EOB.</summary>
		[TestMethod]
		public void MakeFile_PdfPagesAndAPicture_JoinedInOrder() {
			Dictionary<long,byte[]> dictBytes=new Dictionary<long,byte[]> { { 1,MakePdf(3) },{ 2,MakePng(400,520) },{ 3,MakePng(520,400) } };
			List<PrimaryEobPage> listPages=new List<PrimaryEobPage> {
				new PrimaryEobPage { EobAttachNum=1,FileName="eob.pdf",IdxPdfPage=2 },
				new PrimaryEobPage { EobAttachNum=1,FileName="eob.pdf",IdxPdfPage=0 },
				new PrimaryEobPage { EobAttachNum=2,FileName="page.png" },
				new PrimaryEobPage { EobAttachNum=3,FileName="wide.png" },
			};
			PrimaryEobFile primaryEobFile=PrimaryEobs.MakeFile(listPages,new DateTime(2026,12,10),x => dictBytes[x]);
			Assert.AreEqual(".pdf",primaryEobFile.Extension);
			Assert.AreEqual(4,primaryEobFile.CountPages);
			Assert.AreEqual("PrimaryEOB_2026-12-10_4p.pdf",primaryEobFile.DisplayedFileName);
			Assert.IsTrue(OpenPmsApiClaimAttachments.IsEob("S",new ClaimAttach { DisplayedFileName=primaryEobFile.DisplayedFileName,ActualFileName="1.pdf" }));
			using PdfDocument pdfDocument=OpenPdf(primaryEobFile.FileBytes);
			Assert.AreEqual(4,pdfDocument.PageCount);
			Assert.AreEqual(500,pdfDocument.Pages[0].Width.Point,0.5,"page 3 first");
			Assert.AreEqual(612,pdfDocument.Pages[1].Width.Point,0.5,"then page 1");
			Assert.AreEqual(612,pdfDocument.Pages[2].Width.Point,0.5,"the picture on a letter page");
			Assert.AreEqual(792,pdfDocument.Pages[2].Height.Point,0.5);
			Assert.AreEqual(792,pdfDocument.Pages[3].Width.Point,0.5,"a wide picture on a landscape letter page");
			//PDFium reads the joined file too, the page with the picture inked as the picture is
			AssertPdfiumPresent();
			using PdfPagePicturesResult result=PdfPagePictures.DrawPages(primaryEobFile.FileBytes,200,"test");
			Assert.AreEqual(4,result.CountPages);
			Bitmap bitmapPicture=result.ListBitmaps[2]!;
			Color colorTop=bitmapPicture.GetPixel(bitmapPicture.Width/2,bitmapPicture.Height/8);
			Assert.IsTrue(colorTop.R<60,"the picture's black third at the top: "+colorTop);
		}

		[TestMethod]
		public void MakeFile_OnePicture_CopiedAsItIs_OnePdfPage_APdf() {
			byte[] arrayBytesPng=MakePng(400,520);
			PrimaryEobFile primaryEobFile=PrimaryEobs.MakeFile(new List<PrimaryEobPage> { new PrimaryEobPage { EobAttachNum=7,FileName="EOB.PNG" } },
				new DateTime(2026,12,10),x => arrayBytesPng);
			CollectionAssert.AreEqual(arrayBytesPng,primaryEobFile.FileBytes,"the picture as it is");
			Assert.AreEqual(".png",primaryEobFile.Extension);
			Assert.AreEqual("PrimaryEOB_2026-12-10_1p.png",primaryEobFile.DisplayedFileName);
			byte[] arrayBytesPdf=MakePdf(3);
			PrimaryEobFile primaryEobFilePdf=PrimaryEobs.MakeFile(new List<PrimaryEobPage> { new PrimaryEobPage { EobAttachNum=8,FileName="eob.pdf",IdxPdfPage=1 } },
				new DateTime(2026,12,10),x => arrayBytesPdf);
			Assert.AreEqual("PrimaryEOB_2026-12-10_1p.pdf",primaryEobFilePdf.DisplayedFileName);
			using PdfDocument pdfDocument=OpenPdf(primaryEobFilePdf.FileBytes);
			Assert.AreEqual(1,pdfDocument.PageCount);
			Assert.AreEqual(792,pdfDocument.Pages[0].Width.Point,0.5,"the landscape page 2");
		}

		[TestMethod]
		public void MakeFile_NothingOrAScanThatCannotBeSentOrAMissingPage_Refused() {
			byte[] arrayBytesPdf=MakePdf(1);
			Assert.ThrowsExactly<InvalidOperationException>(() => PrimaryEobs.MakeFile(new List<PrimaryEobPage>(),new DateTime(2026,12,10),x => arrayBytesPdf));
			Assert.ThrowsExactly<InvalidOperationException>(() => PrimaryEobs.MakeFile(
				new List<PrimaryEobPage> { new PrimaryEobPage { EobAttachNum=1,FileName="eob.tif" } },new DateTime(2026,12,10),x => arrayBytesPdf));
			Assert.ThrowsExactly<InvalidOperationException>(() => PrimaryEobs.MakeFile(
				new List<PrimaryEobPage> { new PrimaryEobPage { EobAttachNum=1,FileName="eob.pdf",IdxPdfPage=1 } },new DateTime(2026,12,10),x => arrayBytesPdf));
		}
	}
}
