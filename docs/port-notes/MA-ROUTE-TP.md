# Port note: MA-ROUTE-TP, treatment plans through the OpenPMS API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Design: [api-treatment-plans.md](../specs/api-treatment-plans.md) (7.1 says how it was built), part of the [migration plan](../specs/api-migration.md); rows go through the [adapter](API-ROWS.md), the saves of
procedures through [MA-ROUTE-PROC](MA-ROUTE-PROC.md). A feature of the fork's own. Specification: OpenPMS-Dental-API `7c43fd0`, compared with the service at `db3b082`; what is to close by the API again at `842ec40dd` and at `527b3abb`.
**When this was built, for 1.0, the program stayed as it was:** `ApiArea.TreatmentPlans` was not in `ApiRouting.AreasInThisBuild`, so every save below still ran the program's own code. It was switched on together with procedures and appointments.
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
[design](../specs/api-treatment-plans.md#9-bugs-found)), the **owner**'s decision, or to **close**, by the API (its number in the list below) or by the program, which has nothing left to close. The service was read again at `b716e25c` on 2026-12-25 (read, not run).

| # | What | The program | Routed | Verdict |
|---|---|---|---|---|
| 1 | The patient signs at the desk | the plan is signed | the other open options are declined too, and the plan it was saved from becomes the active one; what of it failed is shown | OWNER ([2026-12-22](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22)) |
| 2 | Creating, changing, activating, deleting an active or inactive plan, its note, the default note on many plans | no log line | one under Treatment Plan Edit | OWNER (the same) |
| 3 | Someone else changed the same text, a signature, or a row of the plan since the window opened | the last save wins, but for signatures | refused, with a message | OWNER ("Refuse with a message", [2026-11-29](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29)) |
| 4 | The API does not answer | (the database is there) | the plans show as stored, their list says "not up to date", a change is refused; a note not saved is shown in the message and stays in its box; the plan is not signed without it | OWNER ("Unavailable until back", the same day) |
| 5 | Two computers open a patient without an active plan | two active plans can come of it | one | BUG 21 |
| 6 | An inactive plan is deleted | its links to procedures stay | they go, and a procedure left on no plan goes to "Unassigned" | BUG 9 |
| 7 | An inactive plan is deleted that was made active elsewhere | the active plan is deleted | "Cannot delete active treatment plan." | BUG 22 |
| 9 | A Canadian lab fee without a plan | goes to its procedure's plan only on a computer set to Canada | always | BUG 24 |
| 10 | The presenter is taken away | not logged | logged | BUG 18 |
| 11 | Save TP after the note, the type or the responsible party was changed elsewhere | saves the old one the module had read | saves what is stored | BUG 5 |
| 12 | The PDF cannot be made after signing | an error; the signature is stored, and "Sign TP" is not logged | signed and logged; the API files its own drawing of the plan | BUG 25 |
| 13 | Database Maintenance: rows of plan number 0 | a new plan under another number at every run | left | BUG 26 |
| 14 | An electronic signature, on a computer whose program is translated | its words in that language | English; the date and the time have the computer's form | CLOSED (API), 2 |
| 15 | Images kept in the database or in cloud storage | the PDF is filed there | none is filed, and a message says so after each signature | CLOSED (API), 3 |
| 17 | Save TP, a lingual Class V | `L5` | as the other lingual surfaces at `b716e25c` | CLOSED (API), 4: written since, to be read |
| 18 | Save TP on a computer whose clock is more than a day off | saved with that date | refused, with the reason | BUG 27 |
| 20 | An amount of a saved plan's row with more than two decimals, stored by an earlier version, when something else of the row is changed | becomes the two decimals that the window shows, though nobody typed one | stays as it is stored | BUG 30, found by the [trial](API-TRIAL.md) |
| 21 | Save in a saved plan or in one of its rows with nothing changed, Sign TP closed with Save when nobody signed, and a row deleted that is gone already | "Edit TP", "Edit proc", "Sign TP" or "Delete tp proc" in the Audit Trail all the same | no line: nothing was done | BUG |
| 22 | Somebody else puts a procedure on an active or inactive plan, or takes one off, while its window is open | Save takes the first off, and puts the second on again | both stay as the other person left them, beside what was changed here (`TreatPlanProcedures`); the same text or the plan's status changed by both is refused as in row 3 | OWNER (the same as row 3): nothing that anybody did is lost |

Everything else was compared and is the same: rows, order, amounts and rounding of Save TP ([field by field](../specs/api-treatment-plans.md#71-as-built-switched-off-ma-route-tp-2026-12-23)), headings, dates of signatures, permissions
and their date limits, the refusals' words, the log lines of saved plans, their rows and signing, and the audit's result. Four things are done another way for that:

- **A save that changes nothing** of a saved plan or a row, or Sign TP closed with Save and nothing done, sends nothing, and the Audit Trail has no line of it (row 21).
- **A procedure completed or put on an appointment while Edit Treatment Plan is open** is taken off or put on before the plan is saved; the program left that to its next audit, and the API refuses such a list.
- **A save of Edit Treatment Plan that got no answer** goes again as it was when Save is pressed again, before anything is read. Once something was changed in the window since, the plan is read, and what that save may have
  changed is not taken for somebody else's.
- **"Cannot find saved copy of signed PDF, ..."** is asked before the save, since the signature and its copy are one request; the program asks after the signature is stored. The answer has the same result.
- **Texts longer than their column** are cut before they are sent, as the database cuts what the program writes.

## To close by the API

**All of these are closed** (2026-12-29, the service's code read once more). The list stays for what each one asked and for the numbers in the table.

1. Closed with the service `527b3abb`: the line of a changed fee has the computer's decimal separator (`crates/api/src/routes/core/tp_rows.rs`, by `crates/core/src/wording.rs:58`).
2. `signTreatPlan`: the words of an electronic signature ("Digitally Signed by", "Date Signed") as the person saw them, where the program is translated. At `527b3abb` they are English on purpose (`tp_sign.rs:323`): what is signed says them. Nothing is built for it; if they stay English, that is a decision like that for the log's lines.
3. `signTreatPlan`: file the PDF where the practice keeps its images (the database, cloud storage; with the images area): refused at `b716e25c` (`documents.rs`, `files_there`).
4. `saveTreatPlan`: `L5` from `proclingualclassv`: written since specification `07fadf5`, to be read again.
5. The capabilities do not name the area's feature yet (nor at `b716e25c`): the program expects `TreatmentPlansArea` on `/treatplans`.

Closed by the program on 2026-12-25: a PDF over 11 MB is given to the service first (`uploadDocumentFile` with `Purpose` `TreatPlanCopy`), and the signature names it (`PdfFileKey`); and the time of an electronic signature is sent with the practice's offset
([API-CLOCK](API-CLOCK.md)), so that a computer in another time zone can sign. Bug 23 is fixed in the program too, so it is no difference any more.

Closed with the service `1315ab14`, both found by the [trial](API-TRIAL.md) and gone in its run on that build (19 and 21 of the table above, whose numbers stay unused): "Sign TP" is logged after the copy is filed, as the program does; and
`updateTreatPlan` writes only what was changed, so a note or a heading that is NULL stays NULL.

Closed with the service `842ec40dd`: dates and money of the security log's lines have the computer's format, in every area (`LogCulture` and `LogFormat` of the session; without them that of `en-US`), and so have the date and the time of an electronic signature. The words
of the lines stay English ([owner, 2026-12-23](../decisions/owner-questions.md#the-language-of-the-audit-trails-lines-2026-12-23)).

Closed with specification `7c43fd0`, each with its test where the program had to do something:

| What | How | Test |
|---|---|---|
| No copy is filed when the practice files none, or the user answers No to "Cannot find saved copy of signed PDF, would you like to resave the document?" | `NoCopy` | G, `NoCopyWanted_NoneIsFiled_...` |
| A copy filed is logged, "Document Created: ..." under Image Create, for each category | the service (`tp_sign.rs`) | |
| The Audit Trail has the computer's name and source None | `SessionName` or `LogComputerName`, and `LogSource`, of the session; the service writes the lines of plans, signing and documents with them | `ApiTransportTests` |
| An electronic signature of an earlier day keeps its time | `DigitalAt`, from the plan's day on | G, `ElectronicSignature_OfTheDayBefore_KeepsItsTime` |
| The saved plan has the day of the computer | `DateTP` | S, `SaveTp_SendsTheRowsAsShown_InTheirOrder` |
| A plan of more than 1,000 procedures | up to 10,000 | S, `SaveTp_MoreThanAThousandRows_IsOneSave` |
| Another computer that shows the patient's plans sees a change at its next refresh | the service sends a session of the program's no `TPModule` signal | |

Closed with `831d0d4`: the time of an electronic signature, the clinic whose sheet counts, when a copy is filed, a pad's signature under a changed name, Change User, the heading's spaces, procedures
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

New: `TreatPlansSaveTests` (26) and `TreatPlansSignTests` (19) in `OpenPmsApiTests`, against the stand-in, whose bodies are read by the generated request types. The stand-in seals signatures as the service's source does, and one test
holds its key, the program's and the service's golden one to the same bytes: a signature the stand-in stored is valid in the program's own signature box, and one the program made before stays valid. The windows themselves were built and
their source rules checked; none was driven against the stand-in, and no signature pad was tried.

Found by these tests and fixed: `FakeApiServer` could wait for ever when a test had made a window on its thread.

Third round (specification `7c43fd0`), gate of 2026-12-23, a full build with analyzers and 23 suites: 4,726 tests, 4,572 passed, 154 skipped (galleries, devices), none failed. Among them: `OpenPmsApiTests` 2,158 passed, 24 skipped of
2,182; `UiRefreshTests` 476, 119 skipped of 595; `ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is unchanged); `MiddleTierMockTests` 152; `NoHqTests` 147; `BPROCTests` 127; `BAUDITTests` 87; `SignatureTests` 55; `BTPTests` 51,
1 skipped of 52. Sign TP itself was not driven against the stand-in.

Second round (specification `831d0d4`), gate of 2026-12-23, a full build with analyzers and 14 suites: 3,775 tests, 3,623 passed, 152 skipped, none failed. Among them: `OpenPmsApiTests` 2,069 passed, 24 skipped of 2,093;
`UiRefreshTests` 476, 119 skipped of 595; `ODOPTSTests` 180; `ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is unchanged); `NoHqTests` 147; `BPROCTests` 120; `BINBTests` 100, 7 skipped of 107; `BAUDITTests` 87;
`SignatureTests` 55; `BTPTests` 51, 1 skipped of 52.

First round, gate of 2026-12-23, a full build with analyzers and 37 suites: 7,363 tests, 7,164 passed, 199 skipped (galleries, devices), none failed. Among them: `OpenPmsApiTests` 2,037 passed, 24 skipped of 2,061; `UnitTests` 1,722, 3 skipped of
1,725; `UiRefreshTests` 476, 119 skipped of 595; `ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is unchanged); `MiddleTierMockTests` 152; `NoHqTests` 147; `BPROCTests` 119; `BINBTests` 100, 7 skipped of 107;
`SignatureTests` 55; `BTPTests` 51, 1 skipped of 52; `GoldenOutputTests` 41; `FormatParityTests` 21. Not run: `WindowChecksTests`, and `-Mode Full`.

What the readings before the trial found (2026-12-25): the tests and the gate are in [MA-ROUTE-CHART](MA-ROUTE-CHART.md#tests).
