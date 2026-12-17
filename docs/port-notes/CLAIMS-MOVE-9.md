# CLAIMS-MOVE-9: the claims area's writers outside the claim windows through the OpenPMS API (program part)

The design: [claims-move-program.md](../specs/claims-move-program.md), sections 4.1, 4.2, 4.5 and 4.8 (G4 to G8, G11, G12 and G27 in
section 8). The operations are in the client pinned at OpenPMS-Dental-API 66adf61: `reassignClaimReferences`, `deleteProcedureClaimProcs`,
`saveInsuranceHistoryClaimProcs`, `updateMultiVisitClaims`, `transferClaimsPayAsTotal`, `transferInsuranceOverpayments`,
`detachClaimProcsFromPayPlan`, `runClaimsMaintenanceCheck` and `createClaimsFromProcedures` with `Source` `OrthoAuto` or `RepeatCharge`.
The adapters are in `ApiClaims.Outside.cs`, the logic in `ClaimsOutsideRouted` and `ClaimsMaintenanceRouted` (`Logic/ClaimsOutsideRouted.cs`).

## Done

With the claims switch true (`ApiClaims.IsClaimsAreaServed`; false: the program's code, unchanged):

- **Merges and moves (G8).** Each writer does its own tables as before and leaves the area's to `reassignClaimReferences`, after them:
  merge plans (`InsPlans.ChangeReferences`, `Plan`), a subscriber's new plan (`InsSubs.SynchPlanNumsForNewPlan`, `SubscriberPlan`),
  Edit Insurance Plan's moved insurance history (`ClaimProcs.UpdatePlanNumForInsHist`, `InsHistPlan` with the patient), deleting a
  subscriber (`InsSubs.Delete`, `SubscriberDeleted`; a refusal in the program's words after "Not allowed to delete: "; Edit Insurance Plan's
  close then deletes nothing more), combining carriers (`Carriers.Combine`, `Carrier`, one call per carrier combined), merging providers
  (`Providers.Merge`, `Provider`; the count adds the API's `claim` and `claimproc` rows) and referrals (`Referrals.MergeReferrals`, `Referral`).
  The patient merge was already the API's (`mergePatients`, SP-STMT).
- **A deleted procedure's rows (G6).** `Procedures.Delete` (every caller) calls `deleteProcedureClaimProcs` with its `forceDelete` as `Force`
  after `ValidateDelete`; a refusal is thrown in the API's words as the program's check throws.
- **Insurance history (G7).** `ClaimProcs.InsertClaimProcForInsHist` (Edit Insurance History, `InsHistCategories`) calls
  `saveInsuranceHistoryClaimProcs` (`Inserted`); `UpdateClaimProcForInsHist` sets the rows in memory as before, then `DateChanged` once per
  procedure.
- **Multi-visit groups (G4).** `procmultivisit` stays the program's: it writes the group, then `updateMultiVisitClaims` with the group's
  procedures: `Grouped` (`ProcMultiVisits.CreateGroup`), `Changed` (`UpdateGroupForProc`, after a procedure's status change or delete; it
  returns the claims the API changed) and `Ungrouped` (Multi Visit Group's Ungroup).
- **Income transfers and the family balancer (G11).** `PaymentEdit.TransferClaimsPayAsTotal` calls `transferClaimsPayAsTotal` (the rows it
  made read back for the caller; the procedure codes refreshed when it made the `ZZZFIX` placeholder); `InsertInsOverpayResult` calls
  `transferInsuranceOverpayments` with the family's patient, the payment's date and type, and takes the numbers it answers into the result.
- **A payment plan's delete (G11).** `PayPlans.Delete` (an insurance payment plan) detaches its claim procedures through
  `detachClaimProcsFromPayPlan`; a refusal is the program's `ApplicationException`.
- **Database Maintenance (G12).** The Fix of each of the 34 claim checks calls `runClaimsMaintenanceCheck` (`Mode` `Fix`, the check's name,
  the patient for the checks that take one, `Verbose`) and returns the API's log, which the API writes to `dbmlog` as the program does; the
  Check runs stay the program's (they read). `DatesNoZeros` and `TablesWithClinicNumNegative` fix the other tables themselves and the area's
  (`ClaimsMaintenanceRouted.IsAreaTable`) through the API. A refusal is one log line naming the check.
- **Ortho Auto Claims and repeat charges (G5).** `Claims.CreateClaimForOrthoProc` calls `createClaimsFromProcedures` with `Source`
  `OrthoAuto`, the window's patient plan, plan, subscriber, relationship, banding date and months of treatment; a refusal counts the row as
  failed in the window. `RepeatCharges.AddClaimsHelper` calls it with `Source` `RepeatCharge` and the claim type it works out; the claims are
  read back.
- **Edit All Procedures' save** (CLAIMS-MOVE-8's leftover). The rows whose provider, clinic or date the save changes go through
  `saveClaimProc` after their procedure is saved; a date change recomputes the estimates through `recomputeClaimEstimates`, which saves them
  and makes the missing ones (the program's `InsertMany` and `UpdateMany` are not called).
- **Edit Procedure's Add Estimate** was refused with the switch true, naming G27 (below); built in [CLAIMS-MOVE-11](CLAIMS-MOVE-11.md).
- The switch adds the eight operations to the ones it requires (57).
- **Tests:** `OpenPmsApiTests.ClaimsOutsideApiTests` (+19: each kind's body and answer, the refusals in the program's words, insurance
  history in memory, multi-visit's empty group, Edit All Procedures' changed rows, the transfers' numbers, the maintenance fix and its
  refusal line, the area's tables, Ortho Auto Claims' request and refusal, repeat charges; not served: no call);
  `ClaimsAreaSwitchTests` (57).

## Deviations

- **Order on failure:** `Procedures.Delete`, a subscriber's delete, and the provider and referral merges call the API before their own
  writes, so a refusal leaves them as they were; the plan merge, carrier combine, insurance history move and a subscriber's plan change call
  it after their own tables, so a refusal there leaves the program's part done (see the merge's Retry, [CLAIMS-MOVE-11](CLAIMS-MOVE-11.md);
  corrected in [CLAIMS-MOVE-12](CLAIMS-MOVE-12.md)).
- **The family balancer's overpayments** are worked out again by the API from the database; the numbers it answers are taken by position.
- **Ortho Auto Claims** computes the estimates twice with the switch true (the window's own recompute, then `createClaimsFromProcedures`);
  a row whose claim type the window leaves empty is refused by the API and counted as failed.
- **Multi-visit's Changed** returns the claims the API changed, where the program returned every claim of the group's procedures.
- **Merge providers' count** leaves out the `etrans` rows the API changes; **Combine carriers** makes one call per carrier.
- **Database Maintenance's log** is the API's text (IDs only), not the program's per-row lines.

## Not done here (gaps)

- **G27, Edit Procedure's Add Estimate:** no operation makes one estimate row for a chosen plan and subscriber as `ClaimProcs.CreateEst`
  does (the capitation values, `ComputeBaseEst` with the window's unsaved procedure), answering the row with its `ClaimProcNum` and ETag;
  for example `createClaimProcEstimate` (`ProcNum`, `PlanNum`, `InsSubNum`, optionally the window's procedure values), with the window's
  Cancel then through `deleteClaimProc`. It was refused with the switch true until then; answered by 8d73825 and built in
  [CLAIMS-MOVE-11](CLAIMS-MOVE-11.md).
