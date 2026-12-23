# Port note: ANS-TIME, the owner's answers on time cards and accounting

What the owner answered on 2026-12-23 ([decision](../decisions/owner-questions.md#card-payments-time-cards-accounting-and-screenings-2026-12-23)) to the questions of
[api-accounting-time-supplies.md](../specs/api-accounting-time-supplies.md), section 10, built in the program. The API builds the same from that document. No schema change, no change to a window's layout.

| Answer | What the program does now | Where |
|---|---|---|
| 1 **Every change of a time card is logged** | Edit Clock Event and Edit Time Adjustment: one line with the old and new value of each field that changed, none when nothing did. Delete: what the row held. Clear Manual: one line for each employee with what it cleared | `TimeCardLog.cs`, `FormClockEventEdit.cs`, `FormTimeAdjustEdit.cs`, `TimeCardRules.cs` |
| 2 **The accounting lock** holds for the transactions the program makes for deposits and payments | "Locked by Administrator." before anything is written | `Transactions.cs`, `Payments.cs`, `FormDepositEdit.cs`, `FormPayment.cs`, `FormTransactionEdit.cs` (invoices) |
| 3 **The pay period's note** needs the right to change the card, and is logged | The box is read only without it | `TimeCardAccess.cs`, `TimeAdjusts.cs`, `FormTimeCard.cs` |
| 4 **Accounting Edit** for reconciles, the chart of accounts and accounting's Setup menu | Asked before the window opens (a reconcile opens to be read) and again at the save | `AccountingAccess.cs`, `FormReconciles.cs`, `FormReconcileEdit.cs`, `FormAccounting.cs`, `FrmAccountEdit.xaml.cs`, `FormAccountingSetup.cs`, `FormQuickBooksSetup.cs`, `FormQuickBooksOnlineSetup.cs` |
| 5 **A punch made while the API is away** counts as made, marked in the Audit Trail | Comes with the API: section 4.2 has the rule | |

## The Audit Trail

The lines are under the permissions the lines of before had: a clock event under Edit All Time Cards (`TimecardsEditAll`) or, deleted, `TimecardDeleteEntry`; an adjustment, the pay period's note and Clear Manual under `TimeAdjustEdit`; protected
leave under `ProtectedLeaveAdjustmentEdit`. The time card has no Audit Trail button: they are found in the Audit Trail window by permission. Each line carries the row's number as its key, so such a button can be made from them.

Employees are named by number, and a note is said to have changed, never quoted: the lines about adjustments had the employee's name before, and those about protected leave the note's text too. Old lines stay as they were written.

Edit Clock Event writes the whole row, so its line compares with what the row holds at the save: a clock-out made while the window was open and lost by the save (bug 16, the API's) is in the line.

The automatic hours that Calc Daily writes are not logged: they follow from the times, the rules and the entries by hand.

## The lock, caller by caller

| Caller | In the locked time |
|---|---|
| New deposit that makes a transaction (also by Print, PDF, E-mail) | refused, by the deposit's date |
| New deposit of 0, without deposit accounts, or with QuickBooks or QuickBooks Online | saved: it makes no transaction here |
| Deposit changed | saved: its transaction is not touched |
| Deposit or payment deleted | refused when its transaction is in the locked time |
| New payment with an account | refused, by the payment's date |
| Payment's amount or account changed | refused when its transaction is in the locked time |
| Payment's note, date or splits; an income transfer; a payment type without an account | saved |
| Voids, refunds, repeating charges, payment plans, insurance payments | saved: they make no accounting transaction |
| Transactions in Accounting | as before, and the invoice too, which is stored at once |

The refusal comes before "more than 48 hours old" and "has been reconciled", whose advice (detach it in accounting) cannot be followed in the locked time.

## Tests

`tests/FB2Tests/TimeCardAndAccountingRightsTests.cs` (10, the windows, with and without each right), `tests/BPAYTests/AccountingLockDbTests.cs` (6, the deposit and payment windows), and the texts by themselves in
`tests/BTIMETests/TimeCardPartsTests.cs` and `tests/M2EMPTests/FutureClockOutTests.cs`. On the code before, 9 of the 10 and 4 of the 6 failed; the other three pin what must not change (a note nobody changed, a deposit and a payment without a
transaction).

The gate (full build with analyzers, then the suites), on this branch:

| Suite | Passed | Skipped | Failed |
|---|---|---|---|
| AccountingTests | 34 | 0 | 0 |
| BACCTTests | 50 | 0 | 0 |
| BDBMTests | 30 | 0 | 0 |
| BPAYTests | 124 | 0 | 0 |
| BTIMETests | 60 | 0 | 0 |
| DbGrantsTests | 2 | 1 | 0 |
| FB2Tests | 431 | 2 | 0 |
| FormatParityTests | 21 | 0 | 0 |
| InventoryTests | 87 | 0 | 0 |
| M2EMPTests | 35 | 0 | 0 |
| MaintenanceTests | 127 | 0 | 0 |
| MiddleTierHostTests | 22 | 0 | 0 |
| MiddleTierMockTests | 152 | 0 | 0 |
| NoHqTests | 147 | 0 | 0 |
| OpenPmsApiTests | 2066 | 24 | 0 |
| ProjectFileTests | 171 | 1 | 0 |
| RegistryTests | 53 | 0 | 0 |
| UiRefreshTests | 476 | 119 | 0 |
| UnitTests | 1722 | 3 | 0 |
| WindowChecksTests | 31 | 48 | 0 |

The first run failed 4 tests of `AccountingTests`: their scratch databases had no `AccountingLockDate` row, which every practice's database has (`db/init/new-database.sql`), and `Transactions.Delete` now reads it. The rows were added to the tests'
databases, and that suite's count is from the full build and run after it.

## Proposed release notes

- **Time cards: every change is in the Audit Trail**, with the old and new times and hours, whose card it is (by employee number) and who changed it. Clear Manual Adjusts leaves a line with what it cleared. That a note changed is logged, not what
  it says.
- **Accounting lock date:** a deposit or payment that would make, change or delete an accounting transaction on or before the lock date is refused with "Locked by Administrator.". Give it a later date, or have an administrator move the lock date.
  Deposits and payments that make no accounting transaction are not affected.
- **Permissions staff now need** (Setup, Security):
  - **Accounting Edit Entry**, for whoever adds, changes, locks, unlocks or deletes a reconcile, adds, changes or deletes an account in the chart of accounts, or uses Accounting's Setup menu (also QuickBooks). Accounting alone was enough before; it
    still opens all of it to read. The date limit of Accounting Edit Entry and the lock date do not matter for these.
  - **Edit All Time Cards**, to change the note of another employee's pay period. One's own note can be changed when one's own time card can be.
