# Port note: RPT-PERIOD, any period on every report

Design: [report-periods.md](../specs/report-periods.md), approved by the owner after its mocks on 2026-12-18 (decision record:
[owner-questions.md](../decisions/owner-questions.md)). Staff request: "In OPen PMS, in the reports, I want to be able to do daily or very
customized reports. RIght now can only do weekly, monthy, not very felxibnle with reports."

## What changed

- **Every report window with a date range has the period row** **[&larr;] [period] [&rarr;]** (Today, Yesterday, This or Last week,
  month, quarter or year, Custom), bound to the window's own From and To both ways. 39 windows: above the two calendars; under the From
  and To boxes, Windows' date pickers or Open Dental's date range picker (whose **W** buttons give way to the row's arrows); in place of the
  month buttons of Production and Income, New Patients, Monthly Production Goal and Referral Analysis.
- **Provider Payroll and Net Production Detail keep their arrows**, which step by pay period; their row is under From and To (a
  difference from the design's first table, which listed them with the month buttons).
- **Reports > Standard** has the box **Every report opens with this period** under its menu, starting at Today, with typed From and
  To. A report opened from it starts with that period: modal reports read it when they are shown; the reports that open after the window
  closes (Outstanding Insurance, Claims Not Sent, Incomplete Procedure Notes, Procedures Not Billed, Procedures Overpaid, Overcharged
  Production, Patient Portion Uncollected, Procedures, Insurance Pending Supplementals) are handed it before they show.
- Where a window had no room for the row, everything under it moves down by the row and the window grows; Finance Charge's Date Range box
  (and the window) widen to hold it. Nothing a report counts or prints changed; no table or setting.

## Code

- `ReportPeriods` (OpenPmsDentalBusiness/Reports): `GetRange`, `GetPeriod`, `Step`, `GetNamedPeriods`, `GetText` (pure).
- `ControlReportPeriod` (OpenPmsDental/UI): the row; `Bind`, `SetPeriod`, `SetRange`, `SyncFromDates`, `Period`, `EventRangeChanged`,
  `TimeProvider`, `GetFirstDayOfWeek` (Windows' setting); on the window's first `Shown` it applies a range handed over
  (`SetRangeOnShown`), else the period of an open `IReportPeriodSource`, else names the window's own dates.
- `ReportPeriodRows` (OpenPmsDental/UI, stateless): `AddAboveCalendars`, `AddBelowDates`, `AddBelowRangePicker`, `ReplaceMonthButtons`
  (each called by a window between `InitializeComponent` and `InitializeLayoutManager`, so the designer files are unchanged and the
  layout manager scales the row), `HandOver`, `FindRow`, `GetDate`; the free-place test, the move-down and grow, and the widen.
- `FormReportsMore`: `BuildPeriodBox`, `IReportPeriodSource.TryGetReportRange`; `ShowNonModalReport` hands the period over.
  `FormOpenDental.NonModalReportSelectionHelper` takes the Reports window and hands its period to each report before it shows.

## Tests

- `ReportPeriodsTests` (ReportTests): every period, the turns of month, quarter and year, leap days, both first days of the week, steps.
- `RptPeriodWiringTests` (UiRefreshTests): each window's constructor adds the row before its layout manager; Reports > Standard and the
  main window hand the period over; on a scratch database each of the 40 windows has one row, set periods read back from the window's own
  dates, the row is inside its box and covers no control, and Reports > Standard hands over its From and To.
- In the real program (WindowChecksTests, group `RPTPERIOD`, `InProcChecks.RPT.cs`): Reports > Standard opens with Today; Last month
  picked; Payments (modal) and Claims Not Sent (opened after the window closes) each open with Last month in their From, To and period row.
- Grid: `ControlReportPeriod` on the grid's list (UI-12-14); `GridWindows_FollowTheRules`, `GridWindows_NeverShrink` pass.
- Gallery G-RPT-PERIOD (`RptPeriodGallery`, opt-in `OPMS_RPTPERIOD_GALLERY`): the 40 windows, plus the Date Range tab of Outstanding
  Insurance and the Line Item tab of Unearned Income, at 100% and 150%, before (the previous build) and after. The gallery scales the row's
  font as Windows does at 150% (`GridStyleGallery.ScaleFontsAsWindowsDoes`). Approved by the owner on 2026-12-18; the 84 after pictures
  are in approved.tsv. Mocks: `RptPeriodMocks` ([rpt-period-mocks](../specs/rpt-period-mocks/README.md)).
- How-to screenshots: `howto-report-period-reports.png`, `howto-report-period-payments.png`
  ([Run a report for any period](../how-to/run-a-report-for-any-period.md)).
