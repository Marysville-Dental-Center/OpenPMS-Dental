# Port note: BUGS-LEDGER-2, one payment for each approved charge, and adjustments

The bugs that came out when the API's session read [api-ledger.md](../specs/api-ledger.md) point by point: numbers 46 to 56 and 59 to 69 of its section 9, each with a test that failed on the code as it was (57 and 58, the deposit's log lines, are left for the API). After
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
| 50 With a changed provider, only some of the splits' payments were checked | All of them | `FormAdjust.cs` | `ProviderChanged_EverySplitsPaymentHasToBeOpen` |
| 51 Add Multiple Adjustments asked one of the two questions about Transworld | Each that applies | `FormAdjMulti.cs` | `AddMultiple_ExcludedAndNotExcluded_AsksBothQuestions` |
| 52 An adjustment of 0 on an older day was refused to who may create adjustments of the last days | Edit Zero is enough, whatever the day; the global lock holds | `FormAdjust.cs` | `AdjustmentOfZero_OnAnotherDay_NeedsOnlyEditZero` |
| 53 A list of zeros went through in locked time | The global lock holds for zeros too | `FormAdjMulti.cs` | `AddMultiple_ZerosInLockedTime_AreRefused` |
| 54 Adjustment types denied to a group: rows were counted, not groups | Denied only when every group of the user denies the type | `GroupPermissions.cs` | `AdjustmentTypeDenied_CountsGroups_NotRows` |
| 62 A payment plan dated in locked time could be saved or deleted by typing a newer date first | The global lock holds for the stored date too, in both plan windows; closing a plan asks no lock, as before | `FormPayPlan.cs`, `FormPayPlanDynamic.cs` | `PlanStoredInLockedTime_TypingANewerDate_NeitherSavesNorDeletesIt` |
| 63 A payment by PaySimple on a card that another company saved last had that company as its source | PaySimple's own source | `PaySimple.cs` | `AnotherSale_OnAPaymentWithAnApprovedCharge_IsAPaymentOfItsOwn_ForEveryProcessor` |
| 64 A procedure on two payment plans: the Overcharged Payment Plans report counted both plans' charges against each | Each plan's own charges | `RpDPPOvercharged.cs` | `Overcharged_AProcedureOnTwoPlans_CountsEachPlansOwnCharges` |
| 65 A procedure with payments on itself and on its adjustment was in that report twice, and Fix offset it twice | One line for each procedure or adjustment of the plan | `RpDPPOvercharged.cs` | `Overcharged_SplitsOnAProcedureAndOnItsAdjustment_AreOneLine` |
| 66 The Close Payment Plans tool left a paid plan open for a fraction of a cent | Compared to the cent | `PayPlans.cs` | `AutoClose_ComparesToTheCent`, `AutoClose_ADynamicPlan_ComparesToTheCent` |
| 67 The same tool left the closed plan's recurring charge on the saved card | Removed, as when the plan is closed in its window | `PayPlans.cs` | `AutoClose_RemovesTheRecurringChargeOfTheSavedCard` |
| 68 Finance, billing and late charges could be run, and undone, in locked time | The global lock date is asked for the charge date and for the date undone | `FormFinanceCharges.cs`, `FormLateCharges.cs` | `Run_DatedInLockedTime_IsRefused`, `Undo_OfARunInLockedTime_IsRefused` |
| 69 The Audit Trail had the whole note of a repeating charge that was made or deleted | Only whether there is one; lines already written stay | `RepeatCharges.cs` | `RepeatingCharge_TheLogHasNoNoteText` |

The tests of 46: `tests/BPAYTests/OwnPaymentTests.cs`, for PayConnect, PaySimple, X-Charge and Global Payments V1 and V2, on fake processors.

## Card numbers (55, 56)

A whole card number is never stored (owner, 2026-12-12). Edit Credit Card stored what was typed, though, and a PayConnect recurring charge copied it into the payment's note.

- `OpenPmsDentalBusiness/VendorDirect/CardNumberMask.cs` (new) is the one place for the rule: 12 to 19 digits, whatever stands between them, become twelve X's and the last four.
- `CreditCards.Insert` and `Update` use it, so no caller can store a number. Edit Credit Card masks what was typed and says so; more than 19 digits (a number with the expiration date or the security code
  behind it) are refused.
- The same last four digits are the same card: typing the number over the masked one no longer makes X-Charge or Global Payments V1 change the card's token.
- Masked too: the account line of X-Charge's and Global Payments V1's answers and of a PayConnect recurring charge, "Account number changed from ... to ...", the Audit Trail of a changed card, the recurring charges' result
  file and log, the tag [MonthlyCardsOnFile] in statement e-mails and claim notes, the payment plan's sheet, X-Web Transactions, X-Web's and PayConnect's web payment notes, and every window that shows a card.
- Receipts and declined-card e-mails had the last four digits only already.

Tests: `CardNumberMaskTests.cs` (`tests/VendorDirectTests/CardNumbers`), `tests/BPAYTests/CardNumberTests.cs`, `PayConnect_Approved_ACardStoredWithItsNumber_IsMaskedInTheNote` (`tests/M2RECURTests`).

**What still uses a stored number:** only a sale, refund or authorization by X-Charge on a saved card without an X-Charge token (`/ACCOUNT:` on its command line). After it X-Charge gives the card a token, and the
number is replaced by the masked one. For a card with a masked number and no token, X-Charge's window now opens for the card to be read or typed; before, it was sent the X's. Recurring charges by X-Charge always go by
token, and the other processors never use the number.

**Numbers stored by earlier versions** are not changed by the update; one is masked when its card is saved in Edit Credit Card. For an administrator, read-only: how many there are, counts only, never a number.
The first count is the saved cards, the second the payments whose note has a whole number on a line "ACCOUNT=", the third the payments with any 12 to 19 digits in the note that pass the card check digit (one in ten other long
numbers passes it too).

```sql
WITH RECURSIVE found AS (
	SELECT PayNum,PayNote AS Rest,REGEXP_SUBSTR(PayNote,'(?<![0-9])[0-9](?:[ -]?[0-9]){11,18}(?![0-9])') AS Num
	FROM payment
	WHERE PayNote REGEXP '[0-9](?:[ -]?[0-9]){11}'
	UNION ALL
	SELECT PayNum,SUBSTRING(Rest,LOCATE(Num,Rest)+CHAR_LENGTH(Num)),
		REGEXP_SUBSTR(SUBSTRING(Rest,LOCATE(Num,Rest)+CHAR_LENGTH(Num)),'(?<![0-9])[0-9](?:[ -]?[0-9]){11,18}(?![0-9])')
	FROM found
	WHERE Num<>''
), pos AS (
	SELECT 1 AS n UNION ALL SELECT n+1 FROM pos WHERE n<19
), checked AS (
	SELECT f.PayNum,f.Digits,SUM(IF(MOD(CHAR_LENGTH(f.Digits)-pos.n,2)=1,
		(2*SUBSTRING(f.Digits,pos.n,1)) DIV 10+MOD(2*SUBSTRING(f.Digits,pos.n,1),10),SUBSTRING(f.Digits,pos.n,1))) AS CheckSum
	FROM (SELECT DISTINCT PayNum,REGEXP_REPLACE(Num,'[^0-9]','') AS Digits FROM found WHERE Num<>'') f
	INNER JOIN pos ON pos.n<=CHAR_LENGTH(f.Digits)
	GROUP BY f.PayNum,f.Digits
)
SELECT 'Saved cards with a whole number' AS What,COUNT(*) AS HowMany FROM creditcard WHERE CHAR_LENGTH(REGEXP_REPLACE(CCNumberMasked,'[^0-9]',''))>=12
UNION ALL
SELECT 'Payment notes with a whole number after ACCOUNT=',COUNT(*) FROM payment WHERE PayNote REGEXP '(?m)^ACCOUNT=[ -]*[0-9](?:[ -]?[0-9]){11}'
UNION ALL
SELECT 'Payment notes with digits that pass the card check digit',COUNT(DISTINCT PayNum) FROM checked WHERE MOD(CheckSum,10)=0;
```

## The same amount twice in a day

(Owner, 2026-12-24: "Yes, always ask"; [owner-questions.md](../decisions/owner-questions.md#card-charges-and-eobs-2026-12-24).) Before a sale by any card company the program asks when the patient has a completed card payment of exactly that amount dated today, from any card company:
"This patient already has a card payment of this amount today. Charge again?". Before, only Global Payments V2 asked, and only about its own payments. The payment in the window doesn't count, since its own question comes first.
Not asked for a refund, a void, an authorization or an insurer's card.
`CardSameAmountL.Confirm` asks and `Payments.HasSameCardPaymentOnDate` looks, for the windows of all five card companies and CareCredit (`SameAmountTests.cs`); a No sends nothing.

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

**The first commit (46 to 49, 59 to 61, 63).** The new tests were run on the code as it was (the base, `68d2d0f15`): 19 of the 20 failed, each for the reason it names (two charges in one payment, the slip with the check's amount, the deposit without a payment,
the tax added twice); `Cancel_RemovesADepositWithoutItsPayment` failed because the window had nothing to remove a deposit with. The one that passed is the control: a sale after an authorization alone stays on
the same payment (`ASale_AfterAnAuthorizationOnly_IsTheSamePayment`). No card processor was called: PayConnect, PaySimple, X-Charge and Global Payments V1 and V2 were stand-ins.

Gate (2026-12-24): full build, no errors. AccountingTests 34, BACCTTests 50, BPAYTests 187, M2CLAIMRCVTests 54, M2ERATests 56, M2PAYWTests 33, M2RECURTests 55, MiddleTierMockTests 152, NoHqTests 147, S3aM1Tests 68,
VendorDirectTests 876 and VGPTests 78, all passed; ProjectFileTests 171 of 172 (1 skipped); OpenPmsApiTests 2267 of 2292 (24 skipped; `OperationsThatTakeNoSigner_AreNeverSentOne` failed on the base too and is fixed on
main since `d6b0cd926`).

**The other commits (50 to 56, 62, 64 to 69, the same amount).** On the code as it was, 23 more of the new tests failed, each for the reason it names: the number stored, logged and noted, the locked plan deleted, the charges
of a locked day undone, one line too many in the report, no question before the second sale. Three things are not proven that way. Two tests are controls (`AnotherAmountOrDay_IsNotAsked`,
`ARefundOfTheSameAmount_IsNotAsked`). `AutoClose_ComparesToTheCent` passed, because the insert it used stores cents; it now writes the fraction itself, and the comparison it tests is the one on which
`AutoClose_ADynamicPlan_ComparesToTheCent` failed. `CardNumberMaskTests` are about a class that did not exist.

Gate (2026-12-24), once for these commits together: full build, no errors. BAUDITTests 87, BPAYTests 212, M2ADJTests 26, M2PAYWTests 33, M2RECURTests 56, MiddleTierMockTests 152, NoHqTests 147, P262BillingTests 54, SheetTests 31,
SWMAPTests 24, VendorDirectTests 900 and VGPTests 78, all passed; FB2Tests 436 of 438, OpenPmsApiTests 2273 of 2297, PayPlanTests 30 of 31, ProjectFileTests 171 of 172, StatementTests 15 of 16 and UnitTests 1722 of 1725,
the rest skipped. (In that run one new test, `Run_DatedInLockedTime_IsRefused`, had filled in an amount the window refuses; corrected, and BPAYTests run again.)

## New texts

- "This payment already has an approved card transaction. Another charge or refund is saved as a payment of its own, dated today, and this payment stays as it is. Continue?"
- "This payment already had an approved card transaction, so the new one was saved as a payment of its own: $x, (date). The payment in this window stays as it was. To void the new one, open it from the
  account."
- "This payment already has an approved card transaction. Enter the CareCredit purchase as a new payment."
- "Only the last four digits of the card number are saved."
- "The Card Number has more digits than a card number. Enter the card number only."
- "This patient already has a card payment of this amount today. Charge again?"
- "These procedures have a sales tax adjustment already, so none was added:" and the procedures by date, code, tooth and description.

## Afterwards: bug 71

The Audit Trail's lines of a payment plan's charge name the plan and the charge ([section 9](../specs/api-ledger.md#9-bugs-found)): `PayPlanChargeLog`, from every window that adds, changes, zeroes or deletes one. Tests:
`PayPlanChargeLogTests` in `tests/BPAYTests`. Lines already written stay as they are.

## Afterwards: number 75

Together with the OpenPMS API's next version, which makes the charges of dynamic plans: a payment plan's charge that staff delete on the day it is dated stays deleted (owner, 2026-12-24; [section 9](../specs/api-ledger.md#9-bugs-found)), and a charge moved to another date is not made a second time for the date it had.

- **Schema:** the SQL step `db/migrations/2026122401_pay_plan_periods_skipped.sql` creates the program's own table `payplanperiodskipped`, declared in `PayPlanPeriodSkippedTables`; `new-database.sql` regenerated, 474 tables; the
  adoption rules and the runbook name it. No Open Dental table changes, no layout change, no new text.
- **Code:** `PayPlanPeriodsSkipped` alone reads and writes it. `PayPlanCharges.Delete`, `DeleteDebitsWithoutPayments` and the `Update` that takes the charge as it was mark the period, so every window does; `DeleteMany` and the other
  `Update` mark nothing. `PayPlanEdit.GetListExpectedCharges` and `IssueChargesDueForDynamicPaymentPlans` leave a marked period out.
- **Tests:** `PayPlanPeriodsSkippedTests` in `tests/BPAYTests` and `PayPlanPeriodSkippedStepTests` in `tests/ForkMigrationTests`. Without the marking, 9 of the 12 in BPAYTests
  failed; the other three are controls (what marks nothing, and a scan of the windows). With it, all 12 pass, with the 20 other payment plan tests of BPAYTests and the step's 5.
- **The program's part alone is not enough.** The API makes the charges that are due, when a plan is opened and in its nightly run. Until its next version reads the table, it makes the deleted charge again.

## Afterwards: numbers 87 and 90

Both of [section 9](../specs/api-ledger.md#9-bugs-found), 2026-12-25. No schema change, no layout change, no new text.

**87, the stop date of quarterly and yearly repeating charges** (`RepeatCharges.GetBillingDatesHelper`). The dates that it works out are shown nowhere: the Account module and Edit Repeat Charge show the start date, the stop date and the
frequency, and the window that starts the run shows what the API's run reports. The run itself is the API's, so its part must be there too. `StopDateTests` in `tests/M2RECURTests` (7): quarterly and yearly, without a stop date, the day
before, on and after the billing date, with billing cycle days on and off, through the run too, and the monthly rule as it was. Without the fix all of them fail but the monthly one.

These charges were billed after their stop date. For an administrator, read-only; the program changes nothing by itself:

```sql
SELECT r.PatNum,r.RepeatChargeNum,r.ProcCode,IF(r.Frequency=1,'quarterly','yearly') AS Frequency,r.DateStart,r.DateStop,p.ProcNum,p.ProcDate,p.ProcFee
FROM repeatcharge r
INNER JOIN procedurelog p ON p.RepeatChargeNum=r.RepeatChargeNum
WHERE r.Frequency IN(1,2)
AND r.DateStop>'1880-01-01'
AND p.ProcDate>r.DateStop
AND p.ProcStatus=2
ORDER BY r.PatNum,p.ProcDate;
```

A charge whose stop date was typed later than the procedure is on the list too, and may be right. One whose repeating charge was deleted since is not.

**90, Apply to Recurring Charge on a stored payment** (`FormPayment`, `RecurringCharges.ApplyPayment`). The card is the one that is chosen when the box is checked. Before, a new payment took the one that the list showed at Save, which is
another one when a new card was charged and saved in between. The mark's own rule in the run is unchanged: only a marked payment above $0.00 with a row for the card counts. `RecurringMarkTests` in `tests/BPAYTests` (5) drives the window
itself and asks the run's list of cards that are due. Without the fix all of them fail but the one of a new payment.

These payments are marked and joined to no card, for patients with a card that is charged regularly. For an administrator, read-only:

```sql
SELECT p.PatNum,p.PayNum,p.PayDate,p.RecurringChargeDate,p.PayAmt
FROM payment p
LEFT JOIN recurringcharge r ON r.PayNum=p.PayNum
WHERE p.IsRecurringCC=1
AND p.PayAmt>0
AND p.RecurringChargeDate>'1880-01-01'
AND r.RecurringChargeNum IS NULL
AND EXISTS(SELECT 1 FROM creditcard c WHERE c.PatNum=p.PatNum AND c.ChargeAmt>0)
ORDER BY p.RecurringChargeDate DESC,p.PatNum;
```

For one of the last two months, before the next run: open the payment, clear Apply to Recurring Charge, choose the card, check the box again, choose the same date, and save. The next run may still charge the card otherwise. For an older
one, look whether the card was charged for the same period as well: that payment is in the patient's account, made by the recurring charges.

## Afterwards: number 88

[Section 9](../specs/api-ledger.md#9-bugs-found), 2026-12-25: a quarterly repeating charge is billed every three months, counted from the patient's last charge. It was every four, counted from the start date. No table or column changes,
one row in the program's own settings table (step 2026122520), no layout change, no new text.

`RepeatCharges.RunRepeatingCharges` reads the last charge of each quarterly one (`GetDatesLastCharge`), and `GetBillingDatesHelper` counts from it. Counting by three from the start date would have been wrong for charges that ran with four
months: with a start on 2026-01-01 and a last charge on 2026-09-01, the next one would have been 2026-10-01, a month later. The run is the API's, so its part must be there too; the program's own is reached from tests only.
`QuarterlyTests` in `tests/M2RECURTests`: a new charge for a year, the first run after the change on eight days, one whose January was charged already, backdating off, billing cycle days, the end of a month, a manual charge, a new start date
with a stop date, two charges of one patient, and the other frequencies as before.

The API's version with this can be installed before the program's release. Its run therefore looks for the row `RepeatChargeQuarterlyThreeMonths` in `forksetting`, which step 2026122520 writes: with it, three months from the last charge; without
it, four months, as before. The program always counts three and doesn't read the row (`ForkSettingKeys`).

These patients are charged more often from the first run on. The practice's list before the release, for an administrator, read-only, numbers only: every active quarterly charge, its amount, its last charge, and the date of the next one by the
new count. A date that has passed is one that the next run still adds. Empty: none before the stop date.

```sql
SELECT t.PatNum,t.RepeatChargeNum,t.ProcCode,t.ChargeAmt,t.LastCharge,IF(t.DateStop>'1880-01-01' AND t.NextCharge>t.DateStop,NULL,t.NextCharge) AS NextCharge
FROM (
	SELECT d.*,IF(d.Date1<=d.Oldest OR d.Date1<d.DateStart,LEAST(LAST_DAY(d.Month1+INTERVAL 3 MONTH),d.Month1+INTERVAL 3 MONTH+INTERVAL d.BillDay-1 DAY),d.Date1) AS NextCharge
	FROM (
		SELECT m.*,LEAST(LAST_DAY(m.Month1),m.Month1+INTERVAL m.BillDay-1 DAY) AS Date1
		FROM (
			SELECT f.*,f.Month0+INTERVAL 3*GREATEST(0,FLOOR(PERIOD_DIFF(DATE_FORMAT(f.Oldest,'%Y%m'),DATE_FORMAT(f.Month0,'%Y%m'))/3)) MONTH AS Month1
			FROM (
				SELECT r.PatNum,r.RepeatChargeNum,r.ProcCode,r.ChargeAmt,r.DateStart,r.DateStop,c.LastCharge,
					IF(c.LastCharge>=r.DateStart,CAST(DATE_FORMAT(c.LastCharge,'%Y-%m-01') AS DATE)+INTERVAL 3 MONTH,CAST(DATE_FORMAT(r.DateStart,'%Y-%m-01') AS DATE)) AS Month0,
					IF(s.PrefNum IS NULL,DAY(r.DateStart),GREATEST(1,p.BillingCycleDay)) AS BillDay,
					CURDATE()-INTERVAL 1 MONTH-INTERVAL 20 DAY AS Oldest
				FROM repeatcharge r
				INNER JOIN patient p ON p.PatNum=r.PatNum
				LEFT JOIN preference s ON s.PrefName='BillingUseBillingCycleDay' AND s.ValueString IN('1','true')
				LEFT JOIN (
					SELECT RepeatChargeNum,MAX(ProcDate) AS LastCharge
					FROM procedurelog
					WHERE RepeatChargeNum<>0
					AND ProcStatus=2
					GROUP BY RepeatChargeNum
				) c ON c.RepeatChargeNum=r.RepeatChargeNum
				WHERE r.Frequency=1
				AND r.IsEnabled=1
				AND r.DateStart>'1880-01-01'
				AND (r.DateStop<'1880-01-01' OR r.DateStop>=CURDATE())
			) f
		) m
	) d
) t
ORDER BY t.PatNum,t.RepeatChargeNum;
```

With backdating of repeating charges off (Preferences), a date that has passed is not added, and the next one is three months later.

## Afterwards: number 89

[Section 9](../specs/api-ledger.md#9-bugs-found), 2026-12-25: work that was paid ahead is owed again when the money is given back after it was completed. No schema change, no layout change; the texts are in section 9.

`PrepaymentsGivenBack` (`OpenPmsDentalBusiness/Misc`): `Plan` has the rules, on lists and without a database; `Write` reads, plans and stores. It is called by `Payments.InsertVoidPayment`, `InsertReturnXWebPayment` and `Delete`, and by Edit
Payment (`FormPayment.GivenBack.cs`) for a refund and for a changed split. For $80.00 paid ahead and voided after the completion:

| Payment | Split | On | Type | Balance | Hidden type |
|---|---|---|---|---|---|
| the prepayment | +80.00 | nothing any more | hidden | | |
| the completion's transfer | -80.00 and +80.00 | nothing, the crown | hidden, none | 0.00 | 0.00 |
| the void | -80.00 | nothing | hidden | 0.00, as before | -80.00, as before |
| **new:** the transfer that takes it back | +80.00 and -80.00 | nothing, the crown | hidden, none | **80.00** | **0.00** |

Tests in `tests/BPAYTests`: `PrepaidGivenBackFirstTests` (3) shows the fault itself, on the program's own rows without the new transfer, and needs nothing of the fix; `PrepaidGivenBackTests` has the rules, the words, and the void, the return
and the delete with the balance; `PrepaidGivenBackWindowTests.cs` has the window: Cancel, a refund with its own date, a cancelled refund, a split lowered and raised, and a void in PayConnect's window.

When somebody deletes the completion's transfer afterwards, Database Maintenance's "Paysplits attached to deleted prepayments" lists the two splits of the transfer that took it back ("Manual fix needed", with the patient, the day and the
amounts). That is right: they take back what is no longer there, and belong deleted too.

Families whose hidden unearned money is below zero have had this, or staff moved money there by hand. For an administrator, read-only; look at each account first, nothing is changed by itself:

```sql
SELECT patient.Guarantor,ROUND(SUM(paysplit.SplitAmt),2) AS Hidden
FROM paysplit
INNER JOIN patient ON patient.PatNum=paysplit.PatNum
INNER JOIN definition ON definition.DefNum=paysplit.UnearnedType AND definition.Category=29 AND definition.ItemValue<>''
WHERE paysplit.ProcNum=0
AND paysplit.AdjNum=0
AND paysplit.PayPlanNum=0
GROUP BY patient.Guarantor
HAVING Hidden<0
ORDER BY Hidden;
```

## Afterwards: numbers 96 to 98 and 100 to 104

[Section 9](../specs/api-ledger.md#9-bugs-found), 2026-12-27: what a dynamic plan takes off the account is what it charges. No schema change, no layout change, no new text.

Compared with the code before, on the API trial's made-up practice (288 families, four of them with a dynamic plan): of the families without one, the aging of one and of all, the aging as of a past day and the lines of the Account are the same
to the cent in every version of payment plans, but for the one with a procedure of 0 units (number 100), which now has what its Account shows. The service date view differs where numbers 100, 102 and 103 say so.

Speed, on 60,000 patients with 900,000 payment splits and 4,000 dynamic plans (before, after): the aging of all 53 s, 29 s; the aging of 100 families with a plan 1.2 s, 0.16 s; the credits for their Accounts 0.85 s, 0.16 s. The amounts are
looked up for each item of the plans. Nearly every split has no adjustment, so the server took the index for useless and would have read every split for each adjustment on a plan: the query says `paysplit.AdjNum>0` too,
with which the server takes the index (as fast as with the index named in the query, without depending on its name), and `SplitsOfAnAdjustment_AreLookedUp` checks it with EXPLAIN.

Tests: `tests/BPAYTests/PlanCreditTests`: a family aged alone, with the payer's family and with all, the Account, a statement and the service date view, for a procedure and an adjustment, in versions 2 and 3; eleven cases in which the
charges, the aging, the Account, the service date view and the Payment Plans report have to say the same; the Overcharged report with its Fix and the warning in the plan's window; work with a later date; a quantity of 0; a plan's guarantor of another family and a plan of two members; a capitation claim; what is left for Unearned Income; a payment that is on the plan itself.

## Afterwards: "All" in the two aging reports

2026-12-27. No schema change, no layout change, no new text.

In Aging of A/R and Insurance Aging, "All" for a user who is limited to clinics took only the clinic that was marked in the list below, which "All" hides: the one they work in. The report was short by their other clinics, and nothing said so.
**Fixed** (`Clinics.GetClinicNumsOfAll`): every clinic of theirs, hidden ones too, as "All" counts hidden clinics for everybody else, and the patients without a clinic (owner, 2026-12-27). For all others "All" is no limit: every clinic, the patients without one and,
since 2026-12-29, those whose clinic is gone.

Tests: `tests/ODOPTSTests/AgingReportClinicsTests` (4), both windows with the clinics they ask for.

## Afterwards: the order of money that is on no charge

2026-12-27. No schema change, no layout change, no new text.

What is attached to nothing, or is more than its charge, pays the open charges. The splits of payments and the insurance payments by total were read without an order, and which of them comes first decides which charge is paid: two computers could show another charge as open, and Auto Split could choose another one.
**Fixed** (`PaymentEdit.OrderPaySplits`, `ClaimProcs.GetOutstandingClaimPayByTotal`), with the order of the OpenPMS API: insurance payments by total by the number of their first row; then splits by patient and number; last the splits of other patients that came with a payment plan, by date, plan and number. Splits that are not stored yet keep their place, before the stored ones. What is attached to a charge still counts on that charge first.

Tests: `tests/BPAYTests/CreditOrderTests` (3), each with the same rows read in another order.

## Afterwards: what counts as a card company's no

2026-12-28. No schema change, no layout change. New texts, English only.

A sale, refund or void that a card company answered with an error of its own was "declined" or "not voided" in some places, although it may have gone through. **Fixed** with one rule for every company, `CardAnswer`
(`OpenPmsDentalBusiness/VendorDirect`):

| Answer | What it is |
|---|---|
| An approval | Yes |
| 4xx other than 408, 409 and 429; the company's own refusal | No |
| The connection was never made | Not sent |
| 3xx, 408, 409, 429, 5xx; a connection lost after sending; an answer that can't be read, or has no payment, ID or status in it; the codes 007 (a part approved) and 102 (still running) of X-Web and Global Payments V1 | Not known |

- "Not known" is looked up where the company has a way: PayConnect's list by our invoice number, PaySimple's by the order number (a sale) or the payment's ID (a void, a return). Else it is a charge in doubt: the payment's
  amount stays, the note and the Audit Trail name it, and staff check before the card is run again. The ledger saved through the API gets the outcome "unknown".
- A part approved (007): from the terminal and in a direct call it was taken for a decline, and the row of a payment page stayed open until it expired. Now the row is settled with the approved amount, the window names the amount, and
  a page that was closed raises the alert that an approval raises.
- The program's own run of recurring charges (only the tests run it) marks such a card failed, never declined, and makes no $0 payment.

Tests: `tests/BPAYTests/CardAnswerTests`: the table of the rule, every company with every such status, answers without their payment, the codes, the payment window and the recurring charges.

PayConnect's payment form that was left without its message is the same: only "no such transaction" (HTTP 404 by the company's document) says that the card was not charged. Any other answer without a status makes a
charge in doubt with the order ID, and the payment window goes on with it. Test: `APaymentFormThatIsLeft_IsNotChargedOnlyWhenPayConnectSaysSo`.

## Afterwards: the clinic of a card transaction

2026-12-28. No schema change, no layout change, no new text.

With clinics, each may have its own account at the card company, and a transaction is known only to the account that made it. A refund, a void and a capture through Global Payments V1's web service, and a void and a return through
X-Web, were sent with the account of the patient's clinic; so was a sale on Global Payments V1's page. **Fixed:** a sale is the payment's clinic's, as at the terminal; what follows a charge goes to the clinic on the charge's own
row (`XWebResponses.GetFirstOfTransaction`), else to the payment's. A payment without a clinic uses the practice's own account (clinic 0), which its card button asks for already. A saved card is charged, changed and deleted on the
account that saved it (`EdgeExpress.CNP.GetClinicNumOfAlias`: the row of the page's answer, else the card's own clinic); an old card without a clinic is charged on the payment's account, and changed and deleted as before.

Tests: `tests/BPAYTests/ClinicOfChargeTests` (4).

## Afterwards: three more of the card windows

2026-12-28. No schema change, no layout change, no new text.

- **The terminal of Global Payments V1** had .NET's own limit of 100 seconds, though its program answers only when the patient is done; what came later was a charge in doubt. It has 190 seconds now, as PayConnect's terminals.
  The payment window waits for it as before, so it may wait that much longer. Test: `ATerminal_HasAsLongAsTheOthers`.
- **An insurer's card in PayConnect's window** came with an empty patient, which the window didn't notice: it offered Auth, Save Card and the signature. None is offered now; Void and Refund stay, because a card may be
  charged by mistake, and they work without a patient. Save Card came back too when the transaction type was changed, also where the practice prevents saving cards. Tests:
  `AnInsurersCard_PayConnectOffersOnlyWhatWorksWithoutAPatient`, `AnInsurersCard_IsVoidedAndRefundedThroughPayConnect`.
- **A card saved with Global Payments V2** has its token in `XChargeToken`, so deleting it, or changing its expiration date, asked Global Payments V1 or X-Charge when one of them was on; they don't know it, and the card
  stayed. It is deleted and changed here only now (`CreditCard.IsGlobalPaymentsV2`): the program has no call of V2's for it. Test: `AGlobalPaymentsV2Card_IsDeletedAndChanged_WithoutAnotherProcessor`.

## Afterwards: a void or refund and the saved card

2026-12-28. No schema change, no layout change, no new text.

PaySimple's window saves the card after every approval, unless "One-Time Payment" is ticked, and for a selected saved card the box is off and can't be ticked. After a void or a return it did so too, with PaySimple's
answer, which names the card or bank account of the payment that was given back. The number is typed, so that can be another one than the card that is selected: the saved card then had the other one's token, and
its next charge, a recurring one too, went there. **Fixed:** a void or a return saves nothing.

The other companies' windows:

| Window | A void or refund and the saved card |
|---|---|
| X-Charge | A selected card without a token of its own got the one X-Charge answered with, also after a void or a return on another card. **Fixed**: only after a charge, or a return for which the card's own number was sent |
| PayConnect | Saves nothing: its box is hidden and asked again before the card is saved |
| Global Payments V2 | Saves only after a sale at the terminal |
| Global Payments V1 | Makes a new card when staff ask for it; never changes one that there is |
| X-Web | A return is made on the selected card itself; a new expiration or number in the answer is that card's. A void saves nothing |

Tests: `tests/BPAYTests/GiveBackTests`: `PaySimple_AVoidOrReturn_LeavesTheSelectedCardAsItIs`, `PaySimple_AVoidWithoutASavedCard_SavesNone`, `XCharge_AVoid_GivesTheSelectedCardNoToken`.

## Afterwards: PaySimple gives back the whole payment

2026-12-28. No schema change, no layout change. A new text, English only.

PaySimple has no amount for a void or a return: it gives back the whole payment. Its window hides the amount for both and said only that it can't be undone; a return of $50.00 typed for a payment of $120.00 became one of
$120.00 without a word. **Changed:** the same question says it. When the payment is on the patient's account and has another amount than was entered, it names the amount: "PaySimple always gives
back the whole payment, $120.00."; when no payment there has the number, and for an insurer's card, "whatever amount was entered"; when the amounts are the same, nothing is added.

`PaySimpleOriginal` (new) finds the payment by PaySimple's number, in its note or, for a bank account, on the payment itself; the amount is that of PaySimple's answer in the note, since the payment may have been changed.
The window reads the patient's payments in the background when Void or Return is chosen; as long as they are not there, the question says "whatever amount was entered".

Tests: `tests/BPAYTests/GiveBackTests`: `PaySimple_SaysThatTheWholePaymentGoesBack`, `PaySimple_TheOriginal_IsFoundByItsNumber`.

## Afterwards: a sale on a saved card at PaySimple

2026-12-29. No schema change, no layout change, no new text.

- **The receipt** of a sale on a saved card or bank account had the last four digits of PaySimple's number for it, not of the card. `FormPaySimple` now gives the receipt the masked number that the window shows, as the
  receipt of a recurring charge has it. A receipt without a number no longer runs into the next line.
- **An answer without the account's number** (`AccountId`) was written onto the saved card as 0. `PaySimple.PostPaymentReconciled` now answers with the account that was charged.
- **The clinic of a saved card** (`creditcard.ClinicNum`) says whose PaySimple account a removal asks. It was set for a new row only: a card that another clinic had written down, or whose number was cleared, got its new
  number from the account of the payment's clinic and kept the old clinic. `PaySimple.SetToken` sets both, in the window, in a sale and in a recurring charge.
- **A bank account entered on such a row** kept the row's `CCSource`, so that it was charged as a card the next time. It is `PaySimpleACH` now.

While the ledger is saved through the OpenPMS API, the card is stored with the transaction's result: the API sets these.

Tests: `tests/BPAYTests/GiveBackTests`: `PaySimple_ASaleOnASavedCard_ShowsItsDigits_AndKeepsIt` and `PaySimple_ANewNumberOnASavedCard_IsOfTheClinicThatChargedIt` (a card and a bank account each).

## Afterwards: "not found" is not "not charged"

2026-12-29. No schema change, no layout change. The program's own run of recurring charges (which only the tests can start) was read for a charge without an answer that is taken for a "no":

| Processor | An answer that is lost | Result |
|---|---|---|
| PaySimple, PayConnect | looked up by our number; not in the list, or the list can't be read | not known, no payment of $0 (as it was) |
| Global Payments V1, X-Web | not looked up | not known (as it was) |
| Global Payments V2 | not looked up; the charge is marked, and the card isn't charged again until a person has confirmed it | not known (as it was) |
| X-Charge's program | no result file | failed, no payment; the message now says to check first |
| X-Charge's program | a file without a result | **was a decline with a payment of $0; corrected:** not known, no payment |

Test: `tests/BPAYTests/CardAnswerTests`: `ARecurringCharge_WithoutAResultOfXCharge_IsNoDecline`.

## Afterwards: a void or a return at PaySimple needs only the number

2026-12-29. No schema change, no layout change, no new text. `FormPaySimple.VerifyData` asked for a card number, an expiration date and a name for every transaction. PaySimple's void and return go by the payment's number
alone, so staff typed the card for nothing; with a saved bank account selected the card's box is empty and locked, and neither could be made. The window now checks the Ref Number, the payment type and the settings.
For a void or a return it doesn't ask either whether the X-Charge card on file is to be replaced, and "Cannot add a new credit card." no longer stops one.

Tests: `tests/BPAYTests/GiveBackTests`: `PaySimple_AVoidOrReturn_NeedsOnlyTheNumber`, and `PaySimple_AVoidOrReturn_LeavesTheSelectedCardAsItIs` with a bank account.

## Afterwards: a saved card used at one of PayConnect's terminals

2026-12-29. No schema change, no layout change, no new text. With a saved card selected and "Save Card" ticked, a sale or an authorization on a counter terminal writes the token of the card that was used there onto the
saved card. The token is known in the account of the payment's clinic, but the card kept its old clinic. `FormPayConnect2.SaveCreditCard` now sets the clinic with a new token, as `PaySimple.SetToken` does. A card that has
a token of X-Charge or Global Payments V1 too keeps its clinic: their calls go by it, and a card has only one.

While the ledger is saved through the OpenPMS API, the card is stored with the transaction's result: the API sets the clinic.

Test: `tests/BPAYTests/GiveBackTests`: `PayConnect_ATerminalSaleOnASavedCard_GivesItTheClinicThatChargedIt`.

## Afterwards: a new expiration date that the processor refuses

2026-12-29. No schema change, no layout change; one text is new: "There was a problem updating the credit card.  The card stays as it was.  Please try again." `FormCreditCardEdit` tells Global Payments V1 or X-Charge a new
expiration date of a saved card.

- **Global Payments V1:** after a refusal the window showed its message and saved the new date all the same. The processor kept the old one, so the next charge was refused, and nothing here said why. Nothing is saved now, and
  the window stays open.
- **X-Charge:** a refusal took the typed changes back without a word, and without a result file the window ended with an error. Both have the message now, and what was typed stays in the window.
- **The processor is asked only when the month or the year changes.** It was also asked when only the masked number or the day changed (a card added at a terminal can have the last day of the month, the window writes the first), so that
  with a refusal an address could not have been saved.

Test: `tests/BPAYTests/CardChargeWindowTests`: `AnExpirationThatTheProcessorRefuses_IsNotSaved`.
