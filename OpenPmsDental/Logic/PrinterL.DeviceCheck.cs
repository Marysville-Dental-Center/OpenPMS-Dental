// FB-4j (docs/specs/fb4-revisions.md, section 13; staff report, 2026-12-20: "Printer error still exists, fix it", with the crash window of an
// ERA's preview: DivideByZeroException in PageSettings.HardMarginX): before a preview, the program checks that Windows can draw pages for the
// chosen printer with the printout's page settings, and previews through a printer that can when it cannot.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Linq;
using System.Runtime.InteropServices;
using CodeBase;

namespace OpenPmsDental {
	public partial class PrinterL {
		private const int LOGPIXELSX=88;
		private const int LOGPIXELSY=90;

		[DllImport("gdi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
		private static extern IntPtr CreateDCW(string? pwszDriver,string pwszDevice,string? pszPort,IntPtr pdm);
		[DllImport("gdi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
		private static extern IntPtr CreateICW(string? pszDriver,string pszDevice,string? pszPort,IntPtr pdm);
		[DllImport("gdi32.dll")]
		private static extern int GetDeviceCaps(IntPtr hdc,int index);
		[DllImport("gdi32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool DeleteDC(IntPtr hdc);
		[DllImport("kernel32.dll")]
		private static extern IntPtr GlobalLock(IntPtr hMem);
		[DllImport("kernel32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool GlobalUnlock(IntPtr hMem);
		[DllImport("kernel32.dll")]
		private static extern IntPtr GlobalFree(IntPtr hMem);

		///<summary>FB-4j: whether Windows can draw pages for the printer with the page settings, as printing and its preview do: the printer's device
		///(printing, and .NET's HardMarginX) and its information context (the preview) are made, each has a resolution, and a page picture is made on
		///the information context (each page of a preview). A printer can pass the program's printer check (PrintableArea, from the information
		///context with the printer's own settings) and fail here: a device Windows cannot open, or settings its driver refuses. problem says what
		///failed, for the log and the message; never a page's content.</summary>
		internal static bool CanDrawPages(PrinterSettings printerSettings,PageSettings pageSettings,out string problem) {
			IntPtr hDevMode=IntPtr.Zero;
			try {
				hDevMode=printerSettings.GetHdevmode(pageSettings);
			}
			catch(Exception ex) when(ex is Win32Exception || ex is InvalidPrinterException || ex is ArgumentException) {
				problem="its settings could not be read ("+ex.GetType().Name+")";
				return false;
			}
			IntPtr pDevMode=GlobalLock(hDevMode);
			try {
				if(!CanMake(CreateDCW(null,printerSettings.PrinterName,null,pDevMode),isPagePicture:false,out problem)) {
					problem="its device: "+problem;
					return false;
				}
				if(!CanMake(CreateICW(null,printerSettings.PrinterName,null,pDevMode),isPagePicture:true,out problem)) {
					problem="its information context: "+problem;
					return false;
				}
				return true;
			}
			finally {
				if(pDevMode!=IntPtr.Zero) {
					GlobalUnlock(hDevMode);
				}
				GlobalFree(hDevMode);
			}
		}

		///<summary>The context was made, with a resolution, and when isPagePicture a page picture on it, as the preview makes each page. Deletes it.
		///</summary>
		private static bool CanMake(IntPtr hdc,bool isPagePicture,out string problem) {
			if(hdc==IntPtr.Zero) {
				problem="Windows did not make it (error "+Marshal.GetLastPInvokeError()+")";
				return false;
			}
			try {
				if(GetDeviceCaps(hdc,LOGPIXELSX)<=0 || GetDeviceCaps(hdc,LOGPIXELSY)<=0) {
					problem="it has no resolution";
					return false;
				}
				if(isPagePicture) {
					try {
						using Metafile metafile=new Metafile(hdc,new Rectangle(0,0,850,1100),MetafileFrameUnit.GdiCompatible,EmfType.EmfPlusOnly);
						using Graphics g=Graphics.FromImage(metafile);
					}
					catch(Exception ex) when(ex is ArgumentException || ex is ExternalException) {
						problem="a page could not be made on it ("+ex.GetType().Name+")";
						return false;
					}
				}
				problem="";
				return true;
			}
			finally {
				DeleteDC(hdc);
			}
		}

		///<summary>FB-4j: makes the document's printer one Windows can draw pages for (CanDrawPages), for a preview. In order: the chosen printer as it
		///is; the chosen printer with its own paper of the same size, when the printout asked for a custom paper size; Windows' default printer;
		///each other installed printer. The page settings (paper size, orientation, margins) are kept. False when none can, the chosen printer
		///kept. notePrinter: empty, or the note for the preview's title when another printer is used; problem: what failed for the chosen one.
		///Printing from the preview opens Print Options, where the printer is chosen again.</summary>
		internal static bool TryUsePrinterThatDraws(PrintDocument printDocument,out string notePrinter,out string problem) {
			notePrinter="";
			PrinterSettings printerSettings=printDocument.PrinterSettings;
			PageSettings pageSettings=printDocument.DefaultPageSettings;
			if(CanDrawPages(printerSettings,pageSettings,out problem)) {
				return true;
			}
			string printerChosen=printerSettings.PrinterName;
			Logger.WriteLine("FB-4j: the chosen printer cannot draw pages: "+problem,"Printing");
			//The printer's own paper of the same size: a driver may refuse a custom size and take its standard one
			PaperSize paperSizeAsked=pageSettings.PaperSize;
			if(paperSizeAsked.Kind==PaperKind.Custom) {
				PaperSize? paperSizeOwn=null;
				try {
					paperSizeOwn=printerSettings.PaperSizes.Cast<PaperSize>().FirstOrDefault(x => x.Kind!=PaperKind.Custom
						&& Math.Abs(x.Width-paperSizeAsked.Width)<=2 && Math.Abs(x.Height-paperSizeAsked.Height)<=2);
				}
				catch(Exception ex) when(ex is Win32Exception || ex is InvalidPrinterException) {
					Logger.WriteLine("FB-4j: the printer's paper sizes could not be read: "+ex.GetType().Name,"Printing");
				}
				if(paperSizeOwn!=null) {
					pageSettings.PaperSize=paperSizeOwn;
					if(CanDrawPages(printerSettings,pageSettings,out _)) {
						Logger.WriteLine("FB-4j: the printer draws pages on its own paper of the same size","Printing");
						return true;
					}
					pageSettings.PaperSize=paperSizeAsked;
				}
			}
			List<string> listPrinters=new List<string>();
			try {
				listPrinters.Add(new PrinterSettings().PrinterName);//Windows' default printer first
				listPrinters.AddRange(PrinterSettings.InstalledPrinters.Cast<string>());
			}
			catch(Exception ex) when(ex is Win32Exception || ex is InvalidPrinterException) {
				Logger.WriteLine("FB-4j: the installed printers could not be read: "+ex.GetType().Name,"Printing");
			}
			foreach(string printerName in listPrinters.Where(x => !string.IsNullOrEmpty(x) && x!=printerChosen).Distinct(StringComparer.Ordinal)) {
				printerSettings.PrinterName=printerName;
				if(printerSettings.IsValid && CanDrawPages(printerSettings,pageSettings,out _)) {
					notePrinter=Lan.g(nameof(PrinterL),"previewed with")+" "+printerName+" ("+printerChosen+" "
						+Lan.g(nameof(PrinterL),"could not be used")+")";
					Logger.WriteLine("FB-4j: the preview uses another installed printer","Printing");
					return true;
				}
			}
			printerSettings.PrinterName=printerChosen;
			return false;
		}

		///<summary>FB-4j: the message when no installed printer can draw the pages.</summary>
		internal static string GetNoPrinterDrawsText(string printerName,string problem) {
			return Lan.g(nameof(PrinterL),"No installed printer could draw the pages, so this cannot be previewed or printed.")+"\r\n"
				+Lan.g(nameof(PrinterL),"Printer:")+" "+printerName+" ("+problem+")\r\n"
				+Lan.g(nameof(PrinterL),"Check that the printer is on and can be reached, or install another printer (Microsoft Print to PDF draws on any computer).");
		}
	}
}
