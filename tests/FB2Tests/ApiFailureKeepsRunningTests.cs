// FB-4e (docs/specs/fb4-revisions.md, section 8; staff report, 2026-12-19: Treatment Plan closed the program): an unhandled exception that is the
// OpenPMS API's failure is shown in the API's words and the program keeps running; any other ends it, as before. ProgramEntry.GetApiFailureText
// decides, without a window or a database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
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
			StringAssert.Contains(text,"Procedures[0].Procedure.AptNum: a key, or null");
			StringAssert.Contains(text,"keeps running");
			StringAssert.Contains(text,"crash-20261219.txt");
		}

		[TestMethod]
		public void ClaimsAreaFailure_WrappingTheApis_KeepsRunning() {
			ApiException apiException=new ApiException("recomputeClaimEstimates",0,"","","The OpenPMS API did not answer.");
			Assert.IsNotNull(GetText(new ClaimsAreaFailedException("The OpenPMS API did not answer.",apiException),""));
		}

		[TestMethod]
		public void AnyOtherException_EndsTheProgramAsBefore() {
			Assert.IsNull(GetText(new NullReferenceException(),"crash.txt"));
			Assert.IsNull(GetText(new ApplicationException("Not allowed.",new InvalidOperationException()),"crash.txt"));
		}
	}
}
