// The gallery of RPT-PERIOD (docs/specs/report-periods.md): Reports > Standard and every report window with a date range, at 100% and 150%,
// on DocScreenshots' fictional practice in a scratch database. The windows are found by name, so the same test draws the before pictures from
// the previous build. Opt-in: OPMS_RPTPERIOD_GALLERY names the folder. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class RptPeriodGallery {
		private const string VARIABLE_FOLDER="OPMS_RPTPERIOD_GALLERY";

		///<summary>The report windows with a date range (report-periods.md, "Today"), and the Reports window.</summary>
		public static readonly string[] ArrayWindows={
			"FormReportsMore",
			"FormRpAdjSheet","FormRpPaySheet","FormRpProcSheet","FormRpWriteoffSheet","FormRpPPOwriteoffs","FormRpUnearnedIncome",
			"FormRpPresentedTreatmentProduction","FormRpTreatPlanPresentationStatistics","FormRpAccountingGenLedg","FormRpAccountingProfitLoss",
			"FormRpPHRawPop","FormRpPHRawScreen","FormRpActivePatients","FormRpBrokenAppointments","FormRpInsOverpaid",
			"FormRpArizonaPrimaryCareEligibility","FormRpArizonaPrimaryCareEncounter","FormRpPayPlans","FormRpAppointments","FormRpCapitation",
			"FormRpFinanceCharge","FormSupplyUsageReport",
			"FormRpProdInc","FormRpNewPatients","FormRpProdGoal","FormRpReferralAnalysis","FormRpNetProdDetail","FormRpProviderPayroll",
			"FormRpClaimNotSent","FormRpDPPOvercharged","FormRpHiddenPaySplits","FormRpInsPendingSupplementals","FormRpOutstandingIns",
			"FormRpPatPortionUncollected","FormRpProcNotBilledIns","FormRpProcNote","FormRpProcOverpaid","FormRpProcedures","FormRpUdsPlus",
		};

		[TestMethod]
		public void Gallery_RptPeriod_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the RPT-PERIOD pictures.");
			}
			string? skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=(CultureInfo)new CultureInfo("en-US",false).Clone();
			cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";
			CultureInfo cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture;
			CultureInfo.DefaultThreadCurrentCulture=cultureInfo;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=cultureInfo;
					Thread.CurrentThread.CurrentUICulture=cultureInfo;
					DocScreenshotDb.Create(dbName);
					DocSampleData.Insert();
					using Form formParent=new Form();
					foreach(string name in ArrayWindows) {
						foreach(float scale in new[] { 1f,1.5f }) {
							FB3Gallery.Save(folder,"rptperiod-"+name+"-"+(scale==1f ? "100" : "150"),listSaved,listFailed,
								() => FB3Gallery.DrawDialogAt(MakeWindow(name,formParent),scale));
						}
					}
					//The two windows whose dates are on a tab that is not the first: that tab.
					foreach((string name,string nameTabControl,int indexTab) in new[] { ("FormRpOutstandingIns","tabControlDate",1),("FormRpUnearnedIncome","tabControlMain",3) }) {
						foreach(float scale in new[] { 1f,1.5f }) {
							FB3Gallery.Save(folder,"rptperiod-"+name+"Tab-"+(scale==1f ? "100" : "150"),listSaved,listFailed,
								() => FB3Gallery.DrawDialogAt(MakeWindow(name,formParent),scale,form => {
									object tabControl=form.GetType().GetField(nameTabControl,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(form);
									tabControl.GetType().GetProperty("SelectedIndex").SetValue(tabControl,indexTab);
									DocScreenshots.Settle();
								}));
						}
					}
				},TimeSpan.FromMinutes(30));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				try {
					DocScreenshotDb.Drop(dbName);
				}
				catch(Exception ex) {
					listFailed.Add("The scratch database "+dbName+" was not dropped ("+ex.GetType().Name+"): drop docs_screens_* by hand.");
				}
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			File.WriteAllLines(Path.Combine(folder,"rptperiod-gallery-failed.txt"),listFailed);
			Assert.IsTrue(listSaved.Count>0,"No picture made: "+string.Join("; ",listFailed));
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
		}

		///<summary>The window by its class name, made with its constructor's defaults (a Control parameter gets formParent).</summary>
		internal static OpenPmsDental.FormODBase MakeWindow(string name,Control formParent) {
			Type type=typeof(FormReportsMore).Assembly.GetTypes().Single(x => x.Name==name);
			ConstructorInfo constructorInfo=type.GetConstructors().OrderBy(x => x.GetParameters().Length).First();
			object?[] arrayArgs=constructorInfo.GetParameters()
				.Select(x => typeof(Control).IsAssignableFrom(x.ParameterType) ? formParent : (x.HasDefaultValue ? x.DefaultValue : null)).ToArray();
			return (OpenPmsDental.FormODBase)constructorInfo.Invoke(arrayArgs);
		}
	}
}
