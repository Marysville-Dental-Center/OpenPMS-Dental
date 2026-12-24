# Port note: MA-ROUTE-ACCT, the time clock, supplies and accounting through the OpenPMS API, switched off

Design: [api-accounting-time-supplies.md](../specs/api-accounting-time-supplies.md) (7.1 says how it was built), part of the [migration plan](../specs/api-migration.md); rows go through the [adapter](API-ROWS.md). A
feature of the fork's own. Specification: OpenPMS-Dental-API `7e03c22`; since then `303ada7`.
**The program is unchanged:** `ApiArea.TimeClock`, `ApiArea.Supplies` and `ApiArea.Accounting` are not in `ApiRouting.AreasInThisBuild`, so every save below still runs the program's own code. They are three areas, each
switched on by itself: the time clock whenever it is served, supplies with procedures or before them, accounting together with deposits and payments.

Routed, a save makes no direct write of these tables, signals nothing and writes no log line. A refusal is shown in the API's or the program's words, nothing is saved, and the window stays open. What was changed elsewhere since
the window loaded it is refused, not overwritten.

**The time clock is served since `527b3abb`**, and its code was read against the program's, operation by operation ([below](#the-time-clock-read-in-the-service)). Supplies and accounting wait for the service's commit. All three are tested against the stand-in.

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
| `supply` with `supplysetting`, its opening stock and its place; the quantity to order; Up and Down; Delete | F/FormSupplyEdit, FormSupplies | `saveSupply`, `getSupply`, `updateSupply`, `moveSupplies`, `deleteSupply` | S |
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
data, with the time it was made; the window says that it waits. A thread of the program sends what waits every 30 seconds, each employee's oldest first, with the same key, so that none is recorded twice. This is no periodic
work of the practice, which is the API's: it sends again what this computer alone has. A punch that is refused is tried for 15 minutes, because another computer's may have to come first; then it is sent once more so that the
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

| What | The program | Routed | Verdict |
|---|---|---|---|
| All: someone else changed the same record since the window opened | the last save wins | refused, with a message | OWNER ("Refuse with a message", [2026-11-29](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29)) |
| All: the API does not answer | (the database is there) | the save is refused, and what was typed stays | OWNER ("Unavailable until back", the same day) |
| All: lines in the Audit Trail | words, dates and money in the computer's language | English | OWNER ([2026-12-23](../decisions/owner-questions.md#the-language-of-the-audit-trails-lines-2026-12-23)) |
| A punch while the API is away | (the database is there) | waits on the computer; recorded with its own time, and marked in the Audit Trail | OWNER ([2026-12-23](../decisions/owner-questions.md#card-payments-time-cards-accounting-and-screenings-2026-12-23)) |
| Edit Clock Event with hours at rate 2 and at rate 3 typed on one clock event | saved | refused: "not at both" (`timeclock_events.rs:244`) | CLOSE (API) 3 |
| Two computers clock one employee in at the same moment; the earliest clock-in time by this computer's clock | two open spans; the wrong clock | one; the server's | BUG 15 |
| A clock-out made while Edit Clock Event is open, or while hours are calculated | lost with the save | the save is refused; a calculation writes its own columns only | BUG 16 |
| Pay periods made or deleted in one go; Delete All of the employees | other computers keep their lists | they are told | BUG 12 |
| Deleting an employee | the rules after the employee; who reported to them keeps the number | the rules and those first | BUG 26 |
| An employee's status | stored in the language of the computer that wrote it, and compared with the English word by Child Care | English | BUG 31 |
| The same materials confirmed on two computers at once | deducted twice | once | BUG 24 |
| A lot renamed to a number the supply has already | taken; the log has the new number alone | refused; the log has both | BUG 25 |
| A lot typed in Materials Used, then Cancel | an empty lot stays | none is made before Save | BUG 32 |
| A new transaction or reconcile whose window is open | stored, empty, from the moment it opens; stays when the program stops then | not stored before Save | BUG 33 |
| A transaction's document attached or detached, then Cancel | stored or deleted all the same | nothing is | BUG 22 |
| Locked ticked in a reconcile, then Cancel | the entries are saved all the same | nothing is | BUG 19 |
| An entry another reconcile cleared meanwhile, also a locked one | taken away from it | refused; the window reads the entries again and keeps the ticks | BUG 19 |
| An account renamed: the Splits text | not as the save writes it; twice when the account is twice in a transaction | as the save writes it | BUG 20 |
| An account changed on another computer; a stop while the setup's pick lists are written | the old name until Accounting opens; no lists | told; never without the lists | BUG 21 |
| A comma in a name of the QuickBooks setup | stored, and read as two names | refused | BUG 34 |
| Accounting, Lock, saved without a change | "Accounting Lock Changed" in the log | no line | BUG 35 |

Done another way, and seen by nobody: the Audit Trail's line of a punch has the clock event's number in `securitylog.FKey`, where the program writes 0. The API finds the line of a punch that was cut short by it; nothing in the program reads it.

The same, done another way: the program waits a second after each punch so that no two have one time, and the API tells them apart by their key; the supplies list is numbered with the next save or move and not when it opens, and
shows in the same order; a reconcile that is unlocked and deleted in one sitting is two calls, so a stop between them leaves it unlocked, and the Audit Trail has a line for the lock.

## To close by the API

1. The capabilities do not name the areas' features yet (nor `TimeClockArea` at `527b3abb`): the program expects `TimeClockArea` on `/clockevents`, `SuppliesArea` on `/supplies` and `AccountingArea` on `/transactions`, each when all its operations are served.
2. (Closed at `303ada7`: the lock of a reconcile is logged in the program's words, `runSuppliesMaintenanceCheck` has `DatesNoZeros`, `postSupplyCount` answers `LinesAdjusted`, `showSupplierPassword` logs a look and
   answers the password. The program calls them; they wait for the service's commit like the others.)
3. `updateClockEvent` refuses hours above 0 at rate 2 and at rate 3 on one clock event, and the specification says so. The window saves them, though neither Calc Daily nor the program's own words know such a clock event. Either the API takes them, or the window
   refuses them too: a question for the owner.

### The time clock, read in the service

At `527b3abb`, 2026-12-24. Service files are under `crates/api/src/routes/core/`.

- **Punches** (`timeclock_punch.rs:260`; the rules `crates/core/src/timecard/punch.rs:124`): what each button may do and writes, the lines and the refusals' codes are the program's. A punch kept while the API was away is refused with `older_than_last` when the card has a
  later time by then (`:393`), else it is recorded with its own time and says so in the log; given up, it raises one alert, however often it is sent (`:691`), and only then answers `IsGivenUp`. With time card security, whoever sends it, it counts as made by the
  employee who pressed the button (`:403`).
  **Found here:** the program sent `PunchKey` without its hyphens, which the service refuses (`:150`), so every punch would have failed. Fixed (`APunch_IsOneCall_...`).
- **A time card's rows** (`timeclock_events.rs:109`, `:192`, `:244`; `timeclock_adjusts.rs:158`, `:337`; whose card, `timeclock_access.rs`): the windows' checks in their order and words, with the difference in the table; the lines of the log (`crates/core/src/timecard/log.rs`).
- **Calc Daily and Calc Weekly** (`crates/core/src/timecard/calc.rs:45`, `:157`, `:284`, `:333`; `timeclock_calc.rs:96`): compared line by line with `TimeCardRules.CalculateDailyOvertime` and `CalculateWeeklyOvertime`: the same sums, errors and order of rows. The
  service named three bugs of the program while it was built, [numbers 36 to 38](../specs/api-accounting-time-supplies.md#9-bugs-found), fixed here now too.
- **Pay periods, rules, employees, maintenance** (`timeclock_setup.rs:84`, `:214`, `:337`, `:438`; `employees.rs:142`; `timeclock_maintenance.rs`): the windows' checks and words; what keeps an employee, and what goes with one.

## A supplier's website password

Owner, 2026-12-24 ([decision](../decisions/owner-questions.md#supplier-passwords-settings-without-effect-payment-plan-charges-labs-and-reconciles-2026-12-24)), in the program now, with the area off too. Edit Supplier shows dots in the Password box, and
**Show** beside it (Hide once it shows). Show asks **Supplier Edit** (`SupplierEdit`), the permission that opens the list of suppliers, and each look at a stored password is a line in the Audit Trail: `Supplier #<number>: website password shown.`
Windows copies nothing out of such a box, so a copy is a look too. The list of suppliers had a Password column; it is gone, and nothing else of the program shows or prints the password. What is typed for a new supplier is
nobody's secret yet: showing it leaves no line. The database keeps it as it was typed, as before.

3 and 4 are answered in the specification `80e500f` (`LinesAdjusted`), which is newer than this program's client and not served. **To close by the program** with the client that has them: send `DatesNoZeros` for these tables there, and show the API's number.

## Before an area is switched on

- Its operations served, and the list above; `DirectWriters.tsv`: its tables become `routed`.
- Accounting only together with deposits and payments: until then those write their transactions beside it.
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

**The lock of a reconcile, a supplier's password, late punches:** two tests in `FB2Tests` (`TimeCardAndAccountingRightsTests`, the windows themselves, the area off) and one in `TimeClockTests`; each failed before the change. Pictures:
`SupplierPasswordGallery`, drawn by FitGallery (`FormSupplierEdit#supplier-before`, `#supplier-hidden`, `#supplier-shown`, `FormSuppliers#supplier-before`, `#supplier-list`) at 100% and 150%. Gate of 2026-12-24, a full build with
analyzers and 16 suites: 6,755 tests, 6,606 passed, 148 skipped, 1 failed: `BINBTests`, `FormSheetFillEdit_ChecksTopazSignaturesBeforeItWritesTheSheet`, which pins the source of a window that this work does not touch.
