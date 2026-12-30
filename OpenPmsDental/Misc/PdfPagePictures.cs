// PRIMARY-EOB (docs/specs/primary-eob-attach.md, section 1, "PDFium"; docs/port-notes/PRIMARY-EOB.md): pictures of a PDF's pages, drawn by PDFium,
// Google's PDF engine (https://pdfium.googlesource.com/pdfium, BSD 3-Clause), whose pdfium.dll (x64) comes from the pdfium-binaries project's NuGet
// package bblanchon.PDFium.Win32 and ships beside the program. Attach Images shows a payment's EOB scan that is a PDF as one tile for each page.
// PDFium is not thread-safe: every call goes through one lock, so one thread at a time uses it; the callers call off the UI thread. The PDF is
// untrusted input: at most MAX_FILE_BYTES are read, MAX_PAGES pages drawn, each no larger than MAX_SIDE_PIXELS on its long side; a file PDFium
// cannot open is a result with its reason for the log, never the file's name. No data kept.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using CodeBase;

namespace OpenPmsDental {
	///<summary>What PdfPagePictures drew: the pages' pictures in order, the PDF's page count, or the reason it could not.</summary>
	public sealed class PdfPagePicturesResult:IDisposable {
		///<summary>The pictures of the pages drawn (at most PdfPagePictures.MAX_PAGES), in page order. A page PDFium could not draw is null.
		///The caller owns them (Dispose disposes those still here).</summary>
		public List<Bitmap?> ListBitmaps=new List<Bitmap?>();
		///<summary>The PDF's page count (may be more than the pages drawn); 0 when it could not be opened.</summary>
		public int CountPages;
		///<summary>"" when the PDF was opened; otherwise why not, for the log (no file name).</summary>
		public string Failure="";
		///<summary>It was not opened because it needs a password.</summary>
		public bool NeedsPassword;

		public bool IsOpened => Failure=="";

		public void Dispose() {
			foreach(Bitmap? bitmap in ListBitmaps) {
				bitmap?.Dispose();
			}
			ListBitmaps.Clear();
		}
	}

	///<summary>CLAIM-FILES: what PDFium says of a PDF without drawing it.</summary>
	public sealed class PdfFacts {
		///<summary>False: it could not be read, or needs a password.</summary>
		public bool IsOpened;
		public int CountPages;
		///<summary>False when whoever protected it does not let it be printed.</summary>
		public bool MayPrint;
	}

	///<summary>Pictures of a PDF's pages, drawn by PDFium (PRIMARY-EOB).</summary>
	public static class PdfPagePictures {
		///<summary>The largest PDF read: a scanned EOB of a few pages is far smaller, and PDFium keeps the whole file in memory while it draws. It
		///protects the program and does not shape how the practice runs, so it is a constant, not a setting.</summary>
		public const int MAX_FILE_BYTES=OpenPmsDentalBusiness.Eclaims.PrimaryEobs.MAX_SCAN_BYTES;
		///<summary>The most pages drawn of one PDF: an EOB has a few; each picture holds memory, and a picker of thousands of tiles helps nobody.
		///A constant for the same reason.</summary>
		public const int MAX_PAGES=200;
		///<summary>The longest side of a page's picture, in pixels: enough to read a letter page on a large screen (about 240 dots an inch), and a
		///page claiming to be huge cannot make a picture that fills the memory. A constant for the same reason.</summary>
		public const int MAX_SIDE_PIXELS=2000;
		///<summary>PDFium is not thread-safe: one call at a time, whichever thread makes it.</summary>
		private static readonly object _lockPdfium=new object();
		private const string LOG_DIRECTORY="ClaimAttach";

		#region PDFium
		private const string DLL="pdfium.dll";
		private const int FPDFBitmap_BGRA=4;
		private const int FPDF_ANNOT=0x01;
		private const uint COLOR_WHITE=0xFFFFFFFF;
		private const uint ERROR_PASSWORD=4;
		///<summary>Bit 3 of a protected PDF's permissions (ISO 32000, table 22).</summary>
		private const uint PERMISSION_PRINT=0x04;

		///<summary>PDFium's functions (public/fpdfview.h of the PDFium the package is built from).</summary>
		private static class NativeMethods {
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern void FPDF_InitLibrary();
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern IntPtr FPDF_LoadMemDocument(IntPtr data_buf,int size,IntPtr password);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern uint FPDF_GetLastError();
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern int FPDF_GetPageCount(IntPtr document);
			///<summary>All bits when the PDF is not protected.</summary>
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern uint FPDF_GetDocPermissions(IntPtr document);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern IntPtr FPDF_LoadPage(IntPtr document,int page_index);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern float FPDF_GetPageWidthF(IntPtr page);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern float FPDF_GetPageHeightF(IntPtr page);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern IntPtr FPDFBitmap_CreateEx(int width,int height,int format,IntPtr first_scan,int stride);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern int FPDFBitmap_FillRect(IntPtr bitmap,int left,int top,int width,int height,uint color);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern void FPDF_RenderPageBitmap(IntPtr bitmap,IntPtr page,int start_x,int start_y,int size_x,int size_y,int rotate,int flags);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern void FPDFBitmap_Destroy(IntPtr bitmap);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern void FPDF_ClosePage(IntPtr page);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern void FPDF_CloseDocument(IntPtr document);
			//public/fpdf_formfill.h: the fields of a form are drawn by these and by nothing else, FPDF_RenderPageBitmap leaves them out
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern IntPtr FPDFDOC_InitFormFillEnvironment(IntPtr document,IntPtr formInfo);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern void FPDFDOC_ExitFormFillEnvironment(IntPtr hHandle);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern void FORM_OnAfterLoadPage(IntPtr page,IntPtr hHandle);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern void FORM_OnBeforeClosePage(IntPtr page,IntPtr hHandle);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern void FPDF_FFLDraw(IntPtr hHandle,IntPtr bitmap,IntPtr page,int start_x,int start_y,int size_x,int size_y,int rotate,int flags);
		}

		///<summary>FPDF_FORMFILLINFO with nothing in it but its version (1): no callback, each of which PDFium leaves out when it is missing, and no JavaScript. Larger than the structure, which has
		///about 35 members of 8 bytes. PDFium reads it until FPDFDOC_ExitFormFillEnvironment.</summary>
		private const int SIZE_FORM_INFO=1024;
		private const int VERSION_FORM_INFO=1;
		#endregion PDFium

		///<summary>Every page of the PDF (up to MAX_PAGES), each drawn so its long side is sizeLongSide pixels (at most MAX_SIDE_PIXELS), on white.
		///Never throws for a bad PDF: the result says why it could not be opened, and the log gets that reason with logContext (an ID, never a file
		///name). Call it off the UI thread.</summary>
		public static PdfPagePicturesResult DrawPages(byte[]? arrayBytes,int sizeLongSide,string logContext) {
			return Draw(arrayBytes,sizeLongSide,-1,logContext);
		}

		///<summary>One page of the PDF (from 0), drawn so its long side is sizeLongSide pixels (at most MAX_SIDE_PIXELS); null when it cannot be
		///drawn (the reason in the log, with logContext). Call it off the UI thread.</summary>
		public static Bitmap? DrawPage(byte[]? arrayBytes,int idxPage,int sizeLongSide,string logContext) {
			if(idxPage<0 || idxPage>=MAX_PAGES) {
				return null;
			}
			using PdfPagePicturesResult result=Draw(arrayBytes,sizeLongSide,idxPage,logContext);
			if(result.ListBitmaps.Count==0) {
				return null;
			}
			Bitmap? bitmap=result.ListBitmaps[0];
			result.ListBitmaps.Clear();//handed to the caller
			return bitmap;
		}

		///<summary>CLAIM-FILES: the page count and whether it may be printed. Never throws for a bad PDF.</summary>
		public static PdfFacts GetFacts(byte[]? arrayBytes) {
			PdfFacts pdfFacts=new PdfFacts();
			if(arrayBytes==null || arrayBytes.Length==0 || arrayBytes.Length>MAX_FILE_BYTES) {
				return pdfFacts;
			}
			try {
				lock(_lockPdfium) {
					NativeMethods.FPDF_InitLibrary();
					IntPtr pointerData=Marshal.AllocHGlobal(arrayBytes.Length);
					IntPtr document=IntPtr.Zero;
					try {
						Marshal.Copy(arrayBytes,0,pointerData,arrayBytes.Length);
						document=NativeMethods.FPDF_LoadMemDocument(pointerData,arrayBytes.Length,IntPtr.Zero);
						if(document!=IntPtr.Zero) {
							pdfFacts.CountPages=NativeMethods.FPDF_GetPageCount(document);
							pdfFacts.IsOpened=pdfFacts.CountPages>0;
							pdfFacts.MayPrint=(NativeMethods.FPDF_GetDocPermissions(document)&PERMISSION_PRINT)!=0;
						}
					}
					finally {
						if(document!=IntPtr.Zero) {
							NativeMethods.FPDF_CloseDocument(document);
						}
						Marshal.FreeHGlobal(pointerData);
					}
				}
			}
			catch(Exception ex) when(ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is BadImageFormatException) {
				Logger.WriteLine("CLAIM-FILES: PDFium could not be loaded: "+ex.GetType().Name,LOG_DIRECTORY);
				return new PdfFacts();
			}
			return pdfFacts;
		}

		///<summary>The size of a page of widthPoints by heightPoints drawn with its long side sizeLongSide pixels (clamped to 1..MAX_SIDE_PIXELS),
		///its proportions kept, each side at least 1 pixel; Size.Empty for a page whose size is not a positive finite number.</summary>
		public static Size GetPictureSize(float widthPoints,float heightPoints,int sizeLongSide) {
			if(!float.IsFinite(widthPoints) || !float.IsFinite(heightPoints) || widthPoints<=0 || heightPoints<=0) {
				return Size.Empty;
			}
			int sizeLong=Math.Clamp(sizeLongSide,1,MAX_SIDE_PIXELS);
			double scale=sizeLong/(double)Math.Max(widthPoints,heightPoints);
			int width=(int)Math.Clamp(Math.Round(widthPoints*scale),1,MAX_SIDE_PIXELS);
			int height=(int)Math.Clamp(Math.Round(heightPoints*scale),1,MAX_SIDE_PIXELS);
			return new Size(width,height);
		}

		///<summary>idxPageOnly -1: every page up to MAX_PAGES; else that page alone.</summary>
		private static PdfPagePicturesResult Draw(byte[]? arrayBytes,int sizeLongSide,int idxPageOnly,string logContext) {
			PdfPagePicturesResult result=new PdfPagePicturesResult();
			if(arrayBytes==null || arrayBytes.Length==0) {
				result.Failure="the file is empty";
			}
			else if(arrayBytes.Length>MAX_FILE_BYTES) {
				result.Failure="the file is larger than "+MAX_FILE_BYTES.ToString(CultureInfo.InvariantCulture)+" bytes";
			}
			else {
				try {
					lock(_lockPdfium) {
						DrawLocked(arrayBytes,sizeLongSide,idxPageOnly,result);
					}
				}
				catch(Exception ex) when(ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is BadImageFormatException) {
					result.Failure="PDFium could not be loaded: "+ex.GetType().Name;
				}
				catch(Exception ex) when(ex is OutOfMemoryException || ex is ArgumentException || ex is ExternalException) {
					result.Dispose();
					result.CountPages=0;
					result.Failure="a page could not be drawn: "+ex.GetType().Name;
				}
			}
			if(!result.IsOpened) {
				Logger.WriteLine("PRIMARY-EOB: the PDF of "+logContext+" was not drawn: "+result.Failure,LOG_DIRECTORY);
			}
			return result;
		}

		///<summary>Under the lock: the document loaded from a copy of the bytes in unmanaged memory (PDFium reads it while the document is open), its
		///pages drawn, everything closed and freed.</summary>
		private static void DrawLocked(byte[] arrayBytes,int sizeLongSide,int idxPageOnly,PdfPagePicturesResult result) {
			NativeMethods.FPDF_InitLibrary();//PDFium does nothing when it is already initialised
			IntPtr pointerData=Marshal.AllocHGlobal(arrayBytes.Length);
			IntPtr pointerFormInfo=Marshal.AllocHGlobal(SIZE_FORM_INFO);
			IntPtr document=IntPtr.Zero;
			IntPtr form=IntPtr.Zero;
			try {
				Marshal.Copy(new byte[SIZE_FORM_INFO],0,pointerFormInfo,SIZE_FORM_INFO);
				Marshal.WriteInt32(pointerFormInfo,VERSION_FORM_INFO);
				Marshal.Copy(arrayBytes,0,pointerData,arrayBytes.Length);
				document=NativeMethods.FPDF_LoadMemDocument(pointerData,arrayBytes.Length,IntPtr.Zero);
				if(document==IntPtr.Zero) {
					uint error=NativeMethods.FPDF_GetLastError();
					result.NeedsPassword=error==ERROR_PASSWORD;
					result.Failure="PDFium could not open it ("+DescribeError(error)+")";
					return;
				}
				int countPages=NativeMethods.FPDF_GetPageCount(document);
				if(countPages<=0) {
					result.Failure="it has no pages";
					return;
				}
				form=NativeMethods.FPDFDOC_InitFormFillEnvironment(document,pointerFormInfo);
				if(form==IntPtr.Zero) {//its pages could be drawn without what is filled in, and nobody would notice
					result.Failure="its form could not be read";
					return;
				}
				result.CountPages=countPages;
				if(idxPageOnly>=0) {
					if(idxPageOnly<countPages) {
						result.ListBitmaps.Add(DrawPageLocked(document,form,idxPageOnly,sizeLongSide));
					}
					return;
				}
				for(int i=0;i<countPages && i<MAX_PAGES;i++) {
					result.ListBitmaps.Add(DrawPageLocked(document,form,i,sizeLongSide));
				}
			}
			finally {
				if(form!=IntPtr.Zero) {
					NativeMethods.FPDFDOC_ExitFormFillEnvironment(form);
				}
				if(document!=IntPtr.Zero) {
					NativeMethods.FPDF_CloseDocument(document);
				}
				Marshal.FreeHGlobal(pointerFormInfo);
				Marshal.FreeHGlobal(pointerData);
			}
		}

		///<summary>One page on white, with what is filled in in its form, or null when PDFium cannot load it or its size is not usable.</summary>
		private static Bitmap? DrawPageLocked(IntPtr document,IntPtr form,int idxPage,int sizeLongSide) {
			IntPtr page=NativeMethods.FPDF_LoadPage(document,idxPage);
			if(page==IntPtr.Zero) {
				return null;
			}
			NativeMethods.FORM_OnAfterLoadPage(page,form);
			try {
				Size size=GetPictureSize(NativeMethods.FPDF_GetPageWidthF(page),NativeMethods.FPDF_GetPageHeightF(page),sizeLongSide);
				if(size.IsEmpty) {
					return null;
				}
				Bitmap bitmap=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppArgb);
				bool isDrawn=false;
				try {
					BitmapData bitmapData=bitmap.LockBits(new Rectangle(Point.Empty,size),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
					try {
						IntPtr bitmapPdfium=NativeMethods.FPDFBitmap_CreateEx(size.Width,size.Height,FPDFBitmap_BGRA,bitmapData.Scan0,bitmapData.Stride);
						if(bitmapPdfium!=IntPtr.Zero) {
							try {
								NativeMethods.FPDFBitmap_FillRect(bitmapPdfium,0,0,size.Width,size.Height,COLOR_WHITE);
								NativeMethods.FPDF_RenderPageBitmap(bitmapPdfium,page,0,0,size.Width,size.Height,0,FPDF_ANNOT);
								NativeMethods.FPDF_FFLDraw(form,bitmapPdfium,page,0,0,size.Width,size.Height,0,0);//the fields; the notes are drawn already
								isDrawn=true;
							}
							finally {
								NativeMethods.FPDFBitmap_Destroy(bitmapPdfium);//the pixels are the Bitmap's: only PDFium's handle is freed
							}
						}
					}
					finally {
						bitmap.UnlockBits(bitmapData);
					}
				}
				finally {
					if(!isDrawn) {
						bitmap.Dispose();
					}
				}
				return isDrawn ? bitmap : null;
			}
			finally {
				NativeMethods.FORM_OnBeforeClosePage(page,form);
				NativeMethods.FPDF_ClosePage(page);
			}
		}

		private static string DescribeError(uint error) {
			switch(error) {
				case 2: return "file error";
				case 3: return "not a PDF or damaged";
				case 4: return "it needs a password";
				case 5: return "unsupported security";
				case 6: return "page error";
				default: return "error "+error.ToString(CultureInfo.InvariantCulture);
			}
		}
	}
}
