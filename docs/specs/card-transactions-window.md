# Card Transactions: one window for every card tried, and for settling one that nobody knows

Status (2026-12-24): built, and shown once the ledger is saved through the OpenPMS API; the owner's choices are answered (last section). Part of [the ledger's move to the OpenPMS API](api-ledger.md#72-windows)
([port note](../port-notes/MA-ROUTE-LEDGER.md)). For staff: [Settle a card transaction that nobody knows](../how-to/settle-a-card-transaction.md). The pictures here are the design's drawings; the last sections say what
was built otherwise.

**The jobs.** Staff ask "did this card go through?" and see the declined ones. And when an answer got lost, one person looks at the card company's site and tells the program what happened.

![The window](card-transactions-mocks/card-transactions-list.png)

![Settling](card-transactions-mocks/card-transactions-settle.png)

## Where it is

What is there today:

| Place | What it does | With this design |
|---|---|---|
| **Tools > Patient Portal Transactions** (F/FormXWebTransactions) | card payments of the patient portal by X-Web and PayConnect, by day: open the payment, go to the account, void, return; also declined web pages. In the menu only with online payments on | **becomes Card Transactions**: the same list and actions, with every card run at the desk |
| Tools > CC Recurring Charges | charges a batch of saved cards; asks about one in doubt when it is about to be charged again (`RecurringChargeList.GetInDoubtPrompt`) | keeps its question. The ones in doubt are also in Card Transactions, under To settle |
| CC Recurring Charges > History | the past recurring charges, by status | stays: it is about the amounts due, not about the card |
| Tools > CareCredit Transactions | purchases, batches and errors of CareCredit | stays: CareCredit is no card run by the program, and the window has batches of its own |
| The Audit Trail | a line for each decline and each unknown | stays; it can't be settled there |
| The Alerts window | the API's alert of a transaction nobody knows, a late approval, an accounting entry to make by hand | **Open** goes to Card Transactions, on that row |

**One window, Tools > Card Transactions**, in Patient Portal Transactions' place, as [U12](ui-organization.md#3-the-rules) asks: "what became of this card?" is one job, wherever the card was run. In the menu it stands
before CareCredit Transactions, by the alphabet (U7). One shortcut (U5): when a card is refused because the same amount is still open for the patient, the message offers **Open Card Transactions**, on that row.

**Rejected:**
- *A window of its own beside Patient Portal Transactions* (`FormCardTransactionsInDoubt`, as api-ledger.md 7.2 had it): two lists of card transactions, and staff would have to know where a card was run.
- *A tab of CC Recurring Charges:* that window charges cards in a batch; a decline at the desk isn't looked for there.
- *The Account module:* it is for one patient; one that nobody knows has to be found without knowing whose it is. The patient filter does the rest.
- *Settling in the Alerts window:* an alert opens the window of its record; it never is the window.
- *A report:* nothing can be settled in one.

## The window

An ordinary window that can stay open beside the program. Two tabs:

- **To settle (n):** everything somebody has to act on, whatever its day. The window opens here when there is something.
- **All:** every try, newest first, today when it opens.

**Filters:** From, To, Patient, Status, Card company, Clinic (with clinics on, those the user may see). To settle uses no days and no status.

**Columns:** names as staff know them; no number but the last four digits of the card.

| Column | From | Note |
|---|---|---|
| Status | below | yellow when somebody has to act (`UiTheme.WarningSubtle`, as CC Recurring Charges marks one in doubt) |
| Patient | `PatNum` | for an insurer's card: "Example Dental Plan (insurer)" |
| Amount | approved, else asked | a refund and a void with a minus |
| When | started, in this computer's time | |
| Type | `Kind` | Sale, Debit, Hold (an authorization), Voice approval (a force), Refund, Void, Card saved, Recurring, Portal |
| Card Company | `Source` | X-Charge, PayConnect, PaySimple, Global Payments V1 or V2, X-Web |
| Card | brand and last four | empty while the answer is not there, but for a saved card |
| Who, Computer | `UserNum`, `ComputerName` | "(this)" behind this computer |
| Clinic | `ClinicNum` | only with clinics on; "Not known" for a recurring charge whose details the server can't read any more (`DetailsUnreadable`), never the name for no clinic |
| Payment | the payment's day and amount | empty when there is none; "Deleted" when staff deleted it |

**The box under the list** says what happened to the selected row, where to look and for what, and what it stops until it is settled. **Buttons:** Settle (yellow rows), Open Payment, Go to Account (a double-click does it too, as
today), Void and Return (portal payments, as today; one of the desk is voided from its payment), Close. No figures for the day: the payment reports have them.

### What each state is called

| API | On the screen | Who acts |
|---|---|---|
| `Prepared` | Not sent yet | nobody: it ends by itself after 15 minutes |
| `Sent` | Waiting for the answer | nobody, for a few minutes |
| `Approved`, on the account | Approved | nobody |
| `Approved`, `Unfinished` | Approved, being recorded | nobody; an alert when it lasts |
| `Approved`, `NeedsPerson` | **Approved, not on account** | Settle |
| `Approved`, an authorization | On hold | nobody |
| `Approved`, voided since | Voided | nobody |
| `Approved`, `PaymentDeleted` | Approved, payment deleted | nobody |
| `Declined` | Declined | nobody |
| `NotSent` | Not sent | nobody: the card company was never asked |
| `InDoubt` | **Not known** | Settle |
| `NotCharged` | Not charged (looked up by Front1) | nobody |
| kept on this computer | **Approved, kept here** (or Declined, kept here) | the program sends it; Send Now |

## Settle

It needs **Payment Create** for today (the owner's answer of 2026-12-23: "Open, but logged" for saved cards, and Payment Create to settle), asked at the click; everybody with the Account module may look. Each is in the Audit Trail with
who did it. Nothing is chosen beforehand, and Cancel leaves the row as it is.

| Row | The question | Answers | Sent |
|---|---|---|---|
| Not known: sale, debit, force | "Was this card charged? Look it up at PayConnect first." | **It was charged**: its transaction number (required) and the amount. "The payment goes on the account now." | `Charged` |
| | | **It was not charged**. Asked once more: "PayConnect shows no charge of $50.00 on 12/24/2026 at 2:41 PM? The card can then be run again." | `NotCharged` |
| Not known: refund, void | "Was the money given back?" | the same two, with "the account gets the refund now" | the same |
| Not known: hold, card saved | "Is the amount held on the card?", "Did PayConnect store the card?" | the same two; a stored card has to be added again in Credit Card Manage, because its token is gone | the same |
| Not known: an insurer's card | "Was this card charged?" | the same two; the text for the insurance payment's note is shown to copy | the same |
| Not known: recurring | today's question of CC Recurring Charges, in this window | the same two | `resolveRecurringChargeInDoubt` |
| Charged, and the account has a payment of that amount already | "A payment of $50.00 dated 12/24/2026 is on the account already. Is it this one?" | **Yes, it is this payment** or **No, put another one on the account** | `Charged` with `PayNum`, or the question `payment_exists` answered |
| Approved, not on account | "This card was charged. Is the payment on the account already?" | **Yes, it is this payment** (the patient's payments of that amount without a card transaction, the likely one first) or **No**: "Put a payment of $120.00 on the account now." | `Link` or `Write` |
| Approved late, charged twice, or without its accounting entry | the box says what to check: the two payments, or the entry to make in Accounting | **Done** | `Close` |

If the answer arrives after all, it wins: the row becomes Approved, and an alert says so. If the API refuses, its words are shown and the window stays open, as everywhere in the ledger.

**The alerts** `card_transaction_in_doubt`, `card_transaction_late` and `card_transaction_by_hand` open this window on their row, under To settle; they are on the Alerts window's tab Patients and appointments, and the line under Open
reads "Window to open: Card Transactions". The recurring one the same.

## An answer kept on this computer

When a card company's answer could not be recorded, this computer keeps it (`CardResultsKept`). While `GetCount` is not 0:

- **On that computer** the window has a yellow line, "This computer has an answer from a card company that is not recorded yet: it is sent again by itself. Do not run that card again.", and **Send Now**. Its row says "Approved, kept here"
  and has no Settle: the answer is known, and "It was not charged" would be wrong.
- **On any other computer** the row says Waiting for the answer, then Not known. The box says which computer to look at first: "If DESK-2 is on, open Card Transactions there first: it may have the answer."

**When it is sent.** Today only before the next card and when a payment window opens. To be built with this window: also when somebody signs in, and every five minutes while something is kept.

### The Windows user who never comes back

In the code: the file is in the Windows user's own folder (`Environment.SpecialFolder.LocalApplicationData`) and protected for that Windows user, so nobody else who signs in to Windows on that computer sends it or can read it. If that
user never comes back there:

- The money and the account are not lost sight of: the API knew of the transaction before the card company was asked. After its limit (2 minutes for a terminal) it is Not known, with an alert that names the amount, the card company and
  the computer, and a person settles it as above.
- What is lost is the note and the receipt, and somebody has to look the charge up. If the user comes back after it was settled as charged, with the same number and amount, nothing happens twice, and the note and the receipt are
  added while nobody has edited them; after "not charged", the approval wins, with an alert.

**Recommended: leave it so.** A folder for all Windows users of the computer would need a protection that every program on it can undo, for a text that may name a patient. Many practices use one Windows user on a front desk computer anyway.

### An answer that the API refuses for good

In the code (`CardTransactionCalls.TrySendKept`): only 409 `card_transaction_state` ends it. Every other refusal is taken for "not yet": the file stays, is sent before every card and with every payment window for ever, and only the
API's log file on that computer has a line. While the payment's own window is open staff see the reason; afterwards **nobody does**. By the specification an approval is never refused for a lock, a date, a permission or a state, so what is
left is rare: the transaction is not there (404: the program is connected to another database, or the server's was restored), or the request is wrong (400, 422: another reference). Not for good are 401 and 403 (this user may not; the
next one may), 409 `record_busy`, 5xx and no answer.

To be built with this window, and before the area is switched on:

1. 400, 404 and 422 are remembered in the file with the reason and the time, and it is not sent by itself any more.
2. **Staff are told at once**, whoever is signed in: "The server refused the answer of a card transaction: $50.00, PayConnect, number R-1001, 12/24/2026 2:41 PM. The card was charged, and the payment is not on the account. Open Card
   Transactions."
3. In the window, on that computer, it is the first row of To settle, "Approved, refused by the server", with the reason in the box, and three buttons: **Send Again**, **Copy** (the amount, the company's number and the reference, for a
   payment typed by hand) and **Remove from This Computer**, which asks first and needs Payment Create, with a line in the Audit Trail.
4. The file keeps which practice's database it is for, as a commlog kept at closing does, and is sent to no other: the likeliest 404 never happens.

## While the ledger isn't the API's

Nothing changes: the menu has Patient Portal Transactions, only with online payments on, as today. There is no list to show then; a decline is in the Audit Trail only. The release that switches the area on renames the item, and from
then on it is there on every computer, because To settle has [the ledger's saves that stopped](unfinished-ledger-saves.md) too, also at a practice that takes no cards. When the API can't be reached, the item is there, and the window says so, with what this computer keeps.

## What the API gives

`listCardTransactions` has a filter for what somebody has to act on (`NeedsAction`), with every reason (`ActionReasons`) and their count (`ActionCount`), and filters by clinic, card company, patient, state and day. The recurring
charges that nobody knows come with it in a list of their own, are counted too, and are settled by `resolveRecurringChargeInDoubt`, whose answer says when the card is due again. `ProcessorReference` is the company's own number of the
order; everywhere else the company gets the transaction's `Reference`.

## As it was built

- **Two windows in the code, one for staff.** `FormCardTransactions` is new. While the ledger isn't the API's, `FormXWebTransactions` stays in the menu as it was; the void and return of a portal payment are one code for both
  (`PortalPaymentL`). The release that switches the area on may remove the old one.
- **A part that became a prepayment.** When an approval is put on the account later and the procedure, adjustment or plan that a part of it was for is gone by then, the box names the amount and says that it is a prepayment
  now (`UnallocatedSplits`). Staff are told the same right after the result, and after Settle.
- **The filters stand above the tabs,** for both of them. To settle doesn't use the days and the status.
- **One button, Settle, for every yellow row,** in place of Done, Send Again, Copy and Remove from This Computer: they are answers in its window.

| Row | The question | Answers | Sent |
|---|---|---|---|
| On the account, and something has to be looked at (late, charged twice, another result, an accounting transaction, a deposit's amount, notes, a voided refund's adjustments) | "Is this done?", with every reason | Yes, it is done | `Close`, which ends all of them |
| On the account in part, and the server can't go on | "Is the account right now?" | Yes: it was put right by hand | `settleLedgerSave`, `Close` |
| Refused by the server, on the computer that has the answer | the server's reason | Send it again; or take it off this computer, asked once more and logged | the result again; nothing |
| A save of the ledger that stopped, of a card or not | "This payment was saved only in part. Finish it?", or, when one was entered since, "Is it the same payment, or are there two?" | [its own design](unfinished-ledger-saves.md#what-is-asked) | `settleLedgerSave` |
| A card that nobody knows to be stored | "The card company was asked to store a card, and its answer did not arrive." | Done: its token is gone either way, so the card is added again if it is wanted | `NotCharged` |

- **The status "Approved, to check"** is for those that are on the account and yellow; "Approved, recorded in part" for the second row above.
- **When the account has a payment that may be this one** (`payment_exists`), the program names the patient's payment of that amount. Yes links it, No makes another.
- **`Write` can be refused** when the server no longer has what the payment was for: the window says to enter the payment by hand and settle the row again with Yes.
- **An answer that this computer keeps** is sent at sign-in and every five minutes, but not one younger than two minutes: the window that got it is sending it.
- **A recurring charge whose details can't be read** (`DetailsUnreadable`, specification f776281): the box and Settle say so, and that the amount and the time are right. Its clinic, and its card company where it isn't known, are "Not known".
  The API lists it only for somebody who sees all clinics; for others its alert says that it isn't in their list.
- **A recurring charge that isn't in the user's clinics any more** (404 of `resolveRecurringChargeInDoubt`: its card was moved or deleted since the list was read): said in words, here and in CC Recurring Charges, and both read their list again.
- **When the API can't be reached** the window says so and lists what this computer keeps.
- **A card refused because the same amount is still open** offers this window on that row, and so does the name of a card transaction in a text.

## For the owner

Answered on 2026-12-24, each as recommended: 1 "Yes, one window" (its name, 2, was in the question: Card Transactions), 3 "Yes, in both places", 4 "Yes, one person". 5 follows the recommendation.

1. **One window for all card transactions?** Patient Portal Transactions becomes Card Transactions, with the cards run at the desk, the declined ones, and those nobody knows. *Recommended: yes.* The other way is a second window beside it.
2. **Which name?** *Recommended: Card Transactions.*
3. **Recurring card charges that nobody knows: here too?** They are asked about today only when CC Recurring Charges is about to charge the card again. *Recommended: yes, in both places; settled in one, gone in the other.*
4. **"It was not charged": is one person's word enough?** *Recommended: yes, asked once more and logged with the name.* The other way is a second person, or a reason to type.
5. **What does the window show first?** *Recommended: To settle when there is something, else today's transactions.*
