// RPT-PERIOD (docs/specs/report-periods.md): every report window with a date range has the period row, bound to its own From and To both ways,
// placed inside its box without covering another control; Reports > Standard hands its period to the reports it opens. The source checks need
// no database; the window checks build each window on DocScreenshots' fictional practice in a scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class RptPeriodWiringTests {
		///<summary>A fixed day, so the periods are known.</summary>
		private sealed class TimeProviderFixed:TimeProvider {
			public override DateTimeOffset GetUtcNow() {
				return new DateTimeOffset(2026,3,18,15,0,0,TimeSpan.Zero);
			}

			public override TimeZoneInfo LocalTimeZone=>TimeZoneInfo.Utc;
		}

		[TestMethod]
		public void Source_EveryReportWindow_AddsTheRowBeforeItsLayoutManager() {
			string root=RepoRoot();
			List<string> listProblems=new List<string>();
			foreach(string name in RptPeriodGallery.ArrayWindows.Where(x => x!="FormReportsMore")) {
				string path=Path.Combine(root,"OpenPmsDental",name=="FormSupplyUsageReport" ? "Forms" : "Forms Reports",name+".cs");
				string text=File.ReadAllText(path);
				Match match=Regex.Match(text,@"InitializeComponent\(\);\s*\r?\n\s*ReportPeriodRows\.(AddAboveCalendars|AddBelowDates|AddBelowRangePicker|ReplaceMonthButtons)\(.*\r?\n\s*InitializeLayoutManager\(\);");
				if(!match.Success) {
					listProblems.Add(name+": no ReportPeriodRows call between InitializeComponent and InitializeLayoutManager");
				}
				if(Regex.Matches(text,@"ReportPeriodRows\.").Count!=1) {
					listProblems.Add(name+": not exactly one ReportPeriodRows call");
				}
			}
			Assert.AreEqual(0,listProblems.Count,string.Join(Environment.NewLine,listProblems));
		}

		[TestMethod]
		public void Source_ReportsStandard_HandsItsPeriodToTheReportsItOpens() {
			string root=RepoRoot();
			string textMore=File.ReadAllText(Path.Combine(root,"OpenPmsDental","Forms","FormReportsMore.cs"));
			StringAssert.Contains(textMore,"public partial class FormReportsMore:FormODBase,IReportPeriodSource {");
			StringAssert.Matches(textMore,new Regex(@"InitializeComponent\(\);\s*\r?\n\s*BuildFind\(\);\s*\r?\n\s*BuildPeriodBox\(\);.*\r?\n\s*InitializeLayoutManager\(\);"));
			string bodyShow=FontPinTests.GetMethodBody(textMore,"ShowNonModalReport");
			StringAssert.Contains(bodyShow,"ReportPeriodRows.HandOver(form,dateFrom,dateTo);","a report opened after the window closes is handed the period");
			string textMain=File.ReadAllText(Path.Combine(root,"OpenPmsDental","Main Modules","FormOpenDental.cs"));
			StringAssert.Contains(textMain,"NonModalReportSelectionHelper(formReportsMore.ReportNonModalSelection_,formReportsMore);");
			string bodyHelper=FontPinTests.GetMethodBody(textMain,"NonModalReportSelectionHelper");
			foreach(string nameForm in new[] { "formRpOutstandingIns","formRpClaimNotSent","formRpProcNote","formRpProcNotBilledIns","formRpProcOverpaid",
				"_formRpDPPOvercharged","formRpPatPortionUncollected" })
			{
				StringAssert.Contains(bodyHelper,"HandOverPeriod("+nameForm+");",nameForm+" opens with the period of Reports > Standard");
			}
		}

		[TestMethod]
		public void Windows_EveryReportWindow_RowFollowsItsDatesBothWays_AndCoversNothing() {
			string? skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			List<string> listProblems=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					DocScreenshotDb.Create(dbName);
					DocSampleData.Insert();
					using Form formParent=new Form();
					foreach(string name in RptPeriodGallery.ArrayWindows) {
						try {
							using FormODBase formODBase=RptPeriodGallery.MakeWindow(name,formParent);
							CheckWindow(name,formODBase,listProblems);
						}
						catch(Exception ex) {
							listProblems.Add(name+": "+ex.GetType().Name+" "+ex.Message);
						}
					}
				},TimeSpan.FromMinutes(10));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				try {
					DocScreenshotDb.Drop(dbName);
				}
				catch(Exception ex) {
					listProblems.Add("The scratch database "+dbName+" was not dropped ("+ex.GetType().Name+"): drop docs_screens_* by hand.");
				}
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual(0,listProblems.Count,string.Join(Environment.NewLine,listProblems));
		}

		private static void CheckWindow(string name,FormODBase formODBase,List<string> listProblems) {
			List<ControlReportPeriod> listRows=All(formODBase).OfType<ControlReportPeriod>().ToList();
			if(listRows.Count!=1) {
				listProblems.Add(name+": "+listRows.Count+" period rows");
				return;
			}
			ControlReportPeriod controlReportPeriod=listRows[0];
			controlReportPeriod.TimeProvider=new TimeProviderFixed();
			DayOfWeek dayOfWeekFirst=ControlReportPeriod.GetFirstDayOfWeek();
			DateTime dateToday=new DateTime(2026,3,18);
			foreach(EnumReportPeriod period in new[] { EnumReportPeriod.LastMonth,EnumReportPeriod.Yesterday,EnumReportPeriod.ThisWeek }) {
				controlReportPeriod.SetPeriod(period);
				controlReportPeriod.SyncFromDates();//reads the window's own From and To back
				if(controlReportPeriod.Period!=period) {
					listProblems.Add(name+": "+period+" set, the window's dates read back as "+controlReportPeriod.Period);
				}
			}
			if(formODBase is IReportPeriodSource reportPeriodSource) {
				controlReportPeriod.SetPeriod(EnumReportPeriod.LastMonth);
				(DateTime dateFrom,DateTime dateTo)=ReportPeriods.GetRange(EnumReportPeriod.LastMonth,dateToday,dayOfWeekFirst);
				if(!reportPeriodSource.TryGetReportRange(out DateTime dateFromSource,out DateTime dateToSource) || dateFromSource!=dateFrom || dateToSource!=dateTo) {
					listProblems.Add(name+": the period it hands over is not its From and To");
				}
			}
			Control parent=controlReportPeriod.Parent!;
			Rectangle rectangle=controlReportPeriod.Bounds;
			if(rectangle.Left<0 || rectangle.Top<0 || rectangle.Right>parent.ClientSize.Width || rectangle.Bottom>parent.ClientSize.Height) {
				listProblems.Add(name+": the row "+rectangle+" passes its box "+parent.Name+" ("+parent.ClientSize+")");
			}
			foreach(Control control in parent.Controls) {
				//The month buttons the row replaces are hidden (Visible reads false for every control of a window never shown, so by name).
				bool isReplaced=control.Name=="butLeft" || control.Name=="butThis" || control.Name=="butRight";
				if(control!=controlReportPeriod && !isReplaced && control.Bounds.IntersectsWith(rectangle)) {
					listProblems.Add(name+": the row covers "+control.Name);
				}
			}
		}

		private static IEnumerable<Control> All(Control control) {
			foreach(Control child in control.Controls) {
				yield return child;
				foreach(Control grandchild in All(child)) {
					yield return grandchild;
				}
			}
		}

		private static string RepoRoot() {
			string? dir=AppContext.BaseDirectory;
			while(dir!=null && !File.Exists(Path.Combine(dir,"OpenDental.sln"))) {
				dir=Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar));
			}
			Assert.IsNotNull(dir,"the repository root above "+AppContext.BaseDirectory);
			return dir!;
		}
	}
}
