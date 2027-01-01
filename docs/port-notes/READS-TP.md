# READS-TP: the Treatment Plan and the windows opened from it, read through the API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

What the Treatment Plan module and its plan windows (saved plans, signing, discounts) show today, and what the service's answers must carry for them, for the package of the clinical screens (RD-5) of [reading through the OpenPMS API](../specs/api-reads.md).
Nothing is switched on: what is built is in [the package](#the-package-what-is-built-in-which-order). The saves of the same area are in [api-treatment-plans.md](../specs/api-treatment-plans.md).

**Compared:** the program (`TreatmentPlanModules`, `ControlTreat` with its parts, `FormTreatPlanEdit`, `FormTreatPlanCurEdit`, `FormProcTPEdit`, `FormTPsign`, `FormTreatPlanDiscount`, `FormTreatPlanAddProcs`, the discount plan windows and the data methods they call) with the
[API's specification](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API) of 2026-12-27. By reading only: nothing was run, the service's code was not read, the sizes are estimates.

**Verdicts:** *BUG* the program is wrong today; *OWNER* somebody has to choose; *CLOSE (API)* the service adds or changes something; *CLOSE (program)* the program does.

TPM is `Db Multi Table/TreatmentPlanModules.cs`, CT `Main Modules/ControlTreat.cs`.

## The package: what is built, in which order

All of it came with version 1.0; until then the program read the database. The design is the rest of this note; [Published since](#published-since) holds over the parts below it.

| Step | What | State |
|---|---|---|
| 0 | [A typed estimate over a frequency limit](#deviations) counts for the second coverage as for the first; the insurance box of the dashboard and the module takes the history of its own patient | built |
| 1 | The module from `getTreatPlanModule`: the plans, the rows of active, inactive and saved plans, the summary with the coverage or the discount plan, the pre-authorizations; the module as the screen of a save | built, switched off |
| 2 | The plan windows: a saved plan (`getTreatPlan`), a current or a new one (`getTreatPlanEdit`), and what is printed, e-mailed or signed (`getTreatPlanModule` for the one plan, with its signatures and the tooth chart), each one call. A row of a saved plan, Discount and Add Procedures ask nothing: they work with what the module has | built, switched off |
| 3 | A patient's discount plan (`getDiscountPlanSub`). The list of the discount plans and Edit Discount Plan are of the [setup windows](READS-SETUP.md) | built, switched off |
| 4 | Deleting the marked procedures uses the `ETag` of each row, in place of reading every procedure once more. A row without one (the service does not take it from here, or it is locked) is read as today, or its refusal is said | built, switched off |
| 5 | The Insurance Remaining window from `getPatientInsuranceSummary` | built, switched off |
| 6 | [Letters](#letters): what a letter merge says of a patient (`getLetterMergeData`), and a chart letter as it is stored now (`getChartLetter`). They go with the Images | built, switched off |
| 7 | [The buttons](#the-buttons) of the module, one way for every window that enters a procedure, and [the small windows](#the-small-windows): dictation, auto notes, Sign Note, Add Procedures | built, switched off |

**Deleting with the versions of the rows** (step 4): one call, and the question before it asks nothing either. When a procedure changed since the module was read, the service refuses, and the procedures are read as before: one deleted meanwhile is left out without a word; one with another status or code, or locked, refuses them all by its name,
and the module is shown anew; any other change (a prognosis, a note) stops nothing.

**Insurance Remaining** (step 5) opens with one answer of `getPatientInsuranceSummary`, as of today: the figures of the two boxes with `FamilyAnnualMax`, `FamilyDeductible` and `DeductibleRemaining`, the subscriber's names (`Subscriber`, written as before), and `ServiceLimits`. `Used` of a limit is the sum of the codes'
`CanadaTimeUnits`, which can be a fraction, 0 for codes without units, and only of the patient's own procedures, for a Family limit too. `DeductibleMet` has the patient's own deductibles only, so nothing is worked out from it. A member that is missing is a broken answer: the window says so and closes, it shows no empty box. The limits stand in
the order of the benefits, as from the database, whichever coverage they are of. The window opens from the Account too, so its reader needs one of the rights that the operation takes, `AccountModule` among them; without one it closes with the refusal.

**What the specification lacked,** asked for on 2026-12-28 and taken since: the histories of the updates (`UpdateHistories` in `getReferenceData`), the pop-ups as a part of this answer (`PopUps`), `ClinicNum` and `MedType` of a preauthorization, `ProcDate` of a row, which the Sort tab orders by after the priority,
and a typed estimate over a limit in `BaseEst`.

**Taken from the common parts:** `ApiScreen` (asking, events, saves, a new sign-in), `ApiSaveScope`, `ScreenNoticePanel` with `ScreenLoadNotice`, the row adapter (`ApiRowValues.FromRead`), and the stand-in service of the tests (`ScreenPractice`). The model is the [Family module](READS-S3.md).

**Reading first, saving after.** The module asks with the GET, also at a change of patient, and shows it. When the answer says that the plans or the stored estimates are behind (`IsInStep` false) and the plan is shown as of today, the program sends one `synchronizeTreatPlans` behind the open screen, and its answer
brings the module again. 1.2 proposed the save first; the figures are the same, since the answer's rows are worked out either way, and a patient whose plans are in step costs one call that writes nothing.

## The buttons

With reading on a button asks for what the module does not have, and for no more:

- **Add Procedures** sends what was entered (code, tooth, surface, range, dates, priority, status). The provider, the clinic, the place of service, the medical code and the fee are the service's to fill in, so the program reads neither the coverage nor the fees for them.
  **Only a service that says it can is left to do it:** the feature `NewProcedureDefaults` on `/procedurelogs`. Without it the program works them all out and sends them, since a service with another rule would store another provider or fee and nobody would be told. `createProcedures` fills them in by the program's rule (`ChartModules.SetFieldsForEntry`): the code's own provider; else that of today's appointment that is not planned, for a hygiene code its hygienist; else the patient's primary provider, for a hygiene code the secondary one; for a hidden primary
  provider the default of the clinic or the practice; the clinic of that appointment, else the patient's. The rule, with the fee, is in the made-up cases of [ProcedureEntryCases.json](../../tests/BTPTests/ProcedureEntryCases.json), which the program's test and the service's both run.
- **Plan Appt** finds a procedure that is planned already in the module's rows, and does not count the planned appointments: the service puts a new one after the others.
- **Save TP** no longer reads the attachments, which the service does not need.
- **Classic print, e-mail and Edit Claim of a preauthorization** read the patient and the family; the drawing comes with the paper's answer.
- **PreAuthorization** reads the chosen procedures at once, and the estimates of planned work as a plain list (`listClaimProcs` with `Statuses`).

- **Dictation** sends the provider who speaks with what was said, and reads no fee and no substitution for it.
- **The Predet column** has the date of a decline from the module's answer; the state itself is the service's. When the answer leaves out the rows of a saved plan, the date is missing.

What makes the predeterminations, and the check before an attachment is added to a preauthorization, is of the claims and goes with them.

**For every window that enters a procedure** (Chart, Edit Appointment, dictation) there is one way: `ProcedureSaves.IsLeftToApi` says whether to leave it to the service, by that feature, `ProcedureSaves.GetColumnsTyped` names what is sent, with the columns that the window shows
or that were chosen (Edit Appointment: `ProvNum` and `ClinicNum`, the clinic that the window shows, also before Save; dictation: `ProvNum`; the Chart: the diagnosis and the prognosis), and `Add`, `EnterClick` and `AppointmentProcedures.Add` take that as `arrayColumnsTyped`. After the call the procedures have
every column as it is stored. A new procedure that opens in Edit Procedure first needs its fee before it is stored: `ProcedureFees.Lookup` asks `lookupFee` for it, and
`ChartModules.SetFieldsForEntry` and `Procedures.ConstructProcedureForAppt` take that as `funcGetFee`, so that the rule for the provider, the clinic and the rest stays in one place. It is asked with the provider and the clinic that the procedure gets, and for
a completed one with its date. It has to follow the same rule as `createProcedures`, and is switched on together with it. A plan can exclude a code for some teeth only: the teeth go with the question as soon as the operation takes them.

## The small windows

Windows that ask a little at a click, and had nobody else (dictation, auto notes, Sign Note, letters, Add Procedures):

- **A lingual Class V** (L5) comes with every procedure that the service answers with (`Procedure.IsLingualClassV`), so a list of procedures asks for no mark of a row. `ProcLingualClassVs.GetProcNumsForProcs` asks once for all numbers. An answer that does not say it of
  a lingual surface is refused.
- **What a group note is attached to** (`ProcGroupItems.GetForGroup`, and the statuses that its note permission depends on) comes with `getProcedureGroupNote`, in the order that a signature's text has.
- **Sign Note** asks once for all chosen procedures and once for their newest notes.
- **Add Procedures** looks once more at the plan before it closes: at the module's own, which follows what others change. What was picked stays in the window when the plan is no longer the active one. The service looks again when the procedures are added.
- **Letters:** the hashes by which an edited copy on this computer is known to be stored come from `listChartLetters` with `History`.

## Letters

**What a letter says of a patient.** `LetterMergesQueries.GetLetterMergeInfo` asks `getLetterMergeData` for the letter's fields and makes the same table of it as from the database: the answer has facts (a date, a number, an enumeration by its name), and `FormQuery.MakeReadable` writes them as before. So Letter Merge and the chart letters
do the same with either. A field that the answer lacks is a broken answer, not an empty place in the letter: somebody changed the letter's fields a moment ago. A value can be a text, a number or a yes and no, so the answer is read untyped.

**A chart letter** is read again before it is edited, deleted or shown in its Properties, and when an edit is found that was never stored (`ChartLetters.GetOne`). The file comes with `getDocumentFile` ([READS-IMAGES](READS-IMAGES.md)). When a kept edit cannot be compared because the service does not answer, it stays where it is, and the next
scan offers it.

**Chart Letter Properties** shows the signature with `Signature`, `SigIsTopaz` and `Note` of `getChartLetter`: it tries the hash of the file and, for a signature made as an image's is, the hash of the file with the note after it. An answer without them cannot be used, so no box stays empty where there is a signature.

## Deviations

Where the program shows something else than before, whichever way it reads.

| What | Before | Now | Why |
|---|---|---|---|
| An estimate that somebody typed in for a procedure over a frequency limit, with "Use Ins Max and Deduct" not checked | the first coverage showed what was typed, the second 0 | both show what was typed, as with the box checked | a fault: the plan told the patient to pay what the second coverage was entered to pay. `TpTypedEstimateDbTests` |
| "Individual Insurance", with a plan shown for another date | what the first coverage has used and has pending was as of that date; its remaining deductible, and everything of the second coverage, as of today | all of it as of that date. Example: a maximum of 1000 and a deductible of 50 on both; this year the first paid 300 and the second 120, each with its deductible. Shown for next January, the first had 1000 left and 0 of the deductible, now 1000 and 50; the second 880 and 0, now 1000 and 50 | a fault (1.6, 1): the new year's maximum stood beside the old year's deductible. `BenefitsLeftDbTests` |
| "Discount Plan", here and in the Account, on the subscription's last day | empty | its figures. Example: a maximum of 500, 40 given, the subscription ends today: 500, 40 and 460 | a fault (1.6, 2): the time of day was compared with the date, while the rows' amounts count that day. `BenefitsLeftDbTests` |
| "Discount Plan" here, with a plan shown for another date | as of today | as of that date; empty when the subscription has not begun or has ended by then | the same |
| "Individual Insurance" of the dashboard, when a module tells it of a patient without the claim history | the history of the patient shown before | the patient's own | a fault. `DashboardInsuranceDbTests` |
| The sheet of a treatment plan: the height of its table | measured with the columns of the patient's coverage now, drawn with those of the plan's own type | both by the plan's type | a fault: with another coverage since, the height could be of other columns than those drawn. It also asked for the discount plan at every grid of any sheet. `TreatPaperTests` |
| The columns Declined and Chose of the plan list, and the refusal to sign a declined plan | only for the first patient shown since the program was started: what they had declined was kept for all others | for every patient | a fault. `TreatPlanPatientDbTests` |
| The note, when no patient is selected any more | the text of the last plan stayed in the box | empty | a fault. The same test |
| Two saved plans of the same date | in the order in which the database answered | the older plan first, always | `TreatPlanPatientDbTests` |
| Insurance Remaining, the same limit in both coverages, read through the API | in the order in which the database answered | the first coverage first | an order that says something |
| A saved amount with half a cent (old data), read through the API | the row shows 0.01 for 0.005, and the totals add the stored halves: two such rows make 0.01 | the service tells cents: the row shows the same 0.01, and two of them make 0.02 | the total is that of the rows shown |
| Insurance Remaining, a limit by a number of services that nothing was used of | missing from the list when the coverage had no completed procedure in the last year | listed: of 8 units 0.00 used, 8.00 remain | a fault. `InsRemainDbTests` |
| Insurance Remaining, a patient's own limit by service year | the window broke off | it opens; the year is that of the coverage's plan | a fault. The same test |
| A procedure of a plan whose priority is no longer among the definitions (old data) | the module failed when the patient was chosen | the plan shows; the procedure stands with those without a priority, as in the stored estimates | a fault. `TreatPlanPatientDbTests` |

The figures of the three boxes are worked out in one place, `BenefitsLeft`, for the module, the Account, the dashboard and the Insurance Remaining window, which had a copy of its own with the same amounts; the boxes only show them.

**With the module read through the API,** and only then:

| What | Before | Now | Why |
|---|---|---|---|
| Something is saved, or a colleague changes something, while the plan is on the screen | the first plan was selected again, the boxes were as at the start, and a note being typed was stored or lost with the refresh | the selected plan and rows, the boxes and the note that is being typed stay | the module is brought again by itself, at a moment the user does not choose |
| Another patient, and the day beside "Estimated as of" | the window stands still until all is read | the former content goes, "Loading..." stands in its place after a moment, and nothing works on the patient before | [5.3](../specs/api-reads.md) |
| The plans are behind the procedures | brought in step before they are shown | shown, then brought in step by one save, and shown again. With the saves of the area switched off nothing is stored: both are switched on together | 1.2 as built, above |
| A plan's window, and the discount plan of a patient | the window came when all was read | the window comes at once, "Loading..." in it after a moment, and nothing in it works until the answer is there. Without an answer it says why and closes | [5.3](../specs/api-reads.md) |
| Print, e-mail and sign | the plan as the module had read it (sign: as it is now) | the plan, its rows and the tooth chart as they are stored now. When it was deleted meanwhile, "This treatment plan was deleted by someone else." and the module is shown again | the paper could be of a plan that was signed or changed since |
| The discount plan of a patient, removed or changed by somebody else since the Family module was drawn | the message, before the window | the same message in front of the window, which closes, and the module is shown again | one call and not two |

**What still reads the database** when the module is read through the API, each until its own area moves:

- **The sheet** of a printed, e-mailed or signed plan: `SheetFiller` fills the practice's fields, until `fillSheet` ([READS-IMAGES](READS-IMAGES.md)). The classic printout reads the whole patient for the birth date, which the answer masks.
- **Windows and saves that need whole rows:** Save TP, the preauthorization, Discount and Edit Procedure read the patient, the procedures and the coverage when they are opened, not before.
- **The time of a signature** (`MiscData.GetNowDateTime`), and the file behind View of a stored copy.
- **Update Fees.**

## Published since

The parts below say what was needed when both were compared. This is what the specification says since (main at `fc134d6`, 2026-12-27), compared with them; where the two differ, this section holds.

**`getTreatPlanModule`, `GET /treatplanmodules/{PatNum}`,** answers the module and the windows of part 2 that need no call of their own.

| | In the specification | What the program takes from it, or does |
|---|---|---|
| Parameters | `AsOf` counts only while `InsChecksFrequency` is on; the answer's `AsOf` says the day that was used. `TreatPlanNum` brings the rows of that plan alone, and 404 when it is not the patient's. `SortByTooth` is deprecated and changes nothing | never sends `SortByTooth`: `IsSortedByTooth` says how the benefits were used up (the practice's preference), and the Sort tab moves the rows in the program |
| `Parts` | `Summary`, `PreAuths`, `SavedRows`, `ToothChart`, `Signatures`. The first three when left out; `Signatures` needs `TreatPlanNum` (400) | |
| Fees of a row | `FeeAmt` (fee times units), `TaxAmt`, `CatPercUCR`, `ProcDiscount`, `WriteOff`, `DiscountPlanAmt`; `FeeAllowed` on the row and not on the coverage, null when it is not billed | the names differ from 1.4, the meaning does not |
| Patient's part | `PatAmt`, and `PatAmtWithoutMax` for the box "Use Ins Max and Deduct" | shows them; its own sum only in the parity tests |
| Coverages | `InsEst`, `BaseEst`, `DeductibleApplied`, `NoBillIns`, `HasEstimate`, `IsZeroForFrequency` with `FrequencyNote` | as in 1.4 |
| Pre-authorization | `PreAuthNeed`: `Carrier`, `Practice` or null, in place of a yes or no | puts the provider's decision beside it |
| How much | the rows of every current plan; with more than 5 of them, or more than 200 rows, those of the first plan alone. Of the saved plans those of the newest 10. The others have `IsRowsLeftOut` | asks with `TreatPlanNum` when such a plan is clicked, also for a saved one (1.5 proposed `listProcTPs`) |
| A plan's document | `IsFileThere`: yes, no, or null when the service cannot tell | null is no "missing document" |
| `Covers` | the patient, and where a limit is the family's every member whose claims count (1.10, second point) | nothing: the events of those members count by `PatNum` |
| `ETags` | of the plans and of the saved rows (2.2) | `If-Match` without another read |

**Bringing the plans in step:** `synchronizeTreatPlans` stores the active plan's estimates only with `StoreEstimates: true`. When they cannot be stored the plans are in step all the same, and `EstimatesProblem` says why: the module shows the figures with that reason (1.6, 4).

**The windows:** `getTreatPlan` has the responsible person's name and `Document` with `IsFileThere` (2.1). `listDiscountPlans` and `getDiscountPlan` have `PatCount`, `listDiscountPlanPatients` the names (at most 10,000), `getDiscountPlanSub` the plan and the patient's name (2.7).

**What makes it old:** `x-changed-by` has 1.10 and more (coverage categories, tooth marks, ortho hardware, providers, clinics, the rules of the blue book). `displayfield.*` and `EasyHideInsurance` are not in it, rightly: they only decide which columns the program shows, and it has them in memory. The practice's own list of codes counts with the program's settings (`referencedata.forksettings.changed`).

**The screen of a save:** all saves of 1.11 name it but one: `saveLabCase` offers Edit Appointment and the Chart. After a lab case made from the plan the program asks once; nothing of the plan's rows shows it.

**Edit Procedure opened from a plan** (1.12, first row, as corrected): `TreatPlanNum` is a parameter of **`previewClaimEstimates`**, for one saved procedure on that current plan, with `AsOf` if wanted. `getProcedureEditData` has none. Only the Claim Procedure window opened from there sends it. Edit Procedure's own sums after another fee, code or "do not bill" go without it and with `History: false`, as today; both together are refused (400).

**Still missing:** nothing that the module needs.

# Part 1. The module

## 1.1 In short

**When this was compared the specification had no operation for this screen** ([it has since](#published-since)). Its pieces (`listTreatPlans`, `listTreatPlanAttaches`, `listProcTPs`, `listProcedures`, `previewClaimEstimates`, `getPatientInsuranceSummary`) would be 8 calls or more, and nobody would work out the amounts.
Needed is one operation like `getFamilyModule`: **`getTreatPlanModule`, `GET /treatplanmodules/{PatNum}`**, permission `TPModule`, with `Parts`, `x-changed-by`, `Covers`, `ETags`, `ServerDateTime`, an `ETag`, and the line in the audit trail written by the service under the same rule.

| | Today | Goal ([1.1](../specs/api-reads.md)) |
|---|---|---|
| Change of patient | 36 to 46 trips; 48 to 79 ms by cable, 144 by Wi-Fi | 1 call, 60 / 100 ms, of it at most 40 ms the service's |
| A click on another plan, on each "Show" box | the plan is loaded and estimated again | 0 calls |
| After nearly every action | the whole module, then the plan again | the save's answer brings the screen |

**Parameters**

| Name | Meaning |
|---|---|
| `AsOf` | the date in the box beside Refresh; left out: today. Only shown with the preference `InsChecksFrequency`; without it the program sends none |
| `TreatPlanNum` | the rows of this plan alone (1.4, 2.4) |
| `Parts` | `Summary`, `PreAuths`, `SavedRows`, `ToothChart`, `Signatures`; left out: the first three. `SavedRows` has the patient's own rows, as the module shows them; every row of the plan, as it is printed and signed, comes with `TreatPlanNum` and `Signatures` or `ToothChart` |

The choice of the Sort tab is no parameter (1.6, 3).

**Rights.** `TPModule` for all of it. The parts need no permission of their own: today whoever opens the module sees the pre-authorizations, the coverage and the discount plan. An archived patient without `ArchivedPatientSelect` is refused, a deleted one is answered, as in `getFamilyModule`.
The program sets no limit by clinic here, and none is proposed.

## 1.2 Reading does not write, and still it is one call

Today opening the module writes three things: it brings the plans in step with the procedures (`TreatPlans.AuditPlans`), removes a coverage whose plan is gone, and stores the estimates of the active plan whenever it is shown as of today.

- **At another patient** the program calls `synchronizeTreatPlans` and names this screen (`Openpms-Screen`): it only reads when all is in step. **CLOSE (API):** this operation also stores the active plan's estimates, by the rule the rows are worked out with (1.4), and `Changed` covers them.
  It must work them out once, for the store and for the answer.
- **For an event, on Refresh and when a plan's window closes without saving** it is the GET, which changes nothing. Its rows are worked out all the same, so they are right even when the stored ones are not. `IsInStep` false says that plans or estimates should be stored: the program then calls the save, once, behind the open screen.
- With `AsOf` other than today nothing is ever stored, as now.
- `HasInvalidPatPlans` and which, as in `getFamilyModule`; `repairInsSubPlan` repairs.
- **When the plans cannot be brought in step** (the API is reached but refuses), the screen comes with the reason. Today the title of the plan list says that they may not be up to date (`TextPlansNotInStep`); that stays.

## 1.3 The list of plans

All plans of the patient: active, then inactive, then saved; within these by `DateTP`, then `TreatPlanNum` (today without a last key, the sort being stable over the database's order).

For each: `TreatPlanNum`, `TPStatus`, `TPType`, `DateTP`, `Heading`, `Note`, `ResponsParty` **with that person's name** (`LName`, `FName`, `Preferred`, `MiddleI`; today one trip for each), `DateTDeclined`, `TreatPlanNumChosen`, `UserNumPresenter`, `DocNum`, whether that document's file is there,
`IsSignedByPatient`, `IsSignedByPractice`, and whether it is the plan of unassigned procedures.

- **Without the signatures themselves.** They are large, and only the signing window and the printed plan need them; `getTreatPlan` has them.
- An `ETag` for each plan (`ETags`), so that the note, the heading and the priorities can be saved with `If-Match` without another read.
- **`Rows`** for each plan: 1.4 for the current ones, 1.5 for the saved ones.

## 1.4 The rows of an active or inactive plan

**The rows come with the answer for every current plan,** so that a click on a plan asks nothing. Most patients have one or two. More than five current plans, or more than 200 rows in all: the plans after the first have `IsRowsLeftOut`, and the program asks for one with `TreatPlanNum=` when it is clicked.

**Which procedures:** those attached to the plan (`treatplanattach`) that are TP or TPi.
**Order:** `Procedures.SortListByTreatPlanPriority` with the priorities **of this plan**: by the order of the definitions, none last; within one by tooth when the practice's preference `TreatPlanSortByTooth` says so; Canadian lab fees after their procedure; then by `ProcNum`. The order is part of the figures: each procedure counts what the ones before it use up.

**For each row**

| What | From |
|---|---|
| `ProcNum`, `CodeNum`, `ProcNumLab`, `ProcStatus`, `ToothNum`, `ToothRange`, `Surf`, `IsLingualClassV`, `Dx`, `Prognosis`, `ProvNum`, `ClinicNum`, `DateTP`, `NoBillIns`, `MedicalCode` | the procedure. Words, colours and the tooth in the practice's numbering are the program's |
| `Priority` | of the attachment, not of the procedure |
| `AptNum` with `AptStatus`, `PlannedAptNum` | column Appt: X, U or P; "already on a planned appointment" before Plan Appt |
| `Fee` | `ProcFeeTotal`: the fee times the units |
| `CatPercUcr` | the fee without any insurance (`GetProcFee` with empty lists): the UCR fee by the rules of patient, provider and clinic |
| `Tax`, `ProcDiscount` | the procedure |
| `DiscountPlanAmount`, `IsOverFrequency`, `IsOverAnnualMax` | with a discount plan: `DiscountPlans.GetDiscountPlanProc`, in the plan's order |
| `WriteOff` | `GetTotalWriteOffEstimateDisplay`, over all coverages |
| `Coverages`, one for the first and one for the second coverage | below |
| `EstimateDate`, `IsByAppointment` | "Estimated as of ...": a scheduled appointment's date, else `AsOf` (`TpEstimateDates`) |
| `EstimateNotes` | `ClaimProcs.GetEstimateNotes`, as stored: English words of the estimate |
| `HasSubstCode` | the column Sub: a plan of the patient that allows it has a substitution code for this one and this tooth |
| `NeedsPreAuth` | the mark [PreAuth]: the carrier's list or the practice's, and no pre-authorization yet (`CarrierPreAuths.GetNeeds`), **without** the provider's decision, which the program adds |

**Of each coverage:** `PlanNum`, `InsSubNum`, `HasEstimate`, `NoBillIns`; **both amounts**, `InsEst` with the maximum and deductible (`GetInsEstTotal`) and `BaseEst` without; `DeductibleApplied`; `Allowed` of the first coverage (null when it is not billed: today -1, left out of the sums);
`IsZeroForFrequency` with `FrequencyNote`, each plan's whole sentence for the tooltip.

**So the box "Use Ins Max and Deduct" asks nothing,** and no other box does: the program picks one of the two amounts and adds up. Its rules stay as they are and are in one place:

- **Insurance:** the amount picked; 0 for a frequency limit, unless somebody entered an estimate by hand. With a discount plan the first column is `DiscountPlanAmount`.
- **Discount:** `WriteOff` + `ProcDiscount`, and with both columns shown and a category percentage plan the part of the UCR fee above the fee.
- **Patient:** `Fee` - both insurances - `WriteOff` - `ProcDiscount` + `Tax`, never below 0. **The part above the UCR fee is in the column Discount and not in this sum,** as now.
- **Subtotals** by priority, and totals. They are sums of what the rows show, the patient's too, so a row that was cut off at 0 counts as 0.

**One function for these amounts** ([3.1](../specs/api-reads.md)): the service works out the parts with the same code for this answer, for `previewClaimEstimates` and for what `synchronizeTreatPlans` stores. `Patient` for both ways comes with each row (`Patient`, `PatientWithoutMax`), and the program compares it with its own sum in the parity tests; it shows the service's.
Save TP sends the rows as they are shown (`saveTreatPlan` with `Rows`), so the saved plan is what the patient saw.

## 1.5 The rows of the saved plans

`proctp` whole (schema `ProcTP`), by `ItemOrder`, then `ProcTPNum`. Beside each: `IsDone` (the procedure it came from is complete: column Done), `AptNum`, `AptStatus` and `PlannedAptNum` of that procedure as it is now, `IsLingualClassV` where the surface is shown by it, `HasSubstCode` by the code in the row.

The program loads the rows of all saved plans with every patient. **Proposed:** those of the newest 10 saved plans in the answer, `IsRowsLeftOut` for the others; the program asks for these in the background with one `listProcTPs` by `PatNum`. Two boxes of the screen look at the sums of the plan that is clicked, so its rows have to be there first.

## 1.6 Verdicts for the module

1. **BUG. The two insurance boxes do not follow the date.** With a date in the box beside Refresh, what is pending and used of the **first** coverage is as of that date, but its remaining deductible, and everything of the **second**, is as of today (`DashIndividualInsurance.RefreshInsurance`). A plan shown as of next January has
   the new year's maximum beside the old year's deductible. *All of it as of `AsOf`.*
2. **BUG. The discount plan's box** goes by the computer's clock and not by the date, and it is empty **on the last day** of the subscription: it compares the time of day with the date (`DateTime.Now>dateTerm`), while the amounts of the rows count that day. *As of `AsOf`, last day included.*
3. **Decided. The stored estimates depend on the computer that showed the plan last.** The Sort tab changes the order in which the procedures use up the maximum, and the estimates are stored in that order. Near the maximum two computers store different amounts for the same procedures, and the schedule's patient portion follows.
   *The amounts, shown and stored, go by the practice's preference `TreatPlanSortByTooth`; the Sort tab only moves the rows* (owner, [2026-12-27](../decisions/owner-questions.md#privacy-on-screens-clinics-blockouts-forms-and-lists-2026-12-27-second-round)). So it is no parameter, and changing it asks nothing. Done in the program too (`TreatmentPlanModules.GetActiveTpPlanTpRows`): the rows keep their own order, and every estimate and discount plan amount is worked out in the preference's, also when a plan is printed, which lists the procedures as entered.
4. **CLOSE (program). A row's estimate is shown even where storing failed.** Kept: the module shows the figures with the reason.
5. **CLOSE (API). `getPatientInsuranceSummary` is not the box:** it has no family amounts, no family deductible, and by its description "paid on received claims" without the claims of the family where the maximum is the family's. The box's figures come by the program's rule (1.7). For the Insurance Remaining window the service adds what is missing ([the package](#the-package-what-is-built-in-which-order)).

## 1.7 `Summary`: coverage or discount plan

**With insurance**, for the first and the second coverage (`PatPlanNum`, `InsSubNum`, `PlanNum`, `CarrierNum`):

| Box | Figures | Rule |
|---|---|---|
| Family | `FamilyAnnualMax`, `FamilyDeductible`; null where the plan has none | `Benefits.GetAnnualMaxDisplay`, `GetDeductGeneralDisplay` |
| Individual | `AnnualMax`, `Deductible`, `DeductibleRemaining`, `Pending`, `Used`, `Remaining` (never below 0) | `InsPlans.GetPendingDisplay`, `GetInsUsedDisplay`, `GetDedRemainDisplay` over the claim history of the estimates, which has the family's claims where a limit is the family's |

These are the figures of "Benefits left" in [3.1](../specs/api-reads.md): the history is the source. The Account's page and the dashboard use the same two boxes, so one part serves all three.

**With a discount plan** instead: `DiscountPlanSub` and `DiscountPlan` as rows, and `Used`, the adjustments of its type in the plan's year around `AsOf` (`Adjustments.GetTotForPatByType`); null when `AsOf` is outside the subscription. A subscription whose plan is gone has no figures.

**Always:** `PatPlans` by `Ordinal` with plan type and carrier, since the columns and boxes depend on whether there is any (`EasyHideInsurance`, category percentage).

**Not in it:** benefits, claim history, substitution links, fees, blue book rows, all claims and all procedures of the patient. The program loads them with every patient, only to estimate; the service does that. This is the larger part of the 36 to 46 trips.

## 1.8 `PreAuths`

Every claim of type PreAuth: `ClaimNum`, `DateSent`, `ClaimStatus`, `CarrierNum`, `PlanNum` and **`ProcNums`**, because a click marks its procedures (today a trip). By `DateSent`, then `ClaimNum`. A pre-authorization of a plan that is no longer the family's has its carrier too; today it says "Unknown" (**BUG**, small).

## 1.9 Calls of their own, as now

- **The Predet column:** `listWorkflowPredeterminations`, in the background; the module does not wait for it.
- **The payer's history** and scheduling releases: only from their windows.
- **`Covers`** the patient alone: no figure of the family is on the screen but the two family limits, and the history events below bring those.

## 1.10 `x-changed-by`

- **By `PatNum`:** `treatplan.*`, `treatplanattach.*`, `proctp.*`, `procedure.*`, `procnote.*`, `claimproc.*`, `claim.*`, `patplan.*`, `inssub.*`, `discountplansub.*`, `adjustment.*` (with a discount plan), `orthocase.*`, `orthoproclink.*`, `patient.*`, `document.*`, `system.screens_changed`; `appointment.*` (status and date of a visit decide the estimate's date).
- **The history of a family limit** comes from claims of other members. An event has only the patient of its claim, so for a patient whose plan has a family limit the service names the family in `system.screens_changed`, or the screen subscribes to `claimproc.*` of every member. **CLOSE (API):** which of the two; the answer's `HistoryPatNums` would say whose.
- **By All:** `insplan.*`, `benefit.*`, `carrier.*`, `discountplan.*`, `fee.*`, `feesched.*`, `procedurecode.*`, `definition.*`, `displayfield.*`.
- **Also:** `Date`; `Rights`; Preferences `InsChecksFrequency`, `TreatPlanSortByTooth`, `EasyHideInsurance`, the practice's pre-authorization codes, and those the estimate rule reads.
- **A note being typed is not overwritten** ([4.1](../specs/api-reads.md), rule 4): the rows are filled again, the note box keeps its text.

**`fee.*` by All** can be thousands in a global fee update. One event for a whole update, or `system.screens_changed`, as for the schedule.

## 1.11 The module as the screen of a save

`getTreatPlanModule` in `x-screens` of:

- **plans:** `synchronizeTreatPlans`, `createTreatPlan`, `saveTreatPlan`, `saveTreatPlanEdit`, `updateTreatPlan`, `deleteTreatPlan`, `signTreatPlan`, `setTreatPlanPriorities`, `createTreatPlanAttach`, `deleteTreatPlanAttach`, the saves of a `proctp` row, `updateTreatPlanFees`, `discountProcedures`;
- **procedures:** `createProcedures`, `saveProcedure`, `deleteProcedures`, `completeProcedure`;
- **others opened from here:** the claim saves of a pre-authorization, the lab case's, `saveAppointmentEdit` for Plan Appt, the discount plan subscription's.

For a plan the save makes, `$Saved` stands for its key; **the answer always has all plans**, so the program selects the new one by its number. The program keeps what is selected and marked by `ProcNum` or `ProcTPNum`, as it does now.

Today most of these are followed by the module twice over: `ModuleSelected`, then `FillMain` for the plan that was selected (CT 1224, 1247, 1314, 1348, 2251 and others). With the answer in hand both are drawing only.

## 1.12 The buttons, one by one

| Button | Reads today | Then |
|---|---|---|
| Double click on a current row | the procedure, then Edit Procedure's own | `getProcedureEditData`, as extended in [READS-CHART](READS-CHART.md). **What the procedures before it use up** (the loop list, CT 1196) is given to the window today and changes its estimates: the service works it out, with `TreatPlanNum` of `previewClaimEstimates` ([how](#published-since)) |
| Double click on a saved row, on a plan | part 2 | |
| Priority | the module | the save, with the screen |
| PreAuthorization | each selected procedure singly, the family's coverage | `createClaimsFromProcedures` asks and checks itself; for the choice of a plan `getFamilyModuleInsurance`. What the button checks before (not billed to insurance, one clinic, one place of service) it must refuse with the same texts |
| Discount | the selected procedures, ortho links | the rows have `ProcDiscount`; `discountProcedures` asks and leaves out the ortho ones |
| Update Fees | nothing before it; the direct way reads fees, ortho cases, estimates | `updateTreatPlanFees` |
| Save TP | the plan's attachments, and in a bridge's mode the visit's procedures | nothing: `saveTreatPlan` |
| Delete | the procedures, for the question | the rows have all the question names; `deleteProcedures` refuses what may not go |
| Plan Appt, Plan + Release | **the whole progress notes with the appointments, to count the planned ones** (CT 2965), the procedures | `createPlannedAppointment` numbers it itself: nothing is read. `PlannedAptNum` is in the rows |
| Lab case, Consent | codes of the selected procedures | the rows have `CodeNum` |
| Add Procs | the target plan again, quick buttons | the list; `createProcedures` checks the target |
| E-mail | the patient, the clinic's e-mail address | the patient's `Email` and `ClinicNum` in the answer |
| Insurance Remaining (Canada) | its own window | `getPatientInsuranceSummary`, with the family amounts and `ServiceLimits` ([step 5](#the-package-what-is-built-in-which-order)) |

**Print, e-mail and sign draw the tooth chart:** all procedures of the patient with their status (completed ones when "Show Completed" is checked), tooth marks and ortho hardware. That is the part `ToothChart`, the same shape as in `getChartModule`, asked for **only then** with one call. The sheet's other fields are of the
patient, the benefits (`TreatPlanBenefitsFamily`, `TreatPlanBenefitsIndividual`: `Summary`) and the practice.

# Part 2. The plan windows

## 2.1 Edit Treatment Plan, a saved one (`FormTreatPlanEdit`)

**Today:** the plan again, the names of the presenter and of who entered it (in memory), the responsible person, the document: 2 to 4 trips. **Then 1 call,** `getTreatPlan`: it must be asked again, because the patient may have signed meanwhile on a tablet.

`getTreatPlan` has the row, the declines and an `ETag`. **CLOSE (API), to add:** `ResponsPartyName` as parts; `Document` with `DocNum`, `Description` and `IsFileThere` (null when the document's row is gone: "Missing Document"). `IsFileThere` is asked of the storage by the service; today the computer looks in the folder itself.

- **Rights:** all is shown to whoever may open the module. `TreatPlanEdit` by `DateTP`, `TreatPlanSign` for the heading alone, and `TreatPlanPresenterEdit` make the buttons grey, in the program, from the rights in memory.
- **View document:** the file with the operation of the images.
- **Delete and Save ask nothing before.** Today Save looks once more whether the plan was signed or deleted meanwhile (`GetSaveProblem`); 409 `plan_signed`, 404 and 412 say it.
- **The presenter's list** is in memory: users without a clinic limit, or whose own clinic is the one that is chosen.

## 2.2 Edit a row of a saved plan (`FormProcTPEdit`)

**0 calls:** the row is in the module's answer with an `ETag` of its own (`ETags`), and the save is refused when the plan was signed or the row changed. Today it reads nothing either, but saves over a colleague's change. **CLOSE (API):** the row's `ETag` in the answer.

## 2.3 Edit Treatment Plan, a current one (`FormTreatPlanCurEdit`)

**Corrected on 2026-12-28:** the module's answer does not serve this window. It lacks the attachments of the plans whose rows it leaves out, and it can be older than the plan. An operation of its own, `getTreatPlanEdit` (`GET /patients/{PatNum}/TreatPlanEdit`), comes with the specification: the plan whole with its ETag, the number of the unassigned plan, whether the patient has a discount plan (a new
plan's type), and every planned procedure with its appointments and the plans it is on. One call when the window opens. The rest below holds but the save.

**Today 5 trips:** the plan, the unassigned plan, all attachments of the patient, all planned procedures, their appointments. The module's answer has all of it when every current plan has its rows: **0 calls**, drawn from the module when it is up to date ([4.1](../specs/api-reads.md)), else the module's GET.

- **Two lists:** the plan's procedures; and every other planned procedure of the patient. Each row: status, tooth, surface, code, words, **how many plans it is on**, and the appointment's letter. For that the answer needs the planned procedures that are on **no** plan too; after `synchronizeTreatPlans` there are none (they are on "Unassigned").
- **Order:** `ProcedureLogic.SortProcedures`, not the plan's.
- **For the active plan** a procedure on an appointment or a planned one always belongs to it, whether attached or not.
- **A new plan** (New TP) has the heading, the practice's note and the type from memory and the discount plan: 0 calls.
- **OK reads the planned procedures again today,** so that one completed meanwhile is not put back. `saveTreatPlanEdit` refuses what is no longer planned (422 `not_planned`), so the window asks `getTreatPlanEdit` once more at OK and takes it off itself. The same answer has the plan and its ETag: the save reads nothing else.
  It also says which procedures are on the plan by now: one that somebody else put on it since the opening is saved with the others, and one that they took off stays off.
- **Go To appointment** opens Edit Appointment ([READS-APPT](READS-APPT.md)); on closing, the lists are not filled again today ("consider refreshing data"). **CLOSE (program):** with the event they are, except while procedures were moved and not saved.

## 2.4 Sign Treatment Plan (`FormTPsign`)

**Today:** the plan, its rows twice, the document, and for the picture everything of the printed plan. **Then 1 call:** `getTreatPlanModule` with `TreatPlanNum=` and `Parts=ToothChart`, and in it for this one plan also the signatures (`Signature`, `SignaturePractice`, `SigIsTopaz`, the typed names and times).
Proposed as a part of its own, **`Signatures`**, which is refused without `TreatPlanNum`.

- **What is signed is what was read.** The signature is bound to the note, the date and each row's words and patient amount, in that order. So the rows in the answer must have the exact text and the exact amounts as stored, without rounding or trimming, in the order of `ItemOrder`. The window signs these rows, and `signTreatPlan` compares them with the stored
  ones: `ETag` of the plan and `Rows`.
- **The two boxes show stored signatures:** whether each is still valid is worked out by the program from those rows (the tablet's format needs the program's own component). **The line ends** of the note count for it: the answer must not change them.
- **A declined plan** is refused before the window opens, from the list of plans; `signTreatPlan` refuses it too.
- **"Already signed and saved to PDF"** and **"cannot find the saved copy"** need `IsFileThere` of the plan (1.3): no further trip.
- **After signing** the module is the screen of `signTreatPlan`: other plans can be declined and this one made active by it, so the list of plans changes as a whole.
- The PDF is drawn by the program and sent with the save, as now. For the time of the signature the program takes the answer's `ServerDateTime` and its own clock's difference to it, no longer a trip (`MiscData.GetNowDateTime`).

## 2.5 Discount (`FormTreatmentPlanDiscount`)

**0 calls:** the preference for the percentage, and `ProcDiscount` of the selected rows for the question whether to overwrite. `discountProcedures` says how many were left out for an ortho case.

**Decided:** the percentage is taken from the fee that the plan shows, the fee times the units (owner, [2026-12-27](../decisions/owner-questions.md#privacy-on-screens-clinics-blockouts-forms-and-lists-2026-12-27-second-round)). `discountProcedures` does so, and so does the program (`Procedures.GetPercentDiscount`), which took the fee of one unit when this was compared. Both give the same cents: fee x units x percent / 100 to the cent, half a cent away from zero (33.35, 1 unit, 10 %: 3.34; 12.35, 3 units, 15 %: 5.56).

## 2.6 Add Procs (`FormTreatPlanAddProcs`)

**0 calls:** quick buttons (`procbuttonquick`: a list of `getReferenceData`), codes and priorities are in memory. Today OK looks at the target plan again; `createProcedures` does it and answers with the reason.

## 2.7 The discount plan windows

They are opened from Family and from the lists, not from the plan, but their figures are the plan's.

| Window | Today | Then |
|---|---|---|
| **Discount Plans** (`FormDiscountPlans`) | all plans, then the number of patients of each | `listDiscountPlans` with **`PatCount`** for each (**CLOSE (API)**), and `IsHidden` as a filter. By hidden, then description. The program can hide by itself: 1 call at opening, 0 for the box |
| **Edit Discount Plan** (`FormDiscountPlanEdit`) | the number of patients, and with up to 10,000 all their names for the box | `getDiscountPlan` with `PatCount`; the names, each once and in order, only when the box is opened (**CLOSE (API)**: `listDiscountPlanSubs` has numbers only) |
| **Merge** (`FormDiscountPlanMerge`) | nothing but the list for the choice | as is |
| **Discount plan of a patient** (`FormDiscountPlanSubEdit`) | the plan, the patient's name, at OK the present subscription | `getDiscountPlanSub` with the plan and the name in one answer; from Family 0 calls, `getFamilyModule` has both. `saveDiscountPlanSub` checks for another subscription itself |

The number of patients counts subscriptions, whatever their dates, without deleted and deceased patients, as now (`DiscountPlans.GetPatCountsForPlans`); so does `PatCount`.

# Part 3. For the program

- **Every word, colour, column and box;** the sums; which plan is selected; the marks of the provider's decision; the printed sheet.
- **Open at once:** the frame, then the list of plans and rows together. Nothing is estimated on the computer any more: `GetActiveTpPlanTpRows` and `GetLoadActiveTpData` go, and with them 83 reading methods of this module.
- **The date box** is the only setting that asks.
- **Going back to a patient** within the session: the last answer may be shown at once and is checked with `If-None-Match`; the figures change with the day, so an answer of yesterday is never shown.

# Part 4. Our faults, which go with the move

1. 1.6, 1 and 2: the boxes' dates; 1.8: "Unknown" for a carrier that is known.
2. **Fixed. The Sort tab and Edit Procedure:** the list for the loop (CT 1196) and Update Fees go by the preference, as the stored estimates do (1.6, 3).
3. **Refresh and leaving the date box** read the patient's discount subscription again and not its plan (CT 505): after a colleague changed it, the rows and the box go by the new subscription with the former plan, or none, until the whole module is read.
4. **A saved row is stored over a colleague's change** (2.2).

# Part 5. What to measure

Another patient by cable and Wi-Fi, with 2 current plans of 15 procedures, 6 saved ones and two coverages; the same with a family limit and 6 members; 5 current plans of 40. The answer's size (estimate: 25 KB for the first, 8 compressed). Where the first is above 40 ms in the service, the inactive plans' rows are what to leave out first.
