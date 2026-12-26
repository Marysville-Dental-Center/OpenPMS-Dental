# BUGS-PROCS: the bugs of procedures and treatment plans (built)

The bugs found while the areas were read for the move to the OpenPMS API: section 9 of [api-procedures.md](../specs/api-procedures.md#9-bugs-found) (P below) and of
[api-treatment-plans.md](../specs/api-treatment-plans.md#9-bugs-found) (T below), which say for each exactly what the program does now. The owner, 2026-12-22: "fix all bugs as you find
them", and "avoid fixing bugs twice, but they do need to be fixed in the end": a minor fault in saving code that the API replaces is fixed there, and its line says what the API must do.

## Fixed in the program

| Bug | What changed | Files | Test |
|---|---|---|---|
| T1 to T4 | Sign TP: the rules moved into `TreatPlanSigning`. Only what the user changed is written; a changed typed name stores the other signature again under the new key; no date once cleared; a pad's signature this computer cannot read is never erased | `FormTPsign`, `Misc/TreatPlanSigning.cs` (new) | `TreatPlanWindowDbTests`, `PlanBugsDbTests` |
| T5 | Only changed columns are written, against the plan as read when the window opens; refused with a message when the plan was signed meanwhile | `FormTPsign`, `FormTreatPlanEdit`, `FormTreatPlanCurEdit`, `ControlTreat`, `TreatPlans` | `TreatPlanWindowDbTests`, `PlanBugsDbTests` |
| T8 | The question of Update Fees says what it does | `ControlTreat` | none: words |
| T10 | Edit Treatment Plan works on its own copy | `FormTreatPlanCurEdit` | `TreatPlanWindowDbTests` |
| T11 | The Chart's New TP takes the discount plan's type | `ControlChart` | none: one value, as the Treatment Plan module's |
| T12 | The Chart's priority click writes priorities only | `ControlChart`, `TreatPlanAttaches` | `PlanBugsDbTests` |
| T13 | Both other ways to drop a discount plan set the plans' type | `ControlFamily` | none: two calls in a module that shows a message there |
| T14, T15 | The audit's discount amounts in the plan's order; a missing discount plan gives none and stops nothing | `TreatPlans`, `TreatmentPlanModules`, `Fees`, `ControlFamily` | `PlanBugsDbTests` |
| T16, P9, P12 | Orthodontic case by the procedure's own number, its schedule by the case's link (seven places) | `OrthoSchedules`, `Procedures`, `Claims`, `TreatmentPlanModules`, `ControlTreat`, `FormProcEditAll` | `ProcedureBugsDbTests` (the lookup) |
| T17 | Treatment plan and account signals: any of the batch, none without a patient | `FormOpenDental`, `ControlAccount`, `Signalods` | `PlanBugsDbTests` |
| T19 | The note is saved before Sign TP opens | `ControlTreat` | none: one call before the window |
| P1 | First visit date from the Chart's Set Complete | `ProcStatusChange` | `ProcedureBugsDbTests` |
| P2 | The fee question reads only | `Procedures` | `ProcedureBugsDbTests` |
| P3, P4 | Edit Procedure writes nothing before its last check; the first visit date goes with the save | `FormProcEdit` | `ProcedureBugsDbTests` |
| P43 | The Chart's change of a completed procedure's status sets the appointment's day, without its time: the Audit Trail named a date changed to itself | `ProcStatusChange` | `ProcedureBugsDbTests` |
| P5 | An appointment deleted by someone else counts as none | `FormProcEdit`, `FormProcEditAll`, `Procedures`, `ProcStatusChange` | `ProcedureBugsDbTests` |
| P25 | Ungroup leaves an unsent preauthorization as it is | `ProcMultiVisits.UpdateClaimsAfterUngroup`, `FormMultiVisitGroup` | `ProcedureBugsDbTests` |
| P26 | Edit Procedure sets the first visit by the procedure's date, not today | `FormProcEdit` | none: in the window |
| P27 | Update Fees works out the discount plan's amounts from the new fees | `ControlTreat` | none: in the module; `DiscountPlanTests` cover the amounts |
| P7, P24 | The sales tax of a completed appointment takes the procedures as stored | `ControlAppt`, `FormApptEdit`, `Procedures` | `ProcedureBugsDbTests` |
| P10, P23 | HL7 `PR1`: a refused tooth refuses the procedure; the range goes into `ToothRange` | `MessageParser` | `ProcedureBugsDbTests` (the range) |
| P11, P18 | Banding date by the banding only; a case without its schedule can be deleted | `OrthoCases` | `ProcedureBugsDbTests` |
| P13 | Links of a deleted group note do not count | `ProcGroupItems` | `ProcedureBugsDbTests` |
| P14, first half | No sales tax on a broken appointment procedure deleted by Cancel | `AppointmentL` | none: one condition between two windows |
| P15 | A screening logs what it completes as completed; a planned sealant gets the common completion | `Screens` | `ProcedureBugsDbTests` |
| P16 | Check mode records no fixes | `DatabaseMaintenances` | `ProcedureBugsDbTests` |
| P17 | Scheduled and planned appointment descriptions | `Appointments` | `ProcedureBugsDbTests` |
| P19, P22 | Planned appointments are deleted after the procedures, and only the empty ones | `FormApptEdit`, `Appointments` | `ProcedureBugsDbTests` |
| P20 | A multi-visit group changes claims only when it is in process, never preauthorizations | `ProcMultiVisits` | `ProcedureBugsDbTests` |
| P21 | A refused delete keeps the lab fees (Canada) | `Procedures` | `ProcedureBugsDbTests` |

T19, P22 to P27 and P43 were found on the way, P25 to P27 from the API session's questions after the gate below, P43 by the comparison of the program with and without the API.

## Fixed in the API, not in the program

P6 (log lines nobody caused), P8 (an auto code accepted on a completed procedure has no audit line), T9 (attachments of a deleted inactive plan), T18 (removing the presenter has no audit
line). P20 also needs the API's own change in `multivisit.rs`, which serves the claims where that area is on.

## Not a bug

None.

## Waiting

T6 and T7 (a plan signed by the practice alone, the note of a saved plan) are question 2 of [api-treatment-plans.md](../specs/api-treatment-plans.md#10-questions-for-the-owner). P14's second
half, the transfer of prepayments, is fixed with the appointments.

Two saves at the very same moment are not excluded: the windows read the plan again right before they write. The API's lock closes that.

## Tests

New: `tests/BPROCTests/ProcedureBugsDbTests.cs` (18), `tests/BPROCTests/TreatPlanWindowDbTests.cs` (8; the windows are built and driven unshown, `WindowRig.cs`) and
`tests/BTPTests/PlanBugsDbTests.cs` (7). Run once with the fixes taken out, 24 of the 33 failed: every one of T1 to T5, T10, T14, T15, P1 to P5, P11, P13, P15 to P18, P20 and P21. The
other nine test methods that are new with the fix (T5's note, T12, T17, the pad's signature, P7, P10, P12, P19), so there was no old code to run them on.

The gate (full build with analyzers, 34 assemblies, 2026-12-22): 7,477 tests, 7,321 passed, 155 skipped, 1 failed: `ProjectFileTests.DirectWriterTests`, one direct write of `treatplan`
more than its list. That write was then folded into the existing one (`UpdateNote` calls `TreatPlans.Update`), and the build with `ProjectFileTests`, `NoHqTests`, `BTPTests` and
`BPROCTests` run again: 438 tests, 436 passed, 2 skipped, 0 failed.

## Release notes (proposed)

- Treatment plans: opening Sign TP and saving no longer invalidates or erases a signature, and signing for the practice no longer invalidates the patient's.
- Treatment plans: a note or a change made at the desk no longer erases a signature the patient made on a tablet or the website meanwhile; the program says when a plan was signed while it was open.
- Treatment plans: a cleared signature no longer shows a signing date.
- Chart: Make Active followed by Cancel no longer leaves two active plans; setting a priority no longer takes procedures off a plan; New TP follows the patient's discount plan.
- Dropping a discount plan brings the insurance columns back in the Treatment Plan module, and the discount amounts near the annual maximum follow the plan's order.
- Set Complete in the Chart sets the patient's first visit date; a broken appointment does not.
- Edit Procedure: a refused or cancelled save no longer leaves changed payments, adjustments, claim dates or a first visit date behind.
- Grouping procedures of several visits no longer sets claims and preauthorizations to In Process when nothing is in process, and ungrouping no longer holds a preauthorization.
- Update Fees gives the discount plan's amounts of the new fees at once.
- The sales tax of a completed appointment has the right date and clinic, and none is left when the broken appointment procedure is cancelled.
- Deleting procedures from an appointment no longer deletes a planned appointment that still has procedures.
- Screenings: a planned sealant that is completed gets its default note and estimate, and completed procedures are logged as completed.
- Orthodontic cases: estimates use the case's own schedule, and a debond on the schedule no longer changes the banding date.
- Canada: a procedure that may not be deleted keeps its lab fees.
