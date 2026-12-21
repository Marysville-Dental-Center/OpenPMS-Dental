// CLAIM-FILES (docs/specs/claim-attach-files.md; owner, 2026-12-20: "Make sure PDF, JPG, PNG, Word doc, all the most common types are
// supported"): what Edit Claim's Attach Images takes for every claim, and the two files it turns into another kind when attached: a text file
// into a PDF (PDFsharp), and a WebP or HEIC photo into a JPEG (Windows' image codecs, through WPF), so every claim connection can carry them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Media.Imaging;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace OpenPmsDentalBusiness {
	///<summary>CLAIM-FILES: the kinds of files a claim's attachments may be, and the conversions made when one is attached.</summary>
	public static class ClaimAttachFiles {
		///<summary>Word documents, attached as they are.</summary>
		private static readonly string[] _arrayWordExtensions={ ".doc",".docx" };
		///<summary>Photos GDI+ cannot read, made a JPEG when attached (a phone's photos, a web page's pictures).</summary>
		private static readonly string[] _arrayConvertedImageExtensions={ ".webp",".heic",".heif" };
		///<summary>The largest text file made a PDF (untrusted input is bounded): 1 MB, hundreds of pages.</summary>
		public const int TEXT_BYTES_MAX=1_000_000;
		///<summary>The largest photo converted: 50 MB, larger than any phone's photo.</summary>
		public const int IMAGE_BYTES_MAX=50_000_000;
		///<summary>The JPEG quality of a converted photo, as the program's other JPEGs of attachments.</summary>
		private const int JPEG_QUALITY=90;

		private static string GetExtension(string? fileName) {
			if(string.IsNullOrWhiteSpace(fileName)) {
				return "";
			}
			try {
				return Path.GetExtension(fileName.Trim()).ToLowerInvariant();
			}
			catch(ArgumentException) {//A name with characters a path cannot have.
				return "";
			}
		}

		public static bool IsPdf(string? fileName) {
			return GetExtension(fileName)==".pdf";
		}

		public static bool IsWord(string? fileName) {
			return _arrayWordExtensions.Contains(GetExtension(fileName),StringComparer.Ordinal);
		}

		public static bool IsText(string? fileName) {
			return GetExtension(fileName)==".txt";
		}

		///<summary>A WebP or HEIC/HEIF photo, attached as a JPEG made from it (ConvertImageToJpeg).</summary>
		public static bool IsConvertedImage(string? fileName) {
			return _arrayConvertedImageExtensions.Contains(GetExtension(fileName),StringComparer.Ordinal);
		}

		///<summary>The kinds Attach Images lists in its Import window's filter and its messages, in words.</summary>
		public static string DescribeKinds() {
			return "images (JPEG, PNG, GIF, BMP, TIFF, WebP, HEIC), PDF, Word (DOC, DOCX) and text (TXT)";
		}

		///<summary>The Import window's filter: every kind first, then each.</summary>
		public static string GetImportFilter() {
			string images="*.jpg;*.jpeg;*.png;*.gif;*.bmp;*.tif;*.tiff;*.webp;*.heic;*.heif";
			string all=images+";*.pdf;*.doc;*.docx;*.txt;*.dcm";
			return "Files a claim takes|"+all+"|Images|"+images+"|PDF|*.pdf|Word|*.doc;*.docx|Text|*.txt|All files|*.*";
		}

		///<summary>The text file's bytes as a PDF: letter pages, Courier 10 points, 0.75 inch margins, long lines wrapped, tabs as four spaces, other
		///control characters left out. Read as UTF-8 (a byte order mark names another Unicode encoding). Throws InvalidOperationException for a file
		///larger than TEXT_BYTES_MAX.</summary>
		public static byte[] MakePdfFromText(byte[] arrayBytesText) {
			if(arrayBytesText==null) {
				throw new ArgumentNullException(nameof(arrayBytesText));
			}
			if(arrayBytesText.Length>TEXT_BYTES_MAX) {
				throw new InvalidOperationException("The text file is larger than "+TEXT_BYTES_MAX/1_000_000+" MB.");
			}
			string text;
			using(MemoryStream memoryStream=new MemoryStream(arrayBytesText,writable:false))
			using(StreamReader streamReader=new StreamReader(memoryStream,new UTF8Encoding(false),detectEncodingFromByteOrderMarks:true)) {
				text=streamReader.ReadToEnd();
			}
			List<string> listLines=WrapText(text,CHARS_PER_LINE);
			PdfSharpSetup.Init();
			using PdfDocument pdfDocument=new PdfDocument();
			XFont xFont=new XFont("Courier New",FONT_SIZE);
			int idxLine=0;
			do {//at least one page, for an empty file
				PdfPage pdfPage=pdfDocument.AddPage();
				pdfPage.Width=XUnit.FromPoint(PAGE_WIDTH);
				pdfPage.Height=XUnit.FromPoint(PAGE_HEIGHT);
				using XGraphics xGraphics=XGraphics.FromPdfPage(pdfPage);
				for(int row=0;row<LINES_PER_PAGE && idxLine<listLines.Count;row++,idxLine++) {
					xGraphics.DrawString(listLines[idxLine],xFont,XBrushes.Black,new XPoint(MARGIN,MARGIN+FONT_SIZE+row*LINE_HEIGHT));
				}
			}
			while(idxLine<listLines.Count);
			using MemoryStream memoryStreamOut=new MemoryStream();
			pdfDocument.Save(memoryStreamOut,closeStream:false);
			return memoryStreamOut.ToArray();
		}

		private const double PAGE_WIDTH=612;//letter, in points
		private const double PAGE_HEIGHT=792;
		private const double MARGIN=54;
		private const double FONT_SIZE=10;
		private const double LINE_HEIGHT=12;
		///<summary>Courier's characters are 0.6 of its size wide: 84 to a line between the margins.</summary>
		private const int CHARS_PER_LINE=(int)((PAGE_WIDTH-2*MARGIN)/(FONT_SIZE*0.6));
		private const int LINES_PER_PAGE=(int)((PAGE_HEIGHT-2*MARGIN)/LINE_HEIGHT);

		///<summary>The text's lines, each at most charsPerLine characters (a longer one wrapped at its last space, or cut where it has none); tabs as
		///four spaces; other control characters left out.</summary>
		public static List<string> WrapText(string text,int charsPerLine) {
			List<string> listLines=new List<string>();
			string[] arrayLines=(text??"").Replace("\r\n","\n").Replace('\r','\n').Split('\n');
			foreach(string lineRaw in arrayLines) {
				StringBuilder stringBuilder=new StringBuilder();
				foreach(char c in lineRaw) {
					if(c=='\t') {
						stringBuilder.Append("    ");
					}
					else if(!char.IsControl(c)) {
						stringBuilder.Append(c);
					}
				}
				string line=stringBuilder.ToString().TrimEnd();
				while(line.Length>charsPerLine) {
					int idxBreak=line.LastIndexOf(' ',charsPerLine);
					if(idxBreak<=0) {
						idxBreak=charsPerLine;
					}
					listLines.Add(line.Substring(0,idxBreak).TrimEnd());
					line=line.Substring(idxBreak).TrimStart();
				}
				listLines.Add(line);
			}
			//A file's last line break makes no empty last line
			while(listLines.Count>1 && listLines[listLines.Count-1]=="") {
				listLines.RemoveAt(listLines.Count-1);
			}
			return listLines;
		}

		///<summary>The photo's bytes as a JPEG, read by Windows' image codecs (WIC): WebP, HEIC and HEIF where Windows has their codecs (WebP on
		///Windows 11; HEIF with the HEIF Image Extensions). Its first frame, as Windows shows it. Throws NotSupportedException when Windows cannot read
		///it (no codec, or not a photo), InvalidOperationException for a file larger than IMAGE_BYTES_MAX.</summary>
		public static byte[] ConvertImageToJpeg(byte[] arrayBytesImage) {
			if(arrayBytesImage==null) {
				throw new ArgumentNullException(nameof(arrayBytesImage));
			}
			if(arrayBytesImage.Length>IMAGE_BYTES_MAX) {
				throw new InvalidOperationException("The photo is larger than "+IMAGE_BYTES_MAX/1_000_000+" MB.");
			}
			BitmapFrame bitmapFrame;
			try {
				using MemoryStream memoryStream=new MemoryStream(arrayBytesImage,writable:false);
				BitmapDecoder bitmapDecoder=BitmapDecoder.Create(memoryStream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
				if(bitmapDecoder.Frames.Count==0) {
					throw new NotSupportedException("The photo has no picture.");
				}
				bitmapFrame=bitmapDecoder.Frames[0];
			}
			catch(Exception ex) when(ex is FileFormatException || ex is ArgumentException || ex is IOException
				|| ex is System.Runtime.InteropServices.COMException)
			{
				throw new NotSupportedException("Windows could not read the photo ("+ex.GetType().Name+").",ex);
			}
			JpegBitmapEncoder jpegBitmapEncoder=new JpegBitmapEncoder { QualityLevel=JPEG_QUALITY };
			jpegBitmapEncoder.Frames.Add(BitmapFrame.Create(bitmapFrame));
			using MemoryStream memoryStreamOut=new MemoryStream();
			jpegBitmapEncoder.Save(memoryStreamOut);
			return memoryStreamOut.ToArray();
		}
	}
}
