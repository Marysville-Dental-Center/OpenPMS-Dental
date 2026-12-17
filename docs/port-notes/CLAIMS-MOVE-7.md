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
- `IsPartial` after the batch window's close is the API's (from the amounts), not set by the program (G21).

## Not done here (refused with the switch true, the gap's number in the message)

- Gap G20: a save that changes the correction type, the claim identifier, the payer's claim number or the attachment counts.
- Gap G21: Edit Deposit's link to a payment stays on the program's code; a payment's date change with claims attached is the API's rule.
- Gap G22: Edit Claim's Finalize Payment (Batch, This Claim Only) and Unfinalized Insurance Payments' Create Check.
- Gap G23: Edit Claim's By Total, By Procedure, Supplemental and Pay in Place.
- Gap G24: a tracking entry's edit that changes the claim's status.
- Pieces 8 (the estimate preview and G13's arguments) and 9 (merges, maintenance, the other writers), and CLAIMS-MOVE-6's second half
  with G14 to G19's answers, are the next tracks' work.
