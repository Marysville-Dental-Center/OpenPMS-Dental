# Ledger saves that were never finished: where staff find them, and what they answer

Status: built (2026-12-24), in version 1.0: the question in the window that saves ([below](#in-the-window-that-saves)), and the one place for the others, under To settle in Card Transactions.
The owner approved it as drawn, and the window keeps its name ("Yes to all", 2026-12-24). Part of [the ledger's move to the OpenPMS API](api-ledger.md) ([port note](../port-notes/MA-ROUTE-LEDGER.md)). For staff:
[Settle a card transaction that nobody knows](../how-to/settle-a-card-transaction.md). The two pictures here are the design's drawings.

**The job.** A payment, an adjustment, a payment plan or a saved card was being saved, and the connection or the server stopped. Staff ask: "Is it on the account, and what do I do now?"

![To settle with unfinished saves](unfinished-ledger-saves-mocks/list.png)

![Settling one](unfinished-ledger-saves-mocks/settle.png)

## What there is

| Place | What it did before | With this design |
|---|---|---|
| The window that saves | says "This was saved only in part. Press the same button again to finish it: nothing is saved twice." The same Save then finishes it | the same; closed instead, it is found under To settle |
| The Alerts window | the API's alert `ledger_save_unfinished` names it, a while after it stopped; for a dynamic payment plan at once, because it is not charged meanwhile. It had no window to open | **Open** goes to its row |
| Card Transactions, To settle | a card payment that is saved in part and that the server can't finish (`Unfinished`) | every save that stopped |

## One place: To settle in Card Transactions

To settle is the list of what about money waits for a person, whatever its day, with the same people and the same alerts. It had unfinished saves of card payments already. The others join it as rows of
their own, by [U12](ui-organization.md#3-the-rules): one window for one job.

**Rejected:**
- *A window of its own, Tools > Unfinished Saves:* a card payment that is saved in part would be in two lists, and a second window would have to be looked at each day.
- *The Account module:* it shows one patient. Nobody finds a save there without knowing whose it is. Go to Account does the rest.
- *Settling in the Alerts window:* an alert opens the window of its record; it never is the window. The alert `ledger_save_unfinished` opens this one on its row.

**The name** stays "Card Transactions" (owner, 2026-12-24). Staff come to such a row from the message after the save or from the alert. The menu has the window at every practice once the ledger is on the API, also at one that takes no
cards: a payment can stop there too.

## The rows

| Column | An unfinished save |
|---|---|
| Status | **Saved in part**; or **Not finished, entered since**; or **Not finished**: nothing was written yet |
| Patient | whose it is; the box names the others whose accounts it writes |
| Amount | what is saved: of a payment, refund, adjustment or deposit; of several adjustments their sum; empty where the API has none |
| Payment | the one it wrote, or the one entered since |
| When, Who | when it began, and who began it |
| Type | by its operation: Payment, Refund, Adjustment, Installment plan, Payment plan, Income transfer, Deposit, Saved card, and "Account" for one that this build doesn't know |

The box says in words what is on the account, what is missing, and who saved it when. A save that belongs to a card transaction is that transaction's row, never a second one: one that the server still finishes by itself is no row at
all, and an alert that names the save of a card payment opens the transaction. A save that is still running is not listed, and one that stopped can take a minute until it is, when the server died with it ([below](#listed-after-a-minute-at-the-latest)). They stand under To settle only, not under All, which is about cards; the tab's count has them on both. The
filters by patient and clinic hold; with a card company chosen there are none. What the API withholds from the user (of a clinic that isn't theirs) is neither named nor opened.

### Listed after a minute at the latest

The API lists a save when it stopped, or when it stood still for a minute, and something of it is really missing (specification `40a8e1a`). So right after an error it may not be there yet, and the window never says then that nothing was
saved or that it is finished:

- The message after a save that stopped, or that got no answer, says that it is under To settle after a minute, if the window that saves is closed. Pressing the same button again is right at any time: it is the same request with the same
  Idempotency-Key (`ApiKeptSaves`; an error of the server and no answer keep it).
- Card Transactions reads its list again by itself, a minute after it was opened or came to the front, and keeps the selected row. It doesn't go on for ever, which would keep an idle sign-in alive.
- Opened for a save that isn't listed (its alert), the box says "It can take a minute until it is listed. The list is read again by itself.", three times a minute apart, and the window goes to the row as soon as it is there. After that it says
  that somebody may have finished or settled it, and to look at the account.

## What is asked

| The save | The question | Answers | Sent |
|---|---|---|---|
| Something was entered since (payments, adjustments, saved cards) | "Is this the same payment, or are there two?" (adjustment, saved card) | **It is the same payment: keep one.** or **These are two payments: record this one too.** **Open** shows the one entered since | `Close` or `Finish` |
| Written in part, or not at all | "This payment was saved only in part. Finish it?" | **Finish it.** or **Leave the account as it is.** | `Finish` or `Close` |

Nothing is chosen beforehand, and closing the window leaves the row. Settle asks for no permission of its own here: the API asks for the one that the save itself had needed. What the API may answer:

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

## What every window says

The server notes each save of money before its first write, and finishes by itself what was cut off, in about a minute (the split of a claim in two). So the danger is not that a payment is lost, but that staff enter it a second time. The texts
have one home (`MoneySaves`):

| What came | What staff read | What the window does |
|---|---|---|
| No answer, an error of the server (500, 502, 503), or the first try still runs (`idempotency_in_progress`, or `record_busy` after a lost answer) | "The server may still be finishing this save. Don't enter it again. Press the same button once more: nothing is saved twice. Or close the window, and look again in a minute ..." | keeps the key and the request; the same button sends the same save |
| `save_stopped` | the same, beginning with "This was saved only in part." | the same |
| `save_unfinished`, `split_unfinished`, `plan_unfinished`: another save has to end first | "An earlier save is not finished yet, so nothing was saved now. ... Look again then, before you enter anything: it may be the same entry." | nothing was written; the key is free |

- **The same key from the same window.** A save of money is sent again with the key of the try that got no answer (`ApiKeptSaves`; `LedgerCalls.Save` for the ledger, `ApiClaims.SaveMoney` for the claims area).
- **From a new window** the two areas differ. A payment of a claim is known by its claim and content, so the same content goes with the old key, whatever the window (`receiveClaimPayment`, `receiveEraClaim`, `splitClaim`,
  `splitEraClaim`, `autoProcessEra`, `finalizeEraPayment`, `createClaimPayment`, `createClaimPaymentBatch`, `updateClaimPayment`, `createInsuranceAdjustment`, `resendClaim`). So does the sales tax of the same procedures; that of other
  procedures of the account is a save of its own. A payment, an adjustment or a charge that staff enter in the ledger may be the same one or another, and only they know: they are asked (next section). Until 2026-12-30 each of
  these took a new key from a new window, so what was stored without an answer could be entered twice.
- **What was changed since** goes with the old key too, in the window that is still open. If the first one arrived, the API refuses it, and staff read "This was saved before, but the OpenPMS API's answer did not arrive, and it was changed since. Close the window
  and open it again to see what was saved." If it never arrived, the changed one is saved.
- **Edit Claim** has closed what was typed in (By Total, By Procedure, Supplemental) by the time it is saved, so there is no button to press again: it asks "Try it once more now? It is the same save: nothing is saved twice." So does the
  payment window of an ERA, whose answers to the API's questions go with it. Nothing is read anew before the same save is sent again; after No the claim is.
- **A payment on a claim that is not as the window read it** is not sent. By Total and Supplemental make new rows, which nothing in the request tells from ones that are there already, and the row that a supplemental payment follows
  need not change with it. So the claim is read with its version (`If-Match`), and its rows are compared with those that the window read last (`ClaimRowsKnown`); a change after that look is refused by the API. Edit Claim then shows the
  claim as it is now, and the message has the payments that are stored, with their dates and amounts, and what was typed. For By Total with its total row and for Supplemental it asks "Enter it as another payment?" By Procedure
  is stopped only when one of its own rows is another now, and is entered again. Pay in Place compares the rows that were typed on; the correction of a received row is stopped once, too, when there is a payment that the window has not read. What
  was typed stays in the grid.
- **An old key is not used for something new.** Once a later payment, split or change of the same claim or insurance payment went through with a key of its own, the earlier ones are over (the API takes none while one is unfinished), and the window shows what became of them: the same content again is a new save. A refusal ends a key only when the API looked at that
  very save; one that never went out, a missing right or a busy record says nothing of the first try. Where no record
  tells that (a new check, an ERA's Auto Process, an insurance adjustment), a new window's save that went as an earlier one says so: "it is done once, not twice. Look whether it is there. If somebody deleted or changed it since then, or if you
  meant another one, enter it once more."
- **An answer to the key of an earlier try is looked up** before a window believes it (`MoneySaves.CheckStillThere`): the API answers an old key as it did the first time, also when the check, the payment or the adjustment was deleted since, here
  or on another computer. When it is gone, the key is over, and staff read "This was saved at an earlier try, whose answer did not arrive, and it has been deleted since then. Nothing was saved now." The next press is a new save. When somebody has corrected
  it since (a check's amount, date or number, a row's amount), it is there: staff read what it says now and to open it from the list, and the key stays, so that the same again makes no second one. Only a change of a stored check ends its key
  then, as it makes none. When
  it can't be read, the key stays and the window says what it says for a missing answer. The answer to By Total, By Procedure, Supplemental and an ERA's payment names no row. So the key is kept
  with the numbers of the rows that the claim had before the first try, and a new row counts only when its number is not among them; a row that was there must be received, with the amount. When only some of the rows are there, staff read "Part of it is
  still there." With the claims read through the API, an ERA that makes new rows (a supplemental payment, a total row) reads the claim's rows before its first try. When they can't be read just then, nothing is sent, and staff read "The claim could not be read just now, so nothing was saved." An ordinary save reads nothing more.
- **Batch and This Claim Only** (`createClaimPaymentBatch`) ask "Try it once more now?" too, as the button itself would find the claim's rows on the check already and nothing to attach. After No staff read where to look for the check.
- **Every window of the ledger with a Save asks before it closes** after a save without an answer: Edit Payment, both payment plan windows, Edit Deposit Slip, Edit Adjustment, Add Multiple Adjustments and Repeating Charge (also
  after its Add Manual). Not when nothing went out, nor once staff have read that it is there. The Income Transfer Manager doesn't ask: the account is worked out anew each time, and what was moved is not moved again.
  When the program logs off by itself, nobody is asked: the window closes, and its user reads at the next sign-in on that computer which window had no answer (`LedgerL.IsCloseConfirmed`).
- **Staff's own change is not called another computer's.** When a change of a stored payment, adjustment, charge or deposit got no answer and is then changed again in the same window, staff read that the save before got no answer and was
  probably done, and nothing is written over it.
- **What has no button any more** when it is saved asks "Try it once more now?": the income transfer after a received claim, a payment plan's charge that was changed or deleted in its own window, and the account's
  menus that add a repeating charge.
- **A run** (repeating charges, recurring charges, the Family Balancer) that got no answer "may be under way": the text says where to look before it is run again. Only when nothing went out is it said that it could not be run.
- **Edit Insurance Payment** asks before it closes after a Save without an answer, and the list of insurance payments behind it is read again. `createClaimPayment` has no guard of its own against a second one, nor against a second automatic deposit.
- **The open windows are asked for again** 75 and 150 seconds after such a save, whether or not an event told of it (`ApiSaveScope`).
- **Resend** of a claim says after a lost answer "It may have been sent again. Look at the claim's history before you press Resend." Pressed again it is the same Resend, and staff read that the claim went once; when the claim was
  changed since and the first never arrived, it is a new one.
- **A card that is run** has its own words ([card-transactions-window.md](card-transactions-window.md)): "press it again" is not for a card.

Tests: `LedgerEnteredAgainTests` (what is entered again, the deposit, Add Charge, the words), `ClaimMoneySavesTests` (each save, its answer lost or an error of the server; pressed again, changed, closed and entered again), `LedgerPaymentTests`, `UnfinishedSaveTests`.

## Entered again after no answer came

A payment, a refund, an adjustment, several adjustments, a new repeating charge or a charge by Add Manual got no answer, and its window was closed. When one of the same kind and amount is saved for the same patient (a refund: of the
same payment; Add Manual: for the same repeating charge), staff are asked before anything is sent (`EnteredAgain`):

> A payment of 100.00 for this patient got no answer at 2:15 PM. Is this the same one?

| Button | What it does |
|---|---|
| Same One: Keep One | The save goes with the first one's key. If the first is there, nothing more is saved; if it is not, this one is. If the first is there and this window has something else in it, nothing is saved, and staff read "The first one is there, as it was entered then." |
| Another One: Save It Too | A save of its own, with a new key. The window doesn't ask about that one again. |
| Cancel | Nothing is sent, and the window stays. It is the default button. |

- **Never decided silently.** With a new key the same one would be there twice; with the old key another one would not be there at all.
- **Only while nobody knows.** Once the API has answered or refused the first one, nothing is asked. In the ordinary way there is no question and no request more. In the window that is still open the same button is the same save.
- **Deleted since.** The API answers an old key as it did the first time, also when somebody has deleted the payment meanwhile. So after an answer to a key that was sent before, the program reads what the answer names before the window
  closes (`MoneySaves.CheckStillThere`; also in the window that is still open, for the deposit and for Add Charge). When it is gone, nothing is sent again by itself: staff read that it was deleted since, and the next press is a new save.
  When it is there with another amount, date, type or number, staff read that it is stored and was changed since, and what it says now; the key stays, so no press of that window makes a second one. The same for several adjustments of
  which some were deleted.
- **Several adjustments, then one alone** (Add Multiple Adjustments, then Edit Adjustment with one of the same amount): "Is this one of them?" One of Them: the first save is settled with its key, this window closes, and what it made is
  shown.
- **An income transfer** made in Edit Payment is asked about the same way, without an amount. A payment for which a card was run is not asked about: the money has moved, and it is one of its own.
- **What it can't know:** the entries without an answer are known to the program that is open and its signed-in user, for 23 hours (the API keeps a key for 24), also over a session that timed out, and when the same user logs off and on again. Another user who
  signs in between never gets them. After a restart, or on another computer, nothing is asked; the save is found
  under To settle, or by its alert. Not asked about either: the same amount for another member of the family, and several adjustments against several others with another sum, though one amount is in both.
- **Procedures and recalls** are asked about in the same way, with the same buttons: the same click in the Chart, the same quick charge in the Account, the same codes from Add Procedures of the Treatment Plan module, from Quick
  Add and from the appointment type in Edit Appointment, and a new recall. The same means the same content (code, tooth, surface, provider, fee); another tooth is no question, and neither are two clicks that both got their answer. The account's Sales Tax, a group note, and Save TP of the same procedures of a plan are asked about too. What
  the same click made and somebody has deleted since is said, and the next click enters it.
- **Edit Procedure** reads its adjustments anew after Add Adjustment also when the window was closed after a save without an answer.

### After 23 hours (a design for the version after 1.1; not built)

**What happens now.** The program forgets an unanswered save 23 hours after its first try, as the API forgets its key after 24. The same one entered again then goes with a new key and without a question; in a window that is still open it goes with the old key, which
the API no longer knows. If the first one had arrived, it is there twice. It concerns what staff enter (`ApiKeptEntry`), the saves known by their content (`GetUnsettled`: claim payments, a claim sent again, sales tax), and a window's own kept save. It takes a sign-in of more than
23 hours and the same one entered again, so it is rare; but it is money, and nobody is told.

**What is to be built.**

- **Too old is not forgotten.** The entry stays, marked as one whose key says nothing any more, as HL7's charges have it (`GetUnsettledOf` with `isTooOld`, `Hl7Calls.AskTooOld`). The key's first try counts, never a later one.
- **The program looks first.** It reads the account, or the claim's payments, for the same kind, patient, amount and date, entered by this user since the first try. Found: staff read that it is there, and nothing more is saved unless they say that this is another one.
- **Not found, or not to be told apart:** the same question as today, with the time of the first try, but without "Same One", which needs the key: **Another One: Save It Too**, or **Cancel** and look at the account.
- **The window that is still open** does the same before it sends a key that is older than 23 hours.
- **Tests:** the clock moved on by 24 hours with the first one there, not there, and deleted since; for a payment, a claim payment and an open window.

Nothing is needed from the API.

### Add Charge on a dynamic plan

Once the charge is there, the plan's next charge is another one, so the same button must not offer it as if it were the same. After no answer, Add Charge first reads the plan (`PayPlanSaves.FindUnanswered`), compares the date, and says
"The charge of 1/1/2027 got no answer. It is there now. Add the next one too, the charge of 2/1/2027?" or "... It is not there now. Enter it again?" The one that is entered again goes with the first one's key. While the window still
shows the plan as it was before, it only says that the charge is there, and reads the plan again.

### Print, then Save, of a deposit slip

Print stores a draft. When that got no answer, Save (or Print) first sends the draft once more with its key (`DepositSaves.SettleDraft`), and then saves the slip as it is on the screen now. A draft that is refused isn't there, and the
slip is saved as a new one.

## What the API gives

`listLedgerSaves` says of each save what it is about (`Amount`, `TypeDefNum`, `RecordDate`, `PatNum`, `ClinicNum`), also while nothing is written, and names the patient and the payment or adjustment entered since (`References`).
`listCardTransactions` counts them (`UnfinishedSaveCount`), so the list is asked for only when there are any. A save begun before the server kept these has none of them: its row then has its patients, who and when.

## Built

`UnfinishedSave.cs` has the words (`UnfinishedSaveText`: every operation and step of the specification, a general word for one that this build doesn't know) and the questions (`UnfinishedSaveSettle`); `CardListReader` reads them;
`CardRow` has the kind `LedgerSave`; the alert's target is `/ledgersaves/{n}`. When the answer brings up another question, `FormCardTransactionSettle` asks it in the same window (`LedgerQuestion.Next`). Tests: `UnfinishedSaveTests`
(each operation in words, which are listed and counted, each answer, each refusal), `CardTransactionsWindowTests` (the windows). Pictures: `FitGallery`, states `cards-saves`, `cards-notlisted`, `cardsettle-save` and `cardsettle-savesince`.
