# READS-PAYMENTS: payments, payment plans, adjustments, repeating charges and cards, what an answer must carry

Before the windows opened from the Account (piece RD-6 of [reading through the OpenPMS API](../specs/api-reads.md#154-the-measure)) are built: what Edit Payment, the income transfer, the payment plans, the adjustments, the repeating and recurring charges and the card windows read today, what one answer has to bring in its place, and what is missing in the specification.
Nothing is switched on by this note, and no code of a window came with it.

**Compared:** the program at `132de6c95` with OpenPMS-Dental-API's specification of 2026-12-27. By reading only: the service's code was not read, and nothing was run or measured. The Account and the insurance payments are in [READS-RD6](READS-RD6.md). The saves, their checks and the rules of the amounts are in [api-ledger.md](../specs/api-ledger.md) (3.19 is the rule of what is owed) and are not repeated.

FP is `Forms/FormPayment.cs`, FSE `Forms/FormPaySplitEdit.cs`, FPS `Forms/FormProcSelect.cs`, FIT `Forms/FormIncomeTransferManage.cs`, FPP `Forms/FormPayPlan.cs`, FPD `Forms/FormPayPlanDynamic.cs`, FA `Forms/FormAdjust.cs`, FAM `Forms/FormAdjMulti.cs`, FCE `Forms/FormCreditCardEdit.cs`, FRH `Forms/FormRecurringChargesHistory.cs`, FCT `Forms/FormCardTransactions.cs`, PE `Db Multi Table/PaymentEdit.cs`, PPE `Db Multi Table/PayPlanEdit.cs`, PP `Data Interface/PayPlans.cs`, XW `Data Interface/XWebResponses.cs`.

**In short.** The saves are the API's already, and two windows read through it: Recurring Charges and Card Transactions. `getPaymentWhole` and `getPayPlanWhole` bring the stored rows with one `ETag`, but not what stands around them. What is missing is one thing in many places: **the account's charges with what is left on each.** Edit Payment, the income transfer, a payment plan's production, its credits, Add Multiple Adjustments and Select Procedure each read the family's whole history for it, and two of them work it out by a second rule.
**One new answer serves six windows** (`getAccountCharges`), four are new beside it, two are extended. Two windows write when they are opened. Two faults let staff see a wrong amount or lose a setting (YB1, YB2).

**Rights:** `AccountModule` for every read here, as the specification has it; what a user may change is said by the save, and by `Allowed` in the answer where a window greys its buttons. **Clinics:** a payment, a plan or a card is opened from its patient, whoever's clinic it is of. The lists of the whole practice (part 5) follow the rule of the other lists: `ClinicNum` left out means all of the user's clinics.

## Published since

The parts below say what was needed when both were compared. This is what the specification says since (main at `0cbf5da`, 2026-12-27), compared with them; where the two differ, this section holds.

**The windows' answers are there:** `getAccountCharges`, `getPaymentEdit`, `getNewPaymentEdit`, `getPayPlanEdit`, `getNewPayPlanEdit`, `getAdjustmentEdit`, `getNewAdjustmentEdit`, and `listAdjustments` with `Unattached`. They are operations of their own; `WholeETag` or `RowETag` in them is what the save takes.

| | In the specification | What the program takes from it, or does |
|---|---|---|
| Section 2, `Links` | not there: each charge has `LeftAttached` and `Left` | one answer serves both settings. The two agree with "explicit" and "explicit and implicit" |
| Sections 2 and 3, `Transfer`, `AsOf`, `Planned`, `ExceptPayNum`, `Offsetting`, `InsuranceOverpaid`, `Unattached` | there | one question for each window of section 1. Tx Credits of an old plan asks with `Scope=Family` and shows the patient's: credits of the family reach them |
| Section 3, Auto Split | `Credits` with what each still has | the program puts the screen's splits on `LeftAttached`, then the credits, then the new payment. Adjustments that offset each other are taken from `AmountOriginal`, `Splits` and `OnPlans`, before the screen's splits, and set off again after them |
| Section 3, settled charges | all come, `SettledLeftOut` is 0 | as recommended until the shorter answer is proved (Y1) |
| Section 4, a transfer in Edit Payment (type None) | `IsTransfer` | shows the account. The transfer itself is `createIncomeTransfer` with `PreviewOnly`, once, when the button is pressed: one rule, not a second in the program |
| Section 4, balances before the payment | not there | right: the window reads them and shows them nowhere |
| Section 4, `Allowed` | not there | right: the program decides by its own rules from the dates, the deposit, `IsReconciled` and `IsPast48Hours`; the save has the last word |
| Section 7, the buttons of the Income Transfer Manager | `CanTransfer`, `CanTransferFifo`, `Problems` | nothing to work out |
| Section 7, transfers of the family | `listPayments` with `PatNums`, `PayType`, `PayDateFrom`, `PayDateTo` | payments of type 0; `Parts=Transfers` is not needed |
| Section 8, a plan | `getPayPlanEdit` with `Figures`, `Splits`, `Payments`, `InsurancePayments`, `Production`, `Projected`, `ChargesDue`, `OrthoCaseNum`, `Signature` | all of section 8. The running balance is the program's |
| Section 9, Select Payment Plan of a claim | `getClaimEdit` with `PaymentEntry` has the insurance plans as they are stored | the window shows five figures beside them, which are still missing there |
| Section 12, a repeating charge | `getAccountModule` has the charges with `IsEnabled`, and `BillingCycleDay` with the patient | `HasActiveRepeatCharge` is not needed (Y10, second half) |
| Section 13, saved cards | `listCreditCards` in their order, without tokens, notes with card numbers masked | nothing more for the list |
| Section 15, Online Payments | `listPayments` by `PaymentSource`, `ProcessStatuses`, `ClinicNums` | names and an order are still missing |
| New: approved cards on no payment | `listOpenCardApprovals` | asked before a card is charged, voided or refunded; a call of its own |
| Y3, a charge paid meanwhile | `overpaid_procedure` counts the account at the moment of the save and names what is overpaid; for an adjustment and a plan's charge from the version that serves `getPaymentEdit` | answered: a question, never a refusal. `Basis` is not needed |
| Y12, decided (owner, 2026-12-27) | "All" is the clinics that the user may use and rows without a clinic | |

**Still missing in these answers,** for Auto Split to give what it gives today:

1. **A plan's charge: `Guarantor`.** With charges for plans on, the split is the guarantor's and stored splits are matched by the guarantor, not by the charge's patient.
2. **A plan's charge: whether its procedure is planned.** Such a charge is never paid by itself, neither by a credit nor by Auto Split; the procedure is in `Charges` only with `Planned`.
3. **A credit, and a split with `Transfer`: `PayPlanDebitType`.** Splits of a plan that take each other back are paired by principal and interest.
4. **Insurance payments by total: `ClaimNum`, or one entry for each claim, patient, provider and clinic.** The program adds them up so, and a claim whose payments by total come to 0 or less pays nothing.
5. **The order of `Credits`,** that of the rule, ending with the number. It is said for `Charges` only, and it decides which charge is paid.
6. **What the payment's own splits are on always comes:** a planned procedure without `Planned`, a charge of a patient outside the group, and in `PayPlans` the plan of a split when it is closed or somebody else's.
7. **`AsOf` left out is no limit, not today.** Only the Income Transfer Manager has a last day. Edit Payment of type None and the production for a dynamic plan count what is dated later too.
8. **`InsuranceOverpaid` left out:** the procedure is not at 0. It is below 0 by what the patient paid on it, at most by what is paid too much.

**Smaller:**

9. **`WriteOffEst`** in `Procedure`: Select Procedure shows the write-off and the estimated one apart.
10. **`AmountAvailable`** is with the program what was charged, with its adjustments, less the splits of other payments. The description says something else.
11. **`createIncomeTransfer` with `PreviewOnly`: `ExceptPayNum`,** for a stored payment that is made a transfer again.
12. **`Splits` of `getAdjustmentEdit`: the payment's date and `ProvNum`.** A changed provider is written to them, and the right to do so goes by that date.
13. **`Unattached`** leaves out an adjustment below 0 only when it is on no procedure.

**Not in it yet:**

14. **Recurring charges' history** with `recurringcharge.*`; **the portal's payments** (sections 14 and 15, Y9).
15. **Names** in the rows of `listDueRecurringCharges`, `listCardTransactions` and, for Online Payments, `listPayments`, there with an order by clinic, date and name (Y5, Y9).
16. **`updateRepeatChargeAmounts` with `PreviewOnly`** (Y10); **the plans one card may pay,** with their figures (Y11).
17. **Screens of the saves:** `transferClaimsPayAsTotal` and `createIncomeTransfer` name `getAccountCharges`; `issueDynamicPayPlanCharges` and the saves of a plan that leave its window open name `getPayPlanEdit` (Y4); the saves of one adjustment name `getAccountModule` too, as they are opened from the Account as well; the saves of cards name `listCreditCards`.
18. **`x-changed-by`** for `listCreditCards`, `listCardTransactions` and `listDueRecurringCharges`.

# Part 1. What is owed: `getAccountCharges`

## 1. What is read today

PE `GetConstructChargesData` reads for all patients of the family, or of the super family: all splits ever made, all completed procedures (the treatment planned ones too when asked), claim payments by total, payment plans with their splits, charges and links, all adjustments, all claim procedures. For plans of patients outside the family the same once more. Then `ConstructAndLinkChargeCredits` puts each credit on its charge.

| Window | For whom | Links | Special |
|---|---|---|---|
| Edit Payment | family, or super family | explicit, then implicit | this payment's splits as they are on the screen |
| Edit Payment, type None | family, or super family | explicit only | the same |
| Income Transfer Manager | family | explicit only | as of a date |
| Attached production of a dynamic plan | family, one patient shown | explicit only | with planned procedures; adjustments do not offset each other; what is on a plan is left out |
| Tx Credits of an old plan | family, one patient shown | explicit only, or both | with planned procedures |
| Add Multiple Adjustments | one patient | by the choice of credits | insurance overpayments count |
| Select Procedure | one patient | a **second rule** of its own: `AccountModules.GetListUnpaidAccountCharges` | the splits on the screen |

## 2. The question

`GET /patients/{PatNum}/AccountCharges`, with `Scope` (`Patient`, `Family`, `SuperFamily`), `Links` (`Explicit`, `ExplicitAndImplicit`), `AsOf`, `Planned`, `ExceptPayNum`, `Offsetting`, `InsuranceOverpaid`, `Unattached`.

**Each entry:** kind (procedure, adjustment, plan charge with interest or principal, unearned, unallocated split, claim payment by total), key, date, patient, provider, clinic, plan; the original amount, what is available and what is left; for a procedure code, tooth, status, tax and description, the fee and what was written off, paid and estimated by insurance, adjusted and paid by the patient; for an adjustment its type; for a plan charge principal or interest, and whether it is an offset. Of patients outside the family only plan charges.

**Beside the entries:** the patients named (name, clinic, provider, guarantor), those outside the family too; unearned money by type and hidden or not; the reasons why a transfer cannot be made for this family (3.19, 8 of the ledger's design), so FIT does not find out by a refusal.

**The rule** is that of the ledger's 3.19, the service's own port, which `createIncomeTransfer` uses already. One rule for all: the second one in Select Procedure ends (Y2).

## 3. Edit Payment works on

Staff change splits on the screen, and after each change the window works out again what is left. This stays the program's engine, as the ledger's design has it ("Who computes after the move"): a call for each key would be too slow. So it must have in memory what the engine needs:

- **With `ExceptPayNum`** the answer has the charges as they are without this payment. Then the program puts the splits of the screen on them. No second read when a split is added, changed or taken away, or the preference for the patient is ticked.
- **What is settled need not come.** A charge whose explicit links bring it to nothing, and the credits that did it, change nothing later: no implicit link reaches them. The answer leaves them out and says how many. A family of twenty years has thousands of them and perhaps ten open ones. The window shows settled charges only when a split of this payment is on them; those always come.
- **It is proved, not believed:** the shared test data of the ledger's design (its part 11) run both ways, whole and shortened, to the cent. Until that holds, the answer comes whole (Y1).
- **A new question** only for: super family on or off, type None on or off (other links), a changed patient. Each keeps the splits on the screen.

# Part 2. Payments

## 4. Edit Payment: `getPaymentEdit`

`GET /payments/{PayNum}/Edit`, and `GET /payments/NewEdit` with `PatNum` for a new one, like the two of appointments. The window has two to three dozen reads when it is opened.

| In the answer | Today |
|---|---|
| The payment, its splits, `ETag`, card transactions, accounting transaction | `getPaymentWhole` has these |
| `AccountCharges` as in part 1, for the family; `SuperFamily` as a part of its own | PE `GetLoadData` |
| Family; whether there is a super family | `Patients.GetFamily`, `GetSuperFamily` |
| Payment plans to attach to: open, without insurance, whose guarantor is the patient, else those of the family's patients; with category, date, total cost, balance, due now | `PayPlans.GetValidPlansNoIns`; the figures only when Select Payment Plan opens, with all charges and splits of these plans |
| The patients' names for splits outside the family | one read for each unknown patient |
| Deposit: number, date, amount, whether it is locked. Accounting: the account's name, whether the entry is reconciled or older than 48 hours | `Deposits.GetOne`, `JournalEntries.GetForTrans`; checked at Save |
| Saved cards of the patient, without tokens: masked number, expiry, company, usable for which button | `CreditCards.Refresh` |
| CareCredit, X-Web and PayConnect answers of the payment: company, state, number; what a void needs | three reads |
| The recurring charge it came from | `RecurringCharges` |
| `Allowed`: change, delete, new splits only, and why not | `Security.IsAuthorized` with the dates; stays as the program does it, the answer confirms |

**In memory already:** payment types, unearned types, clinics, providers, the accounts for payment types, card companies' settings.

**Two at once.** What the save needs of the payment is its `ETag`. What it needs of the charges is not: a charge paid by somebody else a minute ago is no reason to refuse, and today nobody is warned. The save already answers `UnallocatedSplits`. Recommended: `savePayment` takes the answer's `Basis` and says "the account has changed" as a question, not a refusal, when a charge that this payment pays has less left than the split (Y3).

**Before Save** the window asks six more questions: whether plans are overpaid, how much unearned there is, whether an allocation is needed, the stored splits. With the answer above all are in memory; the last word is `savePayment`'s.

**Payment, Delete and Refund** need nothing more. The account's screen comes with the save (READS-RD6, A5).

## 5. One split, and what it can be attached to

Edit Payment Split has no save of its own and should have no read:

- **The procedure's figures** (fee, write-off, insurance paid and estimated, adjusted, paid before) are in the entry. Today FSE reads all claim procedures, all adjustments and all splits of the patient for one procedure, again after each attach and detach.
- **Select Procedure and Select Adjustment** show the entries of the patient. For a patient outside the family (the box "From another family") it is the question of part 1 with that patient.
- **The payment plan:** the oldest charge due, from the plan's entries. A plan of a patient of another family with a guarantor in this family counts too.
- **Merged patients** are left out of the list of patients: `Family` says who was merged.

A split that staff took away in the window but have not saved is known to the window only. Select Procedure counts it as paid (YB3).

## 6. Prepayments

What is unearned, of whom, of which type and still free, is in the entries. The hidden types (planned prepayment) and that of payment plans are marked. Allocate Unearned opens Edit Payment with the amount and needs nothing else. The repeating charge that uses unearned money works in the service.

## 7. Income Transfer Manager

**Opening it writes:** it first transfers claim payments by total (`transferClaimsPayAsTotal`), when the user may. A read must not do that, and the window must not wait for it. The window sends the save, and that names the screen; so both come in one call, and without the right only the read is made (Y4).

**The question:** `getAccountCharges` with `Links=Explicit` and `AsOf`; the transfers of the family (payments of type 0: date, clinic, who paid), by date: `listPayments` lacks a choice by type and by several patients. Better they come as `Parts=Transfers`.

**The grid** groups the entries by patient, provider and clinic, leaves out the groups that come to 0.00, and "Show breakdown" adds the kinds. All from memory. Whether the buttons Transfer and FIFO are of any use is worked out twice more today; `createIncomeTransfer` with `PreviewOnly` says it, but is asked only when a button is pressed. The entries tell enough to grey them.

A changed date is a new question. The preview's `Basis` guards the transfer, as designed.

# Part 3. Payment plans

## 8. The plan: `getPayPlanWhole` with `Parts=Window`

The operation brings the plan, charges by date, links, what was paid, and whether a save stopped. A window needs beside it:

| | Old plan | Insurance plan | Dynamic plan |
|---|---|---|---|
| Names of patient and guarantor, the patient's clinic and provider | yes | yes | yes |
| Payments: one row for each date and payment, with type, check number, splits' principal and interest, charge | `PaySplits.GetForPayPlan` | claim payments, bundled: `ClaimProcs.GetBundlesForPayPlan` | as the old plan |
| The insurance plan's name | | yes | |
| Production: date shown, date of the production, provider, clinic, description, amount, override, what was charged and paid | | | `PayPlanProductionEntry.GetProductionForLinks` |
| The charges to come, for the whole life of the plan | in the charges | in the charges | `listProjectedPayPlanCharges` |
| Overcharged | | | PP `GetOverChargedPayPlans`, ten reads for one plan |
| On an orthodontic case | | | `OrthoPlanLinks` |
| Signed, and whether the signature still fits | `getPayPlanSignature` | | the same |
| Total cost, due now, accumulated due, principal paid, balance | worked out | worked out | worked out |

**One source per figure.** The five sums are in the Account's table of plans too (READS-RD6). They are the service's in both places. The running balance in the schedule stays the window's subtraction, since staff hide past rows.

**Splits of a plan without a charge,** left after Clear or Recalculate, are among the payments with charge 0; they are never dropped.

**Opening a dynamic plan writes:** the charges due are issued first (`issueDynamicPayPlanCharges`). The service's job does that every night, so on most days there is nothing to do. As in 7: the window sends the save and names the screen, only when the answer says `ChargesDue`. Then a plan that is only looked at is one read (Y4).

**A plan being changed on the screen.** Create Schedule, Recalculate and a change of terms are worked out by the program for a plan not saved yet; for a stored one the projected charges are the service's. That is so today and stays. When the projection cannot be read, the window says so and shows what was issued.

**New plan:** `GET /payplans/NewEdit` with `PatNum`: the names, the clinic, the provider, templates of the clinic, whether the guarantor is with a collection agency. The same for a plan opened from an orthodontic case, whose procedures are chosen already.

## 9. Production, credits, charges

- **Add production** (`FormProdSelect`): `getAccountCharges` with `Links=Explicit`, `Planned`, no offsetting, and `Unattached`: what is on no other plan. Today the whole family is read again each time the button is pressed, and the plans' credits and links by two more reads.
- **Tx Credits of an old plan:** the same, with the entries of this plan's credits; "Show implicitly paid" is the other kind of link and a new question.
- **Edit, delete, zero out a charge:** whether a payment is on it is asked by a read for each click; the payments of the plan are in memory. The save checks.
- **Print and Sign:** the sheet's figures are those of the window. No read.
- **Select Payment Plan** (from a payment, a claim, a claim payment): for the plans offered: date, patient, category, total cost, balance, due now, active. The caller's answer has them (4), for claims `PaymentEntry` (READS-RD6).
- **Templates:** a small table; `listPayPlanTemplates`, by clinic.

**What makes a plan's screen old:** `payplan.*`, `payplancharge.*`, `payplanlink.*`, `paysplit.*`, `payment.*`, for an insurance plan `claimproc.*` and `claimpayment.*`; for a dynamic plan also `procedure.*` and `adjustment.*` of the patient (a completed procedure changes the schedule), and the date. A window in which staff have changed something is not filled again by itself; it says that the plan has changed, and the save's `ETag` decides.

# Part 4. Adjustments and repeating charges

## 10. One adjustment

`getAdjustment` has the row. `Parts=Window` adds: the splits on it and whether it is on a plan (either greys Attach and Detach); the procedure's figures as in 2, **without** this adjustment; whether the guarantor is with a collection agency; the procedure's and the patient's names. For a new one from the Account these come with `AdjNum` 0 and `ProcNum`.

Today the window reads all claim procedures and all adjustments of the patient for the one procedure, at opening and after each attach. When it is opened from Edit Procedure, that window has the figures and passes them on.

**Select Adjustment** (from Edit Procedure): the patient's adjustments that are on no split and no plan, `Unattached`; `listAdjustments` cannot say this.

**Types** and the default percent are lists in memory.

## 11. Several adjustments

`getAccountCharges` for the patient, with `InsuranceOverpaid`. The three choices of credits (all, allocated, none) are: both kinds of links, explicit only, and explicit only with the credits not shown. The first needs other links. Both come at once with `Links=Both`: two figures for what is left in each entry. Then no choice asks again (Y1).

Added adjustments are put on the entries by the program until OK.

## 12. Repeating charges

- **The patient's** come with the Account. The window for one needs also the patient's billing day, and whether there is another active one: `BillingCycleDay` and `HasActiveRepeatCharge`, in the Account's answer.
- **The patient's name in the change of many** (`FormRepeatChargeEditMulti`): by code, amount, super family and start date: `updateRepeatChargeAmounts` with `PreviewOnly` answers how many and whose. `listRepeatCharges` cannot choose by amount or super family. Today it reads each patient for the log and once more for the file.
- **The run** (`FormRepeatChargesUpdate`) reads nothing. When it was last run is a preference.

# Part 5. Recurring charges and cards

## 13. The patient's saved cards

`listCreditCards` with `PatNum` has what Credit Card Manage shows: masked number, clinic, dates, amount, frequency, plan, active, and `TokensFor` in place of the tokens for the column of each company. **In the order of the list,** first the highest `ItemOrder`; then by key. Never a token.

**Whether another row has the same token** (`IsTokenShared`) is needed before a card is deleted at the company; it is there.

**One card** needs beside its row the payment plans it can pay, with total cost and the patient's name: open plans without insurance whose guarantor is this patient, **and the plan it pays now**, whatever that is (YB1). Today the window reads the patient for each plan. The next charge date is worked out by the program from what is typed.

## 14. Recurring Charges, and their history

**The list due** is `listDueRecurringCharges`, in use. The program still reads the patients' names from the database after it; `PatientName` belongs into the row, as `RecordReference` elsewhere (Y5). The list is one that is worked in: it is read again before Send, which stays.

**The history has no operation:** `GET /recurringcharges/History`, `DateFrom`, `DateTo` (a month is proposed), `ClinicNums`, `Statuses`, `Automated`, `Next`. Each row: number, patient and name, clinic, time, status, user or by itself, family balance, plan due, total, repeating amount, charged amount, the payment if it still exists, the error's text on demand. Order: time, then key. The range is always set. A changed filter within the range is answered from memory, as today. Events: `recurringcharge.*`, which the specification does not list; without them the window shows the state of its last Refresh, as it does now.

**Go to payment** from there is `getPaymentEdit`.

## 15. Card transactions

`listCardTransactions` fills the window but for two things:

- **Names:** patients, payments, adjustments are read from the database after the answer (FCT, `CardListNames.Read`). The answer should have the references with names (Y5).
- **The patient portal's payments** by X-Web and PayConnect are not card transactions and come from two tables of the program's by a query of its own (XW `GetApprovedTransactions`). `GET /cardtransactions/Portal`, by date and clinics: company, patient and name, amount, time, type, masked number, expiry, clinic, transaction, payment and whether it exists, voided or returned already. The token (`Alias`) that a return needs is not in the answer: the return is an attempt of its own and finds it at the service.

X-Web Transactions opens only while the ledger is saved by the program, and ends with that way.

**Online Payments** (`FormOnlinePayments`): payments by date, state (`ProcessStatus`) and source: `listPayments` lacks these two choices and the patient's name. The last 30 days and "pending" are proposed. Order: clinic, date, name; the order goes into the answer, as there is a `Next`. It opens from its alert as well: pending ones are few, but an office that never marked them has years of them, so the range stays.

**The registers' own report** (X-Charge, by file) is `importXChargeTransactions`, and its comparison with the payments a report (RD-8).

# Part 6. For the service

The verdicts: **BUG** the program is wrong; **OWNER** a choice for the owner, with our recommendation; **CLOSE (API)** the service adds it; **CLOSE (program)** the program adapts.

| | What | Verdict |
|---|---|---|
| Y1 | **`getAccountCharges`** by part 1, also inside other answers; settled charges left out with their number once the shared test data prove that no amount changes by it; `Links=Both` for two figures at once | CLOSE (API) |
| Y2 | **One rule for what is left on a procedure:** Select Procedure takes that of the ledger's 3.19. Figures differ from today's where unallocated credits are spread (by date there, by provider and patient first in 3.19), and the two windows then agree | CLOSE (program) |
| Y3 | **`savePayment` asks when a charge has been paid meanwhile.** Today two people can pay the same charge at the same time without a word, and the account has an overpaid procedure. Recommended: a question that names it, never a refusal | OWNER |
| Y4 | **Windows that write when opened** (Income Transfer Manager, dynamic plan): the save first, only when there is something to do, naming the screen: `transferClaimsPayAsTotal`, `issueDynamicPayPlanCharges` with `x-screens`; `ChargesDue` in the plan's answer | CLOSE (API), CLOSE (program) |
| Y5 | **Names in the rows** of `listDueRecurringCharges` and `listCardTransactions` | CLOSE (API) |
| Y6 | **`getPaymentEdit`** and the one for a new payment, by section 4 | CLOSE (API) |
| Y7 | **`getPayPlanWhole` with `Parts=Window`,** the one for a new plan, by section 8; `GetOverChargedPayPlans` as in READS-RD6, A8 | CLOSE (API) |
| Y8 | **`getAdjustment` with `Parts=Window`;** `listAdjustments` with `Unattached` | CLOSE (API) |
| Y9 | **Recurring charges' history,** with events of its own; the portal's payments; `listPayments` with `ProcessStatus`, `PaymentSource`, `PayType` and names | CLOSE (API) |
| Y10 | **`updateRepeatChargeAmounts` with `PreviewOnly`;** billing day and "has an active one" in the Account | CLOSE (API) |
| Y11 | **One card's payment plans,** the present one always among them | CLOSE (API) |
| Y12 | **"All" clinics in the portal's payments:** the user's, as in Card Transactions and Online Payments. The same question as P5 and R2 of READS-DEPOSITS and L2 of READS-RECALLS; X-Web Transactions takes every clinic today | OWNER |
| Y13 | **The saves name their screens** as in READS-RD6, A5: from a payment, plan, adjustment, card or charge the Account; from the lists of part 5 the list | CLOSE (API) |

**The size.** No budget before a measure. To measure on the trial's data: Edit Payment for the family with the longest history, whole and without settled charges; the same for the largest super family; a dynamic plan with 60 charges and 20 procedures. The calls: one to open each window, none for a split, one for another scope, none after a save.

# Part 7. The program's own bugs

All are in code that the move replaces. YB1 to YB3 are a few lines each.

| | Bug | Place |
|---|---|---|
| YB1 | A saved card whose recurring charge pays a payment plan that is not in the list (the plan got another guarantor since) shows "None", and Save takes the plan off the card without saying so. The next recurring charge then pays the account, not the plan | FCE `FormCreditCardEdit_Load`, and where Save sets `PayPlanNum` |
| YB2 | Select Procedure takes the credits of an old payment plan off a procedure only when the patient is the plan's guarantor. For a child on a parent's plan the procedure shows as wholly unpaid. Dynamic plans are right | FPS `FormProcSelect_Load`: `PayPlans.GetForPats(null,_patNum)` |
| YB3 | A split that was taken away in Edit Payment and not saved yet still counts as paid in Select Procedure; Edit Payment Split leaves it out | FPS `FormProcSelect_Load`, the loop over `ListPaySplits` |
| YB4 | The portal's payments of exactly midnight after the last day are listed too | XW `GetApprovedTransactions`: `BETWEEN` up to the day after |
| YB5 | Slow: for the figures of one procedure all claim procedures, adjustments and splits of the patient are read, again after each attach and detach | FSE `FillProcedure`; FA `FillProcedure` |
| YB6 | Slow: one read for each payment plan's patient, and one or two for each repeating charge | FCE `FormCreditCardEdit_Load`; `FormRepeatChargeEditMulti` |

# Part 8. Not read

The service's code; the seven card buttons of Edit Payment, whose calls are designed in the ledger's 4.2; the company's own windows; the printed plan and the receipt; the rest of FPP and FPD where they only work out amounts; finance and late charges, which are runs of the service; accounting, deposits (READS-DEPOSITS); the reports; plug-ins.
