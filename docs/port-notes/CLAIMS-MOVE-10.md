# CLAIMS-MOVE-10: the close audit's holes (program part)

The design: [claims-move-program.md](../specs/claims-move-program.md), sections 1, 4.1, 4.3, 4.6 and 8 (G28 to G30, and the open E5, E6
and E8). An audit of every write to the claims area's tables, at 285ceec59, found eleven writers (E1 to E11) that still wrote with the
claims switch true. The operations are in the client pinned at OpenPMS-Dental-API 66adf61.

## Done

With the claims switch true:

- **Edit Claim's Delete (E1)** goes through `deleteClaimWithProcedures` (its ETag from `getClaim`), which puts the procedures back to
  estimates or removes them as `ClaimL.DeleteClaimHelper` does, detaches the ERAs and writes the `ClaimDelete` log. The window's own checks
  and questions run first, as before; a preauthorization's EOBs are deleted by the API with the claim, after everything that can refuse the
  delete (`ClaimsLeftoversRouted.AreEobsDeletedWithClaim`; the program deleted them first, and they were gone when the claim's delete was
  refused), and so with Send Claims' Delete (CLAIMS-MOVE-5). A refusal is
  shown in the API's words and the window stays open. When the answer to the delete gets lost (`Status` 0, or `IsEarlierTryLost`) and the claim
  is gone, the delete was done: the window closes as after any delete, and doesn't say that somebody else did it.
- **A preauthorization's rows set back to Preauth (E7)** by the claim's check (`ClaimL.ClaimIsValid`, before OK, Save, Send and the other
  buttons) go through `updateClaimProc` (`Status` only, each row's ETag from `getClaimProc`); the rows are then set in memory and the
  message is shown, as before.
- **Overpaid/Underpaid (E2)**, from Edit Claim and from an overpayment row's Claim Procedure window: the pending rows the window clears
  through `deleteClaimProc`, the ones it changes and the new ones through `setPendingSupplementalClaimProc` (`InsOverpay` or `InsUnderpay`;
  a new one on its payment row), in the program's order (delete, change, new). **To Supplemental** through `setPendingSupplementalClaimProc`
  with `ToSupplemental` on each pending row.
- **A new claim's incomplete procedures (E9)** (Edit Claim's first showing): reachable only when a procedure's status changes between the
  list and the claim (the Account and Procedures Not Billed list completed procedures; `createClaimsFromProcedures` does not say it refuses
  others), so it is routed: each row through `deleteClaimProc`; when they are every procedure of the claim, the claim through
  `cancelNewClaim`.
- **The Insurance Plan window's adjustments (E3):** a Delete goes through `deleteClaimProc`; the insurance edit log stays the program's.
  Add and an edit's save are refused, naming **G28**: `adjustInsuranceBenefits` sets the benefit year's totals (it subtracts the
  practice's own claims and makes the year's adjustment rows one) and `updateClaimProc` refuses adjustment rows, so neither writes the row
  as Edit Insurance Adjustment does.
- **The Treatment Plan module's save of the active plan's estimates (E4)** (`ClaimProcs.Synch` in `GetActiveTpPlanTpRows`, on every
  showing of the active plan dated today and on a treatment plan sheet). Decided from the code: the save is **not a cache**. It writes the
  estimates the plan's loop computed, each procedure counting the pending benefits of those before it in the plan's order, and the Account,
  the Chart, Edit Procedure and the claims read them afterwards. So the API recomputes and writes them with the same arguments
  (`recomputeClaimEstimates`: the plan's procedures in its order, the Canadian labs left to their parents, `Cumulative`, `History`), and the
  module's list is left as `Synch` leaves it: the values shown stay the preview's, a new row takes the number of the row the API wrote, a
  row marked `DoDelete` leaves the list (`ClaimEstimatesRouted.SaveTreatPlanEstimates`).
- **Report import (E11):** the program imports no reports at all, on any clearinghouse row: the API's report import and ERA posting own
  them (CH-AUTO, design 4.6). `Clearinghouses.RetrieveAndImport`, the report timer (`RetrieveReportsAutomatic`) and the OpenPMS API
  connection's retrieval (Get Reports and the event stream) stop before they retrieve or read a folder; **Get Reports** says "The OpenPMS
  API imports this clearinghouse's reports itself." (CH-AUTO-1's words). Guarded by the claims switch itself, not only by the API's
  `ReportImport` and `EraPosting` features; also when the API served the area in this sign-in and does not answer.
- **Eligibility (E10):** with the CH-API connection the program builds the 270 (taking `clearinghouse.LastBatchNumber`) and writes the
  270's and 271's `etrans` and message texts itself; the transport is `requestClearinghouseEligibility`, which takes the program's 270. No
  pinned operation makes and records the 270 for the program, so **an eligibility request from Open PMS is refused** before anything is
  written (`x270Controller.RequestBenefits`, also the batch insurance verification's path), naming **G29**; the API's insurance check asks
  the payers by itself. The 270 window's **Delete** is refused the same way; its **note** goes through `updateEtransNote` (ETag from
  `getEtrans`); its **Print** of an earlier ClaimConnect request prints the request, as for the other connections, without fetching
  ClaimConnect's benefits page (which writes an `etrans`). `OpenPmsApiClearinghouse.AttachLate271` is reached only through the report
  retrieval, which no longer runs.
- The switch adds `updateClaimProc` and `setPendingSupplementalClaimProc` to the operations it requires.
- **Tests:** `OpenPmsApiTests.ClaimsLeftoversApiTests` (+20: each writer's operations, bodies, ETags, order and refusals; the switch both
  ways for the reports and the 270's note; eligibility refused before any read); `ClaimsAreaSwitchTests` (the count).

## Deviations

- **Permissions** (settled in [CLAIMS-MOVE-11](CLAIMS-MOVE-11.md)): each call now names its case (`Context`), and the API checks the
  permission the program checks there: none for an insurance adjustment's Delete; `ClaimView`, the permission Edit Claim is opened with,
  for the preauthorization's status repair, Overpaid/Underpaid and a new claim's incomplete procedures; Edit Claim's own rule for a
  preauthorization's Delete (`EditClaim`, no `ClaimDelete`; stated in [CLAIMS-MOVE-11](CLAIMS-MOVE-11.md)).
- **Overpaid/Underpaid on a row not received** (settled in CLAIMS-MOVE-11): the case `OverpaidUnderpaid` allows a pending row on any
  payment row, received or not, as the program. The remarks ("Ins Overpaid", "Ins Underpaid") are the API's, as the program writes them.
- **A new claim whose every procedure is incomplete** is taken back as Cancel takes it (`cancelNewClaim`: the claim deleted, its rows back
  to estimates), because `deleteClaimProc` keeps a claim's last procedure; the program leaves an empty claim.
- **The Treatment Plan's save:** a procedure on a scheduled appointment is estimated as of the appointment's date since CLAIMS-MOVE-11
  (G30). The sales tax estimate is the API's to save (section 7, as CLAIMS-MOVE-2).
- **Eligibility** and deleting an eligibility request go through the API since CLAIMS-MOVE-11 (G29); an earlier ClaimConnect request's
  benefits page is not fetched for Print.
- **Insurance adjustments** are added and changed through the API since CLAIMS-MOVE-11 (G28).

## Not done here

- **E5, E6 and E8** are built in [CLAIMS-MOVE-11](CLAIMS-MOVE-11.md): the secondary claims' fee update (`ClaimFeeForSecondary`), Set
  Complete's provider on the procedure's rows (`ClaimProcs.SetProvForProc`) and Edit Claim's Split's multi-visit update.
