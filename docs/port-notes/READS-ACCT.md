# READS-ACCT: accounting and supplies, what an answer must carry

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

What the windows of accounting and supplies read today, compared with the operations that will answer them, for the package of the office's windows (RD-7) of [reading through the OpenPMS API](../specs/api-reads.md#11-order-and-packages).
How these windows save is in [api-accounting-time-supplies.md](../specs/api-accounting-time-supplies.md). **[Supplies](#8-built-supplies), [the time clock](#9-built-the-time-clock) and [accounting](#10-built-accounting) are built**.

**Compared:** the program at `68d002acb` with OpenPMS-Dental-API's specification at `4a54c43` (2026-12-27). By reading only: the service's code was not read, and nothing was run or measured.

**In short.** Fourteen operations are published, one for each window that shows more than plain rows. They fit, and nothing that these windows need is missing. The program words the rows that are not stored, searches the journal by itself, and asks for its pages before it does.

## 1. What is published

| Window | Operation | Who may read it |
|---|---|---|
| Chart of Accounts, and the window to pick an account | `listAccountChoices`, `GET /accounts/Choices` | the Chart of Accounts (`DateAsOf`): `Accounting`. Picking: also `AccountingEdit` alone, as Accounting Setup opens with it |
| The journal of an account | `getAccountRegister`, `GET /accounts/{AccountNum}/Register` | `Accounting` |
| Edit Transaction | `getTransactionEdit`, `GET /transactions/{TransactionNum}/Edit` | `Accounting` |
| Reconciles of an account | `listReconcilesShown`, `GET /reconciles/Shown` | `Accounting` |
| Edit Reconcile | `getReconcileEdit`, `GET /reconciles/Edit`, by `ReconcileNum`, or by `AccountNum` for a new one | `Accounting` |
| Supplies, also where one is chosen | `listSuppliesShown`, `GET /supplies/Shown` | everybody who is signed in: whoever completes a procedure picks its materials here |
| Supply Orders with its items, Edit Order, Receive | `getSupplyOrderWhole`, `GET /supplyorders/{SupplyOrderNum}/Whole`; the list of orders is `listSupplyOrders` | the same |
| Awaiting Materials | `listSupplyProcPendingsShown`, `GET /supplyprocpendings/Shown` | the same |
| Dispensary | `listDispSuppliesShown`, `GET /dispsupplies/Shown`, for one provider | the same |
| Supply Inventory: Supplies Needed, and the line about the open count | `listSupplyNeededsShown`, `GET /supplyneededs/Shown`; `getSupplyCountOpen`, `GET /supplycounts/Open` | the same |
| Stock Count | `getSupplyCountOpen` with `Parts=Lines` | the same |
| Stock of one supply, and Adjust | `getSupplyStock`, `GET /supplies/{SupplyNum}/Stock` | the same |
| Materials Used, and the implant lot in Edit Procedure | `getSupplyMaterials`, `GET /supplyprocpendings/Materials` | the same |
| Supply Usage report | `getSupplyUsageReport`, `GET /supplyledgers/UsageReport` | the same |

## 2. Accounting

- **Two balances.** With `DateAsOf`: all entries up to that day; of income and expenses those since January 1 of its year; the retained earnings account with the income less the expenses of all years before (`Accounts.GetFullList`).
  Without it, for picking: only asset accounts have one, of all entries, also later ones (`Accounts.GetBalance`). So the program always sends the day for the Chart of Accounts; a day that cannot be read is today, as now.
- **The journal's rows** are of three kinds: `Starting`, `Entry`, `Auto`. Only an `Entry` is stored; the program words the other two. A starting balance of 0 has no row, as today.
- **Dates:** either may be left out. The program sends no `DateTo` before `DateFrom`; today such a journal is empty.
- **Search and amounts stay in the program,** over the rows it has: the text in memo, check number, splits, payee and the whole notes; an amount alone exactly, two as a range, in debit or credit (`FormJournal`). The balance beside a row counts all rows, shown or not.
  With several pages it asks for all of them before it searches, prints or exports.
- **The order within a day** is by the entry's number, with the year's end last. Today it is chance, so the balance beside a row can change from one opening to the next.
- **The window opens at its end,** the newest entry: it asks with `Last=true`. The answer's `Offset` says how many rows come before; the program fetches those with `Offset` and `Limit`. When an event of `x-changed-by` came in between, or `Count` differs, it asks from the start.
- **Edit Account** opens from the row, which has the account's `ETag`.
- **Edit Transaction** opens with one question; a new one asks nothing. `WholeETag` is for its save and its delete. A deposit or payment that no longer exists comes as `null`: its box stays empty, where the window ends in an error today.
  The document is read when it is opened (`getTransactionInvoice`), the next check number with its button (`getNextCheckNumber`, without this transaction's own).
- **Reconciles** opens at its end, as the journal does. **Edit Reconcile** adds up the ticked entries, so it asks for all pages first.
  It opens a locked one with its own entries alone; when the user takes the lock off, it asks once more with `Unlocked=true` and keeps the ticks on the screen. The same question brings the entries back after a refusal because one of them was cleared elsewhere.

## 3. Supplies and orders

- **Supplies:** several suppliers and categories in one question, `IncludeHidden`, and `Search` in description, catalog number and bar code (`Supplies.GetList`). A supply whose category is gone is not there. Each row has the `ETag` for `saveSupply`, and `Settings` (reorder level, tracked by lot, implant; null means the defaults), so Edit Supply opens without a question.
- **One answer for two windows.** Supply Orders leaves out an item whose supply or category is gone, Receive shows it as "?": `IsShownOnOrder` says which. `QuantityReceived` is the sum of the receipts, `IsLotTracked` asks for a lot. `Supplier` is there whole, for the printed order.
- **A scanned code in Receive** stays one question, `listSupplies` with `Scan`: a bar code anywhere in the practice counts before a catalog number, and the message tells "no supply has it" from "not on this order".
- **Supplies Needed** opens Edit from the row, which has its `ETag`. Those of one day are in the order of their numbers; today that is chance.
- **The user's choice to see received orders** stays with the user's settings; without it the list asks for `Received=false`.

## 4. Awaiting Materials and the Dispensary

- **Awaiting Materials** has the patient's name, the code, tooth and day of each procedure. A row whose procedure is gone is left out, one whose patient is gone stays with an empty name. Who completed it is a number; none is shown as nobody.
- **The Dispensary** takes a `ProvNum`. Nothing in the program opens this window today; its line in the menu is switched off.

## 5. Stock, the count, materials and the usage report

- **Stock** shows the newest movements: it asks with `Last=true`, and for the rows before them as the journal does. `Lots` has all of them; the program hides the empty ones, so the box for them asks nothing. Adjust opens from the same answer.
  Each movement has the user's name and the patient's name in parts. `Order` is `null` when the order is gone ("A deleted order" when the movement names an item), and has no `DatePlaced` while it is pending. For a patient who is gone the number is shown, as today.
- **Stock Count:** each line has the lot's number and date, each supply the rows it is counted in, with what the ledger has now; a counted line keeps the quantity of when it was counted. A line whose supply is gone has none, and is shown as deleted.
  A supply that is scanned or added comes with `SupplyNums`; these may be named again in each question after a save, so one answer fills the whole grid. The scan itself is `listSupplies` with `Scan`.
  **New Lot** looks for the number among all lots of the supply, also empty ones: `listSupplyLots` with `SupplyNum`. One that is not among the rows has a quantity of 0.
- **The line in Supply Inventory** needs no `Parts`. `IsPostStopped` says whether a post is running or did not finish; the program words it.
- **Materials Used** asks once for all procedures. `Defaults` are only of those that await materials, and do not look at what is held: the program takes the larger of the two for each supply, as today. For an implant that is held already it gives out the rest itself, from `Lots`.
  Before the confirmation it looks at the lots as they are now: `listSupplyLots` with `SupplyLotNums`, and for a lot number typed from the package `QtyWithoutLot` of `getSupplyStock` with `Limit=0`.
- **The Materials button of Edit Procedure** needs no question of its own before the window: `ProcStatus` and `IsAwaiting` are in the same answer. The text "Implant lot" comes from it too: `Held`, the supplies' `Settings`, `Lots`.
- **The usage report** has `CostTotal` over all pages, added up before rounding, as today. The program asks nothing when the last day is before the first; today such a report is empty.

## 6. After a save, and on other computers

| Screen | The saves that bring it back |
|---|---|
| `getAccountRegister` | `saveTransaction`, `deleteTransaction`, `saveReconcile`, `deleteReconcile` |
| `listAccountChoices` | these four, and those of an account |
| `listSuppliesShown` | those of a supply, its place, stock and quantity on hand; `receiveSupplies` |
| `getSupplyOrderWhole` | `updateSupplyOrder`, those of its items, `receiveSupplies` |
| `listSupplyProcPendingsShown` | `confirmSupplyMaterials` |
| `listDispSuppliesShown` | those of a dispensed supply |
| `listReconcilesShown` | `saveReconcile`, `deleteReconcile` |
| `getTransactionEdit`, `getReconcileEdit` | none: the window closes with its save |
| `listSupplyNeededsShown` | those of a needed supply |
| `getSupplyCountOpen` | those of a counted line, `postSupplyCount`, `discardSupplyCount`, `resumeSupplyCount` |
| `getSupplyStock` | `adjustSupplyStock`, `updateSupplyLot` |
| `getSupplyMaterials` | none: `confirmSupplyMaterials` closes the window |

Every change is told by an event, a new row in Awaiting Materials too (`supplyprocpending.created`). All orders end with the key, so a page loses no row.

The usage report is not told of changes; it has its Refresh button. `getSupplyCountOpen` also changes with the clock, when a post has run for more than five minutes.

The time clock is in [section 9](#9-built-the-time-clock).

## 7. The program's own bug

Fixed: `FormDispensary` listed what was dispensed to the number typed in the box, not to the student who was clicked (`LedgerTests.Dispensary_ListsTheSuppliesOfTheStudentClicked`).
Its boxes for class, name and number do nothing yet: the list of students is filled only when the window opens. That belongs to opening the window again.

Fixed with the build of supplies, on both paths:

- An order that is not placed yet was printed with a date in the future (the program keeps such an order's date after the year 2200); it is printed as "pending" (`InventoryTests.ReadsTests`).
- An item, a supply or a supplier that somebody else deleted meanwhile ended Supply Orders, Edit Order Item and the printed order in an error; the window says so, and the order is printed without the supplier's name.
- Orders, needed supplies, equipment, suppliers and dispensed supplies of the same day or name are in the order of their numbers.
- Supplies with no supplier chosen ended in a database error; the list is empty.

## 8. Built: supplies

Switched off, as every area (`ApiRouting`, areas `Supplies` and `SetupLists`). Tests: `SupplyReadsTests` (OpenPmsApiTests) against the stand-in, `ReadsTests` (InventoryTests) for the windows, `SupplyAreaReads` for the trial that reads both ways.

- What a window shows of several tables is one question of `SupplyReads` (`Api/SuppliesArea`), with an object for the window; from the database the same object is made as before. Lists that are rows of one table are read where they were (`Supplies`, `SupplyOrders`, `SupplyLots` and their like).
- **Without an answer** a window that opens says so and closes, and a list that is filled again keeps what it shows. Supply Inventory stays open for its other buttons.

Where the build differs from the comparison above:

| | Above | Built |
|---|---|---|
| Supplies Needed | `listSupplyNeededsShown` | `listSupplyNeededs`: the window shows nothing but the rows |
| Stock's movements | the newest first, the ones before them by `Offset` | all pages when the window opens: the balance beside a row counts from the first |
| Suppliers | | in Supplies they come with the list (`Parts=Suppliers`), elsewhere `listSuppliers` |
| The usage report | `getSupplyUsageReport` | with the [reports](READS-REPORTS.md#built-group-3-monthly-lists-and-accounting) (`ReportLists`) |
| Equipment | not compared | `listEquipments` whole; dates and text are filtered in the program, capitals and accents alike as the database does |
| Changes from other computers | `x-changed-by` | the windows are not followed; they ask when they open, after their own saves and with Refresh, as today |

**The Suppliers window and Edit Supplier** are the two that show the user name for the supplier's website, by methods of their own (`Suppliers.GetAllWithSignIn` and `GetOneWithSignIn`). Both ask `listSuppliersShown` (`GET /suppliers/Shown`,
for `SupplierEdit`, asked for on 2026-12-29): every column of the supplier, `UserName` and `HasPassword`.

- **The password** is in no list, on neither path, and Edit Supplier no longer has it when it opens. Dots stand for one that is kept (`Supplier.Password` is `null` then). Untouched it is not sent; typed over, the whole new one is; a part of the dots changed is refused with "Please enter the whole password."
- **Show** asks `showSupplierPassword`, which writes the line of the Audit Trail before it answers. `getSupplierSignIn` says only whether there is a password, so nothing asks it.
- The `ETag` says nothing of the sign-in: two people who change only the user name or the password do not notice each other, as today.

## 9. Built: the time clock

Switched off (`ApiRouting`, area `TimeClock`). Tests: `TimeClockReadsTests` (OpenPmsApiTests) against the stand-in, `TimeClockAreaReads` for the trial that reads both ways, `TimeCardAndAccountingWindowBugsTests` for the printed cards.
`TimeClockReads` (`Api/TimeClock`) has one question for each window:

| Window | Asks |
|---|---|
| Time Card, its views Time Card and Breaks, and each printed card | `getClockEventTimecard`; the breaks are its spans with the status `Break` |
| Calc Daily's check of a card | the same, for the days it checks; nothing when no day is left |
| Manage Time Cards | `listTimeCardsManaged`, without `ClinicNum` for everybody and with 0 for those of no clinic |
| The buttons of the time clock in the Manage module, and a refusal "Already clocked in until" | `listClockStates` with the employee's number |
| Time Card Setup, before pay periods are deleted | `listClockEvents` of their days |

- **Without an answer** a window that opens says so and closes. Another pay period, employee, view or clinic is shown only when its card came: what is shown stays, a note that is being typed too. Nothing is printed when one of the cards is missing.
- **The time clock always works.** When it is not known where somebody stands, both buttons can be pressed, as with a punch that waits on this computer; the API refuses what does not fit.
- **The pay period's note** comes without its number. Its save goes by the employee and the period (`TimeClockSaves.SavePayPeriodNote`).
- **A printed card goes on to another page.** What did not fit on the first one was left out without a word, in either way of reading.

**What was asked for.** Three answers were missing, asked for on 2026-12-29 and published the same day (`097a2544`).
All follow the common rule for clinics, and hours are given unrounded, not in whole seconds.

**1. Time Card, and each printed card: `getClockEventTimecard`** (`GET /clockevents/Timecard`), which was published. Added:

- `x-changed-by`: clock events, time adjustments and pay periods, by the rights of the card (`TimecardSecurityEnabled`, `TimecardsEditAll`);
- `WeekBefore`, the hours of the week in which the first day falls, from the practice's first day of the week for overtime to the day before `DateStart`, as `ClockEvents.GetWeekTotal` adds them up. The column "Week" starts with it, but only when the first row shown is still in the week of `DateStart`: the program takes the week of that row;
- the `ETag` of each clock event and each adjustment.

Printing the cards of everybody asks once for each employee, before the preview opens.

**2. Manage Time Cards: `listTimeCardsManaged`** (`GET /clockevents/Manage`), for `TimecardsEditAll`, with `DateStart`, `DateEnd` and `ClinicNum`, by the rules of `ClockEvents.GetTimeCardManage`. A row for each employee, by last name, first name, number:

- the number, both names and `PayrollID`;
- `Total`, `Rate1`, `Rate1Overtime`, `Rate2`, `Rate2Overtime`, `Rate3`, `Rate3Overtime`, `Pto`, `ProtectedLeave`;
- `Errors`, each with its day and its kind (no clock-out, or over several days); the figures are then `null`;
- the note of the pay period, else that of the first clock event;
- `x-changed-by` clock events, adjustments, employees, pay periods.

The files for payroll and the printed list are made by the program from these figures. Today's table holds them in thousandths of a second before anything is rounded (`ODTimeSpan.FromHours`), and so does the program with the answer, so that a file has the same hundredths.
`Errors` stands beside the note; the window shows it in place of the note, as today.

**3. The time clock in the Manage module: `listClockStates`** (`GET /clockevents/States`), with `EmployeeNums` or `ClinicNum`: for each employee the last status, whether a clock event is open, and until when, as `ClockEvents.GetLastEvent` has them. The window asks at each click on an employee.
Anybody who is signed in may ask; with `TimecardSecurityEnabled` only for themselves, unless they have `TimecardsEditAll`.
Which clock counts for a clock-out entered ahead of time is the program's matter: with `LocalTimeOverridesServerTime` it is that of the computer.

**Who belongs to a clinic,** in 2 and 3, is the rule of `Employees.GetEmpsForClinic`. An employee without a user belongs to "none". With several users any one of them is enough, a hidden user too; a hidden employee is in neither list. For each user:

- a) The user's own clinic is none (`userod.ClinicNum` 0): the employee belongs to "none" and to no clinic, whatever clinics the user is given besides.
- b) There is an own clinic, and the user is given no clinics (no row in `userclinic`): to "none" and to every clinic.
- c) There is an own clinic, and the user is given clinics: to exactly those. The own clinic is not looked at, nor `ClinicIsRestricted`.

Under a clinic, 2 lists its employees and everybody who has hours there; 3 lists its employees and those of "none". The trial that reads both ways gets an employee for each case: without a user, a) with and without given clinics, b), c) with the own clinic among those given and not, and one with two users.

## 10. Built: accounting

Switched off (`ApiRouting`, area `Accounting`). Tests: `AccountingReadsTests` (OpenPmsApiTests) against the stand-in, `AccountingAreaReads` for the trial that reads both ways, `JournalEntryDbTests` and `TimeCardAndAccountingWindowBugsTests` for the faults below.

`AccountingReads` (`Api/AccountingArea`) has one question for each window: the Chart of Accounts, the window to pick an account, and Edit Transaction with all that belongs to the transaction. The journal, the reconciles and the next check number are read where they were (`JournalEntries`, `Reconciles`, `TransactionInvoices`).

- **All pages at once.** The journal and the reconciles are not read from their end (`Last=true`), as section 2 has it: the program searches, adds up and prints over all rows, and the journal opens with the time since January 1 of last year.
- **Without an answer** a window that opens says so and closes; the Chart of Accounts, which stays open beside others, is empty, and Refresh asks again. A list that is filled again keeps what it shows. A check whose transaction cannot be read again after the save is not printed; the transaction is saved.
- **The saves** read the `ETag` they send by themselves, as before.
- **Left as they are:** what deposits and payments ask about their transactions, and the reports of accounting. They move with their own areas.

**Faults fixed, on both paths:**

- Edit Transaction ended in an error when the deposit or the payment it came from no longer exists. The box is empty now, and Detach works.
- Edit Entry ended in an error when the reconcile of an old entry no longer exists; its date is empty. Open, beside the invoice in Edit Transaction, says when that is gone.
- The entries of one day, and reconciles of one date, were in an order by chance, and with them the balance beside a row. They are in the order of their numbers.
