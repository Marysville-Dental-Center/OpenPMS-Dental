# Port note: MA-ROUTE-PROC, procedures through the OpenPMS API, switched off

Design: [api-procedures.md](../specs/api-procedures.md) (7.1 says what was built and where it differs from the inventory), on the adapter of [API-ROWS](API-ROWS.md) and the way of
[MA-ROUTE-1](MA-ROUTE-1.md). A feature of the fork's own. Specification: OpenPMS-Dental-API `b6429d1`; `682c7be` for the N Codes; `c4193ac` for
what is marked (2) below, which closed most of the gaps the first build found; `a71cb52` for (3).
**The program is unchanged:** `ApiArea.Procedures` is in no release (`ApiRouting.AreasInThisBuild`), so every save below still runs the program's own code.

## Tables and saves

BI/ is `OpenPmsDentalBusiness/Data Interface/`, F/ `OpenPmsDental/Forms/`, M/ `OpenPmsDental/Main Modules/`. The tests are in `tests/OpenPmsApiTests`: **S** `ProceduresSaveTests`, **L** `ProceduresListsTests`,
**G** `ProceduresSignerTests`, **C** `ProceduresSourcesTests`, **P** `ParityProceduresTests`, **T** `ProceduresRoundThreeTests`.

| Table or save | Method or window routed | Operation | Test |
|---|---|---|---|
| `procedurelog`: Edit Procedure, with its note, signature and estimates | F/FormProcEdit (`FormProcEdit.Routed.cs`) | `saveProcedure`; a new one `createProcedures` | S |
| delete, invalidate | BI/`Procedures.DeleteProcedure`, F/FormProcEdit | `deleteProcedure`, `invalidateProcedure` | S |
| Edit Claim's place of service and prosthesis (2) | BI/`Procedures.UpdatePlaceServiceOfClaim`, F/FormClaimEdit | `updateProcedures`, `Source` `EditClaim` | C |
| the account note of a broken appointment's procedure | BI/`Procedures.UpdateFields` (new) | `saveProcedure` | S |
| Change User of Edit Procedure, Group Note (both boxes) and Sign Note (2) | `SignerL`, `ApiSigners` | `createAuthSession` for that person, their token in `Openpms-Signer` or `Openpms-Signer2`, `logSignerChange` after a domain sign-in, `signOutAuthSession` | G |
| Insurance History, and the dates of an eligibility answer (3) | BI/`InsHistDates.ApplyActions`, `InsHistCategories.InsertOrUpdateProcedure`, `InsuranceHistoryApi` | `saveProcedureInsuranceHistory` | T |
| Lock, an emptied signature box, Do Not Bill to Ins as clicked (2) | F/FormProcEdit | `saveProcedure` (`IsLocked`, empty `Strokes`, `NoBillIns`) | G |
| the mark cleared when Edit Claim Procedure bills an estimate again (2) | BI/`Procedures.ClearNoBillInsForBilledClaimProc` | `saveProcedure` (`NoBillIns`, `IsNoBillInsOwnOnly`) | C |
| a pad's or digital signature under text added to a locked note (2) | F/FormProcNoteAppend | `getAppendedNoteSignatureKey`, `saveProcedureNote` | G |
| Canada: Attach and Detach Lab Fee, the lab fees typed in Edit Procedure (2, 3) | M/ControlChart, F/FormProcEdit | `attachProcedureLab`, `detachProcedureLab`; `LabFees` of `saveProcedure` and `createProcedures` | C |
| school screenings (2) | BI/`Screens.ProcessScreenChart`, `ScreeningApi` | `createProcedures`, `changeProcedureStatuses`, `Source` `Screening` | C |
| the manual charge of a repeating charge (2) | F/FormRepeatChargeEdit | `createProcedures`, `Source` `RepeatingCharge` | C |
| Database Maintenance's 18 checks that write these tables, their fix (2) | BI/`DatabaseMaintenances`, `ProcedureMaintenance` | `runProceduresMaintenanceCheck` | C |
| the merge of two providers, whole, with any of the routed areas on (2) | BI/`Providers.Merge`, `ProviderMergeApi` | `mergeProviders` | C |
| chart entry: a typed code, a button, a multi-visit button, a copied procedure | M/ControlChart (`ControlChart.Routed.cs`) | `createProcedures` | S |
| Treatment Plan's Add Procedures; dictated treatment, new or completed (`Source` `Dictation`, 2) | BI/`ProcAddHelper.AddToActivePlan`, `ObservationSaver` | `createProcedures` | S (the call) |
| the Account's quick charge, quick procedures and sales tax (`Source` `QuickCharge`, `SalesTax`, 2); several quick charges in one request (3) | M/ControlAccount (`ControlAccount.QuickCharge.cs`) | `createProcedures` | C, T |
| Cancel in the window of a new procedure that had to be stored first (3) | F/FormProcEdit, `ProcedureSaves.CancelStored` | `cancelNewProcedure` | P |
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
the income transfer's own procedure. The treatment plans' audit went with [MA-ROUTE-TP](MA-ROUTE-TP.md), the appointments windows' procedures with [MA-ROUTE-APPT](MA-ROUTE-APPT.md) and Global Update Fees with [MA-ROUTE-INS](MA-ROUTE-INS.md). What the operations cannot carry yet is below.

## Parity

Read through save by save on 2026-12-23: the program's own path, the routed one, and the service's code (`c591d7e`, specification `831d0d4`); the rows to close again at specification `a71cb52` (round three), whose service code is not published yet: what it
specifies the program uses, tested on the stand-in (`ProceduresRoundThreeTests`). Each difference has the verdict the
[plan](../specs/api-migration.md) asks for. Service files are under `crates/api/src/routes/core/` of the API's service; BI/ is
`OpenPmsDentalBusiness/Data Interface/`, F/ `OpenPmsDental/Forms/`, M/ `OpenPmsDental/Main Modules/`. With the area off nothing differs.

| # | Save | Difference, routed | Verdict |
|---|---|---|---|
| 1 | Every save | API away: a message, the window stays open, nothing is written directly. The estimates' preview is the program's own | OWNER: ["Unavailable until back"](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29) |
| 2 | Every save | Refused when someone else changed the same field, the status, the code or the lock since the window opened; a save of several procedures is refused whole, and names them | OWNER: ["Refuse with a message"](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29) |
| 3 | Set Complete from the Chart | The family's aging and the billing list follow, and Edit Appointment is asked, as from the Appointments module | OWNER: [the inventories, question 1](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22) |
| 4 | A new procedure or group note, cancelled | It was never stored, so no deleted row shows in the audit view | OWNER: [question 4](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22) |
| 5 | Signatures drawn on the screen | Sealed by the API, with the program's key and format | OWNER: [question 2](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22) |
| 6 | A screening's completed procedures | Create Completed Procedure is asked; refused, the sheet is saved and the procedures are not completed | OWNER: [2026-12-23](../decisions/owner-questions.md#card-payments-time-cards-accounting-and-screenings-2026-12-23) |
| 7 | An appointment set complete, with per visit procedures | Completed in one pass, not in two | BUG 6 |
| 8 | An accepted auto code on a completed procedure | The change of code and fee is in the Audit Trail | BUG 8 |
| 9 | Do Not Bill to Ins, then Cancel | Nothing is changed. The program stores the click at once, and Cancel did not undo it; it now puts it back, with an entry | BUG 30, fixed in the program too |
| 10 | Edit Procedure's line for a tooth range | Names every tooth of the range. The program passes the upper list box's text, which was one tooth until it was fixed | BUG, 31 |
| 11 | The manual charge of a repeating charge, a code of an orthodontic case | Linked to the case. The program leaves out the discount because it belongs to the case, and then does not link it, as its own nightly run does (BI/RepeatCharges.cs:545, 325); fixed in the program too | BUG, 32 |
| 12 | Edit Claim: place of service, prosthesis | **Refused for everyone.** `updateProcedures` asks `ClaimEdit`, which no user group can be given; the program asks nothing for an unsent claim, and `ClaimSentEdit` or `PreAuthSentEdit` at the date sent for a sent one (F/FormClaimEdit.cs:218) | CLOSE (API): specified at `a71cb52`, waits for the service's commit. `updateProcedures` asks for `EditClaim` what the change of the claim needs, as the program |
| 13 | Edit Procedure opened from Edit Appointment; the status and CPOE marks set by other windows | Each save reads the procedure first, and `getProcedure` asks for the Chart, Treatment Plan or Account module; `changeProcedureStatuses` and `setProceduresCpoe` ask for the Chart alone; `deleteProcedure` does not know `ProcExistingEdit`. A user with the Appointments module alone cannot save | CLOSE (API): specified at `a71cb52`, waits for the service's commit. `getProcedure`, `changeProcedureStatuses` and `setProceduresCpoe` take `AppointmentsModule`, `deleteProcedure` takes `ProcExistingEdit` |
| 14 | Any save that changes an appointment's description | The appointment's history gets no row (BI/Appointments.cs:3455) | CLOSE (API): written in the API's code, waits for the service's commit. Of the specification only the general sentence says it ("Every write to an appointment adds a `histappointments` row") |
| 15 | Set Existing (Other or Current) on a code of a hidden category | Refused; the program refuses only Complete (`ProcStatusChange.cs:64`) | CLOSE (API): written in the API's code, waits for the service's commit. The description of `changeProcedureStatuses` does not say it |
| 16 | Quick charges of the Account, several at once | One line of the Audit Trail each; the program writes one for the click (M/ControlAccount.cs:1869) | CLOSE (API): specified at `a71cb52`, waits for the service's commit. The codes go in one `createProcedures` with `EditedEntries`, each with what its window would send, and it writes one line (`ProcedureSaves.CreateQuickCharges`). A window that somebody else signs saves by itself, with a line of its own |
| 17 | A procedure entered as complete in the Chart | The line's teeth are the procedure's one tooth, none for a range; the program names the teeth selected in the chart (M/ControlChart.cs:6888) | CLOSE (API): specified at `a71cb52`, waits for the service's commit. The click sends the teeth selected (`TeethSelected`) |
| 18 | Cancel in Edit Procedure by a user who enters orders | The CPOE mark is set without its `ProcEdit` line, "automatically flagged as CPOE." (F/FormProcEdit.cs:2919) | CLOSE (API): specified at `a71cb52`, waits for the service's commit. The mark is sent with the `Source` `EditProcedure`, which writes the line |
| 19 | Edit Claim Procedure bills an estimate again | The procedure's own mark stays while another of its estimates is marked, since `NoBillIns` changes them all (`ProcedureSaves.ClearNoBillIns`) | CLOSE (API): specified at `a71cb52`, waits for the service's commit. `IsNoBillInsOwnOnly` clears the procedure's own mark alone |
| 20 | A note signed on a pad or with a digital signature | Saved unsigned, then signed: two rows of `procnote` where the program writes one, and a lock is one more save | CLOSE (API): specified at `a71cb52`, waits for the service's commit. `signProcedureNotes` puts the signature on the row of the same save (`IsSameSave`) and locks with it (`IsLocked`); a group note's lock stays a save of its own |
| 21 | A new group note, its date, provider or procedures changed before the first Save | No `ProcEdit` line of what was changed (F/FormProcGroup.cs:897) | CLOSE (API): specified at `a71cb52`, waits for the service's commit. The group note says which procedures its window opened with (`ProcNumsAtOpen`), and the API compares |
| 22 | More than 200 procedures at once (chart entry, status, delete), 500 in Edit All | Refused; the program has no limit | CLOSE (API): specified at `a71cb52`, waits for the service's commit. 10,000 of each, more than a chart holds |
| 23 | Canada: a procedure completed, taken back or deleted | Its lab procedures do not follow: they keep their status, and a delete leaves them in the chart by themselves; the program completes or deletes them with it. The prosthesis date is asked where the program asks the type codes | CLOSE (API): specified at `a71cb52`, waits for the service's commit. The labs follow; the type codes are a question of their own (`prosthesis_type`), answered beforehand by the window |
| 24 | Canada: a lab fee typed in Edit Procedure | Entered, then attached: stopped in between, it is in the chart by itself | CLOSE (API): specified at `a71cb52`, waits for the service's commit. The two fees go with the save (`LabFees`), of a new procedure too |
| 25 | The imports of codes from a file | Procedure Code Tools and Other Procedure Codes refuse the same rows with and without the API (`ProcCodeImports.Validate`, `ProcCodesOther.CreatePlan`), and a category that is gone is made. One case was left, Import of Procedure Codes: a row with a text longer than its column, in a file edited by hand, which the API refuses. The database cut the text and the code was imported so | BUG 34, fixed in the program too: it leaves the row out and lists it |
| 26 | Lingual Class V | The program writes `proclingualclassv` itself after the save (F/FormProcEdit.Routed.cs:185) | CLOSE (API): **not specified**: `IsLingualClassV` is in no operation, and the table `proclingualclassv` needs its schema step on the API's side |
| 27 | Insurance History | Not routed: its read is not served | CLOSE (API): specified at `a71cb52`, waits for the service's commit. The window's dates and those of an eligibility answer are saved by `saveProcedureInsuranceHistory` (`InsuranceHistoryApi`), whose answer names what it left. The window still reads the database |
| 28 | HL7 `PR1` | Not taken: the HL7 service and its reader stop. `createProcedures` has the source `Hl7` | OWNER: [a practice with HL7 stays on the version before](../decisions/owner-questions.md#hl7-messages-and-the-orthodontic-charts-trace-2026-12-23) until the API exchanges them ([design](../specs/api-hl7.md#5-steps), step 4; 5 for the older eClinicalWorks formats). Everywhere else there are none ([HL7-GUARD](HL7-GUARD.md)) |
| 31 | A new procedure's window: Referral, Add Estimate, Add Adjustment, Add Existing Adj, an estimate's window | They work at once: the procedure is stored as planned when the first is used (`ProcedureSaves.StoreNew`), and Cancel deletes it with what was added. Cancel then asks Delete TP Procedure and writes its line; the program asks nothing and writes none. | CLOSE (API): specified at `a71cb52` and `6a93664`, waits for the service's commit. The procedure is stored as a draft (`IsDraft`), which may lack the tooth or surface its code needs, and Cancel is `cancelNewProcedure`: no permission, no line, and the adjustments made on it go. One that was there before is of no procedure again ([bug 33](../specs/api-procedures.md#9-bugs-found)) |

Closed by the program on 2026-12-23, each with a test on the stand-in (`ParityProceduresTests` in `ParityAppointmentsTests.cs`): 29, the message about completed procedures of another provider is shown once; 30, `ProcDate` goes with every change of the status to
Complete; 32, a refused procedure of a click no longer keeps the others out, and is named with the reason (after a refusal of the whole, each goes alone); 33, a delete of several leaves out those somebody deleted meanwhile. The buttons of 31 stay off in the
account's own entries, whose window shows only when their save was refused.

The bugs of the design's [section 9](../specs/api-procedures.md#9-bugs-found) that are fixed in the program too are no difference. Not differences either: the four code imports stay (OWNER, [2026-12-22](../decisions/owner-questions.md#the-accounts-claim-deliveries-the-arrival-time-and-the-code-imports-2026-12-22)); a code button whose auto code is declined opens Edit Procedure in the Chart as before; Change User takes whoever may sign in
to the program, which a service account of the practice's other systems is not.

## In the generated client

`saveProcedureInsuranceHistory` is generated since MA-ROUTE-12 (specification `9ad162c`). Its reads, `getProcedureInsuranceHistory` and `createProcedureInsuranceHistory`, are to be generated once the window reads through the API.

The four tables and the eight operations this package first described by hand are generated since MA-ROUTE-ROWS (`tools/api-client/rows.txt`, `operations.txt`). Compared column by column before the hand-written ones went, `ProcedureCode`,
`ProcCodeNote` and `CodeGroup` were the same; of `Procedure` the 67 columns were the same, and the generated one also has `createProcedure`, `updateProcedure` and `deleteProcedure`, which the area leaves to its own saves. `ApiRowTableTests` holds them
against their classes.

## Before the area is switched on

- Every row "CLOSE" of the table above.
- Legacy Open Dental claims must send only: with the claims still the program's, the service does not offer this area ([7.1](../specs/api-procedures.md#71-as-built-switched-off-ma-route-proc-2026-12-22)).
- `DirectWriters.tsv`: these tables become `routed`.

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
- The parity round (2026-12-23): `ParityProceduresTests`; its gate is in [MA-ROUTE-APPT](MA-ROUTE-APPT.md#tests).
- MA-ROUTE-ROWS (2026-12-23): the N Codes in `ProceduresListsTests`; its gate is in [MA-ROUTE-PAT](MA-ROUTE-PAT.md#tests).
- Round three (2026-12-23, `a71cb52`): `ProceduresRoundThreeTests` (9) on the stand-in; on a database, in the window itself, `EditProcedure_New_AddExistingAdj_ThenCancel_PutsTheAdjustmentBack` (bug 33). The windows' own steps (the quick charge, the run of Procedure Code Tools, the Insurance
  History window) are checked in the source (`BugsWiringTests`, `FormLayoutTests`) or by the calls they make; none was driven against the stand-in or the real service. Gate: a full build with analyzers and 16 suites, 4,062 tests, 3,944 passed, 115 skipped (galleries, devices),
  3 failed, all of `VisitBarsTests` in `UiRefreshTests` (502, 90 skipped of 595): they click bars on the screen, and fail while another program's window lies over the test's own. Among the others: `OpenPmsApiTests` 2,207, 24 skipped of 2,231; `ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is unchanged);
  `BPROCTests` 160; `M2APPTTests` 102; `MiddleTierMockTests` 152; `NoHqTests` 147.
- Round four (2026-12-23, `6a93664`, the client at `9ad162c`): `AnAutomation_NamesItself_APersonDoesNot` on the stand-in, bug 34 in `ProcCodeTextRuleTests`. Gate: a full build with analyzers and 10 suites, 3,270 tests, 3,245 passed, 25 skipped, none failed: `OpenPmsApiTests` 2,268, 24 skipped of 2,292;
  `ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is unchanged); `BPROCTests` 160; `M2APPTTests` 102; `BAPPTTests` 61; `ApptTests` 76; `BTASKTests` 57; `M2CANTests` 51. No window was driven against the stand-in or the real service.
