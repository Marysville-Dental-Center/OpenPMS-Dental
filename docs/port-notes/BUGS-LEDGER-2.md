# Port note: BUGS-LEDGER-2, one payment for each approved charge

The bugs that came out when the API's session read [api-ledger.md](../specs/api-ledger.md) point by point: numbers 46 to 49, 59 to 61 and 63 of its section 9, each with a test that failed on the code as it was (57 and 58, the deposit's log lines, are left for the API). After
[BUGS-LEDGER](BUGS-LEDGER.md) and [ANS-LEDGER](ANS-LEDGER.md), and before the area moves to the API. The same reading corrected the document in some twenty places.

No schema change, no layout change. New texts are listed at the end.

## One payment for each approved charge (46)

The card buttons of a payment that has an approved transaction are disabled by default. With that preference off, a second sale or refund was written over the payment: $50.00 charged and then refunded
was one payment of -$50.00.

| What staff do | What happens now |
|---|---|
| Press a card button on a payment with an approved charge | The question that was there already now says it: another charge or refund is saved as a payment of its own, dated today, and this payment stays as it is |
| It is approved | It is on the account at once as another payment: the same patient and clinic, the splits typed for it (with their providers), today's date, the processor's payment type, its own note, receipt and reference, its line in the Audit Trail, and its accounting transaction when the type is linked. The window says so and shows the first payment again as it was charged |
| It is declined, or nobody knows its result | The first payment stays as it was charged; a result nobody knows is in its note, as before |
| Cancel | Voids only a charge made for the payment in this window. The other one is voided from its own window |
| CareCredit | Refused: "Enter the CareCredit purchase as a new payment.", because its page is opened for the payment in the window |

Still the same payment: the sale or capture after an authorization alone, an adjustment by X-Charge, and a void. Before the card is run, the day asked is today's, with Payment Create, not the first
payment's. An authorization on Global Payments V1's terminal is no longer recorded as a charge; as with the others, it is stored with Save.

`FormPayment.OwnPayment.cs` (new): `RunCardTransaction` is around every card button and keeps what the window had; `RecordCardCharge` asks it where the charge goes; `CardNote.IsAuthorizationOnly` reads
what the note says.

## Insurance payments and their deposits (59 to 61)

With the preference "Insurance payments create auto deposit" on (it is off by default).

| Bug | What changed |
|---|---|
| 59 A deposit slip with one insurance check counted as the check's automatic deposit, also with patient payments on it: Edit Insurance Payment gave it the check's amount, and deleting the check deleted the slip | Automatic means that the check is all there is on the deposit: no patient payment, no accounting transaction. The deposit's amount follows only a check's amount that staff changed, with a line in the Audit Trail. Any other deposit refuses the delete, in the words it had |
| 60 The automatic deposit was stored before the last checks and questions of the Save, so a stopped Save left a deposit without a payment and the next one made another | The deposit is stored when nothing can stop the Save any more. If the payment can't be stored then, the next Save uses the same deposit and Cancel removes it |
| 61 A check on a slip with several payments of both kinds could not be saved: "Not allowed to change the amount on checks attached to deposits." | Patient and insurance payments are added up apart, and compared to half a cent. A check that keeps its deposit and its amount is not refused |

`ClaimPayments.HasAutoDeposit`, `Update` and `Delete`, `Deposits.DeleteIfEmpty` (new), `FormClaimPayEdit.cs`; the tests: `tests/BPAYTests/InsPaymentDepositTests.cs`. With claims served by the OpenPMS API, the
delete and the check of the amount are the API's, which needs the same rules; the window's part is the same for both.

**Deposits that 59 and 60 may have left wrong.** For an administrator, read-only; numbers, dates and amounts only, and nothing is repaired. The first lists the deposits whose amount isn't the sum of their payments
(a slip can also differ because its amount was typed), the second the deposits with no payment at all.

```sql
SELECT DepositNum,DateDeposit,Amount,PatientPayments,InsurancePayments,PatientPayments+InsurancePayments-Amount AS Difference
FROM (
	SELECT d.DepositNum,d.DateDeposit,d.Amount,
		(SELECT ROUND(COALESCE(SUM(p.PayAmt),0),2) FROM payment p WHERE p.DepositNum=d.DepositNum) AS PatientPayments,
		(SELECT ROUND(COALESCE(SUM(c.CheckAmt),0),2) FROM claimpayment c WHERE c.DepositNum=d.DepositNum) AS InsurancePayments
	FROM deposit d
) sums
WHERE ABS(PatientPayments+InsurancePayments-Amount)>=0.005
AND (EXISTS(SELECT 1 FROM payment p WHERE p.DepositNum=sums.DepositNum) OR EXISTS(SELECT 1 FROM claimpayment c WHERE c.DepositNum=sums.DepositNum))
ORDER BY DateDeposit,DepositNum;
```

```sql
SELECT d.DepositNum,d.DateDeposit,d.Amount,
	EXISTS(SELECT 1 FROM transaction t WHERE t.DepositNum=d.DepositNum) AS HasAccountingTransaction
FROM deposit d
WHERE NOT EXISTS(SELECT 1 FROM payment p WHERE p.DepositNum=d.DepositNum)
AND NOT EXISTS(SELECT 1 FROM claimpayment c WHERE c.DepositNum=d.DepositNum)
ORDER BY d.DateDeposit,d.DepositNum;
```

## The other bugs

| Bug | What changed | Files | Test |
|---|---|---|---|
| 47 Charged, then voided in the same window, while Save refused the payment: the void was not recorded | Recorded all the same; the payment stays as it was charged | `FormPayment.cs`, `FormPayment.OwnPayment.cs` | `ChargedThenVoided_WhenSaveRefuses_TheVoidIsRecorded` |
| 48 Deleting a payment that was put on a deposit meanwhile deleted its accounting transaction and kept the payment | The deposit is read first | `FormPayment.cs` | `Delete_OfAPaymentDepositedMeanwhile_KeepsItsAccountingTransaction` |
| 49 Apply Sales Tax pressed twice taxed twice | Once for each procedure; those that have it are named | `ControlAccount.cs` | `ApplySalesTax_Twice_TaxesOnce_AndNamesTheProcedure` |
| 63 A payment by PaySimple on a card that another company saved last had that company as its source | PaySimple's own source | `PaySimple.cs` | `AnotherSale_OnAPaymentWithAnApprovedCharge_IsAPaymentOfItsOwn_ForEveryProcessor` |

The tests of 46: `tests/BPAYTests/OwnPaymentTests.cs`, for PayConnect, PaySimple, X-Charge and Global Payments V1 and V2, on fake processors.

## Payments that bug 46 may have overwritten

For an administrator, read-only. An overwritten payment has the answers of more than one transaction in its note, so this lists the payments whose note names two or more transaction numbers. It shows
numbers, dates and amounts, no note and no name. A payment can be on the list without being wrong: a try that was declined is in older notes too, and so is an authorization followed by its capture.
Compare each with the card company's own report for that day; the program changes nothing by itself.

```sql
SELECT PayNum,PatNum,PayDate,PayAmt,PaymentSource,CountTransactions
FROM (
	SELECT PayNum,PatNum,PayDate,PayAmt,PaymentSource,
		(LENGTH(PayNote)-LENGTH(REPLACE(PayNote,'Ref Number: ','')))/LENGTH('Ref Number: ')
		+(LENGTH(PayNote)-LENGTH(REPLACE(PayNote,'PaySimple Transaction Number: ','')))/LENGTH('PaySimple Transaction Number: ')
		+(LENGTH(PayNote)-LENGTH(REPLACE(PayNote,'XCTRANSACTIONID=','')))/LENGTH('XCTRANSACTIONID=')
		+(LENGTH(PayNote)-LENGTH(REPLACE(PayNote,'TRANSACTIONID: ','')))/LENGTH('TRANSACTIONID: ')
		+(LENGTH(PayNote)-LENGTH(REPLACE(PayNote,'Transaction ID: ','')))/LENGTH('Transaction ID: ')
		+(LENGTH(PayNote)-LENGTH(REPLACE(PayNote,'Global Payments V2 transaction: ','')))/LENGTH('Global Payments V2 transaction: ') AS CountTransactions
	FROM payment
	WHERE PaymentSource<>0
) counted
WHERE CountTransactions>=2
ORDER BY PayDate,PayNum;
```

Global Payments V1's web page and X-Web keep each answer as a row of its own, so there the approved amounts can be compared with the payment. This lists the payments with more than one approved sale or
return, and what they should add up to:

```sql
SELECT p.PayNum,p.PatNum,p.PayDate,p.PayAmt,COUNT(*) AS CountApproved,
	SUM(IF(x.TransactionType IN('CreditReturn','CreditReturnTransaction','DebitReturn','DebitReturnTransaction'),-x.Amount,x.Amount)) AS AmountApproved
FROM xwebresponse x
INNER JOIN payment p ON p.PayNum=x.PaymentNum
WHERE x.XWebResponseCode='Approval'
AND x.TransactionType IN('CreditSale','CreditSaleTransaction','SaleTransaction','DebitSale','CreditOnlineCapture','CreditReturn','CreditReturnTransaction','DebitReturn','DebitReturnTransaction')
GROUP BY p.PayNum,p.PatNum,p.PayDate,p.PayAmt
HAVING COUNT(*)>1
ORDER BY p.PayDate,p.PayNum;
```

For X-Charge there is also the program's own comparison with X-Charge's report: Reports, X-Charge Reconcile, Payments and Transactions.

## Tests

**Proof.** The new tests were run on the code as it was (the base, `68d2d0f15`): 19 of the 20 failed, each for the reason it names (two charges in one payment, the slip with the check's amount, the deposit without a payment,
the tax added twice); `Cancel_RemovesADepositWithoutItsPayment` failed because the window had nothing to remove a deposit with. The one that passed is the control: a sale after an authorization alone stays on
the same payment (`ASale_AfterAnAuthorizationOnly_IsTheSamePayment`). No card processor was called: PayConnect, PaySimple, X-Charge and Global Payments V1 and V2 were stand-ins.

**Gate** (2026-12-24): full build, no errors. AccountingTests 34, BACCTTests 50, BPAYTests 187, M2CLAIMRCVTests 54, M2ERATests 56, M2PAYWTests 33, M2RECURTests 55, MiddleTierMockTests 152, NoHqTests 147, S3aM1Tests 68,
VendorDirectTests 876 and VGPTests 78, all passed; ProjectFileTests 171 of 172 (1 skipped); OpenPmsApiTests 2267 of 2292 (24 skipped; `OperationsThatTakeNoSigner_AreNeverSentOne` failed on the base too and is fixed on
main since `d6b0cd926`).

## Proposed release-note lines

- **A second card charge or a refund no longer replaces the first payment.** When a payment already has an approved card transaction, the new one is saved as a payment of its own, dated today, and the program says so. Before, with
  the card buttons left on for completed payments, $50.00 charged and then refunded became one payment of -$50.00, and the charge was gone from the account.
- **A void is recorded** also when the payment it belongs to can't be saved yet, for example because its splits don't add up.
- **A PaySimple payment is recorded as PaySimple's** also when the saved card has a token of another card company.
- **A payment on a deposit keeps its accounting transaction** when someone tries to delete it.
- **Insurance checks on a deposit slip.** With "Insurance payments create auto deposit" on, a deposit slip with one insurance check and patient payments is no longer treated as the check's own deposit: editing the
  check doesn't change the slip's amount, and the check can't be deleted together with the slip. Checks on slips with several payments can be saved again.
- **No stray automatic deposits.** The automatic deposit of an insurance payment is stored only when the payment is; before, answering Cancel to a question left a deposit without a payment, and the next Save made
  a second one. A change of its amount is in the Audit Trail.
- **Apply Sales Tax adds the tax once.** Procedures that have it already are named and left alone.

## New texts

- "This payment already has an approved card transaction. Another charge or refund is saved as a payment of its own, dated today, and this payment stays as it is. Continue?"
- "This payment already had an approved card transaction, so the new one was saved as a payment of its own: $x, (date). The payment in this window stays as it was. To void the new one, open it from the
  account."
- "This payment already has an approved card transaction. Enter the CareCredit purchase as a new payment."
- "These procedures have a sales tax adjustment already, so none was added:" and the procedures by date, code, tooth and description.
