# Ledger saves that were never finished: where staff find them, and what they answer

Status (2026-12-24): the question in the window that saves is built ([below](#in-the-window-that-saves)); the one place for the others is a design, not built. Part of [the ledger's move to the OpenPMS API](api-ledger.md) ([port note](../port-notes/MA-ROUTE-LEDGER.md)). **A condition for switching the ledger on:** until staff can find and settle such a
save, the area stays off.

**The job.** A payment, an adjustment, a payment plan or a saved card was being saved, and the connection or the server stopped. Staff ask: "Is it on the account, and what do I do now?"

![To settle with unfinished saves](unfinished-ledger-saves-mocks/list.png)

![Settling one](unfinished-ledger-saves-mocks/settle.png)

## What there is

| Place | What it does today | Enough? |
|---|---|---|
| The window that saves | says "This was saved only in part. Press the same button again to finish it: nothing is saved twice." The same Save then finishes it | yes, while the window is open |
| The Alerts window | the API's alert `ledger_save_unfinished` names it, a while after it stopped; for a dynamic payment plan at once, because it is not charged meanwhile | it tells; it can't be settled there, and it has no window to open |
| Card Transactions, To settle | a card payment that is saved in part and that the server can't finish (`Unfinished`) | only for cards |

## One place: To settle in Card Transactions

**Recommended.** To settle is the list of what about money waits for a person, whatever its day, with the same people, the same permission and the same alerts. It has unfinished saves of card payments already. The others join it as rows of
their own, by [U12](ui-organization.md#3-the-rules): one window for one job.

**Rejected:**
- *A window of its own, Tools > Unfinished Saves:* a card payment that is saved in part would be in two lists, and a second window would have to be looked at each day.
- *The Account module:* it shows one patient. Nobody finds a save there without knowing whose it is. Go to Account does the rest.
- *Settling in the Alerts window:* an alert opens the window of its record; it never is the window. The alert `ledger_save_unfinished` opens this one on its row.

**What to ask the owner:** the window's name. "Card Transactions" was chosen for cards. *Recommended: keep it.* Staff come to such a row from the message after the save or from the alert, not from the menu. The other way is
"Card Transactions and Unfinished Saves".

## The rows

| Column | An unfinished save |
|---|---|
| Status | **Saved in part**; or **Not finished, entered since**; or **Not finished**: nothing was written yet |
| Patient | the first of its patients; the box names all |
| Amount, Payment | of what it wrote, or of the one entered since; empty when nothing was written (the API keeps no amount of a save) |
| When, Who | when it began, and who began it |
| Type | by its operation: Payment, Refund, Adjustment, Installment plan, Payment plan, Income transfer, Deposit, Saved card, and "Account" for one that this build doesn't know |

The box says in words what is on the account, what is missing, and who saved it when. A save that belongs to a card transaction is that transaction's row, never a second one. A save that is still running is not listed. The tab's count
has them all.

## What is asked

| The save | The question | Answers | Sent |
|---|---|---|---|
| Something was entered since (payments, adjustments, saved cards) | "Is this the same payment, or are there two?" (adjustment, saved card) | **It is the same payment: keep one.** or **These are two payments: record this one too.** **Open** shows the one entered since | `Close` or `Finish` |
| Written in part, or not at all | "This payment was saved only in part. Finish it?" | **Finish it.** or **Leave the account as it is.** | `Finish` or `Close` |

Nothing is chosen beforehand, and closing the window leaves the row. What the API may answer:

- 409 `entered_since` to a first Finish: somebody has entered one meanwhile. The first question comes now, in the same window.
- 409 `needs_request`: only the window that saved it has what is missing, a note or a payment plan's schedule. If that window is still open: press Save there. If not: put the account right by hand, then answer Leave the account as it is. The
  answer that both are meant is kept, so the window's Save doesn't ask again.
- 409 `record_changed`: somebody has changed what was written since. It is put right by hand.

## In the window that saves

Built (`LedgerCalls.Save`, `EnteredSinceQuestion`, `LedgerL.Ask`). The same first question comes there when Save is pressed again and the API answers `entered_since`, in words for a payment, an adjustment and a saved card, in the window that
settles a card transaction (`FormCardTransactionSettle`). An installment plan stays 409 `record_changed`, as today.

- **It is the same:** the program closes the save (`Close`) and shows the one that is there: the payment's window with that payment, the account with that adjustment, Credit Card Manage with that card. What stands in the window that asked is not saved.
  Add Multiple Adjustments, which saves several, says so and is closed by staff.
- **Two are meant:** the save is sent again and writes this one too.
- **Neither yet:** the window stays open; the save stays under To settle.

This part needed no choice of the owner's.

## A result that is sent again after a restart

- **A card company's answer (`CardResultsKept`)** is never asked about. The API knows it by its card transaction and Reference, not by what else was entered. An approval that finds a payment which may be the same one is `NeedsPerson`, and
  is settled as such. So `entered_since` for a kept answer would be a mistake of the API; the program would keep the answer and write the refusal into its log, as for any refusal that isn't for good.
- **A window's save is not kept over a restart.** Its key and its request are in memory only (`ApiKeptSaves`), because the request may hold a note. After a restart nothing is sent again by itself: the save is found under To settle, or by its
  alert. When somebody has entered it again meanwhile, the row says so, and the first question is asked there.

## For the API's session

1. The amount of a save that has written nothing yet, and for a payment its type: today `LedgerSave` has none, so staff see only who saved something and when. "Is it the same payment?" is hard to answer without it.
2. `EnteredSince` as a record in `references` too, so that the row names it without a request for each.
3. The count of unfinished saves with `listCardTransactions` (`ActionCount`), so that the tab's number stays one request.

## Building it

`CardListReader` reads `listLedgerSaves` with To settle; `CardRow` gets the kind LedgerSave; the words and the questions go into `CardListText` and `CardSettle`; the alert's target `/ledgersaves/{n}`. Tests: each operation in words, each
answer, the three refusals, a card's save listed once. A gallery, and the how-to guide's table gets the new rows.
