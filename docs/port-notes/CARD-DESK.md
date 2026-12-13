# CARD-DESK: the shared card code's fixes at the front desk (built)

Design: [card-desk-fixes.md](../specs/card-desk-fixes.md). The OpenPMS API's service found four bugs (B1 to B4) in the card code the
program and the service share; the owner answered "fix" for each in the service session on 2026-12-13
([owner-questions.md](../decisions/owner-questions.md#card-desk-four-card-code-bugs-fixed-2026-12-13)). The desk stays in the program (card
data never reaches the API), so the program's copy gets the same fixes as the API. No schema change, no SQL change, no window's look
changes (no gallery).

## Done

- **B1, no response code is no answer.**
  - X-Web: `XWebs.XWebInputAbs.CreateGatewayResponse` checks the answer's own `ResponseCode` (`XWebResponse.HasElementValue`, an
    `XmlReader` with `DtdProcessing.Prohibit`) and throws `ODException(XWebResponse.GetNoAnswerMessage())`, with no error code, before
    `PostProcessOutput`: no payment, no row, no card deleted. Recurring charges count it as not attempted (no $0 payment).
  - EdgeExpress direct pay: `EdgeExpressResponse.RESPONSECODESpecified` (`[XmlIgnore]`, set by `XmlSerializer`);
    `ConvertEdgeExpressResponse` throws the same exception without it.
  - EdgeExpress's other requests: `CreateEdgeExpressXWebResponse` reads `RESPONSECODE` through `ReadResponseCode`, which throws the
    same exception when it is missing or blank (was "Node not found"). `ReturnTransaction` and `ForceTransaction` add the inner message, as
    `VoidTransaction` did.
  - Found here: the EdgeExpress card-on-file delete and update set only `XWebResponseCode`, and Edit Credit Card's fallback read
    `ResponseCode` (always 0, Approval), so every answer passed. Both now set `ResponseCode` too (an unreadable code is `Undefined`, not
    Approval), and the fallback accepts `Approval` or `AliasSuccess` read from `XWebResponseCode`.
  - Edit Credit Card catches the X-Web delete's `ODException` and shows it; the card stays on file (it failed with an unhandled exception
    before).
- **B2, a PaySimple validation error.** `RecurringChargerator.SendPaySimple`: a `PaySimpleException` before the charge succeeded is
  `MarkFailed` (not `MarkDeclined`) and posts no $0 payment; the message goes to the charge's note and the results file. PaySimple's decline,
  a result in doubt and errors after a charge are unchanged.
- **B3, an EdgeExpress transaction's answer** (`EdgeExpress.CNP.ProcessTransactionExclusive`):
  - a decline settles as `EdgeExpressExpired` with `XWebResponseCode` `Declined`; `ReconcilePending` counts it declined;
  - the card-on-file save runs in its own try/catch: a failure goes to `DebugError` ("Card on file not saved: ...") and the log (the
    exception's type only), and the row stays settled with its payment link;
  - an approval keeps `APPROVEDAMOUNT` (`IsApprovedAmount`: an approval above zero) over the amount `SetPersistentFields` puts back;
    `ProcessPaymentDirect` (recurring) does the same.
- **B4 and ConvertExpDate.** `XWebResponse.ConvertExpDate`, which returned 1880-01-01 for anything it could not read, is replaced by
  `TryConvertExpDate` (four digits MMyy, month 1 to 12). `CreateGatewayResponse` leaves `AccountExpirationDate` at `DateTime.MinValue`
  (the column's default) when it is false; `ProcessTransactionExclusive` changes it only when it is true. The Decline Minimizer is
  `XWebs.ApplyDeclineMinimizer`: the card's expiry changes only on a date that reads, its masked number only on one that is not blank. No
  caller compared with the 1880 sentinel (the windows test `Year>1800` or `Year>2005`, which `MinValue` also fails).

## Texts

One new text (`Lans.g("XWebs",...)`, `XWebResponse.GetNoAnswerMessage`):

> The card processor gave no clear answer, so Open PMS cannot tell whether this went through. Check the transaction in the card
> processor's portal before trying again.

Staff see it in the windows' own message box for an X-Web void (Edit Payment, X-Web Transactions), an X-Web return, an X-Web card
deletion (Edit Credit Card), and after "Error creating void request." or "Error creating return request." for an EdgeExpress void,
return or capture. Recurring charges put it in the charge's note. The log line "the card on file was not saved" is not shown to staff.

## Tests

- `tests/VendorDirectTests/EdgeExpress/CardAnswerTests.cs` (new, no database): `TryConvertExpDate`; X-Web answers with an approval, a
  decline, no or an empty `ResponseCode`, unreadable XML, and blank or garbled expiries; the Decline Minimizer on blank, garbled and real
  values; EdgeExpress direct pay with no `RESPONSECODE`; an approval's amount; the void, return, capture, alias and query answers with no
  code; the alias answers' `ResponseCode`.
- `tests/VendorDirectTests/EdgeExpress/EdgeExpressDbTests.cs`: a decline settles as expired with its code, and reconciliation counts it
  declined; an approval for less than asked keeps the approved amount; a failed card save leaves the row approved and linked, with
  `DebugError`; `ProcessPaymentDirect` with no code throws the text and writes no row, and with an approval keeps the approved amount.
- `tests/M2RECURTests/PaySimpleDeclineTests.cs`: a 400 with PaySimple's error object, with "inactivate declined cards" on, marks the charge
  failed, e-mails nobody and posts no payment.

## Not verified

- No sandbox or live gateway was used: every answer is synthetic. That the card-on-file update and delete answer 005 (or 000) on success
  is taken from the code (`CreateEdgeExpressXWebResponse` already treated 005 as done).
- Edit Credit Card's catch was not clicked through (no real input is sent to windows in this work); it is a `MessageBox` like the X-Web
  void's and return's.
