# Port note: ANS-LEDGER, the owner's answers on card payments

What the owner decided on 2026-12-23 ([decision](../decisions/owner-questions.md#card-payments-time-cards-accounting-and-screenings-2026-12-23)), built in the program as far as it goes without the
OpenPMS API's record of attempts; [api-ledger.md](../specs/api-ledger.md), 4.2, says what the API must do the same way, and section 9 lists the bugs found on the way (38 to 45).

| Answer | What the program does |
|---|---|
| **"The day of the void"** | A void of a card payment has today's date, and so have its splits, for every processor: from the payment's own window, on Cancel after a charge, and typed as a payment of its own whatever date was typed. The payment keeps its day |
| **"Yes, record it at once"** | An approved charge by PayConnect, PaySimple, X-Charge and Global Payments V1 and V2 is on the account at once: amount, type, note, source, receipt and splits. Save writes what staff changed since; Cancel voids it, which is a payment of its own. Less approved than asked: the splits are cut from the last one |
| **"Only in the card list"** | A declined card leaves no payment. Save after a decline says so and closes the window; another payment type selected first is another way to pay, saved with its amount when staff say yes. A stored payment stays as it was |
| **"Open, but logged"** | Installment plans (added, changed, deleted), a card's removal and move with its number, its recurring charge removed with a payment plan, its procedures changed by a repeating charge or by Sync, and its token or expiry changed by a charge are in the Audit Trail: numbers only, never a token, a name or a note. Delete Pending Charge needs Payment Create, and has a line |
| **"Remove the tokens only"** | Fork step 2026122310, below |
| **"Yes, make it"** (the void's accounting transaction) | The void of a card payment that has a transaction in the program's own accounting gets the opposite one, below |
| **"Yes, remove"** (a deleted card's token in X-Web's answer) | The same fork step; and X-Web's answer to a card's deletion no longer keeps the token (`XWebs.cs`) |

**Never charged first and refused afterwards:** what can refuse the payment for its date or its account is asked before the card is run, with Save's own words: the lock date, the date limit of the
permission, a future date, and the accounting lock when the payment type has an account linked. Once a charge is approved, or a void is made, none of these keeps it from being recorded: it is saved
with its day, without the accounting transaction, and staff are told to enter that one by hand. The insurance payment's window asks the same of its own date before an insurer's card is run.

**A payment in locked time** can't be edited, but its card buttons work for a void when the user may create a payment today; anything else from there is refused.

**What follows from the day of the void:** aging and reports of a past day don't change any more. Today's aging is the same as before, because it doesn't look at a payment's day: the work is owed from
its own day. The void is among the payments of the next deposit.

**The void's accounting transaction** (`Payments.InsertEntriesForVoid`, `CardVoidL`): the same two accounts the other way round, the amount voided (of a part, the part), the day of the void, "Void - " and
the payment's memo, attached to the void payment as Save attaches one to a payment. It is made with every void: from the payment's window and on Cancel for PayConnect, PaySimple, X-Charge and Global Payments V1 and V2, and X-Web's from the
payment's window and from X-Web Transactions. The payment's own transaction stays, reconciled or not. A payment without one gets none: a charge voided on Cancel, which is stored without one, has
neither; a charge voided in its own window has both. A void typed as a payment of its own names no payment: Save gives it the transaction of its payment type, as before. Not made, and staff told to
enter it by hand, with a line in the Audit Trail: the day of the void is locked, the payment's transaction no longer has two entries of the payment's amount, or an account is inactive or gone; the void is
recorded all the same. Afterwards it is a payment's transaction like any other: a reconcile offers its entries, reports show it on its day, and deleting the void payment deletes it (within 48 hours,
not reconciled, not locked). A deposit's own transaction is not touched; QuickBooks is not concerned. An X-Web **return** makes none, as before: it is a refund, not a void.

## What shows a declined try

| Processor | In the program | What needs the API's attempt |
|---|---|---|
| All | The Audit Trail (Credit Card Terminal): processor, transaction, amount and reference number | One list of every try, by patient and day, with its state; an alert for a charge in doubt |
| Global Payments V1 web page, X-Web | X-Web Transactions, type "Declined" (new; not those a patient cancelled) | |
| X-Charge | X-Charge's own report | |
| CareCredit | CareCredit Transactions | The payment only when the purchase is complete: the page still needs a stored payment (4.2) |

## The step

`2026122310`, `db/migrations/2026122310_card_tokens_removed.sql`, four statements, as [AUDIT-SSN](AUDIT-SSN.md): the old hashes of the entries concerned go first; in the entries of Edit Credit Card
(`PermType` 213) each line "XChargeToken changed from: ... to ....", and the same for PayConnectToken and PaySimpleToken, becomes "XChargeToken changed."; in `xwebresponse.PayNote`,
"Deleted CreditCard: {the whole card}" becomes "Deleted CreditCard: " and the card's number; and the token of that card goes from the answer's `Alias`. Which rows: only X-Web's answers to a card's deletion (`TransactionStatus` 9, card
deleted, and that note), and only where no `creditcard` row has that number and none has that token as its `XChargeToken`. The `Alias` of every other answer stays: payments, returns, cards saved. Global
Payments V1's answers to a deletion never had it. The words are the same from Open Dental 24.3.1, the oldest version this repository holds, to this program's
0.5.3. Run again, or cut off anywhere, it ends the same; the log gives counts. Patients' names stay. `CardTokenPlan` counts the rows before adoption, and adopt's row check holds the copy to exactly
the texts and tokens the step leaves.

## Tests

`tests/BPAYTests`: `CardPaymentAnswersTests.cs` (the answers) and `CardPaymentLockTests.cs` (what is asked before the card is run, for each processor, and what is recorded whatever is locked
afterwards) and `CardVoidAccountingTests.cs` (the void's accounting transaction, X-Web's answer to a deletion), on the fake processors of `CardChargeWindowTests.cs`; `tests/ForkMigrationTests/CardTokensRemovedStepTests.cs` (every form the old code wrote, the hashes, the notes, whose token goes, cut off, twice);
`RowCheck_HoldsTheCopyToTheTextsTheCardTokenStepLeaves` in `AdoptionValidation.Tests`. The 36 tests of the program's behaviour were run on the code
as it was and failed there: 33 for the behaviour they name, two controls (saved once, no account linked) for the splits or the line in the
Audit Trail that were missing, and `AVoid_WhenTodayIsLocked_IsRecordedAllTheSame` only because the check it calls is new. The step's are new with it. Of the eight tests in
`CardVoidAccountingTests.cs` seven failed on the code before them, for want of the transaction or for the token that stayed; `AVoidOfAPaymentThatWasNeverLinked_MakesNone` is a control.

The gate: a full build with analyzers, then, all passed: AccountingTests 34, AdoptionValidation.Tests 74, BACCTTests 50, BAUDITTests 87, BCLAIMTests 158 (1 skipped),
BEFTests 30, BINBTests 100 (7 skipped), BPROCTests 120, BSHELLTests 91, DbGrantsTests 2 (1 skipped), FB2Tests 421 (2 skipped), ForkMigrationTests 163 (2 skipped),
FORKROWSTests 21, FORKSETTests 27, FormatParityTests 21, InitSqlTests 26, LibWebTests 65, M201Tests 24 (2 skipped), M202Tests 39, M2ADJTests 26, M2AUDITTests 28,
M2CLAIMRCVTests 54, M2MISCTests 101, M2PAYWTests 33, M2RECURTests 55, M2SHELLTests 39, MaintenanceTests 127, MiddleTierMockTests 152, NoHqTests 147, ODOPTSTests 180,
OpenPmsApiTests 2066 (24 skipped), P262BillingTests 54, P262ReportsTests 23, P262SchemaTests 30 (4 skipped), PayPlanTests 30 (1 skipped), ProjectFileTests 171 (1
skipped), ReportTests 54, S3aM1Tests 68, StatementTests 15 (1 skipped), SyntheticData.Tests 60 (1 skipped), UiRefreshTests 476 (119 skipped), UnitTests 1722 (3 skipped),
VendorDirectTests 876, VGPTests 78. BPAYTests 158 of 159 in that run: the lines of an installment plan carried its number where a payment plan's is looked up; corrected,
and run again: 159.

After the void's accounting transaction and the tokens in X-Web's answers, a second gate, all passed: AccountingTests 34, AdoptionValidation.Tests 74, BACCTTests 50, BPAYTests 167,
DbGrantsTests 2 (1 skipped), FB2Tests 421 (2 skipped), ForkMigrationTests 164 (2 skipped), InitSqlTests 26, M2RECURTests 55, NoHqTests 147, OpenPmsApiTests 2066 (24 skipped), P262SchemaTests 30
(4 skipped), ProjectFileTests 171 (1 skipped), SyntheticData.Tests 60 (1 skipped), VendorDirectTests 876.

## Release notes

In [the next version's release notes](../release-notes/next.md), "Card payments: voids, approvals and declines".

## New texts

- "The card was declined, so no payment is saved. The try is in the Audit Trail. Close this window? If the patient pays another way, click No and select another payment type."; "The card was declined. Save
  this as a payment of $x, (type)?"; "The card was declined, so there is nothing to save. The payment stays as it was. If the patient pays another way, select another payment type."
- "This payment's date is locked. Only a void is possible; it is recorded with today's date."
- "(reason) The card transaction has gone through, so the payment is saved, but its accounting transaction could not be made or changed. Do that by hand in Accounting."
- "(reason) The void has gone through, so it is saved, but its accounting transaction could not be made. Do that by hand in Accounting.", with the reason "Locked by Administrator.", "The payment's
  accounting transaction no longer has two entries of the payment's amount." or "An account of the payment's accounting transaction is inactive or no longer exists."
- "Global Payments V1 did not void this transaction, so nothing was recorded."; "No charge was made."
