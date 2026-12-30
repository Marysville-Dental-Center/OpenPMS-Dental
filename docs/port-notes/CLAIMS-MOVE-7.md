# CLAIMS-MOVE-7: Edit Claim, the Claim Procedure window and the insurance payments through the OpenPMS API (program part)

The design: [claims-move-program.md](../specs/claims-move-program.md), sections 4.3 and 4.5, gaps C4 and G20 to G24 in section 8. The
operations: `saveClaimEdit`, `splitClaim`, `saveClaimProc`, `deleteClaimProc`, `createClaimPayment`, `updateClaimPayment`,
`deleteClaimPayment`, `attachClaimsToClaimPayment`, `detachClaimsFromClaimPayment`, `setClaimPaymentRowOrder`, `updateClaimTracking` and the
gets for their ETags (`getClaim`, `getClaimProc`, `getClaimPayment`, `getClaimTracking`), generated in the client (OpenPMS-Dental-API 158811d).

## Done

With the claims switch true, each writer calls its operation and leaves the window's lists as the program's own code leaves them; with it
false the program's code runs unchanged.

- **Edit Claim's save** (`UpdateClaim`: Save, OK, and each button that saves first) sends the claim's whole row, every attached image
  (with the kind chosen while the window was open), the value and condition codes and the claim procedures the window changed (Mark All
  Received, the clinic) to `saveClaimEdit` in one call, with the claim's ETag and the question loop. At OK on a new claim it sends `IsNew`,
  and the API logs "New claim created" (G14). A refused save is shown in the API's words and the window stays open; nothing after it runs.
- **Recalculate** and the **next insurance's claims** at OK save through `saveClaimEdit` (the API recomputes, gap G20).
- **Split** calls `splitClaim`; the new claim is read back and the moved claim procedures take its number, as `InsertSplitClaim` leaves them.
- **The Claim Procedure window**'s save calls `saveClaimProc` and its Delete `deleteClaimProc`, with the row's ETag; the blue book log and
  the procedure's no-bill flag stay the program's.
- **Insurance payments:** Edit Insurance Payment's save and the batch window's close and Delete go through `ClaimPaymentsRouted`
  (`createClaimPayment`, `updateClaimPayment`, `deleteClaimPayment`), which keeps the program's contract: a refusal is an
  `ApplicationException` in the API's words. The API writes the security log and the claim procedures' dates, so the windows write neither.
  Unfinalized Insurance Payments' Delete goes the same way.
- **The batch window's attach, detach and row order** route inside `ClaimProcs.AttachToPayment`, `DetachFromPayment` and `SetPaymentRow`
  (`attachClaimsToClaimPayment`, `detachClaimsFromClaimPayment`, `setClaimPaymentRowOrder`); the attached count is read back as the
  program counts it.
- **A tracking entry's edit** (gap C4) calls `updateClaimTracking` with the entry's ETag; the entry in memory takes the new values.
- The switch adds `getClaimProc`, `deleteClaimProc`, `getClaimPayment`, `createClaimPayment`, `updateClaimPayment`, `deleteClaimPayment`,
  `setClaimPaymentRowOrder`, `getClaimTracking` and `updateClaimTracking` to the operations it requires (42).
- **Tests:** `OpenPmsApiTests.ClaimsEditApiTests` (17: the save's body with a blank date as null, the kinds, the codes and the rows, the
  ETag; codes left out, `IsNew`; a G20 column refused before any call; the question asked and the request sent again; Cancel and a refusal;
  Split's read-back and refusal; `saveClaimProc` and `deleteClaimProc` with the ETag; payment insert, update and delete with the ETag, a
  gone payment quiet, refusals as the program's exception; the windows' log only while served; attach, its count and row, nothing attached;
  detach and row order; a tracking entry's edit), and the switch test's count.

## Deviations (recorded in the design)

- An attached image's kind is written at the save, with the claim, not when it is attached.
- The security logs of the claim's save, the payment windows and the claim procedure's save are the API's; the Claim Procedure window's
  entries for a payment entry's rows are the API's since [CLAIMS-MOVE-13](CLAIMS-MOVE-13.md) (S5), and Edit Claim's "Claim saved" entry
  since [CLAIMS-MOVE-12](CLAIMS-MOVE-12.md). Opened from the ERA claim payment window, the Claim Procedure window still writes its own.
- `IsPartial`: attaching and detaching a claim leave it, and the batch window's close finishes a partial payment (`ClaimPaymentsRouted.Finish`, G21), as in the program (closed by the API at `b716e25c`, 2026-12-25). The close sends
  `IsPartial` alone: Insurance Payment Create is enough then, also for a check with an old date, while any other change asks Insurance Payment Edit with its date. Sent whole, a payment whose note still had a card number of an earlier
  version came with another note, and was refused to whoever may only enter payments. The API writes the line of the close ("Insurance payment #n") with the save, and the window none
  (`ClaimPaymentsRouted.LogClosed`). A close that is refused leaves the payment partial, and the next one tries again.
- **A payment's save keeps its Idempotency-Key** until the API has answered it, as the ledger's saves do (`ApiClaims.SaveMoney`; [unfinished-ledger-saves.md](../specs/unfinished-ledger-saves.md#what-every-window-says)).
- **What closing the batch window says** (a bug, corrected on both ways): the Audit Trail had "Insurance payment #n" under Insurance Payment Edit at every close, also when the payment was only looked at, even by a user who
  may not edit one. The line now comes only when something was changed in the window: the payment, its claims, their order, its EOBs, or that it was finished. A new payment keeps its line under Insurance Payment Create.
- **Other lines of a save that are the API's too**, and are the program's only where it saves to the database itself: an attachment ID taken off a claim (`ClaimAttachmentSave.LogRemoved`), and a failed delivery set to
  Waiting to Send (`OpenPmsApiClaimDelivery.LogSendAgain`). `OpenPmsApiTests.ClaimSaveAuditLinesTests` (each line on either way), `ODOPTSTests.SixPermissionsTests` (closing the window).

## Follow-up: the save's columns, Recalculate, the deposit and the tracking status (G20, G21, G24, OpenPMS-Dental-API 2bbb8e5)

- **The save** (G20): `saveClaimEdit` takes `CorrectionType`, `ClaimIdentifier`, `OrigRefNum` (the window's number, as
  `PayerClaimNumbers.GetForEditClaimSave` makes it), `AttachedImages` and `AttachedModels` beside the claim, so the refusal that named them
  is removed. **A correction to CLAIMS-MOVE-7:** Edit Claim's OK save does not run `Claims.CalculateAndUpdate` (`ClaimEdit.UpdateClaim` does
  not); only the Recalculate button and the next insurance's claims after a received claim send `Recalculate` true. The button keeps the
  program's dropped-plan check, and the API refuses a dropped plan in the same words.
- **The deposit and the payment** (G21): `updateClaimPayment` takes `DepositNum` on every save. Edit Deposit's save goes through
  `ClaimPaymentsRouted.Update`; the deposit's delete and its detach set `DepositNum` 0 through `ClaimPaymentsRouted.DetachFromDeposit`
  (`Deposits.Delete`, `Deposits.DetachFromDeposit`; the customers' payments stay the program's). The batch window's close sends `IsPartial`
  false alone, which the API accepts only when the amount equals the attached total; other saves leave it to the API. A changed `CheckDate` moves
  the attached rows' `DateCP` (transfers excepted) and the security log is the window's, both the API's; the API works out `isDepNew`.
- **A tracking entry's status** (G24): `updateClaimTracking` with `TrackingDefNum` sets the claim's `CustomTracking`, so the refusal is
  removed and the claim in memory takes the status as the window sets it.
- **Deviation:** the API writes `InsPayEdit` for each payment a deposit saves or detaches; the program's deposit window writes none.
- **Tests:** `ClaimsEditApiTests` (+3, one replaced: the five columns beside the claim and `Recalculate` only when asked; a dropped plan in
  the program's words; the deposit on every update and `IsPartial` only when set; the detach of the payments still on the deposit; the
  tracking entry's status sent).

## Follow-up: Finalize Payment and Create Check (G22, OpenPMS-Dental-API 2bbb8e5)

- **Edit Claim's Batch and This Claim Only** (`FinalizePayment`): after the program's checks and the claim's save, `createClaimPaymentBatch`
  with `FinalizeClaimNum` (the claim) and, for This Claim Only, `ThisClaimOnly`: the API makes the partial payment as the program's insert
  does (today, the claim's clinic and carrier), attaches the outstanding rows as `ClaimProcs.AttachAllOutstandingToPayment` does and answers
  `CheckAmt`, their paid total. The payment is read back and the program's windows open on it (`FormFinalizePaymentHelper`).
- **Unfinalized Insurance Payments' Create Check**: the same with the report row's claim and its clinic (`ClinicNum`), every outstanding row.
- Nothing to attach, Batch Insurance only (`ClaimPaymentBatchOnly`) or no received payment: the API makes nothing and its words are shown.
- **The windows after it**: Edit Insurance Payment's and the batch window's saves were routed already (CLAIMS-MOVE-7, G21); a Cancel of
  either now deletes the payment through `deleteClaimPayment` (`ClaimPaymentsRouted.Delete`; before, `FormFinalizePaymentHelper` called the
  program's `ClaimPayments.Delete`, also after the ERA window's Batch, G17); the date finalized is `finalizeClaimPaymentDates` (G17).
- Create Check's refusal for nothing to attach named the preference in the API's words; closed in [CLAIMS-MOVE-11](CLAIMS-MOVE-11.md)
  (`Source` `UnfinalizedInsPay` names its own preference, as the program's two windows do).
- The switch adds `createClaimPaymentBatch` to the operations it requires (46).
- **Tests:** `OpenPmsApiTests.ClaimsPaymentApiTests` (+3: This Claim Only's and Batch's body and the payment read back with its amount;
  Create Check with the row's clinic; a refusal in the API's words); `ClaimsAreaSwitchTests` (46).

## Follow-up: the payment entry (G23, OpenPMS-Dental-API 2bbb8e5)

- **By Total, By Procedure (the preauthorization's estimates too), Supplemental and the payments typed into the grid** go through
  `receiveClaimPayment` with the claim's ETag (`getClaim`): `Mode` `ByTotal`, `ByProcedure`, `Supplemental` or `InPlace`, and the
  window's rows with their amounts, allowed amount, payment plan, pay tracking, remarks, status and estimate.
- **The rows the program inserts before its window** are made in memory with `ClaimProcNum` 0 and a key (`PaymentEntryNewRow` in the row's
  `TagOD`, kept by the windows' copies): By Total's total row (`NewRow` `Total`), Supplemental's rows (`ClaimsPaymentRouted.MakeSuppClaimProcs`,
  `ClaimProcs.CreateSuppClaimProcs` without its insert; `NewRow` `Supplemental` with the received row it follows, `FromClaimProcNum`),
  and Canada's labs' total row of Write Off Unpaid (`LabsTotal`). The Claim Procedure window edits them without its own save
  (`doSaveToDb` false); its Delete of such a row only marks it. A Cancel deletes nothing, as nothing was inserted.
- By Procedure's window and the preauthorization's write nothing themselves when served (`FormClaimPayTotal.IsServed`): their rows, the
  side effects of their Save (`ClaimPayEntry.SaveSideEffects`), the preauthorization's estimate overrides and audit, and the supplemental
  transfers' removal are the API's. An ortho auto row's zeroed payment goes through `saveClaimProc`, as before through `ClaimProcs.Update`.
- **Pay in Place** sends the rows received and the corrections that changed a payment, each with the `SecDateTEdit` it was typed on; the
  program's own check of the rows against the database stays before it.
- The program's checks before each window, the payment plan's choice and the window's own checks run as before; the questions the API asks
  (the insurance payment plan, the overpaid procedures, the allowed fees, the next insurance's claims with its print) go through
  `ClaimsApiQuestionL.Ask`.
- *Deviations:* the next insurance's question and recalculation come with the payment's write (the API's), not at Edit Claim's OK; Edit
  Claim's OK still recalculates the next insurance's claims as before (the same result twice). A typed payment another user changed
  between the program's own check and the write is refused in the API's words (`row_changed`), and the window keeps what was typed
  instead of reloading the claim.
- No operation is added to the switch (`receiveClaimPayment` was required already, 46).
- **Tests:** `OpenPmsApiTests.ClaimsPaymentApiTests` (+6: the supplemental rows as the program copies them; By Total's total row by key,
  the claim's ETag and a question answered; Supplemental's and By Procedure's rows; the preauthorization's estimates; Pay in Place's
  `SecDateTEdit` and `row_changed`; a cancelled question writes nothing).

## Not done here

- Pieces 8 (the estimate preview and G13's arguments) and 9 (merges, maintenance, the other writers) are the next tracks' work.
