# Port note: MA-ROUTE-PROC, procedures through the OpenPMS API, switched off

Design: [api-procedures.md](../specs/api-procedures.md) (7.1 says what was built and where it differs from the inventory), on the adapter of [API-ROWS](API-ROWS.md) and the way of
[MA-ROUTE-1](MA-ROUTE-1.md). A feature of the fork's own. Specification: OpenPMS-Dental-API `b6429d1`; `682c7be` for the N Codes; `c4193ac` for
what is marked (2) below, which closed most of the gaps the first build found.
**The program is unchanged:** `ApiArea.Procedures` is in no release (`ApiRouting.AreasInThisBuild`), so every save below still runs the program's own code.

## Tables and saves

BI/ is `OpenPmsDentalBusiness/Data Interface/`, F/ `OpenPmsDental/Forms/`, M/ `OpenPmsDental/Main Modules/`. The tests are in `tests/OpenPmsApiTests`: **S** `ProceduresSaveTests`, **L** `ProceduresListsTests`,
**G** `ProceduresSignerTests`, **C** `ProceduresSourcesTests`.

| Table or save | Method or window routed | Operation | Test |
|---|---|---|---|
| `procedurelog`: Edit Procedure, with its note, signature and estimates | F/FormProcEdit (`FormProcEdit.Routed.cs`) | `saveProcedure`; a new one `createProcedures` | S |
| delete, invalidate | BI/`Procedures.DeleteProcedure`, F/FormProcEdit | `deleteProcedure`, `invalidateProcedure` | S |
| Edit Claim's place of service and prosthesis (2) | BI/`Procedures.UpdatePlaceServiceOfClaim`, F/FormClaimEdit | `updateProcedures`, `Source` `EditClaim` | C |
| the account note of a broken appointment's procedure | BI/`Procedures.UpdateFields` (new) | `saveProcedure` | S |
| Change User of Edit Procedure, Group Note (both boxes) and Sign Note (2) | `SignerL`, `ApiSigners` | `createAuthSession` for that person, their token in `Openpms-Signer` or `Openpms-Signer2`, `logSignerChange` after a domain sign-in, `signOutAuthSession` | G |
| Lock, an emptied signature box, Do Not Bill to Ins as clicked (2) | F/FormProcEdit | `saveProcedure` (`IsLocked`, empty `Strokes`, `NoBillIns`) | G |
| the mark cleared when Edit Claim Procedure bills an estimate again (2) | BI/`Procedures.ClearNoBillInsForBilledClaimProc` | `saveProcedure` (`NoBillIns`) | C |
| a pad's or digital signature under text added to a locked note (2) | F/FormProcNoteAppend | `getAppendedNoteSignatureKey`, `saveProcedureNote` | G |
| Canada: Attach and Detach Lab Fee, the lab fees typed in Edit Procedure (2) | M/ControlChart, `LabFeesApi` | `attachProcedureLab`, `detachProcedureLab`; `saveProcedure`, `createProcedures`, `deleteProcedure` for the lab procedure | C |
| school screenings (2) | BI/`Screens.ProcessScreenChart`, `ScreeningApi` | `createProcedures`, `changeProcedureStatuses`, `Source` `Screening` | C |
| the manual charge of a repeating charge (2) | F/FormRepeatChargeEdit | `createProcedures`, `Source` `RepeatingCharge` | C |
| Database Maintenance's 18 checks that write these tables, their fix (2) | BI/`DatabaseMaintenances`, `ProcedureMaintenance` | `runProceduresMaintenanceCheck` | C |
| the merge of two providers, whole, with any of the routed areas on (2) | BI/`Providers.Merge`, `ProviderMergeApi` | `mergeProviders` | C |
| chart entry: a typed code, a button, a multi-visit button, a copied procedure | M/ControlChart (`ControlChart.Routed.cs`) | `createProcedures` | S |
| Treatment Plan's Add Procedures; dictated treatment, new or completed (`Source` `Dictation`, 2) | BI/`ProcAddHelper.AddToActivePlan`, `ObservationSaver` | `createProcedures` | S (the call) |
| the Account's quick charge, quick procedures and sales tax (`Source` `QuickCharge`, `SalesTax`, 2) | M/ControlAccount | `createProcedures` | C |
| Chart: the status menu | `ProcStatusChange.Change` | `changeProcedureStatuses` | S |
| Edit All Procedures | F/FormProcEditAll | `updateProcedures` | S |
| Treatment Plan: delete | `TreatPlanProcDelete.Delete` | `deleteProcedures` | S |
| Treatment Plan: Update Fees, Discount | M/ControlTreat, F/FormTreatPlanDiscount | `updateTreatPlanFees`, `discountProcedures` | S |
| radiology orders | BI/`Procedures.UpdateCpoeForProcs`, F/FormRadOrderList | `setProceduresCpoe` | S |
| Procedure Lock Tool | BI/`Procedures.Lock` | `lockProcedures` | S |
| an appointment set complete from the module or the Chart | M/ControlAppt, `Appointments.CompleteRouted` | `completeAppointment` | S |
| `procnote`: the Progress Notes row, text added to a locked note | BI/`ProcNoteEditing.Save`, F/FormProcNoteAppend | `saveProcedureNote` | L |
| `procnote`: Sign Note, signature pads | BI/`ProcNoteEditing.Sign` | `getProcedureNoteSignatureKey`, `signProcedureNotes` | L |
| `procgroupitem`: Group Note | F/FormProcGroup (`FormProcGroup.Routed.cs`), `GroupNoteL` | `createProcedureGroupNote`, `updateProcedureGroupNote`, `deleteProcedureGroupNote` | L |
| `procmultivisit` | BI/`ProcMultiVisits.CreateGroup`, F/FormMultiVisitGroup | `groupProcMultiVisits`, `ungroupProcMultiVisits` | L |
| `orthocase`, `orthoschedule`, `orthoplanlink`, `orthoproclink` | F/FormOrthoCase, BI/`OrthoCases.Activate`, `Delete` | `saveOrthoCase`, `activateOrthoCase`, `deleteOrthoCase` | L |
| `procedurecode` | BI/`ProcedureCodes.Insert`, `Update`, `TcodesClear` | `createProcedureCode`, `updateProcedureCode`, `clearTCodes` | L |
| `procedurecode`: the imports from a file, and Procedure Code Tools' N Codes (`Source` `NCodes`) | BI/`ProcCodeImports.Apply`, `ProcCodesOther.Apply`, F/FormProcCodes2 | `applyProcedureCodeImport` | L |
| `proccodenote` | BI/`ProcCodeNotes.Insert`, `Update`, `Delete` | `createProcCodeNote`, `updateProcCodeNote`, `deleteProcCodeNote` | L |
| `codegroup` | BI/`CodeGroups.Sync`, `CodeGroupResets.Reset` | `replaceCodeGroups`, `resetCodeGroups` | L |

All 11 tables of the area have their operations. Every other writer of them starts with `ProceduresArea.CheckDirect` and stops when the area is on (S, `DirectWriters_Routed_Stop_AndSendNothing`).
Neither suite has a database, so a writer that still wrote directly would fail.

## What is not routed

The list, with what each one waits for, is in the design ([7.1](../specs/api-procedures.md#71-as-built-switched-off-ma-route-proc-2026-12-22)): HL7 `PR1`,
insurance history, the income transfer's own procedure. The treatment plans' audit went with [MA-ROUTE-TP](MA-ROUTE-TP.md), the appointments windows' procedures with [MA-ROUTE-APPT](MA-ROUTE-APPT.md) and Global Update Fees with [MA-ROUTE-INS](MA-ROUTE-INS.md). The same section lists what the operations cannot carry yet.

## What is the same, and what is not

With the area off nothing differs. With the area routed:

- A new procedure or group note is stored by its window's Save. Referral, and the adding of estimates and adjustments, wait for that save; a cancelled one leaves no deleted row in the audit view.
- While Edit Procedure is open nothing is written: the status, Set Complete, Do Not Bill to Ins and the fee show a preview of the estimates.
- A save is refused when someone else changed the same field, the status, the code or the lock since the window opened. The program's own overwrote it. A save of several procedures (the status menu, Edit All, Edit Claim, the deletes) is refused as a
  whole then, and names each changed procedure by its date, code and tooth.
- Change User signs that person in to the API too, and out again when the window closes. A user the API does not take (a service account, one locked out) cannot sign there, and the box keeps who it had.
- A lock with a signature pad's or a digital signature is a second save after the signature, since a locked note is not signed any more.
- A screening's procedures that are refused are named with the reason once its sheet is saved, and are to be entered in the chart. The program never refused one (waiting for the owner, below).
- The manual charge of a repeating charge is logged nowhere, as before; the ortho case is linked and the recalls follow in the same save.
- The mark that Edit Claim Procedure clears on the procedure stays while another of its estimates is marked: `saveProcedure` would take the mark off that one too.
- Quick charges added together write a log line each; the program wrote one for all.
- Set Complete from the Chart and from the Appointments module do the same (the aging and the billing list too).
- A code button whose auto code the user refuses, in a practice that requires auto codes, adds nothing from Treatment Plan's Add Procedures; the Chart opens Edit Procedure for it, as before.
- An import of codes leaves out the rows the API refuses, sends the good ones, and lists the refused with their reasons.
- A lab fee typed in Edit Procedure is entered, then put on its procedure. Stopped in between it stays in the chart by itself, and the message says so.

## In the generated client

The four tables and the eight operations this package first described by hand are generated since MA-ROUTE-ROWS (`tools/api-client/rows.txt`, `operations.txt`). Compared column by column before the hand-written ones went, `ProcedureCode`,
`ProcCodeNote` and `CodeGroup` were the same; of `Procedure` the 67 columns were the same, and the generated one also has `createProcedure`, `updateProcedure` and `deleteProcedure`, which the area leaves to its own saves. `ApiRowTableTests` holds them
against their classes.

## Waiting for the owner

- **Who may complete a procedure in a school screening.** The program asks nothing: whoever fills in a screening sheet completes its procedures. The API asks Create Completed Procedure (`ProcComplCreate`). Routed as the API has it, with the refusal shown
  in the screening window and nothing of the sheet lost; the program's own path is as it was.

## Before the area is switched on

- The owner's answer above.
- The areas and operations named above under "What is not routed", and the gaps of the design's 7.1.
- Legacy Open Dental claims must send only: with the claims still the program's, the service does not offer this area ([7.1](../specs/api-procedures.md#71-as-built-switched-off-ma-route-proc-2026-12-22)).
- The step by step review against the program's code that [the plan](../specs/api-migration.md) asks for, and `DirectWriters.tsv`: these tables become `routed`.

## Tests run

- New: `ProceduresSaveTests` (24) and `ProceduresListsTests` (13), on `ProceduresApiKit`. The stand-in reads each request strictly with the generated models, so a field the specification does not have, or a
  required one left out, fails.
- The full build of `OpenDental.Local.slnf` with analyzers, then 42 suites that cover the classes and windows changed (x64), 9,472 tests. The first run: 9,265 passed, 204 skipped, 3 failed. `RecordNamesTests` found that
  five exceptions made of a refusal carried the text shown to the user, which the logs write: they carry the plain text now (`ProcedureCalls.GetPlainText`), and the windows show the refusal's own. `BPROCTests` and `M2CANTests`
  read the source of two windows for a call that `ProceduresQuestionL.SetInvalid` makes now, and look for that one.
- After those changes the full build again, and the 11 suites they touch: 4,707 tests, 4,558 passed, 149 skipped, none failed (`OpenPmsApiTests` 1,841 of 1,865, 24 skipped; `ProjectFileTests` 171 of 172, `DirectWriters.tsv` unchanged;
  `NoHqTests` 147; `FormatParityTests` 21; `UiRefreshTests` 476 of 595, 119 skipped).
- Not run: `WindowChecksTests`, and `-Mode Full`, which the batch's one full run covers. No window's layout changed.
- The second build (2026-12-23, `c4193ac`): `ProceduresSignerTests` (15) and `ProceduresSourcesTests` (14). Gate: a full build with analyzers and 35 suites, 9,161 tests, 9,009 passed, 152 skipped (galleries, devices), none failed: `OpenPmsApiTests` 2,027, 24 skipped of 2,051;
  `ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is unchanged); `NoHqTests` 147; `BPROCTests` 119; `BAUDITTests` 87; `M2APPTTests` 94; `M2INSPLANTests` 82; `BCLAIMTests` 158, 1 skipped of 159; `GoldenOutputTests` 41; `FormatParityTests` 21;
  `UnitTests` 1,722, 3 skipped of 1,725; `UiRefreshTests` 476, 119 skipped of 595. No window was driven against the stand-in: Change User, Lock, the lab fees, the screening and the account's charges are tested by the calls they make, and the windows' code was built and read through.
  Nothing was tried against the real service.
- MA-ROUTE-ROWS (2026-12-23): the N Codes in `ProceduresListsTests`; its gate is in [MA-ROUTE-PAT](MA-ROUTE-PAT.md#tests).
