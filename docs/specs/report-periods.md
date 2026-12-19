# Any period on every report (RPT-PERIOD)

Status (2026-12-18): design, for the owner's review. Staff request (owner, 2026-12-18, quoted exactly): "In OPen PMS, in the reports, I want
to be able to do daily or very customized reports. RIght now can only do weekly, monthy, not very felxibnle with reports."

Owner's answers (cards, 2026-12-18): where the limit was met: "Didn't know these existed" (the daily reports and Production and Income's
any-dates option); what "customized" means: "Any dates on every report" (every report takes Today, Yesterday, this or last week, month,
quarter or year, or any From-To range, all the same way). Filters, a report builder and scheduled reports were not asked for.

## Today

**Reports > Standard** (`FormReportsMore`) lists Open Dental's reports in groups: Production and Income (Today, Yesterday, This Month, Last
Month, This Year, More Options), Daily, Monthly, Lists, Public Health. Daily reports exist, but nothing says that any report can run for one
day, and each report window picks its dates its own way:

| How the dates are picked | Report windows |
|---|---|
| Two month calendars side by side, From and To | Adjustments, Payments, Procedures (the day sheets: `FormRpAdjSheet`, `FormRpPaySheet`, `FormRpProcSheet`), Writeoffs, PPO Writeoffs, Unearned Income, Presented Treatment Production, Treatment Plan Presentation Statistics, General Ledger, Profit and Loss, Raw Population Data, Raw Screening Data; with From-To boxes too: Active Patients, Broken Appointments, Insurance Overpaid |
| From and To boxes | Arizona Primary Care Eligibility and Encounter, Payment Plans, Appointments, Capitation, Finance Charge; the program's Supply Usage |
| From and To boxes with **This** and month arrows (a month at a time) | Production and Income (More Options), New Patients, Monthly Production Goal, Referral Analysis, Net Production Detail, Provider Payroll |
| Open Dental's date range picker (From, To, a week back or forward) | Claims Not Sent, Dynamic Pay Plans Overcharged, Hidden Pay Splits, Pending Supplementals, Outstanding Insurance, Patient Portion Uncollected, Procedures Not Billed, Procedure Notes, Procedures Overpaid, Procedures (completed), UDS+ |

So staff meet a month at a time on one window, a week at a time on another, and two calendars on a third; the month windows are what reads as
"only weekly, monthly".

## After

### 1. One period picker on every report with a date range

Every window in the table above picks its dates with the same control, on its first row:

```
Period [This week      v]  From [12/14/2026]  To [12/20/2026]  [<] [>]
```

- **Period:** Today, Yesterday, This week, Last week, This month, Last month, This quarter, Last quarter, This year, Last year, Custom.
  Choosing one fills From and To.
- **From and To:** typed, or picked from a calendar that drops down from each box. Changing either makes the period **Custom**.
- **[<] [>]** step the range back or forward by its own length: a day for Today, a week for a week, a month for a month, a quarter, a year;
  a custom range by its number of days. The Period box then names the range when it is one (stepping back from Today gives Yesterday) and
  otherwise says Custom.
- A **week** starts on the day Windows' regional settings start it (Sunday in the United States); **quarters** are calendar quarters
  (January to March, ...); **year** is the calendar year. No new setting: the first day of the week is already a setting of Windows.
- Each window opens with the dates it opens with today, shown as their period (most daily reports: Today; Production and Income's More
  Options: This month), unless the Reports window passes one (part 2).
- What each report counts, its other options (providers, clinics, Production and Income's Daily, Monthly and Annual grouping, its write-off
  choices) and its output are unchanged. Reports with one date (Aging as of a date, Balance Sheet as of, Receivables Breakdown up to a
  date, Birthdays, Routing Slips) are not range reports and keep their date box.

### 2. The Reports window says it, and carries the period

**Reports > Standard** gets one row above its lists:

```
Period [Today      v]  From [12/18/2026]  To [12/18/2026]  [<] [>]     Every report opens with this period.
```

The same control as part 1, starting at **Today**. A report opened from the window (any group: Daily, Monthly, Lists with dates, Public
Health) opens with this period instead of its own default; a report without a date range ignores it. Production and Income's rows (Today,
Yesterday, This Month, ...) stay as they are: each still runs at once for its own dates. The window grows by the row; nothing moves inside
its lists. It is Open Dental's window, changed by this design on the owner's request (ui-organization.md: a change to Open Dental's windows
needs the owner's approval; U12: one way to pick dates everywhere).

### 3. What is not changed

No report's numbers, no database table and no setting. The program's own Supply Usage report gets the period like the others; Patients
Sharing an E-mail Address takes no dates.

## How

- `ReportPeriods` (OpenPmsDentalBusiness, pure): `GetRange(period, today, firstDayOfWeek)`, `Step(from, to, period, direction)` and
  `GetPeriod(from, to, today, firstDayOfWeek)` (the named period a range is, else Custom); tested for every period, the turn of a month,
  quarter and year, leap days and both first days of the week.
- `ControlReportPeriod` (OpenPmsDental/UI, made in code on the UI-12 grid): the row above; `DateFrom`, `DateTo`, `Period`, `EventChanged`,
  and `SetPeriod`/`SetRange` for the Reports window to hand on. Its calendars are Open Dental's date pickers (`ODDatePicker`).
- Each listed report window replaces its date controls with it and reads its dates from it; the code that ran the report is unchanged.
  The two-calendar windows become shorter by the calendars' height or keep their size (a window never shrinks): the rest of the window
  moves up only where the grid rules allow.
- `FormReportsMore`: the row; each report it opens gets the period through the window's new `SetReportPeriod(from,to,period)`.
- Tests: `ReportPeriods`' cases; a wiring test that every listed window has the control and no month calendar or `ODDateRangePicker` left;
  each window's run reads the control's dates. Grid and layout snapshots of the changed windows are updated with this design's approval.
  A gallery at 100% and 150%, before and after: the Reports window and every changed report window.
- How-to: [docs/how-to/](../how-to/README.md) gets "Run a report for any period" (a day, a week, a custom range), with screenshots.
