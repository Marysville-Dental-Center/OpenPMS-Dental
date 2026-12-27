# OS-DATA: claim snapshots and the HIE export run by the OpenPMS API (program part, built)

Design: [od-service-jobs-api.md](../specs/od-service-jobs-api.md), section 4 (its "program part" paragraph), decided with the owner's
answers of 2026-12-12: the Preferences group always shows the trigger, run time and Enabled box; the Medicaid-only filter checks each
patient's own plans. The API part is the specification OpenPMS-Dental-API `437b82d` (job types `ClaimSnapshot` and `HieExport`, both
`TriggerFrom` `Practice`; `checkHieExportFolder`; features `ClaimSnapshot` and `HieExport` on `/workflow/jobs`), pinned here, and the
service design OpenPMS-Dental-API-Service `4832ff5` (`docs/service-data-jobs.md`), built by that repository's session. No schema change:
the `preference` rows and the `hieclinic` and `hiequeue` tables stay the program's; the API reads them.
How-to: [Take claim snapshots and export CCDs to the HIE](../how-to/take-claim-snapshots-and-export-to-the-hie.md).

## Done

- **The logic** (`OpenPmsDentalBusiness/Api/Workflow/DataJobs.cs` and `PracticeJobs.cs`, new, no window code): the Claim Snapshot groups'
  line (`GetClaimSnapshotText`), HIE Setup's line (`GetHieText`, the job whose `Settings.HieClinicNum` is the setting's), the job forms'
  schedule lines, `Read` (off the UI thread: the capabilities, then `listWorkflowJobs?JobType=` when the feature is listed and the user
  may list jobs), `CheckFolders` (`checkHieExportFolder` once per different folder of the enabled settings; at most 200), the messages by
  `Reason` and the question before saving. `PracticeJobs` says, for each practice job type (the insurance check, claim snapshots, the HIE
  export), which window holds its schedule, the button to it, its Next run text with no schedule, and that New does not offer the HIE
  export. `ApiWorkflow.CheckHieExportFolder` sends the operation.
- **Setup > Preferences, Family - General and Enterprise > Family** (Open Dental's pages, U11): the Claim Snapshot group is always shown
  (it was hidden while the trigger was Claim Created), with **Claim Snapshot Enabled** in it on both pages, editable (it was read only on
  the Enterprise page and missing on Family - General), above the trigger and run time, and a line under them: snapshots off; taken when a
  claim is created or an insurance payment received ("the run time is not used"); or, with **Service - Specific Time**, "The OpenPMS API
  takes claim snapshots at this time." and the job's last run, or why it is not shown (no API address, not reached, not listed, no Workflow
  Setup, no job, paused, not run yet), or "This OpenPMS API does not take claim snapshots yet" from an older API. `ClaimSnapshotEnabled`
  is synced between the two pages and saved with the trigger and run time by `FormPreferences.SaveSyncedPrefs`. The commented-out direct
  saves and the hide code are gone (and the Enterprise page's helpers for a "hidden" preference, unused now). The group is 60 px taller;
  Family - General grows down (the page scrolls), the Enterprise page's Fee Schedule Groups box moves up into the box's old row.
- **Setup > Advanced Setup > HIE** (`FormHieSetup`, Open Dental's window): the check of the folder on this computer and its "Attempt to
  create?" (which tested the program computer, not the API's host) are gone. **Save** asks the API about the folder of each enabled setting
  off the UI thread; a folder it cannot use is named with the API's message and **Save anyway?** asked; an API that cannot be reached is
  said and asked the same; without an API address, or an API that does not export CCDs, Save saves (the line says why). A blank folder is
  still refused at once. A line under the time: "The OpenPMS API writes the CCDs into this shared folder every 5 minutes for an hour from the
  time shown." and the setting's job's last run (or why not), updated when the clinic or **Is Enabled** changes. The window is 48 px taller.
- **Workflow Setup** (`FrmWorkflow`, `FrmWorkflowForm`, WpfControlsOD): a claim snapshot or HIE export job (`TriggerFrom` `Practice`)
  gets no trigger editor; its form shows the schedule the API derived read only ("Schedule: daily at 11:30 PM (practice time), the run time
  in Setup > Preferences > Family - General (Claim Snapshot).", "Schedule: every 5 minutes from 9:00 PM to 10:00 PM (practice time), from
  the export time in Setup > Advanced Setup > HIE.") with **Preferences...** (Alt+F, Family - General) or **HIE Setup...** (Alt+H)
  (`WorkflowWindowContext.ActionOpenPreferences`, `ActionOpenHieSetup`, `GetActionOpenSetup`; `FrmWorkflowForm.TextScheduleButton`).
  **New** does not offer HIE Export. **Next run** with no schedule reads "Not at a set time" (claim snapshots) or "Setting off" (an HIE
  setting off). The 409s `job_required` and `job_made_by_implementation` are said in plain words (`WorkflowView.GetMessage`).
- **Unchanged:** the program's 13 HIE queueing sites (an insert is not the export); `HieQueues.ProcessQueues` and
  `ClaimSnapshots.CreateClaimSnapShotService` keep their code and tests, with no program caller (nothing is cut); the program still takes
  snapshots itself for Claim Created and Insurance Payment Received.
- **The reference documents for the API's port:** `tests/EhrTests/Golden/SummaryOfCare/` holds synthetic patients' summaries of
  care as the HIE export makes them (`EhrCCD.GenerateSummaryOfCare` without validation), made stable by `CdaGeneratedCcdTests.MakeStable`
  (GUIDs numbered in order, times `20261102093000-0500`, offsets `-0500`, codes outside HL7, CDC race, CVX and HCPCS `TEST000n`,
  `displayName` "TEST display", the SNOMED CT code before an allergy's type and a former smoker in the readable part "TEST code"), and
  each `value="yyyyMMdd"` of the export's day made `20261102` (`GenerateStableXml`): `SummaryOfCare-PatientA.xml` (with race and a
  vaccine) and `SummaryOfCare-PatientB-NonAscii.xml` (accents in the names and city); and the five `Rule-*.xml`, one for each case of
  [What the summary of care says](../specs/od-service-jobs-api.md#what-the-summary-of-care-says). UTF-8 without a BOM, the generator's CRLF line ends, `-text` in `.gitattributes`; the tests compare byte for byte.
  The service fetches them from the pinned program commit, applies the same stabilisation to its own document and compares.
- **The HIE export's reference patient:** `tests/EhrTests/Golden/Generated-SummaryOfCare.xml` is the summary of care of the patient of
  `tests/EhrTests/Golden/Generated-SummaryOfCare.seed.sql`, plain SQL run on an empty database made from `db/init/new-database.sql` (the
  test, `HieExportGoldenTests`, builds its scratch database from those two files only, so the service seeds the same rows), made stable
  the same way and compared byte for byte. The seed's comments say what each row covers: a provider with blank first name and NPI (the
  author and performer get the generator's cleaned copy, the legal authenticator and the encounter table the provider as read); two
  races written 3, 2, 1 and read without `ORDER BY` in key order, so the race in the header is the one written last; eighteen smoking
  statuses at one moment (more than 16 rows: .NET's introsort orders the ties) and the last one without an end; vital signs
  with halves, a large, a negative and a sub-one value (MariaDB `FLOAT` sends 1234567.5 as 1234570); lab results of every value-type
  spelling the parser takes (and falls back from) with numbers in decimals, negatives, `-0`, E notation and 16 digits, read without
  `ORDER BY` in the order written; and a second patient whose name holds U+0001, for which the generator throws and no document is
  written. The test also pins those row orders as MariaDB returns them. The clock is not fixed (the legacy generator reads
  `DateTime.Now`); the stabilisation replaces what it writes.
- **The examples of the rule:** the seed's patients 3 to 7, each with its document `SummaryOfCare/Rule-*.xml`: allergies, problems and
  medications, the problems in the other order, an empty chart, and the other sections, with what has no code or points to a row that is
  gone ([What the summary of care says](../specs/od-service-jobs-api.md#what-the-summary-of-care-says)).
- [ui-organization.md](../specs/ui-organization.md) #59; the layout snapshot and the element inventory (`UI-13-inventory.tsv`); the
  how-to and its pictures; the Workflow how-to's practice-jobs section; the release notes.

## Choices where the code differed from the design

- **The line for the triggers the program takes** ("A snapshot is taken when a claim is created; the run time is not used.") is said
  rather than nothing, since the group is now always shown and the run time box would otherwise look like it matters.
- **The folder check runs at Save only**, not on changing the clinic (the old check ran on both): one round trip per Save, and the clinic
  switch stays instant. It checks every enabled setting's folder, not only the one shown.
- **HIE Setup's Save does not stop** on a folder the API cannot use: the user may save anyway (the API raises its alert
  "The HIE export folder cannot be reached from the OpenPMS API." on each failed run, as the service design says).
- **The read is one call per window** (`listWorkflowJobs?JobType=`), after Load, with Workflow Setup and Security Admin read on the UI
  thread first (as `WorkflowAccess` needs), as INSCHECK-TIME does; the windows are usable meanwhile.

## Tests

- `OpenPmsApiTests`, `DataJobsTests` (13): the Preferences line in every case; HIE Setup's line, the setting's own job; `HieClinicNum`
  read only as a whole number; the folder messages and the save question; `PracticeJobs` for the three job types; the schedule lines; and
  against the stand-in API: `listWorkflowJobs?JobType=ClaimSnapshot` and `HieExport` (none without the feature or without Workflow Setup),
  `checkHieExportFolder` once per folder, a `NotShared` answer, a `403`, nothing asked without an address or the feature, an unreachable
  API; `409` `job_made_by_implementation` on creating an HIE export, `409` `job_required` on deleting either job, `422`
  `trigger_from_practice` on a trigger sent for claim snapshots; Next run's texts. `FakeWorkflowApi` answers as `4832ff5` describes
  (`AddDataJobsForTest`, `HieFolderAnswer`).
- `EhrTests`, `CdaGeneratedCcdTests` (2 new): the two summaries of care as recorded XML.
- `UiRefreshTests` and `OpenPmsApiTests`' window gallery draw the new states (`OsDataGallery`, `WorkflowWindowGallery`).

## Gallery

G-OS-DATA, 100% and 150%: Preferences > Family - General and Enterprise > Family (FitGallery, `OPMS_UI_OSDATA_GALLERY_STATE` = `create`,
`service`, `older`; before: the group hidden for Claim Created, no Enabled box on Family - General, a read-only one above the group on the
Enterprise page), HIE Setup (`served`, `older`; before: no line) and Workflow Setup (WorkflowWindowGallery, `job-form-claim-snapshot`,
`job-form-hie-export`, `jobs-data`; before: the insurance check's line and Scheduled Processes... on both forms). Approved by the owner (2026-12-12, "Approve"; the after pictures are rows of
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv), taken at df975b656; 15e317da7 then made HIE Setup's line 4 px
shorter, the window and its text unchanged).
