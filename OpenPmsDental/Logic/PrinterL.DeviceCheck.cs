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
		private const int PHYSICALOFFSETX=112;
		private const int PHYSICALOFFSETY=113;
		///<summary>Where DEVMODEW has dmPaperSize, the number of the paper.</summary>
		private const int OFFSET_PAPERSIZE=78;

		///<summary>What one round of questions to a printer gave (AskPrinter): each round costs a third of a second and more, so what a page view needs is taken from the same one.</summary>
		private sealed class PrinterAnswer {
			///<summary>Empty when Windows can draw pages for the printer; otherwise what failed.</summary>
			public string Problem="";
			///<summary>The same as PageSettings.HardMarginX and HardMarginY, hundredths of an inch.</summary>
			public Size HardMargins;
			///<summary>The number of the paper that the pages get (PaperSize.RawKind).</summary>
			public int PaperRawKind;
			public bool CanDraw => Problem=="";
		}

		///<summary>What a page view needs to know of the printer before it draws (AskForPreview).</summary>
		internal sealed class PreviewPrinter {
			///<summary>Empty, or why there is nothing to show, for a message.</summary>
			public string Refusal="";
			///<summary>Empty, or the note for the title when another printer is used.</summary>
			public string Note="";
			///<summary>The paper of the pages, not turned.</summary>
			public Size SizePaper;
		}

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
			PrinterAnswer printerAnswer=AskPrinter(printerSettings,pageSettings);
			problem=printerAnswer.Problem;
			return printerAnswer.CanDraw;
		}

		private static PrinterAnswer AskPrinter(PrinterSettings printerSettings,PageSettings pageSettings) {
			PrinterAnswer printerAnswer=new PrinterAnswer();
			IntPtr hDevMode=IntPtr.Zero;
			try {
				hDevMode=printerSettings.GetHdevmode(pageSettings);
			}
			catch(Exception ex) when(ex is Win32Exception || ex is InvalidPrinterException || ex is ArgumentException) {
				printerAnswer.Problem="its settings could not be read ("+ex.GetType().Name+")";
				return printerAnswer;
			}
			IntPtr pDevMode=GlobalLock(hDevMode);
			try {
				if(pDevMode!=IntPtr.Zero) {
					printerAnswer.PaperRawKind=Marshal.ReadInt16(pDevMode,OFFSET_PAPERSIZE);
				}
				if(!CanMake(CreateDCW(null,printerSettings.PrinterName,null,pDevMode),isPagePicture:false,out printerAnswer.HardMargins,out string problem)) {
					printerAnswer.Problem="its device: "+problem;
				}
				else if(!CanMake(CreateICW(null,printerSettings.PrinterName,null,pDevMode),isPagePicture:true,out _,out problem)) {
					printerAnswer.Problem="its information context: "+problem;
				}
				return printerAnswer;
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
		private static bool CanMake(IntPtr hdc,bool isPagePicture,out Size hardMargins,out string problem) {
			hardMargins=Size.Empty;
			if(hdc==IntPtr.Zero) {
				problem="Windows did not make it (error "+Marshal.GetLastPInvokeError()+")";
				return false;
			}
			try {
				int dpiX=GetDeviceCaps(hdc,LOGPIXELSX);
				int dpiY=GetDeviceCaps(hdc,LOGPIXELSY);
				if(dpiX<=0 || dpiY<=0) {
					problem="it has no resolution";
					return false;
				}
				hardMargins=new Size(GetDeviceCaps(hdc,PHYSICALOFFSETX)*100/dpiX,GetDeviceCaps(hdc,PHYSICALOFFSETY)*100/dpiY);//as .NET counts them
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
			PrinterAnswer printerAnswer=AskPrinter(printDocument.PrinterSettings,printDocument.DefaultPageSettings);
			problem=printerAnswer.Problem;
			return printerAnswer.CanDraw || FindPrinterThatDraws(printDocument,problem,out notePrinter)!=null;
		}

		///<summary>For a page view, beside its open window: a printer may take long to answer, one of the network most of all, so nothing here is asked on the window's thread, and nothing twice: whether
		///the printer can draw (above), its hard margins, and whether its paper is still the one it answered before (PrinterReadings). The document is changed here (its margins, and the printer
		///when it cannot be used), so the window touches it only after the answer.</summary>
		internal static PreviewPrinter AskForPreview(ODprintout printout) {
			PreviewPrinter previewPrinter=new PreviewPrinter();
			PrintDocument printDocument=printout.PrintDoc;
			PrinterAnswer? printerAnswer=AskPrinter(printDocument.PrinterSettings,printDocument.DefaultPageSettings);
			if(printerAnswer.CanDraw) {
				if(!printout.IsPaperStill(printerAnswer.PaperRawKind) && !printout.HasValidSettings()) {//asks for the paper again
					previewPrinter.Refusal=printout.SettingsErrorCode.GetDescription();
					return previewPrinter;
				}
				printout.KeepPaperInPreview();
				previewPrinter.SizePaper=printout.SizePaper;
			}
			else {
				if(!printout.HasValidSettings()) {
					previewPrinter.Refusal=printout.SettingsErrorCode.GetDescription();
					return previewPrinter;
				}
				string problem=printerAnswer.Problem;
				printerAnswer=FindPrinterThatDraws(printDocument,problem,out previewPrinter.Note);
				if(printerAnswer==null) {
					previewPrinter.Refusal=GetNoPrinterDrawsText(printDocument.PrinterSettings.PrinterName,problem);
					return previewPrinter;
				}
				PaperSize paperSize=printDocument.DefaultPageSettings.PaperSize;
				previewPrinter.SizePaper=new Size(paperSize.Width,paperSize.Height);
			}
			MakeMarginsFitWithinHardMargins(printDocument.DefaultPageSettings.Margins,printerAnswer.HardMargins);
			return previewPrinter;
		}

		///<summary>After the chosen printer could not draw the pages: the rest of TryUsePrinterThatDraws. Null when no printer can.</summary>
		private static PrinterAnswer? FindPrinterThatDraws(PrintDocument printDocument,string problem,out string notePrinter) {
			notePrinter="";
			PrinterSettings printerSettings=printDocument.PrinterSettings;
			PageSettings pageSettings=printDocument.DefaultPageSettings;
			PrinterAnswer printerAnswer;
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
					printerAnswer=AskPrinter(printerSettings,pageSettings);
					if(printerAnswer.CanDraw) {
						Logger.WriteLine("FB-4j: the printer draws pages on its own paper of the same size","Printing");
						return printerAnswer;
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
				if(!printerSettings.IsValid) {
					continue;
				}
				printerAnswer=AskPrinter(printerSettings,pageSettings);
				if(printerAnswer.CanDraw) {
					notePrinter=Lan.g(nameof(PrinterL),"previewed with")+" "+printerName+" ("+printerChosen+" "
						+Lan.g(nameof(PrinterL),"could not be used")+")";
					Logger.WriteLine("FB-4j: the preview uses another installed printer","Printing");
					return printerAnswer;
				}
			}
			printerSettings.PrinterName=printerChosen;
			return null;
		}

		///<summary>FB-4j: the message when no installed printer can draw the pages.</summary>
		internal static string GetNoPrinterDrawsText(string printerName,string problem) {
			return Lan.g(nameof(PrinterL),"No installed printer could draw the pages, so this cannot be previewed or printed.")+"\r\n"
				+Lan.g(nameof(PrinterL),"Printer:")+" "+printerName+" ("+problem+")\r\n"
				+Lan.g(nameof(PrinterL),"Check that the printer is on and can be reached, or install another printer (Microsoft Print to PDF draws on any computer).");
		}
	}
}
