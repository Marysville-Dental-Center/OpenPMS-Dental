# READS-ACCT: accounting and supplies, what an answer must carry

What the windows of accounting and supplies read today, compared with the operations that will answer them, for the package of the office's windows (RD-7) of [reading through the OpenPMS API](../specs/api-reads.md#11-order-and-packages).
How these windows save is in [api-accounting-time-supplies.md](../specs/api-accounting-time-supplies.md). Nothing is switched on by this note, and no code came with it.

**Compared:** the program at `68d002acb` with OpenPMS-Dental-API's specification at `480703b` (2026-12-27). By reading only: the service's code was not read, and nothing was run or measured.

**In short.** Six operations are published, one for each window that shows more than plain rows. They fit, and nothing that these windows need is missing. The program words the rows that are not stored, searches the journal by itself, and asks for its pages before it does.

## 1. What is published

| Window | Operation | Who may read it |
|---|---|---|
| Chart of Accounts, and the window to pick an account | `listAccountChoices`, `GET /accounts/Choices` | the Chart of Accounts (`DateAsOf`): `Accounting`. Picking: also `AccountingEdit` alone, as Accounting Setup opens with it |
| The journal of an account | `getAccountRegister`, `GET /accounts/{AccountNum}/Register` | `Accounting` |
| Supplies, also where one is chosen | `listSuppliesShown`, `GET /supplies/Shown` | everybody who is signed in: whoever completes a procedure picks its materials here |
| Supply Orders with its items, Edit Order, Receive | `getSupplyOrderWhole`, `GET /supplyorders/{SupplyOrderNum}/Whole`; the list of orders is `listSupplyOrders` | the same |
| Awaiting Materials | `listSupplyProcPendingsShown`, `GET /supplyprocpendings/Shown` | the same |
| Dispensary | `listDispSuppliesShown`, `GET /dispsupplies/Shown`, for one provider | the same |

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

## 3. Supplies and orders

- **Supplies:** several suppliers and categories in one question, `IncludeHidden`, and `Search` in description, catalog number and bar code (`Supplies.GetList`). A supply whose category is gone is not there. Each row has the `ETag` for `saveSupply`, and `Settings` (reorder level, tracked by lot, implant; null means the defaults), so Edit Supply opens without a question.
- **One answer for two windows.** Supply Orders leaves out an item whose supply or category is gone, Receive shows it as "?": `IsShownOnOrder` says which. `QuantityReceived` is the sum of the receipts, `IsLotTracked` asks for a lot. `Supplier` is there whole, for the printed order.
- **A scanned code in Receive** stays one question, `listSupplies` with `Scan`: a bar code anywhere in the practice counts before a catalog number, and the message tells "no supply has it" from "not on this order".
- **The user's choice to see received orders** stays with the user's settings; without it the list asks for `Received=false`.

## 4. Awaiting Materials and the Dispensary

- **Awaiting Materials** has the patient's name, the code, tooth and day of each procedure. A row whose procedure is gone is left out, one whose patient is gone stays with an empty name. Who completed it is a number; none is shown as nobody.
- **The Dispensary** takes a `ProvNum`. Nothing in the program opens this window today; its line in the menu is switched off.

## 5. After a save, and on other computers

| Screen | The saves that bring it back |
|---|---|
| `getAccountRegister` | `saveTransaction`, `deleteTransaction`, `saveReconcile`, `deleteReconcile` |
| `listAccountChoices` | these four, and those of an account |
| `listSuppliesShown` | those of a supply, its place, stock and quantity on hand; `receiveSupplies` |
| `getSupplyOrderWhole` | `updateSupplyOrder`, those of its items, `receiveSupplies` |
| `listSupplyProcPendingsShown` | `confirmSupplyMaterials` |
| `listDispSuppliesShown` | those of a dispensed supply |

Every change is told by an event, a new row in Awaiting Materials too (`supplyprocpending.created`). All orders end with the key, so a page loses no row.

**Not compared yet:** Supplies Needed, the stock count, the lots and ledger of one supply, Materials Used, the usage report, Edit Transaction, Reconcile. The time clock has no paper yet.

## 6. The program's own bug

Fixed: `FormDispensary` listed what was dispensed to the number typed in the box, not to the student who was clicked (`LedgerTests.Dispensary_ListsTheSuppliesOfTheStudentClicked`).
Its boxes for class, name and number do nothing yet: the list of students is filled only when the window opens. That belongs to opening the window again.
