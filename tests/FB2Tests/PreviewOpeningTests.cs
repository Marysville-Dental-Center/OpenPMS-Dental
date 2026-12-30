// How a page view opens (PrinterL.PreviewClassic): what the printer answered once is not asked again before the window shows, a printer that takes long doesn't hold the window, and the pages and margins are the
// same as when .NET asks the driver each time (docs/port-notes/SPEED.md). Nothing is printed: the pages go to the preview alone. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;

namespace FB2Tests {
	[TestClass]
	public class PreviewOpeningTests {
		private const BindingFlags STATIC=BindingFlags.Static|BindingFlags.NonPublic;

		///<summary>The computer's own printer, with how often it was asked for its sizes and what a test puts between.</summary>
		private sealed class PrinterReaderCounted:IPrinterReader {
			private readonly PrinterReader _printerReader=new PrinterReader();
			public int Count;
			///<summary>Takes the number of the question and the answer.</summary>
			public Func<int,PrinterReading,PrinterReading?>? FuncAnswer;

			public PrintoutErrorCode CheckWindows() => _printerReader.CheckWindows();

			public string? GetNameOfDefault() => _printerReader.GetNameOfDefault();

			public PrintoutErrorCode Read(PrinterSettings printerSettings,out PrinterReading? reading) {
				int number=Interlocked.Increment(ref Count);
				PrintoutErrorCode printoutErrorCode=_printerReader.Read(printerSettings,out reading);
				if(reading!=null && FuncAnswer!=null) {
					reading=FuncAnswer(number,reading);
				}
				return printoutErrorCode==PrintoutErrorCode.Success && reading==null ? PrintoutErrorCode.InvalidPrinterSettings : printoutErrorCode;
			}
		}

		private IPrinterReader _printerReaderWas=null!;
		private PrinterReaderCounted _printerReader=null!;

		[TestInitialize]
		public void SetUp() {
			Fb2Db.Begin();
			if(new ODprintout().SettingsErrorCode!=PrintoutErrorCode.Success) {
				Assert.Inconclusive("No printer on this computer.");
			}
			_printerReaderWas=PrinterReadings.Reader;
			PrinterReadings.Reader=_printerReader=new PrinterReaderCounted();
			PrinterReadings.Forget();
		}

		[TestCleanup]
		public void CleanUp() {
			if(_printerReaderWas!=null) {
				PrinterReadings.Reader=_printerReaderWas;
				PrinterReadings.Forget();
			}
		}

		private delegate bool EnumWindow(IntPtr hwnd,IntPtr lParam);
		[DllImport("user32.dll")]
		private static extern bool EnumThreadWindows(uint threadId,EnumWindow enumWindow,IntPtr lParam);
		[DllImport("user32.dll")]
		private static extern bool IsWindowVisible(IntPtr hwnd);
		[DllImport("user32.dll",CharSet=CharSet.Unicode)]
		private static extern int GetWindowTextW(IntPtr hwnd,StringBuilder stringBuilder,int length);
		[DllImport("kernel32.dll")]
		private static extern uint GetCurrentThreadId();

		private static bool IsPreviewVisible(uint threadId) {
			bool isVisible=false;
			EnumThreadWindows(threadId,(hwnd,lParam) => {
				StringBuilder stringBuilder=new StringBuilder(200);
				GetWindowTextW(hwnd,stringBuilder,200);
				isVisible|=IsWindowVisible(hwnd) && stringBuilder.ToString().StartsWith("Print Preview",StringComparison.Ordinal);
				return !isVisible;
			},IntPtr.Zero);
			return isVisible;
		}

		private sealed class Opened {
			///<summary>Milliseconds from the call until the window is there, and until its pages are drawn.</summary>
			public double MsShown;
			public double MsPages;
			public int CountPages;
			public Size SizePage;
			public double Zoom;
			public ManualResetEventSlim Shown=new ManualResetEventSlim();
		}

		private static void RunWindows(Action action) {
			StaRunner.Run(() => {
				Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException,threadScope:true);//else Windows Forms shows a window that nobody closes
				action();
			});
		}

		///<summary>Opens a page view of so many pages and closes it when they are drawn. Another thread sees when the window is there: the window's own cannot while it is held.</summary>
		private static Opened Open(int count,PaperSize? paperSize,Opened? opened=null) {
			opened??=new Opened();
			int page=0;
			uint threadId=GetCurrentThreadId();
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			Stopwatch stopwatch=Stopwatch.StartNew();
			Task task=Task.Run(() => {
				while(!cancellationTokenSource.IsCancellationRequested) {
					if(IsPreviewVisible(threadId)) {
						opened.MsShown=stopwatch.Elapsed.TotalMilliseconds;
						opened.Shown.Set();
						return;
					}
					Thread.Sleep(2);
				}
			});
			using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=5 };
			timer.Tick+=(sender,e) => {
				FormPrintPreview? formPrintPreview=Application.OpenForms.OfType<FormPrintPreview>().FirstOrDefault();
				if(formPrintPreview!=null && opened.MsPages>0 && opened.Shown.IsSet) {
					opened.Zoom=((PrintPreviewControl)typeof(FormPrintPreview).GetField("printPreviewControl2",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(formPrintPreview)!).Zoom;
					formPrintPreview.Close();
				}
			};
			timer.Start();
			PrinterL.TryPreview((sender,e) => {
				page++;
				using Font font=new Font("Segoe UI",9);
				for(int i=0;i<30;i++) {
					e.Graphics!.DrawString("Page "+page+", line "+i+": Example text",font,Brushes.Black,e.MarginBounds.Left,e.MarginBounds.Top+i*22);
				}
				opened.SizePage=e.PageBounds.Size;
				opened.CountPages=page;
				e.HasMorePages=page<count;
				if(!e.HasMorePages) {
					opened.MsPages=stopwatch.Elapsed.TotalMilliseconds;
				}
			},null,margins:new Margins(0,0,0,0),printoutOrigin:PrintoutOrigin.AtMargin,paperSize:paperSize,totalPages:count);
			cancellationTokenSource.Cancel();
			task.Wait();
			return opened;
		}

		private static PageSettings GetSettingsAsDotNetHasThem(bool isLandscape) {
			PageSettings pageSettings=new PageSettings();
			pageSettings.Landscape=isLandscape;
			return pageSettings;
		}

		///<summary>The first view asks the printer for its sizes; the next ones don't, whatever the count of their pages. The pages have the printer's paper all the same.</summary>
		[TestMethod]
		public void ThePrinterIsAskedForItsSizesOnce() {
			RunWindows(() => {
				PaperSize paperSize=GetSettingsAsDotNetHasThem(false).PaperSize;
				foreach(int count in new[] { 1,3,2 }) {
					Opened opened=Open(count,null);
					Assert.AreEqual(count,opened.CountPages);
					Assert.AreEqual(new Size(paperSize.Width,paperSize.Height),opened.SizePage);
				}
				Assert.AreEqual(new Size(400,300),Open(1,new PaperSize("label",400,300)).SizePage);
				Assert.AreEqual(1,_printerReader.Count);
			});
			string root=AppContext.BaseDirectory;
			while(!File.Exists(Path.Combine(root,"OpenDental.Local.slnf"))) {
				root=Path.GetDirectoryName(root)??throw new AssertFailedException("The source is not there.");
			}
			string source=File.ReadAllText(Path.Combine(root,"OpenPmsDental","UI","FormPrintPreview.cs"));
			foreach(string slow in new[] { "PageSettings.PaperSize","PrintableArea","HardMargin" }) {
				Assert.IsFalse(source.Contains(slow,StringComparison.Ordinal),slow+": each time it is read, the printer is asked again on the window's thread.");
			}
		}

		///<summary>The paper of the printer was changed since: it is asked again, and takes as long as it likes. The window is there meanwhile.</summary>
		[TestMethod]
		public void APrinterThatTakesLong_DoesNotHoldTheWindow() {
			RunWindows(() => {
				Opened opened=new Opened();
				int threadWindow=Environment.CurrentManagedThreadId;
				bool isShownMeanwhile=false;
				bool isAskedInWindow=false;
				_printerReader.FuncAnswer=(number,reading) => {
					if(number==1) {
						return new PrinterReading(reading.SizePrintable,new Size(111,222),new PaperSize("before",111,222) { RawKind=(int)PaperKind.A6Rotated });
					}
					isAskedInWindow=Environment.CurrentManagedThreadId==threadWindow;
					isShownMeanwhile=opened.Shown.Wait(TimeSpan.FromSeconds(30));
					Thread.Sleep(300);//what a window without its document draws
					return reading;
				};
				Open(2,null,opened);
				Assert.AreEqual(2,_printerReader.Count);
				Assert.IsFalse(isAskedInWindow,"The printer is asked on the window's thread.");
				Assert.IsTrue(isShownMeanwhile,"The window did not show before the printer had answered.");
				PaperSize paperSize=GetSettingsAsDotNetHasThem(false).PaperSize;
				Assert.AreEqual(new Size(paperSize.Width,paperSize.Height),opened.SizePage,"The pages have the paper of now.");
				Assert.AreEqual(2,opened.CountPages);
				double zoom=opened.Zoom;
				Assert.AreEqual(zoom,Open(2,null).Zoom,0.0001,"The zoom is that of the paper of now.");
			});
		}

		private static (object previewPrinter,string refusal) Ask(ODprintout printout) {
			object previewPrinter=typeof(PrinterL).GetMethod("AskForPreview",STATIC)!.Invoke(null,new object[] { printout })!;
			return (previewPrinter,(string)previewPrinter.GetType().GetField("Refusal")!.GetValue(previewPrinter)!);
		}

		[TestMethod]
		public void TheMarginsAreThoseOfDotNet() {
			foreach(bool isLandscape in new[] { false,true }) {
				PageSettings pageSettings=GetSettingsAsDotNetHasThem(isLandscape);
				object printerAnswer=typeof(PrinterL).GetMethod("AskPrinter",STATIC)!.Invoke(null,new object[] { pageSettings.PrinterSettings,pageSettings })!;
				Assert.AreEqual(new Size((int)pageSettings.HardMarginX,(int)pageSettings.HardMarginY),printerAnswer.GetType().GetField("HardMargins")!.GetValue(printerAnswer));
				Assert.AreEqual(pageSettings.PaperSize.RawKind,printerAnswer.GetType().GetField("PaperRawKind")!.GetValue(printerAnswer));
			}
			ODprintout printout=new ODprintout(margins:new Margins(0,7,300,40));
			Assert.AreEqual("",Ask(printout).refusal);
			PageSettings pageSettingsUpright=GetSettingsAsDotNetHasThem(false);
			int x=(int)pageSettingsUpright.HardMarginX;
			int y=(int)pageSettingsUpright.HardMarginY;
			Assert.AreEqual(new Margins(x,Math.Max(7,x),Math.Max(300,y),Math.Max(40,y)),printout.PrintDoc.DefaultPageSettings.Margins);
		}

		///<summary>What was said before the window is said over it now, and nothing is drawn.</summary>
		[TestMethod]
		public void APrinterThatRefuses_IsSaid() {
			_printerReader.FuncAnswer=(number,reading) => number==1 ? new PrinterReading(reading.SizePrintable,reading.SizePaper) : null;
			Assert.AreEqual(PrintoutErrorCode.InvalidPrinterSettings.GetDescription(),Ask(new ODprintout()).refusal);
		}

		///<summary>The document names Windows' default printer, so .NET doesn't look for it at each question; a printer that was chosen stays.</summary>
		[TestMethod]
		public void TheDocumentNamesTheDefaultPrinter() {
			string name=new PrinterSettings().PrinterName;
			ODprintout printout=new ODprintout();
			Assert.AreEqual(name,typeof(PrinterSettings).GetField("_printerName",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(printout.PrintDoc.PrinterSettings));
			Assert.IsTrue(printout.PrintDoc.PrinterSettings.IsDefaultPrinter);
			printout.PrintDoc.PrinterSettings.PrinterName="Example printer that is not installed";
			Assert.IsFalse(printout.HasValidSettings());
			Assert.AreEqual("Example printer that is not installed",printout.PrintDoc.PrinterSettings.PrinterName);
		}

		///<summary>How long page views take to open here. OPMS_PREVIEW_MEASURE: the file for the times; without it nothing is measured.</summary>
		[TestMethod]
		[Timeout(600000)]
		public void Measure_Opening() {
			string file=Environment.GetEnvironmentVariable("OPMS_PREVIEW_MEASURE")??"";
			if(file=="") {
				return;
			}
			RunWindows(() => {
				foreach((string name,int count,PaperSize? paperSize) in new[] { ("1 page",1,(PaperSize?)null),("1 page, its own paper",1,new PaperSize("label",400,300)),("5 pages",5,null) }) {
					List<Opened> listTimes=Enumerable.Range(0,7).Select(x => Open(count,paperSize)).ToList();
					string Show(double ms) => ms.ToString("0",CultureInfo.InvariantCulture);
					File.AppendAllLines(file,new[] { name+": first shown "+Show(listTimes[0].MsShown)+", pages "+Show(listTimes[0].MsPages)+"; median shown "+Show(listTimes.Skip(1).Select(x => x.MsShown).Order().ElementAt(3))
						+", pages "+Show(listTimes.Skip(1).Select(x => x.MsPages).Order().ElementAt(3)) });
				}
			});
		}
	}
}
