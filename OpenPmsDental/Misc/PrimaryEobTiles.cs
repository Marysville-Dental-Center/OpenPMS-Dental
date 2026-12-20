// PRIMARY-EOB (docs/specs/primary-eob-attach.md, section 1; docs/port-notes/PRIMARY-EOB.md): Attach Images' EOB folders. Each insurance payment of a
// secondary claim's primary claims that has EOB scans is a folder, titled with the payment, a bulk check's words on a second header line; its tiles
// are the scans' pages in the order they were scanned: a picture (JPEG, PNG, BMP, GIF) is one page, a PDF one tile for each page drawn by PDFium
// (PdfPagePictures), a TIFF or any other file one tile that cannot be picked. A page's line is "Page n of total". The scans are read and drawn off
// the UI thread (LoadScan); the folders are built without a window (BuildGroups). No data kept.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDental {
	///<summary>One EOB scan as Attach Images shows it: its bytes (kept for the preview and the attachment), and a thumbnail for each page.</summary>
	public sealed class PrimaryEobScan:IDisposable {
		public EobAttach EobAttach=new EobAttach();
		public PrimaryEobScanKind Kind;
		///<summary>The file's bytes; null when it could not be read or cannot be sent.</summary>
		public byte[]? FileBytes;
		///<summary>A thumbnail for each page that can be picked, fitted into the picker's square (null for a page PDFium could not draw). Empty for
		///a scan that cannot be sent or read. BuildGroups hands them to the picker's tiles.</summary>
		public List<Bitmap?> ListThumbnails=new List<Bitmap?>();
		///<summary>The tile's text of a scan that cannot be picked ("" for one that can).</summary>
		public string TextNoPicture="";

		public bool IsPickable => TextNoPicture=="" && FileBytes!=null && ListThumbnails.Count>0;

		public void Dispose() {
			foreach(Bitmap? bitmap in ListThumbnails) {
				bitmap?.Dispose();
			}
			ListThumbnails.Clear();
		}
	}

	///<summary>A tile's Tag in an EOB folder: the payment, the page and its scan. The scan is Attach Images' (it disposes it), not the tag's.</summary>
	public sealed class PrimaryEobTag {
		public PrimaryEobPayment Payment { get; }
		public PrimaryEobPage Page { get; }
		public PrimaryEobScan Scan { get; }

		public PrimaryEobTag(PrimaryEobPayment payment,PrimaryEobPage page,PrimaryEobScan scan) {
			Payment=payment;
			Page=page;
			Scan=scan;
		}
	}

	///<summary>Attach Images' EOB folders (PRIMARY-EOB).</summary>
	public static class PrimaryEobTiles {
		private const string LOG_DIRECTORY="ClaimAttach";

		///<summary>The scan read (funcRead: its bytes or null with the reason; PrimaryEobs.ReadScanBytes in the program) and its pages drawn at the
		///picker's picture size, fitted into squares of colorBack. Never throws for a bad file: it is one tile saying so, and the log gets the
		///reason with the scan's number, never its file name. Call it off the UI thread.</summary>
		public static PrimaryEobScan LoadScan(EobAttach eobAttach,Func<EobAttach,(byte[]? arrayBytes,string refusal)> funcRead,int sizePicture,
			Color colorBack)
		{
			PrimaryEobScan scan=new PrimaryEobScan();
			scan.EobAttach=eobAttach;
			scan.Kind=PrimaryEobs.GetScanKind(eobAttach.FileName);
			string logContext="eobattach "+eobAttach.EobAttachNum;
			if(scan.Kind==PrimaryEobScanKind.Unsendable) {
				scan.TextNoPicture=PrimaryEobs.GetUnsendableText(eobAttach.FileName);
				return scan;
			}
			byte[]? arrayBytes;
			string refusal;
			try {
				(arrayBytes,refusal)=funcRead(eobAttach);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is FormatException || ex is ODException
				|| ex is ArgumentException || ex is InvalidOperationException)
			{
				arrayBytes=null;
				refusal=ex.GetType().Name;
			}
			if(arrayBytes==null) {
				Logger.WriteLine("PRIMARY-EOB: "+logContext+" was not read: "+refusal,LOG_DIRECTORY);
				scan.TextNoPicture=Lans.g("PrimaryEobs","This scan cannot be read");
				return scan;
			}
			if(scan.Kind==PrimaryEobScanKind.Pdf) {
				using PdfPagePicturesResult result=PdfPagePictures.DrawPages(arrayBytes,sizePicture,logContext);
				if(!result.IsOpened) {
					scan.TextNoPicture=Lans.g("PrimaryEobs","This PDF cannot be read");
					return scan;
				}
				foreach(Bitmap? bitmapPage in result.ListBitmaps) {
					scan.ListThumbnails.Add(bitmapPage==null ? null : FormImageSelectClaimAttach.FitInSquare(bitmapPage,sizePicture,colorBack));
				}
				scan.FileBytes=arrayBytes;
				return scan;
			}
			Bitmap? bitmapPicture=ReadPicture(arrayBytes,logContext);
			if(bitmapPicture==null) {
				scan.TextNoPicture=Lans.g("PrimaryEobs","This picture cannot be read");
				return scan;
			}
			using(bitmapPicture) {
				scan.ListThumbnails.Add(FormImageSelectClaimAttach.FitInSquare(bitmapPicture,sizePicture,colorBack));
			}
			scan.FileBytes=arrayBytes;
			return scan;
		}

		///<summary>The picture of a scan's bytes, or null when GDI+ cannot read it (the reason in the log with logContext).</summary>
		public static Bitmap? ReadPicture(byte[] arrayBytes,string logContext) {
			try {
				using MemoryStream memoryStream=new MemoryStream(arrayBytes,writable:false);
				using Image image=Image.FromStream(memoryStream);
				return new Bitmap(image);
			}
			catch(Exception ex) when(ex is ArgumentException || ex is OutOfMemoryException || ex is System.Runtime.InteropServices.ExternalException) {
				Logger.WriteLine("PRIMARY-EOB: the picture of "+logContext+" was not read: "+ex.GetType().Name,LOG_DIRECTORY);
				return null;
			}
		}

		///<summary>The page's picture for the preview, its long side sizeLongSide (at most PdfPagePictures.MAX_SIDE_PIXELS for a PDF), or null.
		///Call it off the UI thread.</summary>
		public static Bitmap? DrawPreview(PrimaryEobTag tag,int sizeLongSide) {
			if(tag.Scan.FileBytes==null) {
				return null;
			}
			string logContext="eobattach "+tag.Scan.EobAttach.EobAttachNum;
			if(tag.Scan.Kind==PrimaryEobScanKind.Pdf) {
				return PdfPagePictures.DrawPage(tag.Scan.FileBytes,tag.Page.IdxPdfPage,sizeLongSide,logContext);
			}
			return ReadPicture(tag.Scan.FileBytes,logContext);
		}

		///<summary>One folder for each payment, in the order given, with its scans' tiles in their order: the title (PrimaryEobs.GetFolderTitle),
		///the note lines (a bulk check, an EOB already attached), a tile for each page that can be picked ("Page n of total", total the folder's
		///pages) with its thumbnail, which the tile then owns, and one tile that cannot be picked for each scan that cannot be sent or read, with
		///no line.</summary>
		public static List<ThumbnailPicker.Group> BuildGroups(IReadOnlyList<(PrimaryEobPayment payment,List<PrimaryEobScan> listScans)> listPayments,
			bool hasEobAttached)
		{
			List<ThumbnailPicker.Group> listGroups=new List<ThumbnailPicker.Group>();
			foreach((PrimaryEobPayment payment,List<PrimaryEobScan> listScans) in listPayments) {
				ThumbnailPicker.Group group=new ThumbnailPicker.Group();
				group.Title=PrimaryEobs.GetFolderTitle(payment);
				group.ListNoteLines=PrimaryEobs.GetFolderNoteLines(payment,hasEobAttached);
				int countPages=listScans.Where(x => x.IsPickable).Sum(x => x.ListThumbnails.Count);
				int page=0;
				foreach(PrimaryEobScan scan in listScans) {
					if(!scan.IsPickable) {
						ThumbnailPicker.Tile tileNot=new ThumbnailPicker.Tile();
						tileNot.IsPickable=false;
						tileNot.TextNoPicture=scan.TextNoPicture;
						group.ListTiles.Add(tileNot);
						continue;
					}
					for(int i=0;i<scan.ListThumbnails.Count;i++) {
						page++;
						ThumbnailPicker.Tile tile=new ThumbnailPicker.Tile();
						tile.Tag=new PrimaryEobTag(payment,
							new PrimaryEobPage { EobAttachNum=scan.EobAttach.EobAttachNum,FileName=scan.EobAttach.FileName,IdxPdfPage=i },scan);
						tile.Line1=PrimaryEobs.GetPageLine(page,countPages);
						tile.Bitmap=scan.ListThumbnails[i];
						if(tile.Bitmap==null) {
							tile.TextNoPicture=Lans.g("PrimaryEobs","No picture");
						}
						scan.ListThumbnails[i]=null;//the tile owns it now
						group.ListTiles.Add(tile);
					}
				}
				listGroups.Add(group);
			}
			return listGroups;
		}

		///<summary>The attachment of each payment's picked pages, in the order shown, the payments in the order their first page is shown.</summary>
		public static List<(PrimaryEobPayment payment,List<PrimaryEobTag> listTags)> GroupByPayment(IEnumerable<PrimaryEobTag> listTagsPicked) {
			List<(PrimaryEobPayment payment,List<PrimaryEobTag> listTags)> listResult=new List<(PrimaryEobPayment payment,List<PrimaryEobTag> listTags)>();
			foreach(PrimaryEobTag tag in listTagsPicked) {
				int idx=listResult.FindIndex(x => ReferenceEquals(x.payment,tag.Payment));
				if(idx<0) {
					listResult.Add((tag.Payment,new List<PrimaryEobTag>()));
					idx=listResult.Count-1;
				}
				listResult[idx].listTags.Add(tag);
			}
			return listResult;
		}
	}
}
