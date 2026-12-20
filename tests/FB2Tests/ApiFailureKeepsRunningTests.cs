// FB-4e (docs/specs/fb4-revisions.md, section 8; staff report, 2026-12-19: Treatment Plan closed the program): an unhandled exception that is the
// OpenPMS API's failure is shown in the API's words and the program keeps running; any other ends it, as before. ProgramEntry.GetApiFailureText
// decides, without a window or a database. FB-4f (section 9; 2026-12-19: Print Progress Notes closed the program): a printer's failure keeps it
// running too (GetPrintFailureText); a fault of the program's page drawing still ends it. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Reflection;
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

		[TestMethod]
		public void AnyOtherException_EndsTheProgramAsBefore() {
			Assert.IsNull(GetText(new NullReferenceException(),"crash.txt"));
			Assert.IsNull(GetText(new ApplicationException("Not allowed.",new InvalidOperationException()),"crash.txt"));
		}
	}
}
