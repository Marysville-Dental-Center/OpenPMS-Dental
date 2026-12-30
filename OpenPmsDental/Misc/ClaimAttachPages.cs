// CLAIM-FILES (docs/specs/claim-attach-files.md, section 3): a PDF's or a multi-page TIFF's pages as pictures, one PNG for each page, for a claim
// the OpenPMS API mails or faxes while the API does not print a PDF's or TIFF's pages itself (the feature AttachmentPages on
// /clearinghouse/mailings), and afterwards still for the few files that the API refuses to print (NeedsPictures). A PDF's pages are drawn by PDFium (PdfPagePictures), a TIFF's by GDI+. Untrusted files: the size and page count are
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
		private const string TEXT_PRINT_TO_PDF="Open it, print it to a PDF (Microsoft Print to PDF), and attach that one.";

		///<summary>Whether the file is one this class splits into pages: a PDF or a TIFF, by its name.</summary>
		public static bool IsPaged(string? fileName) {
			string extension=Path.GetExtension(fileName??"").ToLowerInvariant();
			return extension==".pdf" || extension==".tif" || extension==".tiff";
		}

		///<summary>Whether the OpenPMS API refuses to print the PDF or TIFF as it is, although it prints the pages of others (AttachmentPages): an older kind of fax (TIFF, group 3), a PDF that needs a
		///password or may not be printed, one with more than MAX_PAGES pages, one with something filled in that has no picture of its own (PdfFormAppearances); and whatever cannot be read here. GetPagePictures
		///then makes the pictures, or says why it can't.</summary>
		public static bool NeedsPictures(string fileName,byte[] arrayBytes,string logContext) {
			if(!IsPaged(fileName)) {
				return false;
			}
			if(arrayBytes==null || arrayBytes.Length==0 || arrayBytes.Length>PdfPagePictures.MAX_FILE_BYTES) {
				return true;
			}
			if(Path.GetExtension(fileName).ToLowerInvariant()!=".pdf") {
				return !TiffCompressions.TryRead(arrayBytes,out List<int> listCompressions) || listCompressions.Count>PdfPagePictures.MAX_PAGES
					|| listCompressions.Exists(x => x==TiffCompressions.FAX_GROUP_3_RLE || x==TiffCompressions.FAX_GROUP_3);
			}
			PdfFacts pdfFacts=PdfPagePictures.GetFacts(arrayBytes);
			return !pdfFacts.IsOpened || !pdfFacts.MayPrint || pdfFacts.CountPages>PdfPagePictures.MAX_PAGES || PdfFormAppearances.GetState(arrayBytes,logContext)!=PdfFormState.Complete;
		}

		///<summary>What a claim gets of one file: the file as it is, or a PDF's or TIFF's pages as pictures. extension: of the bytes, which can be another one than the file's in the patient's images.
		///isPicturesOnly: the claim goes through the OpenPMS API, which prints pictures only. isPagesPrinted: through the API, which prints the pages of a PDF and a TIFF too. Neither: another connection, which
		///gets each file as it is. Throws as GetPagePictures.</summary>
		public static List<(byte[] FileBytes,string Extension,string DisplayedFileName)> GetToAttach(byte[] arrayBytes,string extension,string displayedFileName,bool isPicturesOnly,bool isPagesPrinted,
			string logContext)
		{
			List<(byte[] FileBytes,string Extension,string DisplayedFileName)> listToAttach=new List<(byte[] FileBytes,string Extension,string DisplayedFileName)>();
			string fileName="file"+extension;
			if(!IsPaged(fileName) || !(isPicturesOnly || (isPagesPrinted && NeedsPictures(fileName,arrayBytes,logContext)))) {
				listToAttach.Add((arrayBytes,extension,displayedFileName));
				return listToAttach;
			}
			List<byte[]> listPages=GetPagePictures(fileName,arrayBytes,logContext);
			for(int i=0;i<listPages.Count;i++) {
				listToAttach.Add((listPages[i],".png",GetPageDisplayName(displayedFileName,i,listPages.Count)));
			}
			return listToAttach;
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
			if(PdfFormAppearances.GetState(arrayBytes,logContext)==PdfFormState.Missing) {//PDFium would draw what is filled in empty, and nobody would notice
				arrayBytes=PdfFormAppearances.MakeCopyToDraw(arrayBytes,logContext)
					??throw new InvalidOperationException("The PDF is a form, and not everything that is filled in in it can be drawn. "+TEXT_PRINT_TO_PDF);
			}
			using PdfPagePicturesResult result=PdfPagePictures.DrawPages(arrayBytes,PdfPagePictures.MAX_SIDE_PIXELS,logContext);
			if(result.NeedsPassword) {
				throw new InvalidOperationException("The PDF needs a password. "+TEXT_PRINT_TO_PDF);
			}
			if(!result.IsOpened) {
				throw new InvalidOperationException("The PDF could not be opened.");
			}
			if(result.CountPages>PdfPagePictures.MAX_PAGES) {
				throw new InvalidOperationException("The PDF has more than "+PdfPagePictures.MAX_PAGES+" pages. Divide it, and attach the parts.");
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
					throw new InvalidOperationException("The TIFF has more than "+PdfPagePictures.MAX_PAGES+" pages. Divide it, and attach the parts.");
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
