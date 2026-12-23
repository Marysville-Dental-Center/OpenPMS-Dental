# Port note: BUGS-LEDGER, the bugs of payments, payment plans and deposits

The bugs of [api-ledger.md](../specs/api-ledger.md), section 9: those found when the area was inventoried, and eight found while fixing them. Each is fixed once (owner, 2026-12-22: "avoid
fixing bugs twice, but they do need to be fixed in the end"): here, when it loses money or data or sits in a window or a calculation; in the API, when it is only in saving code the API's
operation replaces. Section 9 says for each what the program does now, or exactly what the API must do. Every bug below was shown on the code as it was before it was fixed: its test failed there
(37: the report's error stopped another test).

No schema change, no layout change. New texts are listed at the end.

## The rule for card charges

A charge whose result is not known is neither a payment nor a decline. The same for PayConnect, PaySimple, X-Charge and Global Payments V1 (V2 had it already):

- the amount stays in the payment window; the payment's note and an Audit Trail line (`CreditCardTerminal`) say the processor, the amount, the terminal (or the computer) and the order,
  invoice or reference number, never a card number, a token or the processor's message;
- staff are told to check with the processor before the card is run again;
- another charge in the same window, with any processor, is asked first: "The card may be charged twice. ...".

`CardChargeDoubt` (`OpenPmsDentalBusiness/VendorDirect/CardChargeDoubt.cs`) makes the texts; the windows set it. The gap that stays: when the program or the computer stops between the charge
and its answer, nothing is written. The attempt of api-ledger.md, 4.2, closes it, with the API.

## Fixed in the program

| Bug | What changed | Files | Test |
|---|---|---|---|
| 1 A PayConnect charge was not on the payment until Save | The payment is saved right after the charge | `FormPayment.cs` | `PayConnect_Charged_ThePaymentSaysSoBeforeSave` |
| 2 A charge whose status could not be read, or without an answer, counted as declined | An approval stays one; no answer is "not known" | `FormPayment.cs`, `FormPayConnect2.cs`, `CardChargeDoubt.cs` (new) | `PayConnect_ChargedButItsStatusCannotBeRead_IsAPaymentNotADecline`, `PayConnect_NoAnswer_IsNotADecline_LeavesATrace_AndASecondChargeIsAsked` |
| 3 PaySimple without an answer left no line | "Not known", with the order number | `FormPayment.cs`, `FormPaySimple.cs` | `PaySimple_NoAnswer_IsNotADecline_AndLeavesATrace`; control `PaySimple_Declined_StaysADecline` |
| 4 X-Charge and Global Payments V1's terminal without an answer: a line without amount | "Not known", with amount and terminal | `FormPayment.cs` | `XCharge_NoResultFile_LeavesATraceWithTheAmount`, `GlobalPaymentsV1Terminal_NoAnswer_LeavesATraceWithTheAmount` |
| 5 A payment deleted whose CareCredit purchase may be complete | It is kept and staff are told | `FormPayment.cs`, `FormPayment.CardCharges.cs` (new) | `CareCreditResultNotRead_ClosingKeepsThePayment` |
| 6 The transaction to void was read from the note, which staff can edit | Read from the processor's answer, kept in the window | `FormPayment.cs`, `CardChargeDoubt.cs` | `PayConnect_CancelAfterACharge_VoidsWhatWasCharged_NotWhatTheNoteSays` |
| 7 A void joined the deposit of the payment it voids; a void of part had the whole payment's splits | `DepositNum` 0; the splits add up to the void | `Payments.cs` | `AVoid_IsNotOnTheDepositOfThePaymentItVoids`, `AVoidOfPart_TakesTheSplitsDownWithIt` |
| 8 X-Charge's void of another amount stored the payment's amount | Stored with what was given back | `FormPayment.cs` | `XCharge_VoidOfAnotherAmount_IsThatAmount` |
| 9 Patients' names in payment lines of the Audit Trail | A reference to the patient | `Payments.cs`, `PaySplits.cs` | `PaymentLines_NameNobody` |
| 10 Card tokens in the Audit Trail and in `xwebresponse.PayNote` | "... changed."; the card's number in the database | `CreditCards.cs`, `XWebs.cs` | `CardLines_HoldNoToken` |
| 11 Print, then OK, inserted a plan's adjustments twice; a plan deleted by someone else still got them | Once each, after the check | `FormPayPlan.cs` | `OldPlan_PrintThenOk_AdjustsTheAccountOnce`, `OldPlan_DeletedByAnother_AdjustsNothing` |
| 12 Printing an unsaved dynamic plan stored its down payment | A print stores nothing | `PayPlanEdit.cs`, `FormPayPlanDynamic.cs` | `DynamicPlan_PrintBeforeSaving_StoresNoCharge` |
| 13 Removing production deleted charges with payments and other plans' charges | Only that production's charges on that plan, with a line | `PayPlanEdit.cs` | `DynamicPlan_RemovingProduction_KeepsPaidChargesAndOtherPlansCharges` |
| 14 X-Charge refused to delete a card and it was deleted here | It stays | `FormCreditCardEdit.cs`, `CardChargeDoubt.cs` | `XCharge_RefusesToDeleteTheCard_TheCardStays`; control `XCharge_NoLongerKnowsTheCard_TheCardIsDeleted` |
| 15 Late charges missed adjustments and part of a plan charge | Both counted | `PaymentEdit.cs` | `LateCharge_CountsAdjustmentsAndAWholePlanCharge` |
| 16 An insurance payment refused half-way made a second deposit | The next Save goes on with the first | `FormDepositEdit.cs`, `DepositPayments.cs` (new) | `Deposit_InsurancePaymentRefused_TheNextSaveIsTheSameDeposit` |
| 17 A deposit wrote whole payments back as they were when its window opened | `DepositNum` only; a changed amount stops the deposit before anything is written | `FormDepositEdit.cs`, `DepositPayments.cs`, `Payments.cs` (`AttachToDeposit`) | `Deposit_AttachesThePayment_AndKeepsWhatAnotherChanged`, `Deposit_ThePaymentsAmountChangedMeanwhile_NothingIsWritten` |
| 19 A recalculated plan had one payment too few when it had a down payment | The down payment is no payment | `PayPlanEdit.cs` | `OldPlan_Recalculated_TheDownPaymentIsNotOneOfThePayments` |
| 22 No line for overcharge offsets and for voids of stored payments | One each | `FormRpDPPOvercharged.cs`, `FormPayment.cs` | `OverchargedPlans_TheOffsetIsInTheAuditTrail`, `PayConnect_VoidOfAStoredPayment_IsInTheAuditTrail` |
| 23 A late charge's Transworld line had no adjustment number | Written after the adjustment | `Adjustments.cs` | `LateCharge_OfAGuarantorInCollections_TheTransworldLineNamesTheAdjustment` |
| 25 Fractions of a cent in increased interest | Rounded | `PayPlanEdit.cs` | `OldPlan_Recalculated_IncreasedInterestIsInCents` |
| 26 A dynamic plan read the wrong procedure's status after a procedure of it was gone | By the entry's own number | `PayPlanEdit.cs` | `DynamicPlan_ALinkToAProcedureThatIsGone_DoesNotShiftTheOthers` |
| 27 Two cards with the same last four digits and month were one | The year counts | `CreditCards.cs` | `SameLastFour_AnotherYear_IsAnotherCard` |
| 28 "Not authorized" at an adjustment of $0 that was then saved | No message | `FormAdjust.cs` | `AdjustmentOfZero_ByWhoMayCreateAdjustments_IsSavedWithoutAFalseRefusal` |
| 29 "Credit Card Added" twice | Once | `FormCreditCardManage.cs` | `XCharge_AddingACard_IsLoggedOnce` |
| 30 (new) X-Charge refused a void and the void payment was written all the same | The payment is kept, staff are told | `FormPayment.cs` | `XCharge_VoidRefused_WritesNoVoidPayment` |
| 31 (new) An X-Charge result file without a result counted as a charge | "Not known" | `FormPayment.cs` | `XCharge_AResultFileWithoutAResult_IsNotASuccess` |
| 32 (new) The void of a refund had the refund's sign | The opposite | `Payments.cs` | `AVoidOfARefund_TakesTheMoneyBack` |
| 33 (new) A new plan printed and cancelled left its adjustments | Deleted with it | `FormPayPlan.cs` | `OldPlan_NewPrintedThenCancelled_LeavesNoAdjustment` |
| 34 (new) A refund whose card refund was voided lost the refund payment and kept the void | Both stay | `ControlAccount.cs` | `CancelledRefund_TheVoidedRefundIsNotDeleted` |
| 35 (new) PayConnect's page had charged and the window could be closed without the charge | It stays open until Save | `FormPayConnect2.cs` | `PayConnect_TheFormHasCharged_TheWindowDoesNotCloseWithoutTakingIt` |
| 36 (new) Global Payments V1's web refund was a positive payment, and Cancel forgot it | Negative; Cancel asks and voids | `FormPayment.cs` | `GlobalPaymentsV1WebRefund_IsANegativePayment_AndCancelDoesNotForgetIt` |
| 37 (new) The report of overcharged plans failed for everyone when a plan's procedure was no longer in the database | It runs | `RpDPPOvercharged.cs` | `OverchargedPlans_AProcedureThatIsGone_DoesNotStopTheReport` |

The tests are in `tests/BPAYTests`: `CardChargeWindowTests.cs` (the payment windows, opened out of sight, against fake processors) and `LedgerBugsDbTests.cs`; `LedgerWindowRig.cs` opens a
window, answers its messages and runs its dialogs. No processor is contacted: PayConnect and PaySimple through their fake handlers, Global Payments V1 through `XWebs.Mock` and the new seam
`EdgeExpress.RCM.FuncDownloadForTests`, X-Charge by a stand-in program that writes the result file.

## Fixed in the API, not in the program

| Bug | What the API does (in full in section 9) |
|---|---|
| 4, for a stop between charge and answer | The attempt, stored before the charge |
| 18 Delete Adjustment reads the splits when its window opens | Reads them in its own transaction |
| 20 A stored payment changed to an income transfer without splits is deleted without a word | Refuses; the delete is an operation of its own |
| 21 The plan's rebalance is written before the payment | In one request, the payment first |
| 24 Splits keep the number of adjustments deleted with a procedure's completion | Cleared in the same transaction |

## Not a bug

None: each bug that was fixed showed itself on the old code.

## Left, for the owner

- What is stored already: card tokens in older Audit Trail lines (`securitylog`) and in `xwebresponse.PayNote`, patients' names in older payment lines. Nothing was counted or changed.
- The date of a void is still the original payment's (api-ledger.md, question 1).

## Tests run

Full build with analyzers, then: AccountingTests 26, BACCTTests 50, BAUDITTests 87, BINBTests 100 (7 skipped), BPAYTests 118, BPROCTests 117, BSHELLTests 91, FB2Tests 403
(2 skipped), FormatParityTests 21, LibWebTests 65, M2ADJTests 26, M2AUDITTests 28, M2CLAIMRCVTests 54, M2MISCTests 98, M2PAYWTests 33, M2RECURTests 55, M2SHELLTests 39,
MiddleTierMockTests 152, NoHqTests 147, ODOPTSTests 115, OpenPmsApiTests 1893 (24 skipped), P262BillingTests 54, P262ReportsTests 23, PayPlanTests 30 (1 skipped),
ReportTests 54, S3aM1Tests 68, StatementTests 15 (1 skipped), UiRefreshTests 476 (119 skipped), UnitTests 1722 (3 skipped), VendorDirectTests 876: all passed.

- VGPTests 77 of 78 in that run: `FormPayment_HasTheThreeHooks_AndTheButtonIsNeverShownUnconditionally` looks for the line that voids a PayConnect transaction, which now reads
  `cardTransactionToVoid.RefNum`. The test names the new line; run again, 78 of 78.
- ProjectFileTests 170 of 172 (1 skipped): `DirectWrites_AreExactlyThoseOfTheList_WhichOnlyGetsShorter` fails until `DirectWriters.tsv` has the table `payment` with 8 SQL writes instead of 7.
  The new one is `Payments.AttachToDeposit` (bug 17): one conditional statement in place of a whole-row write per payment.

## Proposed release-note lines

- **A card charge without an answer is no longer taken for a decline:** when PayConnect, PaySimple, X-Charge or Global Payments V1 gives no result, the amount stays on the payment, the note and the Audit
  Trail say the processor, the amount and the reference number, and the program asks before the card is run again in that window. An approved PayConnect charge is stored on the payment at once.
- **Closing a payment window after a card charge** voids the charge itself, whatever the note says; a void X-Charge refuses no longer makes a void payment, a void of another amount is stored with that
  amount, and a voided refund is no longer deducted twice. PayConnect's window can't be closed on a charge its page has made.
- **Voids stay out of old deposits:** a void or return of a payment that is deposited already goes on its own deposit, so the old one still adds up.
- **CareCredit:** a payment whose result could not be read is kept when its window is closed.
- **Deposits:** when an insurance payment is refused while a deposit is saved, saving again goes on with the same deposit instead of making a second one. A payment someone else changed or deleted
  meanwhile stops the deposit before it is stored, and saving a deposit no longer undoes changes others made to its payments.
- **Late charges count adjustments and whole payment plan charges:** with a 10% late charge, a statement with an adjustment of $40.00 and a plan charge of $35.00 ($30.00 principal, $5.00 interest) now
  gets $7.50; before, the adjustment and part of the plan charge were left out. Earlier late charges are adjustments too: check **Exclude existing late charges** to leave them out.
- **Recalculating a payment plan with a down payment** spreads what is left over the right number of payments: $1,000.00 in 10 payments with one paid leaves 9 of $100.00, not 8 of $112.50. Interest
  that a recalculation adds is in whole cents.
- **Payment plan printing:** printing before OK no longer adjusts the account twice, and printing an unsaved dynamic plan stores nothing. A new plan that is printed and then cancelled takes its
  adjustments with it.
- **Removing production from a dynamic plan** no longer deletes charges that are paid or belong to another plan, and is in the Audit Trail; a plan whose procedure was deleted no longer bills or holds back
  the other procedures by the wrong status.
- **Saved cards:** a card X-Charge refuses to delete stays; two cards with the same last four digits and month but another year are two cards.
- **Audit Trail:** card tokens and patients' names are no longer written in payment and card lines; offsets of overcharged plans and voids of stored payments are.
- **Overcharged Payment Plans report:** one plan whose procedure is no longer in the database doesn't stop it any more.
- **Adjustment of $0:** no "Not authorized" message for users who may create adjustments.

## New texts

- "(processor) gave no result for a card (sale) of $x, terminal t, (reference). It may or may not have gone through."; "Check with (processor) before you run the card again. If it went through, save this
  payment. If it did not, close this window without saving."; "The card may be charged twice. Did you check with (processor), and do you want to run a card again?"
- "X-Charge did not void this transaction, so the payment was kept. Void or refund it in X-Charge."
- "The payment form has charged the card. Click Save to put it on the payment."
- "n of these payments was changed or deleted by another user meanwhile. Nothing was saved. Click Refresh, check the deposit, and save again."; "The deposit was saved with n payment(s). Not on it: ...
  Save again to put them on this deposit, or clear them first."
