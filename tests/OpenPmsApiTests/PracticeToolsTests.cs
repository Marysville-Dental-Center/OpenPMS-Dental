// The tools of staff that change many records at once (Misc Tools): what they change, and what staff read before. No database, no window. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Globalization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using PatientStatus=OpenPmsDentalBusiness.PatientStatus;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PracticeToolsTests {
		///<summary>Telephone Numbers wrote a number from abroad as one of ten digits with something before it, and moved the dash of one with words after it.</summary>
		[TestMethod]
		public void ReFormat_TenDigitsOnly_OrElevenWithAOneBefore() {
			CultureInfo cultureInfo=CultureInfo.CurrentCulture;
			try {
				CultureInfo.CurrentCulture=new CultureInfo("en-US");
				foreach((string typed,string written) in new[] {
					("2065550133","(206)555-0133"),("12065550133","1(206)555-0133"),("206-555-0133","(206)555-0133"),("1-206-555-0133","1(206)555-0133"),("206 555-0133","(206)555-0133"),
					("206 555 0133","(206)555-0133"),("(206) 555 0133","(206)555-0133"),("(206) 555-0133","(206)555-0133"),("(206-555-0133","(206)555-0133"),("206)555-0133","(206)555-0133"),
					("206555-0133","(206)555-0133"),("","") })
				{
					Assert.AreEqual(written,TelephoneNumbers.ReFormat(typed),typed);
				}
				foreach(string other in new[] { "44207946012","442079460123","+44 20 7946 0123","2065550133 (his mother)","206-555-0133 (his mother)","(206) 555-0133 x12","206-555-01334","2-206-555-0133","5550133","555-0133",
					"(206)555-0133","1(206)555-0133","none" })
				{
					Assert.AreEqual(other,TelephoneNumbers.ReFormat(other));
				}
			}
			finally {
				CultureInfo.CurrentCulture=cultureInfo;
			}
		}

		///<summary>Patient Status Setter: a recall that is turned off loses its due date for good, which nobody was told.</summary>
		[TestMethod]
		public void PatientStatusSetter_SaysWhatBecomesOfTheRecalls() {
			StringAssert.Contains(ApiRecalls.GetNoteBeforeStatus(PatientStatus.Inactive,PatientStatus.Patient),"lose their due dates, also those typed by hand");
			StringAssert.Contains(ApiRecalls.GetNoteBeforeStatus(PatientStatus.Archived,PatientStatus.Patient),"do not come back");
			StringAssert.Contains(ApiRecalls.GetNoteBeforeStatus(PatientStatus.Patient,PatientStatus.Inactive),"the due dates that they had before do not come back");
			Assert.AreEqual("",ApiRecalls.GetNoteBeforeStatus(PatientStatus.Patient,PatientStatus.Patient));
			string source=System.IO.File.ReadAllText(System.IO.Path.Combine(ApiAreaTests.FindRepoRoot(),"OpenPmsDental","Forms","FormPatientStatusTool.cs"));
			StringAssert.Contains(source,"GetNoteBeforeStatus(_patientStatusTo,_patientStatusFrom)");
		}
	}
}
