// What a PDF says (docs/specs/api-trial.md, 4.4). Two PDFs of one print are never the same bytes: each has the time it was made and a number of its own, and its text can name rows by their keys. So
// they are compared by their pages: the size, the number of things drawn on each, and the text, read by PDFium, which the program has with it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace ApiTrialTests {
	public static class PdfText {
		///<summary>PDFium is not thread-safe.</summary>
		private static readonly object _lock=new object();

		///<summary>PDFium's functions (public/fpdfview.h, fpdf_edit.h and fpdf_text.h).</summary>
		private static class NativeMethods {
			private const string DLL="pdfium.dll";
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern void FPDF_InitLibrary();
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern IntPtr FPDF_LoadMemDocument(IntPtr data_buf,int size,IntPtr password);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern int FPDF_GetPageCount(IntPtr document);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern IntPtr FPDF_LoadPage(IntPtr document,int page_index);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern float FPDF_GetPageWidthF(IntPtr page);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern float FPDF_GetPageHeightF(IntPtr page);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern int FPDFPage_CountObjects(IntPtr page);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern IntPtr FPDFText_LoadPage(IntPtr page);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern int FPDFText_CountChars(IntPtr text_page);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode)]
			internal static extern int FPDFText_GetText(IntPtr text_page,int start_index,int count,[Out] char[] result);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern void FPDFText_ClosePage(IntPtr text_page);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern void FPDF_ClosePage(IntPtr page);
			[DllImport(DLL,CallingConvention=CallingConvention.Cdecl)]
			internal static extern void FPDF_CloseDocument(IntPtr document);
		}

		///<summary>The end of the line that Read writes for a page.</summary>
		private static readonly Regex _regexThingsDrawn=new Regex(@"(?<=^Page \d+ of \d+, \d+ x \d+), (\d+) things drawn$",RegexOptions.Multiline|RegexOptions.CultureInvariant);

		///<summary>What Read gives, without the numbers of things drawn.</summary>
		public static string WithoutThingsDrawn(string text) {
			return _regexThingsDrawn.Replace(text,"");
		}

		///<summary>Of what Read gives, the numbers of things drawn alone, page by page.</summary>
		public static string GetThingsDrawn(string text) {
			return string.Join(", ",_regexThingsDrawn.Matches(text).Cast<Match>().Select(x => x.Groups[1].Value))+" things drawn, all else the same";
		}

		///<summary>A line for each page, then its text. Throws InvalidDataException for a file that is no PDF.</summary>
		public static string Read(string path) {
			byte[] arrayBytes=File.ReadAllBytes(path);
			lock(_lock) {
				NativeMethods.FPDF_InitLibrary();//does nothing the second time
				IntPtr pointerData=Marshal.AllocHGlobal(arrayBytes.Length+1);
				IntPtr document=IntPtr.Zero;
				try {
					Marshal.Copy(arrayBytes,0,pointerData,arrayBytes.Length);
					document=NativeMethods.FPDF_LoadMemDocument(pointerData,arrayBytes.Length,IntPtr.Zero);
					if(document==IntPtr.Zero) {
						throw new InvalidDataException("PDFium cannot open it.");
					}
					StringBuilder stringBuilder=new StringBuilder();
					int countPages=NativeMethods.FPDF_GetPageCount(document);
					for(int i=0;i<countPages;i++) {
						AddPage(stringBuilder,document,i,countPages);
					}
					return stringBuilder.ToString();
				}
				finally {
					if(document!=IntPtr.Zero) {
						NativeMethods.FPDF_CloseDocument(document);
					}
					Marshal.FreeHGlobal(pointerData);
				}
			}
		}

		private static void AddPage(StringBuilder stringBuilder,IntPtr document,int index,int countPages) {
			IntPtr page=NativeMethods.FPDF_LoadPage(document,index);
			if(page==IntPtr.Zero) {
				throw new InvalidDataException("PDFium cannot read a page of it.");
			}
			IntPtr textPage=IntPtr.Zero;
			try {
				stringBuilder.Append("Page "+(index+1).ToString(CultureInfo.InvariantCulture)+" of "+countPages.ToString(CultureInfo.InvariantCulture)
					+", "+NativeMethods.FPDF_GetPageWidthF(page).ToString("0",CultureInfo.InvariantCulture)+" x "+NativeMethods.FPDF_GetPageHeightF(page).ToString("0",CultureInfo.InvariantCulture)
					+", "+NativeMethods.FPDFPage_CountObjects(page).ToString(CultureInfo.InvariantCulture)+" things drawn\n");
				textPage=NativeMethods.FPDFText_LoadPage(page);
				int count=textPage==IntPtr.Zero ? 0 : NativeMethods.FPDFText_CountChars(textPage);
				if(count>0) {
					char[] arrayChars=new char[count+1];//and a zero at the end
					int countWritten=NativeMethods.FPDFText_GetText(textPage,0,count,arrayChars);
					stringBuilder.Append(new string(arrayChars,0,Math.Max(0,countWritten-1)).Replace("\r\n","\n")).Append('\n');
				}
			}
			finally {
				if(textPage!=IntPtr.Zero) {
					NativeMethods.FPDFText_ClosePage(textPage);
				}
				NativeMethods.FPDF_ClosePage(page);
			}
		}
	}
}
