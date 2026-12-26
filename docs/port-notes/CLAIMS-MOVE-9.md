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
  failed in the window ("A row without its claim", below). `RepeatCharges.AddClaimsHelper` calls it with `Source` `RepeatCharge` and the claim type it works out; the claims are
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

## Ortho Auto Claims: a row without its claim (2026-12-26)

The window makes a completed procedure and then its claim. When the claim was refused, the procedure stayed on the account, each new try made
one more, and the window said only how many failed. Now (`OrthoAutoClaims`):

- **An earlier try is looked for first:** the patient's completed procedure of the code, without a fee, on the day the claim is due. On a claim
  of this coverage: the row is done, and only its next date moves on. On no claim: it is used again. On another coverage's claim: it is that
  coverage's, and a new one is made.
- **Surely no claim** (the API refused the request, or never got it): a procedure made in this try is deleted; one that was there before stays.
- **Nobody knows** (the answer was lost, cannot be read or names no claim; a failure of the server; the first request still running): the
  procedure stays, and the message says so. The next try sends the same request with the same `Idempotency-Key` (the procedure and the
  patient's plan) before anything new is made.
- The message at the end names each patient with the reason.

With the procedures area on, the procedure is made and taken back through the API (W31 of [api-procedures.md](../specs/api-procedures.md)). It is
taken back with `cancelNewProcedure`, which asks for no more than the window does; a delete asks for the right to delete completed procedures. When the
API answers `not_new`, the procedure is on a claim after all: it stays, and the message says that the claim may have been made.
Canada's second claim, made by the program's own sending, no longer writes the multiple-visit group of its procedures when the group stays as it
is (`ProcMultiVisits.UpdateGroupForProc`): with that area on, it stopped there and left the second claim half done.

Tests: `ClaimsOutsideApiTests` and `ProceduresSourcesTests` (`OrthoAuto_...`), `BPAYTests.ClaimWindowsOldRowsTests`.

## Deviations

- **Order on failure:** `Procedures.Delete`, a subscriber's delete, and the provider and referral merges call the API before their own
  writes, so a refusal leaves them as they were; the plan merge, carrier combine, insurance history move and a subscriber's plan change call
  it after their own tables, so a refusal there leaves the program's part done (see the merge's Retry, [CLAIMS-MOVE-11](CLAIMS-MOVE-11.md);
  corrected in [CLAIMS-MOVE-12](CLAIMS-MOVE-12.md)).
- **The family balancer's overpayments** are worked out again by the API from the database; the numbers it answers are taken by position.
- **Ortho Auto Claims** leaves the estimate to `createClaimsFromProcedures` with the switch true (`Claims.ComputeOrthoAutoEstimate`; 2026-12-26). It was worked out twice, by the window and by the API, and one of the two rows stayed
  behind as an estimate without a claim (found by the [API trial](../specs/api-trial.md)); a row whose claim type the window leaves empty is refused by the API and counted as failed.
  - **What the leftover changes.** The automatic procedure has no fee, so the leftover is 0. It changes no amount: not the balance, the
    estimated insurance or the patient's portion, and not the benefits used, which leave estimates out. A treatment plan has no completed
    procedures. Procedures Not Billed leaves out a procedure without a fee. Two things do show. The Account says "(unsent)" beside a
    procedure that is on a claim. And New Claim without a selection picks that procedure when its row is listed, and stops with "Not
    allowed to send a procedure to the same insurance company twice.", so no claim is made for the other work until staff select it.
  - **If somebody gives the procedure a fee** and its estimates are worked out again, the leftover gets an amount too. Edit Procedure, the
    payment windows and payment plans then count the insurance twice, so the patient's portion is too low there; the Account and the
    family's balance still count only the claim's. Procedures Not Billed lists the procedure, and a billing that leaves out patients with
    unsent procedures leaves the patient out for up to six months. (Read in the code, not tried.)
  - **Taking the leftovers away:** Database Maintenance has the check, `ClaimProcDeleteDuplicateEstimateForSameInsPlan`, "Duplicate
    ClaimProc estimates for the same InsPlan"; Fix deletes them and logs each. The API's check is the same. This counts them and changes
    nothing; run it on a practice's database only when the owner says so. It counts the leftovers of any cause, not only this one.

    ```sql
    SELECT 'Estimates without a claim beside a claim of the same insurance' AS What,COUNT(*) AS HowMany,
      COALESCE(SUM(proc.ProcFee<>0),0) AS OfTheseWithAFee
    FROM claimproc est
    INNER JOIN procedurelog proc ON proc.ProcNum=est.ProcNum
    WHERE est.Status=6 AND est.ClaimNum=0
    AND EXISTS (SELECT 1 FROM claimproc onclaim WHERE onclaim.ProcNum=est.ProcNum AND onclaim.PatNum=est.PatNum AND onclaim.PlanNum=est.PlanNum
      AND onclaim.InsSubNum=est.InsSubNum AND onclaim.ClaimNum<>0 AND onclaim.Status IN (0,1));
    ```

    Tried on a scratch database with made-up rows: it counted an estimate beside a claim's open row and one beside a received row, and not
    an estimate alone, one beside a preauthorization, or one of another insurance.
- **Multi-visit's Changed** returns the claims the API changed, where the program returned every claim of the group's procedures.
- **Merge providers' count** leaves out the `etrans` rows the API changes; **Combine carriers** makes one call per carrier.
- **Database Maintenance's log** is the API's text (IDs only), not the program's per-row lines.

## Not done here (gaps)

- **G27, Edit Procedure's Add Estimate:** no operation makes one estimate row for a chosen plan and subscriber as `ClaimProcs.CreateEst`
  does (the capitation values, `ComputeBaseEst` with the window's unsaved procedure), answering the row with its `ClaimProcNum` and ETag;
  for example `createClaimProcEstimate` (`ProcNum`, `PlanNum`, `InsSubNum`, optionally the window's procedure values), with the window's
  Cancel then through `deleteClaimProc`. It was refused with the switch true until then; answered by 8d73825 and built in
  [CLAIMS-MOVE-11](CLAIMS-MOVE-11.md).
