// RPT-PERIOD (docs/specs/report-periods.md, part 2) in the real program on the synthetic dump: Reports > Standard with Last month picked in its
// period box, then a report opened from it, as a click in its lists opens it: Payments (a modal report, open while the Reports window is) and
// Claims Not Sent (non-modal: the Reports window closes first, and the main window opens the report and hands it the period). Each report must
// show Last month in its own From and To and in its period row. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace WindowChecksTests.InProc {
	public static partial class InProcChecks {
		#region RPT-PERIOD helpers
		///<summary>Opens Reports > Standard and picks Last month in its period box as a person does (the box's choice, then its handler). Returns the
		///window, or zero when it did not open.</summary>
		private static IntPtr OpenReportsWithLastMonth(Ui ui,CheckResult checkResult,out DateTime dateFrom,out DateTime dateTo) {
			(DateTime From,DateTime To) range=ReportPeriods.GetRange(EnumReportPeriod.LastMonth,DateTime.Today,ControlReportPeriod.GetFirstDayOfWeek());
			dateFrom=range.From;
			dateTo=range.To;
			Ui.Opened openedReports=OpenMenu(ui,"Reports","Standard");
			if(!InspectWindow(ui,checkResult,openedReports,"FormReportsMore",null,close:false)) {
				return IntPtr.Zero;
			}
			IntPtr hwndReports=openedReports.Hwnd;
			string periodOpening=ui.Invoke(() => ((ControlReportPeriod)FindControl(ui,hwndReports,"controlReportPeriod",true)).Period.ToString());
			checkResult.Expect(periodOpening==EnumReportPeriod.Today.ToString(),"Reports > Standard opens with Today",periodOpening);
			ui.Invoke(() => {
				ControlReportPeriod controlReportPeriod=(ControlReportPeriod)FindControl(ui,hwndReports,"controlReportPeriod",true);
				OpenPmsDental.UI.ComboBox comboPeriod=(OpenPmsDental.UI.ComboBox)Ui.GetField(controlReportPeriod,"comboPeriod");
				comboPeriod.SelectedIndex=(int)EnumReportPeriod.LastMonth;
				Ui.Call(controlReportPeriod,"comboPeriod_SelectionChangeCommitted",comboPeriod,EventArgs.Empty);
			});
			string textFrom=ui.Invoke(() => FindControl(ui,hwndReports,"textPeriodFrom",true).Text);
			string textTo=ui.Invoke(() => FindControl(ui,hwndReports,"textPeriodTo",true).Text);
			checkResult.Expect(textFrom==dateFrom.ToShortDateString() && textTo==dateTo.ToShortDateString(),
				"Last month picked: From "+textFrom+", To "+textTo,"expected "+dateFrom.ToShortDateString()+" to "+dateTo.ToShortDateString());
			checkResult.AddShot(ui.Shot(hwndReports,"RPTA-1-reports-last-month.png"),"Reports > Standard with Last month picked");
			return hwndReports;
		}

		///<summary>Opens the report of the list (its field in FormReportsMore) with the internal name, as a click on its row does.</summary>
		private static Ui.Opened OpenReportFromList(Ui ui,IntPtr hwndReports,string fieldList,string internalName) {
			return ui.Open("Reports > Standard: "+internalName,() => {
				Form formReportsMore=(Form)Control.FromHandle(hwndReports);
				System.Collections.IList listReports=(System.Collections.IList)Ui.GetField(formReportsMore,fieldList);
				object displayReport=listReports.Cast<object>().First(x => (string)x.GetType().GetField("InternalName").GetValue(x)==internalName);
				Ui.Call(formReportsMore,"OpenReportLocalHelper",displayReport,Ui.GetField(formReportsMore,"_listGroupPermissions"),true);
			});
		}

		///<summary>The report's period row and its own From and To, read as they show.</summary>
		private static void ExpectReportShowsRange(Ui ui,CheckResult checkResult,IntPtr hwnd,string what,DateTime dateFrom,DateTime dateTo,
			Func<Form,(DateTime From,DateTime To)> funcRead)
		{
			(string Period,DateTime From,DateTime To) seen=ui.Invoke(() => {
				Form form=(Form)Control.FromHandle(hwnd);
				ControlReportPeriod controlReportPeriod=ReportPeriodRows.FindRow(form);
				(DateTime From,DateTime To) range=funcRead(form);
				return (controlReportPeriod?.Period.ToString()??"no row",range.From,range.To);
			});
			checkResult.Expect(seen.From==dateFrom && seen.To==dateTo && seen.Period==EnumReportPeriod.LastMonth.ToString(),
				what+" opens with Last month: its From "+seen.From.ToShortDateString()+", To "+seen.To.ToShortDateString()+", its period row "+seen.Period,
				"expected "+dateFrom.ToShortDateString()+" to "+dateTo.ToShortDateString()+" and LastMonth");
		}
		#endregion RPT-PERIOD helpers

		///<summary>Payments, a modal report: opened while the Reports window is open, it reads that window's period when it is shown.</summary>
		public static void CheckRPTA(Ui ui,CheckResult checkResult) {
			IntPtr hwndReports=OpenReportsWithLastMonth(ui,checkResult,out DateTime dateFrom,out DateTime dateTo);
			if(hwndReports==IntPtr.Zero) {
				return;
			}
			Ui.Opened openedPayments=OpenReportFromList(ui,hwndReports,"_listDisplayReportsDaily","ODPayments");
			if(InspectWindow(ui,checkResult,openedPayments,"FormRpPaySheet",null,close:false)) {
				System.Threading.Thread.Sleep(500);//its Shown
				ExpectReportShowsRange(ui,checkResult,openedPayments.Hwnd,"Payments",dateFrom,dateTo,form => (
					((MonthCalendarOD)Ui.GetField(form,"date1")).GetDateSelected().Date,((MonthCalendarOD)Ui.GetField(form,"date2")).GetDateSelected().Date));
				checkResult.AddShot(ui.Shot(openedPayments.Hwnd,"RPTA-2-payments.png"),"Payments opened from Reports > Standard");
				checkResult.Expect(ui.Close(openedPayments.Hwnd),"Payments closes");
				openedPayments.Posted?.Wait();
			}
			checkResult.Expect(ui.Close(hwndReports),"Standard reports closes");
		}

		///<summary>Claims Not Sent, a non-modal report: the Reports window closes, then the main window opens it and hands it the period.</summary>
		public static void CheckRPTB(Ui ui,CheckResult checkResult) {
			IntPtr hwndReports=OpenReportsWithLastMonth(ui,checkResult,out DateTime dateFrom,out DateTime dateTo);
			if(hwndReports==IntPtr.Zero) {
				return;
			}
			Ui.Opened openedClaims=OpenReportFromList(ui,hwndReports,"_listDisplayReportsMonthly",DisplayReports.ReportNames.ClaimsNotSent);
			if(!InspectWindow(ui,checkResult,openedClaims,"FormRpClaimNotSent",null,close:false)) {
				return;
			}
			checkResult.Expect(ui.WaitGone(hwndReports),"Reports > Standard closed before the report opened");
			System.Threading.Thread.Sleep(500);//its Shown
			ExpectReportShowsRange(ui,checkResult,openedClaims.Hwnd,"Claims Not Sent",dateFrom,dateTo,form => {
				ODDateRangePicker odDateRangePicker=(ODDateRangePicker)Ui.GetField(form,"odDateRangePicker");
				return (odDateRangePicker.GetDateTimeFrom().Date,odDateRangePicker.GetDateTimeTo().Date);
			});
			checkResult.AddShot(ui.Shot(openedClaims.Hwnd,"RPTB-1-claims-not-sent.png"),"Claims Not Sent opened from Reports > Standard");
			checkResult.Expect(ui.Close(openedClaims.Hwnd),"Claims Not Sent closes");
		}
	}
}
