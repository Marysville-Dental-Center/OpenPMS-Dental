using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Windows.Forms;

namespace CodeBase {
	///<summary>A wrapper class for PrintDocument that has additional validation and error handling.  
	///Also acts like a vessel for helpful variables that are often used when printing.</summary>
	public class ODprintout {
		///<summary></summary>
		private PrintDocument _printDoc;
		///<summary>Used to determine the printer that should be used.</summary>
		public PrintSituation Situation=PrintSituation.Default;
		///<summary>If this is set to zero, then it won't show the second number in #/# pages.</summary>
		public int TotalPages=1;
		///<summary>PRINT-LOG: what is printed, for the audit trail: a PrintedItem of OpenPmsDentalBusiness, which this project doesn't know. If null nothing will be entered.</summary>
		public object PrintedItem=null;
		///<summary>Is set when an error occurs during loading and printing.</summary>
		public PrintoutErrorCode SettingsErrorCode=PrintoutErrorCode.Success;
		///<summary>Is set when an error occurs during loading and printing.</summary>
		public Exception ErrorEx=null;
		///<summary>Rarely used.  During construction, if the printer default page height is less than this value,
		///then will be considered to be invalid and will be automatically set to our usual default page size.
		///After used one time, is cleared back to the default value of 0.
		///This option is disabled when set to -1.</summary>
		public static int InvalidMinDefaultPageHeight=0;
		///<summary>Rarely used.  During construction, if the printer default page width is less than this value,
		///then will be considered to be invalid and will be automatically set to our usual default page size.
		///After used one time, is cleared back to the default value of -1.
		///This option is disabled when set to -1.</summary>
		public static int InvalidMinDefaultPageWidth=-1;
		/////<summary>Rarely used.  During construction, will first set the printer settings to the value in this variable,
		/////then overwrite with the settings specified in the construction parameters.
		/////After used one time, is cleared back to the default value of null.</summary>
		//public static PrinterSettings InitPrintSettings=null;
		///<summary>Is set to the last instantiated ODprintout for reference purposes.</summary>
		public static ODprintout CurPrintout=null;
		
		///<summary>What the printer answered when this printout was made. Null when it cannot be used.</summary>
		private PrinterReading _printerReading;
		///<summary>The document has a paper of its own, not the printer's.</summary>
		private bool _isPaperNamed;
		///<summary>Windows' default printer, when it was named in the document (NameDefaultPrinter).</summary>
		private string _nameOfDefault;

		///<summary>Returns true if printer can be validated: for printing, so the printer is asked again.
		///If false then SettingsErrorCode will contain more detailed information.</summary>
		public bool HasValidSettings() {
			return HasValidSettings(isAskedAgain:true);
		}

		///<summary>isAskedAgain false: what the printer answered before is good enough (PrinterReadings).</summary>
		private bool HasValidSettings(bool isAskedAgain) {
			try {
				NameDefaultPrinter();
				SettingsErrorCode=PrinterReadings.Get(_printDoc.PrinterSettings,isAskedAgain,out _printerReading,_nameOfDefault==null ? null : _printDoc.PrinterSettings.PrinterName);
				if(!_isPaperNamed && _printerReading!=null) {
					SizePaper=_printerReading.SizePaper;
				}
			}
			catch(InvalidPrinterException ex) {//No printers installed.
				SettingsErrorCode=PrintoutErrorCode.InvalidPrinterSettings;
				ErrorEx=ex;
			}
			catch(Win32Exception wex) {
				SettingsErrorCode=PrintoutErrorCode.PrinterConnectionError;
				ErrorEx=wex;
			}
			return SettingsErrorCode==PrintoutErrorCode.Success;
		}

		///<summary>.NET asks Windows for the default printer each time anything of a document is asked that names no printer, a tenth of a second each, which was 4 tenths of the time of a page view: so the
		///document names it. Nothing else changes, and a default printer that is changed before printing is followed. A printer that was chosen stays.</summary>
		private void NameDefaultPrinter() {
			if(_nameOfDefault!=null && _printDoc.PrinterSettings.PrinterName!=_nameOfDefault) {
				return;
			}
			string name=PrinterReadings.Reader.GetNameOfDefault();
			if(!string.IsNullOrEmpty(name)) {
				_nameOfDefault=name;
				_printDoc.PrinterSettings.PrinterName=name;
			}
		}

		///<summary>The size of the paper, not turned: that of the printout, or the printer's own. For the zoom of a page view.</summary>
		public Size SizePaper { get; private set; }=new Size(850,1100);

		///<summary>For a page view of many pages: .NET asks the printer's driver for the paper of each page of a document that names none, a fifth of a second a page. In the page view each page names the paper that the
		///printer answered already. Printing asks as before. Only for a printout whose paper nobody sets later.</summary>
		public void KeepPaperInPreview() {
			if(_isPaperNamed || _printerReading==null || _printerReading.Paper==null) {
				return;
			}
			PaperSize paperSize=_printerReading.Paper;
			bool isPreview=false;
			_printDoc.BeginPrint+=(sender,e) => isPreview=e.PrintAction==PrintAction.PrintToPreview;
			_printDoc.QueryPageSettings+=(sender,e) => {
				if(isPreview) {
					e.PageSettings.PaperSize=paperSize;
				}
			};
		}

		///<summary>For a page view: whether the paper that the printer answered before is still the one it has, by the number that Windows has for it now (PaperSize.RawKind). False for a paper without
		///a number that says its size, so it is asked again. True for a printout with a paper of its own.</summary>
		public bool IsPaperStill(int rawKind) {
			if(_isPaperNamed) {
				return true;
			}
			PaperSize paperSize=_printerReading?.Paper;
			return paperSize!=null && paperSize.Kind!=PaperKind.Custom && paperSize.RawKind==rawKind;
		}

		///<summary></summary>
		public PrintDocument PrintDoc {
			get {
				return _printDoc;
			}
		}

		///<summary>The paper of Windows' default printer, for the zoom of a page view. Without a printer, 850 by 1100.</summary>
		public static Size GetDefaultPaperSize() {
			try {
				PrinterReadings.Get(new PrinterSettings(),false,out PrinterReading printerReading);
				if(printerReading!=null && printerReading.SizePaper.Width>0 && printerReading.SizePaper.Height>0) {
					return printerReading.SizePaper;
				}
			}
			catch(InvalidPrinterException ex) {
				ex.DoNothing();
			}
			catch(Win32Exception ex) {
				ex.DoNothing();
			}
			return new Size(850,1100);
		}

		///<summary>Gets a PrintDocument that has some added functionality.  All printing in Open Dental should use this method (or an ODprintout object) for printing.</summary>
		///<param name="printPageEventHandler">The handler that will get invoked when printing.  This defines how to draw each page.</param>
		///<param name="printSit">ODprintout does not do anything with this field. But when ValidationDelegate is invoked we will provide the information if needed.</param>
		///<param name="printedItem">ODprintout does not do anything with this field. PrinterL enters it in the audit trail.</param>
		///<param name="margins">When set, this will override the default margins of "new Margins(25,25,40,40)".</param>
		///<param name="printoutOrigin">Defaults to printer default.  Set to AtMargin if the graphics origin starts at the page margins; AtZero if the graphics origin is at the top-left corner of the printable page.</param>
		///<param name="paperSize">When set, this will override the default paperSize of "new PaperSize("default",850,1100)".</param>
		///<param name="totalPages">When creating an ODprintout for print previewing, this defines the total number of pages.</param>
		///<param name="printoutOrientation">Defaults to printers default value.  Otherwise specify a value for either landscape or portrait.</param>
		///<param name="duplex">Typically set when performing double-sided printing.</param>
		///<param name="copies">Gets or sets the number of copies of the document to print.</param>
		///<param name="totalPages">ODprintout does not do anything with this field. But when ValidationDelegate is invoked we will provide the information if needed. Defaults to 1.</param>
		///<param name="printOrPreviewExceptionDelegate">Any custom delegate that the calling method wants to happen when printing or previewing throws an exception.</param>
		///<param name="tryPreviewDelegate">Required to be implemented if the calling method needs the ability to preview.</param>
		///<param name="tryPrintOrDebugPreviewDelegate">Same as tryPreviewDelegate, but defines isPreview based on if program is in DEBUG mode.</param>
		///<returns>A new ODprintout with the given args that serves as a conduit safe printing and previewing methods.</returns>
		public ODprintout(PrintPageEventHandler printPageEventHandler=null,PrintSituation printSit=PrintSituation.Default,object printedItem=null
			,Margins margins=null,PrintoutOrigin printoutOrigin=PrintoutOrigin.Default,PaperSize paperSize=null,PrintoutOrientation printoutOrientation=PrintoutOrientation.Default
			,Duplex duplex=Duplex.Default,short copies=1,int totalPages=1) : base()
		{
			CurPrintout=this;
			_printDoc=new PrintDocument();
			//if(InitPrintSettings!=null) {
			//	_printDoc.PrinterSettings=InitPrintSettings;
			//	InitPrintSettings=null;
			//}
			Situation=printSit;
			PrintedItem=printedItem;
			TotalPages=totalPages;
			if(!HasValidSettings(isAskedAgain:false)) {
				return;
			}
			_printDoc.PrintPage+=printPageEventHandler;
			if(printoutOrientation!=PrintoutOrientation.Default) {
				_printDoc.DefaultPageSettings.Landscape=(printoutOrientation==PrintoutOrientation.Landscape)?true:false;
			}
			if(printoutOrigin!=PrintoutOrigin.Default) {
				_printDoc.OriginAtMargins=(printoutOrigin==PrintoutOrigin.AtMargin)?true:false;
			}
			_printDoc.DefaultPageSettings.Margins=(margins??new Margins(25,25,40,40));
			if(paperSize==null) {
				//This prevents a bug caused by some printer drivers not reporting their papersize.
				//But remember that other countries use A4 paper instead of 8 1/2 x 11.
				SizeF sizePrintable=_printerReading.SizePrintable;
				if((InvalidMinDefaultPageWidth!=-1 && sizePrintable.Width<=InvalidMinDefaultPageWidth)
					|| (InvalidMinDefaultPageHeight!=-1 && sizePrintable.Height<=InvalidMinDefaultPageHeight))
				{
					_printDoc.DefaultPageSettings.PaperSize=new PaperSize("default",850,1100);
					_isPaperNamed=true;
					SizePaper=new Size(850,1100);
				}
				InvalidMinDefaultPageHeight=0;
				InvalidMinDefaultPageWidth=-1;
			}
			else {
				_printDoc.DefaultPageSettings.PaperSize=paperSize;
				_isPaperNamed=true;
				SizePaper=new Size(paperSize.Width,paperSize.Height);
			}
			_printDoc.PrinterSettings.Copies=copies;
			if(duplex!=Duplex.Default) {
				_printDoc.PrinterSettings.Duplex=duplex;
			}
		}

		///<summary>Invokes PrintDocument.Print() after validating printer settings and any custom validation specified within the ValidationDelegate.
		///Returns true if successfully printed, otherwise false if there are invalid printer settings or problems with printing.
		///PrintOrPreviewExceptionDelegate will get invoked with the specific exception that occurred while printing if the calling method cares to know what went wrong.</summary>
		public bool TryPrint() {
			if(SettingsErrorCode!=PrintoutErrorCode.Success) {
				return false;
			}
			try {
				Form activeForm=Form.ActiveForm;
				_printDoc.Print();
				ODException.SwallowAnyException(() => {
					//Sometimes after printing the application behind OD comes in front of OD. This is to help fix that.
					if(activeForm!=null && (Form.ActiveForm==null || Form.ActiveForm.Name=="")) {
						activeForm.Activate();
					}
				});
			}
			catch(Exception ex) {
				ErrorEx=ex;
				return false;
			}
			return true;
		}

		///<summary>Attempts to print, and skips all UI. Used solely for remote printing.</summary>
		public bool TryPrintNoUI(){
			if(SettingsErrorCode!=PrintoutErrorCode.Success) {
				return false;
			}
			try {
				_printDoc.Print();
			}
			catch(Exception ex) {
				ErrorEx=ex;
				return false;
			}
			return true;
		}
		
	}	

	///<summary>Used to identify the printer to use for the given PrintSituation.</summary>
	public enum PrintSituation {
		///<summary>0- Covers any printing situation not listed separately.</summary>
		[Description("Default")]
		Default,
		///<summary>1</summary>
		[Description("Statements")]
		Statement,
		///<summary>2</summary>
		[Description("Labels - Single")]
		LabelSingle,
		///<summary>3</summary>
		[Description("Claims")]
		Claim,
		///<summary>4- TP and perio</summary>
		[Description("Treatment Plans and Perio")]
		TPPerio,
		///<summary>5</summary>
		[Description("Rx's")]
		Rx,
		///<summary>6</summary>
		[Description("Labels - Sheet")]
		LabelSheet,
		///<summary>7</summary>
		[Description("Postcards")]
		Postcard,
		///<summary>8</summary>
		[Description("Appointments")]
		Appointments,
		///<summary>9</summary>
		[Description("Controlled Rx's")]
		RxControlled,
		///<summary>10</summary>
		[Description("Receipts")]
		Receipt,
		///<summary>11</summary>
		[Description("Multi Rx's")]
		RxMulti
	}
	
	///<summary>Used to identify specific reasons that validation failed during construction.
	///Set to PrintoutErrorCode.Success when validation is passed.</summary>
	public enum PrintoutErrorCode {
		///<summary>0</summary>
		[Description("No error.")]
		Success,
		///<summary>1</summary>
		[Description("Error: No printers installed.")]
		NoInstalledPrinter,
		///<summary>2</summary>
		[Description("Error: Printers settings not found.")]
		PrinterSettingsNotFound,
		///<summary>3</summary>
		[Description("Error: Printer name not found.")]
		PrinterNameNotFound,
		///<summary>4</summary>
		[Description("Error: Printer settings found but are flagged as invalid.")]
		InvalidPrinterSettings,
		///<summary>5</summary>
		[Description("Error: An error occurred while attempting to connect to the printer.")]
		PrinterConnectionError,
		///<summary>6</summary>
		[Description("Error: No active print spooler service found.")]
		InactivePrintSpoolerService,
	}
	
	///<summary></summary>
	public enum PrintoutOrigin {
		///<summary>0 - Use printer default.</summary>
		Default,
		///<summary>1 - Priting begins at (margin left,margin top).  Starts at the page margins.</summary>
		AtMargin,
		///<summary>2 - Printing begins at (0,0).  Top-left corner of the printable page.</summary>
		AtZero
	}
	
	///<summary></summary>
	public enum PrintoutOrientation {
		///<summary>0 - Use printer default.</summary>
		Default,
		///<summary>1</summary>
		Landscape,
		///<summary>2</summary>
		Portrait
	}

}
