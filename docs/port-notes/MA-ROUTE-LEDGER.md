# Port note: MA-ROUTE-LEDGER, the ledger through the OpenPMS API, switched off

Design: [api-ledger.md](../specs/api-ledger.md) (7.5 says how it was built), part of the [migration plan](../specs/api-migration.md); rows go through the [adapter](API-ROWS.md). A feature of the fork's own.
Specification: OpenPMS-Dental-API `7e03c22`, for its second round `8bd0e09`. Adjustments, sales tax and installment plans are served since the service `527b3abb` and read there ([below](#adjustments-and-installment-plans-read-in-the-service)).
**The program is unchanged:** `ApiArea.Ledger` is not in `ApiRouting.AreasInThisBuild`, so every save below still runs the program's own code. Fixed with the area off too: bugs 72 to 74, 76, 77 and 79
([section 9](../specs/api-ledger.md#9-bugs-found)).

Routed, a save makes no direct write of these tables, signals nothing, works out no aging and writes no log line; the API does all of it. A refusal is shown in the API's words, nothing is saved, and the window stays open.

## The rules for money

- **A new payment, plan or deposit is not stored before it is saved.** The program made the row first and deleted it on Cancel; routed, there is none until the save (a deposit slip that is printed first is a draft of the API).
- **An approved card is never lost.** Before a card company is asked the transaction is started (`startCardTransaction`: every check and question) and marked as sent (`sendCardTransaction`); what it answered follows
  (`recordCardTransactionResult`), and the API then writes the payment. When that answer does not reach the API, or is refused, the window says "The card was charged. The payment is not recorded yet. Do not run
  the card again.", keeps it, and tries again with Save and with the next card. This computer keeps it too (`CardResults` in the program's local folder), and sends it with the next card, the next payment window or the next result, also after a restart: a file for each, protected by
  Windows for the Windows user, with the transaction's numbers, the amount, the payment's note, the receipt and the notes of a refund's adjustments; no patient, no whole card number, no token. When Windows can't protect it, the file has the numbers and the
  amount alone. A card that was to be saved can't be kept: staff are told once, with the patient's name, to add it again.
  A result goes only to the database it was made with. One that the API refuses for good (400, 404, 422) is not sent by itself any more, and staff are told at once, with the patient, the amount, the company's number and the
  time, to enter it by hand. Nothing is written beside the API.
- **A save sent again is the same save.** Each keeps its Idempotency-Key until its answer came; an insert changed since is refused rather than made twice. A card's result is known by the transaction's reference.
- **Nobody knows** (no answer, or a window closed on a payment form) is recorded as that, with the API's alert; it is never a decline.
- Permissions, dates, locks, Transworld and the amounts are asked by the windows as before, before anything is sent, and the answers go with the save. The one question that moved is the same amount twice in a day: the API
  asks it when a card is started, in the program's words, and the program does not ask it a second time. An insurer's card is not asked, by either.

## Tables and saves

DI/ is `OpenPmsDentalBusiness/Data Interface/`, F/ `OpenPmsDental/Forms/`. The code is in `OpenPmsDentalBusiness/Api/Ledger`. The tests are in `tests/OpenPmsApiTests`: **A** `LedgerAdjustmentTests`, **P**
`LedgerPaymentTests`, **L** `LedgerPayPlanTests`, **C** `LedgerChargeTests`, **K** `LedgerCardTests`, **M** `LedgerMaintenanceTests`; **W** is `CardRoutedTests` in `tests/BPAYTests`, on Edit Payment itself.

| Table or save | Method or window routed | Operation | Test |
|---|---|---|---|
| `adjustment`: one, with its changes to splits; Delete | F/FormAdjust; DI/`Adjustments` | `createAdjustment`, `updateAdjustment`, `deleteAdjustment` | A |
| many at once; sales tax | F/FormAdjMulti; the Account module | `createAdjustments`, `createSalesTaxAdjustments` | A |
| `payment` with all its `paysplit` rows, its accounting transaction, its recurring charge, a plan's overpayment; Delete | F/FormPayment | `savePayment`, `getPaymentWhole`, `deletePayment` | P, W |
| a refund with the adjustments of work not performed | the Account module, F/FormPayment | `refundPayment` | P |
| Income Transfer Manager | F/FormIncomeTransferManage | `createIncomeTransfer` | P |
| `deposit` with its payments; the QuickBooks mark; Delete | F/FormDepositEdit | `saveDeposit`, `getDepositWhole`, `deleteDeposit` | P |
| an insurance payment's automatic deposit | F/FormClaimPayEdit | `createClaimPayment`, `updateClaimPayment` (claims) | P |
| `payplan`, `payplancharge`, `payplanlink`: a dynamic plan; Close; Delete | F/FormPayPlanDynamic | `saveDynamicPayPlan`, `getPayPlanWhole`, `deletePayPlan` | L |
| an insurance plan or an older patient plan, with its charges and adjustments | F/FormPayPlan | `saveStaticPayPlan` | L |
| production off a plan; the next charge now; one charge changed, deleted, zeroed | the same windows, F/FormPayPlanChargeSelection, the Account module | `removePayPlanProduction`, `issueNextPayPlanCharge`, `updatePayPlanCharge`, `deletePayPlanCharges`, `zeroPayPlanCharges` | L |
| Close Paid Payment Plans; Overcharged Payment Plans, Fix | `FrmPayPlansClose`; F/FormRpDPPOvercharged | `closePaidPayPlans`, `offsetOverchargedPayPlans` | L |
| a plan's signature | F/FormSheetFillEdit | `getPayPlanSignature`, `signPayPlan` | L |
| `payplantemplate`, `installmentplan`: a row | DI/ each class's `Insert`, `Update`, `Delete` | create, get, update, delete of each | L |
| `repeatcharge` with `patient.BillingCycleDay`; Add Manual; Edit Multiple | F/FormRepeatChargeEdit, FormRepeatChargeEditMulti; the Account module | `saveRepeatCharge`, `deleteRepeatCharge`, `addRepeatChargeNow`, `updateRepeatChargeAmounts` | C |
| `recurringcharge`: Delete Pending | F/FormRecurringChargesHistory | `deletePendingRecurringCharge` | C |
| Billing/Finance Charges, Late Charges: Run and Undo | F/FormFinanceCharges, FormLateCharges | `runFinanceCharges`, `undoFinanceCharges`, `runLateCharges`, `undoLateCharges`, `getBillingChargeRun`, `cancelWorkflowRun` | C |
| a card at the desk: sale, force, debit, authorization, refund, void | F/FormPayment with X-Charge, PayConnect, PaySimple, Global Payments V1 (terminal, web page) and V2; X-Web in F/FormPayment and FormXWebTransactions | `startCardTransaction`, `sendCardTransaction`, `recordCardTransactionResult`, `getCardTransaction` | K, W |
| an insurer's card | F/FormClaimPayEdit | the same | K, W |
| CareCredit's purchase | F/FormPayment | `openCareCreditPage` with the payment as a draft | K |
| `creditcard`: a new one, a copy, changes, Delete, Move, the order | F/FormCreditCardEdit, FormCreditCardManage, FormRepeatChargeEdit | `createCreditCard`, `updateCreditCard`, `getCreditCard`, `deleteCreditCard`, `moveCreditCard`, `setCreditCardOrder` | K |
| a card stored by a card company, alone or with a sale | F/FormCreditCardManage; the card windows | a `SaveCard` transaction; the sale's result | K |
| the default procedures on every card | DI/`CreditCards.SyncDefaultProcs` | `setDefaultCardProcedures` | K |
| `payterminal`: a row | DI/`PayTerminals` | create, get, update, delete of it | K |
| `xchargetransaction`: a report | F/FormXChargeReconcile | `importXChargeTransactions` | K |
| Database Maintenance: 13 checks, these tables' part of [the checks over every table](MA-ROUTE-TASKS.md#checks-and-tools-over-every-table), Detach Invalid Payment Plan Payments, Conversion Payment Dates | DI/`DatabaseMaintenances` (Fix; Check only reads) | `runLedgerMaintenanceCheck`, `detachInvalidPayPlanPayments`, `moveConversionIncomeTransfers` | M |

Every other writer of these tables starts with `LedgerCalls.CheckDirect` and stops when the area is on (`Writers_ThatWouldWriteBesideTheApi_Stop` in A, P, L, C; `DirectWriters_Stop` in K).

The list of card transactions and its settling (`listCardTransactions`, `settleCardTransaction`, `resolveRecurringChargeInDoubt`) have [a window of their own](#card-transactions).

## Not routed

| Part | What it is | What it needs |
|---|---|---|
| `xwebresponse` | the row of X-Web and of Global Payments V1's page while its answer is awaited, and the answer | stays the program's; its number goes with the result, and the API links the payment to it |
| Payments and splits that other saves make: completing, reopening or deleting a procedure, breaking an appointment, receiving a claim | their guards stop them | the areas of procedures, appointments and claims, on before or with this one |
| Family Balancer | its guard stops it (`Payments.Insert`) | nothing calls it from a window; `createIncomeTransfer` when it is needed |
| X-Charge's own reference | the receipt number stays `Pat<number>`, by which the reconcile window finds the patient | nothing: the transaction's reference is in the message and the alert |

## Entered again since

A save stopped before its payment, adjustment or saved card was there, and the same user then entered one for the same patient by another request: the first request sent again is 409 `entered_since`. `LedgerCalls.Save` keeps its key and
asks (`EnteredSinceQuestion`), with nothing chosen beforehand. **The same one:** `settleLedgerSave` `Close`, nothing more is saved, and the window closes and shows the one that is there. **Two:** `Finish`, also when it is answered 409
`needs_request`, and the same request goes out once more with the same key. No answer: the window stays open. What the API names is taken only as `/payments/`, `/adjustments/` or `/creditcards/` and a number; else the refusal is said
in words. [The design](../specs/unfinished-ledger-saves.md) has also what a card company's kept answer does.

## Mixed saves

| Save | Beside it | If the other part fails |
|---|---|---|
| Any card | the card company, between `sendCardTransaction` and the result | as above: kept, and sent again |
| Card, Cancel after a charge | what was typed since is saved first, then the void is started, asked for and recorded | the window stays open, or the payment stays charged; staff are told which |
| Edit Deposit Slip, Send to QuickBooks | QuickBooks first or last, as before; then the mark | the mark is set by the next Save |
| Edit Credit Card, Delete | the card company forgets the card first, then the API deletes it | Delete again; the card company says that it does not know the card, which is as good |
| Finance and Late Charges | a run of the API's job, watched by the window | the run goes on; the window says so |

## Every difference from the program

Each is a **bug** the move fixes (its number in section 9 of the [design](../specs/api-ledger.md#9-bugs-found)), a **decision** of the owner, or **to close**, by the API or by the program (its number in the lists below). The first column numbers the rows for the trial's lists ([api-trial.md](../specs/api-trial.md)).

| # | What | The program | Routed | Verdict |
|---|---|---|---|---|
| 1 | Someone else changed the same payment, split, plan, charge, deposit or card since the window opened | the last save wins | refused, with a message | OWNER ("Refuse with a message", [2026-11-29](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29)) |
| 2 | The API does not answer | (the database is there) | the save is refused; what was entered stays | OWNER ("Unavailable until back", the same day) |
| 3 | Two people save payments of one family at the same moment | both | the second is asked to press Save again | OWNER (the first row's rule) |
| 4 | A card run without an answer, or a program stopped in between | a line in the Audit Trail; nothing when the program stopped | the API knows of it from before it was sent: the list, an alert | BUG 4 |
| 5 | A declined card | a line in the Audit Trail | in the list of card transactions, and a line | OWNER ("Only in the card list", [2026-12-23](../decisions/owner-questions.md#card-payments-time-cards-accounting-and-screenings-2026-12-23)) |
| 6 | The splits of a card approved for less than was asked | the window keeps the typed ones, and Save asks to correct them | the window shows them as they were stored, cut to the amount | BUG 1's rule: what is stored is shown |
| 7 | Global Payments V1's web page approves less | the payment has the amount typed | the amount approved | BUG 73 |
| 8 | A void typed as a new payment (the card was charged on another one) | recorded as a payment of its own | the same; X-Charge's asks first whether a refund is voided, because the payment's sign goes with the start | none, CLOSED 1 |
| 9 | X-Charge's Adjustment | changes the payment's amount | the same (`Adjust`), from the payment that has the charge; on a deposit it is refused before X-Charge is started | none, CLOSED 2 |
| 10 | The surcharge of a void | the opposite of the payment's | not sent; the API turns the payment round | none, CLOSED 3 |
| 11 | A card whose charge was declined at Global Payments V1's terminal, but whose token came with it | saved | the same | none, CLOSED 4 |
| 12 | Procedures of a card saved with a sale | the default ones; none for one from Global Payments V1's page | the same: the API knows where a card is from | none, CLOSED 5 |
| 13 | No amount typed, for the terminals of X-Charge and Global Payments V1 and for PayConnect's payment form | the payer or the terminal gives it | the same: it comes with the result | none, CLOSED 6 |
| 14 | PayConnect's payment form closed without its success message | nothing is said | PayConnect is asked by the order number: charged, the window stays open; not known, an alert | BUG 74 |
| 15 | CareCredit: the payment before the purchase is made | stored, and deleted or kept by the window | none, until CareCredit has the purchase, days later too | BUG 5, OWNER (section 10, 2) |
| 16 | A new repeating charge entered by a distributor | its columns are saved, and it may go to another customer | the same, where `DistributorKey` is on | none, CLOSED 7 |
| 17 | Add Refund with another day, a check number, a bank or a surcharge | one save | one save | none, CLOSED 8 |
| 18 | Add Refund to a card for work not performed, voided by Cancel after its approval | the adjustments are saved with Save, so there are none | they are written with the approval, and the void of the same day takes them off again | none, CLOSED 17 |
| 19 | Finance or late charges stopped part-way by the network | everything again | the run goes on; whoever starts one that stands half done is asked to go on with it | BUG 21's rule: nobody is charged twice |
| 20 | Receiving a claim that overpays, with automatic income transfers on | the transfer is made | the API makes it (`ClaimReceived`), after the claim's save | none, CLOSED 10 |
| 21 | Audit Trail, every line | words, dates and money in the computer's language | English ([owner, 2026-12-23](../decisions/owner-questions.md#the-language-of-the-audit-trails-lines-2026-12-23)) | OWNER; dates and money as in [treatment plans](MA-ROUTE-TP.md#to-close-by-the-api), 3 |
| 22 | A deposit made or deleted | logged only with an accounting transaction; never | always | BUG 57, 58 |
| 23 | Adjustment, Delete, when a split was added meanwhile | the split loses its adjustment | refused | BUG 18 |
| 24 | A stored payment changed to an income transfer without splits | deleted without a line | deleted, with its line | BUG 20 |
| 25 | A charge deleted, or moved to another date, on its own day | stays so: its period is skipped (number 75) | made again: the API doesn't write or read the table yet | CLOSED (API) 15 |
| 26 | A dynamic plan that waits for treatment, with an item that is gone | each item by its own status | by its neighbour's | CLOSED (API) 19 |
| 27 | An older plan is closed with a procedure of an inactive treatment plan on it | not owed | owed | CLOSED (API) 20 |
| 28 | A new charge of an older plan whose guarantor is in the patient's family | stands with the patient | with the guarantor | CLOSED (API) 21 |
| 29 | A new dynamic plan with a rate, a down payment and a first payment that is due already | interest without the down payment | with it | CLOSED (API) 22 |
| 30 | A charge of a closed dynamic plan is changed, deleted or zeroed | done | refused until the plan is open | CLOSED (API) 23 |
| 31 | A payment outside the plan on an adjustment since it was put on the plan, when the plan is saved or closed | not taken off its share | taken off | CLOSED (API) 24 |
| 32 | Apply to Recurring Charge, checked on a stored payment | joined to the card that is chosen (number 90) | marked only: the card is charged again | CLOSED (API) 25 |
| 33 | Unearned money with a provider, where prepayments have none by the preference: transferred, refunded or voided | stays unearned | loses its unearned type, or is refused | CLOSED (API) 26 |
| 34 | Add Refund for work not performed, of a payment that covers another patient of the family | an adjustment for each patient | refused | CLOSED (API) 27 |
| 35 | Audit Trail, a changed split | "amount changed from '50.00' to '60.00'" | "changed back to '50.00' from '60.00'" | CLOSED (API) 28 |
| 36 | The Transfer button's own splits, with manual income transfers limited | not limited | limited like typed ones | CLOSED (API) 29 |
| 37 | Add Refund for work not performed: its adjustments | the window's checks | the checks of an adjustment that somebody types: refused for older work, an adjustment's split, a hidden type | CLOSED (API) 30 |
| 38 | A card run for a payment whose clinic is not one of the user's | run | refused | CLOSED (API) 31 |
| 39 | A split without a provider and without an unearned type that the window made itself | saved | the same, but one that is on nothing is refused | none, CLOSED 32 |
| 40 | An insurer's card approved for a user without the Account module | recorded | the same | none, CLOSED 33 |
| 41 | A new dynamic plan whose first payment is dated in the past | charged from the first period on or after today | the same; periods that a server missed because it was down are still charged | OWNER ("Only from today on", 2026-12-25; [number 91](../specs/api-ledger.md#9-bugs-found), and the rule for [missed periods](../decisions/owner-questions.md#payplan-proj-a-dynamic-plans-missed-periods-and-nth-weekday-plans-2026-12-13)) |
| 42 | Money paid ahead is given back after the work was completed | the work is owed again (number 89) | the account says it is paid | CLOSED (API) 34 |
| 43 | A plan's rebalance, when the payment's save stops after it | stays | the API does it last | BUG 21 |
| 44 | An older plan whose charges have a clinic number below 0 (rows of earlier versions and imports), saved while no clinic is chosen | each charge keeps its number | the plan has one clinic for all its charges: 0, none | none, CLOSED: no effect, both show no clinic |
| 45 | A payment for a family with a payment plan whose procedure was deleted, while an adjustment on that procedure is left | the payment window broke off while it opened; corrected: only a procedure counts as the plan's work ([number 93](../specs/api-ledger.md#9-bugs-found)) | does not break off, but takes the adjustment for the procedure | CLOSED (API) 35: a dynamic plan that still links a deleted procedure counts its fee with its adjustments, as the program does |
| 46 | Aging, when a guarantor has another guarantor (old rows) | the run for all families stores what the guarantor's dependants owe, the account of one family and a list of families set it to 0 or leave it | stored in every way of aging | BUG 94, corrected in the API only |
| 47 | Audit Trail: a split that the payment window made itself; each charge of an older plan's schedule that is made anew or reduced; a plan locked, or its signature made invalid by another schedule; the transfer that pays a repeating charge from unearned money; the payments that Detach Invalid Payment Plan Payments takes off | no line; the line of a plan that Close Payment Plans closed is without the plan's number | a line for each, with the plan's number | BUG, found by the trial |
| 48 | Audit Trail, the order of one save's lines | as the window wrote them, a split's before the payment's | the payment's first, then its splits' | FOLLOWS FROM 47: the API writes all lines of a save together |
| 49 | The other computers' billing list is told | at every close of a dynamic plan, also without a save, and when a deposit makes its entries in accounting; not after a prepayment, a plan or a charge deleted in the account, or a tool for plans | after each save that changes what somebody owes, and never without one | BUG, as row 36 of [appointments](MA-ROUTE-APPT.md) |
| 50 | Database Maintenance corrects payments, splits or plans | the other computers are told when the window closes | with the correction | BUG, as row 38 of [appointments](MA-ROUTE-APPT.md) |
| 51 | Finance, billing and late charges, run or taken back: who the Audit Trail names as the computer | the computer | the API, with the user who started it | FOLLOWS FROM 19: the run is a job of the API, so that it can go on |
| 52 | Aging: its lines in the Audit Trail | "Starting Aging" and "Aging complete" with the window's name, also for the one after a run; "Family aging table truncated" | with "OpenPMS API" as the place; the run's own aging has none, and that help table is not used | FOLLOWS FROM 19, as 51: the API ages, and has done so since [SP-STMT](SP-STMT.md) |
| 53 | An older plan whose charges have interest with fractions of a cent, saved again | the fractions stay | two decimals | BUG 25 |
| 54 | An old adjustment of less than half a cent, saved with another note | becomes 0.00, though nobody typed an amount | keeps its amount | BUG, found by the trial |
| 55 | A split's amount is changed in its window, and the payment is closed without a save | the Audit Trail says that the split was changed | no line | BUG, found by the trial |
| 56 | Database Maintenance makes a payment for splits whose payment is gone | entered today, though the check means the splits' day of entry | the splits' day of entry | BUG, found by the trial |
| 57 | Detach Invalid Payment Plan Payments: its list | in no order | by the patient's number, and "Patient # 12" with the space in both parts | BUG, found by the trial |
| 58 | An adjustment whose type was hidden later is saved with another note | saved, the type stays | refused: "Please select a type first." | CLOSED (API) 36 |
| 59 | Audit Trail, a procedure taken off a dynamic plan | "Tx Completed Amt changed from ... to ..." | no line | CLOSED (API) 37 |
| 60 | A dynamic plan with a stored link without type and key, because its procedure is gone, is saved | saved | refused for that link | CLOSED (API) 38 |
| 61 | A payment plan is signed | the drawing in the box of the plan's sheet | the same | none, CLOSED 39: the trial had drawn in a box of another size |
| 62 | Audit Trail: a dynamic plan's terms are changed with Save Terms, then the plan is saved | "Payment Plan note changed." twice, for one change | once | BUG, found by the trial |
| 63 | Add Refund for work not performed: the day of the work on its adjustments | empty (0001-01-01) | the procedure's | BUG, found by the trial |
| 64 | An old payment whose clinic is below 0, which means none, is saved | keeps the number | has 0 | none, CLOSED: no effect, both show none |
| 65 | Two payments of one family at once, each window opened before the other was saved, for the same work | both saved, and the work is overpaid without a word | the later one is asked: "Remaining amount is negative.  Continue?", as when somebody types such a split | BUG, found by the trial |
| 66 | Where the medical history export is switched on: a repeating charge is saved with a new billing day; an 834 file changes a patient or brings a new one; an eForm brings a new patient (the subscriber of its insurance, a member of its list of patients); a patient is saved outside Edit Patient (`Patients.Update`), as with the smoking status | only the patient is written | the patient is put into the export's queue (`hiequeue`) too | CLOSED (API). Two other places stay as in the program: a scheduling request that is edited, withdrawn, declined or closed queues nobody, and a stop between a change and its row in the queue loses the row until the next change |
| 67 | Save in Edit Adjustment with nothing changed | a line in the Audit Trail that says that it was edited | no line: nothing was done | BUG |

Done another way, with the same rows: a saved card's renewed number or expiration is written with the payment, not before it; cards with gaps in their order are numbered by the next save, not when the list opens; a plan's
closing charges are worked out by the API, by the same rule; what a plan's overpayment becomes is a payment of the overpaying payment's
clinic, in the same amounts; Save after a card charge asks Payment Edit when another day than the charge's was typed, as specified; more than 100 overcharged items go in several requests, one after the other: when one is
refused, those before it stay done, the window says how many, and Fix again goes on with the list as it is then. Everything else in the windows was kept: the order of the checks, the questions and their words, the permissions and their dates, the amounts to the cent, what is printed and when.

## Closed by the API

What the first round left open is in the specification since `8bd0e09`, and the program sends it. Each waits for the service's commit; the numbers are those of the table above and of the design.

1. `Void` with a draft (`Payment`) and `OriginalTransactionID`, the number as staff typed it, for a charge that no payment here has.
2. The kind `Adjust`, for X-Charge only: the approved amount of a charge changed on its own payment (`Payment.PayNum`). A later void goes by the charge, not by its correction.
3. The void of a payment with a surcharge: left out, the `MerchantFee` is the opposite of the original's. A fee is always sent as a positive number.
4. `SavedCard` with a `Declined` result, for Global Payments V1's terminal.
5. The procedures of a card saved by a transaction: the setting `DefaultCCProcs`, but none for one from X-Web's or Global Payments V1's page.
6. A `Sale` without an `Amount`, given with the result: at the terminals of X-Charge and Global Payments V1, and in PayConnect's payment form. An insurer's card always has its amount.
7. `saveRepeatCharge`: `Npi`, `ErxAccountId`, `ProviderName` and `ChargeAmtAlt`, for a distributor.
8. `refundPayment`: `PayDate`, `CheckNum`, `BankBranch` and `MerchantFee`.
9. `run_stopped` names the run in `references`.
10. `createIncomeTransfer` with `ClaimReceived` and the claim's `ClaimNum`. A 403 is nothing to do; what could not be moved is in the log only, as the program showed nothing.
11. The splits of a `Refund` and of a `Void` in a card's draft are negative, those of the void of a refund positive.
12. A `Void` of an insurer's card, with its carrier and without an original.
13. The same result once more, after a restart and so with another `Idempotency-Key`: "the same" is `CardTransactionNum` with `Reference`, never `TransactionID`. It has the values of the first try (amount, fee, note, receipt),
    but never the card to save, and no note and receipt when they could not be kept. A request that the API no longer recognizes (422 `idempotency_mismatch`) is sent again at once with a new key. Which number each company gives is in
    [the table below](#the-card-companies-numbers).
14. `Adjustments` in the start of a refund, their notes again with the result.
15. The skipped periods of dynamic plans, `payplanperiodskipped` ([number 75](../specs/api-ledger.md#9-bugs-found)): in the specification only, see [below](#to-close-by-the-api).
16. The capabilities: `LedgerArea` on `/payments`, `FinanceCharges` and `LateCharges` on `/workflow/jobs`.
17. The void of a refund takes off the adjustments that the refund's approval wrote and that were entered on the same day. Those of an earlier day, and those that somebody has changed, paid, put on a payment plan or
    locked since, stay: the void's answer names them (`KeptAdjNums`) and staff see which.
18. `createAdjustment` and `createAdjustments`: `0` for `ProvNum` or `ClinicNum` means none, as in `issueNextPayPlanCharge`; only a field that is left out gets the procedure's or the patient's.
32. A split without a provider and without an unearned type is refused only when it is on nothing: no procedure, adjustment or plan. The split's own window keeps its check for every split that a person types.
33. A card's approval is refused for no permission: the card is charged by then. One that somebody else than the starter reports waits for a person.

32 and 33 as the API's side gave them on 2026-12-25; not read in its code here.

### The number that a company gets

With the area on each company gets our `Reference` as its order or invoice number, so that the list of card transactions, the alerts and the company's own list name a transaction alike: PayConnect (`invoiceNumber`), PaySimple
(`OrderId`), Global Payments V1 (`INVOICENO`, terminal and web page) and V2. PayConnect's payment form makes its order's number itself: the program opens the form after the start and sends that number as
`ProcessorReference` before the form is shown; one that could be a card's number is left out after five tries. X-Charge keeps "Pat" and the patient's number, and X-Web takes none. With the area off nothing changes.

### Which charge a void undoes

With the area on, Cancel after a charge asks these places in this order, and the first that has a number decides: the payment's card transaction, its rows in `xwebresponse`, then in `payconnectresponseweb`
(`CardNumbersOfPayment`), `payment.ExternalId`, and the note last ([number 78](../specs/api-ledger.md#9-bugs-found)). Two different numbers in one place, also two approved card transactions on one payment (old data): nothing is voided and staff are told.

### The card companies' numbers

`TransactionID` of a result, read in the program's code (`GetTransactionID` in F/FormPayment.CardRouted.cs, `CardTransactionCalls.GetOwnNumber`). "Ours": the company gave none, and the transaction's `Reference` is sent in its
place. A void or a refund never sends the number it was asked for, nor the one the API has for the original: if the answer has that one, ours goes. Whether a company ever uses a number twice, the code can't tell.

| Company and way | Sale, force, debit, authorization | Refund | Void |
|---|---|---|---|
| X-Charge | the line `XCTRANSACTIONID=` of its result file; ours when the line is missing | the same | the same line. The code can't tell whether it is the void's or the charge's |
| PayConnect: web service, payment form, terminal (version 1 is gone) | `referenceId` of the answer, or of the status that is read when the answer is lost | `referenceId`. The code can't tell whether it is the refund's | `referenceId`, the same doubt. When the answer is lost, the status of **the charge** is read: the charge's number, so ours |
| PaySimple, card | the payment's `Id`. An authorization only stores the card there and has no number: ours | `ReferenceId`, which by PaySimple's documentation links to the original, or 0: ours | `Id` of the payment that the request named: the charge's, so ours |
| PaySimple, ACH | the payment's `Id` | as the card's | as the card's |
| Global Payments V1, terminal | `TRANSACTIONID` of the answer; ours when it has none | the same | the same. The code can't tell whose it is |
| Global Payments V1, web page | `TRANSACTIONID`. For the capture of an authorization ("force") the code can't tell whether it is the authorization's; it is sent as it comes | the same | the same. The code can't tell whose it is |
| Global Payments V2 | the transaction's `id`; no authorization or force here | the refund's `id` | `id` of the answer. When it has none the program's code puts the charge's in: ours |
| X-Web | not run at the desk | `TransactionID` of the answer | the same. The code can't tell whose it is |
| CareCredit | no card transaction of the program's: the API has the purchase | the same | none |

A card that is only saved (`SaveCard`) has no number: ours, for every company. With the program in another language the label of the number in PayConnect's text and in that of Global Payments V1's web page is translated and not found:
ours then too. Until 2026-12-24 a void at Global Payments V2 always sent the charge's number, and one at PayConnect or PaySimple when the answer had it.

Every operation above waits for the service's commit: they are specified at `7e03c22` and `8bd0e09`; the program is built for them and tested against the stand-in.

## To close by the API

**All of these are closed** (2026-12-29, the service's code read once more). The list stays for what each one asked and for the numbers in the table.

15. A charge of a dynamic plan that is deleted, or moved to another date, on its own day skips its period, and nothing makes a charge for a skipped one: not when the plan is opened, not in the nightly run, not in what is still to come.
    While the table can't be read, the nightly run charges no plan and raises one alert (`payment_plans_not_charged`).
19. A dynamic plan that waits for treatment looks at each item's own procedure, also when another item's procedure is gone.
20. The closing of an older patient plan leaves out every procedure that is not completed, those of inactive treatment plans too.
21. A new debit of an older patient plan has the patient as its guarantor when the plan's guarantor is in the patient's family, as a dynamic plan's has.
22. The first charges of a new dynamic plan have the interest that the window shows and the patient signs: what the down payment takes off carries none.
23. A charge of a closed dynamic plan can be changed, deleted and zeroed, as in its window. No decision says otherwise.
24. A payment on an adjustment counts for a plan's share by the day the adjustment was put on the plan (the stored link's own), not by today.
25. `savePayment` of a stored payment with `CreditCardNum`: the row in `recurringcharge` for that card, once for a payment and a card, and the row of another card without its payment
    ([number 90](../specs/api-ledger.md#9-bugs-found)). The program sends `IsRecurringCharge` and `CreditCardNum` whenever somebody checked the box.
    An approval writes the row of its draft too; when the saved card is gone by then, it is recorded without the row, and a person is told: an approval is never refused for it.
26. The unearned type of a split is stored as it is sent, those of a void and a refund too. Only the split's own window takes it off, and the program has done that before it sends.
27. The adjustments of a refund are each for a patient of the refunded payment's splits; what is left of a procedure is worked out for each patient.
28. The line of a changed split says what the program's says: "changed from ... to ...".
29. A transfer that is the one the program works out by itself is not limited; the limit is for splits that somebody typed or changed.
30. The adjustments of a refund have the checks of the refund's own window and no more.
31. The clinic of a card transaction need not be one of the user's, as for a check: only that it exists.
34. Work that was paid ahead with a hidden unearned type is owed again when the money is given back after its completion ([number 89](../specs/api-ledger.md#9-bugs-found)): `recordCardTransactionResult`, `refundPayment`, `deletePayment` and
    `savePayment` write the transfer with their own rows. The program's windows say so before the save, with the area on too.
35. The work of a payment plan is looked for among all entries of the account that have the procedure's number. When the procedure is deleted, an adjustment on it is found instead and taken for the work. Only a procedure may be found, for both kinds of plans: [number 93](../specs/api-ledger.md#9-bugs-found).
36. `updateAdjustment` keeps a type that was hidden after the adjustment was made: only a type that somebody chooses must be one of the list.
37. `removePayPlanProduction` stores what the plan's completed work comes to now, and writes the line "Tx Completed Amt changed from ... to ..." for it: the save after it finds no change any more.
38. `saveDynamicPayPlan` checks the links that are new or changed. A stored one without type and key is left as it is.
39. Withdrawn: `signPayPlan` takes the size of the signature box on the plan's own sheet, which is right.

The numbers up to 24 but 18 are the plans' and the charges', read in the service on 2026-12-25; 25 to 33 are the payments', read the same day (32 and 33 are closed). 36 to 39 were found by the [trial](../specs/api-trial.md). Found by that reading and closed by the program: the recurring charge and what becomes of a plan's
overpayment go in a card's draft (`startCardTransaction`, `openCareCreditPage`); the OK to "Remaining amount is negative" goes with the save, for as much as it was given to, so the API doesn't ask it again without saying for which split;
the transfer after a claim was received has the clinic that staff work in; more than 100 overcharged items.

An insurance payment that is finished in the batch window belongs to the claims: [CLAIMS-MOVE-7](CLAIMS-MOVE-7.md#deviations-recorded-in-the-design).

### Adjustments and installment plans, read in the service

At `527b3abb`, 2026-12-24: `crates/api/src/routes/core/adjustments.rs`, `installments.rs`, `ledger_saves.rs` and `crates/api/src/ledger_saves.rs`, field by field against `AdjustmentSaves`, `LedgerCalls`, F/FormAdjust, F/FormAdjMulti and
F/FormInstallmentPlanEdit. The members of the requests, the codes of the questions and their answers, `Skipped` and its reasons, `CountCredits`, the permissions and their dates, the remaining amount of a procedure (`adjustments.rs:382`), the lines of the log and what a stopped
save answers fit; the difference was number 18. Fixed here:

- Edit Adjustment, Save without a change, sent an empty body, which the API refuses (`plain.rs:1484`). Nothing is sent now, and there is no line (row 67).
- A save that had stopped, and that the API then can't finish because somebody changed what it wrote (`record_changed`) or closed it (`save_closed`), keeps its `Idempotency-Key`: with a new one the next Save would have made a second adjustment.
- Edit Installment Plan wrote over what somebody else had changed since the window opened; it is refused now, with a message.
- [Number 79](../specs/api-ledger.md#9-bugs-found), which the service does right: an adjustment of a discount plan's type on a dynamic payment plan.

The program does not call `listLedgerSaves` and `settleLedgerSave`: a save that stopped is finished by the same button, or by whoever takes the API's alert.

## Card data in notes

Bugs 76 and 77 of [section 9](../specs/api-ledger.md#9-bugs-found) have the rule. A note loses a card's token and every whole card number, with the security code beside it, wherever the program stores it, sends it or
keeps it with a card's result (`CardNote`, `CardNumberMask.MaskText`); the OpenPMS API does the same by the same rule.

**What stays**, the same in the program, the step and the API, as whole numbers from 14 digits on:

- The numbers in the payment's rows: `payment.ExternalId`, `xwebresponse.TransactionID` and `OrderId`, `payconnectresponseweb.RefNumber`, `carecreditwebresponse.RefNumber`; for an insurance payment `claimpayment.CheckNum`,
  `etrans835.TransRefNum` of the 835 its claims are attached to, and `paysuitepayment.PaymentId`, `PaymentReference` and `AssociatedPaymentId`. The last three stay whole here only: the API doesn't read that table.
- The value behind one of these labels, in any case: (XC)TRANSACTIONID, Transaction ID or Number (so PaySimple Transaction Number), Ref or Reference Number or ID, Auth Code, APPROVALCODE, Global Payments V2 transaction, Invoice
  or Order Number or ID, Terminal command; and behind their translations.
- A line `NAME=value` in capitals, digits and underscores, but `ACCOUNT=`.
- A line `NAME: value` for these fields of Global Payments V1's terminal only: APPROVALCODE, APPROVEDAMOUNT, BATCHAMOUNT, BATCHNO, DATE_TIME, ENTRYTYPE, HOSTRESPONSECODE, HOSTRESPONSEDESCRIPTION, LANGUAGE, RESPONSE, RESULT,
  RESULTMSG, TRANSACTIONID.
- Nothing in a line that begins with "Note:", which a person typed on a processor's web page.

When a note is saved, a label or a line counts only if the same stood in the stored note already, or the card run has just written it (`ProcessorNote` of a payment and of an insurance payment, not a column).

**Fork step 2026122420** does it to the notes that are stored: payments (note and receipt), the copies of such notes in the answers of X-Web and PayConnect, insurance payments, saved cards, and the audit trail entries that quote a saved
card's note. It can't be undone and can't tell who typed what stands behind a label, so every label and line counts there, and the rows of all the patient's card transactions. In an insurance payment's note, where claim, check and trace numbers are typed, a
number in one group stays when nothing says that it is a card's (an expiration or a code behind it, an account label, or a word such as card or Visa in its line).

It is plain SQL, without a stored function: one expression has the companies' first digits, lengths and groups, and named groups in it read the digits one by one and carry the check digit's sum. So a plain
client runs it, and the log and the adoption check count what it changes. `CardNotesStepTests` and the program's tests are held to the same cases (`tests/Shared/CardNumberCases.cs`), and to thousands of random notes. With 200,000
notes, every third with a transaction number of sixteen digits, each of the two statements for payments took a little over a minute, the last check two and a half. A code behind an
expiration with a slash (05/30, 5/2030) was added to the step on 2026-12-25, before its release: with 200,000 notes the statements for payments take as long as before, the last check about a quarter longer. In an insurance payment's note a number in one group still needs a month of two digits
(05/30) to be taken for a card's. A test database on which the step ran before does not run it again; such a code stays there behind a number that is masked.

**Long texts and limits.** At a limit of its patterns (matches, recursion, stack) MariaDB gives a warning only: `REGEXP` says "no match", and `REGEXP_REPLACE` leaves the rest of the text as it is. So:

- The step stores a text only when it has as many characters as before, less a token, and nothing beside a token's line was lost with it.
- At its end it reads every such text once more, to its end (`REGEXP_INSTR` with "or the end of the text" behind the pattern). For each that still has a card number, or was not read to its end, it writes one audit trail
  entry ("payment #12: its text could not be read when card numbers were taken out of the older notes. Look at it, and take out any card number."; "patient #5, saved card 7: ..."), with the patient, in the program's form of
  a reference. The log says "Texts of notes that could not be read and may still hold a card number: look at the Audit Trail" with their number. A second run writes none again.
- A text that would take minutes is left and named the same way: when the characters that could begin a card number, times the length of the text, are 250 million or more (a text of 50 KB with more than 300 card numbers), and one that
  has the step's own marks in it (the characters 1 to 7).
- Tried, with sql_mode empty and strict: a receipt of 59 KB with the card at its end and at its beginning, 60,000 digits in one number, 5,000 digits and a card, 20,000 times "1-", 50,000 spaces or X's, 12,000 groups of four digits,
  5,000 lines NAME=value, 200 and 3,000 numbers that fail the check digit, 3,000 cards, 2,000 cards of nineteen digits, umlauts, 15,000 emoji, 4,000 labels in one line, a token of 59 KB. None came out empty or cut, and without an
  artificial limit there was no warning. With a limit of 30, 1,000 and 30,000 matches put into the pattern, every text was whole and every one that was not read was named.

**The program's own searches** read a text once from its beginning to its end; 20,000 cards in one text take a moment. Each has a limit of five seconds all the same. At it the save is refused with "This text is too long to be checked
for card numbers, so nothing was saved. Shorten the note and save again." (`CardNumberCheckException`), and the program and the window stay open. Only a card that was just charged is recorded in every case: the note is then the card
company's answer alone, and through the API the result goes without its note.

Two kinds of glued words, where a rule read another way may differ: a word for the code directly behind a code that is masked is a word of its own. "CID: 1234cvv 123" becomes "CID: \*\*\*\*cvv \*\*\*" (the
codes of four digits first, then those of three), and "4111 1111 1111 1111 123CID: 1234" becomes "XXXX XXXX XXXX 1111 \*\*\*CID: \*\*\*\*". Behind digits that stay ("2788cvv 123") it is none.

**Number 78** (which transaction a void takes out of the note): with the old way inside the new method (the last number wins, English labels only), three of the five tests of
`CardTransactionToVoidTests` fail: `TwoDifferentNumbers_NoneIsTaken`, `AnAuthorization_GivesWayToTheChargeBehindIt_AndToNothingElse` and `LabelsInTheUsersLanguage_AreRead`.

Not changed by the step, though people may type a card number there too: the notes of payment plans, installment plans, adjustments, repeating charges and statements, account notes, commlogs and clinical notes.
New notes of adjustments, payment plans and installment plans are masked when they are saved; so are commlogs, tasks, appointment notes and the family's financial note ([TYPED-NOTES](TYPED-NOTES.md)).

**A deposit** through the API: a memo, batch or bank account that somebody typed is masked like a note. What stays whole, also when it looks like a card's:

- each of the three as it is stored, when nobody changed it, whatever else of the slip was changed;
- in the bank account what the window filled it with, and the number that is stored, also when the setup has another one by now;
- in the bank account the practice's own number and every clinic's (`PracticeBankNumber`, `clinic.BankNumber`), as far as this computer has them. The lists in memory that come from the API are without them, and none is asked
  for. So a bank number of 14 or more digits that passes as a card's and is typed by hand is masked then; a new slip gets its number from `getNewDepositEdit`.

A payment's check number and bank branch are fields of their own and stay as they are.

## Card Transactions

[The window](../specs/card-transactions-window.md) (Tools > Card Transactions, `FormCardTransactions`, `FormCardTransactionSettle`) is built and in the menu only with the area on, in the place of Patient Portal Transactions, whose
window and menu item stay as they are until then. Its rules are without a window: `CardListReader` (what is read, and with which filters), `CardListText` (the words), `CardSettle` (the questions, the answers, and what each sends).

- Tests: `CardListTests` (every state and reason in words, the filters, what each answer sends, a kept answer without Settle, one that was refused, another try at sign-in), `CardTransactionsWindowTests` of `CardChargeWindowTests`
  (the windows against the fake API), `AlertOpenTests`. Pictures: `FitGallery`, states `cards-*` and `cardsettle-*` (`CardTransactionsGallery`).
- An answer that the API refused for good is thrown away only here, by a person with Payment Create, with an audit trail entry of the program's own: the API never had it.
- The program's own rows of the patient portal (`XWebResponses.GetApprovedTransactions`) are read from the database, as before.
- A recurring charge in doubt whose details the server can't read (specification f776281) says so, with "Not known" for its clinic; one that isn't in the user's clinics any more is said to be gone, and the list is read again, in CC
  Recurring Charges too, which is in use today (`BillingChargesClient.IsNotInYourClinics`).

**Saves that stopped** ([the design](../specs/unfinished-ledger-saves.md); specification a773682) are rows of To settle too, whatever they are of: `UnfinishedSaveText` names the operation, what is on the account and what is missing, and
`UnfinishedSaveSettle` asks whether to finish it (`Finish`) or to leave the account as it is (`Close`); or, when one was entered since, whether it is the same one. A Finish that is answered `entered_since` brings that question up in the
same window. 409 `needs_request` and `record_changed` are said in words, with what to do by hand. The list is asked for only when `UnfinishedSaveCount` is above 0, and a card payment's save is its transaction's row. The alert
`ledger_save_unfinished` opens the row. The menu item is there at every practice with the area on, not only with a card company.

- Differences from the program before: none; it had no such list. A save that stopped half way left half of it in the account, and nobody was told.
- Tests: `UnfinishedSaveTests`, `CardTransactionsWindowTests` (`CardTransactions_SettlesAnUnfinishedSave`, `CardTransactions_OpenedForACardPaymentsSave_ShowsTheTransaction`).
  Gate of 2026-12-25: a full build; `OpenPmsApiTests` 2,655 passed, 24 skipped of 2,679; `UiRefreshTests` 509, 93 skipped of 602; `BPAYTests` 262; `ProjectFileTests` 171, 1 skipped of 172; `NoHqTests` 147.

## Charges Not Finished

[The window](../specs/charges-not-finished.md) (`FormChargeRun`, words in `ChargeRunText`; specification 6f83ac7) shows a run of finance, billing or late charges, or an undo of them, that did not get to its end: how far it came, the patients who are
missing with the reason, Go On and Undo. It takes the place of the question "Go on with the run?" that the two charge windows asked. A run that got to its end is told as before. The alert `charges_stopped.<run>` opens it.

- Difference from the program: without the API a run that was stopped left its charges in the accounts, with a message that some may have been made, and a second run charged those families again.
- With specification 8f77b3a: who owed nothing any more when the run went on is listed and counted, but is no failure; a charge that is made and whose balances the server still ages (`aging_unfinished`) is done, here and in the two charge
  windows. Nothing in the program limited the amounts more than the windows do.
- Tests: `ChargeRunTextTests`, `ChargeRunWindowTests`, `AlertOpenTests`.

## Before the area is switched on

- With or after claims, procedures and appointments. The lists above; `DirectWriters.tsv`: these tables become `routed`.
- **The API's masking of card numbers in notes must be in place first** (number 77): a second lock, for the program masks every note before it sends it.
- **`openCareCreditPage` with a payment as a draft, and with `Answers`, must be built in the API** ([4.2](../specs/api-ledger.md)): the program sends both.
- **`PaymentDraft.PayNote` and `CardTransaction.UnallocatedSplits` must be built in the API** (specification b2c4d53). The program sends a new payment's note, masked, with `openCareCreditPage`, whose result nobody brings with a note, and
  with `startCardTransaction`, where the result's own note wins. When a part of an approval that is written later could not go to its procedure, adjustment or plan any more, it is a prepayment: staff are told with the result and in the box
  of Card Transactions.
- **To try against the real service** and each card company's test account; the tests' stand-ins are not theirs:
  1. For each: a sale, a refund, a void of the same day and of a later one, a declined card, the network pulled after the card was read.
  2. The API stopped between a card's approval and its result, the program closed, and started again.
  3. A sale approved for less than was asked.
  4. A payment on two families' procedures, on a dynamic plan with an overpayment, and with each accounting setting.
  5. The same payment saved on two computers.
  6. Finance and late charges on a copy of a practice's database, by the program and by the API, the rows compared.

## Before a new record is stored

With the area on, a new payment, deposit or payment plan has the number 0 until Save; without it, the program stores it when its window opens. A lookup by its own number then finds everything that has *no* payment, deposit or plan. On 2026-12-26 every lookup of that kind in the windows of a payment, a deposit, an adjustment and a payment plan was read. What was wrong is corrected in the program; all of it only with the area on:

| Lookup | With 0 | Now |
|---|---|---|
| `Transactions.GetAttachedToPayment`: Save's two checks of accounting (`Payments.ValidateLinkedEntries`, `Payments.ValidateAccountingLock`) and the same two before a card is run | the first transaction that somebody typed in accounting: Save, or the card, was refused for its amount, its age, its reconcile or its lock date | null |
| `Transactions.GetAttachedToDeposit` | the same; no window asks before the deposit is stored | null |
| `CreditCards.GetForPayPlan`: the sheet of a new dynamic plan, printed before it is saved | the field for the plan's card listed every card without a plan, the masked numbers and dates of other patients | none |
| `PaySplits.GetForPayPlans`: the same sheet's schedule | every split without a plan: the print stopped with an error | none |
| `PayPlanCharges.GetForPayPlan`: the same sheet; the down payment of a new plan | charges that had lost their plan (rows of earlier versions) | none |

Read and right as they are:

- **Payment:** its splits, the answers of X-Charge's web service, PayConnect and CareCredit, the family's balances, unearned money, the charges to pay, the invoices to choose from, the limit of income transfers and the split's own window leave 0 out or ask by a list in the window. Delete is off for a new payment.
- **Deposit:** Print stores a draft first, and the payments and insurance payments of a deposit are read by its number after that only.
- **Adjustment:** its splits and its plan are read for a stored one only; Attach asks for a plan's link to 0, which no row has.
- **Payment plan:** `PaySplits.GetForPayPlan`, `ClaimProcs.GetBundlesForPayPlan`, `PayPlans.GetAmtPaid` and `PayPlanPeriodsSkipped` leave 0 out already; Delete and Close Plan are hidden for a new plan, so `CreditCards.RemoveRecurringCharges` always has a number. An older plan is saved before it is printed.

Tests: `NotStoredYetTests.cs` in `tests/BPAYTests`.

## An old row whose clinic is below 0

A row of an earlier version can have a number below 0 for its clinic. It means none, and the API answers it as none ([api-rows.md](../specs/api-rows.md)). The ledger's saves compare two rows, not the row with the answer, so an old
payment with such a clinic could not be saved: the window said that it was changed on another computer. Now `LedgerCalls.GetChanged` takes the two for the same, for every row of the ledger, and a save of a payment, a split, a payment plan
or a card sends 0 or none for it (`LedgerCalls.ToClinic`). The payment has the clinic 0 after that; both show none.

Test: `Save_OfAnOldPayment_WithAClinicBelowZero_IsNoConflict` in `tests/OpenPmsApiTests`.

## Tests

New in `OpenPmsApiTests`, against the stand-in (`LedgerApiKit`), whose bodies are read by the generated request types: `LedgerAdjustmentTests` (17), `LedgerPaymentTests` (17), `LedgerPayPlanTests` (12), `LedgerChargeTests` (8),
`LedgerCardTests` (21) and `LedgerMaintenanceTests` (3). They test the saves. New in `BPAYTests`: `CardRoutedTests` (13), which drives Edit Payment itself against the stand-in and a scratch database that must stay empty: a sale, a
decline, a void, a refund, an answer that does not reach the API, and bugs 72 to 74 with the area off. `BPAYTests` references `OpenPmsApiTests` for it.

**Not driven against the stand-in:** every other window (deposits, payment plans, adjustments, finance and late charges, saved cards); they were built, and the saves they call are tested. No card company was called, and nothing was
tried against the real service.

**Each request is read as the service reads it:** the stand-in refuses a field that the operation's request type doesn't have, for every operation, so a wrong field is found as soon as a test sends it. The answer to a plan's overpayment had
no test for a card's start; now one asks every operation of the specification that takes it.

Found by these tests and fixed: the window's splits stood twice after a recorded card; a refund to the card lost its adjustments.

Gate of 2026-12-24, together with number 75: a full build with analyzers and 30 suites, 8,098 tests, 7,970 passed, 128 skipped (galleries, devices), none failed. (In the first run two failed: a helper of these tests that read an amount
as the wrong number type, and a row too many in `DirectWriters.tsv`, now as it was. Both corrected, and their suites run again with `OpenPmsApiTests` and `NoHqTests`.) Among them: `OpenPmsApiTests` 2,463 passed, 24 skipped of 2,487;
`UnitTests` 1,722, 3 skipped of 1,725; `VendorDirectTests` 900; `UiRefreshTests` 506, 93 skipped of 599; `FB2Tests` 438, 2 skipped of 440; `BPAYTests` 242; `ProjectFileTests` 171, 1 skipped of 172; `MiddleTierMockTests` 152;
`NoHqTests` 147. After the settings' routing (MA-ROUTE-PREFS) came to the same windows, a full build and 11 suites once more: 4,286
tests, 4,167 passed, 119 skipped, none failed. Not run: `WindowChecksTests`, and `-Mode Full`.
