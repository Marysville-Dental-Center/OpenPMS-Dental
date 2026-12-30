# Run a report for any period

Run any report with a date range for a day, a week, a month, a quarter, a year or any dates you type. Every such report has the same
period row: **[&larr;] [period] [&rarr;]**.

![Reports > Standard with its period box](../screenshots/howto-report-period-reports.png)

> **Planned:** with the next large release, User Query ends, with its saved queries and with report files of a practice's own. The built-in reports stay. Look which of your queries staff still use, and which report has the same figures;
> Patients - Raw and Referrals - Raw let you choose the fields and the conditions.

## Run reports for one period

1. Open **Reports > Standard**. The box at the top, **Every report opens with this period**, starts at **Today**.
2. Pick the period: Today, Yesterday, This week, Last week, This month, Last month, This quarter, Last quarter, This year or Last year.
   Or type **From** and **To**: the box then says **Custom**.
3. Open the reports you need. Each one opens with this period instead of its own default. The rows of Production and Income (Today,
   Yesterday, This Month, ...) still run at once for their own dates.

## Change the period in a report

![The Payments report with the period row above its calendars](../screenshots/howto-report-period-payments.png)

- Pick a period in the report's own period row; its From and To (boxes or calendars) follow.
- **&larr;** and **&rarr;** step back or forward by the same length: a day, a week, a month, a quarter or a year. A custom range steps by
  its number of days (a two-week range by two weeks).
- Change From or To yourself and the row names the period the dates make, or says **Custom**.

A week starts on the day Windows' regional settings give (Sunday in the United States); quarters and years are calendar ones. Reports with
one date (Aging, Balance Sheet, Receivables Breakdown, Birthdays, Routing Slips) keep their date box. In Provider Payroll and Net
Production Detail, the arrows at the top still step by pay period; the period row is under From and To.

Capitation is not in those two reports: neither takes capitation write-offs off the production, and the insurance income of Provider
Payroll has no payments of capitation claims. Production and Income has both.

In Monthly Production Goal, a provider's schedule without an operatory counts in every clinic where the provider is the default of an
operatory. The total of the practice counts each hour once, so it can be lower than the sum of the clinics.

Reference: [the design](../specs/report-periods.md).
