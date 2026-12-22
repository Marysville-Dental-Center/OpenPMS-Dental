# CLAIMS-MOVE-8: the estimates' callers and computations through the OpenPMS API (program part)

The design: [claims-move-program.md](../specs/claims-move-program.md), sections 4.1 and 7 (G13 in section 8). The operations:
`recomputeClaimEstimates` with the callers' arguments (OpenPMS-Dental-API bffdbba and 7897e7e) and `previewClaimEstimates` (45e710c), both
in the client pinned at 66adf61.

## Done

With the claims switch true:

- **The callers' arguments (G13).** `Procedures.ComputeEstimates` (saving) sends what the caller passed beside the procedure
  (`ClaimEstimatesRouted.MakeRecomputeRequestFor`):
  - `PlanNums`: empty when the caller passed no coverage (HL7's interface procedures: nothing estimated or removed), the plans of its coverage
    for an ortho call (Ortho Auto Claims' one plan), else left out (the patient's current plans, which every other caller passes);
  - `IsForOrtho`;
  - `History` when the caller passed a history list, and `ExcludeOwnHistory` when that list holds none of the procedures' own rows (Edit
    Procedure's close takes them out; for a procedure with no history the two agree);
  - `Cumulative` with the procedures of the caller's loop list before this one in `ProcNums`, in their order: each is recomputed as the
    program's loop has just computed it, so this one counts their pending benefits, and their rows are read back too;
  - `HistoryDate`: setting an appointment's procedures complete (`SetCompleteInApptInList`) sends the appointment's date, as it reads the
    history then; the others leave it out (today);
  - `IgnoreExistingClaimProcs` when the caller's list holds none of the procedure's rows (the empty list Edit Procedure's code change,
    Appointments' recall and per-visit fills and Ortho Auto Claims pass: the program then looks at no existing row).
  `TaxAmt` still comes from the answer's `TaxAmts`, in memory only (CLAIMS-MOVE-2).
- **The computations that save nothing** (`Procedures.ComputeEstimates` with `saveToDb` false: the Treatment Plan's lists, the fee and
  frequency checks, `Claims.CalculateAndUpdate`'s computation, Edit All Procedures' recompute, Edit Procedure while open) call
  `previewClaimEstimates` (`ClaimEstimatesRouted.PreviewEstimates`): the procedure as the caller holds it (saved or not, every field), its rows
  in the caller's list (the overrides typed but not saved), the loop list's procedures before it (`Cumulative`) and `History`. The answer is
  left in the caller's list as the program's code leaves it: a row updated in place (the same object), a new row added with `ClaimProcNum` 0,
  a current estimate row the answer leaves out marked `DoDelete` (taken out with `isClaimProcRemoveNeeded`); the sales tax estimate computed
  in memory from the rows, as before. A caller that passed no coverage is answered here: its estimate rows marked `DoDelete`, nothing sent.
- **Edit Procedure** (section 7's calls before its procedure is saved): the typed fee, Change (code), Do Not Bill to Ins and the fee put
  back at save compute the preview (`IsEstimateSavedWhileOpen`); the close's recompute saves the estimates after the procedure is saved, as
  before. Its estimate rows' own writes: Do Not Bill to Ins and the date change at save through `saveClaimProc`, the rows of a new procedure
  cancelled through `deleteClaimProc` (a row the preview made is only in the window's list).
- **Save first** (section 7): Edit Appointment's and Appointment Procedures' Add save the new procedure as treatment-planned before its
  estimates (it was inserted as deleted, treatment-planned in memory only); Treatment Plan's Update Fees saves the new fee before its
  estimates (`ClaimEstimatesRouted.SaveBeforeEstimates`; nothing changes with the switch false).
- The switch adds `previewClaimEstimates` to the operations it requires (49).
- **Tests:** `OpenPmsApiTests.ClaimEstimatesApiTests` (+7: Ortho Auto Claims' plan, ortho and empty list; no coverage and the current plans;
  the history, loop list in order, history date and own history; the preview's body and its answer in the caller's list; a loop list and an
  unsaved procedure; no coverage answered here; nothing saved first with the switch false; the not-served test kept); `ClaimsAreaSwitchTests` (49).

## Deviations

- **Change (code) in Edit Procedure** no longer deletes the procedure's estimate rows at once (`ClearClaimProcs`): the preview reads them and
  the close's recompute updates them, so a row's own No Bill Ins is kept rather than made again; and a Cancel leaves the database as it was
  (the program's Change had already written the new estimates).
- **A preview per procedure:** each computation is one call (the program's loop calls it once per procedure); the Treatment Plan's lists are
  not sent in one call per list yet.
- **A new procedure after planned ones** (corrected 2026-12-22): `IgnoreExistingClaimProcs` is sent only when the procedure is alone in the call.
  Sent with the procedures of the loop list, as adding a procedure in the Chart or in Edit Appointment did, it gave each of them a second estimate,
  and their claim was refused ("Procedures with multiple claimprocs for the same insurance found").
- **A caller's partial list:** `IgnoreExistingClaimProcs` is sent only when the caller's list holds none of the procedure's rows; a list
  holding some of them is read as holding all.
- **Save first:** the added procedure is treatment-planned in the database while Edit Procedure is open on it (deleted again on Cancel, as
  before); Update Fees writes the fee before the estimates, then the rest.

## Not done here

- Edit Procedure's **Add Estimate** (`ClaimProcs.CreateEst` inserts the row, a capitation row's update, the Cancel's delete, then the Claim
  Procedure window) and Edit All Procedures' save (`InsertMany` of the rows its preview made, `UpdateMany`) were left here; CLAIMS-MOVE-9
  routes Edit All Procedures' save and refuses Add Estimate with the switch true until its operation exists (G27;
  [port note CLAIMS-MOVE-9](CLAIMS-MOVE-9.md)).
