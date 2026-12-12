# TP-DECLINE: declined treatment plan options (built)

Design: [declined-treatment-plans.md](../specs/declined-treatment-plans.md), from the owner's decision of 2026-12-10 (the patient signs one of
several saved options; "I still want a record of rejected options"; "allow patient changing minds", met by saving the option again). Asked
for by the clearinghouse session, which builds the OpenPMS API's side (it writes the record).

## Done

- **The record:** fork migration step `2026121001`, `db/migrations/2026121001_treatplan_declined.sql`: the fork-only table `treatplandecline`
  (`TreatPlanDeclineNum`, `TreatPlanNum` unique, `TreatPlanNumChosen`, `DateTDeclined`), declared in `TreatPlanDeclineTables` (a
  `ForkTableSet`); `db/init/new-database.sql` regenerated (467 tables, level 2026121001); the adoption allow-list and runbook name it. Open
  Dental's `treatplan` is unchanged. The API is the only writer.
- **The reader** (`TreatPlanDeclines`, new): the patient's declines (Middle Tier: on the server), the chosen plan's heading and Sign's refusal.
- **The plan list's columns** (`TreatPlanListGrid`, new; owner, 2026-12-11: "Have it as its own column. Same for other data too instead of
  jamming everything to the heading"): Open Dental's Date, Status, Heading and Signed, then Declined and Chose when a plan is declined and Resp
  Party when a plan names a responsible party (Open Dental added it under the heading); the list scrolls sideways when it has more than four.
- **The Treatment Plan module** (`ControlTreat`): `FillPlans` reads the declines with the plans and fills the list from `TreatPlanListGrid`;
  **Sign** refuses a declined plan with the reason. The plan list is 200 px wider (owner, 2026-12-11: "You can make the section wider
  too"); the buttons, the Show/Sort/Printing tabs and Pre Authorizations beside it moved 200 px right (`ControlTreat.designer.cs`).

## Choices made

- **No reopen in the program:** clearing a decline would make the program a second writer of the API's record; a patient changing their mind
  is met by saving the option again (agreed with the clearinghouse session, recorded in the Architecture decisions, 89ca24a).
- **A message box for the refusal**, as the module's other Sign refusals; no picture of it in the gallery (its text is in the tests).

## Tests

- `ForkMigrationTests` `TreatPlanDeclineStepTests`: the step and its level, the statement held to the declaration, the fork table and its
  unique key, the adoption list, README, design and `new-database.sql` naming it; on a scratch database the table as declared, a second run
  keeping the rows, a plan declined at most once.
- `BTPTests` `TreatPlanDeclineTests`: the columns, the cells and the refusal; the lookup reading only the patient's plans on the scratch database.

## Gallery

G-TP-DECLINE (`tests/UiRefreshTests/TreatPlanDeclineGallery.cs`, `OPMS_TPDECLINE_GALLERY`): the Treatment Plan module and its plan list
cropped (after: scrolled to the start and to the end), before and after, at 100% and 150%, for a fictional patient offered three options
who signed one and later another, with a responsible party. Approved by the owner on 2026-12-11 (`approved.tsv`).
