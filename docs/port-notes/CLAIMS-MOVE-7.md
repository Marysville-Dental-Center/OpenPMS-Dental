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
- The security logs of the claim's save, the payment windows and the claim procedure's save are the API's.
- `IsPartial` after the batch window's close was the API's (from the amounts) until the follow-up, which sends it (G21).

## Follow-up: the save's columns, Recalculate, the deposit and the tracking status (G20, G21, G24, OpenPMS-Dental-API 2bbb8e5)

- **The save** (G20): `saveClaimEdit` takes `CorrectionType`, `ClaimIdentifier`, `OrigRefNum` (the window's number, as
  `PayerClaimNumbers.GetForEditClaimSave` makes it), `AttachedImages` and `AttachedModels` beside the claim, so the refusal that named them
  is removed. **A correction to CLAIMS-MOVE-7:** Edit Claim's OK save does not run `Claims.CalculateAndUpdate` (`ClaimEdit.UpdateClaim` does
  not); only the Recalculate button and the next insurance's claims after a received claim send `Recalculate` true. The button keeps the
  program's dropped-plan check, and the API refuses a dropped plan in the same words.
- **The deposit and the payment** (G21): `updateClaimPayment` takes `DepositNum` on every save. Edit Deposit's save goes through
  `ClaimPaymentsRouted.Update`; the deposit's delete and its detach set `DepositNum` 0 through `ClaimPaymentsRouted.DetachFromDeposit`
  (`Deposits.Delete`, `Deposits.DetachFromDeposit`; the customers' payments stay the program's). The batch window's close sends `IsPartial`
  false, which the API accepts only when the amount equals the attached total; other saves leave it to the API. A changed `CheckDate` moves
  the attached rows' `DateCP` (transfers excepted) and the security log is the window's, both the API's; the API works out `isDepNew`.
- **A tracking entry's status** (G24): `updateClaimTracking` with `TrackingDefNum` sets the claim's `CustomTracking`, so the refusal is
  removed and the claim in memory takes the status as the window sets it.
- **Deviation:** the API writes `InsPayEdit` for each payment a deposit saves or detaches; the program's deposit window writes none.
- **Tests:** `ClaimsEditApiTests` (+3, one replaced: the five columns beside the claim and `Recalculate` only when asked; a dropped plan in
  the program's words; the deposit on every update and `IsPartial` only when set; the detach of the payments still on the deposit; the
  tracking entry's status sent).

## Not done here (refused with the switch true, the gap's number in the message)

- Gap G22 (answered in 2bbb8e5): Edit Claim's Finalize Payment (Batch, This Claim Only) and Unfinalized Insurance Payments' Create Check
  through `createClaimPaymentBatch` with `FinalizeClaimNum` and `ThisClaimOnly`.
- Gap G23 (answered in 2bbb8e5): Edit Claim's By Total, By Procedure, Supplemental and Pay in Place through `receiveClaimPayment`.
- Pieces 8 (the estimate preview and G13's arguments) and 9 (merges, maintenance, the other writers), and the ERA claim payment window
  (CLAIMS-MOVE-6, G18), are the next tracks' work.
