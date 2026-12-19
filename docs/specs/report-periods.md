# Any period on every report (RPT-PERIOD)

Status (2026-12-18): approved after its mocks ([rpt-period-mocks](rpt-period-mocks/README.md); owner: "Build it"), built
([port note RPT-PERIOD](../port-notes/RPT-PERIOD.md)); its gallery G-RPT-PERIOD approved by the owner on 2026-12-18. Staff request (owner, 2026-12-18, quoted exactly): "In OPen PMS, in the reports, I want
to be able to do daily or very customized reports. RIght now can only do weekly, monthy, not very felxibnle with reports."

Owner's answers (cards, 2026-12-18): where the limit was met: "Didn't know these existed" (the daily reports and Production and Income's
any-dates option); what "customized" means: "Any dates on every report" (every report takes Today, Yesterday, this or last week, month,
quarter or year, or any From-To range, all the same way). Filters, a report builder and scheduled reports were not asked for. Asked to build
or see mocks first: "Mocks first"; the first day of the week: "Windows' setting (Recommended)".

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

Every window in the table above gets the same period row, and keeps its own From and To (boxes, calendars or the date range picker), so
nothing else in the window moves:

```
[<] [This week      v] [>]
```

- **Where:** in place of the month buttons (**[<] [This] [>]**); in the two-calendar windows, above the two calendars; under the From and
  To boxes, Windows' date pickers or the date range picker (whose week buttons **W** give way to the row). Where there is no room, the
  window grows by the row. As built: Provider Payroll's and Net Production Detail's arrows step by pay period, not month, so they stay and
  the row goes under their From and To.

- **Period:** Today, Yesterday, This week, Last week, This month, Last month, This quarter, Last quarter, This year, Last year, Custom.
  Choosing one fills From and To.
- **From and To** stay the window's own: typed, or picked on its calendars. Changing either makes the period the one it is, or **Custom**.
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
Every report opens with this period
[<] [Today      v] [>]    From [12/18/2026]  To [12/18/2026]
```

The same row as part 1 with typed From and To, in a box under the menu, starting at **Today**. A report opened from the window (any group: Daily, Monthly, Lists with dates, Public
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
- `ControlReportPeriod` (OpenPmsDental/UI, made in code on the UI-12 grid): the row **[<] [Period] [>]**; `Bind(read, write)` takes the
  window's own From and To, `SyncFromDates` (the window calls it when the user changes a date), `SetPeriod`, `SetRange`, `Period`,
  `EventRangeChanged`; today from a `TimeProvider`.
- Each listed report window gets the row in place of its month or week buttons (or above its calendars) and binds its From and To; the
  code that ran the report is unchanged. In Open Dental's date range picker, the row replaces the **W** buttons there.
- `FormReportsMore`: the box with the row and typed From and To (as built: the window is an `IReportPeriodSource`; a report reads its
  range when it is first shown, and a report that opens after the window closes is handed it by `ReportPeriodRows.HandOver`).
- Tests: `ReportPeriods`' cases; a wiring test that every listed window binds the row both ways, inside its box and covering nothing. Grid and layout snapshots of the changed windows are updated with this design's approval.
  A gallery at 100% and 150%, before and after: the Reports window and every changed report window.
- How-to: [docs/how-to/](../how-to/README.md) gets "Run a report for any period" (a day, a week, a custom range), with screenshots.
