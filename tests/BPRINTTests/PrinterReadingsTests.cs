// What a printer answered is kept while the program runs (CodeBase\Utilities\PrinterReadings.cs): asked once for a page view, again for printing, for another default printer and after a change in the
// program; a failure is never kept. No printer is needed, but for the one test that compares with the computer's own.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Printing;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BPRINTTests {
	[TestClass]
	public class PrinterReadingsTests {
		private sealed class PrinterReaderFake:IPrinterReader {
			public PrintoutErrorCode CodeOfWindows=PrintoutErrorCode.Success;
			public string? NameOfDefault="Example printer A";
			public Exception? ExceptionOfDriver;
			public PrintoutErrorCode CodeOfDriver=PrintoutErrorCode.Success;
			public PrinterReading Reading=new PrinterReading(new SizeF(800,1060),new Size(850,1100));
			///<summary>The name of each printer whose driver was asked.</summary>
			public List<string> ListAsked=new List<string>();

			public PrintoutErrorCode CheckWindows() => CodeOfWindows;

			public string? GetNameOfDefault() => NameOfDefault;

			public PrintoutErrorCode Read(PrinterSettings printerSettings,out PrinterReading? reading) {
				ListAsked.Add(NameOfDefault??"");
				reading=null;
				if(ExceptionOfDriver!=null) {
					throw ExceptionOfDriver;
				}
				if(CodeOfDriver==PrintoutErrorCode.Success) {
					reading=Reading;
				}
				return CodeOfDriver;
			}
		}

		private IPrinterReader _printerReaderWas=null!;
		private PrinterReaderFake _printerReaderFake=null!;

		[TestInitialize]
		public void SetUp() {
			_printerReaderWas=PrinterReadings.Reader;
			PrinterReadings.Reader=_printerReaderFake=new PrinterReaderFake();
			PrinterReadings.Forget();
		}

		[TestCleanup]
		public void CleanUp() {
			PrinterReadings.Reader=_printerReaderWas;
			PrinterReadings.Forget();
		}

		private string Asked => string.Join(",",_printerReaderFake.ListAsked);

		[TestMethod]
		public void ThePrinter_IsAskedOnce_AndAgainToPrint() {
			ODprintout printout=new ODprintout();
			Assert.AreEqual(PrintoutErrorCode.Success,printout.SettingsErrorCode);
			Assert.AreEqual(new Size(850,1100),printout.SizePaper);
			new ODprintout(printoutOrientation:PrintoutOrientation.Landscape);
			Assert.AreEqual(new Size(850,1100),ODprintout.GetDefaultPaperSize());
			Assert.AreEqual("Example printer A",Asked,"Once for all of them.");
			_printerReaderFake.Reading=new PrinterReading(new SizeF(810,1150),new Size(827,1169));
			Assert.IsTrue(printout.HasValidSettings(),"This is asked before printing.");
			Assert.AreEqual("Example printer A,Example printer A",Asked);
			Assert.AreEqual(new Size(827,1169),new ODprintout().SizePaper,"What it answered last is kept.");
			Assert.AreEqual(2,_printerReaderFake.ListAsked.Count);
		}

		[TestMethod]
		public void NoPrinter_IsSaid_AndAPrinterThatComesIsFound() {
			_printerReaderFake.CodeOfWindows=PrintoutErrorCode.NoInstalledPrinter;
			_printerReaderFake.NameOfDefault=null;
			ODprintout printout=new ODprintout();
			Assert.AreEqual(PrintoutErrorCode.NoInstalledPrinter,printout.SettingsErrorCode);
			Assert.IsFalse(printout.HasValidSettings());
			Assert.AreEqual(new Size(850,1100),ODprintout.GetDefaultPaperSize());
			Assert.AreEqual("",Asked);
			_printerReaderFake.CodeOfWindows=PrintoutErrorCode.Success;
			_printerReaderFake.NameOfDefault="Example printer A";
			Assert.AreEqual(PrintoutErrorCode.Success,new ODprintout().SettingsErrorCode);
			_printerReaderFake.CodeOfWindows=PrintoutErrorCode.InactivePrintSpoolerService;
			Assert.AreEqual(PrintoutErrorCode.InactivePrintSpoolerService,new ODprintout().SettingsErrorCode,"Windows is asked each time.");
		}

		[TestMethod]
		public void APrinterThatDoesNotAnswer_IsAskedAgainEachTime() {
			_printerReaderFake.ExceptionOfDriver=new Win32Exception(1722);
			for(int i=0;i<2;i++) {
				ODprintout printout=new ODprintout();
				Assert.AreEqual(PrintoutErrorCode.PrinterConnectionError,printout.SettingsErrorCode);
				Assert.AreSame(_printerReaderFake.ExceptionOfDriver,printout.ErrorEx);
			}
			Assert.AreEqual(2,_printerReaderFake.ListAsked.Count);
			_printerReaderFake.ExceptionOfDriver=new InvalidPrinterException(new PrinterSettings());
			Assert.AreEqual(PrintoutErrorCode.InvalidPrinterSettings,new ODprintout().SettingsErrorCode);
			_printerReaderFake.ExceptionOfDriver=null;
			_printerReaderFake.CodeOfDriver=PrintoutErrorCode.InvalidPrinterSettings;
			Assert.AreEqual(PrintoutErrorCode.InvalidPrinterSettings,new ODprintout().SettingsErrorCode);
			_printerReaderFake.CodeOfDriver=PrintoutErrorCode.Success;
			ODprintout printoutKept=new ODprintout();
			Assert.AreEqual(PrintoutErrorCode.Success,printoutKept.SettingsErrorCode);
			//It went offline after it had answered: the page view goes on, printing says it, and then it is no longer kept.
			_printerReaderFake.ExceptionOfDriver=new Win32Exception(1722);
			Assert.AreEqual(PrintoutErrorCode.Success,new ODprintout().SettingsErrorCode);
			Assert.IsFalse(printoutKept.HasValidSettings());
			Assert.AreEqual(PrintoutErrorCode.PrinterConnectionError,new ODprintout().SettingsErrorCode);
		}

		[TestMethod]
		public void AnotherDefaultPrinter_IsAskedForItsOwnPaper() {
			new ODprintout();
			_printerReaderFake.NameOfDefault="Example printer B";
			_printerReaderFake.Reading=new PrinterReading(new SizeF(390,590),new Size(400,600));
			Assert.AreEqual(new Size(400,600),new ODprintout().SizePaper);
			_printerReaderFake.NameOfDefault="Example printer A";
			Assert.AreEqual(new Size(850,1100),new ODprintout().SizePaper);
			Assert.AreEqual("Example printer A,Example printer B",Asked);
			PrinterReadings.Forget();//as after a change in Printer Setup
			new ODprintout();
			Assert.AreEqual("Example printer A,Example printer B,Example printer A",Asked);
		}

		///<summary>Some drivers give no size: letter paper then, each time.</summary>
		[TestMethod]
		public void APrinterWithoutAPrintableArea_HasLetterPaper() {
			_printerReaderFake.Reading=new PrinterReading(new SizeF(0,0),new Size(0,0));
			for(int i=0;i<2;i++) {
				ODprintout printout=new ODprintout();
				Assert.AreEqual(new Size(850,1100),printout.SizePaper);
				PaperSize paperSize=printout.PrintDoc.DefaultPageSettings.PaperSize;
				Assert.AreEqual(new Size(850,1100),new Size(paperSize.Width,paperSize.Height));
			}
			Assert.AreEqual(new Size(300,200),new ODprintout(paperSize:new PaperSize("label",300,200)).SizePaper);
		}

		///<summary>With the computer's own printer: the same as .NET says.</summary>
		[TestMethod]
		public void TheRealReader_AnswersWhatThePrinterSays() {
			PrinterReader printerReader=new PrinterReader();
			if(printerReader.CheckWindows()!=PrintoutErrorCode.Success || !new PrinterSettings().IsValid) {
				Assert.Inconclusive("No printer on this computer.");
			}
			Assert.AreEqual(new PrinterSettings().PrinterName,printerReader.GetNameOfDefault());
			Assert.AreEqual(PrintoutErrorCode.Success,printerReader.Read(new PrinterSettings(),out PrinterReading? reading));
			foreach(bool isLandscape in new[] { false,true }) {
				using PrintDocument printDocument=new PrintDocument();
				printDocument.DefaultPageSettings.Landscape=isLandscape;
				Assert.AreEqual(printDocument.DefaultPageSettings.PrintableArea.Size,reading!.SizePrintable,"Not turned.");
				Assert.AreEqual(new Size(printDocument.DefaultPageSettings.PaperSize.Width,printDocument.DefaultPageSettings.PaperSize.Height),reading.SizePaper);
			}
		}
	}
}
