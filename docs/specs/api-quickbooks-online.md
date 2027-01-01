# QuickBooks Online through the OpenPMS API

Status: built on the program's side, in version 1.0, where the practice's server makes these calls (its switch, below). The direct connection is described in [vendor-direct/quickbooks-online.md](vendor-direct/quickbooks-online.md), the setup lists' way in [api-setup-lists-2.md](api-setup-lists-2.md), Edit Deposit Slip in [api-ledger.md](api-ledger.md), 4.25.

**Goal.** The OpenPMS API makes every call to Intuit. A computer opens Intuit's page in the browser and hands on what came back; it holds no token, no company number and no client secret. The windows stay the ones staff know.

## Switch

`QuickBooksOnlineCalls.IsOn()` is true when the program links are read through the API (`ApiRouting`, `ReferenceData`) and the ledger is saved through it. Both are so since version 1.0. The server is asked first; while its own switch for these calls is off (409 `not_by_server`), the program asks Intuit itself, as without the API. It can do that only with the stored credentials: since version 1.0, which reads the program links through the API, that needs the server's switch on, too.

The server takes over the stored connection; nobody connects anew because of it.

## Where it is in the code

| Part | What it does |
|---|---|
| `OpenPmsDentalBusiness/Api/Ledger/QuickBooksOnlineCalls.cs` | the nine operations; `QuickBooksOnlineDeposit`, one deposit to send and what became of it; `QuickBooksOnlineQuestion`, "Does QuickBooks Online have this deposit?"; the words |
| `OpenPmsDental/Logic/QuickBooksOnlineL.cs` | a call behind a progress window, and the question |
| `FormQuickBooksOnlineSetup.Routed.cs` | the window's calls behind the same buttons |
| `FormDepositEdit.Routed.cs` | Send QBO, and Save of a new deposit |
| `FormCardTransactionSettle` | asks the question: the window that asks about a card transaction or a save whose outcome isn't known asks this one, too |

## QuickBooks Online Setup

| Today | By the server |
|---|---|
| Status from the stored rows | `getQuickBooksOnline`: "Not connected", "Connected to ... (valid until ...)", "Needs reconnecting" |
| Client Secret shown as stars when saved | the same, from the link's setting that says one is saved |
| Connect: saves the settings, own state, browser, listener or pasted address, exchange | saves the settings (`saveProgramLink`), `startQuickBooksOnlineSignIn`, browser at `AuthorizeUrl`, the same listener on `RedirectUri`'s port or `RelayPort`, or the pasted address, then `completeQuickBooksOnlineSignIn` |
| The two old boxes for code and company number | not shown: the pasted address has all three, and the server needs its `state` |
| Another company: asks, then empties the lists | `confirm_required`, `different_company`: the same question, with the company's name; No calls `cancelQuickBooksOnlineSignIn` |
| Closing the window that waits for the browser | `cancelQuickBooksOnlineSignIn` |
| Disconnect | `disconnectQuickBooksOnline`; without Intuit's confirmation the window says that the app can be taken away in QuickBooks Online |
| Another environment or client ID: asks, disconnects, saves | the same order |
| Lists loaded when the window opens | `getQuickBooksOnlineLists`, once per opening and after connecting, never on a timer |
| Log lines "QuickBooks Online connected" and "... disconnected" | written by the API |

The program checks `state` itself before it hands anything on: a pasted address with another one is refused at once, with the words of today. Code, state and address are in memory only, in no log and no message.

## Sending a deposit

A deposit is saved first, then sent (as 4.25 has it already). `FormQBAccountSelect` asks for the accounts, from the link's lists. The request has the date, memo and class of the screen, the deposit's `ETag` and one idempotency key, kept in the window until an answer came: the same Send again, after an answer that was lost, is the same request.

| State | Send QBO of a saved deposit | Save of a new one |
|---|---|---|
| `Sent` | "sent" as today, the button off; with `IsClassMissing` the notice about class tracking | the window closes |
| `Refused` | Intuit's reason; the deposit stays | Intuit's reason and the question whether to keep the deposit here; No deletes it |
| `Sending` | "Open PMS is still sending this deposit to QuickBooks Online. Don't enter it there by hand." The button is off | the same; the deposit stays here |
| `InDoubt`, or a state that this version doesn't know | the question; until it is answered the button is Check QBO | the same; the deposit stays here, and isn't offered for deletion |
| no answer | "It isn't known whether ... Press the same button again: it is never sent twice." The next Send is the very same request, without asking for the accounts again | the same with Save; the deposit stays here |

Refusals before anything was sent (`quickbooks_not_connected`, `quickbooks_reconnect_needed`, `credentials_refused`, `link_unreachable`, `quickbooks_busy`, `account_not_offered`, `amount_not_positive`, `deposit_not_saved`, `not_the_deposit_software`) say that nothing was sent. `already_sent` is today's question. `send_in_progress` reads as `Sending`, `quickbooks_send_in_doubt` as `InDoubt`. The mark "sent" and the line in the Audit Trail are the server's: `SentToQuickBooks` is sent for QuickBooks on a computer only.

**Waiting.** Behind the progress window the program waits for the request's own answer, 90 seconds at most. After `Sending` it does not ask again by itself. Opening a stored deposit asks for its last send beside the window (`getDepositQuickBooksOnlineSend`): in doubt, the button is Check QBO; still sending, it is off.

**The question** shows the deposit's date and amount, when it was sent, and the deposits that QuickBooks Online has of that day and amount (`Look`): when each was made there, its account and memo, and which were made before this one was sent. Two answers: "It is there" and "It isn't there" (`resolveDepositQuickBooksOnlineSend`). The number at Intuit goes with the first one only when a single deposit was made there since. A similar one may have been entered by hand, which the window says. Closing it decides nothing.

**While it is unsettled** the server refuses another date or memo during `Sending`, and Delete; in doubt, Delete asks first.

**The list of deposits** names them: while a deposit's last send is under way or in doubt (`QuickBooksOnlineState` of `getDepositList`), the list has a column QuickBooks, with "Sending" or "Check QBO" at that deposit. Otherwise the list looks as today.

**The connection's end.** The warning 14 days before it stays, from the link's setting, once per session as today. The server renews by itself, so it comes only before the last day that Intuit allows.

## Rights

As today: `AccountingEdit` for the connection, `Setup` too while the link is off, `ManageHighSecurityProgProperties` for the client secret, `DepositSlips` at the date for sending, looking and answering. The API checks each again.

## Tests

- Every state of the table, for a saved and a new deposit; the same idempotency key after a lost answer, a new one after an answer.
- Connect by listener, relay and pasted address; another state; another company with yes and with no; a cancelled dialog gives the sign-in back.
- No token, code, state or memo in the API log or a message; `QboTokenManager`, `QboApiClient` and `rotateProgramLinkSecret` are never used by the server's way.
- Trial read: `getQuickBooksOnline`. The others ask Intuit and are not in the trial.
- Pictures at 100% and 150%: the question, the setup without its two boxes, Edit Deposit Slip with Check QBO.
