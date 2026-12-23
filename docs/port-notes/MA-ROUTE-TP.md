# Port note: MA-ROUTE-TP, treatment plans through the OpenPMS API, switched off

Design: [api-treatment-plans.md](../specs/api-treatment-plans.md) (7.1 says how it was built), part of the [migration plan](../specs/api-migration.md); rows go through the [adapter](API-ROWS.md), the saves of
procedures through [MA-ROUTE-PROC](MA-ROUTE-PROC.md). A feature of the fork's own. Specification: OpenPMS-Dental-API `720d4db`, compared with the service at `5b826db`.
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
- `TreatPlanTables` describes `treatplan` and `proctp` as the generator does; they belong in `tools/api-client/rows.txt`, and `runTreatPlansMaintenanceCheck` in `operations.txt`.

## Mixed saves

| Save | Directly after | If that fails |
|---|---|---|
| Save TP, with eCW | the HL7 message with the PDF | the plan is saved |
| the default note | the preferences of the window | the notes are replaced; the window's Save is pressed again |
| insurance or a discount plan added or dropped (insurance setup) | before it: that save; then the plans' type | the refusal is shown; the type is set at the next change |

## What a person notices once it is on

- After the patient signs at the desk, the other open options are declined and the plan it was saved from is the active one, as on the tablet and the website (owner, 2026-12-22).
- Changes of active and inactive plans are in the Audit Trail (owner, 2026-12-22).
- When the API cannot be used, the list of plans says that it is not up to date, and changes are refused with the reason. A note that could not be saved is shown in the message, and the plan is not signed without it.
- A plan changed elsewhere since its window opened is not overwritten.
- Save with nothing changed, of a saved plan or a row, leaves no line in the Audit Trail (it left "Edit TP").
- Change User in Sign TP is refused: another user logs on first.
- A signed plan whose PDF is missing: the PDF is made again without a question when something is signed; the question comes only when nothing else is saved.

## Gaps in the specification or the service

1. `signTreatPlan` with `Digital` writes its own time, so the electronic signature stored and the one on the PDF, which the program draws before, can differ by the time between the click and the save: take the text's time in the
   request, or answer it first.
2. `signTreatPlan` finds the sheet's rules (electronic, providers only, a practice's box) by the patient's clinic; the program shows the sheet of the clinic the user works in (`SheetDefs.GetSheetsDefault(TreatmentPlan, Clinics.ClinicNum)`).
3. `signTreatPlan` files no new copy when only a typed name changed and the plan has one; the program files one with the name.
4. `signTreatPlan` files a new copy when one of two signatures is cleared; the program does not.
5. `signTreatPlan`: a signature pad's signature that the program's computer can read cannot follow a changed typed name (409 `other_signature_topaz`); the program made it again under the new key and kept its date.
6. A second signer (Change User) waits for the header `Openpms-Signer`.
7. `saveTreatPlan` trims `Heading`; the program stores it as typed.
8. `saveTreatPlan` shows a lingual Class V (`proclingualclassv`) as the other lingual surfaces; the program saves `L5`.
9. `saveTreatPlan` refuses a procedure deleted meanwhile and a procedure that is twice in `Rows`, which a double link gives; the program saves both. It does not hold the patient's lock.
10. `getTreatPlan` and `listTreatPlans` need `TPModule`, while `saveTreatPlanEdit`, `updateTreatPlan`, `deleteTreatPlan` and `createTreatPlan` take `ChartModule`: a user of the Chart alone cannot get the `ETag`.
11. `updateTreatPlan` for `TPType` needs `TPModule` or `ChartModule`: a user who drops a discount plan in the Family module may have neither. The insurance operations should set the type themselves in every such save.
12. The headings "Active Treatment Plan", "Inactive Treatment Plan" and "Unassigned" are compared in English; a program with translated texts stores its own.
13. A Canadian lab fee is put on its procedure's plan whatever the culture (the program: only in a Canadian culture).
14. The program marks a multi-visit entry TPi also for a procedure on another plan that is no longer planned; the service leaves it, which is right.
15. The capabilities do not name the area's feature yet: the program expects `TreatmentPlansArea` on `/treatplans`.

## Before the area is switched on

- It goes on with insurance setup or after it: the API sets the plans' type with the coverage or the discount plan, and the program then does not (`TreatPlans.UpdateTreatmentPlanType`).
- To try besides: a plan signed on the tablet with other options open (they are declined, and its plan becomes the active one).
- Gaps 1, 2, 7, 8, 10 and 11, and what [the design](../specs/api-treatment-plans.md#71-as-built-switched-off-ma-route-tp-2026-12-23) says is to be tried against the real service.
- `DirectWriters.tsv`: these tables become `routed`.

## Tests

New: `TreatPlansSaveTests` (25) and `TreatPlansSignTests` (14) in `OpenPmsApiTests`, against the stand-in, whose bodies are read by the generated request types. The stand-in seals signatures as the service's source does, and one test
holds its key, the program's and the service's golden one to the same bytes: a signature the stand-in stored is valid in the program's own signature box, and one the program made before stays valid. The windows themselves were built and
their source rules checked; none was driven against the stand-in, and no signature pad was tried.

Found by these tests and fixed: `FakeApiServer` could wait for ever when a test had made a window on its thread.

Gate of 2026-12-23, a full build with analyzers and 37 suites: 7,363 tests, 7,164 passed, 199 skipped (galleries, devices), none failed. Among them: `OpenPmsApiTests` 2,037 passed, 24 skipped of 2,061; `UnitTests` 1,722, 3 skipped of
1,725; `UiRefreshTests` 476, 119 skipped of 595; `ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is unchanged); `MiddleTierMockTests` 152; `NoHqTests` 147; `BPROCTests` 119; `BINBTests` 100, 7 skipped of 107;
`SignatureTests` 55; `BTPTests` 51, 1 skipped of 52; `GoldenOutputTests` 41; `FormatParityTests` 21. Not run: `WindowChecksTests`, and `-Mode Full`.
