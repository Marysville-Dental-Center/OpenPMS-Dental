# Card terminals and card pages through the OpenPMS API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Status: built (2026-12-29), in version 1.0: the program uses it only where the API lists the feature `CardWaitsByServer` on `/cardtransactions`. It goes on from piece P7 of [READS-PAYMENTS](../port-notes/READS-PAYMENTS.md), in which the server sends voids, refunds and sales on saved cards.

**Goal.** The server also runs what a window waits for: a charge at a terminal and one on the card company's own page. The program needs no key of the card company for them, and an approval that comes after the window was closed is on the account without anybody's doing.

**The owner's decisions** ([2026-12-29](../decisions/owner-questions.md)): what is approved after the window was closed is entered by itself, and an alert stays until somebody has seen it; when closing, staff can choose to have it voided; the same amount waits until the first try is settled; an insurer's card is only told.

## Whose transaction it is

| Company | The server's | Stays with the program |
|---|---|---|
| Global Payments V2 | sale and refund at a terminal | |
| PayConnect | sale and authorization at a terminal; sale and saving a card on its page; with a saved card, voids and refunds as in P7 | one that is signed for on this computer's pad, while the API doesn't list `SignedByServer` |
| Global Payments V1, on the web | sale, authorization and saving a card on its page; sale on a saved card; refund, void, force | |
| Global Payments V1's terminal, X-Charge, a number typed for PaySimple | | they need a program or a form of this computer |

As in P7 the answer of the start alone decides (`RunBy`). The start says `CanRun` and `CanWait`. An API that doesn't list the feature gets neither for these, and the program asks the card company itself, as before.

## What the answer means

**`State` alone decides; `ResultCode` only chooses the words.** A code that the program doesn't know shows `ResultText`. A state that it doesn't know, or none, is in doubt, never a decline.

| `State` | The window |
|---|---|
| `Sent` | waits |
| `Prepared` | was not run and can be: the terminal was busy, or staff said that its screen isn't clear. The window is as before the run |
| `Approved`, and `AccountState` is `Unfinished` | says that the payment is being written, and waits on |
| `Approved`, and `AccountState` is `NeedsPerson` | says that somebody has to act, and that an alert says so. It takes the approval in as it is; never a reason to charge again |
| `Approved` else | takes the payment in. `IsPartial`: a smaller amount was approved, which is on the account; the window says how much is left |
| `Declined` | says why; the card may be run again. `Duplicate` is the exception, below |
| `NotSent` | nothing happened; it may be run again |
| `NotCharged` | a person settled that the card was not charged; as `NotSent` |
| `InDoubt`, or unknown | says that nobody knows, and points to Card Transactions. No other card is run |

**`Duplicate`** declines this one only. An earlier one of the same card and amount may have gone through, so the window shows the text and offers Card Transactions with the earlier one, never "try again".

## Waiting

- **The waiting is its own background task** (`CardWait`), not a timer of a window: it goes on behind a message box and while the computer is locked. Every 2 seconds it asks `getCardTransaction` with `Watching` and `Openpms-Background`, so nobody is kept signed in by it. An answer that doesn't come is asked for again.
- **It ends** at an end state, when the window leaves it, or two minutes after `DateTimeWaitEnds` (four minutes after `DateTimeSent` where there is none). Then the window points to Card Transactions.
- **While it is `Sent`** the payment window neither saves nor deletes its payment and runs no other card.
- **What staff read:** `Sending`, `AtTerminal` ("Waiting for the customer at the terminal..."), `PageOpen` (nothing beside the page), `LookingUp` ("Asking the card company what became of it..."). Another word shows the last text.

## Leaving

"Stop waiting", closing the window, and signing out all call `leaveCardTransaction`, and **the window reads the answer before it closes**.

| The answer | The window |
|---|---|
| `Approved` | goes on as if it had waited |
| `Sent` | closes, and so does the payment window, **without saving a payment**: the server writes it with the splits that were on the screen when the card was started. Staff read that, and that Card Transactions says what became of it |
| any other end | tells it; nothing was left |
| none, twice | closes as after `Sent`, and staff read that no answer came. The server notices by itself that nobody asks any more, and keeps an approval |

- **"If you stop waiting and it is still approved"** stands in the waiting window: enter the payment (chosen) or void it, both with an alert. Not for a void and for saving a card. For an insurer's card and an authorization the first choice reads "Only tell us". Closing a page asks the same as a question.
- **However the window closes,** it leaves first: with "Stop waiting", its X, or because the user is signed out. When no answer comes at the second try either, it closes, and staff read that the server goes on.
- **A signature** goes to the company before the window is left: afterwards the API doesn't take it.
- **`How`:** a terminal and any other call `StoppedWaiting`; a page `Closed`, `NotShown` when it never appeared, `InBrowser` when it is open in the computer's browser.
- **A left page** can still be approved until its time is over. Card Transactions says what became of it.

## Pages

**Kind, amount and "Save card" are chosen before the page is there.** No window makes a new page because a box was changed: each page is a card transaction, and a customer could pay on the old one.

- **PayConnect's window**, only through the API: a button "Open payment form" stands in the place of Refresh. Amount, kind, method and "Save card" are locked while the page is open; "Close payment form" leaves it and unlocks them. Without the API the window is as before.
- **Global Payments V1** has its choices in the window before the page already. The page's return address is that of the loopback listener where the clinic uses it, given as `ReturnUrl`; what the return brings is not read. The page closes when the background task sees an end, or when it is sent to the return address: then the window waits for the answer with "Asking the card company what became of it...".
- **The address** is checked as today: PayConnect's own domain; https and no refused host for Global Payments V1. One that fails is `NotShown`. It is never logged or stored.
- **Without the browser component** Global Payments V1's page opens in the computer's browser (`InBrowser`). PayConnect's page needs the component; without it nothing is shown (`NotShown`).
- **Saving a card on PayConnect's page:** only the page tells the token, so the program records the result itself, as today (`recordCardTransactionResult`). There is no `InBrowser`.

## The same amount again

- **409 `card_transaction_open` with `Until`:** the API's words, and "It can be tried again at 10:42 AM." Card Transactions is offered, with the open one.
- **Without `Until`** only a person can end it: the window offers Card Transactions, as today.
- **The question `page_may_be_paid`** comes after that time, until the page's own is over. Yes says what it means: "If it is, the card is charged twice, and both payments are entered."
- **The question `terminal_clear`:** whether the terminal's screen is clear, in the API's words. No sends nothing.
- **409 `terminal_busy`** shows the API's text: since when, and from which computer.

## Setup windows

| Button | Through the API |
|---|---|
| PayConnect, Import terminals | `listCardTerminals`, with what is typed and not saved yet |
| Global Payments V2, Test terminal | `checkCardTerminal` |
| Test connection, both | `testSystemProgramLink` with the feature `TestDetails`: the test environment as ticked; the answer has the merchant (PayConnect), the accounts and the name for charges (V2), which fills the empty field. With nothing new typed no values go, and the server tests the credentials it charges with. Refused values are an answer, not an error |

PayConnect has one key for the practice and a secret for each clinic.

## Different from the program without the API

| Before | Now | Why |
|---|---|---|
| Global Payments V1: a part of the amount approved on the page is a charge in doubt | it is on the account with the amount that was approved | the server writes what was charged; the question to a person was only there because the window couldn't |
| A page that was closed early is left to the reconciliation, and staff enter the payment | entered by the server, with an alert | the owner's decision |
| PayConnect: a new form at each change of a box | a form when the button is pressed | a form left open could be paid twice |
| Closing the window waits for the terminal | "Stop waiting" closes it | the owner's decision |

## In code

- `CardStates` says what a state means, for every window. `CardWait` runs, watches and leaves; it shows nothing, and takes the time from a `TimeProvider`. `CardServerCalls` (P7) makes the words of each end.
- `CardWaitL` and `FormCardWait` are the one waiting window for a terminal and for a call without a page. `CardPageL` shows Global Payments V1's page in the window that was there (`FormEdgeExpressPayPage`). PayConnect's page stays in its own window (`FormPayConnect2.Server.cs`).
- `CardRunL.RunByServer` is the place through which every window goes. `CardServerEnd.IsLeft` closes Edit Payment without a save (`CloseLeftToServer`).
- `CardTerminals` asks for the terminals of the two setup windows.

## Tests

A stand-in of the API: each `State` with each `ResultCode` and with one it doesn't know; the table of leaving; a payment window that saves nothing while `Sent` and after it was left; questions; the background task behind a message box; a page that is approved while it is closed; the time limits; no key asked for and no call to a card company. The windows are built and driven with a stand-in, without a page of a card company.

Pictures at 100 and 150 % for the owner: PayConnect's window before and while its page is open, "Stop waiting" with its choice.

## Not built yet

- With `card_transaction_open`, going on to watch the open transaction in the same window: Card Transactions shows it.
