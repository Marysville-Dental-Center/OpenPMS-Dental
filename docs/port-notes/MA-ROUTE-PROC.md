# Port note: MA-ROUTE-PROC, procedures through the OpenPMS API, switched off

Design: [api-procedures.md](../specs/api-procedures.md) (7.1 says what was built and where it differs from the inventory), on the adapter of [API-ROWS](API-ROWS.md) and the way of
[MA-ROUTE-1](MA-ROUTE-1.md). A feature of the fork's own. Specification: OpenPMS-Dental-API `b6429d1`; `682c7be` for the N Codes.
**The program is unchanged:** `ApiArea.Procedures` is in no release (`ApiRouting.AreasInThisBuild`), so every save below still runs the program's own code.

## Tables and saves

BI/ is `OpenPmsDentalBusiness/Data Interface/`, F/ `OpenPmsDental/Forms/`, M/ `OpenPmsDental/Main Modules/`. The tests are in `tests/OpenPmsApiTests`: **S** `ProceduresSaveTests`, **L** `ProceduresListsTests`.

| Table or save | Method or window routed | Operation | Test |
|---|---|---|---|
| `procedurelog`: Edit Procedure, with its note, signature and estimates | F/FormProcEdit (`FormProcEdit.Routed.cs`) | `saveProcedure`; a new one `createProcedures` | S |
| delete, invalidate | BI/`Procedures.DeleteProcedure`, F/FormProcEdit | `deleteProcedure`, `invalidateProcedure` | S |
| fields saved by Edit Claim (place of service, prosthesis) | BI/`Procedures.UpdateFields` (new) | `saveProcedure` | S |
| chart entry: a typed code, a button, a multi-visit button, a copied procedure | M/ControlChart (`ControlChart.Routed.cs`) | `createProcedures` | S |
| Treatment Plan's Add Procedures; dictated treatment | BI/`ProcAddHelper.AddToActivePlan`, `ObservationSaver` | `createProcedures` | S (the call) |
| the Account's quick charge and quick procedures | M/ControlAccount | `createProcedures` | S (the call) |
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

The list, with what each one waits for, is in the design ([7.1](../specs/api-procedures.md#71-as-built-switched-off-ma-route-proc-2026-12-22)): the appointments windows' own procedures, the treatment plans' audit (now [MA-ROUTE-TP](MA-ROUTE-TP.md)), Global Update Fees,
Database Maintenance, Canada's lab fees, screenings, HL7 `PR1`, insurance history, the income transfer's own procedure, a manual repeating charge. The same section lists what the operations cannot carry yet.

## What is the same, and what is not

With the area off nothing differs. With the area routed:

- A new procedure or group note is stored by its window's Save. Referral, and the adding of estimates and adjustments, wait for that save; a cancelled one leaves no deleted row in the audit view.
- While Edit Procedure is open nothing is written: the status, Set Complete, Do Not Bill to Ins and the fee show a preview of the estimates.
- A save is refused when someone else changed the same field, the status, the code or the lock since the window opened. The program's own overwrote it.
- Another user's signature or note needs that user to sign in to the program: Change User in the note's box is not enough.
- Set Complete from the Chart and from the Appointments module do the same (the aging and the billing list too).
- A code button whose auto code the user refuses, in a practice that requires auto codes, adds nothing from Treatment Plan's Add Procedures; the Chart opens Edit Procedure for it, as before.
- An import of codes leaves out the rows the API refuses, sends the good ones, and lists the refused with their reasons.
- A group note of a dictated visit takes the text of the procedure's own window with it when the notes are joined.
- The lock of one procedure is not offered.

## In the generated client

The four tables and the eight operations this package first described by hand are generated since MA-ROUTE-ROWS (`tools/api-client/rows.txt`, `operations.txt`). Compared column by column before the hand-written ones went, `ProcedureCode`,
`ProcCodeNote` and `CodeGroup` were the same; of `Procedure` the 67 columns were the same, and the generated one also has `createProcedure`, `updateProcedure` and `deleteProcedure`, which the area leaves to its own saves. `ApiRowTableTests` holds them
against their classes.

## Before the area is switched on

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
- MA-ROUTE-ROWS (2026-12-23): the N Codes in `ProceduresListsTests`; its gate is in [MA-ROUTE-PAT](MA-ROUTE-PAT.md#tests).
