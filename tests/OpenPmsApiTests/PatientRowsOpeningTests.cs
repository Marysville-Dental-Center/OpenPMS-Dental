// HALF-FILLED: the races of a patient and the requirements of an appointment are read as their windows open. With the server away in that moment the windows stood there half filled, and Save ended the
// program: what was typed in Edit Patient Information or Edit Appointment under them was lost.
// Synthetic data only, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PatientRowsOpeningTests {
		private TasksKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			B.SchoolClasses.FillCacheFromTable(B.Crud.SchoolClassCrud.ListToTable(new List<B.SchoolClass>()));
			B.SchoolCourses.FillCacheFromTable(B.Crud.SchoolCourseCrud.ListToTable(new List<B.SchoolCourse>()));
			B.Providers.FillCacheFromTable(B.Crud.ProviderCrud.ListToTable(new List<B.Provider>()));
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients || x==ApiArea.Clinical;
			_kit.Server.FuncRaw=x => new FakeRawAnswer { Status=503,ContentType="application/problem+json",
				Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"The database cannot be reached\",\"status\":503}") };
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			B.SchoolClasses.ClearCache();
			B.SchoolCourses.ClearCache();
			B.Providers.ClearCache();
			_kit.Dispose();
		}

		[TestMethod]
		[Timeout(120000)]
		public void Races_OpenedWithTheServerAway_SaysSo_AndCloses() {
			ApiSendAsyncTests.RunInWindow(form => {
				FrmPatientRaceEthnicity frmPatientRaceEthnicity=new FrmPatientRaceEthnicity { PatientCur=new B.Patient { PatNum=5 },
					ListPatientRacesAll=new List<B.PatientRace> { new B.PatientRace { PatNum=5,CdcrecCode="2106-3",Description="WHITE" } } };
				frmPatientRaceEthnicity.ShowDialog();
				Assert.IsFalse(frmPatientRaceEthnicity.IsDialogOK);//Edit Patient Information keeps the races that it has
				return Task.CompletedTask;
			});
			AssertAskedAndSaid();
		}

		[TestMethod]
		[Timeout(120000)]
		public void RequirementsOfAnAppointment_OpenedWithTheServerAway_SaysSo_AndCloses() {
			ApiSendAsyncTests.RunInWindow(form => {
				using FormReqAppt formReqAppt=new FormReqAppt { AptNum=61,PatNum=5 };
				formReqAppt.ShowInTaskbar=false;
				Assert.AreEqual(DialogResult.Cancel,formReqAppt.ShowDialog(form));
				return Task.CompletedTask;
			});
			AssertAskedAndSaid();
		}

		private void AssertAskedAndSaid() {
			Assert.AreEqual("This could not be read. Please try again.",string.Join(" | ",_kit.ListShown));
			Assert.AreNotEqual(0,_kit.Server.GetRequests().Count,"It asked.");
			Assert.AreEqual(0,_kit.Server.GetRequests().Count(x => x.Method!="GET"));
		}
	}
}
