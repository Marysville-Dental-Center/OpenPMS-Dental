# Card payments at the front desk: fixes in the shared card code (CARD-DESK)

Front-desk card payments (the desk) stay in the program: card data never reaches the OpenPMS API. (Since 2026-12-28 the calls that need no
workstation may move to the API; [the decision](../decisions/owner-questions.md#the-server-calls-the-connected-programs-itself-where-it-can-2026-12-28).) While building the billing runs
([OS-BILLING](../port-notes/OS-BILLING.md)), the API's service found four bugs in the card code the program and the service share, and the
owner chose a fix for each ("fix", given in the service session on 2026-12-13;
[owner-questions.md](../decisions/owner-questions.md#card-desk-four-card-code-bugs-fixed-2026-12-13)). Three of them are reached by the
desk. This package fixes them in the program's copy of the code, the same way the API now does. Package **CARD-DESK**. Status: **built**
([port note CARD-DESK](../port-notes/CARD-DESK.md)).

## Contents

1. [The owner's choices](#1-the-owners-choices)
2. [The bugs, checked against the code](#2-the-bugs-checked-against-the-code)
3. [The fixes](#3-the-fixes)
4. [What staff see](#4-what-staff-see)
5. [What does not change](#5-what-does-not-change)
6. [Tests](#6-tests)
7. [Documents and build plan](#7-documents-and-build-plan)
8. [Questions for the owner](#8-questions-for-the-owner)

## 1. The owner's choices

For each of the four, the owner answered "fix":

- **B1:** no response code is treated as in doubt, not approved.
- **B2:** a PaySimple validation error is reported with the card untouched.
- **B3:** EdgeExpress's decline status, failed card save and approved amount are fixed.
- **B4:** the card's expiry is left unchanged when the answer has none.

What the API does now, which the program matches:

- **B1:** a missing code means no answer; the charge is in doubt and never retried.
- **B3:** a decline gets status 12 (`EdgeExpressExpired`, "no charge made"), since there is no declined status, while `XWebResponseCode`
  still says `Declined`. The row stays settled when the card save fails, with the failure in `DebugError`. The approved amount
  (`APPROVEDAMOUNT`) is kept.
- **B4:** the expiry and masked number change only on a real value (not blank, not 1880).

## 2. The bugs, checked against the code

Each row was checked against `main` at the start of this package.

| Bug | Where | Desk path? |
|---|---|---|
| **B1 X-Web:** an answer with no `ResponseCode` is read as approved. `XmlSerializer` leaves the `int` at 0, and 0 is `XWebResponseCodes.Approval`. | `XWebs.XWebInputAbs.CreateGatewayResponse`; `XWebInputDTG.PostProcessOutput` then accepts it. | **Yes:** void (Edit Payment, X-Web Transactions), return (the X-Web return window), deleting a card on file (Edit Credit Card). Charging an alias is recurring only. |
| **B1 EdgeExpress:** an answer with no `RESPONSECODE` is read as approved, the same way. | `EdgeExpress.CNP.ConvertEdgeExpressResponse`, reached through `CreateEdgeExpressXWebResponse`. | **Direct pay only** (`ProcessPaymentDirect`, called only by recurring charges). The desk's query, void, return, capture and alias requests read `RESPONSECODE` with `WebSerializer.DeserializeNode` first, which throws "Node not found" when it is missing. |
| **B1, found here:** the EdgeExpress card-on-file update and delete read `ResponseCode`, which those two requests never set, so every answer reads as approved (0). | `CreateEdgeExpressXWebResponse` (`AliasDelete`, `AliasUpdate`) sets only `XWebResponseCode`; Edit Credit Card tests `ResponseCode`. | **Yes:** Edit Credit Card's EdgeExpress fallback when the terminal (RCM) cannot delete or update the card. |
| **B2 PaySimple:** a validation error (PaySimple's error object, `PaySimpleException`) is marked declined and posts a $0 payment. | `RecurringChargerator.SendPaySimple`, its catch and finally. | **No:** recurring only; the desk shows the exception. |
| **B3 EdgeExpress transaction:** (a) a decline leaves `TransactionStatus` at 0 (`HpfMonitoringError`); (b) when saving the card on file fails after the row was settled, the catch sets the row back to pending and the finally writes it over the settled row; (c) `SetPersistentFields` writes the amount asked for over `APPROVEDAMOUNT`. | `EdgeExpress.CNP.ProcessTransactionExclusive`; `XWebResponse.SetPersistentFields`. | **Yes:** Edit Payment's pay page, return and capture (`ProcessTransaction`), and `EdgeExpressL.GetResult` (`ProcessTransactionWithRepoll`). `ReconcilePending` has no caller outside tests. |
| **B4 Decline Minimizer:** an answer with a blank or unreadable `ExpDate` writes 1 January 1880 onto the card on file; a blank masked number blanks the card's. | `XWebInputDTGPaymentSale.PostProcessOutput`; `XWebResponse.ConvertExpDate` returns 1880-01-01 for anything it cannot read. | **Yes:** the X-Web return (`XWebInputDTGPaymentReturn` inherits the sale's `PostProcessOutput`). |

`ConvertExpDate` has two callers: `CreateGatewayResponse` (X-Web) and `ProcessTransactionExclusive` (EdgeExpress, only when the answer has
an `ExpDate`). No code compares a card's or a response's expiry with 1880: the windows test `Year>1800` or `Year>2005`, which the date the
fix uses for "none" (`DateTime.MinValue`, the column's default 0001-01-01, as EdgeExpress already stores) also fails.

## 3. The fixes

The code is Open Dental's; it keeps its style and changes only what each fix needs. No schema change, no SQL change.

### 3.1 B1: no response code is no answer

- **X-Web.** `CreateGatewayResponse` checks that the answer's root has a `ResponseCode` element with a value (an `XmlReader` with
  `DtdProcessing.Prohibit`). If not, it throws an `ODException` with the no-answer text (section 4), before `PostProcessOutput`: nothing is
  posted, no row is written, the card on file is not deleted. The exception has no error code, so recurring charges treat it as not
  attempted (`ProcessCardXWebDTG` returns false: no $0 payment, the charge marked failed with the text, never declined).
- **EdgeExpress direct pay.** `EdgeExpressResponse` gets `RESPONSECODESpecified` (`[XmlIgnore]`; `XmlSerializer` sets it when the element
  is present). `ConvertEdgeExpressResponse` throws the same `ODException` when it is false. Recurring charges' catch already marks the card
  failed, posts nothing and says to check the processor's records.
- **EdgeExpress's other requests.** `CreateEdgeExpressXWebResponse` reads `RESPONSECODE` through one helper that throws the no-answer
  `ODException` when the element is missing or blank, in place of "Node not found". A pay-page query that gets no answer stays pending, as
  any query error does (the API's reconciliation asks again); a void, return, capture or card-on-file request shows the text.
  `ReturnTransaction` and `ForceTransaction` add the inner message to theirs, as `VoidTransaction` already does, so the text reaches staff.
- **EdgeExpress card-on-file update and delete.** `CreateEdgeExpressXWebResponse` also sets `ResponseCode` from the code it read. Edit
  Credit Card's fallback treats the answer as done only for `Approval` (000) or `AliasSuccess` (005, the code the same method already
  treats as done), read from `XWebResponseCode`; any other code shows the existing "There was a problem ..." message and the card is not
  deleted or changed.

### 3.2 B2: a PaySimple validation error

In `SendPaySimple`'s catch, a `PaySimpleException` before the charge succeeded (PaySimple refused the request: nothing was charged and the
card did not decline) is marked failed (`MarkFailed`, not `MarkDeclined`), so "inactivate declined cards" leaves the card's recurring
charge on and no failure e-mail goes out; its message goes to the charge's note and the results file, and no $0 payment is posted. Every
other exception keeps Open Dental's behaviour (declined, $0 payment), including PaySimple's own decline and a result in doubt.

### 3.3 B3: an EdgeExpress transaction's answer

In `ProcessTransactionExclusive`:

- **(a) Decline:** `Declined` sets `TransactionStatus` to `EdgeExpressExpired`; `XWebResponseCode` stays `Declined`. The desk decides on
  `XWebResponseCode`, so what it shows does not change. `ReconcilePending` counts a settled row whose code is `Declined` as declined.
- **(b) Card save:** `CreditCards.InsertFromXWeb` runs in its own try/catch. A failure is logged and put in `DebugError` ("Card on file not
  saved: ..."), and processing goes on: the row stays settled with the processor's answer and the payment (if any) is posted. A failure
  after that (the payment insert) keeps today's handling.
- **(c) Amount:** on an approval with an approved amount above zero, the row keeps `APPROVEDAMOUNT`; otherwise `SetPersistentFields`'s
  amount (the one asked for) stays, as before. `ProcessPaymentDirect` (recurring) does the same, in place of always writing the requested
  amount over the answer.

### 3.4 B4 and ConvertExpDate

- `XWebResponse.ConvertExpDate` (the 1880 sentinel) is replaced by `XWebResponse.TryConvertExpDate(string expDate,out DateTime
  dateExpiration)`: four digits, MMyy (as the code always read it), a month of 1 to 12; anything else returns false.
- `CreateGatewayResponse` sets `AccountExpirationDate` from it, or `DateTime.MinValue` when it is false. `ProcessTransactionExclusive`
  sets it only when it is true (else it keeps the expiry from `EXPMONTH` and `EXPYEAR`).
- The Decline Minimizer (`XWebInputDTGPaymentSale.PostProcessOutput`) changes the card's expiry only when `TryConvertExpDate` reads a date
  that differs, and the masked number only when the answer's is not blank and differs.

## 4. What staff see

One new text, translated through `Lans.g` (`XWebResponse.GetNoAnswerMessage()`):

> The card processor gave no clear answer, so Open PMS cannot tell whether this went through. Check the transaction in the card
> processor's portal before trying again.

It shows, in the windows' own message box, when an X-Web void (Edit Payment, X-Web Transactions), an X-Web return, deleting an X-Web card
on file (Edit Credit Card, which now catches the error instead of failing), or an EdgeExpress void, return or capture gets an answer with
no response code. Nothing is posted as approved, and the void, return or delete is not recorded as done. Recurring charges put it in the
charge's note. Edit Credit Card's EdgeExpress fallback keeps its message ("There was a problem deleting the credit card. Please try
again." and the update's), with the text in the details.

Edit Credit Card's catch for the X-Web delete is the only window code that changes besides the fallback's test; no window's look changes,
so there is no gallery.

## 5. What does not change

- What the desk does with an approval, a decline or a pending pay-page result; the receipts; the payment amounts staff type.
- The X-Web and EdgeExpress requests, the response codes' meanings, `GetUserMessage`'s texts.
- PaySimple's decline, its result-in-doubt, and errors after a charge; every other processor's recurring path.
- Rows already in the database (an expiry of 1880 stays where it is).

## 6. Tests

No network: the card processor is faked through `XWebs.Mock`, PaySimple through its test handler; synthetic patients and cards.

- **VendorDirectTests, no database** (`EdgeExpressRequestTests` and a new `CardAnswerTests`): `TryConvertExpDate` on good, blank, garbled,
  month 13 and short input; X-Web's `CreateGatewayResponse` on an approval, a decline, no `ResponseCode`, an empty one and a blank or
  garbled `ExpDate`; `ConvertEdgeExpressResponse` on no `RESPONSECODE`, an approval with its `APPROVEDAMOUNT`; `CreateEdgeExpressXWebResponse`
  for a void and an alias delete with no code and with 005; the Decline Minimizer's rule on blank, 1880-style and real answers.
- **VendorDirectTests, database** (`EdgeExpressDbTests`): a decline settles as `EdgeExpressExpired` with code `Declined`, and reconciliation
  counts it declined; an approval for less than asked keeps the approved amount; a card save that fails leaves the row approved, with the
  payment link and `DebugError`, and no card; `ProcessPaymentDirect` with no code throws the no-answer text and writes no row.
- **M2RECURTests** (`PaySimpleDeclineTests`): a 400 with PaySimple's error object marks the charge failed (not declined, with
  "inactivate declined cards" on), sends no e-mail and posts no payment.

## 7. Documents and build plan

| Step | What |
|---|---|
| 1 | This design, listed in [docs/README.md](../README.md). |
| 2 | The fixes (section 3) and tests (section 6); a full `OpenDental.Local.slnf` build; the VendorDirect, M2RECUR and payment window suites. |
| 3 | [Port note CARD-DESK](../port-notes/CARD-DESK.md) with the new text; a line in the release notes. The owner's choices are in owner-questions.md with this design. |

## 8. Questions for the owner

None: the owner chose each fix; this package applies them to the desk's copy of the code.
