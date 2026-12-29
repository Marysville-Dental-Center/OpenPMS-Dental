# The ledger onto the OpenPMS API (M-J): inventory and design

Status (2026-12-24): built and **switched off** ([port note MA-ROUTE-LEDGER](../port-notes/MA-ROUTE-LEDGER.md); section 7.5 says what was built and where it differs from the design). Before that: inventory (track M-J of
[api-migration.md](api-migration.md), wave 4). Read against the program's `main` of 2026-12-22, the specification at `682c7be`
(`tools/catalog`) and the service at `55c67c6` (`crates/api/src/routes/core`, `crates/core/src`). Paths: `DI/` is `OpenPmsDentalBusiness/Data Interface/`, `PE` is
`OpenPmsDentalBusiness/Db Multi Table/PaymentEdit.cs`, `PPE` is `OpenPmsDentalBusiness/Db Multi Table/PayPlanEdit.cs`, `B/` is `OpenPmsDentalBusiness/`, `F/` is
`OpenPmsDental/Forms/`, `MM/` is `OpenPmsDental/Main Modules/`, `Frm/` is `WpfControlsOD/Frms/`, `L/` is `OpenPmsDental/Logic/`. `C` after an amount means the currency format of
the computer (`ToStringNetFx("c")`).

## 1. Summary

1. 18 tables: 16 to move, 1 already the API's (`carecreditwebresponse`), 1 dead (`payconnectresponseweb`). About 90 writer methods, some 270 calls; 49 saves.
2. The service already writes most of these tables for its own jobs and holds the allocation rules in Rust (`paysplit.rs`, `paysplit/ledger.rs`, `paysplit/transfer.rs`,
   `income.rs`, `payplans.rs`, `payments.rs`). What is missing is the desk's side: none of the ledger's writes is served to a window.
3. Hardest: card payments at the desk. The bugs of section 9 that lose money are fixed in the program ([BUGS-LEDGER](../port-notes/BUGS-LEDGER.md)); this gap is not. The payment row a charge belongs to is made before the window opens, the result lives in the window's memory until Save, and closing the
   window deletes the row: a card can be charged and nothing on the account says so (section 4.2). The answer is an attempt recorded before the charge, and the payment
   written by the API with the answer.
4. Hard: Edit Payment's one Save (10 steps, 7 tables, two of them accounting's), and the dynamic payment plan, whose window writes from nine places before and beside its Save.
5. The allocation rules have three settings that change them (Rigorous Accounting, Rigorous Adjustments, Allow prepayments to providers) and an order that decides who gets the
   money. Section 3.19 states them with numbers; the program keeps computing what a window shows, the API computes what it writes by itself.
6. Four permissions the specification asks for (`PayPlanChargeEdit`, `RepeatChargeCreate`, `...Update`, `...Delete`) can't be granted in the program: they would refuse everyone
   (5.1).
7. Build in this order: (a) adjustments and installment plans; (b) card attempts and saved cards; (c) payments, refunds, transfers; (d) deposits; (e) static, then dynamic plans,
   then templates and signatures; (f) repeating charges, finance and late charges, terminals, X-Charge import, maintenance. (b) comes before (c): a payment window routed without
   it would keep the gap.

## 2. Tables

| Table | State | Note |
|---|---|---|
| `adjustment` | kept | also written by completing a procedure (M-B), breaking an appointment (M-D) and the API's own jobs |
| `payment` | kept | also `ClaimProcs` transfers (claims), M-B's prepayment transfer, the API's recurring charges, Family Balancer, patient-facing payments |
| `paysplit` | kept | the same; splits carry `ProcNum`, `AdjNum`, `PayPlanNum`, `PayPlanChargeNum`, `UnearnedType` |
| `payplan` | kept | static, insurance, dynamic; `InsSubNum` and `PlanNum` are also changed by InsPlans and InsSubs (M-F) |
| `payplancharge` | kept | dynamic plans' due charges are already issued by the API (`issueDynamicPayPlanCharges`); the program still writes the rest |
| `payplanperiodskipped` | new, the program's own | the periods of dynamic plans whose charge staff deleted or moved (section 9, number 75). Written with the delete or the move, by whoever does it; the API's account needs SELECT, INSERT and DELETE on it |
| `payplanlink` | kept | dynamic plans' production; also `OrthoCaseProcedureLinker` (M-B) |
| `payplantemplate` | kept | hidden, never deleted |
| `deposit` | kept | also the automatic deposit of a claim payment and of an ERA (claims) |
| `installmentplan` | kept | |
| `creditcard` | kept | holds processors' tokens: never in a list answer, a log line or an event |
| `recurringcharge` | kept | the API's job writes them; the program writes one row for a payment entered as a recurring charge, and deletes pending ones |
| `repeatcharge` | kept | the run is the API's (`runRepeatingCharges`); the rows are the program's |
| `payterminal` | kept | PayConnect's and Global Payments V2's terminals |
| `tsitranslog` | kept | the API's Transworld sending writes most; the program writes the lines that keep adjustments and payments out of the next file |
| `xwebresponse` | kept | X-Web and Global Payments V1 (EdgeExpress) requests: the program's only attempt record today |
| `xchargetransaction` | kept | an imported report, for reconciling; nothing else reads it |
| `carecreditwebresponse` | **the API's** | every writer in `DI/CareCreditWebResponses.cs` has no caller left. Left out below, except the window's part (4.2) |
| `payconnectresponseweb` | **dead** | `PayConnectResponseWebs.Insert` and `Update` have no caller; `L/PayConnectL.cs:15` only says that the portal's voids were removed. Two windows still list old rows. Reads stay |

### 2.1 What already goes through the API (left out; the seams)

| Area | Where | The seam with this track |
|---|---|---|
| Statements, invoices, stored aging | [scheduled-processes-api.md](scheduled-processes-api.md) section 4 | the API's invoice sets `StatementNum` on adjustments and plan charges; `setStatementProdsLateCharge`, `clearStatementProdsLateCharge` for late charges; `updateAccountAging` after a save |
| Repeating charges' run, dynamic plans' due charges, recurring card charges, Family Balancer | [od-service-jobs-api.md](od-service-jobs-api.md) sections 5 and 7 | the job and these saves lock the same plan, card and family (the service's `UnitLock`). `RepeatCharges.RunRepeatingCharges`, `RecurringChargerator`, `FamilyBalancer` and `IssueChargesDueForDynamicPaymentPlans` are reached only from the program's tests |
| Quarterly repeating charge adds 4 months | the service's `docs/billing-charges.md` section 3 | was kept on purpose; three months since 2026-12-25 (section 9, number 88) |
| Transworld sending and its log | [od-service-jobs-api.md](od-service-jobs-api.md) section 7 | 3.15 |
| Claims, insurance payments, transfer of payments by total, insurance overpayments | [claims-move-program.md](claims-move-program.md) | `updateClaimPayment` for the deposit number; `detachClaimProcsFromPayPlan`; `transferClaimsPayAsTotal`; `transferInsuranceOverpayments` |
| Dynamic plans' future charges | [payplan-projection.md](payplan-projection.md) | the window shows `listProjectedPayPlanCharges` and must not compute them again |
| CareCredit | [od-service-jobs-api.md](od-service-jobs-api.md) section 7 | the page, the pull-back and the refund are the API's; the payment row is still the program's |

### 2.2 Dead writers (delete with the move, nothing calls them)

`Adjustments.DetachFromInvoice` 503 and `DetachAllFromInvoices` 512; `Payments.InsertMany` 322, `InsertFromPayConnect` 371, `InsertFromCareCredit` 401, `InsertFromPaySimple`
426; `PaySplits.Delete` 478 and `DeleteForPayment` 501; `PayPlans.InsertMany`, `RemoveMobileAppDeviceNum`, `UpdateMobileAppDeviceNum`, `TrySignPaymentPlan`,
`UpdatePaymentPlanSignatures`; `PayPlanLinks.Update` 124; `CreditCards.InsertFromPayConnect` 99; `RepeatCharges.UpdateChargeAmt`; `TsiTransLogs.Update` and `DeleteMany`; `PE`
3369 `CreateAndInsertUnallocatedPayment`; `Adjustments.CreateOrUpdateSalesTaxIfNeeded` (always off: `AvaTax.IsEnabled` is false). Owner's rule "nothing is cut": these are
unreachable, not features; the tests that call them go with them only when the API has the same test.

## 3. Writers

"Log" is the security log: permission type, then the text. `BillingList` is the refresh signal of the Billing window (`InvalidType.BillingList`). `<ref>` is the record reference
(`RecordReferenceText`), shown as a name in the Audit Trail. No writer of this area queues an HL7 or HIE message, or an event.

### 3.1 The rules every date meets (`B/Db Multi Table/Security.cs:186-345`)

| Check | Permissions | Words |
|---|---|---|
| Not granted | all | "Not authorized." + "A user with the SecurityAdmin permission must grant you access for:" + the permission |
| Global lock by date or by days (`SecurityLockDate`, `SecurityLockDays`): `AdjustmentCreate`, `AdjustmentEdit`, `PaymentCreate`, `PaymentEdit`, `InsPayCreate`, `InsPayEdit`, `PayPlanEdit` | not an administrator unless `SecurityLockIncludesAdmin`; not for the date 1/1/0001 | "Locked by Administrator before <date>", "Locked by Administrator before <N> days." |
| The group's own date or days: `PaymentCreate`, `PaymentEdit`, `AdjustmentCreate`, `AdjustmentEdit`, `DepositSlips`, `ProcCompleteAddAdj` | the least strict of the user's groups | "Not authorized for" + the permission + "Date limitation" |

- `PayPlanEdit` has the global lock and no date of its own; the preference `PayPlansIncludeInGlobalLock` off takes it out of the lock (`PayPlanGlobalLock`).
- `DepositSlips` has its own date and **not** the global lock.
- Which date: a new payment its `PayDate`; an existing one both the stored and the new date (`F/FormPayment.cs:2924`, load); an adjustment `AdjDate`; a deposit `DateDeposit`; a
  plan `PayPlanDate`.
- Future dates: `FutureTransDatesAllowed` or, for payments, `AccountAllowFutureDebits` lets them through.
- The API's permission check knows these rules already for claims and procedures (`perms.rs`); `PayPlansIncludeInGlobalLock` and the two dates of an existing payment are to be
  added.

### 3.2 `adjustment` (`DI/Adjustments.cs`)

| Writer | Called by | What it does; log |
|---|---|---|
| `Insert` 353 | FormAdjust 454, FormAdjMulti 609, FormFinanceCharges 473 and 490, FormPayPlan 1252, FormProcEdit 2663 and 2969, the ones below | sets `SecUserNumEntry`; the row |
| `Update` 494 | FormAdjust 467, FormProcEdit 2664, ControlAccount 1461 and 1473 (invoice, only without the statements area) | the whole row as read earlier |
| `Delete` 527 | FormAdjust 503, FormPayPlan, ControlAccount 1176, FormProcEdit 2969 | the row; `paysplit.AdjNum` 0 (`PaySplits.UnlinkForAdjust`); `statementprod.LateChargeAdjNum` 0. The caller logs |
| `DeleteForProcedure` 539 | completing undone, procedure deleted (M-B), FormProcBroken 127, RepeatCharges 601 | per row `AdjustmentEdit` "Delete adjustment for <ref>, <C>"; rows; late charge numbers. The splits keep the number (bug 24) |
| `CreateAdjustmentForDiscount` 366, `CreateAdjustmentForDiscountPlan` 383, `CreateAdjustmentForSalesTax` 433 | M-B (api-procedures.md 3.4); sales tax also Account module, Add Sales Tax (4.13) | "Adjustment made for discount plan: <f>", "Adjustment made for sales tax: <amount>" (`AdjustmentCreate`) |
| `CreateLateChargeAdjustment` 472 | FormLateCharges 232 | type `LateChargeAdjustmentType`, note "Late charge for statement sent on <date>."; log `AdjustmentCreate` "Adjustment for late charge for statement sent on <date>, Amount: <C>"; `statementprod.LateChargeAdjNum` of the items |
| `UndoFinanceOrBillingCharges` 660 | FormFinanceCharges 215 | rows of the type and date; those with a split or a plan link are skipped and listed; log `AdjustmentEdit` "Delete adjustment for patient, undo finance charges: <ref>, <C>" ("billing charges") |
| `UndoLateCharges` 722 | FormLateCharges 311 | the same; log "Late charges dated <date> undone, Adjustment deleted, Amount: <C>" |
| `CreateNegativeAdjustmentsForRefund` | ControlAccount 1159 | makes objects only, for FormAdjMulti |

Validation in the windows: 4.10, 4.11. Delete checks: a split, a plan link. After each: a line in `tsitranslog` when the guarantor is in collections (3.15).

### 3.3 `payment` (`DI/Payments.cs`)

| Writer | Called by | What it does; log |
|---|---|---|
| `Insert` 286 | the pre-made row: ControlAccount 2857 (Payment, Prepay, Allocate Unearned, a payment from collections), ClaimL 412 (allocate unearned to a new claim), FormClaimEdit 2593 (provider transfer) | sets `SecUserNumEntry`; the row, `DepositNum` included. No log until Save |
| `Insert(payment, splits)` 308 | transfers, refund | writes nothing and answers 0 when there are no splits; `IsSplit`; splits get `PayNum` |
| `MakeNegativePaymentsRefund` 535 | ControlAccount 1169 (Refund) | a payment dated today of −amount, same type, clinic and patient, and a negative copy of every split |
| `InsertVoidPayment` 505 | X-Charge, Global Payments V1 and V2, PayConnect, PaySimple | copy of the original with −amount, receipt, note, `IsCcCompleted`; negative copies of the splits. The day of the void, on no deposit (bug 7, question 1). `InsertEntriesForVoid` then makes the opposite of the payment's accounting transaction (4.2) |
| `InsertReturnXWebPayment` 461 | FormPayment 3578, FormXWebTransactions 319 | the same dated now; a partial return cuts the splits in their order |
| `InsertFromXWeb` 336 | EdgeExpress.cs:1239, XWebs.cs:489, 546 | payment for an answer without a window; splits by `ProcessPaymentForWeb` 1097; log `PaymentCreate` |
| `Update(pay, excludeDepositNum)` 570 | FormPayment (2), FormDepositEdit 661 | "Payment Date must not be a future date.", "Invalid Payment Date"; the whole row, then `DepositNum` unless excluded |
| `Delete` 613 | FormPayment 2998, 4490, 4550; ControlAccount 1174 | "Not allowed to delete a payment attached to a deposit." (only when the amount is not 0); payment, then splits, then `recurringcharge.PayNum` 0 |
| `CreateTransferForTpProcs` 1042 | M-B (TP to complete), breaking an appointment (`BrokenApptPrepayments`, M-D) | payment of 0, type 0, note "Automatic transfer from treatment planned procedure prepayment.", pairs of splits, the original's `ProcNum` 0; log `PaymentCreate` "Automatic transfer of funds for treatment plan procedure pre-payments." |
| `AlterLinkedEntries` 846 | FormPayment save | `transaction`, `journalentry` (M-L; 8) |
| `PE` 3448 (claim received), 2375, 3851; `PPE` 1357, 1366, 1600; `ClaimProcs` 324 | transfers made by other saves | "Income transfer automatically created upon claim received.", others in their rows below |

Log of a save (`GetSecuritylogEntryText` 1001): new `PaymentCreate` "Payment created for <name> with payment type '<type>', clinic '<abbr>', amount '<C>'"; changed `PaymentEdit`
"Payment edited for <name>" + per change "\r\n amount|clinic|payment date|payment type changed from '<old>' to '<new>'". Type 0 reads "Income Transfer". The patient's **name**
is stored (bug 9); the service's own `log_text_new` has the reference. Delete: `PaymentEdit` "Delete for: <ref>, <C>, with payment type '<type>'".

### 3.4 `paysplit` (`DI/PaySplits.cs`)

| Writer | Called by | Note |
|---|---|---|
| `Sync` 466 | FormPayment save | the payment's list against the list read at load: insert, update, delete |
| `InsertMany` 135, 143 | refunds, voids, transfers, claims' transfers | |
| `Insert` 398, `Update` 411 | web payments, `BrokenApptPrepayments` 80 | |
| `DeleteMany` 488 | `PE` 2275 (`ReAutoSplit...`, Family Balancer) | reached only from tests |
| `UpdateAttachedPaySplits` 430 | FormProcEdit 2658, Procedures 1678 (M-B) | `ProvNum` of every split of the procedure |
| `UpdateProvForAdjust` 448, `UnlinkForAdjust` 439 | FormAdjust | |
| `PaySplitPayPlanAttach` 295, `Procedures` 2224 (forced delete), `DatabaseMaintenances` | tools | raw SQL (7.3) |

The window for one split (`F/FormPaySplitEdit.cs`) writes nothing but its **log**, at once (792, 670), before the payment is saved: "Paysplit created" [" using Edit Anyway"] + "
with provider <abbr>" or " without a provider" + ", clinic <abbr>" + ", amount <F>" + ", payment plan <ref>"; "Paysplit edited" + changes of provider, clinic, amount, patient,
payment plan; "Paysplit deleted for: <name>, <C>, with payment type '<type>'". Cancel of the payment then writes more lines to take them back: "New paysplit canceled.", "Payment
changes canceled:" with the changes. In the move the lines are written by the save, once, for what was saved; the cancel lines end.

### 3.5 `payplan` (`DI/PayPlans.cs`)

| Writer | Called by | Note |
|---|---|---|
| `Insert` 516 | ControlAccount 4899 (dynamic), 4905 (insurance), FormOrthoCase 968 | the pre-made row; permission `PayPlanEdit` before |
| `Update` 594 | FormPayPlan 1263, `PPE` 2107, FormSheetFillEdit 2618 (signature), AutoClose 827 | the whole row |
| `UpdateTreatmentCompletedAmt` 545, `UpdateTreatmentCompletedAmtForDynamicPaymentPlan` 574 | completing a procedure (M-B) and charge changes | `CompletedAmt`; log `PayPlanEdit` "Payment Plan Tx Completed Amt changed from A to B (+C), after procedure <code> was set complete." |
| `Delete` 605 | FormPayPlan, FormPayPlanDynamic, FormOrthoCase 942, 1123 | checks and order: 4.18 |
| `AutoClose` 749 | `Frm/FrmPayPlansClose` | 4.19 |
| `InsPlans` 1475, `InsSubs` 428, `SheetDefs` 304 | plan merged, subscriber deleted, sheet deleted | raw SQL (M-F, M-H) |

Log of a save (`L/PayPlanL.cs:216`), all `PayPlanEdit` with the plan as FKey, first match for a new plan, else each that applies; the prefix is "Patient ", "Insurance " or
nothing for a dynamic one: "Payment Plan created.", "reopened.", "signed.", "signature invalidated.", "guarantor changed from <ref> to <ref>.", "Tx Completed Amt changed ...",
"Down Payment Changed from A to B (...), payment plan #N." (`PayPlanAudits`), "ins plan changed.", "note changed.", "closed.". Printing writes none. `PayPlanUnlock`: "Payment
plan unlocked."

### 3.6 `payplancharge` (`DI/PayPlanCharges.cs`)

| Writer | Called by | Log |
|---|---|---|
| `Sync` 339 | FormPayPlan 1281 (static, insurance) | `PayPlanChargeEdit` "Added.", "Deleted.", "<X>, and <Y> changed." |
| `Insert` 247, `InsertMany` 256 | `PPE` 1259, 1569, 2086, 2140, 2174; FormPayPlanDynamic 1096 (next charge early); FormPayPlanChargeSelection 85; FormRpDPPOvercharged 296 | the dynamic ones: 4.17 |
| `Update` 321, 330 | FormPayPlanDynamic 303, 306, 997, 1000; FormPayPlanChargeSelection 88, 108, 128; ControlAccount 1219; `PPE` 2181 | the changes; "Principal and interest zeroed out." |
| `Delete` 392, `DeleteMany` 402, `DeleteDebitsWithoutPayments` 366 | the same windows; `PPE` 2244 | "Deleted." |
| `UpdateAttachedPayPlanCharges` 273, `DeleteForProc` 351 | M-B | static plans: a credit's date is the procedure's when complete, else the last date there is |
| `UpdateInsPlanPayPlanCharges` 307 | FormPayPlan | insurance plans' claim procedures |

`PayPlanChargeDateEdit` is asked only when the plan has an APR (`F/FormPayPlanChargeEdit.cs:89`); opening the window then logs "... Payment Plan Charge with amount due of <C>
was viewed." (99).

### 3.7 `payplanlink`, `payplantemplate`

- `payplanlink`: `Sync` 100 (`PPE` 2108), `Delete` 135 (`PPE` 2245), `Insert` 112 (`OrthoCaseProcedureLinker` 328, M-B). No log.
- `payplantemplate`: `F/FormPayPlanTemplateEdit.cs` 208, 212, from Setup (`Setup`; "Pay Plan Templates" logged when the list opens) and from the dynamic plan. "Please fix data
  entry errors first.", "Please enter a name first.", "Please add values to either Payment Amount or Number of Payments.", "You can not have values for both Payment Amount and
  Number of Payments." No signal. `SheetDefs` 305 clears `SheetDefNum`.

### 3.8 `deposit` (`DI/Deposits.cs`)

`Insert`, `Update`, `Delete` 113 ("Cannot delete deposit because it is attached to a transaction."), `DetachFromDeposit`: FormDepositEdit 539, 646, 650, 692, 699, 900, 960;
FormClaimPayEdit 621, 671; ClaimPayments 279; Etranss 1566 (claims). Permission `DepositSlips` on the deposit's date. Log `DepositSlips` "<date> New <C>", "<date> <C>".

### 3.9 `installmentplan` (`F/FormInstallmentPlanEdit.cs` 38, 61, 64)

One per family: "Family already has an installment plan." (`MM/ControlAccount.cs:2768`). "Please enter valid dates.", "Please enter a valid monthly payment.", "Please enter a
valid annual percentage rate (APR)."; "Are you sure you would like to delete this installment plan?". No permission, no signal; a `PayPlanEdit` line (question 4). Used by finance charges (its APR instead
of the run's) and statements.

### 3.10 `creditcard` (`DI/CreditCards.cs`)

| Writer | Called by | Log (`CreditCardEdit`) |
|---|---|---|
| `Insert` | FormCreditCardEdit 724, 876; FormCreditCardManage 463; FormPayConnect2 512; FormPaySimple 419; GlobalPaymentsV2.cs 432 | "Credit Card Added"; "Global Payments V2 card added, ending <last 4>" |
| `CreateNewOpenEdgeCard` 1005 | FormPayment 2557, 4310; Manage 280, 397 | "Credit Card Added" (twice from Manage 397, 399) |
| `InsertFromXWeb` 113 | EdgeExpress.cs:1227 | none; an existing token is not saved again |
| `Update` | FormCreditCardEdit 880 + `InsertAuditTrailEntry` 158; Manage 84 (renumbers `ItemOrder` **while filling its grid**), 506 (move), 534, 563 (order); PayConnect2 519; PaySimple 423; FormPayment 4305, 4331; FormRepeatChargeEdit 219; PaySimple.cs 444; XWebs.cs 496 | old and new address, ZIP, **tokens** (bug 10); move: `CreditCardMove` "Credit card moved to <ref>", "... from <ref>" on both patients |
| `DeleteAndRefresh` 261 | FormCreditCardEdit 578, XWebs.cs 602 | "Credit Card Removed"; renumbers |
| `SyncDefaultProcs` 307 | FormDefaultCCProcs 38 (Setup) | every card not `ExcludeProcSync`: `Procedures`; "Default CC Procedures" (Setup) |
| `RemoveRecurringCharges` 1024 | a plan closed or deleted | amount, dates, frequency, plan number cleared |

Checks: 4.23.

### 3.11 `recurringcharge`

- FormPayment 3062: a new payment marked as a recurring charge gets a row, `ChargeSuccessful`, with the family's and the plan's balance and the user.
- `F/FormRecurringChargesHistory.cs:224`: Delete Pending. "Delete this pending recurring charge?\r\n\r\nAnother user or service may be processing this card right now."; "This
  recurring charge is no longer pending. Unable to delete." No permission, no log.
- `Payments.Delete`: `PayNum` 0. Everything else is the API's run.

### 3.12 `repeatcharge` (`DI/RepeatCharges.cs`)

`Insert`, `Update`, `Delete` from FormRepeatChargeEdit 408, 413, 301, FormRepeatChargeEditMulti 88, and three menu items of the Account module (`MM/ControlAccount.cs` 1919 to
1968) whose menu, `contextMenuRepeat`, is on no button: unreachable. Log (`InsertRepeatChargeChangeSecurityLogEntry` 86): `RepeatChargeCreate`, `RepeatChargeUpdate` ("<field>
'<old>' changed to '<new>'", "Note Edited"), `RepeatChargeDelete`; a created or deleted one has "Has a note" or "No note", never the text (bug 69). These three types are in the log only; no permission is asked.

### 3.13 `payterminal`

FormPayTerminalEdit 52, 66, 69 ("Terminal ID is required.", "Are you sure you would like to delete this payment terminal?"), the setup windows of PayConnect (379) and Global
Payments V2 (211). No permission of its own (the setup windows need `Setup`), no log, no signal. `BackfillPayConnectIntegration` 199 runs when Global Payments V2 is prepared;
the service does it at start (`setup_program_rows.rs`): the program's goes.

### 3.14 `xwebresponse`, `xchargetransaction`

- `xwebresponse`: EdgeExpress.cs 742 (a row for every web request: page made, alias, void, return), 1220 and 1317 (`TrySettle`, `TryClaim`: one conditional statement each, the
  program's safe way against two workers), 1267; XWebs.cs 234; FormPayment 3580; FormXWebTransactions 321.
- `xchargetransaction`: `F/FormXChargeReconcile.cs:93-97`, permission `Accounting`: a CSV report of X-Charge; a row that is there already with the same batch, item, patient,
  time, type and amount is replaced. No log.

### 3.15 `tsitranslog` (`DI/TsiTransLogs.cs`)

- `CheckAndInsertLogsIfAdjTypeExcluded` 153, after every adjustment insert: only when Transworld is on for the guarantor's clinic and the guarantor is in collections. The
  adjustment's type is one of the two excluded types: type `Excluded`, "Adjustment type is set to excluded type from transworld program properties."; or staff answered that it
  came from Transworld: type `None`, "This was not a message sent to Transworld.  This adjustment was entered due to a payment received from Transworld." Amount: the
  adjustment's less what is already logged for it.
- `MM/ControlAccount.cs:2903`, after a payment entered "from TSI": one line per split, "This was not a message sent to Transworld.  This paysplit was entered due to a payment
  received from Transworld.", −split − already logged.
- `AccountBalance` in both comes from the guarantor's stored aging before the change.
- In the move: `IsFromCollections` in the request; the API writes the line after the row it is about.

### 3.16 Finance, billing and late charges

| | Finance or billing charge (`F/FormFinanceCharges.cs`) | Late charge (`F/FormLateCharges.cs`) |
|---|---|---|
| Permission | `Setup` (menu) | `Setup` (menu; "Late Charges window" logged on closing) |
| Aging | on opening unless done today; after a run or an undo | the same |
| Who | `Patients.GetAgingList` with the window's filters | statements sent in the chosen days, not paid, `StatementData.GetListStatementDataForLateCharges` |
| Amount | finance: `Math.Round(APR/100/12 × overdue, 2)`; nothing when 0 or below "only if over"; at least "at least". Without compounding the earlier finance charges are taken off the overdue balance. Billing: the fixed amount | percent × what the statement's items still owe, between minimum and maximum; percent 0: the minimum |
| Log | `FinanceChargeAudit` (window opened; each run with its settings and result) | one line per adjustment |
| Preferences | the run's settings and last run date, only when it was not stopped | the date; Save Defaults writes nine |
| Stop | "<N> Finance charges added out of <M>"; what was made stays | "Some Late Charges may have been made before you cancelled. ..." |

### 3.17 Database maintenance (`DI/DatabaseMaintenances*.cs`)

`InsPayPlanWithNonZeroGuarantor`, `InsPayPlanWithPatientPayments`, `InsSubNumMismatchPlanNum` (payplan), `PaymentDetachMissingDeposit`, `PaymentMissingPaySplit`,
`PayPlanChargeWithInvalidPayPlanNum` (charges, cards), `PayPlanLinkWithInvalidPayPlanNum` ([its rule](../port-notes/BUGS-REPORTS-2.md#a-payment-plan-that-is-gone)), `PaySplitAttachedToDeletedProc`, `PaySplitAttachedToItself`, `PaySplitTransfersWithNoUnearnedType`,
`PaySplitUnearnedAttachedToCompletedProcedures`, `PaySplitWithInvalidPayNum` (makes a payment), `PaySplitWithInvalidPayPlanChargeNum`, `PaySplitWithInvalidPayPlanNum`,
`DetachInvalidPaymentPlanPayments`, `DatabaseMaintenances.ConversionPayments.cs:136`, `DatabaseMaintenances.IncomeTransfers.cs:119`. Seventeen checks; each moves as a maintenance
operation of the API with the check's name, as the other areas' do. `DetachInvalidPaymentPlanPayments` writes one `PayPlanEdit` line for each payment it detaches.

### 3.18 Deleting the patient, the procedure, the claim

Not this area's: Delete Patient refuses adjustments, splits, plans, repeating charges and cards (api-patients.md 4.3); Delete Procedure refuses splits, adjustments and plan rows
(api-procedures.md 3.3). Both read these tables only. Merging patients moves their rows (`mergePatients`, served).

### 3.19 The allocation rules, with numbers

**One rule for all:** amounts are compared with a tolerance of 0.0000001 (`CompareDecimal`, `CompareDouble`), not of a cent. The service has the same rule and .NET's number
formats (`paysplit/num.rs`).

**Rigorous Accounting** (`RigorousAccounting`): 0 Enforce Fully, 1 Auto-Split Only, 2 Don't Enforce. **Rigorous Adjustments** (`RigorousAdjustments`): 0 Enforce Fully, 1 Link
Only, 2 Don't Enforce.

| | Enforce Fully | Auto-Split Only / Link Only | Don't Enforce |
|---|---|---|---|
| Payment without splits | auto split | auto split | patient first, then family (`Allocate`) |
| A split without procedure, adjustment, plan or unearned type | refused | allowed | allowed |
| Income transfer by FIFO | not offered | offered | offered |
| Adjustment without a procedure | "You must attach a procedure to the adjustment." | the procedure's provider and clinic are proposed | nothing |

1. **What is owed** (`PE` 290 `ConstructListCharges`). Completed procedures at the patient's portion (`GetPatPortion` 644: fee × quantity less write-offs, insurance paid and
   estimated; estimates left out with `BalancesDontSubtractIns`), treatment planned ones only with `PrePayAllowedForTpProcs` and not for a transfer, adjustments without a
   procedure, plan charges as two entries, interest and principal. A fee of 200.00 with 120.00 insurance estimate and 30.00 write-off estimate owes 50.00.
2. **The order** (`AccountEntrySort` 2286): date; on one date procedures, adjustments, then plan charges with interest first.
3. **Explicit links** (1105): an adjustment to its procedure when patient, provider and clinic are the same; then each split to what it names, in the groups patient, provider,
   clinic: procedure, plan charge, plan, adjustment; adjustments that cancel each other when `AdjustmentsOffsetEachOther`; unearned against unearned.
4. **Implicit links** (1448, not for transfers): what is left is spread first in, first out through eight layers: provider + patient + clinic; provider + patient; provider +
   clinic; patient + clinic; provider; patient; clinic; anything. Within a layer: payments by total, plan splits, splits that cancel each other, splits to charges, negative
   adjustments.
   *Example:* procedure 1 of January 5, provider 1, 100.00; procedure 2 of February 1, provider 2, 120.00; an old split of 60.00 with provider 2 and no procedure. The older
   charge is procedure 1, but the first layer keeps the money with provider 2: procedure 2 owes 60.00, procedure 1 still 100.00.
5. **Auto split** (2050, `CreatePaySplitHelper` 1983): the charges chosen in the account first, then the order of 2; per charge the smaller of what is left and what is owed; the
   rest one split to `PrepaymentUnearnedType` with no provider. Nothing for a negative amount.
   *Example:* a payment of 250.00 against 100.00 (January 5), 120.00 and an adjustment of 15.00 (both February 1): 100.00, 120.00, 15.00, and 15.00 unearned.
6. **Treatment planned prepayment:** a split on a planned procedure always gets `TpUnearnedType` (hidden), with the procedure's provider. When the procedure is completed the
   API's completion moves it (3.3, `CreateTransferForTpProcs`): a payment of 0 with −80.00 (`TpUnearnedType`, no procedure) and +80.00 on the procedure. A primary PPO plan never
   has a prepayment taken for a missed visit, also when prepayments are non-refundable (owner, 2026-12-22: stays as it is): that is breaking an appointment, M-D's.
7. **Allocate unearned** (1810; `CreateUnearnedTransfer` 3179): unearned with the charge's own provider first, then any. *Example:* 100.00 unearned without a provider, a charge
   of 80.00: a payment of 0 with −80.00 unearned (provider none, or the original's with `AllowPrepayProvider`) and +80.00 on the charge; 20.00 stays.
8. **Income transfer, rigorous** (2397): explicit links only. Refused for the whole family when a static plan's credits are not its debits, a dynamic plan has no, negative,
   missing or overcharged production, or plan charges are set not to count ("Transfers cannot be made for this family at this time." and the plans). Then plans' wrong splits,
   unearned and unallocated by the layers of 4, plan charges twice, other charges, plan charges; what is over goes to unearned. With
   `IncomeTransfersTreatNegativeProductionAsIncome` off: "Negative production needs to be manually allocated before making an income transfer:". With `AllowPrepayProvider` off
   and money left with a provider: "One or more transfers were not created due to 'Allow prepayments to providers' being turned off.\r\nPlease create them manually."
9. **Income transfer, FIFO** (3458): the family's whole credit against its charges by date, whoever's they are. *Example:* unearned 100.00, charges 70.00 (January) and 50.00
   (February): −100.00, +70.00, +30.00; 20.00 owed in February.
10. **A manual transfer's limit** (`IncomeTransfersLimitToPatPayments`, `DI/IncomeTransferLimits.cs`): a source may give no more than the other payments put on it, half a cent
    tolerance, unless the stored transfer already took it. *Example:* a procedure with 60.00 of patient splits; a transfer taking 75.00: "Manual income transfers are limited to
    the amount of patient payments.\r\nThese sources do not hold enough patient payments for this transfer:\r\n  Procedure ... : takes $75.00, available $60.00".
11. **Percent adjustments** (`DI/Adjustments.cs:833-940`): of the procedure's fee total, two decimals, half a cent away from zero: 10% of 125.25 is 12.53. "Percent of remaining
    balance" in Add Multiple (`F/FormAdjMulti.cs:331`) rounds to the even cent: 12.52. Finance and late charges round to even too. The API must keep each as it is.
12. **Payment plans** (`PPE` 125, 186, 586, 1912): period rate APR/52, /26, /12, /4; interest = principal left × rate, two decimals; payment = P·r / (1 − (1 + r)^−n), **up** to
    the cent; the last charge takes the principal left; at most 2,000 charges. *Example:* 1,000.00 at 12%, 12 monthly payments: 88.85 a month (exactly 88.8488); first charge
    10.00 interest and 78.85 principal, second 9.21 and 79.64, last 0.88 and 87.96, together 88.84. A fifth weekday of a month is treated as the fourth (186).
13. **Several unearned types, the "plan prepay" type and closed plans:** `B/Db Multi Table/PaySplitPayPlanAttach.cs`; a plan prepayment never names a charge, a procedure or an
    adjustment.
14. **After a claim payment** (3410): with `IncomeTransfersMadeUponClaimReceived` on, a transfer for the claim's procedures; the claims area's receive does it.

**Who computes after the move.** The window computes what it proposes (5, 7, 10's warning) with the program's engine, because staff change it on screen; the API checks what
comes back and stores it. What no person edits (8, 9, 6, web payments, closing a plan) the API computes with its own port. The two engines are kept equal by the same test data
(11).

## 4. Saves

**All tables are MyISAM: nothing rolls back.** Each operation checks everything first, then writes in the order given, and keeps its steps under the request's `Idempotency-Key`,
so the same request sent again writes only what is missing. "Stop" says what a stop part-way leaves until then. Every operation that changes a balance ends with the aging of the
families concerned (the code of `updateAccountAging`) and the `BillingList` signal, and takes `UnitLock` on the family, and on the plan or the card it touches.

### 4.1 Edit Payment, OK (`F/FormPayment.cs:2837` `SavePaymentToDb`) → `savePayment`

**The window's load:** `PE` 15 `GetLoadData`: the payment, its splits, the family or super family, the outstanding charges by 3.19 with this payment's own splits left out,
plans, cards, the accounts for deposits. A new payment proposes the auto split; "Prepay" (666) replaces all splits by one unearned split ("This will replace all Payment Splits
with one split for the total amount.  Continue?"). The family balances shown afterwards come from the stored aging. Reads stay the program's until reads move.

**Checks, in this order** (the questions are the window's; the API checks again what it can and answers 422 with the same words, or 409 `question` with the question's name when
the answer is missing):

| Check | Words |
|---|---|
| Fields | "Please fix data entry errors first." |
| Future date | "Payment date cannot be in the future." |
| Type None with an amount | "Amount must be zero for a transfer." |
| Neither amount nor splits | "Please enter an amount or create payment splits." |
| No type | "A payment type must be selected." |
| Enforce Fully, a split without a target | "A procedure, adjustment, unearned type, or payment plan must be selected for each of the payment splits. In order to save this payment, verify that all attached payment splits meet this criteria." |
| Unearned below 0 | question "You are attempting to create a negative unearned amount. Continue?" |
| Transfer over its limit (3.19, 10) | the message there |
| Transfer from a procedure that still owes | question "You are attempting to transfer value away from a procedure with a remaining amount. Continue?" |
| Permission | new: `PaymentCreate` at the date; existing: `PaymentEdit` at the stored and the new date; without it, new splits only with `SplitCreatePastLockDate` |
| Amount, date or account changed with an accounting entry (`Payments.ValidateLinkedEntries` 774) | "Not allowed to change a transaction that is attached to a locked accounting reconcile."; "Not allowed to change amount that is more than 48 hours old.  This payment is already attached to an accounting transaction.  You will need to detach it from within the accounting section of the program."; "Not allowed to change amount.  This payment is attached to an accounting transaction that has been reconciled.  You will need to detach it from within the accounting section of the program."; "Not able to automatically make changes in the accounting section to match the change made here.  You will need to detach it from within the accounting section."; "Could not locate linked transaction.  You will need to detach it manually from within the accounting section of the program."; "Not able to automatically change the amount in the accounting section to match the change made here.  You will need to detach it from within the accounting section." |
| Splits' sum | "Split totals must equal payment amount." |
| Dynamic plan overpaid | question, Yes, No or Cancel: "One or more Current Payment Splits are overpaying interest or principal for payment plan charges.\r\n\r\nDo you want to re-apply the overpayment to principal? ..." |
| Nothing left | "Please create payment splits." (zero splits of a new payment are dropped first) |

Without splits, by Rigorous Accounting: auto split; or "Apply part of payment to other family members?"; or one split, asking for the plan. An income transfer without splits
deletes the payment (2998, bug 20). A declined card is not saved (4.2). Per split (`F/FormPaySplitEdit.cs:676`): "Treatment planned unearned cannot be applied to
payment plans."; "A payment plan prepayment cannot also be attached to a procedure or an adjustment."; "Hidden split is no longer attached to a procedure. Change unearned type
to default?"; "Cannot have an unallocated split that also has an attached procedure."; "Cannot have a paysplit with both a procedure and an adjustment."; "Remaining amount is
negative.  Continue?"; "You must attach a procedure, adjustment, or payment plan to this payment."; "Please select an unearned type or a provider."; "Having a provider of
\"None\" will mark this paysplit as a prepayment.  Continue?".

**Writes today:** (0) the pre-made payment row, before the window opens; (1) the plan's rebalance: a transfer payment, splits and changed charges, **before** the payment (bug
21); (2) `recurringcharge`; (3) `payment`; (4) every split's `DatePay` = the payment's date, `paysplit` sync; (5) log lines of deleted splits; (6) `transaction` and two
`journalentry` rows; (7) the payment's log line; (8) aging of other families paid; (9) signal; then the module ages the family. Payment from collections: (10) `tsitranslog`.

**`savePayment`:** `PayNum` or none; the payment's fields **without** those a card transaction owns (`PaymentSource`, `ExternalId`, `IsCcCompleted`, `MerchantFee`, `Receipt`,
`ProcessStatus`: 4.2 writes them); `IsProcessed`, the window's Mark as Processed box, read only while the stored `ProcessStatus` isn't `OfficeProcessed`: `OnlineProcessed` or `OnlinePending`; `Splits` whole, at least one, each with `SplitNum` or none (missing key refused, never "delete all"); `Answers`; `DepositAccountNum`;
`IsRecurringCharge` with `CreditCardNum`; `IsFromCollections`; `PlanOverpayment`: `Principal` or `Prepayment`. `If-Match` for an existing one.
**Order:** new: payment row, splits in one `INSERT`, `recurringcharge`, plan's rebalance, accounting, `tsitranslog`, log lines (payment, and each split created, edited,
deleted). Existing: splits, then the payment row, then the rest. *Stop:* a new payment without all its splits is found by `PaymentMissingPaySplit` and completed by the same
request again. **There is no pre-made row any more:** a window closed or crashed leaves nothing, and `startPayment` isn't needed (CareCredit: 4.2).

**The answer** has the payment, the splits, and the family's balances after aging, so the window and the module show them without another run.

### 4.2 Card payments made at the desk → the attempt operations

The owner decided (2026-12-12): the program charges the card, on the computer the terminal is on; card numbers never reach the API; a charge in doubt is never retried and waits
for a person.

**What happens today,** for each processor (P = the pre-made payment row of amount 0 or the typed amount; W = the window's memory):

| Processor (`F/FormPayment.cs`) | Before the charge | The answer | Written at the answer | A lost answer |
|---|---|---|---|---|
| **X-Charge** 3991 | P | a result file of the X-Charge program | nothing: note, receipt, amount in W; a saved card is a `creditcard` row | no file, or none with a result: "not known" (bugs 4, 31): log with amount and computer. No lookup |
| **Global Payments V1, terminal** 2541 | P | the terminal's service on this computer | W; `creditcard` | "not known": log with amount and terminal; "A payment was initiated but no response was received. The payment may or may not have processed. Verify payment with your Credit Card merchant." No number, no lookup |
| **Global Payments V1, web page** 2605 | P, `xwebresponse` pending with `PaymentNum` | asked by `OrderId`, several times | `xwebresponse`, `creditcard`; the payment in W | stays pending; the service's reconcile job asks later and alerts: "... was approved after the payment window closed and was not entered automatically. If no payment shows it, attach it or void it." **The best of today's** |
| **Global Payments V2** (`F/FormPayment.GlobalPaymentsV2.cs`) | P | terminal polled, or the saved card | log `CreditCardTerminal` with outcome and transaction; the payment in W | outcome unknown, logged with the terminal's command; "Check the terminal and the Global Payments merchant portal before trying again, so the card isn't charged twice."; the window stays open. Can be looked up by reference |
| **PayConnect** 3621, `F/FormPayConnect2.cs` | P | terminal, hosted page, or token | `creditcard`; then the payment row, with note and amount (bug 1); splits in W | looked up by invoice number (terminal, token) or order (page); not found: "not known": log with the invoice number, a message; the amount stays (bug 2) |
| **PaySimple**, card and ACH 3846 | P | its service | the payment row at once (3970): note, source, ACH payment ID; splits in W; `creditcard`, `patientlink` | looked up by `OrderId`; not found: "not known": a message and a log line with the order number (bug 3) |
| **X-Web** (portal cards) 3405, `F/FormXWebTransactions.cs` | - | direct | `xwebresponse` + payment + splits in the same call; a void or return the same | an exception and a message; no row. No lookup |
| **CareCredit** 426 | the whole payment saved **as if paid**, then the page opened with its `PayNum` | the API's pull-back | Completed: note, source, fee on the payment; else "CareCredit transaction could not be completed or was sent to the patient. This payment will not be associated to the CareCredit Transactions." and the payment **stays** | pull-back fails: the window stays open; closing a new payment keeps it (bug 5); the API's job looks at the row again |
| **An insurer's card in the insurance payment window** (`F/FormClaimPayEdit.cs:260-420`, all four) | nothing; a payment object that is never saved | as above | the note's text put in the claim payment's note, saved with it | as above; Cancel leaves nothing |

**What a stop leaves** (the program or the computer ends, or the network does):

| When | Today | With the attempt |
|---|---|---|
| Before the charge is sent | a payment of 0 without splits | attempt `Prepared`: never sent; the API ends it by itself |
| Sent, no answer yet | **card charged; a payment of 0, and nothing that says so** (Global Payments V1's page: a pending row). Only an answer that is lost while the program runs is logged | `Sent`: looked up where the processor can, else `InDoubt` with an alert naming patient, amount, processor and time |
| Answered, before Save | the payment with its amount, type, note and splits, written by the program as soon as it reads the answer; only a stop in the moment between the two leaves the line above | the payment and its splits are written with the answer |
| Declined | a line in the Audit Trail (`CreditCardTerminal`: processor, transaction, amount, reference); no payment once the window is closed | the attempt `Declined`, in the list; no payment |
| Window closed with Cancel | asks "This will void the transaction that has just been completed. Are you sure you want to continue?"; saves the payment, voids, writes a negative one. The void's day is today. The void not made: the payment stays, a message | the payment exists already; the void is an attempt of its own, dated today |
| Voided at the processor, before the negative payment | **money given back, the account still shows it paid** | the void's attempt writes the negative payment with its answer |

**The operations** (feature `CardTransactions`; the model is `legacy-claims-sending.md` section 6 for claims and the service's `api_recurring_charge_attempt`):

| Operation | What it does |
|---|---|
| **`startCardTransaction`** | *Request:* `Kind` (`Sale`, `Authorize`, `Force`, `DebitSale`, `Refund`, `Void`, `SaveCard`), `ProcessorName`, `ClinicNum`, `Amount`, `TerminalID` (stored on it), `CreditCardNum`, `ComputerName`; `Payment`: the payment as it would be saved, **with its splits** (as `savePayment`), or `PayNum` of a stored one, or `ClaimPaymentCarrier` for an insurer's card; for `Void` and `Refund` the `OriginalTransactionNum` or `PayNum`. *Checks:* everything `savePayment` checks, now, before money moves; `PaymentCreate` today; no attempt of the same patient, processor and amount `Sent` or `InDoubt` (409 `card_transaction_open`, with the one there is); the same amount charged today already: question `same_amount_today` (below). *Answer:* `CardTransactionNum`, and `Reference`, the number the program gives the processor (`OrderId`, `InvoiceNumber`, reference: at most 20 characters). State `Prepared` |
| **`sendCardTransaction`** | just before the request goes out: `Prepared` → `Sent`, once (409 otherwise). The program sends nothing without this answer |
| **`recordCardTransactionResult`** | *Request:* `Result` `Approved`, `Declined`, `NotSent`, `Unknown`; approved amount, surcharge, transaction ID, authorisation code, masked number, brand, receipt, note, card token to keep. *Approved:* the `payment` row (note, `PaymentSource`, `ExternalId`, `Receipt`, `IsCcCompleted`, `MerchantFee`, ACH status) and its splits, the `creditcard` row, `xwebresponse` for the two X-Web kinds, the log line, aging. *Less approved than asked:* the splits are cut from the last one, and the answer says so. *Void, refund:* the negative payment and splits, on no deposit; the original's date doesn't matter, also when it is locked, and the original doesn't change. A void is dated today (the practice's day), a refund the day of its payment draft (today unless staff changed it; X-Web's always today); a void also the opposite accounting transaction (below). *Declined:* the attempt only; no payment (question 3). *Unknown:* `InDoubt`, an alert. The same answer sent again gives the payment that was made |
| **`listCardTransactions`**, **`getCardTransaction`** | by state, patient, payment. Never a token |
| **`settleCardTransaction`** | a person, after looking at the processor's portal: `Charged` with the transaction ID and amount (writes as `Approved`), or `NotCharged`. `PaymentCreate`. A result that arrives later wins over `NotCharged` and raises an alert: see "A late approval" |

Rules: (1) the program keeps the number, the reference and the step in a small journal on the computer, IDs only, and finishes an open attempt at the next start: a result it had
and could not deliver is delivered then. (2) An attempt `Sent` for longer than the processor's limit (2 minutes for a terminal, the page's life for a page) becomes `InDoubt` by
the API's own clock. (3) Lookup by reference: the program's, for PayConnect, PaySimple, Global Payments V1's page and V2; X-Charge, X-Web and Global Payments V1's terminal have
none, a person decides. The API may do it itself for the processors whose credentials it holds (it does for recurring charges). (4) A void takes its transaction ID from
`payment.ExternalId` or the attempt, never from the note's text (bug 6); the old reading of the note stays for payments made before. (5) An answer kept by the API has every
token and any number longer than four digits removed. (6) The reconcile job of Global Payments V1 writes the payment itself once its request came from an attempt, instead of
only alerting.
(7) Rule (5) is about the attempt's own record. `xwebresponse` keeps `Alias` as today, because the return in X-Web Transactions finds the card by it (`F/FormXWebTransactions.cs:310`), except in the
answer to a card's deletion, where it is empty and the note is "Deleted CreditCard: <CreditCardNum>" (owner, 2026-12-23: "Yes, remove"); the older ones are fork step 2026122310's.
**One payment for each approved charge** (bug 46). A payment has one approved charge or refund at most. A further sale or refund started from a payment that has one makes a payment of its own: same patient and clinic, the
draft's splits, the processor's payment type, dated today, its own accounting transaction when the type is linked; the first one doesn't change. An authorization isn't a charge: the sale or capture that
follows completes the same payment. CareCredit's page is refused for such a payment: "This payment already has an approved card transaction. Enter the CareCredit purchase as a new payment."
**An approval whose payment can't be stored** ([port note SILENT-READS](../port-notes/SILENT-READS.md)). With the ledger saved by the program: the approval is written into the Audit Trail on its own, before the
payment, and offered again for 30 days until a payment has the company's number (`CardApproval`, `CardApprovalL`). With the API the attempt is that record, and the program adds none: the result is kept on the computer until the API
has it (`CardResultsKept`), each try with the same `Idempotency-Key`, and the API knows it by its transaction and `Reference`, so a second try or the next start of the program stores the same payment once. Refunds and voids
are attempts too. A payment that the API can't write after it took the approval must not lose it: the attempt stays `Approved` without a payment, the alert names it, and the same result sent again writes what is missing.
Staff read the same words either way (`CardRunL.GetNotRecordedText`): "The card was charged. The payment is not recorded yet. Do not run the card again.", and those of a void and a refund.
**The same amount twice in a day** (owner, 2026-12-24: "Yes, always ask"; [owner-questions.md](../decisions/owner-questions.md#card-charges-and-eobs-2026-12-24)). Before a sale by any card company, when the patient has a
completed card payment of exactly that amount dated today, from any of them: "This patient already has a card payment of this amount today. Charge again?" (409 `question`, `same_amount_today`). One question,
never a refusal; not for a refund, a void, an authorization, an insurer's card or a recurring charge, which has a rule of its own. The payment the sale is started from doesn't count.
**Asked before a card is run** (`CardApprovalL.AskOpenRouted`): with the ledger's calls on, Edit Payment asks `listOpenCardApprovals` for the patient before a card is charged, refunded or voided, and shows what it finds in the words
of the program's own list: save it now, or it is taken care of. The service answers with the approvals of the last 30 days (from midnight in the practice's time) that no payment has, of every clinic. Whoever gets one in the list may settle it. Yes has the payment written (`Write`), and with "taken care of"
the approval is settled with `NoPayment`. When `PossiblePayNum` names a payment that may be it, also one typed by hand with the company's number and another amount, the question names that payment, and both amounts when they
differ; Yes opens the settle window, where a person links it (`Link`) or has one written after all. After 409 `card_transaction_state` somebody has answered otherwise: that is said, and the list is read and asked about again. Without an answer of the API no card is run, as without the database today. Edit Payment's voids and the voids and refunds of the payment portal's payments ask too.
Not offered: an authorization, a card that was only saved, an insurer's card, the charge of a payment that was deleted later, and a sale that has been voided since.

**A late approval** (after `NotCharged`, or after the window gave up) always makes the attempt `Approved` and raises an alert. A payment of that patient and amount, dated from the attempt's day on, that belongs to
no other card transaction: none is written, the alert names it, and a person links the charge to it or has it written. A payment that belongs to **another** attempt is no reason to write none: the card was
charged twice, and both are written. No such payment: it is written. The alert stays until a person closes it.
**What the program does since ANS-LEDGER** ([port note](../port-notes/ANS-LEDGER.md)), and the API must do the same: an approved sale, force, refund or V2 transaction is stored at once with the
amount approved, the window's date, the type selected (else the processor's setup's), the note, source, receipt, completed mark and the window's splits, or one split for the whole payment when there
are none; a stored payment on a deposit or with an accounting entry keeps its amount until Save. An authorization moves no money and is stored with Save only, as before. After a decline Save
stores nothing: a new payment's row goes, a stored one stays as it was, and another payment type chosen afterwards is saved with its amount when staff say so. When the window closes, or after a
decline, a payment with an approved charge, or with one whose result is not known, is never deleted. A person may delete it later (4.3).
**Never charged first and refused afterwards** (2026-12-23). (a) `startCardTransaction` checks everything that can refuse the payment for its date or its account before it answers, with
`savePayment`'s words: the lock date and the date limit of `PaymentCreate` (of `PaymentEdit` for a stored payment), a future date, and, when the payment's type has an account linked, the accounting
lock ("Locked by Administrator.") and the rules of an existing transaction (reconciled, more than 48 hours old). (b) `recordCardTransactionResult` with `Approved` is refused for none of them: if the
day was locked meanwhile, the payment is written with its day and without the accounting transaction, the answer says so (`AccountingTransactionSkipped`), and an alert tells staff to enter it by
hand. So is a `savePayment` that follows and leaves the day as it was recorded; with another day it is checked as any other. A refund is a charge here: (a) and (b) hold for it, at the refund's own day. (c) A void, and only a void, isn't checked at all: it has today's day, and it is written
also when today is locked, then without an accounting transaction, as in (d). The program does the same for its seven card buttons (`IsTransactionAllowed`, `IsCardSettled`); in the insurance
payment's window an insurer's card is run only when that window's date could be saved (`InsPayCreate`, `InsPayEdit`).
(d) **The void's accounting transaction** (owner, 2026-12-23: "Yes, make it"). In the same request as the void payment, after it (these tables are MyISAM: there is no database transaction, only fixed steps that the same
request finishes, the payment first, then its splits, then accounting), also when the accounting links were switched off since, whoever sends the void (a person, Cancel, X-Web's own): when the
voided payment has a `transaction` (`PayNum`), one is written for the void payment with its two `journalentry` rows the other way round: same `AccountNum`, debit and credit exchanged, the amount voided
(of a part, the part), `DateDisplayed` the day of the void, `CheckNumber` "DEP", `Memo` "Void - " and the memo of the entry it reverses, `Splits` the other account's description, `ReconcileNum` 0. None when the payment has
none. The void is written without it, with `AccountingTransactionSkipped`, a reason and an alert, when that day is locked, when the payment's transaction doesn't have exactly two entries, one debit and
one credit of the payment's amount, when more was voided than that, or when an account is inactive or gone. The payment's transaction is never changed, so its lock, its reconcile and the 48 hours
don't matter. A refund, a return and a deposit get nothing by this rule. `deletePayment` of the void deletes its transaction by the rules of any payment's.
**What the program can show of a declined try:** all of them in the Audit Trail (Global Payments V2 by its own window's line); X-Web and Global Payments V1's web page also in X-Web Transactions, type
"Declined"; X-Charge in its own report. A list of every try, by patient and day, is `listCardTransactions`.
**CareCredit:** stays for the API. Until `openCareCreditPage` takes a draft, the program must store the whole payment before the page opens, and it can't take it away when the purchase was sent to
the patient: whether the API makes a payment for one finished later is not part of today's operations. The rule for the API: no payment row before `Completed`; the job writes it when it reads that
answer, with the draft's splits, dated the day CareCredit completed it. `openCareCreditPage` gets the same `Payment` draft instead of a stored `PayNum` (an added, optional field; today's `payNum` stays accepted), and the API writes
the payment when the purchase is `Completed`, in the window or by its job. A page the patient never finishes leaves no payment.
**The existing `/payments/Intents` part** of the specification (patient-facing payments) isn't this: it charges at the API. Its sentence that ledger writes stay in the client is
out of date with this track.

### 4.3 Payment, Delete (`F/FormPayment.cs:4459`) → `deletePayment`

`PaymentEdit` at the payment's date. "This payment is attached to a deposit.  Not allowed to delete."; "This will delete the entire payment and all splits."; "Not allowed to
delete.  This payment is already attached to an accounting transaction.  You will need to detach it from within the accounting section of the program."; "... This payment is
attached to an accounting transaction that has been reconciled. ...". Added, 409 `card_transaction`: an approved card payment that was not voided (today deleted silently; the
window's question goes on: void it, or delete with `ConfirmedCardKept`). The attempt stays in the list as approved, with "payment deleted", so the charge is never without a record. The deposit is read first,
before anything is deleted (bug 48). Order: splits, `recurringcharge.PayNum` 0, unlocked accounting entry, payment, **one** log line, for the payment. *Stop:* a payment without splits; the request again removes it.

### 4.4 Refund from the account (`MM/ControlAccount.cs:1121`) → `refundPayment`

"Payment is invalid."; "Cannot refund payments that have negative splits."; "Cannot refund payments attached to payment plans."; for work not performed "Refund adjustment type
has not been set. Please go to Setup | Preferences | Account - General | Adjustments to fix this.". Today: adjustments saved in FormAdjMulti, then the refund payment and splits, then Edit Payment; Cancel deletes the
payment and the adjustments, without a log line (a card refund voided on Cancel keeps both payments: bug 34). In the move the windows show drafts, and one `refundPayment` `{PayNum, Payment, Splits, Adjustments}` writes both at Save:
adjustments, payment, splits. The specification's version (amount and type only) lacks the adjustments and staff's own splits.

### 4.5 Income Transfer Manager (`F/FormIncomeTransferManage.cs`) → `createIncomeTransfer`

Load: transfers of payments by total (served: `transferClaimsPayAsTotal`), when `PaymentCreate` today. Checks: `PaymentCreate` at the as-of date; the maintenance check
`ProcedurelogDeletedWithAttachedIncome`; the refusals of 3.19, 8. Writes: a payment of 0, type 0, clinic by `PaymentClinicSetting`, splits, log "... from Income Transfer Manager
using Rigorous logic." or "FIFO". `{PatNum, DateAsOf, Logic: Rigorous | Fifo, PreviewOnly}`; the answer has the splits, warnings and errors, with records as references; the
window lists the preview, then sends it again with the preview's ETag (412: the account changed). *Stop:* `savePayment`'s. `reallocatePayment` of the specification is something
else (one payment's splits replaced) and isn't used by the program.

### 4.6 Allocate Unearned, Provider Transfer → `savePayment`

The same window with `IsIncomeTransfer`: ControlAccount 1190, ClaimL 412, and FormClaimEdit 2593 after an insurance payment (`ProviderIncomeTransferShows`). No row before.

### 4.7 One split, the splits of a procedure or an adjustment

FormPaySplitEdit opens only from Edit Payment (`F/FormPayment.cs:409, 813`): no save of its own. `updatePaySplit` of the specification has no caller in the program.

### 4.8 X-Web Transactions, Void and Return (`F/FormXWebTransactions.cs:245-345`) → 4.2

`PaymentCreate` today. "Void this payment?"; "This credit card is no longer stored in the database. Return cannot be processed."; "There is more than one card in the database
with this token. Return cannot be processed due to the risk of charging the incorrect card.". Attempt of kind `Void` or `Refund` on the `xwebresponse` row.

### 4.9 Emailed and printed receipts

`payment.Receipt` is read; a statement of type receipt is the statements area's. Nothing to move.

### 4.10 Edit Adjustment (`F/FormAdjust.cs:317`, Delete 480) → `createAdjustment`, `updateAdjustment`, `deleteAdjustment`

| Check, in order | Words |
|---|---|
| Fields | "Please fix data entry error first." |
| Percent | "Percent of Fee needs an attached procedure."; "Percent must be from 0 to 1000, with at most 2 decimal places." |
| Lock | global lock for `AdjustmentEdit`, new ones too |
| New | `AdjustmentCreate` at the date; an amount of 0 with `AdjustmentEditZero` doesn't need it, whatever the date (the lock above still holds). Without `AdjustmentCreate` for today: "Amount has to be 0.00 due to security permission." |
| Future | "Adjustment date can not be in the future." |
| Amount, type | "Please enter an amount."; "Please select a type first."; the type allowed to the user (`AdjustmentTypeDeny`, `GroupPermissions.HasPermissionForAdjType`) |
| Procedure | "You must attach a procedure to the adjustment." (Rigorous Adjustments 0) |
| Dynamic plan | "This adjustment is attached to a payment plan and it cannot be negative." |
| More than the patient owes (`AdjustmentBlockNegativeExceedingPatPortion`) | question "Remaining amount is negative.  Continue?" or refusal "Cannot create a negative adjustment exceeding the remaining amount on the procedure." |
| Existing | `AdjustmentEdit` at the stored and the new date, for the type too. `AdjustmentEditZero` alone never saves one. A type that is hidden now has to be changed first ("Please select a type first."; not a discount plan's) |
| Provider changed with splits | `PaymentEdit` at the payment date of **every** split, always. Only with Rigorous Accounting "Enforce Fully", when a split has another provider: question "The provider for the associated payment splits will be changed to match the provider on the adjustment."; then all the splits get it. Otherwise the splits stay |
| Attaching a procedure | `ProcCompleteAddAdj`; "Adjustments cannot be attached to a procedure that is linked to an ortho case."; not while a split or a plan holds the adjustment |
| Delete | `AdjustmentEdit`, or for an adjustment of 0 entered today `AdjustmentEditZero`, and the type not denied; "Cannot delete adjustment while a payment split is attached."; "Cannot delete adjustment that is attached to a payment plan.". Always refused, never a question |

Order: adjustment, `paysplit.ProvNum`, `tsitranslog` (new), log `AdjustmentCreate` or `AdjustmentEdit` "<ref>, <C> (N% of fee)", delete "Delete for <ref>, <C>". **The amount is
sent and stored with its sign, and no sign is refused:** the window puts the type's sign on what was typed, and the box takes negative amounts, so a type that adds can hold a negative one and a type that
takes away a positive one. The rules that depend on the sign read the amount, not the type. `tsitranslog`: new adjustments only, not a change or a delete. *Stop:* splits with the old provider; the same request sets them. The checks on splits read the database at the save, not at
the load (bug 18).

### 4.11 Add Multiple Adjustments (`F/FormAdjMulti.cs:543`) → `createAdjustments`

Per procedure: "Not allowed to add adjustments to completed procedures exceeding date limitation."; "You must select a procedure to add the adjustment to."; "Please pick an
adjustment type.", "Please pick a provider.", "Please pick a clinic.", "Please enter a valid date.", "Adjustments cannot be made for future dates", "Please enter a valid
amount."; ortho case refusal; negative remaining: a question or "N procedure(s) cannot have their adjustments updated due to negative remaining values. Please fix to save". N
rows, their `tsitranslog`, **one** log line "Adjustment(s) created from Add Multiple Adjustments window: <C>,<C>". List of 1 to 500, checked whole, refused whole; one multi-row
`INSERT`. The global lock at each adjustment's date, for amounts of 0 too; past the user's own date limit a list of nothing but zeros goes through. Guarantor in collections: the question for excluded types
and the one for the others, each when the list has such a type.

### 4.12 Adjustment made with a broken appointment

`breakAppointment` answers what the window must ask (M-D); the adjustment is `createAdjustment`.

### 4.13 Add Sales Tax (`MM/ControlAccount.cs:1973`) → `createSalesTaxAdjustments`

"Please select at least one procedure."; "One or more of the selected procedures cannot be adjusted because it is attached to an ortho case. Please deselect these items and try
again.". `{ProcNums}`; once per procedure: one that has an adjustment of `SalesTaxAdjustmentType` gets none, and the answer names it. A code that isn't marked taxable is taxed here
too; the practice's own sales tax procedure is left out. It asks for no permission now: `AccountModule`, so that nobody who can do it today is refused.

### 4.14 Billing/Finance Charges and Late Charges → `runFinanceCharges`, `undoFinanceCharges`, `runLateCharges`, `undoLateCharges`

Bulk runs that staff start: jobs of the billing lane, never beside a statement run or a recurring run (the lane's rule), with progress and Stop as the Billing window has.
Requests: the window's settings; `PreviewOnly` for the count. Each family: adjustment, `tsitranslog`, statement products, log; a run stopped keeps what it made, **in the run's own record**: its
kind, charge date and families done, which Undo and "go on" use; [Charges Not Finished](charges-not-finished.md) shows it to staff. The last run date (a preference) is stored only for a complete run, as today; in the program it asks "should not be run more than once per
month", and refuses nothing. While a stopped run stands, another of the same kind and charge date is refused (409) until it is undone or gone on with, for the families left out: today such a run charges the
first families twice, and Undo can't reach the stopped one. The rules of 3.16, 3.19, 11. *Stop:* the run goes on at the next family; the run's record names
the families done.
**The global lock** (bug 68): asked for the run's charge date (`AdjustmentCreate`) and for the date undone (`AdjustmentEdit`), before anything is written: "Locked by Administrator. ...".
**A late charge** notes the statement's items first and then makes the adjustment: today a run that stops between the two leaves a late charge that Undo, which goes by the statements, never finds.
**Undo of finance or billing charges** takes every adjustment of the type and date, also one entered by hand, but none with a split on it or on a payment plan; those are named, as today.

### 4.15 Static and insurance payment plan (`F/FormPayPlan.cs:1171`, `SaveData` 1215) → `saveStaticPayPlan`

`PayPlanEdit`; new: also the question for a guarantor in collections (ControlAccount 4863: "Creating a payment plan for this guarantor would cause the account to be suspended
..."), after which the program asks the API to suspend the account (`updateTransworldAccountStatus`, served). Checks: "An amortization schedule must be created first."; "A
provider must be selected first."; "Payment plan date cannot be set for the future."; "An insurance plan must be selected."; "All treatment credits (excluding adjustments) must
have a procedure."; "Not allowed to change the guarantor because payments are attached."; "Not allowed to change the guarantor without first clearing the amortization
schedule."; questions "Tx Completed Amt and Total Amount do not match, continue?", "Total Tx Amt and Total Amount do not match, continue?", "Change term Total Amount to match
Total Tx Amount?"; lock, on the typed date and on the date the plan is stored with (bug 62). Schedule: "Please enter an amount first."; "Please enter a term or payment amount first."; "Payment cannot be 0."; "Please choose either Number of
Payments or Payment Amt."; "Term cannot be less than 1."; "Down payment must be less than or equal to total amount."; "Replace existing amortization schedule?"; "This payment
plan will never be paid off. ...". Recalculate: "Insurance payment plans can't be recalculated."; "The payment plan has been completely paid and can't be recalculated.".

**Writes today:** the pre-made row; adjustments of the plan (`Adjustments.Insert`, `tsitranslog`, log "Adjustment created from payment plan for <ref>, <C>"), once each
(bug 11), after "This payment plan has been deleted by another user."; signal; plan; log lines (3.5); sheet change log; charges with the plan's provider and clinic; `Sync`;
charge log lines. **`saveStaticPayPlan`** `{PayPlanNum or none, the plan's fields, Charges (whole list, key required), Adjustments (new ones only)}`: check; new: plan first;
charges; adjustments; plan; log. *Stop:* a plan whose charges are the old ones; the same request ends it. **A new static patient plan does not exist** (422): the program makes new patient plans as dynamic ones only;
a static one is opened, saved, closed and deleted. **Clear, Recalculate and Close delete charges that have payments** and leave their splits with the number of a charge that is gone; the API keeps such a split on the plan, with `PayPlanChargeNum` 0. **No pre-made row:** production, templates and Sign & Print save first
and get the number. The ortho case window does the same (M-B's `saveOrthoCase` takes `PayPlanNum`).

### 4.16 Dynamic payment plan (`F/FormPayPlanDynamic.cs:1494`, `PPE` 2057) → `saveDynamicPayPlan`

Load: `issueDynamicPayPlanCharges` and `listProjectedPayPlanCharges` (served). Terms (`PPE` 1988, each line that applies): "Please enter a payment amount."; "Please enter a term
or payment amount first."; "Payment plan date cannot be set for the future."; "Payment cannot be 0."; "Please choose either Number of Payments or Payment Amt."; "Term cannot be
less than 1."; "Down payment must be less than or equal to total amount."; "Payment plans with APR must be locked. Remove the APR or check the Locked box."
(`PayPlanRequireLockForAPR`); the global lock's words, on the typed date and on the stored one (bug 62). "The payment plan terms have been changed. You should use the Create Schedule button before saving. Continue anyway?";
`PayPlanUnlock` to unlock: "Not authorized to unlock payment plans."; "Not allowed to change the guarantor when charges have been created."

**Order today:** new: down payment charges; the charges due until today; then `AmountOverride` on every link when locking; plan; links `Sync`; completed amount's log; unlock's
log; the plan's log lines. **`saveDynamicPayPlan`** `{PayPlanNum or none, terms, Links (whole, key required), IsLocked, TemplateNum}`: check; new: plan, then links, down payment
charges, charges due; existing: links, then plan. 409 `on_other_plan` only for production added in this save: a procedure may be on an insurance plan and on one other, and what was on two before stays. The charges are the API's own calculation, as its job's. *Stop:* a new plan without its first charges: the nightly run issues
those due; the down payment only the same request, and never the job: the program issues it only in a new plan's first save, and a plan whose
production was taken off looks the same. An alert names a save left unfinished.

### 4.17 A dynamic plan's production and charges

| Window step | Today | Operation |
|---|---|---|
| Remove production (`PPE` 2218) | "The selected item will be permanently deleted from the Payment Plan.\r\n..."; charges and links deleted at once; "Some production was not able to be removed due to having patient payments attached. Remove those first."; log (bug 13) | `removePayPlanProduction` `{PayPlanLinkNums}`: only this plan's charges of each item without splits; `PayPlanChargeEdit` log |
| Issue the next charge early, Add Charge (1096) | "No more charges can be created."; the log has only the charges whose date or amount staff changed afterwards; the API writes a line for every added charge, with its date and amount | `createPayPlanCharge` with `Next` true: the API's projected charge, one per call |
| Edit a charge (303, 997; account 1193; FormPayPlanChargeSelection) | "The selected charge hasn't been posted yet. Only posted charges can be edited."; "Charges with payments attached cannot be edited."; "Down payment charges cannot be altered. To make changes to the down payment, the current payment plan will need to be deleted and a new payment plan created in its place."; "Principal cannot be greater than the remaining production value of $<x>."; "The phrase 'Down Payment' cannot be used in the notes."; "Payment plan adjustments cannot have negative principal." | `updatePayPlanCharge`; `PayPlanChargeDateEdit` only for the date and an APR; a changed date skips the period it leaves (number 75) |
| Delete charges (241, 294; account 1224) | "Cannot delete[ down payment charges, or] charges with payments attached." | `deletePayPlanCharges` `{PayPlanChargeNums}`, those that can't be named in the answer; the periods are skipped from then on (number 75) |
| Zero out a date (FormPayPlanChargeSelection 99) | "You are about to zero out all charges for this charge date. Do you still want to continue?" | `updatePayPlanCharge` for each is N calls: `zeroPayPlanCharges` `{PayPlanNum, ChargeDate}` |
| Overcharged plans report (`OpenPmsDental/Forms Reports/FormRpDPPOvercharged.cs:296`) | negative charges "Offsetting overcharge.", `IsOffset`; log (bug 22) | `offsetOverchargedPayPlans` `{list of plan, link}`: the amount worked out again by the API at the save (each plan's own charges, the splits by the item, bugs 64 and 65); what is no longer overcharged is left out, and the answer names it. At most 100 in a request: the program sends more in several, and says how many were done when one is refused |

### 4.18 Delete a payment plan (`DI/PayPlans.cs:605`) → `deletePayPlan`

`PayPlanEdit`; the global lock on the typed and on the stored date (bug 62; closing asks no lock). "You cannot delete a payment plan with patient payments attached.  Unattach the payments first."; "... insurance payments attached ...". Question "Delete payment
plan? All debits and credits will also be deleted, and all recurring charges associated to the payment plan will stop and their settings will be cleared." Order: prepayments
taken off (log), claim procedures (`detachClaimProcsFromPayPlan`, the service's own code), charges, links, `orthoplanlink`, cards' recurring settings, then the plan (today
before `orthoplanlink`) and its rows of `payplanperiodskipped`; log "Payment Plan deleted.".

### 4.19 Closing → `closePayPlan`, `closePaidPayPlans`

- **Static** (854): "Interest will be removed from future charges and they will be made due immediately. Would you like to continue?", with "Credits for treatment planned
  procedures will be removed and total principal may be reduced." when there are any. `CalculatePatPayPlanCloseoutCharge` 523: charges after today go, one closing charge of what
  is left.
- **Insurance**: "Closing out an insurance payment plan will change the Tx Completed Amt to match the amount insurance actually paid.  Do you want to continue?"
- **Dynamic** (`PPE` 2150): closing charges worked out; prepayments applied by a transfer; plan, links; closing charges inserted; charges after today dated today; the card's
  recurring settings cleared.
- `closePayPlan` `{TermsETag}` does the three by the plan's kind, after a save with the window's changes. Order: closing charges, transfer (the splits then name their charges,
  which today they don't), dates, plan. *Stop:* charges without `IsClosed`; the same request finishes.
- The tool **Close Payment Plans** (`Setup`): `closePaidPayPlans`: "There were no plans to close.", "Success.  N plan(s) closed."; per plan `PayPlanEdit` "Patient Payment Plan
  closed using Close Payment Plan tool.". "Paid" is compared to the cent (bug 66), and the recurring charge of the plan's saved card goes with every kind of plan (bug 67).

### 4.20 Signature (`F/FormSheetFillEdit.cs:2596`) → `signPayPlan`

The sheet's window saves the signature on the plan and files the PDF in the images category marked A, else the first (M-H). The key today: MD5 over APR, number of payments,
payment amount, frequency, the patient's and the guarantor's names (`DI/PayPlans.cs:656, 871-890`), so a renamed patient makes the signature invalid. Decided (owner,
2026-12-22): the API seals; the present key and format are kept for older ones. `signPayPlan` `{Signature (points), IsTopaz, DocNum}` or clearing; the terms sealed are the
stored ones, so Sign & Print saves first; the signature is stored alone, and refused when the plan changed after the key was made; `mobileappdevice` signing has no caller.

### 4.21 Templates → `createPayPlanTemplate`, `updatePayPlanTemplate`; 4.22 Installment plan → three generic operations

Checks: 3.7 and 3.9. "One per family" becomes the API's check (409 `duplicate`), as specified.

### 4.23 Saved cards → `createCreditCard`, `updateCreditCard`, `deleteCreditCard`, `moveCreditCard`, `setCreditCardOrder`, `setDefaultCardProcedures`

- **Edit** (`F/FormCreditCardEdit.cs:179-425, 691`): "Invalid Card Number."; "Expiration format invalid."; "Please enter a Date Start first."; "You need a positive charge amount
  for recurring charges."; "You need a start date for recurring charges."; "You must select at least one date for recurring charges when Fixed day(s) of month is checked.";
  "Start date is invalid. Must be today or later."; question "The recurring charge start date is after the stop date.  Continue?". The processor's alias is changed first, by the
  program, then the row. PayConnect and PaySimple tokens are dropped when the expiry (or ZIP) changes.
- **Delete** (519): the processor's alias first ("Are you sure you want to delete this credit card?"), unless another row has the same token. A refusal keeps the row
  (X-Charge's too: bug 14).
- **Move** (483): refused with recurring charges: "Cannot move a credit card with active recurring charges. Please clear recurring charges before moving the card to another
  patient."
- **Order**: `setCreditCardOrder` `{PatNum, CreditCardNums}` whole. Filling the grid no longer writes.
- `updateCreditCard` sends only what the window changed, never a token it read; the token is set only by a card attempt or `createCreditCard`. `UnitLock` `card.<n>`, so a
  running recurring charge isn't changed under it. The answer: masked number, expiry, source, and whether a token exists. **The token itself goes only to a program that is about
  to charge:** `startCardTransaction` answers it for the chosen card.
- **Never a whole number** (owner, 2026-12-12). The API refuses a `CCNumberMasked` with 12 or more digits, whatever stands between them (422, `card_number`), in `createCreditCard`, `updateCreditCard` and every
  other operation that takes one. So the program masks before it sends, as before it stores (`B/VendorDirect/CardNumberMask.cs`, bugs 55 and 56): 12 to 19 digits become twelve X's and the last four digits, and the window refuses
  more than 19 ("The Card Number has more digits than a card number. Enter the card number only."). The number goes into no log line, message or error, and the window says "Only the last four digits of the card number are saved.". The same last four digits are the same card: the processor's
  alias is not changed for them. A whole number that an earlier version stored stays until somebody saves that card in its window or X-Charge gives it a token; every answer, list, log line, note and message has it
  masked. X-Charge alone can charge by such a number, for a card without a token; without one, the card is read or typed in X-Charge.

### 4.24 Repeating charge (`F/FormRepeatChargeEdit.cs:378`; Add Manual 226; Edit Multi) → `saveRepeatCharge`, `deleteRepeatCharge`, `addRepeatChargeNow`, `updateRepeatChargeAmounts`

"Procedure codes that require tooth numbers are not allowed."; "Creates Claim cannot be checked while Charge Amout is less than zero." (sic); "Start date cannot be left blank.";
"Start date cannot be more than three days in the past.  You should enter previous charges manually in the account."; question "The start date is after the stop
date.  Continue?"; "Patient has been deleted by another user.". Writes today: the patient's `BillingCycleDay` (`updatePatient`, already routed or refused by itself), then the
charge, its log. Nothing puts the code on a card: the method for it (`AddProcedureToCC`) was the distributor's and has no caller. The start date is checked only when it differs from the stored one; today
minus three days is allowed. `BillingCycleDay` is written only with `BillingUseBillingCycleDay`: the day typed, at every save; left blank on a new charge of a patient without an active one, the start
date's day. One save:
`{RepeatCharge, BillingCycleDay}`: patient, charge, log. The rows for texting, eRx and mass e-mail in the window need the distributor's key: not a
practice's.
**Add Manual:** `ProcComplCreate`; "Please click 'OK' to save the repeat charge before adding a manual charge."; a completed procedure, unearned money used (`AllocateUnearned`
616), recalls: the API's run has the code for one charge. **Edit Multi** (a maintenance tool): code, old and new amount, super family, start date; a commlog and a log line per
charge; the list as a file, by the program from the answer.

### 4.25 Deposit (`F/FormDepositEdit.cs:583`) → `saveDeposit`, `deleteDeposit`

"Please fix data entry errors first."; `DepositSlips` at the date; "Please select at least one payment for this deposit first."; questions "No more than 18 items will fit on a
QuickBooks deposit slip. Continue anyway?", "No more than 32 items will fit on a deposit slip. Continue anyway?"; "N patient payments are already attached to another deposit.",
"N insurance payments ...". **Today:** QuickBooks first; `deposit`; `DepositNum` on the payments; each claim payment (`updateClaimPayment`); the deselected detached; a new, linked
one: `transaction` and two `journalentry` rows; log. After a refusal on the way the next Save goes on with the same deposit (bug 16).
**`saveDeposit`** `{DepositNum or none, fields, PayNums, ClaimPaymentNums (new ones only; key required), AccountNum}`: every payment checked for another deposit first;
`deposit`; `UPDATE payment SET DepositNum` with the condition that it is still 0; `claimpayment` likewise; accounting; log. *Stop:* a deposit with some of its payments; the same
request attaches the rest. QuickBooks stays the program's and comes **after** the save (`IsSentToQuickBooksOnline` by a second call): today a deposit can be in QuickBooks and
not in Open PMS. Its question on failure stays: "keep the deposit?". Delete: "Delete?"; "Not allowed to delete.  This deposit is already attached to an accounting transaction.
..."; "... has been reconciled. ..."; payments and claim payments detached, then the row, then an unlocked accounting entry. The automatic deposit with an insurance payment
goes with the claims area's `createClaimPayment` and `updateClaimPayment` as an optional `AutoDeposit`, which calls the same code.
**Log**, under `DepositSlips`: a new deposit always "<date> New <amount>" (bug 57), a changed one "<date> <amount>", a deleted one a line with its date, its amount and how many payments were taken off (bug 58).
**A draft:** Print, PDF and E-mail need a stored deposit. For a new one they store a draft: the deposit and its payments, no accounting transaction and no log line. Save finishes it (transaction and line), Cancel
deletes it, and one that neither happened to raises an alert after a day. **When a payment went to another deposit meanwhile,** `saveDeposit` takes back what it wrote and answers 409 with the question above; a deposit with
some of its payments is never left behind.

### 4.26 Terminals → `savePayTerminal`, `deletePayTerminal`; 4.27 X-Charge report → `importXChargeTransactions`

Terminals: `Setup`; cache: read by query, no signal. The import: `Accounting`; the program reads the file, the API takes at most 5,000 rows, a bad row refuses the file with its
line number (today an exception ends half-way).

### 4.28 Delete Pending recurring charge → `deletePendingRecurringCharge`

`PaymentCreate` today; `CreditCardEdit` line "Pending recurring charge <n> of <C> on credit card <n> deleted." (the program does both since ANS-LEDGER).
Only `NotYetCharged` rows without an attempt of the API's; under the card's lock, so "Another user or service may be processing this card right now" is no longer possible.

## 5. Operations needed

### 5.1 Permissions that do not fit

| Specification | The program | Do |
|---|---|---|
| `payplancharges` create, update, delete: `PayPlanChargeEdit` | a log type; not in the security tree (`OpenPmsDental/User Controls/UserControlSecurityTree.cs:420-424` has `PayPlanEdit`, `PayPlanUnlock`, `PayPlanChargeDateEdit`) | `PayPlanEdit`, also from the Account module's menu, which offers Edit Charge and Delete Charge only with it (`MM/ControlAccount.cs:382-407`) |
| `payplancharges` update: also `PayPlanChargeDateEdit` | only when the date changes and the plan has an APR | the same |
| `repeatcharges`: `RepeatChargeCreate`, `...Update`, `...Delete` | log types only | `AccountModule` (question 4) |
| `updatePayment`: amount and date can't change | they can, with `PaymentEdit` and the accounting checks | as the program |
| `refundPayment`: refused for plan splits and negative splits | the same | keep |
| `createAdjustment`: "sign must match the type"; future refused | the window sets the sign, and negative amounts are typed too (4.10); future with `FutureTransDatesAllowed` | as the program: no sign is refused; `AdjustmentTypeDeny` and `AdjustmentEditZero` missing |
| `createPayment`: `ProcNums`, `IsPrepayment`, no `Splits` | the window always sends splits | `savePayment` for the program; `createPayment` stays for callers without a window |
| `deposits`: `Amount` read-only, no payments in the request | the deposit is made with its payments | `saveDeposit` |
| `payplantemplates` delete `Setup` | hidden only | not needed |
| Excluded: `CreditCard`, `RecurringCharge`, `PayTerminal`, `TsiTransLog`, `XWebResponse`, `XChargeTransaction`, `PayConnectResponseWeb` (`_excluded-*.yaml`) | the program writes six of them | card, terminal and import operations as below; tokens still never in an answer but one (4.23) |

### 5.2 The list

S = served; N = specified, not served; X = missing (or the specified one is not enough: said).

| Operation | State | Section |
|---|---|---|
| `getPayment`, `listPayments`, `getPaySplit`, `listPaySplits`, `getAdjustment`, `listAdjustments`, `listProjectedPayPlanCharges` | S | reads |
| `issueDynamicPayPlanCharges`, `runRepeatingCharges`, `listDueRecurringCharges`, `runRecurringCharges`, `resolveRecurringChargeInDoubt`, `runFamilyBalancer`, `getBillingChargeRun` | S | jobs |
| `transferClaimsPayAsTotal`, `transferInsuranceOverpayments`, `detachClaimProcsFromPayPlan`, `updateClaimPayment` | S | claims |
| `updateAccountAging`, `setStatementProdsLateCharge`, `clearStatementProdsLateCharge`, `updateTransworldAccountStatus`, `sendTransworldPlacements`, `openCareCreditPage`, `pullbackCareCreditResponse`, `clearCareCreditResponsePayment`, `checkPaySimpleAchPayment`, `setPaySimpleCustomer`, `deletePaySimpleCustomer` | S (`openCareCreditPage` + `Payment`) | 4.2 |
| `savePayment` | X | 4.1, 4.6 |
| `startCardTransaction`, `sendCardTransaction`, `recordCardTransactionResult`, `settleCardTransaction`, `listCardTransactions`, `getCardTransaction` | X (6) | 4.2, 4.8 |
| `deletePayment` | N | 4.3 |
| `refundPayment` | N, + splits, adjustments | 4.4 |
| `createIncomeTransfer` | X | 4.5 |
| `createAdjustment`, `updateAdjustment`, `deleteAdjustment` | N (3), + 4.10's checks | 4.10 |
| `createAdjustments`, `createSalesTaxAdjustments` | X (2) | 4.11, 4.13 |
| `runFinanceCharges`, `undoFinanceCharges`, `runLateCharges`, `undoLateCharges` | X (4) | 4.14 |
| `saveStaticPayPlan`, `saveDynamicPayPlan` | X (2); `createPayPlan`, `updatePayPlan` stay for others | 4.15, 4.16 |
| `removePayPlanProduction`, `deletePayPlanCharges`, `zeroPayPlanCharges`, `offsetOverchargedPayPlans` | X (4) | 4.17 |
| `createPayPlanCharge`, `updatePayPlanCharge` | N (2), + `Next` | 4.17 |
| `deletePayPlan`, `closePayPlan` | N (2) | 4.18, 4.19 |
| `closePaidPayPlans`, `signPayPlan` | X (2) | 4.19, 4.20 |
| `createPayPlanTemplate`, `updatePayPlanTemplate` | N (2) | 4.21 |
| `createInstallmentPlan`, `updateInstallmentPlan`, `deleteInstallmentPlan` | N (3) | 4.22 |
| `createCreditCard`, `updateCreditCard`, `deleteCreditCard`, `moveCreditCard`, `setCreditCardOrder`, `setDefaultCardProcedures` | X (6) | 4.23 |
| `saveRepeatCharge`, `addRepeatChargeNow`, `updateRepeatChargeAmounts` | X (3); `createRepeatCharge`, `updateRepeatCharge` stay for others | 4.24 |
| `deleteRepeatCharge` | N | 4.24 |
| `saveDeposit` | X; `createDeposit`, `updateDeposit` not needed | 4.25 |
| `deleteDeposit` | N | 4.25 |
| `savePayTerminal`, `deletePayTerminal`, `importXChargeTransactions`, `deletePendingRecurringCharge` | X (4) | 4.26 to 4.28 |
| the 16 maintenance checks | X, one operation with the check's name | 3.17 |

Not needed by the program: `reallocatePayment`, `updatePaySplit`, `createPayPlanLink`, `updatePayPlanLink`, `deletePayPlanLink`, `deletePayPlanCharge`, `deletePayPlanTemplate`.

Events: `payment.created`, `.updated`, `.deleted`, `.refunded`, `adjustment.*`, `payplan.*`, `deposit.*`, `creditcard.*` (numbers only), `cardtransaction.in_doubt`. Alert:
`card_transaction_in_doubt.<number>`, in the Alerts menu, opening the settle window.

## 6. Generic or by hand

| Table | Permission (create / update / delete) | Required | In-use check | Log | Signal |
|---|---|---|---|---|---|
| `installmentplan` | `[]` with `AccountModule` | `PatNum` (a guarantor), dates, `MonthlyPayment`, `APR`; one per family (hook). Negative amounts are taken | none | `PayPlanEdit` for add, change and delete, without FKey (3.9) | none |
| `payplantemplate` | `Setup`, or `PayPlanEdit` from a plan / the same / - | `PayPlanTemplateName`; amount or number, not both (hook) | - | none | none |
| `payterminal` | `Setup` | `TerminalID` | none | none (add `Setup` line) | none |

By hand: every other table; each is written only inside the saves of section 4. `payplancharge`, `paysplit`, `payplanlink`, `recurringcharge`, `tsitranslog` and `xwebresponse`
have no write operation of their own row by row, except the plan charge ones of 4.17.

## 7. Program side

### 7.1 Routing

- **Area:** `ApiArea.Ledger`, outside `ApiRouting.AreasInThisBuild` until every operation of 5.2 the program calls is served. `CardTransactions` is part of it: no payment window
  is routed without it.
- **In the business classes:** `InstallmentPlans`, `PayPlanTemplates`, `PayTerminals` (generic rows). `Adjustments`, `Payments`, `PaySplits`, `PayPlans`, `PayPlanCharges`,
  `PayPlanLinks`, `Deposits`, `CreditCards`, `RepeatCharges`: their row writers call a `CheckDirect` guard (as `ProceduresArea.CheckDirect`), so a forgotten caller shows in a
  test; the windows call a client of their own, `B/Api/Ledger/LedgerClient.cs`.
- **The program's own transfers** in the business layer (`PE` 2375, 3448, 3851, `PPE` 1357, 1366, 1600, `BrokenApptPrepayments`, `ClaimProcs` 324) each belong to a save that is
  one operation by then; the class methods stay for tests of the calculation.

### 7.2 Windows

| Window | Change |
|---|---|
| `F/FormPayment.cs` (4,700 lines, `.GlobalPaymentsV2.cs`) | opened with no row; `SavePaymentToDb` becomes checks + one call; the seven processors go through one path: start, send, charge, record; Cancel after a charge: a void attempt; Prepay, Auto Split unchanged |
| `F/FormPayConnect2.cs`, `F/FormPaySimple.cs`, `F/FormGlobalPaymentsV2.cs`, `L/EdgeExpressL.cs`, the X-Charge part | take the attempt's reference instead of making one; give back a result, no `creditcard` write |
| `F/FormXWebTransactions.cs`, Patient Portal Transactions, becomes Card Transactions | every try, look up, settle; from the alert too (built as `FormCardTransactions`): [its design](card-transactions-window.md), for the owner's answers |
| `F/FormPaySplitEdit.cs` | returns the split; writes no log |
| `F/FormClaimPayEdit.cs` | card buttons through the same path |
| `F/FormAdjust.cs`, `F/FormAdjMulti.cs`, `F/FormFinanceCharges.cs`, `F/FormLateCharges.cs`, `F/FormIncomeTransferManage.cs`, `F/FormDepositEdit.cs` | section 4 |
| `F/FormPayPlan.cs`, `F/FormPayPlanDynamic.cs`, `F/FormPayPlanChargeSelection.cs`, `F/FormOrthoCase.cs` | no row before; Print of an unsaved plan writes nothing |
| `MM/ControlAccount.cs` | seven places: new payment, refund, plan charge menus, new plan, sales tax, installment, collections lines |
| `F/FormCreditCardEdit.cs`, `F/FormCreditCardManage.cs`, `F/FormRepeatChargeEdit.cs`, `F/FormXWebTransactions.cs`, `F/FormRecurringChargesHistory.cs`, `F/FormXChargeReconcile.cs` | one call each |
| Edit Payment and Edit Claim side by side, a payment window beside the program (`BesideProgramWindows.ShowPayment`) | the ETag makes the second save of the same payment a 412: "changed meanwhile", the window reloads and keeps what was typed |

### 7.3 Raw SQL outside the classes

`DI/Procedures.cs:2224`, `DI/Statements.cs:520, 522` (statements area), `DI/InsPlans.cs:1475`, `DI/InsSubs.cs:428`, `DI/SheetDefs.cs:304, 305`,
`B/Db Multi Table/PaySplitPayPlanAttach.cs:295`, `DI/DatabaseMaintenances.cs` (7370, 7379, 7418, 7490, 7540, 7595, 7712, 7749, 7791, 11969, 4954, 5002, 6059),
`DI/Payments.cs:632` (`recurringcharge`), the merges (`mergePatients`, `mergeProviders`: served).

### 7.4 Caches, signals, timers

No cache holds these tables but the definitions and preferences. The one signal is `BillingList`. Reads that write and must stop: FormCreditCardManage's grid (3.10), the dynamic
plan's Print (bug 12). Timers: none in the program; the reconcile job of Global Payments V1 is the service's already (`crates/api/src/workflow/edgeexpress_reconcile.rs`), so
`EdgeExpress.ReconcilePending` 1305 has no work left at a practice.

### 7.5 As built, switched off (MA-ROUTE-LEDGER, 2026-12-24)

Sections 4.1 to 4.28 and the maintenance checks of 3.17 are routed, as specified at `7e03c22`; the code is in `OpenPmsDentalBusiness/Api/Ledger`, and every table, save, method, operation and test is in the
[port note](../port-notes/MA-ROUTE-LEDGER.md). The area is one switch (`ApiArea.Ledger`), off. Different from the design above:

- **The windows keep their direct code**, with the routed save as one call beside it, in a part of the class of its own (`.Routed.cs`, `FormPayment.CardRouted.cs`), instead of one client for both.
- **Names.** What the design calls an attempt is a card transaction: `startCardTransaction`, `sendCardTransaction`, `recordCardTransactionResult`. `closePayPlan` is part of `saveStaticPayPlan` and
  `saveDynamicPayPlan` (`Close`). Terminals, templates and installment plans are plain rows.
- **An approval waits on this computer** when the API can't be reached (`CardResultsKept`): 4.2 has the client keep it, without saying where. It is sent with the next card, the next payment window or the next result. The file is protected by
  Windows for the Windows user and has the note and the receipt too, without card data, never the card that was to be saved: staff are told to add that one again.
- **After an approval the window shows the payment as the API stored it**, its splits too, and its first save names the card transaction, so that nothing about that day or its accounting refuses it.
- **A void is recorded on the payment it undoes.** What was typed since the charge is saved before the void is sent, not after it. A void typed as a new payment, of a charge that is not here, is that payment;
  X-Charge's Adjustment changes the payment it is opened from.
- **The references.** Every company but X-Charge and X-Web gets the transaction's `Reference` as its order or invoice number; PayConnect's payment form makes its own, which goes to the API with the send
  ([port note](../port-notes/MA-ROUTE-LEDGER.md#the-number-that-a-company-gets)).
- **The number to void** comes from the payment's card transaction, its web rows, the payment and its note, in this order ([port note](../port-notes/MA-ROUTE-LEDGER.md#which-charge-a-void-undoes)).
- **The list of card transactions** (7.2) is built: [the window](card-transactions-window.md), in the menu once the ledger is saved through the API.
- **`patientlink` of PaySimple's customers** (8) stays with the patients area.

**Every difference from the program**, each with its verdict, what the API still has to close, and what is to be tried against the real service before the area is switched on are in the port note:
[differences](../port-notes/MA-ROUTE-LEDGER.md#every-difference-from-the-program), [what the API closed](../port-notes/MA-ROUTE-LEDGER.md#closed-by-the-api),
[to try](../port-notes/MA-ROUTE-LEDGER.md#before-the-area-is-switched-on).

## 8. Ties to other areas

| Save | Other area | Until it has moved |
|---|---|---|
| Payment, deposit with an account | `transaction`, `journalentry`, `reconcile` (**M-L**, the same wave) | the API writes the two entries itself inside `savePayment`, `deletePayment`, `saveDeposit`, `deleteDeposit`, and a void's in `recordCardTransactionResult` (4.2, (d)); the accounting windows keep theirs. Each insert is its own row. The locks (`AccountingLockDate`, reconciled, 48 hours) are checked by the API from the start |
| Completing, reopening, deleting a procedure | M-B | writes these tables inside its own operations, through the same service functions (`procsteps.rs`); the provider change of splits and adjustments is `saveProcedureEdit`'s |
| Breaking an appointment | M-D | prepayment transfers in `breakAppointment` (`apptbreak.rs`); the adjustment window is 4.12 |
| Payment plan of an ortho case | M-B | `saveOrthoCase` gets the plan's number after `saveDynamicPayPlan` |
| Signature, PDF of a plan | M-H | the program files the PDF by the images area's operation, then `signPayPlan` with its `DocNum` |
| Insurance plan or subscriber merged | M-F | those operations write `payplan` in the service |
| `patient.BillingCycleDay` | M-C | written by `saveRepeatCharge`, only that column |
| `patientlink` of PaySimple customers | M-C | `setPaySimpleCustomer`, served; moves with this area's card code |
| Commlog of Edit Multi | M-I | the operation writes it |
| Merged or changed statement items | statements | served |

## 9. Bugs found

Found by reading the code. Each bug fixed in the program was first shown by a test that failed on the code as it was. Each says **Fixed** (what the program does now) or **Left for the
API** (exactly what the API must do); port note: [BUGS-LEDGER.md](../port-notes/BUGS-LEDGER.md). **P** = in a window or a calculation: fixed in the program. **A** = only in saving code the API replaces: fixed there,
with a test. 7, 11, 13, 16 and 17 sit in saving code but lose money or data: by the owner's rule of 2026-12-22 (what loses money is fixed now) they are fixed in the program too.

Money and card charges:
1. **P** `F/FormPayment.cs:3823`: after a PayConnect charge the window saves `_paymentOld`, not `_payment`: note, source, completed mark and receipt are not stored. A stop
   before Save leaves a payment of 0 with no trace of a charged card. *Rule:* save the changed row, as PaySimple's branch (3970) does.
   **Fixed**: the payment itself is saved right after the charge, with its note, amount, source, receipt and completed mark.
2. **P** `F/FormPayment.cs:3686-3694`: the charge has a reference number, but reading its status fails: the payment counts as declined and Save stores 0. The same after a lost
   answer (3670-3680). *Rule:* "not known" is not "declined": keep the amount, ask to check, don't allow a second charge without it.
   **Fixed**: an approved answer counts as approved also when the status after it can't be read. No answer, or one that can't be read, is "not known": the amount stays, the
   note and a `CreditCardTerminal` line say processor, amount, terminal and invoice number, staff read "Check with PayConnect before you run the card again.", and another
   charge in the same window, with any processor, is asked first. (`B/VendorDirect/CardChargeDoubt.cs`, one rule for all processors.)
3. **P** `F/FormPaySimple.cs:564-567`: a PaySimple charge whose result is unknown leaves only a message box: no log line, unlike PayConnect and Global Payments. *Rule:*
   `CreditCardTerminal` line with the order number.
   **Fixed**: as 2, with PaySimple's order number.
4. **P/A** `F/FormPayment.cs:2549-2553`, 4183-4188 with 4548-4555: a charge without an answer (Global Payments V1's terminal, X-Charge), then Cancel: the new payment is deleted,
   and only a log line without amount or number is left. Fixed by the attempt (4.2); until then the log line gets amount, processor and terminal.
   **Fixed in the program** as 2, with the terminal or the computer (X-Charge gives no number). Cancel still deletes a new payment; the log line stays. **Left for the
   API:** the attempt of 4.2, which is stored before the charge.
5. **P** `F/FormPayment.cs:485-488` with 4548-4555: CareCredit's result could not be read; closing the new payment deletes the payment the page was opened for, though the
   purchase may be complete. *Rule:* don't delete a payment that has a CareCredit row still open.
   **Fixed**: a new payment whose CareCredit result could not be read is kept when the window closes, and staff are told; the API's job finishes it.
6. **P** `F/FormPayment.cs:4642-4677`: the transaction to void is read from the note's text, which staff can edit. *Rule:* `ExternalId` first, stored for every processor.
   **Fixed**, by another rule than the one above: the processor's answer is kept in the window and read for the void. `ExternalId` keeps its meaning. A charge made before
   the window was opened is not voided on closing, as before.
7. **A** `DI/Payments.cs:505, 461`: a void or an X-Web return is a copy with the original's `DepositNum`, which `PaymentCrud.Insert` writes: the negative payment joins a deposit
   that is already made, and the deposit's payments no longer add up to it. *Rule:* `DepositNum` 0. The splits aren't cut either when the voided amount differs (523-530).
   **Fixed in the program**: `DepositNum` 0 for a void and an X-Web return. The splits of a void add up to it: a void of part takes them in their order until it is used up
   (payment $100.00 of $60.00 and $40.00, $70.00 voided: -$60.00 and -$10.00). The API does the same.
8. **P** `F/FormPayment.cs:2353-2366`: "The amount will be changed to reflect the approved amount charged." on a void at closing: the amount is set after the insert and never
   saved; only the log line has it, without its minus sign.
   **Fixed**: the void payment is stored with the amount X-Charge gave back; the log line has the same amount.
9. **A** `DI/Payments.cs:1008, 1016`, `DI/PaySplits.cs:526`: patients' names stored in the security log. *Rule:* the reference, as elsewhere in the same window.
   **Fixed**: the line names the patient by reference. Lines already stored are as they were (a question for the owner).
10. **A** `DI/CreditCards.cs:167, 194, 212`, `B/WebTypes/Shared/XWeb/XWebs.cs:601`: card tokens in clear in the audit trail and, as JSON of the whole card, in
    `xwebresponse.PayNote`. *Rule:* "token changed", never the value.
   **Fixed**: "XChargeToken changed." (PayConnect, PaySimple alike), and in `xwebresponse.PayNote` only the card's number in the database. What is stored already is as it
   was (a question for the owner).
11. **A** `F/FormPayPlan.cs:1250-1254`: the plan's new adjustments are inserted at every save of the open window and the list is never emptied: Print, then OK, adjusts the
    account twice. They are also inserted before the check that the plan still exists.
   **Fixed**: the check that the plan exists comes first, and each adjustment is inserted once, however often the window saves.
12. **P** `F/FormPayPlanDynamic.cs:1253` (`PPE` 2131-2145): printing a plan with "await completion" that was never saved inserts its down payment charges; a down payment changed
    afterwards never reaches them. *Rule:* a print calculates only.
   **Fixed**: the print calculates the down payment charges and stores nothing.
13. **A** `B/Db Multi Table/PayPlanEdit.cs:2226-2244`: removing several items: for each item without payments the charges of **all** the chosen items are deleted, also those
    with payments, and also charges of the same procedure on another plan; no log line.
   **Fixed in the program**: only the charges of that production on that plan are deleted, and none when a payment is on one of them; one `PayPlanChargeEdit` line per item
   with how many charges and how much.
14. **P** `F/FormCreditCardEdit.cs:570-578, 646-648`: X-Charge refuses to delete a card: "There was a problem deleting this card within X-Charge.  Please try again.", and the
    card is deleted in Open PMS all the same (the method returns nothing).
   **Fixed**: the card is deleted here only when X-Charge says it is gone or that it doesn't know it. A refusal, or a result that can't be read, keeps it. Without X-Charge
   on the computer it is deleted as before.
15. **P** `PE` 4261 with `F/FormLateCharges.cs:241`: a late charge looks an adjustment up by the adjustment's **procedure** number: an adjustment on a statement is never counted
    (or, by chance, another one is). And 4268-4275: an entry is removed while counting on, so of a plan charge's interest and principal only the first is counted. *Rule:*
    compare `AdjNum`; go backwards.
   **Fixed**: by `AdjNum`, and every part of a plan charge counts. *Example:* a statement with an adjustment of $40.00 (10% late charge: $4.00, before: nothing) and a plan
   charge of $30.00 principal and $5.00 interest (on $35.00, before on one of the two). *Follows from it:* a late charge that is itself on a statement is an adjustment, so
   it now counts for the next one; **Exclude existing late charges** in the Late Charges window leaves it out (it is off until staff check it).
16. **A** `F/FormDepositEdit.cs:673-680`: an insurance payment refused half-way: the deposit is already stored, but the window doesn't know; the next Save makes a second deposit
    with a new number, and the first stays with some or none of the payments.
   **Fixed**: the window knows the deposit as soon as it is stored; what was and was not attached is said, and the next Save goes on with the same deposit.
17. **A** `F/FormDepositEdit.cs:658-661`: every chosen payment's whole row is written as read when the window opened: another person's change since then is undone; a payment
    with a future date throws an error nobody catches.
   **Fixed**: only `DepositNum` is written, and only where the payment is on no other deposit. Before a new deposit is stored, payments deleted or with another amount than
   the window shows stop it: "... changed or deleted by another user meanwhile. Nothing was saved."

Smaller:
18. **A** `F/FormAdjust.cs:88, 487`: Delete checks the splits read at load: a split added meanwhile loses its adjustment without a word. The question at 496 can't be reached.
   **Left for the API**: `deleteAdjustment` reads the splits at the delete, under the family's lock; splits there always refuse it. The window's question at 496, which could never be reached, goes.
19. **P** `PPE` 2515: `!A || !B` where `!A && !B` is meant: a down payment counts as one of the payments when a plan is recalculated, so the rest is spread over one payment too
    few. *Example:* 10 payments and a down payment made: 9 are left, not 10.
   **Fixed**: a charge is a payment of the plan only when it is no down payment. *Example:* $1,100.00 with $100.00 down and 10 payments of $100.00, one paid, recalculated:
   9 of $100.00 (before: 8 of $112.50).
20. **A** `F/FormPayment.cs:2997-2999`: an existing payment changed to an income transfer without splits is deleted without a question or a log line.
   **Left for the API**: `savePayment` refuses an income transfer without splits on a stored payment (409 `payment_empty`); the program asks for the delete, which is
   `deletePayment` with its line.
21. **A** `F/FormPayment.cs:3020`: the plan's rebalance (a transfer payment and charges) is written before the payment itself; what stops the save after it leaves them. The API
    does it last.
   **Left for the API**: `savePayment` writes payment, splits, then the plan's rebalance, in one request.
22. **P** `OpenPmsDental/Forms Reports/FormRpDPPOvercharged.cs:296`: charges are offset without a log line; and `F/FormPayment.cs:2340, 3803, 3945`: the void of a stored payment
    writes none (Global Payments V2's does).
   **Fixed**: a `PayPlanChargeEdit` line per offset with its amount and plan, and a `PaymentCreate` line for the void of a stored payment by PayConnect, PaySimple, X-Charge
   and Global Payments V1.
23. **P** `DI/Adjustments.cs:483-486`: a late charge's Transworld line is written before the adjustment has its number: it carries number 0, and from the second one on its
    amount is reduced by all earlier lines with 0 (`DI/TsiTransLogs.cs:120`).
   **Fixed**: the adjustment is inserted first, so its Transworld line has its number.
24. **A** `DI/Adjustments.cs:539-560`: adjustments deleted with their procedure's completion leave `paysplit.AdjNum` pointing at them; `Delete` clears it. (The procedure's own
    splits stop it first in the usual case.)
   **Left for the API**: when a procedure is no longer complete, the splits on its adjustments get `AdjNum` 0 first, before the adjustments are deleted, by the same request (MyISAM: fixed steps, no
   transaction).
25. **P** `PPE` 764-777: increased interest isn't rounded: fractions of a cent in `payplancharge.Interest`. *Rule:* two decimals, as 586.
   **Fixed**: rounded to the currency's decimals, as the other interest (5.87 instead of 5.867341666666667).
26. **P** `PPE` 1003-1008, 1049-1056: production and links are paired by position; a link to a procedure that is gone is left out of one list only, so the plan charges or waits
    by the wrong procedure's status.
   **Fixed**: the procedure is read by the production entry's own number.
27. **P** `DI/CreditCards.cs:783`: the format "MMYYYYY" has no year in it: cards with the same last four digits and month count as one card.
   **Fixed**: `MMyyyy`.
28. **P** `F/FormAdjust.cs:328`: saving an adjustment of 0 without `AdjustmentEditZero` shows "Not authorized", then goes on and saves when `AdjustmentCreate` allows it.
   **Fixed**: no message when the second permission allows it; without both it refuses as before.
29. **P** `F/FormCreditCardManage.cs:397-399`: "Credit Card Added" is logged twice for an X-Charge card.
   **Fixed**: `CreditCards.Insert`'s own line is the only one.

Found while fixing (BUGS-LEDGER), and fixed with them:
30. `F/FormPayment.cs`, X-Charge at closing: a void X-Charge refused still wrote the void payment. **Fixed**: no void payment; the payment is kept, staff are told, and a line says so.
31. `F/FormPayment.cs`, X-Charge: a result file without a `RESULT` line counted as a charge. **Fixed**: "not known", as 4.
32. `DI/Payments.cs` `InsertVoidPayment`: the void of a refund was negative like the refund, with positive splits. **Fixed**: the opposite sign (refund -$30.00, its void $30.00).
33. `F/FormPayPlan.cs`: a new plan printed and then cancelled was deleted, its adjustments stayed. **Fixed**: they are deleted with it, with the usual lines.
34. `MM/ControlAccount.cs`, refund: when the card refund was voided on Cancel, the refund payment was deleted afterwards and only its void stayed, so the account showed money back that
    had not come. **Fixed**: both stay.
35. `F/FormPayConnect2.cs`: PayConnect's page charges the card before Save is pressed in the window; closing the window then forgot the charge. **Fixed**: the window stays open and
    says to press Save.
36. `F/FormPayment.cs`, Global Payments V1's web refund: the payment kept a positive amount, and Cancel forgot the refund. **Fixed**: negative, and Cancel asks and voids, as the
    terminal's refund.
37. `B/Reports/RpDPPOvercharged.cs`: one dynamic plan with a procedure or an adjustment that is no longer in the database stopped the Overcharged Payment Plans report with an error, for
    everyone. **Fixed**: the report runs; such an item is not listed.

Found with ANS-LEDGER (2026-12-23), and fixed with it:
38. `F/FormPayment.cs`: a card charged and then voided in the same window (Void in the processor's window) left only the payment; its void was not written, so the account showed money that had
    gone back. **Fixed**: the payment, and its void.
39. `F/FormPayment.cs`: a PayConnect refund got the amount as PayConnect answers it, without a sign: +$50.00 for money given back. **Fixed**: always negative, as the other processors'.
40. `F/FormPayment.cs`, Global Payments V1's terminal: a void it refused was recorded all the same. **Fixed**: nothing is recorded; a line and a message.
41. `F/FormPayment.cs` (2917): Save after a declined card stored $0 also when the patient then paid another way in the same window, and turned an existing payment of $50.00 into one of $0.
    **Fixed**: 4.2.
42. `F/FormPayment.cs`, Global Payments V1: a second try that was declined, after an approved one in the same window, made Save store $0, and Cancel delete the payment without voiding the card.
    **Fixed**: an approved charge stays.
43. `F/FormPayment.cs`: the void on Cancel of a PayConnect payment with a surcharge had the surcharge with the payment's sign, so the merchant fees of the Daily Payments report counted it twice.
    **Fixed**: the opposite.
44. `F/FormPayment.cs`, Global Payments V1's terminal without its settings: nothing was sent, and staff were told that the payment may have gone through. **Fixed**: "No charge was made."
45. `F/FormPayment.cs`: the window keeps in its payment what the splits leave over (`PE` 89), which is $0 for a stored payment. So the void of a stored payment by X-Charge, Global Payments V1 and V2
    and PaySimple was a payment of $0, its splits -$50.00 (after BUGS-LEDGER $0 too), Global Payments V2 offered no void for one, and a declined or doubtful card run from a stored payment
    wrote $0 into it at once. **Fixed**: the void has the payment's whole amount; a stored payment gets at most a note.

Found when the API's session read this document (2026-12-23), and fixed with [BUGS-LEDGER-2](../port-notes/BUGS-LEDGER-2.md):
46. `F/FormPayment.cs`: with the card buttons left on for completed payments (a preference, off by default), a second sale or refund run on a payment with an approved charge was written over it: $50.00
    charged and $50.00 refunded was one payment of -$50.00, and two sales were one. **Fixed**: 4.2, "One payment for each approved charge", for every processor of the window.
47. `F/FormPayment.cs`: a card charged and then voided in the same window, while Save refused the payment (its splits didn't add up): the processor had made the void, and it was not recorded. **Fixed**: the payment
    stays as it was charged, and its void is recorded.
48. `F/FormPayment.cs`, Delete: a payment that someone else put on a deposit while its window was open lost its accounting transaction, and was then refused and kept. **Fixed**: the deposit is read first.
49. `MM/ControlAccount.cs`, Add Sales Tax: pressed twice, it taxed twice. **Fixed**: 4.13.
50. `F/FormAdjust.cs`: with a changed provider, only the payments of the splits up to the first with another provider were checked for `PaymentEdit`, and all the splits were changed, also one of a payment in a
    locked month. **Fixed**: every split's payment.
51. `F/FormAdjMulti.cs`: with an excluded type among others, staff were asked only about the excluded one, not that the others could result in a charge by Transworld. **Fixed**: each question that applies.
52. `F/FormAdjust.cs`: a new adjustment of 0 on a day past the user's limit for `AdjustmentCreate` was refused to a user with `AdjustmentEditZero`, though one without `AdjustmentCreate` could save it.
    **Fixed**: 4.10.
53. `F/FormAdjMulti.cs`: a list of nothing but zeros went through in locked time. **Fixed**: the global lock holds for zeros too, as in Edit Adjustment.
54. `DI/GroupPermissions.cs` `HasPermissionForAdjType`: rows were counted, not groups. A group with a row for every type and one for this type: its user was allowed the type, and a user who was also in a
    group that allows it was refused. **Fixed**: denied only when every group of the user denies it. (The Security window never stores both rows; an older or a central database can have them.)
55. `F/FormCreditCardEdit.cs`: whatever was typed in Card Number was stored, also a whole number, and only shown masked afterwards; `CreditCards.Insert` and `Update` stored it for every other caller. **Fixed**: 4.23.
    Numbers stored by earlier versions are not changed; the port note has a query that counts them.
56. `DI/RecurringCharges.cs` (PayConnect: "ACCOUNT="), and the Audit Trail of a changed card, the tag [MonthlyCardsOnFile] (statement e-mails and claim notes), the payment plan's sheet and "Account number changed from" in a
    payment's note: `CCNumberMasked` as stored, so a whole number typed earlier stood in all of them. **Fixed**: masked there, and so is the account line of every processor's answer before it goes into a note, a log
    or the recurring charges' result file.
57. `F/FormDepositEdit.cs`, Save: a new deposit is logged only when it makes an accounting transaction. **Left for the API**: always "<date> New <amount>" under `DepositSlips` (4.25).
58. `F/FormDepositEdit.cs`, Delete: no line is written. **Left for the API**: one under `DepositSlips` with the date, the amount and how many payments were taken off (4.25).
59. `DI/ClaimPayments.cs` `HasAutoDeposit`: a deposit with one insurance payment counted as an automatic one whatever else was on it. With `ShowAutoDeposit` on, a deposit slip with one check and patient payments got the
    check's amount when staff left the amount field in Edit Insurance Payment and saved, with no log line; and deleting the check deleted the slip, so the patient payments were on none. **Fixed**: automatic only when that one
    insurance payment is all there is on it (no patient payment, no accounting transaction); the amount follows only an amount that staff changed, with a line under `DepositSlips` ("Auto Deposit changed via the Edit
    Insurance Payment window: <date> <old> to <new>"). `deleteClaimPayment` needs the same rule: any other deposit refuses with "Not allowed to delete a payment attached to a deposit."
60. `F/FormClaimPayEdit.cs`, Save: the automatic deposit was stored before the permission for the payment and the question about a partial payment were asked; when one of them stopped the Save, a deposit stayed without a
    payment, and the next Save made a second. **Fixed**: every check and question first, then the deposit. If the payment then can't be stored, the next Save goes on with the same deposit, and Cancel removes it, with a line.
61. `DI/ClaimPayments.cs` `Update`, with `ShowAutoDeposit` on: patient and insurance payments of the deposit were joined and added up together, so each amount counted once for every payment of the other kind, and the sums were compared to
    the last bit. A check on a slip with several payments could not be saved, though nothing about its amount had changed. **Fixed**: each kind added up by itself, compared to half a cent; a check that keeps its
    deposit and its amount is never refused. `updateClaimPayment` and `createClaimPayment` need the same sums.
62. `F/FormPayPlan.cs`, `F/FormPayPlanDynamic.cs`, Save and Delete: the global lock was asked for the date typed in the window only, so a plan dated in locked time was saved or deleted by typing a newer date. **Fixed**: for the
    stored date too, in the same words; closing a plan still asks no lock.
63. `B/WebBridges/PaySimple.cs`: a payment by PaySimple took its source from the saved card, which can have tokens of several companies: with a card last saved by another one, the payment was recorded as that company's.
    **Fixed**: always PaySimple's own source (card, bank account or its web page).
64. `B/Reports/RpDPPOvercharged.cs`: the charges of an item were added up over all plans, so a procedure on two plans had both plans' charges against each, and both could be shown as overcharged. **Fixed**: each plan's own.
65. The same report: a procedure with one payment on itself and one that names its adjustment too stood there twice, with wrong amounts, and Fix wrote two offsets. **Fixed**: one line for each item, a procedure's payments whatever
    adjustment they name.
66. `DI/PayPlans.cs` `AutoClose`: charges and payments were compared with all their digits, so a fraction of a cent of interest kept a paid plan open. **Fixed**: to the cent.
67. `DI/PayPlans.cs` `AutoClose`: closing a static or an insurance plan with the tool left the recurring charge of the saved card that paid it. **Fixed**: removed, with its line, as when the plan is closed in its window.
68. `F/FormFinanceCharges.cs`, `F/FormLateCharges.cs`: the global lock was never asked, so a run dated in locked time added adjustments there, and Undo deleted them there. **Fixed**: both ask it before anything is written.
69. `DI/RepeatCharges.cs` `GetRepeatChargeChangeString`: the lines of a repeating charge that was made or deleted had its note's whole text in the Audit Trail. **Fixed**: "Has a note" or "No note". Lines already written stay.
70. `DI/Payments.cs`, `AlterLinkedEntries`: when a payment's accounting transaction got another asset account, the other entry's `Splits` went on naming the old one. **Fixed in the program:** it is written anew, as the API does.
71. `F/FormPayPlan.cs`, `F/FormPayPlanChargeSelection.cs`, `F/FormPayPlanDynamic.cs`, `MM/ControlAccount.cs`: the Audit Trail's lines of a payment plan's charge said "Deleted.", "Added.", "Principal and interest zeroed out." or
    what changed, and neither the plan nor the charge; several charges had one line together, the last charge of a plan none, and a charge added without a change none. **Fixed**: `B/Logic/PayPlanChargeLog.cs`, one line for each charge, under
    its own patient and with the plan as its key: "Payment plan #<number>, charge of <date>: added, principal <0.00>, interest <0.00>.", "... deleted, principal <0.00>, interest <0.00>.", "... principal and interest zeroed
    out, from <0.00> and <0.00>." or "... <what changed> changed.". The date is the charge's before the change, as every line of the log has dates. The API writes the same words. With it: Add Charge put the new charge's
    number into its `PayPlanNum` in memory.

Found while routing ([MA-ROUTE-LEDGER](../port-notes/MA-ROUTE-LEDGER.md)), and fixed in the program with it:
72. `F/FormPayment.cs`: an insurer's card voided at Global Payments V1's terminal from the insurance payment's window stored a void payment of its own, which belonged to no patient. **Fixed**: nothing is stored; the
    insurance payment's note gets the text, as it did for the web page.
73. `F/FormPayment.cs`: Global Payments V1's web page approved less than the amount typed, and the payment was stored with the amount typed. **Fixed**: the amount approved, and staff are told, as for the terminal.
74. `F/FormPayConnect2.cs`: PayConnect's payment form charges the card by itself; when its success message did not reach the window, closing the window forgot the charge. **Fixed**: PayConnect is asked by the order
    number first; when the card was charged the window stays open and says so.
76. `F/FormPayment.cs`, `B/WebBridges/PaySimple.cs`: the note of a payment by X-Charge or PaySimple had the token of the card in it ("XCACCOUNTID=", "PaySimple Account ID"). **Fixed**: X-Charge's line says "(not kept)"
    (`CardNumberMask.MaskLine`), PaySimple's is gone. Notes already written: number 77.
77. A whole card number that people type into the note of a payment, an insurance payment, a saved card, an adjustment, a payment plan or an installment plan was stored as typed, with the security code beside it.
    **Fixed**: `CardNumberMask.MaskText` masks it wherever the program stores such a note (`Payments`, its copies in `XWebResponses` and `PayConnectResponseWebs`, `ClaimPayments`, `CreditCards`, `Adjustments`, `PayPlans`,
    `InstallmentPlans`, the Audit Trail's line of a card's note) or keeps a card's result on the computer. "Card and bank numbers never reach the API" (owner, 2026-12-12): every note that goes to the ledger's operations is
    masked before it is sent, those of repeating charges and deposits too. The API masks again, by the same rule.
    - **The rule**, the same in the API: a card number has a company's first digits, that company's length and a check digit that is right (Visa, Discover and UnionPay 16 or 19 digits, Mastercard and JCB 16, American
      Express 15, Diners Club 14; 16 is tried before 19). It is one group of digits, alone or with nothing but an expiration (MMYY, MM20YY), a security code or both glued behind it, or it stands in the company's own groups
      (4-4-4-4, with 3 more for 19; 4-6-5; 4-6-4) with up to three spaces or dashes between them; the last digits of a masked number (ten X's or more before them, spaces and dashes aside) begin no other. Each digit becomes an X, the last four stay. Where a card was found, the code behind it (also behind its expiration, 0530, 05 30 or 05/30) or behind a word for it (CVV,
      CVC, CID, security code) becomes `***`. Telephone numbers, dates, amounts and postal codes stay.
    - **Never masked:** a transaction's own numbers, which a void or a refund reads back (`CardTransactionToVoid.Parse`), from 14 digits on and as a whole: those that the payment's rows have, and what stands behind a
      processor's label ("Ref Number", also in the user's language) or in a processor's line, if it stood there in the stored note already or a card run has just written it (`Payment.ProcessorNote`). A card number that
      staff type behind such a label is masked. The lists are in the [port note](../port-notes/MA-ROUTE-LEDGER.md#card-data-in-notes).
    - **Known:** a claim or check number alone that begins like a card number and has its length is taken for one, one time in ten.
    - **Notes already written** (owner, 2026-12-24: "Yes, remove it" for the tokens of number 76, "yes" for the card numbers): fork step 2026122420 (`db/migrations/2026122420_card_data_in_notes.sql`) does the same to the
      stored notes and receipts of payments, their copies in `xwebresponse` and `payconnectresponseweb`, the notes of insurance payments and saved cards, and the audit trail entries that quote a saved card's note. It is plain SQL: one expression finds the number and checks its
      check digit. It is narrower than the program where it can't be undone: every number behind a processor's label and in a processor's line stays, since nobody can tell any more who typed it; every number that the patient's card transactions or the insurance payment's rows hold
      stays; and in the note of an insurance payment a number in one group is masked only when something says that it is a card (an expiration or a code behind it, an account label, or a word such as card or Visa in its line).
    - **Limits:** the step stores only whole texts, and names each note that it could not read to its end in the audit trail; the program refuses to save a note that it can't read within five seconds
      ([port note](../port-notes/MA-ROUTE-LEDGER.md#card-data-in-notes)).
    - Commlogs, tasks, appointment notes and the family's financial note: number 80.
78. `CardTransactionToVoid`, `F/FormPayment.cs`, `F/FormPayment.GlobalPaymentsV2.cs`: a void that reads its transaction's number out of a payment's note took the last one, so with two different transactions in the note it
    was a guess which charge was voided, and the amount could be another's; X-Charge's adjustment did the same. And in a program in another language the labels in the note are translated, but only English ones were read: no
    number was found, and an authorization was taken for a charge. **Fixed** (`CardTransactionToVoid.ParseNote`): an authorization gives way to a charge behind it whose type is given; the same number twice is one; if two
    different numbers are left, or the number is masked, nothing is voided, and staff are told to void it at the card company or from the right payment. The amount goes with the number.
79. `F/FormAdjust.cs`: an adjustment on a dynamic payment plan can't be made negative, but the check didn't see one of a discount plan's type, which is stored as negative. **Fixed.**
80. A whole card number that people type into a commlog, a task, an appointment's note or the family's financial note was stored as typed. **Fixed** (owner, 2026-12-24: "Yes, in all four"), by the rule of 77 and without its labels:
    `TypedNotes` masks every new or changed text before it is stored, sent, kept or signed. The member IDs and group numbers of the patient's own plans stay. Which texts, who asks and what is not touched:
    [port note TYPED-NOTES](../port-notes/TYPED-NOTES.md). In the API: the same, and a signed note that its filter would still change is refused (422 `card_number`). Notes already written are counted first.
    Since 2026-12-25 (owner: "Yes to all") also the memo, payee, notes and check number of an accounting entry, with other exemptions: the practice's bank account numbers and its customer numbers at suppliers
    ([accounting entries](../port-notes/TYPED-NOTES.md#accounting-entries)).
81. `DI/DatabaseMaintenances.cs`, `InsPayPlanWithNonZeroGuarantor`: every insurance payment plan was found, "fixed" and logged at each run, not only those with a guarantor. **Fixed.** In the API: the same.
82. The same file, `PayPlanChargeWithInvalidPayPlanNum`: when it fixed anything, every saved card without a payment plan was logged as changed. **Fixed.** In the API: the same.
83. The same file, `PaySplitWithInvalidPayNum`: with every payment type hidden it stopped with an error. **Fixed:** it says so, and changes nothing. In the API: a refusal in these words.
84. The same file, `DetachInvalidPaymentPlanPayments`, and `DatabaseMaintenances.ConversionPayments.cs`, `FixConversionPaymentDates`: the balances of the families whose payments they changed stayed as they were until the next
    aging. **Fixed** (`DatabaseMaintenances.Aging.cs`): these families are aged once, at the end. When aging cannot run then, it is told and nothing is undone. In the API: the same.
85. `F/FormLateCharges.cs`, `FindAndRemoveStatementProdBalance`: on a super family's statement only the items of its first family counted for a late charge, because the search ended at the first family, also when that one doesn't have the
    item. **Fixed** (owner, 2026-12-25: "Yes, every family"): it goes on to the next family until the item is found. The late charges of such statements become higher, up to the maximum. The head of the super family is charged, as before. An
    item counts once, on the oldest of its statements. What is on a payment plan whose patient and guarantor are in different families is in both families' lists (`PayPlans.GetForPats`: by the plan's patient or its guarantor; with it the
    plan's procedures and adjustments, `PE` 174), so the run remembers what it counted; two families' own statements charged it twice before. What an older statement
    has but didn't count, because the patient is in another family now, still counts on that family's statement. In the API: the same; its run works the items out itself.
86. `DI/StatementProds.cs`, `UpdateLateChargeAdjNumForMany`: when a late charge was for a procedure and also for an adjustment or a payment plan's charge, the two latter lost the late charge that an earlier statement of theirs had,
    because an `OR` stood without parentheses. Undo of the earlier day then didn't find that charge any more. **Fixed.** In the API: only items without a late charge are marked.
87. `DI/RepeatCharges.cs`, `GetBillingDatesHelper`: the stop date was looked at for monthly repeating charges only. A quarterly or yearly one was billed after it, for up to three months (then `RunRepeatingCharges` leaves the charge out).
    **Fixed:** no billing date after the stop date, for every frequency; the stop date itself is still billed. The partial month that a monthly charge gets after its stop date when billing cycle days are used stays a rule of the monthly
    ones. In the API, whose run posts these charges: the same.
89. `DI/Payments.cs`, `CreateTransferForTpProcs`, with `GetSplitsForVoid`, `GetNegativePaymentsRefund` and `Payments.Delete`: money that was paid ahead for planned work and is given back after the work is completed disappears from the
    balance. When the procedure is completed the prepayment's split is taken off it and keeps its hidden unearned type; a transfer takes the money out of that type and puts it on the procedure. A void, a refund or a delete of the
    **first** payment afterwards goes back to that hidden type, which the balance leaves out (`Ledgers.GetTransQueryString`). Example: $80 paid by card for a planned crown, the crown is completed, the card is voided. The patient has the
    $80 back, the account still says that the crown is paid, and -$80 stands in the hidden unearned money, where the question about a negative unearned amount doesn't look either. **Fixed** (owner, 2026-12-25: "The crown is owed again");
    the rule is below, under the owner's decisions of that day.
90. `F/FormPayment.cs`, `SavePaymentToDb`: "Apply to Recurring Charge", checked on a payment that was stored before, marked the payment without the row in `recurringcharge` that joins it to the card. The recurring charges' run knows a
    card's last payment by that row (`CreditCards.GetRecurringChargeList`), so it charged the card again for the same period. **Fixed** (`RecurringCharges.ApplyPayment`): the row is made whenever somebody checks the box, for the card
    that is chosen then, with the date that is chosen, and once for a payment and a card. Marked for another card, the first card's row is kept without its payment, as when a payment is deleted, or the first card would count as paid too.
    The mark taken off: the payment counts for no card, the row stays as a record, and the card is due again; that was so before. A payment that is marked already, and only saved, gets no row: its window can't know the card.
    Payments to look at: [port note](../port-notes/BUGS-LEDGER-2.md#afterwards-numbers-87-and-90). In the API: `savePayment` does the same for a stored payment that is sent with `CreditCardNum`, and an approval for a draft with it.
91. `PPE` 1136, `CalcPeriodsForFrequency`: a new dynamic plan whose first payment is dated in the past. The program makes charges only from the first period on or after today: the periods before it are never charged by themselves, and
    what they would have charged goes into later periods, so the plan ends later. The OpenPMS API was to make a charge for every past period at once, each on its own date, by the owner's rule for missed periods (2026-12-13), which was
    about a server that was down. Example: a monthly plan made today with a first payment exactly three months back gets one charge, today's, from the program, and would have got four from the API. **Not a fault of the program**
    (owner, 2026-12-25: "Only from today on"): a plan dated back is charged only from today on, as the program does; periods that a server missed because it was down are still charged. In the API: its run and its schedule for the
    window leave out the periods that were over when the plan was made, by the day its first link or charge was entered and not by the plan's date, which staff type.
92. `B/Misc/FamilyBalancer.cs` 105: a transfer enters its payment first and its splits after it. When the second fails, a payment of $0.00 without splits stays. No window calls this code any more: the run is the API's, which stores both in
    one transaction. **Fixed by the move.**
93. `B/Db Multi Table/PaymentEdit.cs`, `GetFauxEntriesForPayPlans`: the procedure of a payment plan is looked for among all account entries with its number. When it is deleted and an adjustment on it is left, the adjustment is found, and a payment window
    for the family broke off while it opened, for a dynamic plan. Only entries of procedures are looked at now, for both kinds of plans. The API has the same search and takes the adjustment for the work.
94. `B/Db Multi Table/Ledgers.cs`, `ComputeAging`: a guarantor who has another guarantor (A's guarantor is B, B's is C; old rows only, Database Maintenance's `PatientBadGuarantorWithAnotherGuarantor` repairs them). The three ways of aging differ:
    the run for all families stores A's balance on B; aging C's family, or a list without B, sets B to 0; aging B's family does not write B. So A's debt came and went with the last aging, and with it the line in Create List.
    **Corrected in the API only**, which serves aging already; the program's own queries run in tests only and stay as they are. In every way of aging:
    - Whoever is named as guarantor by somebody carries the sum of those who name them (B has A's, C has B's and C's), everybody else 0; each patient's rows count once. Aging one family writes its guarantor's row and sets to 0 only those
      nobody names.
    - **Intended difference:** a statement or charge for B would go by B's own guarantor, so by C's account. The runs (Create List, dunning messages, finance charges, late charges) leave out B alone until the repair, say so in their result,
      and one alert names the patients and the repair; it clears itself. C's family is billed as always, and a statement a person makes for one patient is as before.
95. `DI/DatabaseMaintenances.cs`, `PatientBadGuarantor` and `PatientBadGuarantorWithAnotherGuarantor`: the Fix gave patients their right guarantor and left the balances of the accounts as they were until the next aging. **Fixed in the API**:
    its Fix ages the accounts concerned right after. The area is served already, so the program's own Fix stays as it is.
99. `B/Db Multi Table/Ledgers.cs`, `ComputeAging`: a patient's own balance (`patient.EstBalance`) is not written with the aging, only when somebody opens the account. **Fixed in the API** (`updateAccountAging`, `updateFamiliesAging`): stored
    with the family's figures, as the sum of the patient's rows. Aging is served already, so the program stays as it is.

What a dynamic payment plan takes off the account is exactly what it charges, 2026-12-27. The plan's amounts are in `B/Db Multi Table/PayPlanProductionEntry.cs`; the aging, the Account and the reports each had a query of their own for
them, and these had drifted apart. All of them use one query now, `PayPlanProductionEntry.GetAmountsQuery`, beside the plan's own calculation. In the API: the same, by the same numbers.
96. `B/Db Multi Table/Ledgers.cs`, `GetTransQueryString`, and `AccountModules.cs`, `GetDynamicPayPlanCreditsString` (payment plans version 2 or 3): a payment that a patient of **another family** made outside the plan on a procedure or an
    adjustment of the plan, one without an amount of its own, counted in what the plan charges and in the aging of all families, but not in the aging of one family, in the Account and on statements. Example: 100.00, of which another family
    paid 40.00: the plan charges 60.00, but the account was credited 100.00, and the family's stored balance went up and down by 40.00 with the last aging. **Fixed:** everyone's payments on the item count everywhere, 60.00 in the example.
    They are looked up for each item of the plans concerned, so no table is read as a whole, for one family or for all. In the Account the adjustments and the insurance of an item count in the same way: a plan whose guarantor and patient
    are in different families had them left out on the guarantor's side. **Kept:** Edit Payment suggests splits from the family's own payments, on a plan or not. Seven more differences between the charges and the credit, each **fixed**:
    - **a. A typed-over estimate:** the credit took off `InsEstTotalOverride`, the plan `InsPayEst` (`ClaimProcs.GetPatPortion`). Example: 100.00 with an override of 50.00 on an estimate whose `InsPayEst` is 30.00 on the claim: the plan
      charges 70.00, the credit was 50.00, and is 70.00.
    - **b. A capitation claim** (`CapClaim`) was an estimate for the credit and is a payment for the plan. Example: 100.00 with 20.00 paid: the plan charges 80.00, the credit was 100.00, and is 80.00.
    - **c. A procedure without units** counts as one unit for the plan. Example: a fee of 100.00 and 0 units: the plan charges 100.00, the credit was 0.00, and is 100.00. Its fee counts the same way: number 100.
    - **d. Completed work with a date to come:** the aging of one family left its credit out while the balance had its fee, the aging of all had both. Example: 100.00 dated in five days, on a plan: 100.00 too much after the family's own
      aging. Both have both now, by the rule that `BalTotal` holds later entries too; as of a day in the past (`isHistoric`) neither counts, for one family as for all.
    - **e. The Payment Plans report** (`RpPayPlan`) added a procedure up once for each adjustment that its payments name, and counted other providers' adjustments on it. Example: 100.00 with one payment of 10.00 and another of 10.00 that
      also names an adjustment: a principal of 180.00 instead of 80.00. Its
      principal for planned work didn't have the sales tax that the plan adds when it is calculated automatically: 140.00 instead of 147.00 for 100.00 with a discount of 10.00 and 7 % tax, and other work with an amount of 50.00 on the plan.
      Once the work is completed, the tax is an adjustment of the provider that the settings name for it, and a plan counts the adjustments of the work's own provider: 147.00 still when that is the same provider, else 140.00, and the 7.00 is on the account beside the plan.
    - **f. The service date view of a family** looked only at the payments, insurance and adjustments of the family's head, and had a credit for work that is not completed yet. Example: 100.00 of a child, of which the child's own account paid
      40.00: a credit of 100.00 instead of 60.00.
    - **g. A plan that is gone** from the database (damaged data) charges nothing, but an adjustment that was on it was still credited in the aging, not in the Account. Example: 100.00: the aging said 0.00, the Account 100.00. Both say 100.00.
      Patient Portion Uncollected counted its procedures as on a plan; it doesn't any more. Database Maintenance finds and deletes what is left of such a plan (`PayPlanLinkWithInvalidPayPlanNum`).
97. The same queries, and `RpCustomAging`, `RpPayPlan`, `RpDPPOvercharged`: for an **adjustment** the plan's charges take off only what was paid on it up to the day it was put on the plan (`paysplit.DatePay<=payplanlink.SecDateTEntry`, a
    payment of the same day counts), the credit took off later payments too. Example: 100.00 goes on the plan, then 10.00 is paid on it outside the plan: charges 100.00, credit 90.00. Once the plan is paid, the patient has paid 110.00
    and the balance said 0.00. **Fixed:** the credit has the same limit, and the balance is 10.00 in the patient's favor. For a procedure every payment counts on both sides, as before. And a payment counts as one on the plan when it has the
    plan (`PayPlanNum`) or one of its charges (`PayPlanChargeNum`); the queries looked at the plan only. Overcharged Payment Plans took such a plan for overcharged by 10.00: number 101.
98. `RpServiceDateView` counted a procedure's adjustments of any provider and clinic in the plan's credit; the plan and the Account count those of the same patient, provider and clinic. Example: 100.00 with a
    discount of 7.00 by another provider: the plan charges 100.00, the view had a credit of 93.00. **Fixed:** the view has the plan's own query. The view's column of what is credited to a procedure (`ProcCredits`)
    goes on counting every adjustment on the procedure: each has a line of its own there.
100. `Ledgers.cs`, `GetTransQueryString`, `RpCustomAging`, `RpServiceDateView`, `Patients.GetPaymentStartingBalances` and `Procedures.GetRemainingProcsForFamilies` counted the **fee** of a procedure with 0 units as 0.00, the Account and a payment plan count at least one unit. Example,
    version 2: a fee of 100.00 with 0 units on a plan that has charged it all: with the credit corrected alone (96c) the aging says 0.00, though 100.00 are owed. **Fixed:** the fee counts at least one unit in every balance. A family without a
    plan that has such a procedure gets the balance that its account shows already. 0 units is damaged data: Edit Procedure refuses it (`Procedures.IsQuantityValid`), and Database Maintenance finds and corrects it
    (`ProcedurelogUnitQtyZero`). The production reports are as they were; `RpReceivablesBreakdown` counts one unit too, since its balance is to be the aging's.
101. `RpDPPOvercharged` and `DI/PayPlans.cs`, `GetOverChargedPayPlans` (the warning in a plan's window and in the Account) worked out for themselves what a plan was to charge, without the limits of 97 and 98 and without a planned
    procedure's discount and sales tax. The report's **Fix** writes charges, so it would have taken back what a plan had charged rightly. Example: an adjustment of 100.00 on a plan that has charged it, then 10.00 paid on the adjustment itself:
    overcharged by 10.00, and Fix wrote a charge of -10.00. **Fixed:** both use the plan's own calculation (`PayPlanProductionEntry.GetProductionForLinks`): a plan that charged by its own rule isn't in the report, and Fix changes nothing in it.
    The warning also counted another plan's charges for the same procedure; it counts the plan's own. An item that is no longer in the database, but has an amount of its own on the plan, counts for nothing everywhere: the plan charges
    nothing more for it. The report counted that amount. Example: 110.00 charged for work of 100.00, and an adjustment that is gone with 50.00 on the plan: the report didn't list the plan, though the warning came. It lists the 10.00.
102. `RpServiceDateView` had no row for the **write-off of a capitation claim** (status CapClaim), and `Procedures.GetRemainingProcsForFamilies` (what Unearned Income can use money for) left out its write-off and its payment. Example: work
    of 100.00, a capitation claim paid 20.00 and wrote off 15.00: the aging says 65.00, the view said 80.00, and 100.00 were left for Unearned Income. **Fixed:** both count it; in the view it is an actual write-off, not an estimate.
103. `RpServiceDateView` put a plan's money on the **wrong person**. **Fixed:** as in the aging and in the Account.
    - **a. The credit of a dynamic plan** was on the plan's patient, and in the view of whoever was the plan's guarantor. It is on the patient whose work it is. Example: a child's work of 100.00 on a plan that somebody of another family answers
      for: the credit of 100.00 is in the child's family only. A plan with the work of two members is divided by the work.
    - **b. The charges**, in version 2, were on the plan's patient. They are on the charge's guarantor, who pays them. Example: 30.00 of that plan are due: 0.00 for the child's family and 30.00 for the guarantor's; the view had them the other way
      round. The credits of plans that are not dynamic stay on the plan's patient.
    - **c. The Account and statements** (`GetDynamicPayPlanCreditsString`) had the credit on the plan's patient, and in the family of its guarantor too. Example: a child's work of 100.00 on that plan, 30.00 due: the aging of the guarantor's family
      says 30.00; its Account of the whole family and an intermingled statement ended at -70.00, while the child's family had the credit as well. **Fixed:** the credit is on the patient whose work it is, in that family only, as in the aging,
      whichever plan it is on. So a plan with the work of two members is divided by the work here too: with 100.00 of the child and 50.00 of the head, the child stood at -50.00 and the head at 50.00, though all is on the plan. An adjustment
      that is no longer in the database takes nothing off (101).
    - **d. The stored credits of plans that are not dynamic**, in the Account and on statements (`AccountModules`), went to whoever the credit's row names as guarantor. The program writes the plan's patient there; rows of
      other programs can have the plan's guarantor. Example: the plan of c with such a credit of 100.00: the aging, the aging report and the view are right, but the Account and statements of the guarantor's family ended at -70.00 (version 3: -100.00), while
      the child's family had the credit as well, under the other's number. **Fixed:** a credit is the patient's and a charge the guarantor's, whatever the row's other person is. Insurance plans as before.
    - **e. A statement of a super family** has a part for each family. In version 2 a charge of a plan between two of its families was in both. Example: the plan of c, both families in one super family: the parts said 30.00 and
      30.00, the aging 0.00 and 30.00. **Fixed:** it is in the guarantor's part only; a guarantor's family that is not billed with the super family has the charge on its own statement. The invoice of a super family is one part and has the charges of all, as before.
104. `Procedures.GetRemainingProcsForFamilies` left out **payments of another family** on the family's work. Example: work of 100.00, a grandparent with an account of their own paid 40.00 of it: 100.00 were left for Unearned Income. **Fixed:**
    every payment on the work counts, read from the family's procedures: 60.00. The adjustments and the insurance's payments in the same query are always those of the procedure's own patient, so nothing changes there.

`RpReceivablesBreakdown` uses the Account's query, so 96 to 98 and 100 hold there too. Two faults of its own are corrected with them: `TablePayPlanCreditDynamic` had one row for each day without a sum, so the
other credits of the day were lost, and it and `TableCharge` counted planned work on a dynamic plan. Example: two procedures of 100.00 of one day on two plans: the credit was 100.00, and is 200.00.

105. `RpCustomAging`, `GetPayPlanAgingQuery`, put the **credits of plans that are not dynamic** on the plan's guarantor. Example: a plan of 100.00 for a child, whose plan's guarantor is in another family, 30.00
    due: the report took 100.00 off the guarantor's family, the aging takes it off the child's. **Fixed:** the credit is on the plan's patient, the charge on the guarantor; insurance plans as before.
106. `RpCustomAging`, `GetWriteoffEstAgingQuery`, took **claims received after the day** as estimates, though `GetWriteoffAgingQuery` has them too by the date of the procedure ("by procedure date", "by claim
    date"). Example: a write-off of 15.00, both boxes ticked: 30.00. **Fixed:** with Writeoffs ticked the estimates are only of claims that are not received; alone as before. Both took any one of a claim line's
    snapshots; the first counts, as in Production and Income.
107. `RpCustomAging`: an account in **credit** was not found with Credits "include" or "only", unless credits were aged, since one of the four ages had to be other than 0. **Fixed:** with any balance only the
    total counts; over 30, 60 or 90 days the age still has to be there.
108. `Ledgers.GetTransQueryString`, with **aged write-offs** (Aging of A/R with that box ticked, and Insurance Aging), added up every snapshot of a claim line. Example: work of 100.00, a write-off of 15.00, snapshots
    of 20.00 and 12.00: 70.00 instead of 85.00. **Fixed:** the first counts (`ClaimSnapshots.GetSqlIsFirst`). The stored balances are never made with aged write-offs, so they don't change.

The owner decided on 2026-12-25:
88. `DI/RepeatCharges.cs`, `GetBillingDatesHelper`: a repeating charge set to Quarterly was billed every four months, counted from its start date. **Fixed** (owner, 2026-12-25: "Yes, every three"): every three months, counted from the
    patient's last charge.
    - **The last charge** is the latest completed procedure of that repeating charge (`procedurelog.RepeatChargeNum`), a manual one too, however long ago; the next dates are 3, 6, 9... months after its month, on the day of the start date (or
      the billing cycle day). Without a charge on or after the start date they are counted from the start date, so staff who move the start date past the last charge begin again from there.
    - **Never twice, and no going back:** no date before the last charge or in its month is looked at. Of the dates after it, the run posts those that its own limit reaches (one month and 20 days back, or none with backdating off), as for
      every frequency: one at most, since they are three months apart. Example: last charge 2026-09-01, first run on 2026-12-28 or 2027-01-04: one charge, dated 2026-12-01, and the next on 2027-03-01. First run on 2027-01-21 or later:
      2026-12-01 is not charged any more, and the next is 2027-03-01. With 2027-01-01 charged by the old count: nothing for 2026-12-01, and the next is 2027-04-01.
    - Monthly and yearly charges, the stop date (number 87) and everything else are as before. No window or report shows a next date, and a saved card that pays for the charge goes by its own frequency and by the procedures that are there.
    - In the API, whose run posts these charges: the same, where the database has the row `RepeatChargeQuarterlyThreeMonths` in `forksetting`, which step 2026122520 writes; without the row it counts four, as before. So the API's new
      version can be installed before this release, and nothing changes for patients until both are there. The program always counts three and doesn't read the row.
89. (the fault is above) Money that was paid ahead with a hidden unearned type is given back after the work was completed. **Fixed** (owner, 2026-12-25: "The crown is owed again"; `PrepaymentsGivenBack`): with the void, the refund or the
    delete, the program writes an income transfer that takes the money off the work again and puts it back into the hidden type, so that this type is at what it was and the balance has the amount.
    - **Which work:** the automatic transfer that used the money (`CreateTransferForTpProcs`, or a missed visit's), of the same patient, provider and type and not older than the payment. When there are several: the one of the same amount
      first, then the work completed last. A part given back takes off that part.
    - **Not more than stands on the procedure.** What was moved on since comes off the patient's visible unearned money (the type for prepayments; with a provider only where the preference allows one), and so does the unused part of a
      missed visit.
    - **Its day** is the day of the void or the delete, or the refund's own date, with the clinic of the first transfer. That transfer is not touched, so an older month doesn't change. `paysplit.FSplitNum`, which nothing else fills in
      now, holds the split that each one takes back, so that nothing is taken back twice. Only a split of another payment counts: older versions linked the two splits of a transfer itself.
    - **The refund voided or deleted:** the same the other way round, as far as the hidden type has the money.
    - **Edit Payment:** a prepayment's split that is lowered, taken off or put on the work by hand does the same on the day it is saved, for the difference.
    - **Never refused** for a void or a refund that the card company has made. A delete, and a change in Edit Payment, ask today's lock date first.
    - **What staff read** before they delete, before Add Refund or Edit Payment is saved, and before a charge of the same window is voided: "This money was paid ahead for work that is completed: D2740 of 12/10/2026 will be owed again, $80.00."
      For a void or a refund made in the card company's own window it comes afterwards ("is owed again"). The Audit Trail has a line for each procedure, without names.
    - **Not concerned:** an office whose type for prepayments of planned work is shown on the account (the balance has the money already), a prepayment whose work isn't completed yet, and a void from the list of X-Web payments, whose
      payment has splits of its own, which the balance counts.
    - In the API: the same, as a step of the void, the refund, the delete and the save of a payment (item 34 of the [port note](../port-notes/MA-ROUTE-LEDGER.md#to-close-by-the-api)).

The owner decided on 2026-12-24:
75. `PPE` 1113 and 1217: a dynamic plan makes the charge of a period when it has none on that date. So a charge that staff deleted on the day it was dated was made again within the day, with the terms of that moment, and so was one whose date
    they changed: the plan then had both. **Fixed** (owner, 2026-12-24: "Stays deleted"), by period and not by item: the period gets a row in the program's own table `payplanperiodskipped` (step 2026122401,
    `db/migrations/2026122401_pay_plan_periods_skipped.sql`; `DI/PayPlanPeriodsSkipped.cs`), and from then on it counts like a period that has its charge, wherever that is asked: when today's charges are made, for the next period only, in
    the charges to come and in the plan's window. The amount stays owed, and the plan ends a period later.
    - **Written** (one row for a plan and date, however often) before a person's delete of a charge, and before a save that moves a charge to another date, for the date the charge had: from the dynamic plan's window, Payment Plan Charge
      Selection and the Account module. For dynamic plans only, never for a down payment. Not when a procedure is deleted, when production is taken off the plan, or when the plan is closed.
    - Deleting the plan deletes its rows, after the plan. **Add Charge** pays no attention to them and leaves them: it is how the charge comes back.
    - **Not a fault:** a charge moved onto another period's date and deleted there skips both periods, and one moved there and back again skips that other period, since each date had its charge and lost it.
    - In the API, from its next version on (until then a routed delete does not hold: item 15 of the [port note](../port-notes/MA-ROUTE-LEDGER.md#to-close-by-the-api)): `deletePayPlanCharges` and an `updatePayPlanCharge` that changes the date write the row before, `issueDynamicPayPlanCharges`, `listProjectedPayPlanCharges` and `createPayPlanCharge` with `Next` read it, and
      `deletePayPlan` deletes the plan's.
    - While the API can't read the table (a missing right, an older database), its nightly run charges no plan at all and raises one alert (`payment_plans_not_charged`): a charge that staff deleted must not come back.
    - **Missed periods** (catching up after downtime is the API's alone; the program only makes periods that are not before today): they begin after the latest of the plan's stored charges, down payments left out, and of its
      skipped periods. A row stands where a charge stood, and that charge had moved the start already: deleting or moving it must not bring an older period back. What was not charged stays owed and goes into later periods.

Looked at and not a bug: a fifth weekday treated as the fourth; the spelling "Amout" (a message, for the texts' own pass).

## 10. Questions for the owner

All are answered, each as recommended, and built in the program ([ANS-LEDGER](../port-notes/ANS-LEDGER.md)) as far as it goes without the attempts (owner, 2026-12-23; [owner-questions.md](../decisions/owner-questions.md#card-payments-time-cards-accounting-and-screenings-2026-12-23)).

1. **The date of a void.** (What follows: aging and reports of past days don't change any more; today's aging is the same with either day, as it doesn't look at a payment's day; the void is among the
   payments of today's deposit; it can be made when the payment's day is locked. Where the payment has an accounting transaction, the void makes the opposite one; owner, 2026-12-23: "Yes, make it"; 4.2,
   (d).) A card payment voided on a later day gets a negative payment with the **original's** date for X-Charge, Global Payments, PayConnect and PaySimple, and
   today's for X-Web. The original's date changes a month that may be closed and skips the lock date. *Recommendation:* today, for all.
2. **An approved card is recorded at once,** as soon as the processor answers, and not when staff press OK; Cancel then voids it as an entry of its own. CareCredit payments
   appear when CareCredit says they are complete, not before. *Recommendation:* yes: it is what closes the gap in 4.2.
3. **Declined cards.** Today a declined card saved with OK leaves a payment of 0 on the account. *Recommendation:* keep the attempt in the list of card transactions, not a
   payment on the account.
4. **Who may do it.** Saved cards (delete, move, recurring settings), repeating charges, installment plans and Delete Pending ask for no permission today. *Recommendation:*
   leave them open to whoever has the Account module, and log all of them; Delete Pending needs Payment Create.
5. **Who settles a card transaction in doubt.** *Recommendation:* Payment Create, as for the payment itself.
6. **The same amount twice in a day.** Should the program ask before a card is charged an amount it was already charged today, for every card company, as it does for Global Payments V2? *Recommendation:* yes,
   one question, never a refusal. Answered 2026-12-24: "Yes, always ask" (4.2; built with [BUGS-LEDGER-2](../port-notes/BUGS-LEDGER-2.md)).

Open already in [owner-questions.md](../decisions/owner-questions.md) and not asked again: B-PAY 3 and 4 (which plans a split may join), B-ACCT 5 (sales tax), M2-ADJ 1, 2 and 4
(percentages). The API copies today's behaviour in each.

## 11. Tests to keep or add

- **Keep:** the program's allocation, transfer, plan, deposit and card tests: `tests/M2PAYWTests` (income transfer, limits), `tests/BPAYTests` (splits and plans),
  `tests/PayPlanTests`, `tests/M2ADJTests`, `tests/ODOPTSTests`, `tests/P262BillingTests`, `tests/VendorDirectTests` (each processor's lost answer), and Open Dental's own
  payment, plan and adjustment tests. The calculation stays in the program; the tests of row writers get a twin in the service before the program's go.
- **The same data for both engines:** a file of accounts (procedures, estimates, adjustments, splits, plans; clinics on and off; the three settings of 3.19) with the splits each
  engine must give, to the cent, run by the program's test and the service's. The seven examples of 3.19 are its first cases.
- **Card attempts,** for each processor with a fake one: approved, declined, no answer, an answer that can't be read, the program ended before sending, after sending, after the
  answer; the same result twice; a result after `NotCharged`; a void and a refund of each; less approved than asked; an insurer's card. After every one: how many payments, how
  many charges at the fake processor, what staff see.
- **Every operation stopped after each of its writes** and sent again with the same key: the same rows as without the stop, nothing twice.
- **Refusals:** each message of section 4 word for word; lock date, days, administrators, plans outside the lock; two dates of a changed payment.
- **Concurrency:** Save against a recurring charge of the same card, against the nightly plan charges, two windows on one payment, two deposits taking the same payment.
- **Lists:** `Splits`, `Charges`, `Links`, `PayNums` missing or null refused; empty only where section 4 allows it.
- **Bugs:** one test for each number of section 9 that fails without its fix.
- **No names or tokens** in the log, events, alerts' stored text and the attempt's answer.
