# Port note: MA-ROUTE-TP, treatment plans through the OpenPMS API, switched off

Design: [api-treatment-plans.md](../specs/api-treatment-plans.md) (7.1 says how it was built), part of the [migration plan](../specs/api-migration.md); rows go through the [adapter](API-ROWS.md), the saves of
procedures through [MA-ROUTE-PROC](MA-ROUTE-PROC.md). A feature of the fork's own. Specification: OpenPMS-Dental-API `831d0d4`, compared with the service at `c591d7e`.
**The program is unchanged:** `ApiArea.TreatmentPlans` is not in `ApiRouting.AreasInThisBuild`, so every save below still runs the program's own code. It is switched on together with procedures and appointments.
The one change with the area off: a computer that writes a decimal comma shows signatures made on the website or a tablet as valid (`TreatPlanSigning.FillSignature`).

Routed, a save makes no direct write of these tables, signals nothing and writes no log line. A refusal is shown in the API's words, nothing is saved, and the window stays open.

## Tables and saves

BI/ is `OpenPmsDentalBusiness/Data Interface/`, F/ `OpenPmsDental/Forms/`, M/ `OpenPmsDental/Main Modules/`. The code is in `OpenPmsDentalBusiness/Api/TreatPlans`. The tests are in `tests/OpenPmsApiTests`: **S**
`TreatPlansSaveTests`, **G** `TreatPlansSignTests`.

| Table or save | Method or window routed | Operation | Test |
|---|---|---|---|
| the audit at every reading of the Treatment Plan module and the Chart: `treatplan`, `treatplanattach`, and the procedures' status, priority and discount plan amount | BI/`TreatPlans.AuditPlans` | `synchronizeTreatPlans` | S |
| the plans' type after a discount plan was added or dropped | BI/`TreatPlans.UpdateTreatmentPlanType` | `listTreatPlans`, `updateTreatPlan` | S |
| Edit Treatment Plan of an active or inactive plan: new, changed, its procedures, Make Active (`SyncTreatPlanStatusWithProcs`, `SetTPActive`) | F/FormTreatPlanCurEdit, `TreatPlanSaves.SaveCurrent` | `createTreatPlan`, `saveTreatPlanEdit` | S |
| the same window's Delete | BI/`TreatPlans.Delete` | `deleteTreatPlan` | S |
| priorities, Treatment Plan module (also a saved plan's rows) and Chart | BI/`TreatPlans.SetPriorityForProcs`, `TreatPlanAttaches.UpdatePriorities` | `setTreatPlanPriorities` | S |
| the module's note | BI/`TreatPlans.UpdateNote` | `getTreatPlan`, `updateTreatPlan` | S |
| the default note put on the plans that have the old one | Preferences, Treatment Plan General | `replaceTreatPlanNotes` | S |
| Save TP: `treatplan`, `proctp` | BI/`TreatPlans.CreateArchivedTreatPlan` | `saveTreatPlan` with `Rows` | S |
| Edit Treatment Plan of a saved plan, and Clear Signature | F/FormTreatPlanEdit, `TreatPlanSaves.SaveSaved` | `updateTreatPlan` | S |
| the same window's Delete, with the rows | BI/`TreatPlans.DeleteSaved` | `deleteTreatPlan` | S |
| a row of a saved plan | F/FormProcTPEdit, `TreatPlanSaves.SaveRow`, BI/`ProcTPs.Delete` | `getProcTP`, `updateProcTP`, `deleteProcTP` | S |
| Sign TP: both signatures, both typed names, the PDF in the patient's images, the options declined and the chosen plan made active | F/FormTPsign (`FormTPsign.Routed.cs`), `TreatPlanSignCalls.Sign` | `signTreatPlan` | G |
| Database Maintenance: `TreatPlansInvalid`, `TreatPlanAttachDuplicateProc`, `TreatPlanOrphanedProcTps`, Active TPs | BI/`DatabaseMaintenances` (Fix; Check only reads) | `runTreatPlansMaintenanceCheck` | S |

Four tables are the program's to write: `treatplan`, `proctp`, `treatplanattach`, and `treatplanparam`, which nothing uses. `treatplandecline` was the API's from the start. Every other writer starts with
`TreatPlanCalls.CheckDirect` and stops when the area is on (S, `Writers_ThatWouldWriteBesideTheApi_Stop`). **Every writer of the inventory is routed or stopped; none is left direct.**

- **The other areas' callers.** The Chart's entry, Add Procedures, dictated treatment, Delete, Discount and Update Fees (with the discount plan's amounts) go through the procedures area, whose operations put the procedures on
  the plans. The Account module, predeterminations and the scheduling releases only read plans; the API sees a plan saved or signed here at once. No part of the program writes plans for a check-in device any more.
- **Signing.** The program sends what was drawn, not a signature: the API encrypts it under the plan's note, date, names and rows as the program does. The program also sends the 16 characters of the key of the plan it showed
  (`ExpectedKeyText`), so nothing is signed that was not on the screen. A pad's signature goes as the pad made it, with its key.
- **A signature is asked for once.** Save again after a lost answer sends the same request, with the PDF made the first time. `ArchiveProblem` and `ChoiceProblem` are shown and the window closes.
- **Change User** (`ApiSigners`, `SignerL`, as in the procedure windows): the other person signs in to the API too, for this window. Their session goes in a header, `Openpms-Signer` for the patient's box and `Openpms-Signer2` for the
  practice's, with what was done in that box and with nothing else, and ends when the window closes, however it closes. Like the procedure windows it does not ask the capabilities by itself: the area is served only when its
  feature is listed.
- The descriptions of `treatplan` and `proctp` and `runTreatPlansMaintenanceCheck` are generated now. Compared column by column before the hand-written ones went: all 21 and 27 columns the same, but `proctp.CatPercUCR`, which the
  specification calls a number, not money; no save sends it.

## Mixed saves

| Save | Directly after | If that fails |
|---|---|---|
| Save TP, with eCW | the HL7 message with the PDF | the plan is saved |
| the default note | the preferences of the window | the notes are replaced; the window's Save is pressed again |
| insurance or a discount plan added or dropped (insurance setup) | before it: that save; then the plans' type | the refusal is shown; the type is set at the next change |

## Every difference from the program

The owner wants the routed area to do what the program does, unless that is a bug of the program. Each difference is therefore one of three: a **bug** the move fixes (its number in section 9 of the
[design](../specs/api-treatment-plans.md#9-bugs-found)), a **decision** of the owner, or **to close**, here by the API (its number in the list below). The program has nothing left to close.

| What | The program | Routed | Verdict |
|---|---|---|---|
| The patient signs at the desk | the plan is signed | the other open options are declined too, and the plan it was saved from becomes the active one; what of it failed is shown | decision ([2026-12-22](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22)) |
| Creating, changing, activating, deleting an active or inactive plan, its note, the default note on many plans | no log line | one under Treatment Plan Edit | decision (the same) |
| Someone else changed the same text, a signature, or a row of the plan since the window opened | the last save wins, but for signatures | refused, with a message | decision ("Refuse with a message", [2026-11-29](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29)) |
| The API does not answer | (the database is there) | the plans show as stored, their list says "not up to date", a change is refused; a note not saved is shown in the message and stays in its box; the plan is not signed without it | decision ("Unavailable until back", the same day) |
| Two computers open a patient without an active plan | two active plans can come of it | one | bug 21 |
| An inactive plan is deleted | its links to procedures stay | they go, and a procedure left on no plan goes to "Unassigned" | bug 9 |
| An inactive plan is deleted that was made active elsewhere | the active plan is deleted | "Cannot delete active treatment plan." | bug 22 |
| Make Active, with a completed procedure of a multi-visit group on another plan | the completed one is marked as inactive planned in the group | left as it is | bug 23 |
| A Canadian lab fee without a plan | goes to its procedure's plan only on a computer set to Canada | always | bug 24 |
| The presenter is taken away | not logged | logged | bug 18 |
| Save TP after the note, the type or the responsible party was changed elsewhere | saves the old one the module had read | saves what is stored | bug 5 |
| The PDF cannot be made after signing | an error; the signature is stored, and "Sign TP" is not logged | signed and logged; the API files its own drawing of the plan | bug 25 |
| Database Maintenance: rows of plan number 0 | a new plan under another number at every run | left | bug 26 |
| "Cannot find saved copy of signed PDF, would you like to resave the document?" | asked after the signature is stored; No files nothing | asked before; No, when something was signed, still files the API's own drawing | to close, 1 |
| The PDF filed after signing | logged, "Document Created: ..." under Image Create, for each category | not logged | to close, 2 |
| Audit Trail, every line of the area | the computer's name | the name of the client, which is one for all computers | to close, 3 |
| The same lines | source None; words and dates in the computer's language | source API; English, month/day/year | to close, 3 |
| An electronic signature | in the computer's language and date form; any time | English, month/day/year; refused when the box was signed on an earlier day, more than an hour ago | to close, 4 |
| Images kept in the database or in cloud storage | the PDF is filed there | the API files on its disk only | to close, 5 |
| A PDF over 11 MB | filed | the API files its own drawing | to close, 5 |
| Save TP, a lingual Class V | `L5` | as the other lingual surfaces | to close, 6 |
| Save TP, the plan's date | the workstation's day | the server's | to close, 7 |
| A plan with more than 1,000 procedures | saved | refused | to close, 8 |
| Another computer that shows the patient's plans | sees a change at its next refresh | refreshes at once (the `TPModule` signal) | to close, 9 |

Everything else was compared and is the same: rows, order, amounts and rounding of Save TP ([field by field](../specs/api-treatment-plans.md#71-as-built-switched-off-ma-route-tp-2026-12-23)), headings, dates of signatures, permissions
and their date limits, the refusals' words, the log lines of saved plans, their rows and signing, and the audit's result. Three things are done another way for that:

- **A save that changes nothing** of a saved plan or a row, or Sign TP closed with Save and nothing done, sends nothing, and the program writes the line it always wrote ("Edit TP", "Edit proc", "Sign TP").
- **A procedure completed or put on an appointment while Edit Treatment Plan is open** is taken off or put on before the plan is saved; the program left that to its next audit, and the API refuses such a list.
- **Texts longer than their column** are cut before they are sent, as the database cuts what the program writes.

## To close by the API

1. `signTreatPlan`: a way to file no copy (the user's No), also when the plan's file is gone. The program could then ask after the signature is stored, as it does, and file the copy with a second call.
2. `signTreatPlan`: for each copy filed the line `Document Created: <file> with description <description> with category <category>`, `ImageCreate`, `FKey` the document (`ImageStore.LogDocument`).
3. The security log, in every area: `CompName` is the client's name, and all workstations share one client certificate; the session's `SessionName` is the computer, which the Audit Trail showed. `LogSource` is API where the program writes
   None. Words and dates are English and month/day/year.
4. `signTreatPlan`: `DigitalAt` takes only today or the last hour, and the text is English with month/day/year: take the text the person saw, or its words and date form.
5. `signTreatPlan`: file the PDF where the practice keeps its images (the database, cloud storage; with the images area), and take one over 11 MB.
6. `saveTreatPlan`: `L5` from `proclingualclassv`.
7. `saveTreatPlan`: `DateTP`, as the workstation has it, or the owner's word that the server's day counts.
8. `saveTreatPlan`, `saveTreatPlanEdit`, `createTreatPlan`, `setTreatPlanPriorities`: the limit of 1,000.
9. The `TPModule` signal: leave it out, or the owner's word to keep it.
10. The capabilities do not name the area's feature yet: the program expects `TreatmentPlansArea` on `/treatplans`.

Closed since the first round (specification `831d0d4`): the time of an electronic signature, the clinic whose sheet counts, when a copy is filed, a pad's signature under a changed name, Change User, the heading's spaces, procedures
deleted or listed twice, reading a plan with the Chart's permission, the plans' type, translated headings.

## Before the area is switched on

- It goes on with insurance setup or after it: the API sets the plans' type with the coverage or the discount plan, and the program then does not (`TreatPlans.UpdateTreatmentPlanType`).
- The list above, and `DirectWriters.tsv`: these tables become `routed`.
- **To try against the real service**; the tests' stand-in seals as the service's source does, but it is not the service:
  1. A signature of a Topaz pad stored through the API, opened by the pad's software; then a changed typed name, and it is opened again.
  2. An electronic signature shown by the program's box, with the time the PDF shows.
  3. A plan signed on the website, opened in Sign TP and signed by the practice with a typed name: both are valid.
  4. Change User in both boxes, once with a domain account: the log line, and that both people are signed out afterwards.
  5. The PDF in the patient's images, its categories, and the document's columns beside one the program filed.
  6. A plan signed on the tablet with other options open: they are declined, and its plan becomes the active one.
  7. Save TP of one plan by the program and by the API, compared column by column.

## Tests

New: `TreatPlansSaveTests` (25) and `TreatPlansSignTests` (17) in `OpenPmsApiTests`, against the stand-in, whose bodies are read by the generated request types. The stand-in seals signatures as the service's source does, and one test
holds its key, the program's and the service's golden one to the same bytes: a signature the stand-in stored is valid in the program's own signature box, and one the program made before stays valid. The windows themselves were built and
their source rules checked; none was driven against the stand-in, and no signature pad was tried.

Found by these tests and fixed: `FakeApiServer` could wait for ever when a test had made a window on its thread.

Second round (specification `831d0d4`), gate of 2026-12-23, a full build with analyzers and 14 suites: 3,775 tests, 3,623 passed, 152 skipped, none failed. Among them: `OpenPmsApiTests` 2,069 passed, 24 skipped of 2,093;
`UiRefreshTests` 476, 119 skipped of 595; `ODOPTSTests` 180; `ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is unchanged); `NoHqTests` 147; `BPROCTests` 120; `BINBTests` 100, 7 skipped of 107; `BAUDITTests` 87;
`SignatureTests` 55; `BTPTests` 51, 1 skipped of 52.

First round, gate of 2026-12-23, a full build with analyzers and 37 suites: 7,363 tests, 7,164 passed, 199 skipped (galleries, devices), none failed. Among them: `OpenPmsApiTests` 2,037 passed, 24 skipped of 2,061; `UnitTests` 1,722, 3 skipped of
1,725; `UiRefreshTests` 476, 119 skipped of 595; `ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is unchanged); `MiddleTierMockTests` 152; `NoHqTests` 147; `BPROCTests` 119; `BINBTests` 100, 7 skipped of 107;
`SignatureTests` 55; `BTPTests` 51, 1 skipped of 52; `GoldenOutputTests` 41; `FormatParityTests` 21. Not run: `WindowChecksTests`, and `-Mode Full`.
