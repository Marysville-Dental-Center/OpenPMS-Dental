// What the program asks a printer before it shows a page: whether it can be used, its printable area and its paper. Each of these questions goes to the printer's driver and takes a quarter of a second and
// more, with a network printer longer, so a printer that answered is asked once and its answer kept (docs/port-notes/SPEED.md). Printing always asks again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text;

namespace CodeBase {
	///<summary>What a printer answered. .NET gives both sizes for the upright page, also for a document that is printed sideways, so one answer is good for every document that names no paper of its own.</summary>
	public sealed class PrinterReading {
		public PrinterReading(SizeF sizePrintable,Size sizePaper,PaperSize? paper=null) {
			SizePrintable=sizePrintable;
			SizePaper=sizePaper;
			Paper=paper;
		}

		///<summary>PageSettings.PrintableArea.</summary>
		public SizeF SizePrintable { get; }
		///<summary>PageSettings.PaperSize.</summary>
		public Size SizePaper { get; }
		///<summary>The paper itself, as the driver names it. Null when it is not known.</summary>
		public PaperSize? Paper { get; }
	}

	///<summary>Asks Windows and the driver. Replaced in tests.</summary>
	public interface IPrinterReader {
		///<summary>Asks Windows alone, a few milliseconds: whether printing works on this computer and there is a printer.</summary>
		PrintoutErrorCode CheckWindows();
		///<summary>Asks Windows alone. Null when there is none.</summary>
		string? GetNameOfDefault();
		///<summary>Asks the printer's driver, which is slow. Throws InvalidPrinterException or Win32Exception as .NET does. reading is null when the result is not Success.</summary>
		PrintoutErrorCode Read(PrinterSettings printerSettings,out PrinterReading? reading);
	}

	public sealed class PrinterReader:IPrinterReader {
		public PrintoutErrorCode CheckWindows() {
			using ServiceController serviceController=new ServiceController("Spooler");
			try {
				if(serviceController.Status!=ServiceControllerStatus.Running) {
					return PrintoutErrorCode.InactivePrintSpoolerService;
				}
			}
			catch(InvalidOperationException) {//there is no such service
				return PrintoutErrorCode.InactivePrintSpoolerService;
			}
			return PrinterSettings.InstalledPrinters.Count==0 ? PrintoutErrorCode.NoInstalledPrinter : PrintoutErrorCode.Success;
		}

		public string? GetNameOfDefault() {
			int length=0;
			GetDefaultPrinter(null,ref length);
			if(length<=0) {
				return null;
			}
			StringBuilder stringBuilder=new StringBuilder(length);
			return GetDefaultPrinter(stringBuilder,ref length) ? stringBuilder.ToString() : null;
		}

		public PrintoutErrorCode Read(PrinterSettings printerSettings,out PrinterReading? reading) {
			reading=null;
			if(printerSettings.PrinterName==null) {
				return PrintoutErrorCode.PrinterNameNotFound;
			}
			if(!printerSettings.IsValid) {
				return PrintoutErrorCode.InvalidPrinterSettings;
			}
			PageSettings pageSettings=printerSettings.DefaultPageSettings;
			RectangleF rectangleF=pageSettings.PrintableArea;//throws InvalidPrinterException without a printer
			PaperSize paperSize=pageSettings.PaperSize;
			reading=new PrinterReading(rectangleF.Size,new Size(paperSize.Width,paperSize.Height),paperSize);
			return PrintoutErrorCode.Success;
		}

		[DllImport("winspool.drv",CharSet=CharSet.Unicode,EntryPoint="GetDefaultPrinterW",SetLastError=true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool GetDefaultPrinter(StringBuilder? stringBuilder,ref int length);
	}

	///<summary>The answers kept while the program runs, by the printer's name. Only of printers that answered: one that failed is asked again each time. A change of the paper that was made in Windows itself is
	///seen when something is printed or when the program starts again; a page view until then has the zoom of the paper of before.</summary>
	public static class PrinterReadings {
		private static readonly object _lock=new object();
		private static readonly Dictionary<string,PrinterReading> _dictReadings=new Dictionary<string,PrinterReading>(StringComparer.OrdinalIgnoreCase);

		public static IPrinterReader Reader { get; set; }=new PrinterReader();

		///<summary>isAskedAgain: for printing. Otherwise what the printer answered before is good enough. name: the printer's, when it is known; .NET takes a tenth of a second to say it.</summary>
		public static PrintoutErrorCode Get(PrinterSettings printerSettings,bool isAskedAgain,out PrinterReading? reading,string? name=null) {
			reading=null;
			PrintoutErrorCode printoutErrorCode=Reader.CheckWindows();
			if(printoutErrorCode!=PrintoutErrorCode.Success) {
				return printoutErrorCode;
			}
			name??=printerSettings.IsDefaultPrinter ? Reader.GetNameOfDefault()??"" : printerSettings.PrinterName;
			if(!isAskedAgain) {
				lock(_lock) {
					if(_dictReadings.TryGetValue(name,out reading)) {
						return PrintoutErrorCode.Success;
					}
				}
			}
			reading=null;
			try {
				return Reader.Read(printerSettings,out reading);
			}
			finally {
				lock(_lock) {
					_dictReadings.Remove(name);
					if(reading!=null) {
						_dictReadings[name]=reading;
					}
				}
			}
		}

		///<summary>After a printer or its settings were changed in the program.</summary>
		public static void Forget() {
			lock(_lock) {
				_dictReadings.Clear();
			}
		}
	}
}
