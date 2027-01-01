# Port note: MA-ROUTE-PROC, procedures through the OpenPMS API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Design: [api-procedures.md](../specs/api-procedures.md) (7.1 says what was built and where it differs from the inventory), on the adapter of [API-ROWS](API-ROWS.md) and the way of
[MA-ROUTE-1](MA-ROUTE-1.md). A feature of the fork's own. Specification: OpenPMS-Dental-API `b6429d1`; `682c7be` for the N Codes; `c4193ac` for
what is marked (2) below, which closed most of the gaps the first build found; `a71cb52` for (3).
**When this was built, for 1.0, the program stayed as it was:** `ApiArea.Procedures` was in no release yet (`ApiRouting.AreasInThisBuild`), so every save below still ran the program's own code.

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

Read through save by save on 2026-12-23: the program's own path, the routed one, and the service's code (`c591d7e`, specification `831d0d4`); the rows to close again against the service at `842ec40dd` and at `527b3abb` (2026-12-24), and the whole area step by step at `b716e25c` (2026-12-25), whose code is
read, not run; what it takes the program sends already, tested on the stand-in (`ProceduresRoundThreeTests`). Each difference has the verdict the
[plan](../specs/api-migration.md) asks for. Service files are under `crates/api/src/routes/core/` of the API's service; BI/ is
`OpenPmsDentalBusiness/Data Interface/`, F/ `OpenPmsDental/Forms/`, M/ `OpenPmsDental/Main Modules/`. With the area off nothing differs.

| # | Save | Difference, routed | Verdict |
|---|---|---|---|
| 1 | Every save | API away: a message, the window stays open, nothing is written directly. The estimates' preview is the program's own | OWNER: ["Unavailable until back"](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29) |
| 2 | Every save | Refused when someone else changed the same field, the status, the code or the lock since the window opened; a save of several procedures is refused whole, and names them | OWNER: ["Refuse with a message"](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29) |
| 3 | An appointment set complete from the Chart | The family's aging and the billing list follow, and Edit Appointment is asked, as from the Appointments module (`completeAppointment`). A procedure set complete there signals nothing, as in the program (`changeProcedureStatuses`) | OWNER: [the inventories, question 1](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22) |
| 4 | A new procedure or group note, cancelled | It was never stored, so no deleted row shows in the audit view | OWNER: [question 4](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22) |
| 5 | Signatures drawn on the screen | Sealed by the API, with the program's key and format | OWNER: [question 2](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22) |
| 6 | A screening's completed procedures | Create Completed Procedure is asked; refused, the sheet is saved and the procedures are not completed | OWNER: [2026-12-23](../decisions/owner-questions.md#card-payments-time-cards-accounting-and-screenings-2026-12-23) |
| 7 | An appointment set complete, with per visit procedures | Completed in one pass, not in two | BUG 6 |
| 8 | An accepted auto code on a completed procedure | The change of code and fee is in the Audit Trail | BUG 8 |
| 9 | Do Not Bill to Ins, then Cancel | Nothing is changed. The program stores the click at once, and Cancel did not undo it; it now puts it back, with an entry | BUG 30, fixed in the program too |
| 10 | Edit Procedure's line for a tooth range | Names every tooth of the range. The program passes the upper list box's text, which was one tooth until it was fixed | BUG, 31 |
| 11 | The manual charge of a repeating charge, a code of an orthodontic case | Linked to the case. The program leaves out the discount because it belongs to the case, and then does not link it, as its own nightly run does (BI/RepeatCharges.cs:545, 325); fixed in the program too | BUG, 32 |
| 25 | The imports of codes from a file | Procedure Code Tools and Other Procedure Codes refuse the same rows with and without the API (`ProcCodeImports.Validate`, `ProcCodesOther.CreatePlan`), and a category that is gone is made. One case was left, Import of Procedure Codes: a row with a text longer than its column, in a file edited by hand, which the API refuses. The database cut the text and the code was imported so | BUG 34, fixed in the program too: it leaves the row out and lists it |
| 26 | Lingual Class V | The mark goes with the procedure's save (`IsLingualClassV`, specification `07fadf5`), and the program writes `proclingualclassv` no longer. The service at `b716e25c` does not know the field and refuses such an entry | CLOSED (API) |
| 53 | Discount in the Treatment Plan module | Stored with fractions of a cent (7.5% of 133.00 is 9.975), which the adjustment at completion takes over; the program rounds to cents (`proc_tools.rs`, `discount_locked`) | CLOSED (API) |
| 54 | A procedure entered in the Chart through its Edit Procedure window, for a patient without a date of first visit | The date stays empty unless the procedure is complete; the program sets today with any entry of the Chart (M/ControlChart.cs; `proc_create.rs`, `from_windows`) | CLOSED (API) |
| 55 | Canada: a completed procedure with a lab's procedure deleted | The estimates are computed again after every delete; the program does it from Edit Procedure and the Chart only, not from the appointment or the treatment plan | BUG 41 |
| 56 | A completed procedure behind the global lock date, whose code passes the lock at a fee of 0, deleted | Refused; Edit Procedure offers it (`proc_delete.rs`, `one_locked`) | CLOSED (API) |
| 57 | The Audit Trail's lines of procedures added from the plan or dictated, and of an edited one | Teeth and surfaces as stored; the program shows them in the practice's numbering, and a Class V as F5 or B5 (`proc_sources.rs`, `proc_engine.rs`) | CLOSED (API) |
| 58 | A completion undone, with a payment on its adjustment alone | The payment counts as not allocated again; in the program its split keeps the number of the adjustment that is gone | BUG 24 of [the ledger](../specs/api-ledger.md) |
| 59 | The signature of a procedure's note, a group note (both boxes), a line added to a locked note | None is right. The program encrypts with the 16 bytes of the MD5 of the key text (UI/SignatureBox.cs, `SetAutoKeyData`, for every box without a mode of its own); the API takes the key of a treatment plan, in which each of these bytes from 0x80 up is a question mark (`crates/core/src/tpsig.rs`, `cipher_key`). So a drawing that the API encrypts is shown as invalid by the program, and a signature made in the program, with the E button or by Sign Notes, is refused as not belonging to the note | CLOSED (API), found by the [trial](API-TRIAL.md): the key as the program makes it for `procnote` (`form_sign.rs` has it already), in making, opening and checking. [Fixed values](../../tests/OpenPmsApiTests/SignatureValues/signatures.json) of every kind of signature, as the program makes them, are for the API's tests (`SignatureValuesTests`). `ExpectedKeyText` may stay as the program sends it, the key of a treatment plan: it only says that the text is the same |
| 28 | HL7 `PR1` | Not taken: the HL7 service and its reader stop. `createProcedures` has the source `Hl7` | OWNER: [a practice with HL7 stays on the version before](../decisions/owner-questions.md#hl7-messages-and-the-orthodontic-charts-trace-2026-12-23) until the API exchanges them ([design](../specs/api-hl7.md#5-steps), step 4; 5 for the older eClinicalWorks formats). Everywhere else there are none ([HL7-GUARD](HL7-GUARD.md)) |
| 35 | A procedure entered as complete in the Chart through its Edit Procedure window | One line; the program writes two, the window's with the procedure's tooth and the Chart's with the teeth selected (M/ControlChart.cs:8506) | BUG 36 |
| 36 | Canada: the estimates of a procedure with labs | The labs get theirs with the procedure's, by the program's rule (`crates/core/src/estimates/labs.rs:78`). A **new** row of a lab, made for a pre-authorization or a received claim, has `FeeBilled` 0 (`:138`, `:189`); the program stores the lab's fee (BI/ClaimProcs.cs, `CanadianLabBaseEstHelper`) | CLOSED (API): the fee on a new row, whatever its status |
| 39 | A new procedure, one or several in a quick charge, signed on a signature pad or with a digital signature in its window | One save and one line, as the program writes for the click: the window makes the signature with the key its note will have, and it goes with the entry (`DeviceSignature`, `ExpectedKeyText`; specification `152b9bd`), stored and locked with the note or not at all. A service without it (`527b3abb`) refuses that | CLOSED (API): serve it |
| 40 | Edit Procedure closed with Cancel | The billing list is not signalled: nothing was saved. The program signalled it at every close; put right in the program too (F/FormProcEdit.cs, `FormProcEdit_FormClosing`) | BUG, found by the [trial](API-TRIAL.md) |
| 41 | A completed procedure whose stored discount is not the sum of its discount adjustments | Refused (409), whatever was changed in the window. The program shows and saves the sum (F/FormProcEdit.cs, `FillAdj`) and enters the new discount in the Audit Trail | CLOSED (API) |
| 42 | Edit Procedure on a row without a code, or whose code is gone | Refused (409). The program saves it, and emptied its tooth and surfaces; they and the range are kept now (BI/Procedures.cs, `SetAndValidateToothData`) | CLOSED (API): saved when the code is 0. One whose code is gone is refused (`code_missing`), as `Procedures.cs` refuses it too: the row's words were wrong there. The program's part: BUG, fixed |
| 43 | Rows of earlier versions with 0000-00-00 or NULL, written back with a save (`claimproc`), or copied (`histappointment`) | Stay as they are. The program writes the empty date as 0001-01-01 and an empty text, where its save writes the whole row; where it writes only what changed they stay, and must stay through the API too | DECISION (2026-12-29): it stays so. A save of the whole row writes 0001-01-01, as the program's does; nobody sees a difference |
| 44 | Add Procedures of the Treatment Plan module | The billing list is signalled; the program does not | CLOSED (API): no signal for the sources `TreatmentPlan` and `Screening` |
| 45 | The date of the first visit, after a new procedure was cancelled | Stays empty. The program sets it before the window opens (BI/Procedures.cs, `SetDateFirstVisit`, situation 1; M/ControlChart.cs, `EnterTypedCode`), so a procedure that never happened makes the patient's first visit. A new procedure that is saved sets it, as in the program | BUG, found by the trial |
| 46 | The billing list, after a new procedure was cancelled | Not signalled. The program stored the procedure and deleted it again, and told the other computers; now there is nothing to read again, and nobody sees a difference | FOLLOWS FROM 4: nothing was stored |
| 47 | Database Maintenance corrects procedure codes | The other computers are told with the correction: the codes are a list that every computer keeps. The program tells them when the window closes (F/FormDatabaseMaintenance.cs, `FormDatabaseMaintenance_FormClosing`), as in row 38 of [MA-ROUTE-APPT.md](MA-ROUTE-APPT.md) | BUG, found by the trial |
| 48 | A procedure typed in the Chart that goes through its Edit Procedure window, for a patient without a treatment plan | The active treatment plan is made with the procedure. The program makes it at once when the procedure needs no window (a crown for two teeth), and else when the Treatment Plan module, or the Chart with its box Treatment Plans ticked, is opened next (`TreatPlans.AuditPlans`); from then on both are the same | BUG, found by the trial |
| 49 | One provider is merged into another | Every list that a computer keeps and in which the provider was named is told to the other computers: procedure codes, preferences, appointment views, users, operatories and places of service. The program tells them of the providers only (F/FormProviderMerge.cs), so until its next start another computer goes on with the old provider as a code's or an operatory's default | BUG, found by the [trial](API-TRIAL.md) |
| 50 | A fee with more than two decimals, stored by an earlier version, when something else of the procedure is changed | Stays as it is stored. The window shows two decimals, and the program saves what it shows (F/FormProcEdit.cs, `SaveAndClose`), so the fee changes though nobody typed one. The API keeps a value that nobody typed over; a fee that is typed again is rounded as before | BUG, found by the [trial](API-TRIAL.md) |
| 51 | The status of a completed procedure whose ortho case is gone (an old link, `orthoproclink`) | Refused (409): "Detach the procedure from the ortho case first", though there is no case left to detach it from. The program looks only at the links of the patient's ortho cases (`ProcStatusChange`) and changes it | CLOSED (API), found by the [trial](API-TRIAL.md): only a link whose ortho case is there counts |
| 52 | A new procedure that was stored early, for its adjustment, and is then cancelled, for a patient without a treatment plan | The active treatment plan that was made for it stays, empty, with a row for the deleted procedure. The program makes no plan for a procedure that is cancelled | CLOSED (API), found by the [trial](API-TRIAL.md): Cancel also takes back the place on a plan, and the plan if it was made with the draft |
| 60 | A signed group note signed again as it is, with a Topaz pad's or a digital signature | Refused: "Already signed." The program sent the signature alone (`signProcedureNotes`), which signs no signed note. In direct mode the new signature takes the place of the old one, and who made the old one is told | BUG of the routed window, found by the [trial](API-TRIAL.md), corrected in the program: the save takes the old signature away first, and the note it writes is signed |
| 61 | The monthly procedure of Ortho Auto Claims | Refused (400 `not_allowed`): the API takes its code, status, day, provider and clinic, and stores it without a fee; the program sent every field | BUG of the routed window, found by the [trial](API-TRIAL.md), corrected in the program: it sends these |
| 62 | The second signature of a group note made again as it is, with a Topaz pad's or a digital signature | Not signed ("Changed"): the save takes the old signature away (60), and `IsSameSave` takes a row only from who wrote its text or from who signs, not from who took the second signature away | Decision of the move's lead (2026-12-26), on the list of intended differences that the owner sees before the release: with `Box` 2, `IsSameSave` also takes the row by which the same caller has just taken the second signature away (corrected in the API), and the Audit Trail has two entries, cleared and signed, where the program writes one |
| 64 | Both signatures of a group note made again in one save on a device, the first one by somebody through Change User | The first is stored, the second is refused ("Changed"): the row belongs to neither who saves nor the second signer. The window says so, stays open on the note as stored, and the second box is signed once more. The program stores both at once | Intended (2026-12-26): the API does not take a row that another person wrote; the second one signs again |
| 63 | The second signature drawn with the pen by who may not edit the text of a group note that somebody signed | Refused (`signed_by_another`), as the program sent the text with it; the API takes the second signature alone. The program signs | BUG of the routed window, found in reading 60, corrected in the program: no text goes with it |
| 65 | A group note signed again by a colleague through Change User, whose former signer is the signed-in user and wants to hear of it | No alert: the API leaves out the signed-in user with those who sign. The program alerts who made the signature, whoever is signed in | CLOSED (API), found by the [trial](API-TRIAL.md) |
| 66 | The procedure of an automatic ortho claim taken back, as its claim was refused (`cancelNewProcedure`) | The billing list is signalled; the program does not | CLOSED (API), found by the [trial](API-TRIAL.md): no signal, as with 46 |
| 67 | The status of a completed procedure of an appointment changed in the Chart | The Audit Trail's line of the edit names no date. The program's named the procedure's date as changed to the same date, as it compared the day with the appointment's day and time | BUG of the program, found by the [trial](API-TRIAL.md), corrected there ([BUGS-PROCS](BUGS-PROCS.md), P43) |
| 68 | Edit Procedure's line in the Audit Trail for an old row whose tooth range is no plain list ("1-4", "20-18", "332") | Names tooth by tooth. The program's named the range as it is stored | BUG of the program, found by the [trial](API-TRIAL.md), corrected there: it reads the range as everywhere else (`Tooth.GetTeethOfRange`), and names it as stored only when an entry names no tooth |
| 69 | The ICD version of an old procedure that has none (`IcdVersion` 0), when something else of it is changed in Edit Procedure | Stays 0, as it is stored. The window ticks its ICD-10 box for every version but 9, and the program saves what the box shows (`Procedures.UpdateProcedureFields`), so the procedure got version 10 though nobody touched the box. What nobody changed on completed work or on a claim is sent as it is stored (`ProcedureSaves.KeepStored`) | BUG, found by the [trial](API-TRIAL.md) |
| 70 | Surfaces stored on a completed procedure whose code takes none (a crown), on a claim, when only the claim note is changed in Edit Procedure | Stay as they are stored, and the Audit Trail's line names no change of them. The program emptied them with every save (`Procedures.SetAndValidateToothData`), though nobody touched them and the claim was sent with them | BUG, found by the [trial](API-TRIAL.md) |
| 71 | The same with surfaces in an order that the program doesn't write ("OMX") | Stay as they are stored, as with 70 | BUG, as row 70 |

Closed by the API (service `527b3abb`), read in its code; the program sends it already:

- 16: quick charges of different persons in one request, with one line for the click (`proc_create.rs:249` `who_sign`, `:317` `from_windows`).
- 27: a date of the stored answer (`EtransNum`) needs no permission and no date limit, moves the patient's existing-other procedure of the row whatever coverage it is history of, and is entered in the Audit Trail (`proc_history.rs:131`, `:167`, `:423`, `:556`; BUG 37).
- 31: `cancelNewProcedure` takes a procedure back with a referral or a prescription on it (`proc_draft.rs:149`), and gives an adjustment that was put on it its former `ProcDate` (`crates/core/src/procsteps.rs:142`).
- 37: every amount of a log line goes through one function that has the computer's separator (`crates/core/src/wording.rs:58`); a test of the service finds a line that writes its own decimals (`:341`).
- 38: `deleteProcedures` takes a user with Edit EO or EC Procedures (`crates/api/src/spec.rs:5325`) and asks for each row what its status needs (`proc_delete.rs:471`).

Closed by the API (service `842ec40dd`), read in its code and used by the program already (`ProceduresRoundThreeTests`):

- 12: Edit Claim's place of service and prosthesis ask what the change of the claim needs: nothing for one not sent, else Claim Sent Edit or PreAuth Sent Edit at the date sent. The place of service goes before the claim (34, below).
- 13: `getProcedure`, `changeProcedureStatuses` and `setProceduresCpoe` take a user with the Appointments module alone, and `deleteProcedure` one with Edit EO or EC Procedures. `deleteProcedures` is 38.
- 14: an appointment whose description or colors a procedure changes gets its row in the history, by every save.
- 15: Set Existing takes a code of a hidden category; Set Complete refuses it.
- 16, but for charges of different persons: several quick charges in one request (`EditedEntries`) have one line that names their codes, and a refusal names the entry it is about (`Entry`), with nothing written.
- 17: the line of a completed entry names the teeth selected (`TeethSelected`).
- 18: Edit Procedure closed without a save enters the CPOE mark it leaves (`Source` `EditProcedure`), also of the provider Change User named.
- 19: `IsNoBillInsOwnOnly` clears the procedure's own mark alone, with its line and no permission.
- 20: a pad's or a digital signature goes on the note row of the save just made (`IsSameSave`), and locks with it (`IsLocked`); a group note's lock stays a save of its own, with the same rows.
- 21: what was changed in a new group note's window since it opened (`ProcNumsAtOpen`) is entered.
- 22: up to 10,000 procedures in each of these calls, more than a chart holds.
- 23: Canada's labs follow their procedure's status, both ways, and go with it when it is deleted; the type codes are a question of their own (`prosthesis_type`).
- 24: Canada's two lab fees go with the save (`LabFees`), of a new procedure too.
- 27, but for an eligibility answer: Insurance History's Save, with its question, permissions, lines, and the dates it could not save. The window still reads the database.
- 31, but for a referral, a prescription and the adjustment's date: `cancelNewProcedure`.

Closed by the program on 2026-12-23, each with a test on the stand-in (`ParityProceduresTests` in `ParityAppointmentsTests.cs`): 29, the message about completed procedures of another provider is shown once; 30, `ProcDate` goes with every change of the status to
Complete; 32, a refused procedure of a click no longer keeps the others out, and is named with the reason (after a refusal of the whole, each goes alone); 33, a delete of several leaves out those somebody deleted meanwhile. On 2026-12-24, tested the same way: 16, one of several quick charges that is refused
is left out and named with the reason, and the others go again in one request, so the click keeps its one line (`QuickCharge_OneIsRefused_TheOthersAreEnteredTogether_...`, `QuickCharge_RefusedAsAWhole_OrAllButOne`); 34, Edit Claim's place of service goes
before the claim, which that save may mark as sent (`ProcedureSaves.SaveClaimWithPlace`, `EditClaim_ThePlaceOfService_...`): a place that is refused leaves the claim unsaved, and a claim that is not saved gives the procedures their places back. A payment typed before the same Save is stored by then, and the refusal says so. With specification `55490c0`: 16, quick charges of different persons in one request (`QuickCharge_OfDifferentPersons_...`, `QuickCharge_OfMorePersonsThanOneRequestTakes_...`, `HandedOver_...`): the people of a window stay signed in
until the procedure is stored; and 27, `EtransNum` (`AnEligibilityAnswersDate_...`). 39, one save
and one line for a click with a charge signed on a pad (`QuickCharge_SignedOnAPad_...`, `QuickCharge_ANoteThatIsNotTheOneSigned_...`); no window stores a charge of several by itself any more, and what was dictated into its note is accepted once it is stored. The buttons of 31 stay off in the
account's own entries, whose window shows only when their save was refused.

Closed by the program on 2026-12-25: Delete in the Treatment Plan module names the code of each procedure that the API refuses to delete, as without it (`TreatPlanDelete_SkipsWithTheProgramsReasons_OrRefusesTheWhole`).

The bugs of the design's [section 9](../specs/api-procedures.md#9-bugs-found) that are fixed in the program too are no difference. Not differences either: the four code imports stay (OWNER, [2026-12-22](../decisions/owner-questions.md#the-accounts-claim-deliveries-the-arrival-time-and-the-code-imports-2026-12-22)); a code button whose auto code is declined opens Edit Procedure in the Chart as before; Change User takes whoever may sign in
to the program, which a service account of the practice's other systems is not.

## In the generated client

`saveProcedureInsuranceHistory` is generated since MA-ROUTE-12 (specification `9ad162c`). Its reads, `getProcedureInsuranceHistory` and `createProcedureInsuranceHistory`, are to be generated once the window reads through the API.

The four tables and the eight operations this package first described by hand are generated since MA-ROUTE-ROWS (`tools/api-client/rows.txt`, `operations.txt`). Compared column by column before the hand-written ones went, `ProcedureCode`,
`ProcCodeNote` and `CodeGroup` were the same; of `Procedure` the 67 columns were the same, and the generated one also has `createProcedure`, `updateProcedure` and `deleteProcedure`, which the area leaves to its own saves. `ApiRowTableTests` holds them
against their classes.

### A device signature with the save

Row 39. The note is always sent with it, changed or not. The key is the note as it is stored (`ProcedureNotesApi.GetKeyTextToStore`: line ends, 100 or more blanks, symbols), its line ends as `\n`, with the signer's `UserNum`; `ExpectedKeyText` is the 16 characters
the signature box makes of it. When the API would store the note with others, it answers 409 `signature_stale` with the entry: the charge is named and nothing of it is stored, and the others go again. A note that is stored already is signed after its save, by
`signProcedureNotes`, as before.

## The trial against the service

The [trial](API-TRIAL.md) of 2026-12-26 on build `0647a301` of the service: every action of the area on two databases that start the same, directly and through the API. Nothing in it is unexplained.

| User | Changed on both sides | Nothing, with a reason | Skipped, with the reason | Actions that met a known fault |
|---|---|---|---|---|
| Front desk | 192 | 67 | 8 | 5 |
| Without rights | 0 | 103 | 0 | 0 |
| With limits of days | 69 | 34 | 0 | 3 |
| Of one clinic | 74 | 29 | 0 | 3 |

- The known faults are rows 62, 64 (intended), 65 and 66, and the fee of an old procedure whose code number is 0, which loses its tooth and surfaces in that build.
- The front desk's run first found rows 67 and 68, in 8 of its actions. They are corrected in the program, and those 8 were repeated with it and are the same on both sides. **The whole run was not repeated**: it comes again on the build of the service that has 62, 65 and 66 closed.
- **Three operations were never run**, only read on both sides: `applyProcedureCodeImport`, and Canada's labs, `attachProcedureLab` and `detachProcedureLab`.
- What a Topaz pad encrypts itself cannot be opened by the trial, so the content of such a signature is not compared; those that the program makes are.

## Before the area is switched on

- Every row "CLOSE" of the table above, and then the trial's front desk run again, whole.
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
- The program's share of the parity rows (2026-12-24): 16 and 34 in `ProceduresRoundThreeTests` and `ProceduresSourcesTests`; with the old behaviour put back the three failed. Gate: a full build with analyzers and 10 suites, 3,702 tests, 3,674 passed, 28 skipped, none failed:
  `OpenPmsApiTests` 2,345, 24 skipped of 2,369; `ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is unchanged); `BPROCTests` 177; `BCLAIMTests` 159, 1 skipped of 160; `MiddleTierMockTests` 152; `EhrTests` 328, 2 skipped of 330.
  Edit Claim's order is tested on the save it calls and read from the source; no window was driven.
- The client at `55490c0` (2026-12-24): 16 and 27 in `ProceduresSignerTests` and `ProceduresRoundThreeTests`; with the old behaviour put back the four failed. Gate: a full build with analyzers and 17 suites, 5,535 tests, 5,417 passed, 118 skipped, none failed: `OpenPmsApiTests` 2,494, 24 skipped of 2,518; `ProjectFileTests` 171, 1 skipped of 172.
  The quick charge's windows are read from the source, not driven; nothing was tried against the real service, which does not serve either yet.
- 39, bug 37 and the reading at `527b3abb` (2026-12-24, with what it found in the time clock and the ledger: numbers 36 to 38 and 79 of those designs): with the old behaviour put back, the nine tests written or changed for it failed, and one
  more of the same save; that of 79 reads the source and was not tried so. Gate: a full build with analyzers and 16 suites, 4,367 tests, 4,332 passed, 34 skipped, 1 failed: `InsHist_DateChangedFailing_...`, which looked for bug 37's log line in the method it had moved out of; corrected, and passed when it was run again with two
  other classes. In that short run two other tests of its class failed, `SecondaryFeeUpdate_...` and `InsHist_InsertedFailing_...`, which passed in the gate: they need the preferences that another class of the suite loads. Among
  them `OpenPmsApiTests` 2,530, 24 skipped of 2,555; `ProjectFileTests` 171, 1 skipped of 172; `BPROCTests` 238; `FB2Tests` 441, 2 skipped of 443; `BTIMETests` 61; `M2EMPTests` 36; `BDBMTests` 41; `M2HISTTests` 54. Nothing was tried against the real service.

What the readings before the trial found (2026-12-25): the tests and the gate are in [MA-ROUTE-CHART](MA-ROUTE-CHART.md#tests).
