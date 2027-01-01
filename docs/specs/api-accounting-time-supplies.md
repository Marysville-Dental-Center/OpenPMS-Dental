# Accounting, time clock and supplies onto the OpenPMS API (M-L): inventory and design

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Status: in version 1.0. As of 2026-12-25: the program side is built ([MA-ROUTE-ACCT](../port-notes/MA-ROUTE-ACCT.md), 7.1); the service serves the three areas, and its code was read against the program's, with seven points left to close then. The program's part of the bugs of section 9 is fixed
([BUGS-TIME](../port-notes/BUGS-TIME.md)), and so is what the owner answered to section 10
([ANS-TIME](../port-notes/ANS-TIME.md)); sections 3 to 5 say what the program does since then; line numbers are those of the commit below. Read against the program at `b2bde0ac1`, the specification at `682c7be` (`tools/catalog`,
`dist/openapi.yaml`) and the service at `55c67c6`. Paths: `DI/` is `OpenPmsDentalBusiness/Data Interface/`, `B/` is `OpenPmsDentalBusiness/`, `F/` is `OpenPmsDental/Forms/`, `MM/`
is `OpenPmsDental/Main Modules/`, `Frm/` is `WpfControlsOD/Frms/`. Dates written `<short date>` are the computer's short date. The examples of 3.3 were worked through with a small
copy of the two calculations.

## 1. Summary

1. 24 tables: 23 kept, none dead, 1 (`dashboardar`) only a cache of aging, which the API should fill itself. About 90 reachable writer methods.
2. Three parts that share nothing but the employee and the user: **accounting** (6 tables), **time clock** (5), **supplies** (12). They can be built and switched on apart.
3. The specification has 114 operations for them; the service serves 5 (`suppliers`). 26 are missing. **No operation for clocking in or out may be used today**: the front desk's is
   deprecated.
4. Hard: (a) pay, 3.3: two calculations with exact rules, faults that changed pay (section 9, 1 to 7 and 27, fixed in the program), and a rule a move must not disturb; (b) clocking in at once, and with
   the API away (4.2); (c) one save for a transaction with its entries, always in balance (4.6), which deposits and payments (M-J) must use too.
5. `TimeAdjustEdit` and `SupplyPurchases`, which the specification asks for, are not in the program's security tree
   (`OpenPmsDental/User Controls/UserControlSecurityTree.cs:535-580`): no administrator can give them. They are only the types of log lines. Asking for them would refuse nearly
   everyone (5.1).
6. The API already writes four of the supply tables, when a procedure is completed, reopened or deleted. Section 4.12 says who writes what, so that stock moves once.
7. Order to build: (a) plain rows: employees, pay periods, rules, accounts, suppliers, needed supplies; (b) supplies, whose rules are the program's own and written for a database
   without transactions; (c) the punch, then the two calculations against the golden cases of 11; (d) accounting, with the function M-J calls.

## 2. Tables

| Table | Verdict | Notes |
|---|---|---|
| `account` | kept | cached on each computer (`Accounts`), with **no** refresh signal (bug 21) |
| `accountingautopay` | kept | cached (`InvalidType.AccountingAutoPays`); list saved whole |
| `transaction` | kept | `NeedsReview` is deprecated: always written 0 (`DI/Transactions.cs:55,66`) |
| `journalentry` | kept | the entries of a transaction; also written by reconciling and by renaming an account |
| `transactioninvoice` | kept | the file in the row (base64) or only its path |
| `reconcile` | kept | |
| `dashboardar` | **the API's own cache** | one row for each month of the dashboard's A/R graph, computed from historical aging (`B/Db Multi Table/DashboardQueries.cs:339`). Aging is the API's. The specification leaves the table out as internal, rightly: one operation answers the figures (5.4) and the program stops writing |
| `employee` | kept | cached (`InvalidType.Employees`, which also refreshes the pay periods, `B/Cache/Cache.cs:193,543,1002`). `ClockStatus` belongs to the time clock |
| `clockevent` | kept | a row is a span; four `...Auto` columns belong to the calculation |
| `timeadjust` | kept | three kinds in one table: adjustments by hand, automatic weekly overtime (`IsAuto`), and **the pay period's note** (3.4) |
| `payperiod` | kept | cached with the employees |
| `timecardrule` | kept | cached (`InvalidType.TimeCardRules`) |
| `supplier` | kept, **served** | generic layer (`crates/api/src/routes/core/plain.rs`), without the sign-in the window edits (5.1) |
| `supply` | kept | `LevelOnHand` is derived from the ledger; the API writes it already |
| `supplyneeded`, `supplyorder`, `supplyorderitem` | kept | |
| `supplyledger`, `supplylot`, `supplyprocpending` | kept | the program's own tables; the API writes them already for procedures |
| `supplyproccode`, `supplysetting`, `supplycount`, `supplycountline` | kept | the program's own tables |

`equipment` and `dispsupply` are with the setup lists ([part 1](api-setup-lists-1.md)); `equipment` is served. Routine maintenance is the API's already. `certemployee` is M-A's.
`deposit`, `payment` are M-J's.

**What the rough count missed:** `supplyledger.PatNum` and `supplyprocpending.PatNum` move with a patient merge (`DI/Patients.cs:154-155`; the API does it, `patient_merge.rs:152`);
`journalentry` is written through its class by `DI/Accounts.cs:138,160` and `DI/Payments.cs:883-962`, and `transaction` by `DI/Payments.cs:868,932`, `F/FormDepositEdit.cs:892,932`,
`F/FormPayment.cs:4482`.

**Dead writers of kept tables (no caller: remove):** `Accounts.Update(account)` (`DI/Accounts.cs:92`), `Employees.Update(employee)` (`DI/Employees.cs:14`), `TimeCardRules.Insert`
(`DI/TimeCardRules.cs:111`, tests only), `CalculateDailyOvertime_Old` (326) with `AdjustBreaksHelper` (850), `AdjustAutoClockEventEntriesHelper` (801), the three
`prevWeek...Helper` of `DI/ClockEvents.cs:750-820` (reads). `InventoryTracking.OnDispensed` (`B/Db Multi Table/InventoryTracking.cs:759`) has only the dead `DispSupplies.Insert` as
caller: ledger type 6 is never written.

## 3. Writers

### 3.1 Accounting: who may, what is logged

The Accounting window needs `Accounting` (`MM/ControlManage.cs:62`). Inside it (owner, 2026-12-23): transactions need `AccountingCreate` or `AccountingEdit`, both dated (3.1.1); the lock
date `SecurityAdmin`; and **`AccountingEdit`, without a date** (neither its date limit nor the lock date is looked at: a locked month is still reconciled), is needed to add, change,
lock, unlock and delete a reconcile, to add, change and delete an account, and for the Setup menu (the accounting setup, QuickBooks, QuickBooks Online). It is asked before the window
lets the user type and again at every save (`AccountingAccess.IsEditAllowed`): "Not authorized.\r\nA user with the SecurityAdmin permission must grant you access for:\r\n<permission>".
**Locking a reconcile and taking the lock off** leave a line when Save stores it (owner, 2026-12-24): `AccountingEdit`, `Reconcile #<number> of <short date>, account <description>: locked.` or `...: unlocked.`
A reconcile still opens without it, to read, print and export. Reading the chart of accounts, journals and reports needs `Accounting` alone. No log line, no signal unless named.

| Table | Writer | Called by | Rule |
|---|---|---|---|
| `account` | `Insert`, `Update(new,old)` (101) | `Frm/FrmAccountEdit.xaml.cs:106,109` | "Description is required." A renamed account that has entries asks: "This will update the Splits column for all Transactions attached to this account that have a date after the Accounting Lock Date. Are you sure you want to continue?" Then 3.1.2. New: type Asset, colour white. The retained earnings account: type and inactive are fixed, no Delete, and no window makes another |
| | `Delete` (179) | same, 70 | in order: `journalentry.AccountNum`: "Not allowed to delete an account with existing journal entries."; in preference `AccountingDepositAccounts` (numbers with commas), `AccountingIncomeAccount`, `AccountingCashIncomeAccount`, or in an `accountingautopay.PickList`: "Account is in use in the setup section." No question before it |
| | `Insert` | maintenance `JournalEntryInvalidAccountNum` | 3.10 |
| `accountingautopay` | `SaveList` (124) | `F/FormAccountingSetup.cs:150` | 4.8 |
| `transaction` | `Insert` (53) | `F/FormJournal.cs:222`, **before** the window opens; `DI/Payments.cs:868`; `F/FormDepositEdit.cs:932` | sets `UserNum`, `SecUserNumEdit`; `DateTimeEntry` is the server's |
| | `Update` (64) | `F/FormTransactionEdit.cs:833` | whole row but `UserNum` |
| | `UpdateInvoiceNum` (75) | `F/FormTransactionEdit.cs:442,483` | at once, before Save |
| | `Delete` (86) | `F/FormTransactionEdit.cs:649`, `F/FormJournal.cs:228` (new, cancelled), `F/FormDepositEdit.cs:892`, `F/FormPayment.cs:4482`, `DI/Payments.cs:932` | refused when attached to a locked reconcile: "Not allowed to delete transactions because it is attached to a reconcile that is locked." Then deletes, in order: `journalentry` rows, the `transactioninvoice`, the `transaction` |
| `journalentry` | `UpdateList` (234) | `F/FormTransactionEdit.cs:831` | the list saved whole; "Error. Credit and debit must both be positive." when one is negative |
| | `Insert` (191), `Update` (205) | the above; deposits and payments; an account's new name | set `SecUserNumEntry` (new) and `SecUserNumEdit` |
| | `SaveList` (308) | `F/FormReconcileEdit.cs:168` | only `ReconcileNum`; bug 19 |
| `transactioninvoice` | `Insert`, `Delete` | `F/FormTransactionEdit.cs:440,470,480` | at once. "Detach invoice file?"; "File does not exist or cannot be read."; more than 16,777,215 characters of base64: "Invoice cannot be greater than about 12MB."; preference `AccountingInvoiceAttachmentsSaveInDatabase` says row or path |
| `reconcile` | `Insert` (32) | `F/FormReconciles.cs:69`, **before** the window opens, dated today | |
| | `Update` (41), `Delete` (50) | `F/FormReconcileEdit.cs:202,186,219` | 4.9 |
| preference `AccountingLockDate` | `Prefs.UpdateString` | `Frm/FrmAccountingLock.xaml.cs:43` | `SecurityAdmin`: "Accounting Lock Changed", also when it did not change. Signal Prefs |

#### 3.1.1 The lock date and the permissions of a transaction

`Security.IsAuthorized` (`B/Db Multi Table/Security.cs:214-223`), for `AccountingCreate` and `AccountingEdit` only: no permission:
"Not authorized.\r\nA user with the SecurityAdmin permission must grant you access for:\r\n<permission>"; `DateDisplayed` on or before `AccountingLockDate`:
"Locked by Administrator."; then the group's own date limit: "Not authorized for\r\n<permission>\r\nDate limitation". The date is **the date shown, not the date entered**. The
global lock date (`SecurityLockDate`) does not apply to them (`IsGlobalDateLock`, 295).

- A new transaction: `AccountingCreate` for today when the window opens, and for the date typed when it is saved (`F/FormTransactionEdit.cs:38,769`).
- An existing one: `AccountingEdit` for the old date (else Save and Delete are off), and for the new date at Save (47, 775). So nothing goes into, out of, or changes within the
  locked time.
- **The transactions the program makes itself, for deposits and payments** (8.1): no accounting permission is asked, but the lock date holds (owner, 2026-12-23): one that would be
  made, changed or deleted on or before `AccountingLockDate` is refused with "Locked by Administrator." before anything of the deposit or payment is written
  (`Transactions.ValidateAccountingLock`, `Payments.ValidateAccountingLock`; `Transactions.Delete` refuses it too).
- The invoice of a transaction is stored when it is attached or detached: both are asked `AccountingEdit` for the transaction's date.
- Reconciling, and a transaction's `ReconcileNum`, do not look at the lock date.

#### 3.1.2 The Splits text

A display text on each entry, written by the save (`F/FormTransactionEdit.cs:804-827`): the other entries' account names, CRLF between; with three or more entries each name is
followed by two blanks and the amount (`"n"`: `1,250.00`), the credit when it is above 0, else the debit. Example, a deposit of 195.00 split over two accounts, on the bank's entry:
`Patient Fee Income  85.00` CRLF `Supplies  110.00`. Renaming an account rewrites it on every transaction with an entry of that account dated **after** the lock date, for the other
accounts' entries (`DI/Accounts.cs:110-162`), in a slightly different form (bug 20).

### 3.2 Employees

| Writer | Called by | Rule |
|---|---|---|
| `Insert` (171), `UpdateChanged` (26) | `F/FormEmployeeEdit.cs:89,99`, from Setup, Employees (`Setup`) and the Setup Wizard | "Must include either first name or last name". Names trimmed; an extension that is not a number becomes 0. Only changed columns. Nobody is stopped from reporting to themselves |
| `Delete` (183) | `F/FormEmployeeEdit.cs:58` (no question); `F/FormEmployeeSelect.cs:171` for **every employee shown**: "Delete All", "Delete all unused employees", asks "Schedules may be lost.  Continue?", skips those refused without a word | `clockevent`: "Not allowed to delete employee because of attached clock events."; `timeadjust`: "Not allowed to delete employee because of attached time adjustments."; `userod`: "Not allowed to delete employee because of attached user." Then, in order: `appointment.Assistant` 0; `scheduleop` and `schedule` of the employee; the employee; their `timecardrule` rows |
| `UpdateClockStatus` (41) | after Edit Clock Event's Save and Delete | recomputes `ClockStatus` from the events (3.5) |
| `UpdateChanged` with a signal | clocking, `MM/ControlManage.cs:182,225`, `Frm/FrmChildCareMap.xaml.cs:506,559,728` | writes `ClockStatus` alone |

Log: "Employees" (`Setup`) when Setup's window closes, whether or not anything changed. Signal `Employees` when it closes after an add or an edit (not after Delete All, bug 12).

### 3.3 The time clock's rules, from which pay is computed

**Times.** `TimeEntered1/2` is when the button was pressed, `TimeDisplayed1/2` the time used everywhere. Both are the **database server's** time, or this computer's with preference
`LocalTimeOverridesServerTime` (`DI/ClockEvents.cs:215-218,310-316,376-382`). Whole seconds; a TIME column holds whole seconds too, and the rest is cut off
(`DataConnectionBase/SOut.cs:84`).

**T1. There is no rounding.** No setting rounds a punch or a total. 8:02:10 to 17:00:05 is 8:57:55. Only the display rounds: `h:mm` cuts the seconds, `h:mm:ss` with
`TimeCardShowSeconds`, or hours with two decimals with `TimeCardsUseDecimalInsteadOfColon` (8.97); zero shows blank (`DI/ClockEvents.cs:464`). The exports to payroll carry two
decimals for each figure (3.3.4), so 7:50 is 7.83.

**T2. Rows.** Clock in adds a row, status that of the last row (`Home` for a new employee). Clock out for Home or Lunch closes it with that status. A **Break is a row of its own**
(`ClockStatus` 2: out first, in second), inside the work row, which stays open. With preference `ClockEventAllowBreak` off, Break is not offered and Lunch is shown as "Break" but
works as Lunch: the time off is not paid.

**T3. Paid and unpaid time off.** Lunch and Home end the span, so the time off is unpaid whatever its length. A Break is **paid**. With preference
`TimeCardsMakesAdjustmentsForOverBreaks` ("Calc Daily button makes adjustments if breaks over 30 minutes.") each day's breaks beyond 30 minutes are unpaid, once Calc Daily is run
(T6). No rule of an employee changes this.

**T4. Which rule applies** (`GetTimeCardRule`, `DI/TimeCardRules.cs:290`): all rules of the employee and of "All Employees" (`EmployeeNum` 0) together: the **latest**
`BeforeTimeOfDay`, the **earliest** `AfterTimeOfDay`, the **smallest** `OverHoursPerDay`; exempt from overtime if any says so; weekend Rate 3 if any says so; the **earliest**
`MinClockInTime`. A time of day rule and an hours a day rule together are refused: "Time card errors found for \"All
Employees\":\r\n  Both a time of day rule and an over hours per day rule found. Only one or the other is allowed.\r\n", or "... found for <name>:" (`ValidateOvertimeRules`, 218).

#### 3.3.1 Calc Daily (`CalculateDailyOvertime`, `DI/TimeCardRules.cs:489-760`), for one employee and a range of dates

T5. **Checks first; any error stops the employee and writes nothing.** While the employee is still clocked in or on a break and the range ends after today, the range ends
**yesterday** (504-509). Then one message, `<first> <middle> <last> has the following errors:\r\n`, followed by the rules' errors (T4), the spans' and the breaks':

| Error | Line (each ends with `\r\n`) |
|---|---|
| heading of the spans' errors | `Clock event errors :` |
| a span not closed; one that ends on another date | `  <short date> : the employee did not clock out.`; `  <short date> : entry spans multiple days.` |
| heading of the breaks' errors | `Break event errors :` |
| a break without its return; one that ends on another date | `  <short date> : the employee did not clock in from break.`; `  <short date> : break spans multiple days.` |
| a break that does not start after a span starts and end before that span ends | `  <date and time> : break found during non-working hours.` |

From the time card the button first runs `ValidateOvertimeRules` ("Please fix the following timecard rule errors first:\r\n" and T4's) and then `ValidatePayPeriod` (163), whose
message is `Time card errors for employee : <name>\r\n` and lines `  <short date> : ` with `Employee not clocked out.`, `Clock entry spans multiple days.`,
`Employee not clocked in from break.`, `One break spans multiple days.` or `Break found during non-working day.`

T6. **Long breaks** (only with the preference; 723-755). The day's breaks are added in order. While the running total is over **31** minutes, that break's `AdjustAuto` is 30
minutes minus the total, and the total goes back to 30; else its `AdjustAuto` is 0. The sum goes to `AdjustAuto` of the **day's last span**, and is taken off that span's overtime
first (never below 0). Example, 8:00 to 16:00, breaks 10:00 to 10:20 and 14:00 to 14:20: second break -0:10, the span `AdjustAuto` -0:10, paid 7:50. A single break of 31:00 adjusts
nothing; one of 31:01 adjusts -1:01.

T7. **Overtime by day** (704-719), with `OverHoursPerDay`: the day's spans are added in order; what goes over the limit is `OTimeAuto` of the span where it does, and every later
span of the day is overtime whole. Breaks up to 30 minutes count as worked. Example, limit 8:00, spans 8:00 to 12:00 and 13:00 to 19:00: the second gets 2:00. With a break of 45
minutes in 8:00 to 18:00: `OTimeAuto` 1:45, `AdjustAuto` -0:15: regular 8:00, overtime 1:45. Without a rule there is no daily overtime. An adjustment by hand is not looked at.

T8. **Rate 2, by time of day** (615-701): hours of a span before `BeforeTimeOfDay` and after `AfterTimeOfDay`, both when both are set. It is a part of the hours worked, not hours
more. Example, before 6:00 and after 18:00, a span 5:00 to 19:00: `Rate2Auto` 2:00 of 14:00. Break time beyond 30 minutes that falls in those hours is taken off: after 17:00, a
span 12:00 to 20:00, break 18:00 to 18:50: 2:40. Each span's hours
are its own, and only unpaid break time (T6) that falls in them is taken off (bugs 1, 2 and 3).

T9. **Rate 3, weekends** (588-611), with `HasWeekendRate3`: a span on Saturday or Sunday is Rate 3 whole, less the unpaid break time (T6) in it,
and its Rate 2 is 0. Example, Saturday 8:00 to 14:00 with a 40 minute break: `Rate3Auto` 5:50. Any other span gets `Rate3Auto` 0.

T10. **What it overwrites:** `OTimeAuto`, `AdjustAuto`, `Rate2Auto`, `Rate3Auto` of **every** span in the range, and with the preference `AdjustAuto` of every break. Never the
overrides by hand (`OTimeHours`, `Rate2Hours`, `Rate3Hours`: -1 hour means none; `Adjust` with `AdjustIsOverridden`), which win wherever hours are added up. No log line. It writes
whole rows, so a change made meanwhile is lost (bug 16).

#### 3.3.2 Calc Weekly (`CalculateWeeklyOvertime`, 885-1022)

T11. Nothing for an exempt employee: automatic overtime they already have stays (Clear Auto takes it away). Errors as T5 for spans only, **without** moving the end to yesterday:
while someone is clocked in, their week is not calculated. Then:

1. Every adjustment in the range with `IsAuto` is deleted, also one a user marked "Automatically entered" by hand; one log line each (`TimeAdjustEdit`):
   `Weekly overtime was calculated. ` and the line of a deleted adjustment (3.4).
2. Spans and the remaining adjustments are put in order of time (a span before an adjustment at the same moment) and cut into weeks that start on `TimeCardOvertimeFirstDayOfWeek`
   (0 Sunday).
3. A week's hours: spans, plus their adjustment (override or automatic), **less** their overtime (override or automatic), plus `RegHours` of adjustments. Protected leave and paid
   time off add nothing (paid time off has `RegHours` 0). For the first week, `GetWeekTotal` (`DI/ClockEvents.cs:391`) adds what was worked from the week's first day to the day
   before the first row, whatever pay period that is in, counted for the first row's clinic.
4. Over **40:00** (fixed), the overtime is found by adding the parts in order: each part that goes past 40 is overtime of its clinic; a negative part takes away overtime found so
   far, its own clinic's first (the newest first), then other clinics'.
5. One adjustment for each clinic with overtime: `IsAuto` 1, `TimeEntry` the week's last date with a row at **20:00**, `OTimeHours` the hours, `RegHours` minus the hours,
   `SecuUserNumEntry` the user. Log: `Weekly overtime was calculated. ` and the line of a created one.

Examples. Five spans of 9:12 (46:00): one adjustment, +6:00 and -6:00: regular 40:00. Five of 10:00 with a daily limit of 8:00: 40:00 regular after daily overtime, so none more.
The same and Saturday 5:00: 5:00. Clinic 1 three spans of 10:00, then clinic 2 two of 7:30: 5:00, all clinic 2's. Clinic 1 24:00, clinic 2 22:00, then -3:00 by hand in clinic 1:
3:00, clinic 2's. A pay period that starts on Wednesday, 24:00 worked Sunday to Tuesday, 8:00 on each of three days: 8:00, in the second period. **A week over two periods must be
calculated for the first period first**: after a change in the first, both again.

T12. **No overtime by pay period.** There is none in the program.

#### 3.3.3 Who may change what

`TimecardSecurityEnabled`, `TimecardUsersDontEditOwnCard` and `TimecardUsersCantEditPastPayPeriods` are preferences of the Security window (`F/FormGlobalSecurity.cs:194-196`); the
last two count only with the first. "Own" is the employee of the signed-in user.

| Action | Rule and message |
|---|---|
| Clock in or out, open a time card or the breaks of an employee (`MM/ControlManage.cs:617-634`) | security off: **anyone, for anyone**. On: one's own, or `TimecardsEditAll`; else the buttons are off, without a message. No permission is asked at the punch itself |
| Change or delete a row, add an adjustment (`F/FormTimeCard.cs:634-698`) | own card with `...DontEditOwnCard`: "You do not have permission to modify your time card."; own card, not the current period, with `...CantEditPast...`: "You do not have permission to modify your past pay periods."; another's card: `TimecardsEditAll` (also with security off) |
| A protected leave adjustment of someone else; marking one | `ProtectedLeaveAdjustmentEdit` (650; `F/FormTimeAdjustEdit.cs:91`) |
| The date typed for one's own row (`PayPeriods.CannotEditPayPeriodOfDate`, `DI/PayPeriods.cs:145`) | must be in the current period: "You only have permission to edit your time card for the current pay period. The <Clock In Date and Time> you have entered does not fall within the current pay period." (events); "You only have permission to edit your time card for the current pay period. The date you have entered does not fall within the current pay period." (adjustments) |
| Delete, Clear and Now in Edit Clock Event (`F/FormClockEventEdit.cs:35`) | `TimecardDeleteEntry`, **dated** by `TimeEntered1`; else the buttons are off |
| The status (Home, Lunch, Break) | `TimecardsEditAll`, else fixed (87) |
| A clock-out after today | `TimecardsEditAll` and a question (3.5); never for a break |
| Calc Daily on a time card | the two messages above; then security off: `TimecardsEditAll`; on: whoever could open the card (737) |
| Calc Weekly on a time card | the two messages above, then `TimecardsEditAll`; an exempt employee: "This employee is marked as exempt from receiving overtime hours." |
| Manage Time Cards: calculate, clear, export, print, and its Setup menu | `TimecardsEditAll` (the button, `MM/ControlManage.cs:872`); **not** `Setup` |
| The pay period's note | as the rows of the card (`TimeCardAccess.GetRefusal`): one's own, unless the two settings above forbid it, with their messages; another's `TimecardsEditAll`. Without it the box is read only |

An employee with security off, or on without the two limits, may therefore change the times of their own card. The change shows in red (displayed differs from entered) and **every
change is logged** (3.5; owner, 2026-12-23).

#### 3.3.4 Manage Time Cards' figures and the export files

`GetTimeCardManage` (`DI/ClockEvents.cs:548`): one row for each employee not hidden (with a clinic chosen: only spans and adjustments of that clinic, and employees assigned to it).
An employee with an open span, or one over midnight, has the error in Note and no figures. For each week of the period: regular = spans + adjustments - overtime + `RegHours`;
overtime = overrides or automatic + `OTimeHours`. **The hours of each rate are the same share of regular and of overtime**: 30 at rate 1, 5 at rate 2, 15 at rate 3, 10 of the 50
overtime: 24, 4, 12 regular and 6, 1, 3 overtime. The total is regular + overtime. Paid time off and protected leave are beside it.

| File (`F/FormTimeCardManage.cs`) | Content |
|---|---|
| Export Grid (950): `ODPayroll<yyyyMMdd_hhmmss>.TXT` | tabs; the columns' own names in the first line; `PayrollID EmployeeNum firstName lastName totalHours rate1Hours rate1OTHours rate2Hours rate2OTHours rate3Hours rate3OTHours PTOHours protectedLeaveHours Note`; hours as displayed; tabs taken out of texts, CRLF as `;  ` |
| Export ADP (1017): `EPI<company code, padded to 3 with _><00 to ZZ>.CSV` | `Co Code,Batch ID,File #[,Employee Name],Rate Code,Reg Hours,O/T Hours[,Hours 3 Code,Hours 3 Amount]`; batch the period's last day `yyyyMMdd`; the payroll ID with 6 digits; one line for rate 1 (blank code) with `PTO` hours, one for 2, one for 3, each only when it has hours; 0.00 is blank. It is written also with errors: the code must have 2 or 3 characters, the payroll ID be 51 to 999999, characters 32 to 122 without the backslash |
| Export ADP Run (1159): `<frequency>-<start>-<end>-<00 to ZZ>.CSV` | `##GENERIC## V1.0`, then `IID,Pay Frequency,...`; a line each for `REG`, `OVT` (BASE, RATE_2, RATE_3) and `VAC`; frequency is the first letter of `PayPeriodIntervalSetting` |

They read and write nothing in the database: they stay the program's, from the API's figures once reads move. Protected leave is in neither ADP file.

### 3.4 Adjustments and the pay period's note

`F/FormTimeAdjustEdit.cs`. Checks: "Please enter a valid Date/Time."; "Please enter valid Hours and Minutes."; the period (above);
"Overtime and Protected Leave Adjustments must have PTO Type set to 'None'.\r\nPlease select 'None' for PTO Type or uncheck Overtime Adjustment or Protected Leave.";
"Protected Leave Adjustments cannot be marked as automatically entered."; "Protected Leave Adjustments cannot be marked as overtime." What is stored:

| Kind | `RegHours` | `OTimeHours` | `PtoHours` / `PtoDefNum` |
|---|---|---|---|
| hours (+ or -), protected leave | hours | 0 | 0 / 0 |
| Overtime Adjustment ("the hours will be shifted from regular time to overtime") | minus the hours | hours | 0 / 0 |
| paid time off (a definition of `TimeCardAdjTypes`) | 0 | 0 | hours / the type |

A time of exactly midnight becomes 00:01, because **a row at 00:00:00 of a period's first day, with `IsAuto` 0 and all hours 0, is the pay period's note** of the employee
(`DI/TimeAdjusts.cs:14-30`). The note is saved, when the text is not blank or a row exists, on Save, Print, and every step to another period or employee (`F/FormTimeCard.cs:949`),
with the right of 3.3.3 and only when the text changed; logged (`TimeAdjustEdit`):
`Pay period note added|changed|removed for employee #<n>, pay period starting <short date>.` It is shown in Manage Time Cards in place of the first span's note.

`IsAuto` decides what is protected: Calc Weekly and Clear Auto delete only automatic ones; "Manually entered" is "(protected from auto deletion)".

**Log lines** (`TimeCardLog`; owner, 2026-12-23: "Yes, log every change"), here and in 3.5: the employee and the row by number, never a name; the old and the new value of each field that
changed and of no other; that the note changed, never what it says; **no line when nothing changed**. The row's number is also the line's `FKey`. Dates and times are the computer's, hours
`h:mm`, with seconds when there are any, `none` for a value that is not there, `#<n>` for a number.

- `TimeAdjustEdit`, or `ProtectedLeaveAdjustmentEdit` when it is, or was, protected leave (the text then begins `Protected Leave `):
  `Time Card Adjustment created|edited|deleted for employee #<n> (TimeAdjustNum: <n>). Date: <time>. Regular hours: 2:30 -> 1:00. Note changed.`
  The fields: Date (always there), Regular hours, Overtime, PTO, PTO type, Protected leave, Automatically entered, Clinic. Created and deleted name every field that has a value.
- Calc Weekly and Clear Auto log their automatic adjustments the same way, after a sentence of their own.

### 3.5 Clock events: punches and corrections

**Clock in** (`DI/ClockEvents.cs:291`), refusals: before the earliest time: "Error. Cannot clock in until: <h:mm>" (also when coming back from a break); clocked in:
"Error.  Already clocked in."; a clock-out entered ahead of time: "Error.  Already clocked in until <date and time>." From a break: closes the break's row; when the row's
`IsWorkingHome` differs from the place now, it also clocks out for Home and in again a second later each. The clinic is the workstation's. **Clock out** (349):
"Error.  New employee never clocked in."; "Error.  Already clocked out for break."; "Error.  Already clocked out."; a break copies clinic and place of the open span; a clock-out
entered ahead of time is replaced by now. The last event is the newest by `TimeDisplayed1`, a finished break skipped.

Log (`UserLogOnOff`, no patient): `<first> <last> clocked in from <Home|Lunch|Break>.` and `<first> <last> clocked out for <Home|Lunch|Break>.` Employee names in log lines are the
practice's staff, as today. After it the program writes `employee.ClockStatus` ("Working", or the status's own word) and signals `Employees`; with the child daycare on, a clock-out
in the Manage module also adds a `childroomlog` row (leaving) and both signal `Children`. It then waits one second so that two punches never have the same time.
`Frm/FrmChildCareMap.xaml.cs:493,546,715` clocks teachers in and out the same way. When today is in no pay period, after a clock-in:
"No dates exist for this pay period.  Time clock events will not display until pay periods have been created for this date range".

**Edit Clock Event** (`F/FormClockEventEdit.cs:364`), in order: valid times ("Please enter a valid clock-in date and time.", "... clock-out ..."; for a break the two words change
places); the first time after today: "Clock-in date cannot be a future date."; the second after today: allowed only as in 3.3.3, else "Clock-out date cannot be a future date.";
second before first: "Clock out time cannot be earlier than clock in time." or "Break end time cannot be earlier than break start time.";
"A date and time must be entered in the second box, or use the Clear button."; the period; "Please enter a valid overtime amount."; "Overtime must be positive.";
"Please enter a valid adjustment amount."; "Cannot enter overtime or adjustments while clocked in."; "Overtime and adjustments cannot exceed the total time." (overtime typed is
more than the time clocked with the adjustment typed); "Please enter valid Rate 2 hours." or "... Rate 3 hours."; then the
question "Clock-out is in the future. Save anyway?\r\n\r\nThe entry spans more than one day, which Calc Daily reports as an error until the clock-out is corrected." `TimeEntered2`
becomes now when a second time is typed where there was none, and is blanked by Clear. Rate 2 and Rate 3 by hand exclude each other: a value above 0 in one puts 0 in the other.
Spans may overlap: nothing refuses it. **Every change is logged** (`TimecardsEditAll`), compared with what the row held just before the save:
`Clock event edited for employee #<n> (ClockEventNum: <n>). Clock-in: <old> -> <new>. Clock-out: none -> <new>. Overtime: none -> 1:15. Note changed.` (Clock-in always there; for a break
Break start and Break end; then Status, Adjustment, Overtime, Rate 2, Rate 3, Working from home, Clinic); with a new clock-out after today it begins
`Clock event edited with a future clock-out for`. The automatic hours are not named. Delete asks "Delete this clock event?" and logs
(`TimecardDeleteEntry`) `Original entry: <TimeEntered1>. Clock event deleted for employee #<n> (ClockEventNum: <n>). ` and what it held. Then `UpdateClockStatus` (`DI/Employees.cs:41`): from the row that started by now and has the latest end (or start, when
open): an end ahead: "Manual Entry"; none, or closed for Home: "Home"; "Lunch"; an open break: "Break"; else "Working".

**The other cases asked about**

| Case | Today |
|---|---|
| **Midnight** | a span over midnight is stored and shown, and both calculations and Manage Time Cards refuse it ("entry spans multiple days."). A manager makes it two spans |
| **Daylight saving** | local times without an offset, and hours are their difference: 1:00 to 9:00 on the day the clock goes forward is 8:00, though 7:00 was worked; on the day back it is an hour short. A shift outside the change is right. Kept |
| **A forgotten clock-out** | the span stays open; the next day's Clock In is off, and clocking out then makes a span over midnight. Calc Daily and Weekly name the day; the manager types the time. Nobody is told by themselves |
| **Two computers at once** | each reads the last event, then writes: two open spans, or two closes, of which the last wins (bug 15) |
| **Clear Manual**, **Clear Auto** (Manage) | "This cannot be undone. Would you like to continue?": every span and break of the chosen employees: overrides to none. "This cannot be undone, but you can run the Calc buttons again later.  Would you like to continue?": the four automatic columns to 0, automatic adjustments deleted, each logged (`TimeAdjustEdit`): `Automatic Time Card Adjustments were cleared. ` and 3.4's line. **Clear Manual leaves one line for each employee** who had something to clear (`TimeAdjustEdit`): `Hours entered by hand were cleared for employee #<n>, <first day> to <last day>. <clock-in> (ClockEventNum: <n>): Overtime 2:00, Rate 2 1:30. <the next>.` |
| **Calc in Manage** | "No employees selected. Would you like to run calculations for all employees?"; each employee on their own; at the end "Done." or "Time cards were not calculated for some Employees for the following reasons:\r\n" and the messages |

### 3.6 Pay periods and time card rules

| Writer | Called by | Rule |
|---|---|---|
| `PayPeriods.Insert`, `Update` | `F/FormPayPeriodEdit.cs:97,100` | "Please fix data entry errors first."; "Start and end dates are required."; "The End Date cannot be before the Start Date.  Please change the date range."; "The Paycheck Date must be on or after the End Date.  Please change the End Date or the Paycheck Date." (so it is required); "This pay period overlaps with existing pay periods. Please fix this pay period first.": any day in common |
| `Delete` | same, 52 (no question, no check) | |
| `Delete` of many | `F/FormTimeCardSetup.cs:268` | "Please select one or more Pay Periods to delete."; "Are you sure you want to delete all selected pay periods?"; one that ended before today: "You may not delete past pay periods from here. Delete them individually by double clicking them instead."; one with a clock event that no other period covers: "You may not delete all pay periods where a clock event exists." |
| `Insert` of many | `F/FormPayPeriodManager.cs:524` | made on screen (weekly, every two weeks, monthly, twice a month; pay day), each can be changed; "Pay periods must be generated first."; "You have created pay periods that would overlap with existing pay periods. Please fix those pay periods first." Then preferences `PayPeriodIntervalSetting`, `PayPeriodPayDay`, `PayPeriodPayAfterNumberOfDays`, `PayPeriodPayDateExcludesWeekends`, `PayPeriodPayDateBeforeWeekend` |
| `TimeCardRules.InsertMany` | `F/FormTimeCardRuleEdit.cs:200`: one rule for each employee chosen | "Please select an employee."; "Cannot select both 'All Employees' and individual employees."; "Over hours per day invalid." (0, or 24 hours and more); "After time of day invalid.", "Before time of day invalid.", "Earliest Clock in Time invalid." (midnight); "At least one Time Card Rule option must be specified." |
| `Update`, `Delete` | same, 213, 98 ("Are you sure you want to delete this time card rule?", no signal of its own) | the rule's employee is always in the list |
| `DeleteMany` | `F/FormTimeCardSetup.cs:230` | "Please select one or more Rules to delete."; "Are you sure you want to delete all selected Rules?" |

Time Card Setup: `Setup` from the Setup menu, `TimecardsEditAll` from Manage Time Cards; logs "Time Card Setup" (`Setup`) when it closes. It does not close while the rules
contradict each other ("Fix the following errors:\r\n") or the ADP code is not 2 or 3 letters or digits
("ADP Company Code must be two or three alpha-numeric characters.\r\nFix or clear before continuing."). Its three options are saved at each click, the two ADP texts when it closes.
Signal at closing after a change: Employees, Prefs, TimeCardRules. Rules may contradict each other while the window is open, so the API must accept them and say so in the
calculation, as today.

### 3.7 Suppliers, supplies, orders, needed supplies

Opening Supply Inventory asks for nothing beyond the Manage module, and **supplies, orders and needed supplies ask for no permission at all**. `SupplierEdit` opens Suppliers. No
signal: every window reads the database.

| Table | Writer | Rule and log |
|---|---|---|
| `supplier` | `F/FormSupplierEdit.cs` | served. "Please enter a name."; delete: "Supplier is already in use on an order. Not allowed to delete.", "Supplier is already in use on a supply. Not allowed to delete." |
| `supply` | `Insert` (79), `Update` (104: never `LevelOnHand`) | `F/FormSupplyEdit.cs:100`: "Please enter a description."; 4.10 |
| | `DeleteObject` (113) | "Supply is already in use on an order. Not allowed to delete."; with receipts, uses, counts or dispensing in the ledger: "Supply has stock history (receipts, uses, counts or dispensing). Hide it instead." Then: ledger rows, lots, settings, default materials, the supply, and the places below it in its category move up |
| | `OrderSubtract`, `OrderAdd`, `OrderAddOneGreater` (137-176) | Up, Down, Add; refusals: "Not allowed unless search text is empty.", "Not allowed unless All suppliers are selected.", "Please select at least one supply, first.", "All selected supplies must be in the same category.", "Selection must not have gaps.", "Already at top of category.", "Already at bottom of category." |
| | `FixItemOrders` (`F/FormSupplies.cs:206`) | **filling the list writes**: when two neighbours have the same place, the whole category is numbered again |
| | `OrderQty` in the grid (`F/FormSupplies.cs:467`), On Hand (499, tracking off) | saved when the cell is left |
| `supplyneeded` | `Frm/FrmSupplyNeededEdit.xaml.cs:41,59,62` | anyone; no question at delete |
| `supplyorder` | `Insert` | one supplier: `F/FormSupplyOrders.cs:279` ("Please select a supplier first."; "Not allowed to add a new order when there is already one pending.  Please finish the other order instead."), `DatePlaced` 2300-01-01, `UserNum` 0; from supplies: `F/FormSupplies.cs:534,569`, `DatePlaced` **2500**-01-01, `UserNum` the user. Any date after 2200 means "not placed". Log (`SupplyPurchases`): `New Order Added.` each |
| | `Update`, `DeleteObject` | `F/FormSupplyOrderEdit.cs`: 4.11. Delete: "Delete entire order?", log `Order Deleted - Supplier: <name>`, the items, then the order; its receipts stay in the ledger |
| | `UpdateOrderPrice` (`DI/SupplyOrders.cs:85`) | `AmountTotal` = the sum of quantity times price, after every change of items |
| `supplyorderitem` | `Insert`, `Update`, `DeleteObject` | in the grid or its window ("don't ask"); a supply already on the order is not added again; new: quantity 1, the supply's price |

### 3.8 Inventory tracking (`B/Db Multi Table/InventoryTracking.cs`; [its design](inventory-tracking.md), section 2.2, is the contract)

Everything goes through the ledger: `SupplyLedgers.InsertMany` (`DI/SupplyLedgers.cs:166`) writes rows one by one, then recomputes `supply.LevelOnHand` and `supplylot.QtyOnHand` as
the sum of their rows. Quantities have two decimals; `Reason` is cut to 255 characters; `UserNum` the user.

| Method | Called by | Permission | Rows | Log (`InventoryAdjust` unless named) |
|---|---|---|---|---|
| `OnProcSetComplete` (155) | `DI/Procedures.cs:1410,1715` | - | `supplyprocpending`, when tracking is on and the code has materials | none |
| `OnProcNoLongerComplete` (219) | `DI/Procedures.cs:1719,2272` | - | Restore rows, "Procedure no longer complete" or "Procedure deleted"; pending row deleted. Also with tracking off | none |
| `ConfirmMaterials` (281) | `F/FormMaterialsUsed.cs:537`, `F/FormSupplyProcPendings.cs:84` | none for awaiting ones; else `ProcCompleteEditMisc` for the procedure's date (`OpenPmsDental/Logic/MaterialsUsedL.cs:107`) | 4.12 | an implant without a lot: `Implant deducted without a lot number: <supply> x<qty>, procedure <code> <short date>. Reason: <reason>`; stock moved into a lot: `Stock without a lot moved into lot <lot>: <supply> x<qty>, for procedure <code> <short date>.` |
| `SupplyLots.GetOrInsert` (`DI/SupplyLots.cs:60`) | Lot Number in Materials used, at once (`F/FormMaterialsUsed.cs:362`); receiving; posting a count | - | a lot of that number is found (first one) or made; a missing expiry date is filled in | none |
| `Receive` (545) | `F/FormSupplyReceive.cs:204`, with tracking on or off | none | Receive rows at the item's price; lots; `DateReceived` of items fully received and of the order when all are | `SupplyPurchases`: `Order received: <n> line(s), supplier <name>, order of <short date>` |
| `Adjust` (707) | `F/FormSupplyAdjust.cs:47` | `InventoryAdjust` | one Adjust row; "A reason is required."; "The supply was deleted by another user." | `Stock adjusted: <supply>[, lot <lot>] by <+n>. Reason: <reason>` |
| `SetOnHand` (742) | `F/FormSupplyEdit.cs:139`, `F/FormSupplies.cs:499`, only while tracking is **off** | none | an Adjust row of the difference, "On hand edited" | as Adjust |
| `UpdateNumberAndExpiry` (`DI/SupplyLots.cs:89`) | `F/FormSupplyStock.cs:141` | `InventoryAdjust` | the lot's number and expiry | `Lot edited: <supply>, lot <new>, expires <short date or (none)>` |
| `SaveCountLine` (880), `DeleteCountLine` (954) | `F/FormSupplyCount.cs:258,326` | none | the open count (made with the first line) and its line | none |
| `PostOpenCount` (974) | same, 425 | `InventoryAdjust` | CountAdjust rows of counted minus the program's quantity at the time of counting; lots found; the count Posted | one for each line: `Stock count: <supply>[, lot <lot>]: program had <n>, counted <n>, adjusted by <+n>. Reason: <reason>` |
| `ResumeCount` (1036), `DiscardOpenCount` (1063) | same, 147, 459 | none; `InventoryAdjust` | status | `Stock count resumed after a post that did not finish (begun by <user> on <short date> <time>): the lines it adjusted show no difference any more, the others keep the program's quantity of when they were counted (supply count #<n>).`; `Stock count discarded: started by <user> on <short date> <time>, <n> line(s) counted; stock not changed (supply count #<n>).` |
| `Repair` (780) | `F/FormSupplyInventory.cs:130` | `InventoryAdjust` | Restore rows for procedures no longer complete; pending rows of those deleted; all counters | `Stock repaired from the ledger: <n> supply(ies) and <n> lot(s) changed, <n> procedure(s) no longer complete put back[ (ProcNum <n>, ...)], <n> awaiting row(s) removed.` |
| `SupplyProcCodes.SyncForCode` (`DI/SupplyProcCodes.cs:42`) | `F/FormSupplyProcCodes.cs:104`, at each change | `Setup` (menu) | the code's list: new rows first, then the old ones deleted | none |
| `SaveSettings` (103) | `F/FormInventorySetup.cs:39` | `Setup` | two rows of `forksetting`; the first time on, `InventoryAdjust` to the groups with `SupplierEdit` | `updateProgramSettings` does this already |

A failure after the stock is written (dates, log lines) is logged and never answered as a failed save, because the user would do it again.

### 3.9 QuickBooks: as far as it writes

- **QuickBooks (desktop)**: the program on the workstation makes the deposit in QuickBooks (`WpfControlsOD/Bridges/QuickBooks.cs:76`; a vendor's interface on that computer) and
  writes to our database only the five preferences of its setup (`F/FormQuickBooksSetup.cs:230-234`) and the log line `DepositSlips`: `Deposit slip sent to QuickBooks.` CRLF
  `Deposit date: <short date> for <amount>`. It stays the program's; the log line goes with the deposit (M-J).
- **QuickBooks Online**: the program calls Intuit; it writes `programproperty` rows (M-A's `saveProgramLink`), preference `AccountingSoftware`, and
  `deposit.IsSentToQuickBooksOnline` with the same log line (M-J). Whether the API should make this call is M-J's to design.
- With either chosen (`AccountingSoftware`), a deposit makes **no** transaction here (`F/FormDepositEdit.cs:924`); payments still do when linked.
- Nothing else is exported: the chart of accounts, a journal and the reports are saved to files from the screen.

### 3.10 Database maintenance (`DI/DatabaseMaintenances.cs`)

| Check | Fix |
|---|---|
| `ClockEventInFuture` (3989) | a first time, or a break's second, more than 15 minutes ahead becomes now |
| `TimeCardRuleEmployeeNumInvalid` (10735) | a rule of an employee that is gone is deleted |
| `EmployeeMissingSupervisor` (`DI/DatabaseMaintenances.EmployeeSupervisor.cs:30`) | `ReportsTo` 0 |
| `PreferenceTimeCardOvertimeFirstDayOfWeek` (8104) | outside 0 to 6: 0 |
| `JournalEntryInvalidAccountNum` (6080) | entries without an account go to an active account "UNKNOWN", made as an Asset when missing |
| `JournalEntryInvalidTransactionNum` (6121) | the entries are deleted |

## 4. Saves: one operation each

Everywhere: every check before the first write; a named lock on what is written (the employee, the transaction's account, the supply, the procedure); If-Match on a change;
`Idempotency-Key`. The tables are MyISAM: each save says what a stop part-way leaves. Texts for staff are the program's, quoted in section 3.

### 4.1 Clock In, Clock Out (`MM/ControlManage.cs:155-237`, `Frm/FrmChildCareMap.xaml.cs`) → `punchClockEvent`

`POST /clockevents/Punch` `{EmployeeNum, Punch: In | Break | Lunch | Home, IsWorkingHome, ClinicNum, DateTime, IsLate, GiveUp}`. `DateTime` is sent only with preference
`LocalTimeOverridesServerTime` on (this computer's time) or with `IsLate` (4.2); else the API's clock counts.

1. Checks: the employee exists; 3.3.3, first row (security off: any signed-in user); then 3.5's refusals, in the program's order, against the employee's rows read **under the
   employee's lock**: `too_early` (422), `already_clocked_in`, `clocked_in_until`, `never_clocked_in`, `on_break`, `already_clocked_out` (409).
2. Writes: `In`: a new row, or the break's row closed (and, from another place, the span closed and a new one added). `Break`: a new row with the open span's clinic and place.
   `Lunch`, `Home`: the span closed. A time equal to the employee's last stored time, or at most 5 seconds before it, becomes one second after it, so the program's waits of a
   second go. A computer's time further back is stored as sent, as today.
3. `employee.ClockStatus`; the log line; signal `Employees`; events `clockevent.*`, `employee.updated`.

Answers the rows, the status, the time used, and `HasPayPeriod` (false: the program shows its message). **A stop part-way** after 2 leaves the status or the log line behind; the
same key sent again finishes them: a row of the employee whose `TimeEntered1` or `TimeEntered2` is this punch's time is this punch.

**At once.** One read, one write, no aging, no estimate: well under 100 ms. The window shows the answer and is free; it no longer waits the program's fixed second. An answer that
does not come in **3 seconds** is treated as 4.2, with the same key.

`childroomlog` and the `Children` signal stay the program's own writes after the answer: only Open Dental's own database has the daycare tables (section 8).

### 4.2 Punching while the API is away

People stand in line to start or go home, so a punch is never refused because the connection is.

- **Written first, on that computer**, in the Windows user's local application data, under `TimeClock\waiting\`, one small file each, encrypted for that user: the punch's
  own key (a GUID, sent as `Idempotency-Key`), employee number, punch, place, clinic, the user who pressed, the practice's database, and **the time it happened**: the server's time, from the last known
  difference between the server's clock and this computer's (`MM/ControlManage.cs:843` keeps it). No name in the file. The window says
  "Clocked in at 8:02. It is recorded when the connection is back.", and shows the status the punch makes.
- With the API away the last status may be old, so both buttons are on, and the window asks when a punch does not fit what it last knew
  ("The last known status is Working. Clock in anyway?").
- **Sent** by the program every 30 seconds while a file waits, and at its start, oldest first for each employee, with `IsLate` and `DateTime`, in the session of whoever is signed in then, with the user who pressed (`PressedByUserNum`). The file goes only when the answer names the row.
- **Each once:** the key for 24 hours, and after that the time itself: a row of the employee with that `TimeEntered1` or `TimeEntered2` is the answer. The key alone would not
  survive a long weekend.
- **It counts as made** (owner, 2026-12-23: "Accept it, marked"). The time of that computer's clock is taken as it is; nobody is asked to approve it, and it is no alert. Only the log line
  (below) says where the time comes from.
- **Rules for a late punch**, after the test for one already recorded: `TimeEntered` and `TimeDisplayed` are the time it happened, not the time it arrived. It must be later than
  the employee's last stored time, and not more than 2 minutes ahead of the API's clock. The earliest clock-in time is checked against its own time. The log line ends
  `It waited on a computer without a connection and was recorded at <date and time>.`, so a manager sees which times come from a computer's clock and not from the server's.
- **Two computers in one outage** (in at one, out at the other): the second may arrive first and is refused (`never_clocked_in`, `already_clocked_out`). It stays and is tried
  again; after 15 minutes of answers, or when its time is before the last stored one, it is sent once more with `GiveUp`: the API raises a workflow alert for the holders of
  `TimecardsEditAll`, "A clock-out of <employee> at <time> could not be recorded: <reason>", with the time card to open; the file is kept until then. A person corrects the card.
- A calculation or an export while punches wait on some computer cannot know them. Calc shows an open span as today; the late punch then changes the card, and Calc is run again.
  Decided: no alert for that.
- Corrections, adjustments, calculations, setup: unavailable while the API is away, the window keeps what was typed.

### 4.3 Time card corrections

- **Edit Clock Event, Save** → `updateClockEvent`: 3.5's checks and messages in order, 3.3.3's permissions; the fields the user changed; `TimeEntered2` set to now when
  `TimeDisplayed2` is given where there was none, and blanked with it (clearing needs `TimecardDeleteEntry`); then 3.5's log line (none when nothing changed), `ClockStatus`, signal `Employees`. A stale ETag is
  refused (bug 16): the window reads again and shows what changed.
- **Delete** → `deleteClockEvent`: row, `ClockStatus`, log.
- **Adjustment** → `createTimeAdjust`, `updateTimeAdjust`, `deleteTimeAdjust`: 3.4's table applied by the API, which refuses a combination it does not know; `IsAuto` is sent (a
  user may set it); a time at midnight becomes 00:01; logs of 3.4.
- **The period's note** → `setPayPeriodNote` `{EmployeeNum, PayPeriodNum, Note}`: finds the note's row by 3.4's description, updates or adds it; a blank note on no row writes
  nothing. 3.3.3's right, 3.4's line, and nothing for a text that is as stored. Two windows at once can make two rows today; the employee's lock stops that.

### 4.4 The calculations

- **Calc Daily, Calc Weekly** → `calculateClockEventOvertime` `{DateStart, DateEnd, EmployeeNums, Parts: [Daily] | [Weekly]}`. For each employee, under their lock: the checks, then
  the writes; an employee with an error keeps everything as it was, and the answer has the message for each. It writes **only the automatic columns** (T10) and `IsAuto` adjustments
  (T11). Weekly computes everything first, then deletes, then inserts; the log lines as today. A stop part-way leaves a week without its overtime until it is run again: running it
  again always gives the right result.
- **Clear Manual, Clear Auto** → `clearClockEventCalculations` `{DateStart, DateEnd, EmployeeNums, Which: Manual | Auto}`: 3.5's last table, with its lines. Clear Manual
  cannot be undone: the line has what was cleared.

### 4.5 Time clock setup

- Edit Employee → `createEmployee`, `updateEmployee`, `deleteEmployee` (3.2; the employee's row last). Delete All → `deleteUnusedEmployees` `{EmployeeNums}`: those shown; answers
  who was kept and why, and the window says so.
- Pay period → `createPayPeriod`, `updatePayPeriod`, `deletePayPeriod`; Generate Many → `createPayPeriods` `{Items, Settings}` with its five preferences; Delete Selected →
  `deletePayPeriods` `{PayPeriodNums}` with its three refusals. Overlap: any day in common.
- Rules → `createTimeCardRules` `{EmployeeNums (0: all), rule}`, `updateTimeCardRule`, `deleteTimeCardRules`.
- Time Card Setup's options, the Security window's three, `ClockEventAllowBreak`, `TimeCardOvertimeFirstDayOfWeek`, `LocalTimeOverridesServerTime`, `TimeCardADPExportIncludesName`:
  preferences, with the settings operations of M-K; direct until then.

### 4.6 A transaction (`F/FormJournal.cs:219`, `F/FormTransactionEdit.cs:761`) → `saveTransaction`

Today: the row is inserted when the window opens (and deleted on Cancel); the invoice is attached or deleted at once; Save writes each entry, then the row, then the log. One call:
`POST /transactions/Save` `{TransactionNum, AccountNumOrigin, DateDisplayed, NeedsReview, DepositNum, PayNum, Invoice, Entries}`; no number: a new one, and nothing exists before
it. Loaded by `getTransactionWhole` with the entries and its ETag (`GET /transactions/{n}/Whole`, as the service's records saved with their rows).

Checks, all before a write:

1. 3.1.1, new and old date.
2. **At least two entries**, each with an account that exists, and one amount, not negative, the other 0 ("One amount must be filled in.", "Only one amount can be filled in.",
   "Both amounts not allowed to be less than 0.", "Please select an account.", "Accounts must be selected for each entry first."). The simple view's entry of 0.00 on both sides
   stays possible.
3. **The sum of debits is the sum of credits, in whole cents**: "Debits and Credits must be equal."
4. An entry attached to a reconcile keeps its account and amounts and cannot be left out (409 `reconciled`); its memo, check number, payee and notes may change, and so may the
   transaction's date, as today.
   A whole card number in a memo, check number, payee or notes is masked before it is stored, in the entries of deposits and payments (8.1) too: [the rule and its exemptions](../port-notes/TYPED-NOTES.md#accounting-entries).
5. `DepositNum`: an existing deposit or none; `PayNum`: only detached. An invoice of at most 16,777,215 characters, with the size's message.

Writes: the row; the invoice; **all entries kept or new in one statement** (insert, or update the row with that key), with date, Splits (3.1.2) and `NeedsReview`; then the entries
left out are deleted; then the old invoice. Log, with the transaction's number: new: `AccountingCreate`:
`<short date> <account of origin> <sum of debits as currency>[. <changes>]`; else `AccountingEdit`, the same, with the time of the last edit. Changes:
`Payee: '<old>' -> '<new>'. Needs Review: off -> on.` (`JournalEntries.GetAuditChangeText`, `DI/JournalEntries.cs:478`). **A stop part-way** can leave a row without entries, or an
old entry too many, never half an entry list: the same request ends it, and the maintenance check (5.3) lists every transaction that does not balance.

**Delete** → `deleteTransaction`: 3.1's refusal, for **any** entry on a locked reconcile (bug 18); entries, row, invoice; log `AccountingEdit`:
`Deleted: <short date> <account>, <account>. <sum as currency>`. **A transaction made for a deposit or a payment may be deleted or detached here**: that is how staff free a deposit
older than two days, and its messages say so. Print Check saves first, then prints (`F/FormTransactionEdit.cs:662`): `saveTransaction`, then the program's printing, which logs
itself.

### 4.7 An account → `createAccount`, `updateAccount`, `deleteAccount`

`AccountingEdit`, without its dates (3.1), for these three and for 4.8 and 4.9. `updateAccount` with a new description also rewrites the Splits of transactions after the lock date (3.1.2), in the save's form. The question before it is the program's. Event
`account.updated`: other computers read the list again (bug 21).

### 4.8 Accounting Setup, Save (`F/FormAccountingSetup.cs:135`) → `saveAccountingSetup`

`{DepositAccountNums, IncomeAccountNum, PayTypes: [{PayType, AccountNums}], CashIncomeAccountNum}`: today preference `AccountingDepositAccounts`, `AccountingIncomeAccount`, the
whole `accountingautopay` table deleted and inserted again, `AccountingCashIncomeAccount`; signals Prefs and AccountingAutoPays. Checks of the row's window:
"Please select a pay type first."; "Please add at least one account to the pick list first." The API updates the rows that differ, adds, then deletes: never a moment without the
list. An empty `PayTypes` must be there as `[]`.

### 4.9 A reconcile (`F/FormReconcileEdit.cs`) → `saveReconcile`, `deleteReconcile`

`{ReconcileNum, AccountNum, DateReconcile, StartingBal, EndingBal, IsLocked, JournalEntryNums}`. Checks: "Please fix data entry errors first."; locked: ending minus starting
balance is the sum of the entries' debits less credits, in cents: "Target change must match sum of transactions."; each entry is of the account and free or this reconcile's: one
another reconcile took meanwhile refuses the save (409, naming it), never taken away (bug 19). A locked reconcile takes only its date and unlocking. Writes: the reconcile's row,
then its entries attached, then the others it held detached, each one statement. A stop leaves entries short; the save again ends it. New: nothing is written before Save. Delete:
"Reconcile is locked. Unlock first to delete."; the question "This entire Reconcile will be deleted.  Are you sure you want to delete?" is the program's; entries detached, then the
row.

### 4.10 Edit Supply, Save (`F/FormSupplyEdit.cs:100`, `F/FormSupplies.cs:228-292`) → `saveSupply`

`{SupplyNum, the row's fields, LevelOnHand, Settings: {ReorderLevel, IsLotTracked, IsImplant}, InsertBefore}`. "Please enter a description." New: the row (on hand 0), an Opening
ledger row for a quantity ("Opening balance"), the settings, and its place: at `InsertBefore`'s place, the others down one; else last. Changed: the row; with tracking off a changed
on hand as `setSupplyOnHand`; with tracking on `LevelOnHand` is refused. Hiding or showing puts it first in its category. An implant is always tracked by lot; settings all at their
defaults make no row. A new supply's supplier is fixed. Places: the API keeps them 0 to n in a category at every write, so that **reading the list writes nothing**; `moveSupplies`
`{SupplyNums, Direction}` moves a group one step past its neighbour shown.

### 4.11 Orders

- New Order → `createSupplyOrder` `{SupplierNum}`: refused while one of the supplier's is not placed. **Create Orders** (from the supplies chosen, or from every quantity to order)
  → `createSupplyOrders` `{SupplyNums | FromOrderQty}`: one order for each supplier, an item each at quantity `OrderQty` and the price, the total; from `OrderQty` it is set to 0 on
  each supply **after** its item exists. "Please select supplies, first."; "Please enter quantities for supplies first." Answers the number of orders. Decided: "not placed" is
  `DatePlaced` null in the API; 2300-01-01 and 2500-01-01 are both read so, 2300-01-01 is written.
- Edit Order, Save → `updateSupplyOrder` with `MarkItemsReceived`: placed: log `Order Placed - Date Placed: <short date>, Amount: $<n>, Shipping: $<n>, Supplier: <name>`
  (`F/FormSupplyOrderEdit.cs:83`); a received date given with items not received: the program asks
  "There are some items not marked as received with this order. Mark them received?" and sends the answer. **It moves no stock**: only Receive does. Taking the placed date away
  sets `UserNum` 0.
- Items → `addSupplyOrderItems` `{SupplyNums}` (a supply on the order is skipped), `updateSupplyOrderItem`, `deleteSupplyOrderItem`: the order's total is written by the API with
  each.
- The Show Received box is a `userodpref` (M-K).

### 4.12 Materials: who writes what when a procedure is completed through the API

| Step | Who | Writes | Why once |
|---|---|---|---|
| Set Complete: `completeAppointment`, `changeProcedureStatuses`, `createProcedures`, `saveProcedure`, and the API's own jobs (repeating charges, scheduling) | the API, `crates/core/src/inventory.rs` `on_proc_set_complete` | one `supplyprocpending` row, **never the ledger** | `ProcNum` is unique there |
| the answer's `ProcNumsCompleted` | the program (`B/Api/Procedures/AppointmentCompletion.cs:29`, `ProcedureSaves.cs:290`) | nothing: it opens Materials used for those awaiting | routed, `Procedures.Update` does not run, so its hook does not either |
| OK in Materials used, or "no materials" | **`confirmSupplyMaterials`** | Use and Restore rows of the difference, counters, then the pending row | below |
| reopened, invalidated, deleted | the API, `on_proc_no_longer_complete` | Restore rows, counters, pending row deleted | each is one `INSERT ... SELECT` that writes only while the procedure still holds exactly that quantity |
| Repair | **`repairSupplyStock`** | Restore rows for procedures no longer complete, then all counters | the same statement |

`confirmSupplyMaterials` `{ProcNums, Lines: [{ProcNum, SupplyNum, Quantity, Lot: Auto | None | {SupplyLotNum} | {LotNumber, DateExpiry}}], ReasonImplantWithoutLot}` is
`ConfirmMaterials` with `ResolveAutoLines` (`InventoryTracking.cs:281-498`), under a lock for each procedure and each supply:

1. A procedure that is not complete now is skipped and named in the answer. A changed procedure that does not await needs `ProcCompleteEditMisc` for its date.
2. For each supply and lot, wanted minus held (from the ledger): above 0 a Use row at the supply's price; below, a Restore row at the cost it was used at, "Materials corrected".
   `Auto` lots: what is held stays in its lots, more is taken from the lot that expires first (dated lots, then undated, then stock without a lot); less gives back stock without a
   lot first, then the lot that expires last.
3. A new implant use without a lot and without a reason: 422, nothing written:
   "The lot number of an implant is recorded with the procedure. Please enter the lot number from the package of <supply>."
4. A lot tracked supply taken from a lot that holds less: the missing quantity moves in first from stock without a lot, as far as there is some (two Adjust rows).
5. Ledger rows, counters, the statuses read again (a procedure reopened meanwhile gets its rows back and is named), the pending rows last, the log lines.

**A lot typed from the package is made here**, with the confirmation, not when it is typed: today Cancel leaves an empty lot. **A second confirmation at the same moment** (two
workstations, one procedure) deducts twice today (bug 24): under the lock the second finds what is held and writes nothing. **One rule to add to the service:**
`on_proc_set_complete` adds the pending row when it is missing. A completion **sent again** after its materials were confirmed would then ask for them again, and a quantity the
assistant had lowered would come back as the default. It must add the row only when this call changed the status, or when the procedure holds nothing (Use and Restore rows sum to
0).

### 4.13 Receiving, adjusting, counting

- **Receive, Post** → `receiveSupplies`: works with tracking on or off; "An order item was deleted by another user."; a lot tracked item needs its lot
  ("Please enter the lot number of <supply>."); more than ordered is the program's question. Rows and counters, then dates and the log line, whose failure is not the call's.
- **Adjust** → `adjustSupplyStock`, with tracking on **or off**; the lot is never required ("(no lot)" is a choice). **On Hand typed** (tracking off) → `setSupplyOnHand`
  `{LevelOnHand}`: the difference from the ledger's sum, "On hand edited".
- **Lot corrected** → `updateSupplyLot`; a number that is another lot's of the supply is refused (bug 25).
- **Count** → `saveSupplyCountLine` `{SupplyCountNum, SupplyNum, Lot, QtyCounted, IsAdded}`: makes the open count with its first line; `IsAdded` adds to the quantity in the
  statement, so that two scanners both count; the snapshot is taken by the API. `deleteSupplyCountLine`, `postSupplyCount` (the reason is **required**), `resumeSupplyCount`,
  `discardSupplyCount` (**no** reason is asked). The states, the reopening after a failed post and its 5 minutes stay as designed ([2.7](inventory-tracking.md)): they are written
  for tables that roll nothing back, and are the API's inside. The messages:
  "The stock count was posted or discarded by another user, or is being posted. This line was not saved.",
  "The stock count is being posted, or its post did not finish. Open Supply Inventory to resume it.", "Nothing is counted yet.", "A reason is required.",
  "Please enter a quantity of 0 or more.", "Another user removed this line at the same moment. Count it again."
- **Default materials** → `replaceSupplyProcCodes` `{CodeNum, Items}`, whole for a code; an empty list only as `[]`.

## 5. Operations

S served, N specified but not served, X missing. The specification at `682c7be`; **the program is right** unless a bug of section 9 is named. 114 specified (their list and get
included), 5 served, 109 not; 26 missing.

### 5.1 Permissions that do not fit

- `TimeAdjustEdit`, `SupplyPurchases`: not in the security tree. Adjustments: 3.3.3. Supplies, their settings, orders, items, receiving, and the reads: `[]`, as the program asks
  nothing (`ManageModule` would refuse the Chart's and Materials used windows).
- `accounts`, `accountingautopays`, `reconciles`: `Setup` and `AccountingEdit` in the specification; the program: `Accounting` to read, `AccountingEdit` without its dates to write (3.1). Its deposit windows read the lists:
  read `[]`.
- `clockevents`: read, create and update `TimecardsEditAll` in the specification. An employee reads and corrects their own card, and with security off anyone reads any: 3.3.3 as
  code, on the server.
- `payperiods`, `timecardrules`: `Setup` **or** `TimecardsEditAll` (Manage Time Cards' own Setup menu).
- `supplycounts`, `supplycountlines`: counting needs nothing; `InventoryAdjust` for Post and Discard only. Adjusting stock with tracking off (`setSupplyOnHand`) needs nothing.
- `suppliers`: right (`SupplierEdit`), but the window also shows and saves **the sign-in to the supplier's website** (`UserName`, `Password`), which the API leaves out: a routed
  save would lose it. Add both to create and update, never to an answer, and `getSupplierSignIn` with `SupplierEdit`. The window hides the password until Show (owner, 2026-12-24), each look a line of `SupplierEdit`,
  `Supplier #<number>: website password shown.`: `showSupplierPassword` writes that line and then answers it; 409 `no_password`, without a line, when none is kept.

### 5.2 Other differences

| Specification | The program |
|---|---|
| `createTransaction` makes an empty transaction, entries follow | one save (4.6). Nothing the program needs may leave a transaction without entries |
| `deleteTransaction` refused for a deposit's or payment's | allowed (4.6) |
| entries single: `createJournalEntry`, `updateJournalEntry`, `deleteJournalEntry` | never one alone: a single change cannot balance. Leave them unserved |
| `createClockEvent` "adds a span by hand" | no such button: a missed punch is entered as an adjustment, or the employee clocks in and the time is corrected. Not needed by the program; leave unserved, so that the punch is the only creator |
| a span must not overlap another (409) | not checked |
| "Corrections are entered in the security log" | every change, 3.4 and 3.5 |
| `calculateClockEventOvertime`: `ClearManual`, both parts together | two buttons; clearing is its own (4.4) |
| `timeadjusts`: `IsAuto` read-only | a user may set it |
| `getClockEventTimecard`: `Worked` "breaks taken out" | breaks are paid; only the adjustment takes out what is over 30 minutes. Its totals must be those of `TimeCardTotals.Calculate` (`DI/TimeCardTotals.cs:60`), which the window shows |
| `adjustSupplyStock`, `receiveSupplies` refused with tracking off; a lot required for a lot tracked supply | neither (4.13) |
| `confirmSupplyMaterials`: no lot given means automatic | "no lot" and "automatic" are two choices (4.12) |
| `postSupplyCount` reason optional, `discardSupplyCount` reason required | the other way round |
| `employees`: `FName` and `LName` required | one of the two |
| lists' `DateReceived` note on items: "setting it here only records the date" | right, and so for the order |

### 5.3 The list

| Operation | State | Notes |
|---|---|---|
| `listAccounts`, `getAccount`, `createAccount`, `updateAccount`, `deleteAccount` | N | 4.7 |
| `listAccountingAutoPays`, `getAccountingAutoPay` | N | reads; the three writes stay unserved for **`saveAccountingSetup`** X |
| `listTransactions`, `getTransaction`, `updateTransaction`, `deleteTransaction` | N | delete: 4.6; `updateTransaction` not needed |
| **`saveTransaction`**, with `getTransactionWhole` as its read | X | 4.6; replaces `createTransaction` and `replaceTransactionEntries` for the program |
| `listJournalEntries`, `getJournalEntry`, `getNextCheckNumber` | N | the highest number made of digits only, plus 1, with its leading zeros; 1001 for none (`DI/JournalEntries.cs:361-414`); it leaves out the transaction being edited: add `TransactionNumExclude` |
| `listTransactionInvoices`, `getTransactionInvoice` | N | the writes are inside `saveTransaction` |
| `listReconciles`, `getReconcile`, `deleteReconcile` | N | **`saveReconcile`** X replaces create, update and `setReconcileEntries` |
| **`setAccountingLockDate`** | X | `SecurityAdmin`; log "Accounting Lock Changed", only when it changed |
| **`runAccountingMaintenanceCheck`** | X | 3.10's two, and transactions that do not balance or have no entries (listed, not fixed) |
| `listEmployees`, `getEmployee`, `createEmployee`, `updateEmployee`, `deleteEmployee` | N | 3.2 |
| **`deleteUnusedEmployees`** | X | 4.5 |
| `listClockEvents`, `getClockEvent`, `getClockEventTimecard`, `updateClockEvent`, `deleteClockEvent`, `calculateClockEventOvertime` | N | 4.3, 4.4 |
| **`punchClockEvent`** | X | 4.1. The front desk's `punchFrontdeskTimeclock` stays deprecated and unserved (owner, 2026-11-29) |
| **`clearClockEventCalculations`** | X | 4.4 |
| `listTimeAdjusts`, `getTimeAdjust`, `createTimeAdjust`, `updateTimeAdjust`, `deleteTimeAdjust` | N | 3.4; **`setPayPeriodNote`** X. A list of adjustments must say which row is a note |
| `listPayPeriods`, `getPayPeriod`, `createPayPeriod`, `updatePayPeriod`, `deletePayPeriod` | N | **`createPayPeriods`**, **`deletePayPeriods`** X |
| `listTimeCardRules`, `getTimeCardRule`, `updateTimeCardRule` (and create, delete of one) | N | **`createTimeCardRules`**, **`deleteTimeCardRules`** X |
| **`runTimeCardMaintenanceCheck`** | X | 3.10's first four |
| `listSuppliers`, `getSupplier`, `createSupplier`, `updateSupplier`, `deleteSupplier` | S, short | 5.1; **`getSupplierSignIn`** X |
| `listSupplies`, `getSupply`, `updateSupply`, `deleteSupply` | N | `updateSupply` for `OrderQty` alone from the grid; delete: 3.7. **`saveSupply`**, **`moveSupplies`**, **`setSupplyOnHand`** X |
| `adjustSupplyStock`, `receiveSupplies` | N | 4.13 |
| `listSupplySettings`, `getSupplySetting` | N | the writes are inside `saveSupply` |
| `listSupplyLedgers`, `getSupplyLedger`, `listSupplyLots`, `getSupplyLot`, `updateSupplyLot` | N | |
| `listSupplyCounts`, `getSupplyCount`, `postSupplyCount`, `discardSupplyCount`, `listSupplyCountLines`, `getSupplyCountLine`, `deleteSupplyCountLine` | N | **`saveSupplyCountLine`**, **`resumeSupplyCount`** X replace the creates and the line's update |
| `listSupplyNeededs`, `getSupplyNeeded`, `createSupplyNeeded`, `updateSupplyNeeded`, `deleteSupplyNeeded` | N | plain |
| `listSupplyOrders`, `getSupplyOrder`, `createSupplyOrder`, `updateSupplyOrder`, `deleteSupplyOrder`, the same five for `supplyorderitems` | N | **`createSupplyOrders`**, **`addSupplyOrderItems`** X; `createSupplyOrderItem` is then not needed |
| `listSupplyProcCodes`, `getSupplyProcCode` | N | **`replaceSupplyProcCodes`** X replaces the three writes |
| `listSupplyProcPendings`, `getSupplyProcPending`, `confirmSupplyMaterials` | N | 4.12 |
| **`repairSupplyStock`** | X | `InventoryAdjust`; answers the four counts |
| **`getReceivablesByMonth`** | X | 5.4 |

### 5.4 The dashboard's A/R graph (`dashboardar`)

`getReceivablesByMonth` `{DateFrom, DateTo, Refresh}` answers `BalTotal` and `InsEst` for each month's last day, from historical aging
(`B/Db Multi Table/DashboardQueries.cs:293-349`: the sum over all guarantors of the four ages, and of the insurance estimate). The API may keep them in the table; **only months
that have ended** (bug 23). `Refresh` is the graph's "refresh your AR reports" (a truncate today, `OpenPmsDentalGraph/Dashboard/FormDashboardEditTab.cs:215`). It belongs with
aging, not with this area's switch.

## 6. Generic or by hand

Generic layer (create, update, delete with If-Match):

| Table | Permission | Required | In use (refusal in 3) | Log | Signal | More |
|---|---|---|---|---|---|---|
| `account` | `Accounting` | `Description` | hook: four places | none | none exists: event only | hook: Splits after a rename; `IsRetainedEarnings` read-only, that account cannot be deleted or retyped |
| `payperiod` | `Setup` or `TimecardsEditAll` | the three dates | none | none | Employees | hook: order of dates, overlap |
| `timecardrule` | the same | one of its six options | none | none | TimeCardRules | times as `HH:MM:SS`, "none" is 00:00:00 |
| `employee` | `Setup` | first or last name | `clockevent`, `timeadjust`, `userod` | none | Employees | `ClockStatus` read-only; hook on delete: 3.2 and `ReportsTo` of others to 0 |
| `supplier` | served | | | | none | the sign-in |
| `supplyneeded` | `[]` | none (a blank description is accepted) | none | none | none | |
| `supplyorderitem` | `[]` | `SupplyOrderNum`, `SupplyNum` | none | none | none | hook: the order's total |

By hand: `transaction` with `journalentry` and `transactioninvoice`, `reconcile`, `accountingautopay`, `clockevent`, `timeadjust`, `supply` with `supplysetting`, `supplyorder`,
`supplyledger`, `supplylot`, the counts, `supplyproccode`, `supplyprocpending`, `dashboardar`.

**Lengths of time.** The service's layer cannot yet say one that is negative or longer than a day (its `docs/core-writes.md`, section 4). `clockevent` (eight columns) and
`timeadjust` (three) need `[-]HHH:MM:SS`; `-01:00:00` in `OTimeHours`, `Rate2Hours`, `Rate3Hours` means "no override" and is a value like any other. Values are cut to whole
seconds, as stored.

## 7. Program side

- **Three areas, not one:** `ApiArea.Accounting`, `ApiArea.TimeClock`, `ApiArea.Supplies`, outside `AreasInThisBuild`; each is switched on when its own list is served.
- **Routing in the business classes:** `Accounts`, `Employees`, `PayPeriods`, `TimeCardRules`, `Suppliers`, `SupplyNeededs`, `SupplyOrderItems`, `SupplySettings` through `ApiRows`;
  `ClockEvents.ClockIn`, `ClockOut`, `TimeCardRules.CalculateDailyOvertime`, `CalculateWeeklyOvertime`, `ClearAuto`, `ClearManual`, and the public methods of `InventoryTracking`
  (3.8) one call each: their windows do not change. `Transactions.*`, `JournalEntries.*`, `Reconciles.*`, `ClockEvents.Insert`, `SupplyLedgers.*` and `SupplyLots.GetOrInsert` throw
  when routed.
- **`Employees.UpdateChanged(..., doInvalidate)`** after a punch goes: the API wrote the status.
- **Windows that change:**

| Window | Change |
|---|---|
| `MM/ControlManage.cs`, `Frm/FrmChildCareMap.xaml.cs` | one call for a punch, its answer shown; 4.2's file and sender; no fixed waits |
| `F/FormJournal.cs`, `F/FormTransactionEdit.cs` | nothing is stored until Save; the invoice is held in the window; Cancel leaves no trace |
| `F/FormReconciles.cs`, `F/FormReconcileEdit.cs` | the same; Locked saves nothing by itself |
| `F/FormSupplies.cs` | no renumbering while the list fills; Add, Up, Down one call each |
| `F/FormMaterialsUsed.cs` | a lot typed is part of the confirmation; the skipped procedures come from the answer |
| `F/FormEmployeeSelect.cs`, `F/FormPayPeriodManager.cs`, `F/FormTimeCardSetup.cs`, `F/FormTimeCardRuleEdit.cs` | many rows in one call; refusals shown |
| `F/FormTimeCard.cs` | the note through `setPayPeriodNote`, only when it changed |

- **Reads that write:** the supplies list (3.7), the dashboard's A/R graph (5.4). No other.
- **On a timer or at start-up:** nothing today; the late punches' sender is new. `F/FormTimeCard.cs:966` only redraws the breaks.
- **Caches and signals:** `Employees` (with the pay periods), `TimeCardRules`, `AccountingAutoPays`, `Prefs` are sent by the API. Inventory has none by design; the API's `supply.*`
  and `supplyledger.created` events are for other clients.
- **Raw SQL of these tables outside their classes:** `DI/DatabaseMaintenances.cs:4013,4015,6111,6141,10752`, `DI/DatabaseMaintenances.EmployeeSupervisor.cs:30`,
  `InventoryTracking.cs:748` (a database without the inventory tables), and the patient merge.
- **The API away:** Accounting, corrections, setup and orders open for reading and say so at Save, with nothing lost. A count keeps the line on screen as not saved. Materials used
  keeps its rows: the procedures stay on the Awaiting Materials list, so closing it loses only what was typed. Punches: 4.2.

### 7.1 As built

[MA-ROUTE-ACCT](../port-notes/MA-ROUTE-ACCT.md) has every save with its operation and test, what is not routed, and the parity table. Different from the plan above:

- `Transactions.Insert` and `Delete`, `JournalEntries.Insert` and `Update` do not stop when accounting is routed: deposits and payments write their transactions with them until their own area is routed (8.1), and a stop there
  would leave a payment half saved. Every other writer of the three areas that no routed save calls stops and names itself.
- A record that was changed elsewhere is refused; the window does not show what changed. Only a reconcile reads its entries again, because the entry that was taken is known to the API by its number alone.
- The files of waiting punches are the Windows user's, not beside the captures: 4.2 says so now.
- Deposits' and payments' `Origin` (8.1) is not used: accounting is switched on with them.

## 8. Ties to other areas

| Tie | What to do |
|---|---|
| **Deposits and payments (M-J)** write `transaction` and `journalentry` | below |
| Procedures and appointments (M-B, M-D) write `supplyprocpending`, `supplyledger`, `supply.LevelOnHand`, `supplylot.QtyOnHand` | served in the API (4.12). While M-B, M-D and M-E are on and Supplies is not, the program still confirms materials by itself: two writers of the ledger for a while. It is safe: rows are only added, each counter is the sum of the rows in one statement, and the restore checks what is held. Recommended all the same: **switch Supplies on in the release of M-B, M-D and M-E or before it**, since it depends on nothing else |
| `appointment.Assistant`, `schedule`, `scheduleop` at an employee's delete (M-D) | the API writes them in `deleteEmployee` from the first day (schedules are served) |
| `userod.EmployeeNum` (M-K) | only read, for the delete and for "own" |
| `certemployee` (M-A, served) | an employee's certifications stay when the employee is deleted, as today |
| `forksetting` (M-A) | `updateProgramSettings` turns tracking on and grants `InventoryAdjust` already |
| preferences of time clock and accounting | named in 3.6, 4.5, 4.8 and 3.1; those a save here writes go with it, the rest with M-K |
| `definition`: `TimeCardAdjTypes`, `EmployeeTitles`, `SupplyCats`, `PaymentTypes` (M-A) | read; their in-use checks are M-A's. A payment type in use by `accountingautopay.PayType` is not checked there: M-A's to decide |
| `childroomlog` and the four other daycare tables | **in no track's list**: `DirectWriters.tsv` marks them as a removed feature's, but their windows open when preference `ChildDaycare` is on (`MM/ControlManage.cs:601`), which no window sets. A practice's database does not have them (`SchemaVerifier.ArrayHqOnlyTables`: Open Dental's own only), so there is nothing to move |
| Patient merge | the API moves `supplyledger.PatNum` and `supplyprocpending.PatNum` already |
| Workflow alerts for low stock and expiry | the API raises them already, from these tables |

### 8.1 The accounting side of deposits and payments: one operation writes both

The API has one inner function, used by M-J's operations and never called from outside: check, then write the linked transaction. **`createDeposit`, `deleteDeposit`, and M-J's save
and delete of a payment write both sides**; every check of the accounting side runs before the first write of the ledger side.

| Case | Rule today |
|---|---|
| New deposit (`F/FormDepositEdit.cs:921-952`) | when `AccountingSoftware` is this program's own accounting, `AccountingDepositAccounts` and `AccountingIncomeAccount` are set, and the amount is above 0: a transaction with `DepositNum`; entry 1: the account chosen, debit the amount, check number `DEP`, memo `Deposit`; entry 2: the income account, credit, no check number, memo `Deposit`; both dated the deposit's date; each one's Splits is the other's account name |
| Deposit changed | the transaction is not touched, also when the date changes |
| Deposit deleted (871) | its transaction is older than 48 hours: "Not allowed to delete.  This deposit is already attached to an accounting transaction.  You will need to detach it from within the accounting section of the program."; reconciled: "Not allowed to delete.  This deposit is attached to an accounting transaction that has been reconciled.  You will need to detach it from within the accounting section of the program."; else the transaction is deleted, then the deposit |
| New payment (`DI/Payments.cs:863-899`) | when there is any `accountingautopay` and `AccountingCashIncomeAccount` is set, and the payment's type has a pick list: the account chosen (the first by default), debit the amount, and the cash income account, credit; both `DEP`, memo `Payment - <patient's name>`, the payment's date. A negative amount swaps debit and credit |
| Payment's amount changed (`ValidateLinkedEntries`, 774) | transaction older than 48 hours: "Not allowed to change amount that is more than 48 hours old.  This payment is already attached to an accounting transaction.  You will need to detach it from within the accounting section of the program."; reconciled: "Not allowed to change amount.  This payment is attached to an accounting transaction that has been reconciled.  You will need to detach it from within the accounting section of the program."; not two entries of the old amount: "Not able to automatically make changes in the accounting section to match the change made here.  You will need to detach it from within the accounting section."; no asset account: "Could not locate linked transaction.  You will need to detach it manually from within the accounting section of the program."; more than two entries: "Not able to automatically change the amount in the accounting section to match the change made here.  You will need to detach it from within the accounting section." Else both entries get the new amount |
| Its type changed to one with other accounts | the asset entry gets the new account; to one without: the transaction is deleted. Both refused when an entry is on a locked reconcile: "Not allowed to change a transaction that is attached to a locked accounting reconcile." |
| Its date changed | the entries keep their date |
| Payment deleted (`F/FormPayment.cs:4469`) | as a deposit, with "payment" for "deposit" |

**The lock date** (owner, 2026-12-23), before any write of either side, "Locked by Administrator.", and before the refusals above:

| Case | Looked at |
|---|---|
| new deposit | the deposit's date, when it makes a transaction; not for a deposit of 0, without deposit accounts, or with QuickBooks or QuickBooks Online as `AccountingSoftware` (their books have their own closing date). Print, PDF and E-mail of a new deposit store it, so they are refused too |
| deposit changed | nothing: its transaction stays as it is |
| deposit or payment deleted | the dates of its transaction's entries |
| new payment with an account, or an old one that gets its first | the payment's date |
| payment's amount or account changed, or its type to one without an account | the dates of its transaction's entries |
| anything else of a payment (note, date, splits), an income transfer, a payment whose type has no account | nothing |
| the void of a payment that has an accounting transaction | none: it makes the opposite transaction on the day of the void ([api-ledger.md](api-ledger.md), 4.2; owner, 2026-12-23: "Yes, make it") |
| refunds, repeating charges, payment plans, insurance payments, transfers made by the program, and the void of a payment without one | nothing: they make no accounting transaction |
| a transaction edited or deleted in Accounting | 3.1.1 |

None of them writes an accounting log line. Match the entries by what they are (the asset account's, and the other), not by their amount (the program does so only at an old amount of 0, bug 22). **Until M-J has moved:**
Accounting may be switched on before it only if the program's deposit and payment windows call the API for the linked transaction after their own save: `saveTransaction` and
`deleteTransaction` then take `Origin: Deposit | Payment`, which checks that area's permission instead of `Accounting...`. Recommended: **switch Accounting on in M-J's release**,
and spare that.

## 9. Bugs found

Each says where it is and the rule proposed. *Program*: in a window or a calculation. *API*: only in saving code the operation replaces. **Fixed** is in the program, with a test, and says what the program
does now, which the API keeps ([port note BUGS-TIME](../port-notes/BUGS-TIME.md)); **In the API** is still wrong in the program, and the rule is what the operation must do. Line numbers are those of before the
fixes. Nothing recalculates stored time cards: 1 to 4 and 27 take effect at the next Calc Daily or Calc Weekly.

**Pay**

1. `DI/TimeCardRules.cs:616-618,711`: Rate 2 of the day's **third** work span and later includes the spans between: the running total is set back only at the day's first span.
   After 17:00, spans 8:00 to 12:00, 13:00 to 17:30, 18:00 to 19:00: 0:00, 0:30, **1:30**; the day has 1:30 and gets 2:00. *Program.* Rule: each span gets its own.
   **Fixed.** A span's Rate 2 and Rate 3 hours are its own, less exactly the unpaid break time that falls in them (`UnpaidBreakTime`): only with the option on, and only once the day's breaks are over 31 minutes
   (T6), the last minutes of the break that goes over 30 and all of every break after it. One rule for bugs 1, 2, 3 and 27.
2. `DI/TimeCardRules.cs:640`: Rate 2 **before** a time: the test for the break is the wrong way round (compare 679): a long break inside the span is not taken off, one of another
   span is. Before 6:00, a span 4:00 to 12:00, a break 5:00 to 5:50: 2:00, should be 1:40. *Program.*
   **Fixed**, by the rule of 1.
3. Same, 594-605, 625-657, 664-692: Rate 2 and Rate 3 are lowered by breaks over 30 minutes also with "Calc Daily button makes adjustments if breaks over 30 minutes." **off**,
   against the note at 582. Saturday, 8:00 worked, a 50 minute break, option off: 8:00 paid, of which only 7:40 at Rate 3. *Program.* Rule: only with the option on.
   **Fixed**, by the rule of 1.
4. Same, 1161-1175 with 944-998: **overtime entered by hand is counted again by Calc Weekly**. An "Overtime Adjustment" of 5:00 (regular -5:00, overtime +5:00) in a week of 46:00:
   the week's total is 41:00, but the overtime found is 6:00 and not 1:00: 11:00 overtime and 35:00 regular are paid, instead of 6:00 and 40:00. *Program.* Rule: `OTimeHours` of an
   adjustment is no part of the week's hours, as in step 3 of T11.
   **Fixed.** `OTimeHours` of an adjustment adds nothing to the week's hours; its negative `RegHours` takes them away. The check "Clock events for employee total a negative number of hours for a clinic." still
   counts them back in, so overtime entered by hand under a clinic where the employee did not work that week is not refused, as before.
5. `DI/ClockEvents.cs:834` (`<` for `<=`): when a pay period ends on the day a week starts (a two week period Monday to Sunday, weeks from Sunday), its last day is counted in the
   week before, and the shares of the rates are wrong. 45 hours at rate 1 in the last week, 5 at Rate 3 on the last Sunday: rate 1 40.5 + 4.5 overtime and Rate 3 4.5 + 0.5, instead
   of 40 + 5 and 5. Only Manage Time Cards and the exports. *Program.*
   **Fixed.** A week that starts on the period's last day is a week (`WeekStartHelper`).
6. `F/FormTimeCardRuleEdit.cs:39-46,203-206`: a rule whose employee is not in the list (hidden, or of another clinic) opens with "All Employees" chosen, and Save makes it
   **everyone's rule**. *Program.* Rule: the employee is added to the list.
   **Fixed.** The rule's own employee is in the list ("(hidden)" beside the name of a hidden one). For a rule of a deleted employee nobody is chosen, and Save says "Please select an employee.".
7. `DI/DatabaseMaintenances.cs:10752`: maintenance turns a rule of a deleted employee into a rule for all. *Program and API.* Rule: delete the rule.
   **Fixed.** The check deletes the rule: "Time card rules removed due to invalid employee number: ".
8. `F/FormClockEventEdit.cs:476`: the check that adjustments fit the time looks whether Regular is **blank**. It is blank when regular time is exactly 0, so a span that is overtime
   whole (a second shift past the daily limit) cannot be saved, not even its note: "Overtime and adjustments cannot exceed the total time."; and a negative regular time is
   accepted. *Program and API.* Rule: refused below 0.
   **Fixed.** What is refused is overtime typed that is more than the time clocked with the adjustment typed. The automatic hours never refuse a save: they are those of the last Calc Daily, and the times may
   be corrected after it.
9. Hours typed: `DI/ClockEvents.cs:515` tests the minutes before it reads them, so `8:75` is 9:15 (adjustments, Rate 2 and 3); `F/FormClockEventEdit.cs:273-321,516-521`: a Rate 2
   or Rate 3 text that cannot be read is dropped without a message, and what was typed before it is saved. *Program.*
   **Fixed.** Minutes and seconds are 0 to 59, else the hours are refused. Rate 2 or Rate 3 that cannot be read, or is below 0: "Please enter valid Rate 2 hours." (or 3), and nothing is saved.

**Time clock, other**

10. `DI/PayPeriods.cs:165-177`: a new pay period that lies wholly **inside** an existing one is not seen as overlapping. *Program and API.* Rule: any day in common.
    **Fixed.**
11. `F/FormTimeCardSetup.cs:136`: a clock event on the period's **last day** is not found (its end is compared with midnight), so the period can be deleted. *Program and API.*
    **Fixed.** A clock event belongs to the period its first time's date is in, both ends included (`PayPeriods.IsAnyEventOnlyInSelected`).
12. No signal, so other computers keep the old list until something else sends Employees (any punch does): pay periods after Generate Many and Delete Selected (`F/FormTimeCardSetup.cs:186,250`), employees after
    Delete All (`F/FormEmployeeSelect.cs:165`). *API*: every write signals Employees.
    **In the API.**
13. `DI/ClockEvents.cs:112-122`: a break without its return, or over midnight, gives two lines ("... did not clock in from break." and "the employee did not clock out.");
    `DI/TimeCardRules.cs:192-199`: an unfinished break is also "One break spans multiple days." *Program.* Rule: one line each.
    **Fixed.**
14. Small ones in windows, *Program*: from Manage Time Cards, a time card of the **first** pay period opens on today's (`F/FormTimeCard.cs:115`: 0 is taken for "not set"); Calc
    Weekly on a time card with rules that contradict each other ends in an unhandled error (712, outside the `try`); Delete on a new supplier goes on to ask "Delete?"
    (`F/FormSupplierEdit.cs:35`, no `return`).
    **Fixed**, all three; Calc Weekly shows the rules' error.
15. `DI/ClockEvents.cs:291-388`: two punches at once from two computers make two open spans. And the earliest clock-in time is compared with **this computer's** clock (295),
    although the server's counts. *API.*
    **In the API.**
16. `DI/ClockEvents.cs:229`: a whole row is written by Edit Clock Event and by both calculations: a clock-out made while the window is open is lost at Save. *API*: If-Match, and
    the calculations write only their columns.
    **In the API.**

**Accounting**

17. `F/FormTransactionEdit.cs:792-803`: with no entries (all deleted in the grid) "0.00" equals "0.00" and the transaction is saved without entries: no journal shows it again.
    *Program and API.* Rule: two entries at least.
    **Fixed.** Fewer than two: "A transaction needs at least two entries. To remove it, use Delete.".
18. Locked reconciles are not safe: `DI/Transactions.cs:104-112` looks at the **first** entry's reconcile only, so a transaction whose other entry is on a locked one can be
    deleted; and changing a payment's type to one with another account rewrites the entry on a locked reconcile (`DI/Payments.cs:790`: tested only when the new type has no
    account). *Program* (the check) *and API.* Rule: any entry on a locked reconcile refuses both.
    **Fixed.** Any entry counts, and a payment's change of account is refused with the message for a payment type without one (8.1).
19. `DI/JournalEntries.cs:313-326`: saving a reconcile sets `ReconcileNum` 0 on every unticked entry **by its number alone**: with two reconciles of an account open, entries the
    other took, also a locked one's, are freed. And ticking Locked saves the entries at once (`F/FormReconcileEdit.cs:160`), which Cancel does not take back. *API.*
    **In the API.**
20. `DI/Accounts.cs:145-159`: after a rename the Splits text has one blank and a last line break where the save writes two and none; and when the account is twice in a transaction,
    the text repeats itself (the join doubles the rows), and that account's own entries are not updated. *API*: the save's function.
    **In the API.**
21. Accounts have no refresh signal: another computer's lists (deposits, payments) show old names until its Accounting window opens. `DI/AccountingAutoPays.cs:129`: the pick lists
    are all deleted, then inserted; a stop leaves none. *API.*
    **In the API**, and once accounting is saved through it the program reads the accounts again at its events `account.*` (`AccountingEvents`).
22. `DI/Payments.cs:917-928`: a linked payment set to 0.00 (a declined card) and then to an amount again: both entries match 0, so one entry gets the debit **and** the credit, the
    other nothing. *Program* until M-J moves. Also `F/FormTransactionEdit.cs:440,470`: an invoice attached or detached is stored or deleted at once, and Cancel does not bring it
    back. *API.*
    **Fixed**, the payment: at an old amount of 0 the asset account's entry is the debit and the other the credit, and a negative new amount swaps them. A transaction whose entries this bug has already merged
    is refused with "Not able to automatically make changes in the accounting section ...". The invoice: **in the API.**
23. `OpenPmsDentalGraph/Cache/DashboardCacheAR.cs:9` with `B/Db Multi Table/DashboardQueries.cs:311-339`: the running month is computed the first time someone opens the graph,
    stored as the month's end, and never again: the graph shows that day's receivables for the month for good. *Program.* Rule: the running month is not stored.
    **Fixed.** Only months that have ended are stored; a stored row of a month that has not is deleted when it is met.

**Supplies**

24. `InventoryTracking.cs:292-378`: the same procedure's materials confirmed on two workstations at the same moment are deducted twice: both read the ledger before either writes.
    *API* (4.12).
    **In the API.**
25. `DI/SupplyLots.cs:89`: a lot can be given the number of another lot of the supply; later receipts then find the first of the two. The log line has only the new number. *API*:
    refused, with "This supply already has a lot with this number."; the log line gets the old values.
    **In the API.**
26. `DI/Employees.cs:221-224`: the employee is deleted before their rules, and those who reported to them keep the number. *API*: rules first, `ReportsTo` 0, the employee last.
    **In the API.**

**Found while fixing them**

27. `DI/TimeCardRules.cs:594-605`: Rate 3 counted the 30 minutes for each span, so breaks in two spans of a weekend day were taken off the pay but not off Rate 3: 8:00 to 12:00 and 12:30 to 16:30 with a 25
    minute break in each has 7:40 paid and 8:00 at Rate 3, and rate 1 was -0:20. *Program.*
    **Fixed**, by the rule of 1.
28. `F/FormTimeCardSetup.cs:110`: Time Card Setup stopped with an error while a rule of a deleted employee was there (bug 26 can leave one). *Program.*
    **Fixed.** The rule shows as "(deleted employee)".
29. `F/FormTimeCardManage.cs:304`: the printed time card cut the week of January 1 in two, with a total for each half, where the screen and Calc Weekly have one week. *Program.*
    **Fixed.**
30. `F/FormClockEventEdit.cs`, `F/FormTimeAdjustEdit.cs`: the windows show hours without seconds (or with two decimals) and saved what they showed: a note added to an adjustment of 2:13:40 made it 2:13:00.
    *Program and API.* Rule: only what the user changed is written.
    **Fixed.** Hours whose text is still what the window shows for the stored ones stay as they are (`TypedHours.KeepIfUnchanged`).

**Found while routing** ([MA-ROUTE-ACCT](../port-notes/MA-ROUTE-ACCT.md)); all of them only in saving code that the operations replace

31. `employee.ClockStatus` is stored in the language of the computer that writes it (`DI/Employees.cs:66-80`), and `Frm/FrmChildCareMap.xaml.cs` compares it with "Working": with another language a teacher who is
    clocked in shows as not. *API*: the English words.
    **In the API.**
32. `F/FormMaterialsUsed.cs`: a lot typed from the package is stored when it is typed, so Cancel leaves an empty lot. *API*: the lot is made with the confirmation.
    **In the API.**
33. `F/FormJournal.cs:222`, `F/FormReconciles.cs:72`: a new transaction or reconcile is stored, empty, when its window opens; one whose program ends then stays, and no journal shows it. *API*: nothing before Save.
    **In the API.**
34. `F/FormQuickBooksSetup.cs`: a name with a comma is stored in a list that commas separate, and is read as two. *API*: refused.
    **In the API.**
35. `F/FormAccounting.cs`, Lock: "Accounting Lock Changed" is logged also when the date is the same. *API*: only a change.
    **In the API.**

**Found when the API's time clock was compared** (service `527b3abb`)

36. `DI/ClockEvents.cs`, `ClockIn`: back from a break at another place (home or office), after a correction of the time card had clocked the employee out during the break: the break ended, then "Already clocked out" was shown, and nobody
    was clocked in. *Program.*
    **Fixed:** they are clocked in at the new place.
37. `DI/TimeCardRules.cs`, `CalculateWeeklyOvertime`: when more hours were taken off by hand in a clinic than were worked there, Calc Weekly stopped with an error after it had deleted the period's automatic overtime. *Program.*
    **Fixed:** everything is worked out before anything is deleted.
38. `DI/DatabaseMaintenances.cs`, `TablesWithClinicNumNegative`: clock events and time adjustments were not looked at. *Program.*
    **Fixed.**
39. `F/FormClockEventEdit.cs`: no clock event has both Rate 2 and Rate 3 hours, so typing one sets the other to 0. When the box with that 0 was emptied before Save, the other rate was stored as "none entered", and its automatic hours counted
    beside those typed: 1:00 at Rate 2 and a whole Saturday at Rate 3. *Program.*
    **Fixed** (`TypedHours.KeepOneRate`): the other rate is stored as 0. The window never stores two rates above 0, which `updateClockEvent` refuses.
40. `B/Db Multi Table/InventoryTracking.cs`, `ReopenAfterFailedPost`: when posting a stock count stopped after its ledger rows and before the numbers on hand were set, the count was opened again without setting them. Its lines
    showed no difference any more, so posting again wrote nothing, and the old number stayed until the supply's next movement or a repair. *Program and API.*
    **Fixed.** Opening the count again sets `LevelOnHand` and `QtyOnHand` of the supplies and lots of its lines, and of the rows the post wrote for them, to the sums of the ledger. Doing it again changes nothing; if it fails, the
    count stays Posting and is resumed later. In the API: the same when it opens a count again.

**Found when the API's accounting was compared** (service `9cc367a98`)

41. `F/FormTransactionEdit.cs`, `F/FormReconcileEdit.cs`: an empty date box is no error to the box, so a transaction or reconcile was stored on 1/1/0001. No journal or report shows such a transaction. *Program and API.*
    **Fixed:** "Please enter a date.".
42. `F/FormTransactionEdit.cs`: the window of an entry asks for one amount, but a transaction of 0.00 has two entries without one. When others were added to them, or when a payment had merged two entries (22), the transaction was stored with an entry that has no amount or
    both. *Program and API.*
    **Fixed** (`JournalEntries.GetAmountError`): "One amount must be filled in." or "Only one amount can be filled in.", as in the window of the entry. A transaction of 0.00 is saved as before.

## 10. Questions the owner answered

All as recommended (owner, 2026-12-23; [owner-questions.md](../decisions/owner-questions.md#card-payments-time-cards-accounting-and-screenings-2026-12-23)).

1. **Log every change of a time card?** Yes: 3.4, 3.5. Built.
2. **The accounting lock and automatic transactions.** Refused: 3.1.1, 8.1. Built.
3. **The pay period's note.** The same right as the card's rows, and logged: 3.3.3, 3.4. Built.
4. **Reconciles and the chart of accounts.** Accounting Edit, also for the accounting setup: 3.1. Built.
5. **Times from a computer without a connection.** Accepted as made, and marked in the Audit Trail: 4.2. With the API.

Decided here: no rounding is added; overlapping spans are not refused; daylight saving stays as it is; exports stay the program's; accounting switches on with M-J, supplies with or
before M-B, the time clock by itself.

## 11. Tests to keep or add

- **Keep:** `UnitTests/UnitTests/TimeCardRulesTests.cs` (16 cases), `ClockEventsTests.cs`, `tests/M2EMPTests`, `tests/BTIMETests`, `tests/AccountingTests`, `tests/InventoryTests`
  (its two workstation, failure and count tests are the service's list too), `tests/Helper32Tests/QuickBooks`, `tests/VendorDirectTests/Qbo`.
- **Golden cases for pay, both sides.** One file of time cards and rules with the expected columns, run through the program's calculation and the service's: every example of 3.3
  and of bugs 1 to 5; each rule alone and together; breaks of 30:59, 31:00, 31:01; a week over two periods; two clinics with a negative adjustment; the change of the year; weeks
  from each day; both days the clock changes; three spans a day; an exempt employee with old automatic overtime; seconds.
- **Punch:** two at once from two clients (one row); a lost answer sent again after a minute, and after three days; an outage of an hour with four punches of two employees on two
  computers, sent in the wrong order; the program killed with files waiting; a file with a time ahead, and one before the last stored; the answer's time under load.
- **3.3.3 as a table:** each of the three preferences, own card and another's, each permission, both sides.
- **Accounting:** a property test: any accepted save leaves debits equal to credits, for the transaction and for the whole table; a stop after each statement; every row of 8.1,
  with and without locked and unlocked reconciles; the lock date on both dates; a rename against the save's Splits.
- **Supplies:** a completion sent again after the materials were confirmed with a lower quantity; a confirmation and a reopening at the same moment; both writers for a while (the
  program's confirmation, the API's restore) against one database; the counters equal the ledger's sums after each.
- **Program:** with an area on, every writer above goes through the API or stops (the write guard); opening a list writes nothing; Cancel on a new transaction and a new reconcile
  writes nothing.
