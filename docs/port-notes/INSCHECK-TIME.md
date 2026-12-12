# INSCHECK-TIME: the insurance check at the time set in Scheduled Processes (built)

Design: [consistency-fixes.md](../specs/consistency-fixes.md), section 3 (F6), decided with the owner's answers of 2026-12-11 (section 7,
"all recommended"; the API's answer A3: the job does Check annual max, Check deductible and Change effective dates, and reads but does not
act on Create adjustments and Change insurance history). The API part is the specification change in OpenPMS-Dental-API `0f4313d` (with F2
and `Latest`) and the service's build (OpenPMS-Dental-API-Service `cf674f6`); the program side is built here. The pin stays at `0f4313d`,
whose client already has `WorkflowJob.TriggerFrom`. No schema change: the `scheduledprocess` rows stay the program's, the API only reads them.
How-to: [See and set up the practice's workflow](../how-to/use-the-workflow-window.md#the-insurance-check-runs-at-the-practices-times).

## Done

- **The logic** (`OpenPmsDentalBusiness/Api/Workflow/InsuranceCheckSchedule.cs`, new, no window code): `GetView` (the lines, the last-run
  cells and which boxes are enabled, for each case below); `Read` (off the UI thread: the capabilities, then `listWorkflowJobs` with
  `JobType=InsuranceCheck` when the feature `PracticeSchedule` is served and the user may list jobs; an API failure is logged with its status
  only and left out); `IsServed`; `IsTriggerFromPractice`, `IsTypeFromPractice`, `RemoveTrigger`, `GetTriggerForPractice` and
  `GetJobScheduleText` for the job form. `ApiWorkflow.ListJobs(jobType)` sends the query.
- **Scheduled Processes** (`FormScheduledProcesses`, Open Dental's window, U11): a line at the top, and the window 56 px taller with the grid,
  Add and the Ins Verify Batch group moved down under it. With the API as the default eligibility clearinghouse and an API address on this
  computer, the line first says "Reading the OpenPMS API's insurance check...", then, the API serving `PracticeSchedule`: "The OpenPMS API
  runs Ins Verify Batch at the times set here (Workflow Setup turns it on or off)." or, with no Daily Ins Verify Batch row, "No time is set:
  the OpenPMS API runs no insurance check until one is added."; **Time of Last Run** of the Ins Verify Batch rows is the job's `LastRunAt` in
  practice time (blank when it has not run); **Create Adjustments** and **Change Ins History** are greyed while the API does not list
  `InsBatchVerifyCreateAdjustments` and `InsBatchVerifyChangeInsHist`, with "The OpenPMS API does not create adjustments or change insurance
  history yet." under the group (each comes back with its feature). Every case ends with "Open PMS does not run Recall Sync or Statements."
  (question 5); since [SP-RECALL](SP-RECALL.md) that second line is Recall Sync's own (`RecallSyncSchedule`). Add, Edit and Delete of rows are unchanged; the edit window (action, Daily, time) offers only what the job honours.
- **The job form** (`FrmWorkflow`, `FrmWorkflowForm`, WpfControlsOD): a job whose `TriggerFrom` is `Practice` gets no trigger or schedule
  editor; a line under the fields gives its schedule ("Schedule: daily at 5:00 AM and 1:00 PM (practice time), the Ins Verify Batch times in
  Setup > Advanced Setup > Scheduled Processes.", or that no time is set and the job runs only with Run now), with **Scheduled Processes...**
  (Alt+S) opening that window (`WorkflowWindowContext.ActionOpenScheduledProcesses`, set by `FormOpenDentalWorkflow`). Saving sends no
  `Trigger` for an edited job, and exactly `{"Kind": "Schedule"}` for a new insurance check. A `422` `trigger_from_practice` is shown as
  "This job runs at the Ins Verify Batch times in Setup > Advanced Setup > Scheduled Processes: change them there." (`WorkflowView.GetMessage`).
- **Jobs grid:** **Next run** of a Practice job with no time set reads "No time set".
- **An empty Settings box left out** (`WorkflowSchemas.RemoveEmptySettings`): a job type whose settings schema names no setting (the
  insurance check takes the program's own) no longer shows a read-only `{}` box; a value that holds something is still shown, read only.
- [ui-organization.md](../specs/ui-organization.md) #56; the layout snapshot and the element inventory (`UI-13-inventory.tsv`); the how-tos
  (the Workflow window's new section, the clearinghouse how-to's eligibility line) and their picture; CH-API section 5's sentence; the
  roadmap; the release notes.

## Gating

- **Scheduled Processes** reads the capabilities: the feature `PracticeSchedule` on `/workflow/jobs` decides the lines, the cells and the
  boxes. An older service gets "The OpenPMS API runs Ins Verify Batch on its own schedule (Setup > Manage > Workflow)." and nothing else
  changes (the boxes stay as they were), as the design says.
- **The job form** is gated on the job's own `TriggerFrom`: an older service sends none (`Job`), so its insurance check keeps the schedule
  editor it had. A new insurance check is treated as the practice's when the feature is served or the list already holds a Practice job of
  that type.

## Choices where the code differed from the design

- **Lines for the cases the design did not name:** no API address on this computer ("The OpenPMS API runs Ins Verify Batch. This computer
  has no OpenPMS API address, so its schedule and last run are not shown here."); the API not reached (the same, "It could not be
  reached"); while reading; and after the served line, "Workflow Setup shows its last run." without Workflow Setup (the design's text), "Workflow
  Setup has no insurance check yet: add one there." with no job, "The insurance check is off in Workflow Setup." when it is off.
- **Without the API as the eligibility clearinghouse** the line is "Open PMS does not run these processes itself. With the OpenPMS API as
  the eligibility clearinghouse, the API runs Ins Verify Batch." (question 5's answer, said for every row); with the API, the Recall Sync and
  Statements line is always the second line.
- **The boxes' note** names the two boxes ("does not create adjustments or change insurance history yet") rather than "these two".
- **The job form's schedule line and button go under the fields,** not in a Trigger group: the trigger is taken out of the schema and value
  (`RemoveTrigger`), so no empty or greyed boxes are drawn and nothing of it can be sent. The line's wording is the design's "Set in Setup >
  Advanced Setup > Scheduled Processes" with the times the API reports.
- **Last run in practice time** (`WorkflowTime`, as the Workflow window shows times), not the computer's.
- **The read is one call** (`listWorkflowJobs?JobType=InsuranceCheck`) after Load, with Workflow Setup and Security Admin read on the UI
  thread first (as `WorkflowAccess` needs); the window is usable meanwhile.
- **Tests of `GetView`** are in `tests/INSVERIFYTests/InsuranceCheckScheduleTests.cs` (no database; the design named
  `ClearinghouseApiDbTests`, which uses the scratch database `GetView` does not need).
- **The empty Settings box** (above) is not in the design: the job form drew `{}` read only for the insurance check, which staff cannot use.

## Not done

- **Create Adjustments and Change Ins History** are not done by the API's job (A3): the program greys them until the API lists their features.
- **Statements** are still run by nothing (SP-STMT); Recall Sync is the OpenPMS API's job since [SP-RECALL](SP-RECALL.md).

## Tests

- `INSVERIFYTests`, `InsuranceCheckScheduleTests` (6): not the API; no address, not reached and an older service (line only, boxes
  unchanged); served with two rows, the last run and the greyed boxes; no row; no Workflow Setup, no job, the job off; the features enabling
  the boxes.
- `OpenPmsApiTests`, `WorkflowFormTests` (2 new): the Practice job's form has no trigger fields or Settings box and sends no `Trigger`; a
  trigger sent is `422` in plain words, and a new insurance check sends exactly `{"Kind": "Schedule"}`. `FakeWorkflowApi` answers as the
  service of `cf674f6` does (`TriggerFrom`, the derived `Trigger.Schedule`, `JobType` filter, the `422`).
- `UiRefreshTests` and `OpenPmsApiTests`' window gallery draw the new states (`InsCheckTimeGallery`, `WorkflowWindowGallery`).

## Gallery

G-INSCHECK-TIME, 100% and 150%: Scheduled Processes (FitGallery, `OPMS_UI_INSCHECK_GALLERY_STATE` = `served`, `no-setup`, `no-time`,
`older`, `not-api`; before: the window as it was, with the same rows) and the insurance check's job form (WorkflowWindowGallery,
`job-form-practice`, `job-form-practice-no-time`; before: the schedule editor and the `{}` Settings box).
