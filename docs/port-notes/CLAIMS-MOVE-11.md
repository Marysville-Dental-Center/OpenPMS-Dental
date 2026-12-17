# CLAIMS-MOVE-11: the last gaps (program part)

The design: [claims-move-program.md](../specs/claims-move-program.md), sections 1, 4, 8 (G26 to G30, E5, E6, E8, G31) and 9 (the end
state). The operations are in the client pinned at OpenPMS-Dental-API 8d73825 (d903f6932), which answers the claims move's last gaps and
names the permission case (`Context`) of each caller. With this piece no writer of the claims area writes its tables directly with the
claims switch true, and none is refused for a missing operation.

## Done

With the claims switch true:

- **The medical EOB's paperwork flag and log (G26):** a medical EOB file picked by the program (after the ERA claim payment window's save,
  New Claim's later claims, Edit Claim's served prompt) is attached through `createClaimAttach` with `MedicalEob` true: the API puts `EoB`
  first in the claim's `AttachedFlags`, saves the claim and writes the `ClaimEdit` log "Medical EOB attached to the claim from {date}:
  {name}", as `ClaimAttaches.AttachFileToClaim` does. The question loop's texts and choices are the specification's.
- **Edit Procedure's Add Estimate (G27)** goes through `createClaimProcEstimate` with the window's procedure as it is (the typed fee
  among its values, as the program's capitation step reads the fee box) and `History` when the window was given a history list. The row is
  read back and opened in the Claim Procedure window as before, `IsNew` when the API made it now (`Created`); the plan's row the procedure
  had opens unchanged. The window's Cancel on a new row goes through `deleteClaimProc` with `Context` `AddEstimateCancel`. The API checks
  `InsWriteOffEdit` at the procedure's entry date, as the window does before (no difference).
- **Edit Insurance Adjustment (G28):** Add goes through `createInsuranceAdjustment` (the row's number set on the window's row, as
  `Insert` sets it), an edit's save through `updateClaimProc` with only `ProcDate`, `InsPayAmt` and `DedApplied`, the Delete through
  `deleteClaimProc` with `Context` `InsuranceAdjustment`. No permission, as the window checks none. The insurance edit log stays the
  program's, as before.
- **Eligibility (G29):** `x270Controller.RequestBenefits` (the Insurance Plan window's Request Benefits, the batch insurance
  verification) calls `requestEligibility` with the patient, plan, subscriber, the clinic whose clearinghouse settings apply and the
  window's unsaved group number, subscriber ID and carrier. The API takes the batch number and builds, sends and records the 270 and its
  answer; the program reads the 270 back with its answer attached (`AckEtrans.MessageText`, the 271's X12, which the batch insurance
  verification reads) and shows it as before (the 271 window, the benefit import). A pending answer or an error answer comes back as the
  program's `error`, a refusal (missing information, no default clearinghouse, a connection failure) as its `ApplicationException`, in the
  API's words. The Insurance Plan window's request runs off the UI thread with Cancel, as with the OpenPMS API connection; neither the
  program's transport nor the connection's runs. The 270 window's Delete goes through `deleteEligibilityRequest` (its ETag from `getEtrans`).
- **The recompute's procedure options (G30, E5, E6):** `recomputeClaimEstimates` takes `ProcedureOptions`. The Treatment Plan module's
  save sends a procedure on a scheduled appointment with its appointment's date (`EstimateDate`, from `TpEstimateDates`). The secondary
  claims' fee update (`ClaimFeeForSecondary.UpdateForProcFeeChange`, option `ClaimUpdateFeeForSecondary`) is the API's (`ProcFeeOld`): Edit
  Procedure's closing sends it in its recompute's call; Edit All Procedures in the recompute of a procedure whose date changed and the others
  in one call after the save; the appointment's provider and fee update in a call of its own; the program's update does not run. Set
  Complete sends the procedure's provider (`ProvNum`), which the API sets on every row of the procedure after the recompute; the program's
  `SetProvForProc` sets the rows in memory only.
- **Edit Claim's Split (E8):** the program's group loop (and its `updateMultiVisitClaims` calls) does not run with the switch true.
  Corrected in [CLAIMS-MOVE-12](CLAIMS-MOVE-12.md): the pinned specification did not yet say that `splitClaim` runs `UpdateGroupForProc`
  (8d73825 changed `splitEraClaim`); asked (S13), answered and built in [CLAIMS-MOVE-13](CLAIMS-MOVE-13.md).
- **Each caller's permission case (`Context`):** Edit Claim's Delete (`deleteClaimWithProcedures`, `EditClaim`: no `ClaimDelete` for a
  preauthorization, as the window), a preauthorization's status repair (`updateClaimProc`, `PreauthClaimCheck`: `ClaimView`, the permission
Edit Claim is opened with), Overpaid/Underpaid
  and To Supplemental (`deleteClaimProc` and `setPendingSupplementalClaimProc`, `OverpaidUnderpaid`: `ClaimView`, on any payment row,
  received or not), a new claim's incomplete procedures (`deleteClaimProc`, `NewClaimIncompleteProcedures`: `ClaimView`), an insurance
  adjustment's Delete (`InsuranceAdjustment`: none), Add Estimate's Cancel (`AddEstimateCancel`: `InsWriteOffEdit`).
- **Create Check** (Unfinalized Insurance Payments) sends `createClaimPaymentBatch` `Source` `UnfinalizedInsPay`, so its refusal names
  its own preference, as the program's.
- **The ERA claim payment window's save** leaves the overpaid procedures check, the total rows check and the EOB totals question to
  `receiveEraClaim` (`overpaid_procedures`, `era_eob_totals`, asked in the program's words), as Split Procs leaves its checks to
  `splitEraClaim`; each is asked once.
- **A merge's Retry:** when `reassignClaimReferences` fails (combine carriers, merge plans, providers and referrals, a plan's insurance
  history move, a subscriber's plan change or delete), the program asks "The OpenPMS API could not update the claims for this change.
  Retry?" (`ClaimsOutsideRouted.RunWithRetry`, its asker set at start-up). Yes calls again (the operation is safe to repeat); No leaves the
  claims with the old reference, logged with the IDs only; for a subscriber's delete No stops the delete, as the failure did before.
  Corrected in [CLAIMS-MOVE-12](CLAIMS-MOVE-12.md): Retry is offered only when the API did not answer or answered 5xx, 408 or 429, and the
  provider and referral merges and a subscriber's delete call the API before the program's own writes.
- The switch requires the four new operations (63).

## Deviations

- **Add Estimate** saves the row with the values `ComputeBaseEst` computes at once (the program kept them in memory until the Claim
  Procedure window's OK, and its Cancel deleted the row it had inserted); the window's loop list is not sent (the operation takes none).
- **The ERA claim payment window's save** checks the grid's values before the overpaid procedures (the program the other way round), as
  Split Procs already did.
- **A merge's Retry** is new: the program wrote the claims in the same database work and had nothing to retry. Retry is offered only when
  the API did not answer or answered 5xx, 408 or 429; any other refusal is shown in the API's words. The provider and referral merges and a
  subscriber's delete call the API before the program's own writes, so a failure leaves them as they were. After a plan merge, a carrier
  combine, a plan's insurance history move or a subscriber's plan change, the program's part is already written: No leaves the claims
  (and, for a carrier, their etrans) pointing at the old plan or carrier, which the program has already merged away, logged with the IDs
  only; fix them with a later merge or Database Maintenance. A carrier whose etrans were not moved is kept, not deleted
  ([CLAIMS-MOVE-12](CLAIMS-MOVE-12.md)).
- The medical EOB file picked is attached after the write (as recorded in [CLAIMS-MOVE-6](CLAIMS-MOVE-6.md)).

## Follow-up: the secondary claims' fee update alone (G31)

OpenPMS-Dental-API 08f70f0 answers G31 with **updateSecondaryClaimFees** (`Procedures` `ProcNum`, `ProcFeeOld`; answers
`SecondaryClaimNums`): `ClaimFeeForSecondary.UpdateForProcFeeChange` alone, under `ClaimUpdateFeeForSecondary`, with the ClaimEdit log
and no recompute. Where the program runs that update without a recompute (the appointment's provider and fee update,
`Procedures.SetProvidersInAppointment` and `UpdateProcsInApptHelper`; Edit All Procedures for a procedure whose date did not change),
`ClaimEstimatesRouted.UpdateSecondaryClaimsForFeeChange` now calls it, for the procedures whose fee changed only, in calls of at most
1000. The deviation "recomputes the procedures' estimates too" is gone. `ApiClaims.OperationIds` holds 64.

Tests: `ClaimsLastGapsApiTests` (the call carries only the changed fees; more than 1000 procedures go in calls of 1000) and the switch
test's count.

## Tests

`OpenPmsApiTests.ClaimsLastGapsApiTests` (new, 23: Add Estimate's body, row and `IsNew`, its refusal and its Cancel's case; an adjustment's
Add, edit and Delete; eligibility's body, answer, pending and error answers, refusal and Delete; the Treatment Plan's estimate dates; the
fee change options; options sent with a recompute; Set Complete's provider in memory; Edit Claim's Delete case; Create Check's source; a
merge's Retry, No, no asker, refusal and a subscriber's delete); `ClaimsLeftoversApiTests` (the cases of the status repair, the incomplete
procedures, Overpaid/Underpaid and To Supplemental; the two refusal tests removed); `ClaimEstimatesApiTests` (+1: Edit Procedure's fee
before in the recompute); `ClaimsMedicalEobApiTests` (the `MedicalEob` flag); `ClaimsAreaSwitchTests` (63). The switch false runs the
program's code, covered by the database suites as before.
