// CLAIM-FILES (docs/specs/claim-attach-files.md, section 3): a PDF's or a multi-page TIFF's pages as pictures, one PNG for each page, for a claim
// the OpenPMS API mails or faxes while the API does not print a PDF's or TIFF's pages itself (the feature AttachmentPages on
// /clearinghouse/mailings). A PDF's pages are drawn by PDFium (PdfPagePictures), a TIFF's by GDI+. Untrusted files: the size and page count are
// bounded, a file that cannot be read is refused whole, and the log gets the reason with an ID, never a file name.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	///<summary>CLAIM-FILES: the pages of a PDF or TIFF as PNG pictures.</summary>
	public static class ClaimAttachPages {
		///<summary>Whether the file is one this class splits into pages: a PDF or a TIFF, by its name.</summary>
		public static bool IsPaged(string? fileName) {
			string extension=Path.GetExtension(fileName??"").ToLowerInvariant();
			return extension==".pdf" || extension==".tif" || extension==".tiff";
		}

		///<summary>Each page of the PDF or TIFF as a PNG, in page order: a PDF's drawn with its long side PdfPagePictures.MAX_SIDE_PIXELS (about 180
		///dots an inch on a letter page), a TIFF's as they are. At most PdfPagePictures.MAX_PAGES pages. Throws InvalidOperationException, with the
		///reason for the person, for a file that cannot be read whole (too large, broken, a page that cannot be drawn, too many pages).</summary>
		public static List<byte[]> GetPagePictures(string fileName,byte[] arrayBytes,string logContext) {
			if(arrayBytes==null || arrayBytes.Length==0) {
				throw new InvalidOperationException("The file is empty.");
			}
			if(arrayBytes.Length>PdfPagePictures.MAX_FILE_BYTES) {
				throw new InvalidOperationException("The file is larger than "+PdfPagePictures.MAX_FILE_BYTES/1_000_000+" MB.");
			}
			if(Path.GetExtension(fileName).ToLowerInvariant()==".pdf") {
				return GetPdfPages(arrayBytes,logContext);
			}
			return GetTiffPages(arrayBytes,logContext);
		}

		private static List<byte[]> GetPdfPages(byte[] arrayBytes,string logContext) {
			using PdfPagePicturesResult result=PdfPagePictures.DrawPages(arrayBytes,PdfPagePictures.MAX_SIDE_PIXELS,logContext);
			if(!result.IsOpened) {
				throw new InvalidOperationException("The PDF could not be opened.");
			}
			if(result.CountPages>PdfPagePictures.MAX_PAGES) {
				throw new InvalidOperationException("The PDF has more than "+PdfPagePictures.MAX_PAGES+" pages.");
			}
			List<byte[]> listPages=new List<byte[]>();
			for(int i=0;i<result.ListBitmaps.Count;i++) {
				Bitmap? bitmap=result.ListBitmaps[i];
				if(bitmap==null) {
					Logger.WriteLine("CLAIM-FILES: page "+(i+1)+" of a PDF could not be drawn ("+logContext+").","ClaimAttach");
					throw new InvalidOperationException("Page "+(i+1)+" of the PDF could not be drawn.");
				}
				listPages.Add(EncodePng(bitmap));
			}
			return listPages;
		}

		private static List<byte[]> GetTiffPages(byte[] arrayBytes,string logContext) {
			List<byte[]> listPages=new List<byte[]>();
			try {
				using MemoryStream memoryStream=new MemoryStream(arrayBytes,writable:false);
				using Image image=Image.FromStream(memoryStream);
				int countPages=image.GetFrameCount(FrameDimension.Page);
				if(countPages>PdfPagePictures.MAX_PAGES) {
					throw new InvalidOperationException("The TIFF has more than "+PdfPagePictures.MAX_PAGES+" pages.");
				}
				for(int i=0;i<countPages;i++) {
					image.SelectActiveFrame(FrameDimension.Page,i);
					using Bitmap bitmap=new Bitmap(image);
					listPages.Add(EncodePng(bitmap));
				}
			}
			catch(Exception ex) when(ex is ArgumentException || ex is OutOfMemoryException || ex is System.Runtime.InteropServices.ExternalException) {
				Logger.WriteLine("CLAIM-FILES: a TIFF could not be read ("+logContext+"): "+ex.GetType().Name,"ClaimAttach");
				throw new InvalidOperationException("The TIFF could not be read.");
			}
			return listPages;
		}

		private static byte[] EncodePng(Bitmap bitmap) {
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,ImageFormat.Png);
			return memoryStream.ToArray();
		}

		///<summary>The name shown for page idxPage (from 0) of countPages: the file's name with "page 2 of 3" and .png; the name alone with .png for a
		///single page.</summary>
		public static string GetPageDisplayName(string displayedFileName,int idxPage,int countPages) {
			string name=Path.GetFileNameWithoutExtension(displayedFileName??"");
			if(countPages<=1) {
				return name+".png";
			}
			return name+" page "+(idxPage+1)+" of "+countPages+".png";
		}
	}
}
