# SP-RECALL: the recalls area through the OpenPMS API (built)

2026-12-12. Design: [scheduled-processes-api.md](../specs/scheduled-processes-api.md), sections 3 and 6, with the owner's answer to question 1
("Whole area (Recommended)": the recalls area moves to the API whole) and the two answers of section 3 (Procedure Code Tools' Recall Types
reset "Remove it (Recommended)"; Database Maintenance's two recall repairs "Move them to API (Recommended)"). The API part is the
specification (OpenPMS-Dental-API `5c8de69`, the recall operations, the `RecallSync` job and the feature `RecallsArea`; `192424f`, the two
repairs `repairRecallsWithMissingType` and `repairRecallTriggersWithBadCode`) and the service's design (OpenPMS-Dental-API-Service
`e04e8c6` and `8257909`, `docs/recalls-area.md`; its section 8 is the call-site table this package was built from). The service's own session
builds it. The client's pin is OS-EMAIL's `4a16456`, which holds `192424f`; the recall operations are added to `operations.txt`.

## Done

- **The area** (`OpenPmsDentalBusiness/Api/ApiRouting.cs`): `ApiArea.Recalls`, with its operations (the 19 recall operations and
  `getSettingValues` / `updateSettingValues`) and the feature `RecallsArea` on `/recalls` (`ApiRouting.GetFeature`, as OS-EMAIL's areas); an area is
  served only when every operation is listed **and** its feature is. A computer with no address, an API that does not answer, or one that does not list
  `RecallsArea`, gets `ApiAreaUnavailableException`: "The OpenPMS API does not serve the recalls area in a version this program can use, so
  the recalls area cannot be used until it does. ..." There is no direct mode: the database methods stay for the tests only
  (`FuncIsRoutedOverride`). The routing level is the fork step `db/migrations/2026121231_recalls_routed.sql` (it changes no data), so a
  computer on an earlier release stops at the version guard and never writes the recall tables beside the API.
- **Every recall write goes to its operation** (`OpenPmsDentalBusiness/Api/ApiRecalls.cs`, the business methods route first), as the
  service design's section 8 lists them:
  - the recall rule after the program's own writes (procedures, appointments, insurance history, repeat charges, screenings, treatment
    plans, auto codes, merge): `Recalls.Synch` is `synchRecalls`, which sets the scheduled dates too, so the `SynchScheduledApptFull` that
    followed it in Edit Appointment, Other Appointments and the Chart is gone; alone after appointment writes it is `synchRecallsScheduled`;
  - Edit Recall's add, save and delete (`createRecall`, `updateRecall` with the recall's ETag, `deleteRecall`); blank dates and no status are
    sent as null;
  - Recalls for Patient's Set Perio and Set Prophy (`switchRecallType`; a new Perio recall `createRecall`);
  - the Recall List's statuses after sending and Set Status (`setRecallStatuses`, all in one call; the program keeps writing its commlogs); the ASAP list's
    Remove (`updateRecall`, `Priority`);
  - a patient's status from Edit Patient, the Patient Status Tool, automations, the prospective operatories and the Family module's delete
    (`applyPatientStatusToRecalls`, after the patient is saved, only when the change can change the recalls);
  - Recall Type Edit (`createRecallType` / `updateRecallType`, `setRecallTypeTriggers`, `applyRecallTypeInterval`,
    `deleteRecallTypeRecalls`);
  - the automatic Prophy and Perio switch: the API's setting `Recalls.SwitchProphyPerio` (part `Recalls`, the same `forksetting` row), read
    and saved with `getSettingValues` / `updateSettingValues`.
- **Recall Types' Sync** (`FormRecallTypes`; the logic in `OpenPmsDentalBusiness/Api/RecallSynchFollower.cs`): Sync starts the API's
  `RecallSync` job (`synchAllRecalls`) and the line under the grid follows it from `getRecallSynchProgress` every 1.5 seconds, off the UI
  thread ("Recall Sync: 1,250 of 5,000 patients (25%), 3 recalls added, 1,020 changed."). A run already going (another computer's, or the
  nightly one) is followed, not started twice; a job turned off in Workflow Setup says so. Closing the window stops following, not the run;
  the window follows a run in progress when it opens. When the API cannot be used, Sync and the switch are greyed, the line says "Recall Sync
  and recall changes need the OpenPMS API, which cannot be used now." and a message gives the API's reason once.
- **Scheduled Processes** (`FormScheduledProcesses`, `OpenPmsDentalBusiness/Api/Workflow/RecallSyncSchedule.cs`): with the feature
  `RecallSync` listed, the second line says "The OpenPMS API runs Recall Sync at the times set here." (or that no time is set, the job is
  off, or Workflow Setup has none yet) and the Recall Sync rows' Time of Last Run is the job's last run in practice time; else, as before,
  "Open PMS does not run Recall Sync or Statements." The read happens whenever this computer has an address, not only with the API as the
  eligibility clearinghouse. The insurance check's line no longer speaks for Recall Sync.
- **Workflow Setup** (`FrmWorkflow`): the `RecallSync` job is a practice job like the insurance check: its form shows the Recall Sync times
  of Scheduled Processes read only, with **Scheduled Processes...**; the texts name the job's own action
  (`InsuranceCheckSchedule.GetScheduleText`, `GetTextScheduleFromPractice`).
- **Database Maintenance**: "Recalls with invalid recall types" and "Recall triggers with bad codenum" call
  `repairRecallsWithMissingType` and `repairRecallTriggersWithBadCode` (`Mode` `Check` or `Fix` as the check is run), and print the program's
  lines with the API's counts; a refusal prints one line with the API's message, never an exception out of the run.
- **Removed:** Procedure Code Tools' **Recall Types** reset and `RecallTypes.SetToDefault` / `SetToDefaultCA` (owner: recall types are the
  practice's reference data, kept as reviewed SQL), with its rows in the UI data (grid-hand, runtime texts, layout snapshot, the hand
  fit list); the program's own Sync All (its batches and threads), the patient-status recall updates, the interval reset, the delete of a
  type's recalls and the switch's decision code (`RecallProphyPerioSwitch` keeps only the setting's key): the API holds the one recall rule.
  The program's security log lines for recall changes are gone with them: the API writes each one (its wording, "from the API").

## Choices where the code differed from the design

- **A follow-up sync that fails does not undo the write before it:** the procedure, appointment or patient is saved by the program; when the
  `synchRecalls`, `synchRecallsScheduled` or `applyPatientStatusToRecalls` that follows is refused or the API does not answer, the
  program logs it (patient number and the API's code only) and goes on; the nightly Recall Sync puts the recalls right. A write of the
  recalls themselves (Edit Recall, Recall Types, statuses) shows the API's message and keeps the window open.
- **The Family module's delete** applied the old status rules in two loops of its own; it now goes through `Patients.UpdateRecalls`, like
  every other status change, so the API writes the recalls' log lines.
- **The unavailable message** does not fit the line under Recall Types' grid: the line gets a short text and the reason comes once in a
  message.

## Not done

- **Patient merge** still moves the merged patient's recalls with the generic merge of every patient table (an UPDATE of `recall.PatNum`),
  then syncs through the API; the API's merge operation is a later package.
- **The grants** (`recall` INSERT and DELETE, `recalltype` INSERT and UPDATE, `recalltrigger` INSERT and DELETE, `commlog` INSERT) are the
  service's (`deploy/db-setup/api-grants.sql` there); the owner applies them before the deploy that lists `RecallsArea`.

## Tests

- `OpenPmsApiTests`, `RecallsApiTests` (new, against the fake API's recalls part `FakeRecallsApi`): the area, its step, operations and
  feature; refused without `RecallsArea` and without an address (nothing sent); each write to its operation with If-Match and nulls; the
  follow-up syncs logging a refusal; the patient status only when it can change the recalls; recall types, triggers (each code once),
  intervals and the delete (refused while triggers remain); Database Maintenance's two repairs in the program's words; the switch through the
  settings catalog; Recall Sync's start, following another run, the paused job, and following a run to its end.
- `OpenPmsApiTests`, `RecallSyncScheduleTests` (new): Scheduled Processes' line in each case; Workflow Setup's texts for the `RecallSync`
  job; the progress line's texts, the start refusals, and following with a clock the test steps (the wait, a failed read tried again,
  cancelling, reads that keep failing).
- Adjusted: `ApiAreaTests` and `ApiSettingsTests` (two areas), `InsuranceCheckScheduleTests` (the line without Recall Sync), `WiringSourceTests`
  and `RecallSwitchDbTests` (the switch is the API's setting; the decision tests `RecallSwitchDecideTests` went with the code to the service),
  `ForkSettingCacheDbTests`, `InsHistDbTests` (its recall test is the service's now), `FormLayoutTests` of `BPROCTests` (seven Procedure
  Code Tools options), the layout snapshot (Recall Types' line as wide as the grid). The fixtures `RecallT` and `RecallTypeT` write with the
  CRUD layer directly.

## Gallery

G-SP-RECALL: Scheduled Processes (Recall Sync served, off, no time), Recall Types (idle, running, done, the API unavailable) and Procedure
Code Tools without the Recall Types reset, at 100% and 150%. Approved by the owner (2026-12-12, "Approve"; the after pictures are rows of
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv)).
