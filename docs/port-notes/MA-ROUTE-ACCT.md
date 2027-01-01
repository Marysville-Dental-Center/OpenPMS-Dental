# Port note: MA-ROUTE-ACCT, the time clock, supplies and accounting through the OpenPMS API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Design: [api-accounting-time-supplies.md](../specs/api-accounting-time-supplies.md) (7.1 says how it was built), part of the [migration plan](../specs/api-migration.md); rows go through the [adapter](API-ROWS.md). A
feature of the fork's own. Specification: OpenPMS-Dental-API `7e03c22`; since then `303ada7`.
**When this was built, for 1.0, the program stayed as it was:** `ApiArea.TimeClock`, `ApiArea.Supplies` and `ApiArea.Accounting` were not in `ApiRouting.AreasInThisBuild`, so every save below still ran the program's own code. They are three areas, each
switched on by itself: the time clock whenever it is served, supplies with procedures or before them, accounting together with deposits and payments.

Routed, a save makes no direct write of these tables, signals nothing and writes no log line. A refusal is shown in the API's or the program's words, nothing is saved, and the window stays open. What was changed elsewhere since
the window loaded it is refused, not overwritten.

**All three are served**, the time clock since `527b3abb`, supplies and accounting at `9cc367a98`, and the service's code was read against the program's, operation by operation, on 2026-12-25 ([below](#read-in-the-service)). It was read, not run; the tests use the stand-in.

## Tables and saves

DI/ is `OpenPmsDentalBusiness/Data Interface/`, F/ `OpenPmsDental/Forms/`, Frm/ `WpfControlsOD/Frms/`, MM/ `OpenPmsDental/Main Modules/`. The code is in `OpenPmsDentalBusiness/Api/TimeClock`, `SuppliesArea` and
`AccountingArea`, on `AreaCalls`, which the chart's `ClinicalCalls` goes through now too. The tests are in `tests/OpenPmsApiTests`: **T** `TimeClockTests`, **S** `SupplySavesTests`, **A** `AccountingSavesTests`;
**W** is `AccountingRoutedWindowTests` in `tests/FB2Tests`.

| Table or save | Method or window routed | Operation | Test |
|---|---|---|---|
| **Time clock** | | | |
| a punch: `clockevent`, `employee.ClockStatus` | MM/ControlManage, Frm/FrmChildCareMap, by `Punches` | `punchClockEvent` | T |
| `clockevent`: a correction, Delete | F/FormClockEventEdit; DI/`ClockEvents.Delete` | `getClockEvent`, `updateClockEvent`, `deleteClockEvent` | T |
| `timeadjust` | DI/`TimeAdjusts`; F/FormTimeAdjustEdit | create, get, update, delete | T |
| the pay period's note | F/FormTimeCard | `setPayPeriodNote` | T |
| Calc Daily, Calc Weekly, Clear Auto, Clear Manual | DI/`TimeCardRules`; F/FormTimeCard, FormTimeCardManage | `calculateClockEventOvertime`, `clearClockEventCalculations` | T |
| `employee`; Delete All | DI/`Employees`; F/FormEmployeeEdit, FormEmployeeSelect | create, get, update, delete; `deleteUnusedEmployees` | T |
| `payperiod`; Generate Many with its settings; Delete Selected | DI/`PayPeriods`; F/FormPayPeriodEdit, FormPayPeriodManager, FormTimeCardSetup | create, get, update, delete; `createPayPeriods`, `deletePayPeriods` | T |
| `timecardrule`; for several employees; Delete Selected | DI/`TimeCardRules`; F/FormTimeCardRuleEdit, FormTimeCardSetup | get, update; `createTimeCardRules`, `deleteTimeCardRules` | T |
| maintenance: `ClockEventInFuture`, `TimeCardRuleEmployeeNumInvalid`, `EmployeeMissingSupervisor`, `PreferenceTimeCardOvertimeFirstDayOfWeek`, and these tables' part of `DatesNoZeros` and `TablesWithClinicNumNegative` | DI/`DatabaseMaintenances`; `WideMaintenance` | `runTimeCardMaintenanceCheck` | T |
| **Supplies** | | | |
| `supply` with `supplysetting`, its opening stock and its place; the quantity to order; Up and Down; Delete | F/FormSupplyEdit, FormSupplies | `saveSupply`, `getSupply`, `getSupplyStock` (the settings, before a change of them), `updateSupply`, `moveSupplies`, `deleteSupply` | S |
| `supplier`, with the sign-in to its website; a look at the password | F/FormSupplierEdit | create, get, update, delete; `showSupplierPassword` | S |
| `supplyneeded` | Frm/FrmSupplyNeededEdit | create, get, update, delete | S |
| `supplyorder`, `supplyorderitem`, the total, the lines in the log | F/FormSupplyOrders, FormSupplyOrderEdit, FormSupplyOrderItemEdit, FormSupplies | `createSupplyOrder`, `createSupplyOrders`, `addSupplyOrderItems`, get, update, delete of each | S |
| receiving, adjusting, on hand, the repair | `InventoryTracking.Receive`, `Adjust`, `SetOnHand`, `Repair` | `receiveSupplies`, `adjustSupplyStock`, `setSupplyOnHand`, `repairSupplyStock` | S |
| materials used, with the lots typed | F/FormMaterialsUsed, FormSupplyProcPendings; `InventoryTracking.ConfirmMaterials` | `confirmSupplyMaterials` | S |
| a stock count | F/FormSupplyCount; `InventoryTracking` | `saveSupplyCountLine`, `getSupplyCountLine`, `deleteSupplyCountLine`, `postSupplyCount`, `resumeSupplyCount`, `discardSupplyCount` | S |
| `supplylot`: number and date | F/FormSupplyStock | get, `updateSupplyLot` | S |
| `supplyproccode`: a code's default materials | F/FormSupplyProcCodes | `replaceSupplyProcCodes` | S |
| maintenance: eight supplies' tables' part of `DatesNoZeros` | `WideMaintenance` | `runSuppliesMaintenanceCheck` | `TasksAlertTests` |
| **Accounting** | | | |
| `transaction` with `journalentry` and `transactioninvoice`; Delete | F/FormJournal, FormTransactionEdit | `getTransactionWhole`, `saveTransaction`, `deleteTransaction` | A, W |
| `reconcile` with the entries it clears; Delete | F/FormReconciles, FormReconcileEdit | `getReconcileWhole`, `saveReconcile`, `deleteReconcile` | A, W |
| `account`, with its name in the Splits of its transactions | DI/`Accounts`; Frm/FrmAccountEdit | create, get, update, delete | A |
| `accountingautopay` and the three preferences of deposits and payments | F/FormAccountingSetup | `getAccountingSetup`, `saveAccountingSetup` | A |
| the five preferences of QuickBooks | F/FormQuickBooksSetup | `saveQuickBooksSetup` | A |
| `AccountingLockDate`, with its line in the log | Frm/FrmAccountingLock | `setAccountingLockDate` | A |
| maintenance: `JournalEntryInvalidAccountNum`, `JournalEntryInvalidTransactionNum`, and these tables' part of `DatesNoZeros` | DI/`DatabaseMaintenances`; `WideMaintenance` | `runAccountingMaintenanceCheck` | A |

## Punches without an answer

A punch is one call, at the server's time. When the API does not answer within 3 seconds, or cannot be reached, the punch is kept in a file of its own, encrypted for the Windows user (DPAPI), in the user's local application
data, with the time it was made; the window says that it waits. The same goes while the session has timed out and no new one could be opened yet. That time is the server's; after the computer slept, and until the server answers again, it is this computer's clock with the last known difference between the two (`ServerNow.GetNowWithoutAsking`). A thread of the program sends what waits every 30 seconds, each employee's oldest first, with the same key, so that none is recorded twice. This is no periodic
work of the practice, which is the API's: it sends again what this computer alone has. A punch that is refused, and not only not sent because nobody could be signed in to the API, is tried for 15 minutes, because another computer's may have to come first; then it is sent once more so that the
API tells those who may correct the time card, and is given up. **Only an answer with the punch's rows, or with `IsGivenUp`, removes its file**; on every other one (the alert could not be stored, for example) it stays. A file of another practice's database, or one that cannot be read, is left alone.

## Not routed

| Part | Written directly | Why |
|---|---|---|
| **The accounting side of deposits and payments** | `transaction` and `journalentry`, by `Payments.AlterLinkedEntries`, the void of a card payment, F/FormPayment (Delete) and F/FormDepositEdit (Save, Delete), through `Transactions.Insert` and `Delete`, `JournalEntries.Insert` and `Update` | the ledger's area: one operation writes both sides (`saveDeposit`, `savePayment`). The border: Edit Transaction detaches a deposit or a payment and attaches a deposit; those themselves are not touched |
| Time Card Setup's options, the time clock's preferences in Security, the texts of the ADP export | `preference` | `savePreferences`, with the other preferences |
| Inventory setup | the settings, and the permission it grants | `updateProgramSettings`, with the setup lists |
| Materials of a procedure that is completed, reopened or deleted (`InventoryTracking.OnProcSetComplete`, `OnProcNoLongerComplete`; `SupplyProcPendings`) | `supplyprocpending`, `supplyledger`, the sums | with procedures ([design, 8](../specs/api-accounting-time-supplies.md#8-ties-to-other-areas)). Both writers add rows and keep the sums in one statement, so they may live side by side |
| `childroomlog` | the row of a child care worker who leaves | nothing: only Open Dental's own database has the child care tables (`SchemaVerifier.ArrayHqOnlyTables`), so no practice's program writes it |
| QuickBooks Online's setup | `program`, `programproperty` | a program link ([setup lists](MA-ROUTE-1.md)) |

## Parity

Each difference is a **bug** the move fixes (its number in section 9 of the [design](../specs/api-accounting-time-supplies.md#9-bugs-found)), a **decision of the owner**, or **to close**, by the API (its number in the list
below) or by the program. There is none to close by the program.

| # | What | The program | Routed | Verdict |
|---|---|---|---|---|
| 1 | All: someone else changed the same record since the window opened, or deleted what it names (a supply, an account, a lot) | the last save wins | refused, with a message | OWNER ("Refuse with a message", [2026-11-29](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29)) |
| 2 | All: the API does not answer | (the database is there) | the save is refused, and what was typed stays | OWNER ("Unavailable until back", the same day) |
| 3 | All: lines in the Audit Trail | words, dates and money in the computer's language | English | OWNER ([2026-12-23](../decisions/owner-questions.md#the-language-of-the-audit-trails-lines-2026-12-23)) |
| 4 | A punch while the API is away | (the database is there) | waits on the computer; recorded with its own time, and marked in the Audit Trail | OWNER ([2026-12-23](../decisions/owner-questions.md#card-payments-time-cards-accounting-and-screenings-2026-12-23)) |
| 5 | Two computers clock one employee in at the same moment; the earliest clock-in time by this computer's clock | two open spans; the wrong clock | one; the server's | BUG 15 |
| 6 | A clock-out made while Edit Clock Event is open, or while hours are calculated | lost with the save | the save is refused; a calculation writes its own columns only | BUG 16 |
| 7 | Pay periods made or deleted in one go; Delete All of the employees | other computers keep their lists | they are told | BUG 12 |
| 8 | Deleting an employee | the rules after the employee; who reported to them keeps the number | the rules and those first | BUG 26 |
| 9 | An employee's status | stored in the language of the computer that wrote it, and compared with the English word by Child Care | English | BUG 31 |
| 10 | The same materials confirmed on two computers at once | deducted twice | once | BUG 24 |
| 11 | A lot renamed to a number the supply has already | taken; the log has the new number alone | refused; the log has both | BUG 25 |
| 12 | A lot typed in Materials Used, then Cancel | an empty lot stays | none is made before Save | BUG 32 |
| 13 | A new transaction or reconcile whose window is open | stored, empty, from the moment it opens; stays when the program stops then | not stored before Save | BUG 33 |
| 14 | A transaction's document attached or detached, then Cancel | stored or deleted all the same | nothing is | BUG 22 |
| 15 | Locked ticked in a reconcile, then Cancel | the entries are saved all the same | nothing is | BUG 19 |
| 16 | An entry another reconcile cleared meanwhile, also a locked one | taken away from it | refused; the window reads the entries again and keeps the ticks | BUG 19 |
| 17 | An account renamed: the Splits text | not as the save writes it; twice when the account is twice in a transaction | as the save writes it | BUG 20 |
| 18 | An account changed on another computer; a stop while the setup's pick lists are written | the old name until Accounting opens; no lists | told, by the API's event `account.updated`; never without the lists | BUG 21 |
| 19 | A comma in a name of the QuickBooks setup | stored, and read as two names | refused | BUG 34 |
| 20 | Accounting, Lock, saved without a change | "Accounting Lock Changed" in the log | no line | BUG 35 |
| 21 | A transaction or reconcile without a date | was stored on 1/1/0001, where no journal shows it | refused in the window, in either way of saving | BUG 41 |
| 22 | An entry without an amount, or with a debit and a credit, beside others | was stored | refused in the window, in either way of saving | BUG 42 |
| 23 | Accounting Setup: an account twice in a list, or a second list for a payment type | stored; the second is never used | Save is refused, also for one that is stored already and that nobody touched | CLOSED (API) 2 |
| 24 | An order is placed by the user it is stored with (Create Orders keeps who made it), or by nobody | that user, or nobody | whoever saves it | CLOSED (API) 3 |
| 25 | **No Materials** in Awaiting Materials after inventory tracking was turned off | the procedures leave the list | refused | CLOSED (API) 4 |
| 26 | **No Materials** or **Materials** for more than 100 procedures at once | done | refused | CLOSED (API) 5 |
| 27 | A needed supply added without a date | stored without | today's | CLOSED (API) 6 |
| 28 | A new reconcile is locked, and one of its entries gets another amount in the same moment | the lock is stored with the old sum | the save is refused, but the reconcile stays stored, open; pressed again, Save finds its entries taken by it | CLOSED (API) 7 |
| 29 | The Audit Trail's line of a punch (`securitylog.FKey`) | 0, though the lines of a changed and of a deleted clock event have its number (`FormClockEventEdit`) | the clock event's number; the API finds the line of a punch that was cut short by it | BUG, found by the [trial](API-TRIAL.md) |
| 30 | A pay period or a time card rule is added, changed or deleted in Time Card Setup | the window tells the other computers of the employees, the options and the rules together when it closes, whichever changed (`FormTimeCardSetup`) | they are told of the list that changed only; nobody sees a difference | BUG, found by the [trial](API-TRIAL.md) |
| 31 | Database Maintenance corrects clock events in the future, rules of an employee who is gone, and supervisors who are gone | the other computers are told when the window closes, as in row 38 of [MA-ROUTE-APPT.md](MA-ROUTE-APPT.md) | they are told with the correction: of the rules for the rules, of the employees' list for the other two (a clock event is on no list a computer keeps) | BUG, found by the [trial](API-TRIAL.md) |
| 32 | Only the note of a clock event is changed, and its clock-out has no time entered (a row of an earlier version) | the present time is stored as the time entered, though nobody entered a time (`FormClockEventEdit`, `butSave_Click`) | the time entered stays empty; a clock-out that is typed in where there was none gets the present time, as in the program | BUG, found by the [trial](API-TRIAL.md) |
| 33 | A clock event is changed, and nobody's status with it | the other computers are told of the employees only when a status changed | they are told every time, and read the employees again | CLOSED (API) 8 |
| 34 | The line of a changed clock event that has no clock-in time (a row of an earlier version) | "Clock-in: none." | "Clock-in: 1/1/0001 12:00:00 AM." | CLOSED (API) 9 |
| 35 | Supplies are received; the materials of procedures are confirmed | "Received. Stock is updated."; the window closes | done as in the program, but the answer lacks what the specification requires, so staff are told that it was saved, and to look at it | CLOSED (API) 10 |
| 36 | A supply is saved whose place number is not its position in the category (a gap, or two with one place) | it stays where it is in the list | it moves: its number is taken for the position, so it can go to the end of the category | CLOSED (API) 11 |
| 37 | A supply is hidden | it goes to the first place of its category, among the shown ones (`FormSupplyEdit`: "not perfect. Hidden get intermingled with the first item"), and the shown ones move | it goes behind the shown ones, which stay | BUG, found by the [trial](API-TRIAL.md) |
| 38 | The clock-out of a clock event is corrected, and it has no time entered (a row of an earlier version) | the present time is stored as the time entered | the time entered stays empty: only a clock-out typed in where there was none gets it, so nobody sees that this one was entered later | CLOSED (API) 12 |
| 39 | The note of a time adjustment without a date (a row of an earlier version) is changed | the adjustment keeps no date | it is stored one minute after the first moment of the year 1, and the Audit Trail names that as a change of the date | CLOSED (API) 13 |
| 40 | Calculate or clear in Manage Time Cards, with a user's own card closed to them (time card security) and their card among those selected | all are done, theirs too | refused, for everyone | CLOSED (API) 14 |
| 41 | Entries left out of a stored transaction, and a stop before they are deleted | out of balance until somebody sees it | out of balance until the save is finished; a reconcile that clears one of them just then keeps it so | CLOSED (API) 15 |
| 42 | The Audit Trail's line of a changed payee that had a card number | masked | quoted as it was stored | CLOSED (API) 16 |
| 43 | Accounting Setup saved with a change of the deposits' accounts or the income account only | the other computers are told of the payment types' pick lists as well (`FormAccountingSetup`, `butSave_Click`) | they are told of what changed only; nobody sees a difference | BUG, found by the [trial](API-TRIAL.md) |
| 44 | The stock of a supply is typed in its window (tracking off) while somebody else changes the stock, or a delivery is received | the later save wins | the same: a supply's version leaves out what is on hand, so a delivery does not refuse an open window. Any other field that both changed is refused | Decision of the move's lead (2026-12-29), on the list of intended differences that the owner sees before the release |

Closed by the program on 2026-12-25: a worked span with hours by hand that is made a break loses them at Save, with and without the API, since they count nowhere and the API takes none for a break; Create Orders, New Order, Up and Down pressed again after a lost
answer are the same save; and Database Maintenance lists the transactions that do not balance (`TransactionsNotBalanced`), which a save that stopped can leave: it only looks.

After a post of a stock count that stopped and was resumed, "Count posted. Rows adjusted" has the rows of the whole count; the program has those of the last try alone.

Done another way, and seen by nobody: the program waits a second after each punch so that no two have one time, and the API tells them apart by their key; the supplies list is numbered with the next save or move and not when it opens, and
shows in the same order; a reconcile that is unlocked and deleted in one sitting is two calls, so a stop between them leaves it unlocked, and the Audit Trail has a line for the lock.

## To close by the API

**All of these are closed** (2026-12-29, the service's code read once more). The list stays for what each one asked and for the numbers in the table.

Read at `9cc367a98`, and all again at `b716e25c` on 2026-12-25, where 2 to 7 are open; the files are under `crates/api/src/routes/core/`. The API takes 2 to 16 by these rules; `deleteSupply` and `deleteSupplier` get `UsedBy` and the count with their 409 `in_use` as well, their sentences unchanged
(the program goes by the kinds when they are there, else by the words).

1. The capabilities name none of the areas' features (`crates/api/src/routes/mod.rs:134-183`, `FEATURES`): the program expects `TimeClockArea` on `/clockevents`, `SuppliesArea` on `/supplies` and `AccountingArea` on `/transactions`, each when all its operations are served.
2. `saveAccountingSetup` (`accounting_setup.rs:101`, `:184`): an account that is twice in a list, and a second list for one payment type, are refused with 400 and 422. The program stores both and uses the first, so a practice may have some: every Save of the
   window is then refused, whatever was changed. Rule: take them, and store an account or a payment type once, the first.
3. `updateSupplyOrder` (`supply_orders.rs:144`, `:242`, `:251`): when an order is placed, `UserNum` is replaced by the signed-in user when it was sent as null, and when it is the one stored (`drop_unchanged` takes it out before `placed_by` looks). Rule: a `UserNum`
   that was sent is stored, null and an unchanged one too; only one that was left out is the signed-in user. The program sends it always.
4. `confirmSupplyMaterials` (`supply_materials.rs:244`): 409 `tracking_off`. The list of procedures that await materials outlives the setting, and **No Materials** clears it in the program. Rule: with tracking off, a request without lines is taken (nothing is
   deducted, the procedures leave the list); one with lines may stay refused, since no window sends it then.
5. `confirmSupplyMaterials` (`supply_materials.rs:58`, `:62`): at most 100 procedures and 1,000 lines. The windows take whatever is selected. Rule: as `calculateClockEventOvertime`, 1,000 procedures, and 10,000 lines.
6. `createSupplyNeeded` (`supplies.rs:167`): without `DateAdded`, or with null, today's date is stored. The window starts with today's; one that was emptied is stored without. Rule: null is no date; today's only when it is left out.
7. `saveReconcile` (`accounting_reconciles.rs:491-507`): when the sum changed between the check and the lock, the answer is 422 `not_matching`, but the reconcile and its entries stay stored, open. For a **new** one the program knows no number, so Save again is refused
   with `entry_taken`, by the reconcile it just made. Rule: a new one is taken back, as `take_back` does for an entry that was lost (`:470`).
8. `updateClockEvent` (`timeclock_saves.rs:335`, read at `67266a27`): the employees are signalled after every change of one clock event. Rule: only when the employee's status changed, as `Employees.UpdateClockStatus` does.
9. `updateClockEvent`: the Audit Trail's line names an empty clock-in time as a date of the year 1. Rule: "none", the program's word.
10. `receiveSupplies` and `confirmSupplyMaterials` (read at `67266a27`: `supplies.rs`, `receive`; `supply_materials.rs:249`): the answer has no `Next` and no `ServerDateTime`, which the specification's `SupplyLedgerList` requires. Rule: answer what the specification says.
11. `saveSupply` (`supplies.rs:425-442`, read at `67266a27`): a stored supply is put back at the index of its `ItemOrder`. Rule: at the position it has in the category's order; only one that is hidden or shown again goes first.

14. `calculateClockEventOvertime`, `clearClockEventCalculations` (`timeclock_calc.rs:129`, `:436`): refused when the user's own card is among those named and is closed to them. Rule: with `TimecardsEditAll` every card may be calculated and cleared, the user's own
   included; the window that opens one card refuses by itself.
15. `saveTransaction` (`accounting_transactions.rs`, `Step::Entries` and `Step::Delete`): entries left out of a stored transaction go in a second statement. Rule: they get 0.00 in the first, so that the transaction balances after each.
16. `saveTransaction`: the line in the log quotes a stored payee with its card number. Rule: masked, as the texts of the entries.

Closed: the lock of a reconcile is logged in the program's words, `runSuppliesMaintenanceCheck` has `DatesNoZeros`, `postSupplyCount` answers `LinesAdjusted`, `showSupplierPassword` logs a look and answers the password. All are served, and the program calls them.

## Read in the service

### The time clock, read in the service

At `527b3abb`, 2026-12-24, and what changed since at `9cc367a98`: only how a request that is sent again is known, and the row in a punch's line. Service files are under `crates/api/src/routes/core/`.

- **Punches** (`timeclock_punch.rs:260`; the rules `crates/core/src/timecard/punch.rs:124`): what each button may do and writes, the lines and the refusals' codes are the program's. A punch kept while the API was away is refused with `older_than_last` when the card has a
  later time by then (`:393`), else it is recorded with its own time and says so in the log; given up, it raises one alert, however often it is sent (`:691`), and only then answers `IsGivenUp`. With time card security, whoever sends it, it counts as made by the
  employee who pressed the button (`:403`).
  **Found here:** the program sent `PunchKey` without its hyphens, which the service refuses (`:150`), so every punch would have failed. Fixed (`APunch_IsOneCall_...`).
- **A time card's rows** (`timeclock_events.rs:109`, `:192`, `:244`; `timeclock_adjusts.rs:158`, `:337`; whose card, `timeclock_access.rs`): the windows' checks in their order and words; two rates above 0 on one clock event, which the API refuses, are nothing the window can save
  ([number 39](../specs/api-accounting-time-supplies.md#9-bugs-found)); the lines of the log (`crates/core/src/timecard/log.rs`).
- **Calc Daily and Calc Weekly** (`crates/core/src/timecard/calc.rs:45`, `:157`, `:284`, `:333`; `timeclock_calc.rs:96`): compared line by line with `TimeCardRules.CalculateDailyOvertime` and `CalculateWeeklyOvertime`: the same sums, errors and order of rows. The
  service named three bugs of the program while it was built, [numbers 36 to 38](../specs/api-accounting-time-supplies.md#9-bugs-found), fixed here now too.
- **Pay periods, rules, employees, maintenance** (`timeclock_setup.rs:84`, `:214`, `:337`, `:438`; `employees.rs:142`; `timeclock_maintenance.rs`): the windows' checks and words; what keeps an employee, and what goes with one.

### Accounting, read in the service

At `9cc367a98`, 2026-12-25; what is written to the entries is in `crates/core/src/accounting/`.

- **A transaction** (`accounting_transactions.rs:733`, `:371`, `:449`; `saved.rs:199`): the lock date and the permission for the old and the new date, two entries, equal sums in cents, the entries on a reconcile kept, then the invoice. The columns, `Splits`, who edited it, the line in the log
  with the payee and review changes, and the time of the last edit in it are the program's. Entries that did not change are not written. Delete (`:924`): refused for any locked reconcile, its line as the program words it.
- **What a stop leaves:** a save of a transaction that stopped is finished when Save is pressed again; if nobody does, it is a row of Card Transactions, with Settle ([design](../specs/unfinished-ledger-saves.md)).
- **A reconcile** (`accounting_reconciles.rs:208`, `:302`, `:426`): a locked one takes its date alone; the entries are attached as they were checked, and all or none; the lock is taken in one statement with the sum. The lines of the lock are those of `Reconciles.LogLock`. A stop leaves it open, and the
  same Save goes on.
- **Accounts** (`accounting_accounts.rs:122`, `:196`; `texts.rs:60`): what keeps one, in the program's words; a new name goes into the `Splits` of the transactions after the lock date.
- **Accounting Setup, QuickBooks, Lock** (`accounting_setup.rs:198`, `:314`, `:371`): only what differs is written, with the signals for the settings and the pick lists. **The two checks** (`accounting.rs:158`, `:197`): the program's texts.

### Supplies, read in the service

At `9cc367a98`, 2026-12-25; the rules of the stock are in `crates/core/src/inventory/`.

- **A supply** (`supplies.rs:374`, `:569`, `:625`): the stock typed as its own movement, the settings only when one is not the default, the place; what keeps one, in the program's words.
- **Orders** (`supply_orders.rs:158`, `:211`, `:293`, `:353`, `:409`): the two dates of an order that is not placed, "New Order Added." for each, the total written with each item, the line of an order that is placed or deleted.
- **Receiving, adjusting, the repair, a lot** (`supplies.rs:927`, `:728`, `:989`, `:1032`): the rows, their costs, the received dates of the items and the order, the lines.
- **Materials** (`supply_materials.rs:242`, `materials.rs:112`, `:190`): compared line by line with `ConfirmMaterials` and `ResolveAutoLines`: which lot is taken and given back first, what is moved into a lot, what an implant needs, the second look at the procedures.
- **Counts** (`supply_counts.rs:239`, `:322`, `:454`, `:611`, `:748`): the snapshot, a scan added in one statement, the post, the count opened again after a failed one ([number 40](../specs/api-accounting-time-supplies.md#9-bugs-found)), the five minutes.
- **What a stop leaves:** a change of stock is written down before its first step. When the same request comes again, or the next change of stock of anybody, it is finished; stock is never decided from the old numbers.

### Found in the program's own part, and fixed

Each with a test that failed before:

- A supply or supplier that is on an order could not be deleted, and the reason shown was the other one ("... stock history", "... in use on a supply"), because the service names no records; any other refusal of a delete had that reason too.
- An order that is placed says by whom also when that is the user it is stored with (item 3 above has the service's half).
- An entry of a reconcile that was deleted meanwhile is refused with `wrong_account`: the window did not read its entries again, so Save was refused for good.
- An account that was changed on another computer was not read again: nothing listened to the API's event.
- A stock count that is being posted: the refusal did not say by whom, and for how long to wait.
- A transaction of Accounting whose save stopped was called "entry in the account" in Card Transactions.

## A supplier's website password

Owner, 2026-12-24 ([decision](../decisions/owner-questions.md#supplier-passwords-settings-without-effect-payment-plan-charges-labs-and-reconciles-2026-12-24)), in the program now, with the area off too. Edit Supplier shows dots in the Password box, and
**Show** beside it (Hide once it shows). Show asks **Supplier Edit** (`SupplierEdit`), the permission that opens the list of suppliers, and each look at a stored password is a line in the Audit Trail: `Supplier #<number>: website password shown.`
Windows copies nothing out of such a box, so a copy is a look too. The list of suppliers had a Password column; it is gone, and nothing else of the program shows or prints the password. What is typed for a new supplier is
nobody's secret yet: showing it leaves no line. The database keeps it as it was typed, as before.

## Before an area is switched on

- Its operations served, and the list above; `DirectWriters.tsv`: its tables become `routed`.
- **Accounting only together with deposits and payments**: until then those write their transactions beside it. **Supplies with the procedures, or before them. The time clock by itself.**
- Each feature is listed by the API only when it is on its main branch, was read by a second person, and the release of the program that uses it is ready.
- **To try against the real service**; the tests' stand-in is not the service:
  1. An hour without the API, with punches of two employees on two computers, sent in the wrong order; the program ended while some wait.
  2. A week of time cards calculated by the program and by the API, the columns compared: the golden cases of [section 11](../specs/api-accounting-time-supplies.md#11-tests-to-keep-or-add).
  3. A long order received, a count posted and materials confirmed, by the program and by the API, the ledgers compared.
  4. Two reconciles of one account open on two computers, an entry ticked in both.
  5. An account renamed that has some thousand transactions, and a document of 12 MB: the time they take.

## Tests

New in `OpenPmsApiTests`, against the stand-in, whose bodies are read by the generated request types, and without a database, so that a routed save that touches one fails: `TimeClockTests` (15), `SupplySavesTests` (13),
`AccountingSavesTests` (12). New in `FB2Tests`, the windows themselves on a scratch database with an API that does not answer: `AccountingRoutedWindowTests` (2): a new transaction and a reconcile store nothing before Save, a
refused Save leaves the window as it was. **The windows of the time clock and of supplies were built and read, not driven with their area on.**

Gate of 2026-12-24, a full build with analyzers and 18 suites: 6,808 tests, 6,676 passed, 132 skipped (galleries, devices), none failed: `OpenPmsApiTests` 2,382, 24 skipped of 2,406; `UnitTests` 1,722, 3 skipped of 1,725;
`UiRefreshTests` 506, 93 skipped of 599; `FB2Tests` 438, 2 skipped of 440; `EhrTests` 328, 2 skipped of 330; `BPAYTests` 217; `BPROCTests` 204; `ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is unchanged);
`MiddleTierMockTests` 152; `NoHqTests` 147; `BINBTests` 100, 7 skipped of 107; `InventoryTests` 87; `BTIMETests` 60; `BDBMTests` 40; `AccountingTests` 35; `M2EMPTests` 35; `BMEDTests` 31; `FormatParityTests` 21. Not run:
`WindowChecksTests`, and `-Mode Full`.

**The parity reading of 2026-12-25:** in `OpenPmsApiTests`, what an order that is placed says of its user, the reasons a supply or a supplier can't be deleted, the words of an accounting save that did not finish, an account changed on another
computer; in `FB2Tests`, a transaction and a reconcile without a date, an entry without an amount or with two, a reconcile whose entry is gone; in `InventoryTests`, a count that is being posted elsewhere, through the API. Each failed before the
change, but for the event of the accounts and the kinds of record in `UsedBy`, which were not run without it. Gate of 2026-12-25, a full build with analyzers and 10 suites, all pass: `OpenPmsApiTests` 2,744, `UiRefreshTests` 507, `FB2Tests` 445,
`BPROCTests` 264, `BPAYTests` 262, `ProjectFileTests` 171, `MiddleTierMockTests` 152, `NoHqTests` 147, `InventoryTests` 89, `AccountingTests` 35 (123 skipped: galleries, devices).

**The lock of a reconcile, a supplier's password, late punches:** two tests in `FB2Tests` (`TimeCardAndAccountingRightsTests`, the windows themselves, the area off) and one in `TimeClockTests`; each failed before the change. Pictures:
`SupplierPasswordGallery`, drawn by FitGallery (`FormSupplierEdit#supplier-before`, `#supplier-hidden`, `#supplier-shown`, `FormSuppliers#supplier-before`, `#supplier-list`) at 100% and 150%. Gate of 2026-12-24, a full build with
analyzers and 16 suites: 6,755 tests, 6,606 passed, 148 skipped, 1 failed: `BINBTests`, `FormSheetFillEdit_ChecksTopazSignaturesBeforeItWritesTheSheet`, which pins the source of a window that this work does not touch.

What the readings before the trial found (2026-12-25): the tests and the gate are in [MA-ROUTE-CHART](MA-ROUTE-CHART.md#tests).
