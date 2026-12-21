// CLAIM-FILES (docs/specs/claim-attach-files.md; docs/port-notes/CLAIM-FILES.md): the files a claim's attachments are made from, without a window
// or a database: a text file made a PDF (its pages, its wrapped lines, the size limit), a photo made a JPEG through Windows' codecs (a PNG made in
// the test stands for a photo; a file that is no picture is refused), a PDF's and a TIFF's pages as PNG pictures (a PDF and a three-page TIFF
// made in the test; a broken PDF refused), and the kinds by name. Synthetic files only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace PdfLibraryTests {
	[TestClass]
	public class ClaimAttachFilesTests {
		private static readonly byte[] _arrayPngSignature={ 0x89,0x50,0x4E,0x47 };

		[TestMethod]
		public void Kinds_ByName_AnyCase() {
			Assert.IsTrue(ClaimAttachFiles.IsPdf("narrative.PDF"));
			Assert.IsTrue(ClaimAttachFiles.IsWord("letter.doc"));
			Assert.IsTrue(ClaimAttachFiles.IsWord("letter.DOCX"));
			Assert.IsTrue(ClaimAttachFiles.IsText("notes.txt"));
			foreach(string fileName in new[] { "photo.webp","photo.HEIC","photo.heif" }) {
				Assert.IsTrue(ClaimAttachFiles.IsConvertedImage(fileName),fileName);
			}
			foreach(string? fileName in new[] { "photo.jpg","photo.webp.exe","","   ",null }) {
				Assert.IsFalse(ClaimAttachFiles.IsConvertedImage(fileName),fileName??"null");
			}
			Assert.IsTrue(ClaimAttachPages.IsPaged("scan.pdf"));
			Assert.IsTrue(ClaimAttachPages.IsPaged("scan.TIF"));
			Assert.IsFalse(ClaimAttachPages.IsPaged("scan.png"));
			StringAssert.Contains(ClaimAttachFiles.GetImportFilter(),"*.pdf");
			StringAssert.Contains(ClaimAttachFiles.GetImportFilter(),"*.docx");
		}

		///<summary>A short text: one letter page whose text holds the lines.</summary>
		[TestMethod]
		public void MakePdfFromText_OneLetterPage_TheTextInIt() {
			byte[] arrayBytesPdf=ClaimAttachFiles.MakePdfFromText(Encoding.UTF8.GetBytes("Narrative for tooth 30\r\nFractured cusp, crown needed.\r\n"));
			using PdfDocument pdfDocument=PdfReader.Open(new MemoryStream(arrayBytesPdf),PdfDocumentOpenMode.Import);
			Assert.AreEqual(1,pdfDocument.PageCount);
			Assert.AreEqual(612,pdfDocument.Pages[0].Width.Point,0.5);
			Assert.AreEqual(792,pdfDocument.Pages[0].Height.Point,0.5);
			using PdfPagePicturesResult result=PdfPagePictures.DrawPages(arrayBytesPdf,1600,"test");
			Assert.IsTrue(result.IsOpened,result.Failure);
			Assert.IsTrue(HasInk(result.ListBitmaps[0]!),"The page has the text drawn on it.");
		}

		///<summary>An empty file is still one (blank) page; 200 lines run onto more pages.</summary>
		[TestMethod]
		public void MakePdfFromText_EmptyIsOnePage_LongRunsOn() {
			using(PdfDocument pdfDocument=PdfReader.Open(new MemoryStream(ClaimAttachFiles.MakePdfFromText(Array.Empty<byte>())),PdfDocumentOpenMode.Import)) {
				Assert.AreEqual(1,pdfDocument.PageCount);
			}
			string text=string.Join("\n",Enumerable.Range(1,200).Select(x => "Line "+x));
			using(PdfDocument pdfDocument=PdfReader.Open(new MemoryStream(ClaimAttachFiles.MakePdfFromText(Encoding.UTF8.GetBytes(text))),PdfDocumentOpenMode.Import)) {
				Assert.AreEqual(4,pdfDocument.PageCount,"57 lines a page");
			}
		}

		[TestMethod]
		public void MakePdfFromText_TooLarge_Refused() {
			Assert.ThrowsExactly<InvalidOperationException>(() => ClaimAttachFiles.MakePdfFromText(new byte[ClaimAttachFiles.TEXT_BYTES_MAX+1]));
		}

		///<summary>Long lines wrap at a space, or are cut where they have none; tabs become four spaces; control characters are left out; the
		///file's last line break makes no empty line.</summary>
		[TestMethod]
		public void WrapText_WrapsCutsAndCleans() {
			List<string> listLines=ClaimAttachFiles.WrapText("aaa bbb ccc\n"+new string('x',25)+"\n\tend\u0007\n",10);
			CollectionAssert.AreEqual(new[] { "aaa bbb","ccc","xxxxxxxxxx","xxxxxxxxxx","xxxxx","    end" },listLines);
		}

		///<summary>A PNG stands for a photo: Windows' codecs read it and a JPEG comes out of the same size.</summary>
		[TestMethod]
		public void ConvertImageToJpeg_APictureWindowsReads_AJpegOfTheSameSize() {
			byte[] arrayBytesJpeg=ClaimAttachFiles.ConvertImageToJpeg(MakePicture(ImageFormat.Png,120,80));
			Assert.AreEqual(0xFF,arrayBytesJpeg[0]);
			Assert.AreEqual(0xD8,arrayBytesJpeg[1]);
			using Image image=Image.FromStream(new MemoryStream(arrayBytesJpeg));
			Assert.AreEqual(new Size(120,80),image.Size);
		}

		[TestMethod]
		public void ConvertImageToJpeg_NotAPicture_NotSupported() {
			Assert.ThrowsExactly<NotSupportedException>(() => ClaimAttachFiles.ConvertImageToJpeg(Encoding.ASCII.GetBytes("RIFF....WEBPVP8 not really")));
			Assert.ThrowsExactly<InvalidOperationException>(() => ClaimAttachFiles.ConvertImageToJpeg(new byte[ClaimAttachFiles.IMAGE_BYTES_MAX+1]));
		}

		///<summary>A two-page PDF: two PNGs, each with its long side 2000 pixels; named page 1 of 2 and page 2 of 2.</summary>
		[TestMethod]
		public void GetPagePictures_Pdf_OnePngAPage() {
			string text=string.Join("\n",Enumerable.Range(1,70).Select(x => "Line "+x));
			byte[] arrayBytesPdf=ClaimAttachFiles.MakePdfFromText(Encoding.UTF8.GetBytes(text));
			List<byte[]> listPages=ClaimAttachPages.GetPagePictures("narrative.pdf",arrayBytesPdf,"test");
			Assert.AreEqual(2,listPages.Count);
			foreach(byte[] arrayBytesPage in listPages) {
				CollectionAssert.AreEqual(_arrayPngSignature,arrayBytesPage.Take(4).ToArray());
				using Image image=Image.FromStream(new MemoryStream(arrayBytesPage));
				Assert.AreEqual(PdfPagePictures.MAX_SIDE_PIXELS,image.Height);
			}
			Assert.AreEqual("narrative page 1 of 2.png",ClaimAttachPages.GetPageDisplayName("narrative.pdf",0,2));
			Assert.AreEqual("narrative.png",ClaimAttachPages.GetPageDisplayName("narrative.pdf",0,1));
		}

		///<summary>A three-page TIFF: three PNGs, each the size of its page.</summary>
		[TestMethod]
		public void GetPagePictures_Tiff_EachFrame() {
			List<byte[]> listPages=ClaimAttachPages.GetPagePictures("perio.tif",MakeTiff(new[] { new Size(100,140),new Size(140,100),new Size(60,60) }),"test");
			Assert.AreEqual(3,listPages.Count);
			using Image image=Image.FromStream(new MemoryStream(listPages[1]));
			Assert.AreEqual(new Size(140,100),image.Size);
		}

		[TestMethod]
		public void GetPagePictures_Broken_RefusedWhole() {
			Assert.ThrowsExactly<InvalidOperationException>(() => ClaimAttachPages.GetPagePictures("scan.pdf",Encoding.ASCII.GetBytes("%PDF-1.7 not really"),"test"));
			Assert.ThrowsExactly<InvalidOperationException>(() => ClaimAttachPages.GetPagePictures("scan.tif",Encoding.ASCII.GetBytes("II*\0 not really"),"test"));
			Assert.ThrowsExactly<InvalidOperationException>(() => ClaimAttachPages.GetPagePictures("scan.pdf",Array.Empty<byte>(),"test"));
		}

		private static byte[] MakePicture(ImageFormat imageFormat,int width,int height) {
			using Bitmap bitmap=new Bitmap(width,height);
			using(Graphics graphics=Graphics.FromImage(bitmap)) {
				graphics.Clear(Color.White);
				graphics.FillRectangle(Brushes.Black,10,10,width/2,height/2);
			}
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,imageFormat);
			return memoryStream.ToArray();
		}

		private static byte[] MakeTiff(Size[] arraySizes) {
			ImageCodecInfo imageCodecInfo=ImageCodecInfo.GetImageEncoders().First(x => x.FormatID==ImageFormat.Tiff.Guid);
			List<Bitmap> listBitmaps=arraySizes.Select(x => new Bitmap(x.Width,x.Height)).ToList();
			try {
				using MemoryStream memoryStream=new MemoryStream();
				using EncoderParameters encoderParameters=new EncoderParameters(1);
				encoderParameters.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.SaveFlag,(long)EncoderValue.MultiFrame);
				listBitmaps[0].Save(memoryStream,imageCodecInfo,encoderParameters);
				encoderParameters.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.SaveFlag,(long)EncoderValue.FrameDimensionPage);
				for(int i=1;i<listBitmaps.Count;i++) {
					listBitmaps[0].SaveAdd(listBitmaps[i],encoderParameters);
				}
				encoderParameters.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.SaveFlag,(long)EncoderValue.Flush);
				listBitmaps[0].SaveAdd(encoderParameters);
				return memoryStream.ToArray();
			}
			finally {
				foreach(Bitmap bitmap in listBitmaps) {
					bitmap.Dispose();
				}
			}
		}

		private static bool HasInk(Bitmap bitmap) {
			for(int y=0;y<bitmap.Height;y++) {
				for(int x=0;x<bitmap.Width;x++) {
					if(bitmap.GetPixel(x,y).GetBrightness()<0.5f) {
						return true;
					}
				}
			}
			return false;
		}
	}
}
