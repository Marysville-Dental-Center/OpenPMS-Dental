// FB-4e (docs/specs/fb4-revisions.md, section 8; staff report, 2026-12-19: Treatment Plan closed the program): an unhandled exception that is the
// OpenPMS API's failure is shown in the API's words and the program keeps running; any other ends it, as before. ProgramEntry.GetApiFailureText
// decides, without a window or a database. FB-4f (section 9; 2026-12-19: Print Progress Notes closed the program): a printer's failure keeps it
// running too (GetPrintFailureText); a fault of the program's page drawing still ends it. FB-4j (section 13; 2026-12-20: an ERA's preview
// closed the program, DivideByZeroException in PageSettings.HardMarginX): that kind too; and before a preview, PrinterL.CanDrawPages and
// TryUsePrinterThatDraws find a printer Windows can draw pages for. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace FB2Tests {
	[TestClass]
	public class ApiFailureKeepsRunningTests {
		private static string? GetText(Exception exception,string pathCrashReport) {
			Type type=typeof(OpenPmsDental.FormOpenDental).Assembly.GetType("OpenPmsDental.ProgramEntry",throwOnError:true)!;
			MethodInfo methodInfo=type.GetMethod("GetApiFailureText",BindingFlags.Static|BindingFlags.NonPublic)!;
			return (string?)methodInfo.Invoke(null,new object[] { exception,pathCrashReport });
		}

		[TestMethod]
		public void ApiRefusal_ShownInTheApisWords_WithItsFieldErrors_TheProgramKeepsRunning() {
			ApiException apiException=new ApiException("previewClaimEstimates",400,"validation_failed","req-1","The request is not valid");
			typeof(ApiException).GetProperty(nameof(ApiException.FieldErrors))!.SetValue(apiException,
				new[] { new ApiFieldError("Procedures[0].Procedure.AptNum","a key, or null") });
			string? text=GetText(apiException,"crash-20261219.txt");
			Assert.IsNotNull(text);
			StringAssert.Contains(text,"The request is not valid");
			StringAssert.Contains(text,"Procedure 1 > Procedure > Appointment number: a key, or null");//FB-4h: in words
			StringAssert.Contains(text,"keeps running");
			StringAssert.Contains(text,"crash-20261219.txt");
		}

		[TestMethod]
		public void ClaimsAreaFailure_WrappingTheApis_KeepsRunning() {
			ApiException apiException=new ApiException("recomputeClaimEstimates",0,"","","The OpenPMS API did not answer.");
			Assert.IsNotNull(GetText(new ClaimsAreaFailedException("The OpenPMS API did not answer.",apiException),""));
		}

		///<summary>What the program made of a refusal, in its own words, ended the program; a fault of the program still does, whatever is behind it.</summary>
		[TestMethod]
		public void ARefusalInTheProgramsWords_KeepsRunning_AndAFaultDoesNot() {
			ApiException apiException=new ApiException("deleteSite",409,"in_use","req-1","The site is used");
			StringAssert.Contains(GetText(new CodeBase.ODException("Site is already in use by patient(s).",apiException),""),"Site is already in use by patient(s).");
			Assert.IsNotNull(GetText(new Exception("Course is in use.",apiException),""));
			Assert.IsNull(GetText(new InvalidOperationException("A fault.",apiException),""));
			Assert.IsNull(GetText(new ApplicationException("Nothing of the API."),""));
		}

		///<summary>A note that could not be checked for card numbers was not saved: staff are told, and the program keeps running.</summary>
		[TestMethod]
		public void ANoteThatCouldNotBeChecked_IsShown_AndTheProgramKeepsRunning() {
			Type type=typeof(OpenPmsDental.FormOpenDental).Assembly.GetType("OpenPmsDental.ProgramEntry",throwOnError:true)!;
			MethodInfo methodInfo=type.GetMethod("GetNoteFailureText",BindingFlags.Static|BindingFlags.NonPublic)!;
			StringAssert.Contains((string?)methodInfo.Invoke(null,new object[] { new OpenPmsDentalBusiness.VendorDirect.CardNumberCheckException() }),"nothing was saved");
			Assert.IsNull(methodInfo.Invoke(null,new object[] { new ApplicationException("Another") }));
		}

		///<summary>The server's computer was switched off: .NET tells a connection that is not made in time as a cancelled task, and the program says that the API is not available.</summary>
		[TestMethod]
		public void ARequestWithoutAnAnswer_IsShown_AndTheProgramKeepsRunning() {
			Type type=typeof(OpenPmsDental.FormOpenDental).Assembly.GetType("OpenPmsDental.ProgramEntry",throwOnError:true)!;
			MethodInfo methodInfo=type.GetMethod("GetNoAnswerText",BindingFlags.Static|BindingFlags.NonPublic)!;
			string? Ask(Exception exception) => (string?)methodInfo.Invoke(null,new object[] { exception,"crash-20261231.txt" });
			TaskCanceledException taskCanceledException=new TaskCanceledException("The operation was canceled.",new TimeoutException("A connection could not be established within the configured ConnectTimeout."));
			foreach(Exception exception in new Exception[] { taskCanceledException,new AggregateException(taskCanceledException),new OperationCanceledException(),new System.Net.Http.HttpRequestException("No such host is known.") }) {
				string? text=Ask(exception);
				Assert.IsNotNull(text,exception.GetType().Name);
				StringAssert.Contains(text,"keeps running");
				StringAssert.Contains(text,"look whether it was saved");
				StringAssert.Contains(text,"crash-20261231.txt");
				Assert.IsFalse(text!.Contains("canceled",StringComparison.Ordinal) || text.Contains("host",StringComparison.Ordinal),text);
			}
			//A fault of the program still ends it, whatever is behind it.
			Assert.IsNull(Ask(new InvalidOperationException("A fault.",taskCanceledException)));
			Assert.IsNull(Ask(new NullReferenceException()));
			Assert.IsNull(Ask(new AggregateException(taskCanceledException,new NullReferenceException())));
		}

		///<summary>A step that still asks the database on a computer without one: nothing was sent. A server that does not answer ends the program as before.</summary>
		[TestMethod]
		public void AQuestionForADatabaseThatIsNotThere_IsShown_AndTheProgramKeepsRunning() {
			Type type=typeof(OpenPmsDental.FormOpenDental).Assembly.GetType("OpenPmsDental.ProgramEntry",throwOnError:true)!;
			MethodInfo methodInfo=type.GetMethod("GetNoDatabaseText",BindingFlags.Static|BindingFlags.NonPublic)!;
			string? text=(string?)methodInfo.Invoke(null,new object[] { new DataConnectionBase.NoDatabaseException("TaskLists.GetAll") });
			StringAssert.Contains(text,"noted for support");
			Assert.IsFalse(text!.Contains("atabase") || text.Contains("TaskLists"),text);
			StringAssert.Contains(text,"keeps running");
			Assert.IsNull(methodInfo.Invoke(null,new object[] { new InvalidOperationException("Another") }));
		}

		///<summary>A value that the API does not tell this user, which a window forgot: the EHR window of the Chart ended the program for whoever may not see birth dates.</summary>
		[TestMethod]
		public void AValueThatThisUserMayNotSee_IsSaid_AndTheProgramKeepsRunning() {
			Type type=typeof(OpenPmsDental.FormOpenDental).Assembly.GetType("OpenPmsDental.ProgramEntry",throwOnError:true)!;
			MethodInfo methodInfo=type.GetMethod("GetNotToldText",BindingFlags.Static|BindingFlags.NonPublic)!;
			string? text=(string?)methodInfo.Invoke(null,new object[] { new ColumnNotKnownException("Patient","Birthdate","") });
			StringAssert.Contains(text,"you may not see");
			Assert.IsFalse(text!.Contains("Patient.Birthdate") || text.Contains("API"),text);
			StringAssert.Contains(text,"keeps running");
			Assert.IsNull(methodInfo.Invoke(null,new object[] { new InvalidOperationException("Another") }));
		}

		private static string? GetPrintText(Exception exception) {
			Type type=typeof(OpenPmsDental.FormOpenDental).Assembly.GetType("OpenPmsDental.ProgramEntry",throwOnError:true)!;
			MethodInfo methodInfo=type.GetMethod("GetPrintFailureText",BindingFlags.Static|BindingFlags.NonPublic)!;
			return (string?)methodInfo.Invoke(null,new object[] { exception,"crash-print.txt" });
		}

		///<summary>A page drawn on a picture, as a preview draws it, with no printer's page involved.</summary>
		private sealed class PicturePrintController:PrintController {
			private Bitmap? _bitmap;
			public override Graphics OnStartPage(PrintDocument document,PrintPageEventArgs e) {
				base.OnStartPage(document,e);
				_bitmap?.Dispose();
				_bitmap=new Bitmap(100,100);
				return Graphics.FromImage(_bitmap);
			}
			public override void OnEndPrint(PrintDocument document,PrintEventArgs e) {
				_bitmap?.Dispose();
				_bitmap=null;
				base.OnEndPrint(document,e);
			}
		}

		///<summary>The exception .NET's drawing code throws while a document prints: GDI+'s "Parameter is not valid" kind, an ArgumentException
		///from System.Drawing under System.Drawing.Printing.</summary>
		private static Exception GetDrawingFailureWhilePrinting() {
			using PrintDocument printDocument=new PrintDocument();
			printDocument.PrintController=new PicturePrintController();
			printDocument.PrintPage+=(sender,e) => {
				using Font font=new Font(FontFamily.GenericSansSerif,0f);//GDI+ refuses a size of 0
			};
			try {
				printDocument.Print();
			}
			catch(Exception ex) {
				return ex;
			}
			throw new AssertFailedException("The page was drawn; no exception to test.");
		}

		[TestMethod]
		public void PrinterFailure_WhilePrinting_KeepsRunning_WithWhatToCheck() {
			Exception exception=GetDrawingFailureWhilePrinting();
			string? text=GetPrintText(exception);
			Assert.IsNotNull(text,exception.GetType().Name+": "+exception.StackTrace);
			StringAssert.Contains(text,"could not print or preview");
			StringAssert.Contains(text,"choose another printer");
			StringAssert.Contains(text,"keeps running");
			StringAssert.Contains(text,"crash-print.txt");
		}

		[TestMethod]
		public void PageDrawingFault_AndDrawingFailureOutsidePrinting_EndTheProgramAsBefore() {
			Assert.IsNull(GetPrintText(new NullReferenceException()));
			Assert.IsNull(GetPrintText(new ArgumentNullException("graphics")));
			Exception exceptionNotPrinting;
			try {
				using Font font=new Font(FontFamily.GenericSansSerif,0f);
				throw new AssertFailedException("The font was made; no exception to test.");
			}
			catch(ArgumentException ex) {
				exceptionNotPrinting=ex;
			}
			Assert.IsNull(GetPrintText(exceptionNotPrinting),"A drawing failure outside printing is not a printer's");
			Assert.IsNull(GetText(GetDrawingFailureWhilePrinting(),"crash.txt"),"A printer's failure is not the API's");
		}

		///<summary>FB-4j: .NET's division by a printer's resolution, thrown in System.Drawing.Printing, is a printer's failure; a division by zero in
		///the program's own page drawing is not.</summary>
		///<summary>FB-4j: .NET's division by a printer's resolution (PageSettings.HardMarginX on a printer whose device Windows does not make) counts
		///as a printer's failure; a division by zero in the program's own page drawing does not. The printer's division needs a printer whose device
		///Windows cannot make (a printer that is not installed gives InvalidPrinterException first), so only the program's own is made here.</summary>
		[TestMethod]
		public void DivisionByZero_InTheProgramsOwnPageDrawing_EndsTheProgramAsBefore() {
			using PrintDocument printDocument=new PrintDocument();
			printDocument.PrintController=new PicturePrintController();
			int zero=0;
			printDocument.PrintPage+=(sender,e) => e.Graphics!.DrawLine(Pens.Black,0,0,100/zero,0);
			try {
				printDocument.Print();
				throw new AssertFailedException("The page was drawn; no exception to test.");
			}
			catch(DivideByZeroException ex) {
				Assert.IsNull(GetPrintText(ex),"The program's own page drawing divided by zero: not a printer's failure");
			}
		}

		///<summary>FB-4j: a printer that is not installed cannot draw pages, and says why; the preview then uses an installed printer that can, keeping
		///the page settings. Inconclusive on a computer where no installed printer can draw pages.</summary>
		[TestMethod]
		public void PrinterThatCannotDraw_ThePreviewUsesOneThatCan() {
			Type type=typeof(OpenPmsDental.FormOpenDental).Assembly.GetType("OpenPmsDental.PrinterL",throwOnError:true)!;
			MethodInfo methodCan=type.GetMethod("CanDrawPages",BindingFlags.Static|BindingFlags.NonPublic)!;
			MethodInfo methodTry=type.GetMethod("TryUsePrinterThatDraws",BindingFlags.Static|BindingFlags.NonPublic)!;
			using PrintDocument printDocument=new PrintDocument();
			printDocument.PrinterSettings.PrinterName="FB-4j printer that is not installed";
			printDocument.DefaultPageSettings.PaperSize=new PaperSize("default",850,1100);
			printDocument.DefaultPageSettings.Landscape=true;
			object?[] argsCan=new object?[] { printDocument.PrinterSettings,printDocument.DefaultPageSettings,null };
			Assert.IsFalse((bool)methodCan.Invoke(null,argsCan)!,"A printer that is not installed cannot draw pages");
			Assert.IsFalse(string.IsNullOrEmpty((string?)argsCan[2]),"It says why");
			object?[] argsTry=new object?[] { printDocument,null,null };
			bool isFound=(bool)methodTry.Invoke(null,argsTry)!;
			if(!isFound) {
				Assert.AreEqual("FB-4j printer that is not installed",printDocument.PrinterSettings.PrinterName,"None found: the chosen printer is kept");
				Assert.Inconclusive("No installed printer on this computer can draw pages");
			}
			Assert.AreNotEqual("FB-4j printer that is not installed",printDocument.PrinterSettings.PrinterName);
			StringAssert.Contains((string)argsTry[1]!,"could not be used","The preview's title says another printer is used");
			Assert.IsTrue(printDocument.DefaultPageSettings.Landscape,"The page settings are kept");
			Assert.AreEqual(850,printDocument.DefaultPageSettings.PaperSize.Width);
			object?[] argsCanNow=new object?[] { printDocument.PrinterSettings,printDocument.DefaultPageSettings,null };
			Assert.IsTrue((bool)methodCan.Invoke(null,argsCanNow)!,(string?)argsCanNow[2]);
		}

		[TestMethod]
		public void AnyOtherException_EndsTheProgramAsBefore() {
			Assert.IsNull(GetText(new NullReferenceException(),"crash.txt"));
			Assert.IsNull(GetText(new ApplicationException("Not allowed.",new InvalidOperationException()),"crash.txt"));
		}
	}
}
