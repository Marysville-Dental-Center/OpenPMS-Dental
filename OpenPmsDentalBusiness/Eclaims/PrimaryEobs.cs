// PRIMARY-EOB (docs/specs/primary-eob-attach.md, section 1; docs/port-notes/PRIMARY-EOB.md): a secondary claim's primary EOB pages in Attach Images.
// The primary claims are the claims of type P of the same patient with a claim procedure on one of the secondary's procedures, whatever their
// status; their insurance payments with EOB scans (eobattach) are the folders Attach Images shows, a payment paying several patients' claims being
// a bulk check. The picked pages of one payment become one attachment: a single picture page as it is, anything else one PDF made with PDFsharp,
// shown as PrimaryEOB_<payment date>_<pages>p<extension>, which names no patient. The rules are here, without a window; the database is read only
// by GetPayments and ReadScanBytes. No data kept.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using CodeBase;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>One insurance payment of a secondary claim's primary claims that has EOB scans.</summary>
	public class PrimaryEobPayment {
		public ClaimPayment ClaimPayment=new ClaimPayment();
		///<summary>The payment's EOB scans in the order they were scanned (EobAttaches.Refresh, oldest first).</summary>
		public List<EobAttach> ListEobAttaches=new List<EobAttach>();
		///<summary>The patients other than the claim's whose claims the payment pays.</summary>
		public int CountOtherPatients;
		///<summary>True when the payment pays other patients' claims too: its scans show them, and the API never sends one by itself.</summary>
		public bool IsBulkCheck => CountOtherPatients>0;
	}

	///<summary>What a scan of a payment's EOB is to Attach Images.</summary>
	public enum PrimaryEobScanKind {
		///<summary>A JPEG, PNG, BMP or GIF picture: one page.</summary>
		Picture,
		///<summary>A PDF: one page for each of its pages.</summary>
		Pdf,
		///<summary>A TIFF or any other file: one tile that cannot be picked.</summary>
		Unsendable,
	}

	///<summary>A page picked in Attach Images: a scan, and for a PDF the page's index.</summary>
	public class PrimaryEobPage {
		public long EobAttachNum;
		///<summary>The scan's file name, for its kind and extension (never shown or logged).</summary>
		public string FileName="";
		///<summary>The page of a PDF, from 0; ignored for a picture.</summary>
		public int IdxPdfPage;
	}

	///<summary>An attachment made from picked pages: its bytes, its extension and its shown name.</summary>
	public class PrimaryEobFile {
		public byte[] FileBytes=Array.Empty<byte>();
		///<summary>Lower case, with the dot (".pdf", ".jpg").</summary>
		public string Extension="";
		public int CountPages;
		public string DisplayedFileName="";
	}

	///<summary>The rules of a secondary claim's primary EOB pages (PRIMARY-EOB).</summary>
	public static class PrimaryEobs {
		///<summary>The largest scan read whole into memory: a scanned EOB of a few pages is far smaller, and a larger file would hold the program's
		///memory for one picker. It protects the program and does not shape how the practice runs, so it is a constant, not a setting.</summary>
		public const int MAX_SCAN_BYTES=50*1024*1024;
		///<summary>The pictures a scan may be, one page each.</summary>
		private static readonly string[] _arrayPictureExtensions={ ".jpg",".jpeg",".png",".bmp",".gif" };
		///<summary>The start of a shown name the API takes as a primary EOB (OpenPmsApiClaimAttachments.IsEobName).</summary>
		public const string DISPLAYED_PREFIX="PrimaryEOB_";
		///<summary>A US letter page in PDF points (72 a inch), the page a picture is placed on.</summary>
		private const double LETTER_WIDTH_POINTS=612;
		private const double LETTER_HEIGHT_POINTS=792;

		#region The primary claims and their payments
		///<summary>The secondary's primary claims: the claims of type P of the same patient that have a claim procedure on one of the secondary's
		///procedures, whatever their status, in ClaimNum order. listClaimProcs and listClaims are the patient's (ClaimProcs.Refresh, Claims.Refresh).
		///</summary>
		public static List<long> GetPrimaryClaimNums(Claim claimSecondary,IEnumerable<ClaimProc> listClaimProcs,IEnumerable<Claim> listClaims) {
			List<ClaimProc> listClaimProcsAll=listClaimProcs.ToList();
			HashSet<long> hashSetProcNums=listClaimProcsAll.Where(x => x.ClaimNum==claimSecondary.ClaimNum && x.ProcNum>0).Select(x => x.ProcNum).ToHashSet();
			HashSet<long> hashSetClaimNumsOnProcs=listClaimProcsAll.Where(x => x.ClaimNum>0 && hashSetProcNums.Contains(x.ProcNum)).Select(x => x.ClaimNum)
				.ToHashSet();
			return listClaims.Where(x => x.ClaimType=="P" && x.PatNum==claimSecondary.PatNum && x.ClaimNum!=claimSecondary.ClaimNum
					&& hashSetClaimNumsOnProcs.Contains(x.ClaimNum))
				.Select(x => x.ClaimNum).Distinct().OrderBy(x => x).ToList();
		}

		///<summary>The primary claims' insurance payments: the distinct ClaimPaymentNum above 0 of their claim procedures (a payment by total too,
		///whose claim procedure has no procedure), in ClaimPaymentNum order.</summary>
		public static List<long> GetClaimPaymentNums(IEnumerable<long> listClaimNumsPrimary,IEnumerable<ClaimProc> listClaimProcs) {
			HashSet<long> hashSetClaimNums=listClaimNumsPrimary.ToHashSet();
			return listClaimProcs.Where(x => hashSetClaimNums.Contains(x.ClaimNum) && x.ClaimPaymentNum>0).Select(x => x.ClaimPaymentNum).Distinct()
				.OrderBy(x => x).ToList();
		}

		///<summary>The payments that have EOB scans, each with its scans and the count of other patients it pays, by check date, then number.
		///Payments with no scans, or that cannot be read, are left out. funcGetPatNumsPaid gives the patients of the claims a payment pays
		///(Claims.GetAttachedToPayment).</summary>
		public static List<PrimaryEobPayment> BuildPayments(long patNum,IEnumerable<long> listClaimPaymentNums,Func<long,ClaimPayment?> funcGetPayment,
			Func<long,List<EobAttach>> funcGetEobAttaches,Func<long,IEnumerable<long>> funcGetPatNumsPaid)
		{
			List<PrimaryEobPayment> listPayments=new List<PrimaryEobPayment>();
			foreach(long claimPaymentNum in listClaimPaymentNums.Distinct()) {
				List<EobAttach> listEobAttaches=funcGetEobAttaches(claimPaymentNum);
				if(listEobAttaches==null || listEobAttaches.Count==0) {
					continue;
				}
				ClaimPayment? claimPayment=funcGetPayment(claimPaymentNum);
				if(claimPayment==null) {
					continue;
				}
				PrimaryEobPayment primaryEobPayment=new PrimaryEobPayment();
				primaryEobPayment.ClaimPayment=claimPayment;
				primaryEobPayment.ListEobAttaches=listEobAttaches.OrderBy(x => x.DateTCreated).ThenBy(x => x.EobAttachNum).ToList();
				primaryEobPayment.CountOtherPatients=funcGetPatNumsPaid(claimPaymentNum).Where(x => x>0 && x!=patNum).Distinct().Count();
				listPayments.Add(primaryEobPayment);
			}
			return listPayments.OrderBy(x => x.ClaimPayment.CheckDate).ThenBy(x => x.ClaimPayment.ClaimPaymentNum).ToList();
		}

		///<summary>The secondary claim's primary claims' insurance payments with EOB scans. Empty for a claim that is not a
		///secondary (ClaimType S) or not saved.</summary>
		public static List<PrimaryEobPayment> GetPayments(Claim claimSecondary) {
			if(claimSecondary==null || claimSecondary.ClaimType!="S" || claimSecondary.ClaimNum==0 || claimSecondary.PatNum==0) {
				return new List<PrimaryEobPayment>();
			}
			List<ClaimProc> listClaimProcs=ClaimProcs.Refresh(claimSecondary.PatNum);
			List<Claim> listClaims=Claims.Refresh(claimSecondary.PatNum);
			List<long> listClaimNumsPrimary=GetPrimaryClaimNums(claimSecondary,listClaimProcs,listClaims);
			List<long> listClaimPaymentNums=GetClaimPaymentNums(listClaimNumsPrimary,listClaimProcs);
			return BuildPayments(claimSecondary.PatNum,listClaimPaymentNums,x => ClaimPayments.GetOne(x),x => EobAttaches.Refresh(x),
				x => Api.ClaimsArea.ClaimProcRows.IsOn() ? Api.ClaimsArea.ClaimProcRows.GetOfPayment(x).Where(y => y.ClaimNum>0).Select(y => y.PatNum) : Claims.GetAttachedToPayment(x).Select(y => y.PatNum));
		}
		#endregion The primary claims and their payments

		#region Words
		///<summary>The folder's title: "Primary EOB: carrier, check number, date, amount" (the date and amount as the person's culture writes them);
		///the parts the payment does not have are left out.</summary>
		public static string GetFolderTitle(PrimaryEobPayment primaryEobPayment) {
			ClaimPayment claimPayment=primaryEobPayment.ClaimPayment;
			List<string> listParts=new List<string>();
			if(!string.IsNullOrWhiteSpace(claimPayment.CarrierName)) {
				listParts.Add(claimPayment.CarrierName.Trim());
			}
			if(!string.IsNullOrWhiteSpace(claimPayment.CheckNum)) {
				listParts.Add(Lans.g("PrimaryEobs","check")+" "+claimPayment.CheckNum.Trim());
			}
			if(claimPayment.CheckDate.Year>1880) {
				listParts.Add(claimPayment.CheckDate.ToShortDateString());
			}
			listParts.Add(claimPayment.CheckAmt.ToStringNetFx("c"));
			return Lans.g("PrimaryEobs","Primary EOB")+": "+string.Join(", ",listParts);
		}

		///<summary>The folder's note, one line each, or none: for a bulk check "(also pays n other patients: pick this patient's pages)"; when the
		///claim already has an attachment the API takes as its EOB, "(the claim already has a primary EOB attached)".</summary>
		public static List<string> GetFolderNoteLines(PrimaryEobPayment primaryEobPayment,bool hasEobAttached) {
			List<string> listLines=new List<string>();
			if(primaryEobPayment.IsBulkCheck) {
				string patients=primaryEobPayment.CountOtherPatients==1 ? Lans.g("PrimaryEobs","other patient") : Lans.g("PrimaryEobs","other patients");
				listLines.Add("("+Lans.g("PrimaryEobs","also pays")+" "+primaryEobPayment.CountOtherPatients.ToString(CultureInfo.CurrentCulture)+" "+patients
					+": "+Lans.g("PrimaryEobs","pick this patient's pages")+")");
			}
			if(hasEobAttached) {
				listLines.Add("("+Lans.g("PrimaryEobs","the claim already has a primary EOB attached")+")");
			}
			return listLines;
		}

		///<summary>A tile's line under the picture: "Page n of total".</summary>
		public static string GetPageLine(int page,int countPages) {
			return Lans.g("PrimaryEobs","Page")+" "+page.ToString(CultureInfo.CurrentCulture)+" "+Lans.g("PrimaryEobs","of")+" "
				+countPages.ToString(CultureInfo.CurrentCulture);
		}

		///<summary>The tile of a scan that cannot be sent: "This file cannot be sent as the EOB (.tif)".</summary>
		public static string GetUnsendableText(string fileName) {
			return Lans.g("PrimaryEobs","This file cannot be sent as the EOB")+" ("+GetExtension(fileName)+")";
		}

		///<summary>The attachment's shown name: PrimaryEOB_ + the payment's date (yyyy-MM-dd) + _ + the page count + p + the extension, e.g.
		///PrimaryEOB_2026-12-10_2p.pdf. It names no patient; the API takes it as the EOB.</summary>
		public static string GetDisplayedFileName(DateTime datePayment,int countPages,string extension) {
			return DISPLAYED_PREFIX+datePayment.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+"_"+countPages.ToString(CultureInfo.InvariantCulture)+"p"
				+extension.ToLowerInvariant();
		}
		#endregion Words

		#region Scans
		///<summary>The file's extension, lower case (".pdf"), or "" when it has none or cannot be read.</summary>
		public static string GetExtension(string? fileName) {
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

		///<summary>What the scan is, by its file name's extension: a picture (JPEG, PNG, BMP, GIF), a PDF, or a file that cannot be sent (a TIFF or
		///any other).</summary>
		public static PrimaryEobScanKind GetScanKind(string? fileName) {
			string extension=GetExtension(fileName);
			if(extension==".pdf") {
				return PrimaryEobScanKind.Pdf;
			}
			if(_arrayPictureExtensions.Contains(extension,StringComparer.Ordinal)) {
				return PrimaryEobScanKind.Picture;
			}
			return PrimaryEobScanKind.Unsendable;
		}

		///<summary>The scan's bytes from where the program keeps EOB scans (the A to Z folder's EOBs folder, the database, or cloud storage, as
		///EobAttaches.GetPath reads them, but without a temporary file), or null with the reason in refusal: a file larger than MAX_SCAN_BYTES is
		///never read whole. Throws the storage's exceptions (IOException, UnauthorizedAccessException, FormatException) to the caller, which logs
		///them without the file's name.</summary>
		public static byte[]? ReadScanBytes(EobAttach eobAttach,out string refusal) {
			refusal="";
			byte[]? arrayBytes;
			if(Api.ClaimsArea.ClaimAttachStore.IsOn || Api.ImagesArea.ImageFiles.IsOn) {//READS-RD6, READS-PAYMENTS: wherever the practice keeps the file
				try {
					arrayBytes=Api.ClaimsArea.ClaimAttachStore.ReadEobFile(eobAttach.EobAttachNum,MAX_SCAN_BYTES);
				}
				catch(Api.ApiException ex) {
					refusal="the OpenPMS API did not give it: "+ex.ToLogLine();
					return null;
				}
			}
			else if(PrefC.AtoZfolderUsed==DataStorageType.InDatabase) {
				string rawBase64=eobAttach.RawBase64??"";
				if((long)rawBase64.Length/4*3>MAX_SCAN_BYTES) {
					refusal="larger than "+MAX_SCAN_BYTES.ToString(CultureInfo.InvariantCulture)+" bytes";
					return null;
				}
				try {
					arrayBytes=ImagesInDatabase.FromRawBase64Eob(rawBase64);
				}
				catch(ImageInDatabaseException) {
					refusal="it was cut when it was stored";
					return null;
				}
			}
			else if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ) {
				string? path=StoredFiles.TryGetPath(ImageStore.GetEobFolder(),eobAttach);
				if(path==null) {
					refusal="its stored name is not the name of a file";
					return null;
				}
				FileInfo fileInfo=new FileInfo(path);
				if(!fileInfo.Exists) {
					refusal="the file is not in the EOBs folder";
					return null;
				}
				if(fileInfo.Length>MAX_SCAN_BYTES) {
					refusal="larger than "+MAX_SCAN_BYTES.ToString(CultureInfo.InvariantCulture)+" bytes";
					return null;
				}
				arrayBytes=File.ReadAllBytes(path);
			}
			else {
				if(StoredFiles.TryGetPath(ImageStore.GetEobFolder(),eobAttach)==null) {
					refusal="its stored name is not the name of a file";
					return null;
				}
				arrayBytes=CloudStorage.Download(ImageStore.GetEobFolder(),eobAttach.FileName);
			}
			if(arrayBytes==null || arrayBytes.Length==0) {
				refusal="the file is empty or missing";
				return null;
			}
			if(arrayBytes.Length>MAX_SCAN_BYTES) {
				refusal="larger than "+MAX_SCAN_BYTES.ToString(CultureInfo.InvariantCulture)+" bytes";
				return null;
			}
			return arrayBytes;
		}
		#endregion Scans

		#region Making the attachment
		///<summary>The attachment of one payment's picked pages, in the order given: a single picture page is the scan's bytes as they are; anything
		///else is one PDF made with PDFsharp, its PDF pages imported unchanged and its picture pages placed each on a letter page (portrait or
		///landscape as the picture is), fitted. funcGetScanBytes gives a scan's bytes by EobAttachNum. Throws for a scan that cannot be read
		///(PDFsharp's or GDI+'s exceptions, InvalidOperationException for a page that is not in its PDF or a scan that cannot be sent): the
		///attachment is then not made at all.</summary>
		public static PrimaryEobFile MakeFile(IReadOnlyList<PrimaryEobPage> listPages,DateTime datePayment,Func<long,byte[]> funcGetScanBytes) {
			if(listPages==null || listPages.Count==0) {
				throw new InvalidOperationException("No pages were picked.");
			}
			if(listPages.Any(x => GetScanKind(x.FileName)==PrimaryEobScanKind.Unsendable)) {
				throw new InvalidOperationException("A picked page is of a scan that cannot be sent.");
			}
			PrimaryEobFile primaryEobFile=new PrimaryEobFile();
			primaryEobFile.CountPages=listPages.Count;
			if(listPages.Count==1 && GetScanKind(listPages[0].FileName)==PrimaryEobScanKind.Picture) {
				primaryEobFile.FileBytes=funcGetScanBytes(listPages[0].EobAttachNum);
				primaryEobFile.Extension=GetExtension(listPages[0].FileName);
			}
			else {
				primaryEobFile.FileBytes=MakePdf(listPages,funcGetScanBytes);
				primaryEobFile.Extension=".pdf";
			}
			primaryEobFile.DisplayedFileName=GetDisplayedFileName(datePayment,primaryEobFile.CountPages,primaryEobFile.Extension);
			return primaryEobFile;
		}

		private static byte[] MakePdf(IReadOnlyList<PrimaryEobPage> listPages,Func<long,byte[]> funcGetScanBytes) {
			PdfSharpSetup.Init();
			Dictionary<long,PdfDocument> dictPdfs=new Dictionary<long,PdfDocument>();
			List<MemoryStream> listMemoryStreams=new List<MemoryStream>();
			try {
				using PdfDocument pdfDocumentOut=new PdfDocument();
				foreach(PrimaryEobPage primaryEobPage in listPages) {
					if(GetScanKind(primaryEobPage.FileName)==PrimaryEobScanKind.Pdf) {
						if(!dictPdfs.TryGetValue(primaryEobPage.EobAttachNum,out PdfDocument? pdfDocumentIn)) {
							MemoryStream memoryStream=new MemoryStream(funcGetScanBytes(primaryEobPage.EobAttachNum),writable:false);
							listMemoryStreams.Add(memoryStream);
							pdfDocumentIn=PdfReader.Open(memoryStream,PdfDocumentOpenMode.Import);
							dictPdfs[primaryEobPage.EobAttachNum]=pdfDocumentIn;
						}
						if(primaryEobPage.IdxPdfPage<0 || primaryEobPage.IdxPdfPage>=pdfDocumentIn.PageCount) {
							throw new InvalidOperationException("The picked page is not in its PDF.");
						}
						pdfDocumentOut.AddPage(pdfDocumentIn.Pages[primaryEobPage.IdxPdfPage]);
						continue;
					}
					AddPicturePage(pdfDocumentOut,funcGetScanBytes(primaryEobPage.EobAttachNum));
				}
				using MemoryStream memoryStreamOut=new MemoryStream();
				pdfDocumentOut.Save(memoryStreamOut,closeStream:false);
				return memoryStreamOut.ToArray();
			}
			finally {
				foreach(PdfDocument pdfDocument in dictPdfs.Values) {
					pdfDocument.Dispose();
				}
				foreach(MemoryStream memoryStream in listMemoryStreams) {
					memoryStream.Dispose();
				}
			}
		}

		///<summary>The picture on a letter page of its own (landscape when it is wider than high), fitted and centred, its proportions kept; the
		///picture as PDFsharp takes it (ImageHelper.GetBitmapPDF).</summary>
		private static void AddPicturePage(PdfDocument pdfDocument,byte[] arrayBytes) {
			using MemoryStream memoryStreamFile=new MemoryStream(arrayBytes,writable:false);
			using Image image=Image.FromStream(memoryStreamFile);
			using Bitmap bitmapOriginal=new Bitmap(image);
			using MemoryStream memoryStream=new MemoryStream();
			using Bitmap bitmapPdf=ImageHelper.GetBitmapPDF(bitmapOriginal,image.RawFormat,memoryStream);
			using XImage xImage=XImage.FromGdiPlusImage(bitmapPdf);
			bool isLandscape=bitmapPdf.Width>bitmapPdf.Height;
			PdfPage pdfPage=pdfDocument.AddPage();
			pdfPage.Width=XUnit.FromPoint(isLandscape ? LETTER_HEIGHT_POINTS : LETTER_WIDTH_POINTS);
			pdfPage.Height=XUnit.FromPoint(isLandscape ? LETTER_WIDTH_POINTS : LETTER_HEIGHT_POINTS);
			double widthPage=pdfPage.Width.Point;
			double heightPage=pdfPage.Height.Point;
			double scale=Math.Min(widthPage/bitmapPdf.Width,heightPage/bitmapPdf.Height);
			double width=bitmapPdf.Width*scale;
			double height=bitmapPdf.Height*scale;
			using XGraphics xGraphics=XGraphics.FromPdfPage(pdfPage);
			xGraphics.DrawImage(xImage,(widthPage-width)/2,(heightPage-height)/2,width,height);
		}
		#endregion Making the attachment
	}
}
