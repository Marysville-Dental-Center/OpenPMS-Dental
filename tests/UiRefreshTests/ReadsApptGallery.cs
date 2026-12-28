// READS-APPT (docs/port-notes/READS-APPT.md, parts 4 and 5): pictures of Edit Appointment and of the lists beside the schedule on DocScreenshots' fictional practice, at 100% and 150%: as they are (before), while the
// answer of the OpenPMS API is on its way, when none comes, and a list whose rows changed elsewhere. Opt-in: OPMS_READS_APPT_GALLERY names the folder. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ReadsApptGallery {
		public const string VARIABLE_FOLDER="OPMS_READS_APPT_GALLERY";

		[TestMethod]
		public void ReadsApptGallery_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			string? skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			Directory.CreateDirectory(folder);
			List<string> listSaved=new List<string>();
			List<string> listFailed=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US",false);
					DocScreenshotDb.Create(dbName);
					DocSampleData docSampleData=DocSampleData.Insert();
					FormOpenDental.PatNumCur=docSampleData.PatNumSelected;
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach(float scale in new[] { 1f,1.5f }) {
							foreach((string name,Func<FormODBase> funcMake) in new (string,Func<FormODBase>)[] { ("edit-appointment",() => new FormApptEdit(docSampleData.AptNumSelected)),
								("confirmation-list",() => new FormConfirmList()),("unscheduled-list",() => new FormUnsched()),("planned-tracker",() => new FormTrackNext()),("asap-list",() => new FormASAP()),
								("lab-cases",() => new FormLabCases()) })
							{
								string Name(string state) => name+"-"+state+"-"+(int)Math.Round(scale*100);
								DocScreenshots.Save(folder,Name("before"),listSaved,listFailed,() => FB3Gallery.DrawDialogAt(funcMake(),scale));
								if(name=="unscheduled-list") {
									DocScreenshots.Save(folder,Name("changed"),listSaved,listFailed,() => FB3Gallery.DrawDialogAt(funcMake(),scale,form => {
										GridOD grid=(GridOD)typeof(FormUnsched).GetField("grid",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(form)!;
										grid.Title+=" - something changed at 10:42 AM; Refresh shows it";//as ApiListWindow says it (AppointmentListsTests)
										DocScreenshots.Settle();
									}));
								}
								DocScreenshots.Save(folder,Name("loading"),listSaved,listFailed,() => DrawFromApi(funcMake,scale,isAnswered:false));
								DocScreenshots.Save(folder,Name("no-answer"),listSaved,listFailed,() => DrawFromApi(funcMake,scale,isAnswered:true));
							}
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
					}
				},TimeSpan.FromMinutes(20));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				FormOpenDental.PatNumCur=0;
				DocScreenshotDb.Drop(dbName);
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
		}

		///<summary>The window itself asks, and gets no session: at once, or not before the picture is made.</summary>
		private static Bitmap DrawFromApi(Func<FormODBase> funcMake,float scale,bool isAnswered) {
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim(isAnswered);
			ApiRows.FuncGetSessionOverride=() => {
				manualResetEventSlim.Wait(TimeSpan.FromMinutes(1));
				throw new ApiException("",0,"","","The OpenPMS API does not answer.");
			};
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Appointments;
			try {
				return FB3Gallery.DrawDialogAt(funcMake(),scale,form => {
					DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(700);//the notice waits a moment before it shows
					while(DateTime.Now<dateTimeEnd) {
						DocScreenshots.Settle();
						Thread.Sleep(20);
					}
				});
			}
			finally {
				manualResetEventSlim.Set();
				Thread.Sleep(200);//the question ends before the next window
				ApiRouting.FuncIsReadRoutedOverride=null;
				ApiRows.FuncGetSessionOverride=null;
			}
		}
	}
}
