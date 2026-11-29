# Port note: API-2 (the Workflow window)

Why: package API-2 of [the program's API mode](../specs/openpms-api-mode.md) (section 8): the OpenPMS API's workflow part in the program
(owner, 2026-11-29: "Open PMS Windows app would also show what workflow is on and settings associated with them"; alerts "All see, Setup
acknowledges"). Design: section 3.7.1, reviewed once by a read-only reviewer (14 findings, applied before the code; the list is at the end of
section 9).

## What it does

- **The pin moved** to the specification's `main` at `2ef99f91d30a560b5554b8a77d706e0b0d824ec5` (2026-11-29, `1.0.0-draft`, bundle SHA-256
  `147e2f9c...`, in `tools/api-client/spec-pin.txt`). API-1 moves the pin in parallel; the lead regenerates once at the merge
  (`python tools/api-client/generate_api_client.py`).
- **Operations added** to `tools/api-client/operations.txt` (29, all `x-since: "1.0"`): `listWorkflowJobTypes`, `listWorkflowJobs`,
  `createWorkflowJob`, `getWorkflowJob`, `updateWorkflowJob`, `deleteWorkflowJob`, `previewWorkflowJob`, `runWorkflowJob`,
  `listWorkflowTemplates`, `createWorkflowTemplate`, `getWorkflowTemplate`, `updateWorkflowTemplate`, `deleteWorkflowTemplate`,
  `previewWorkflowTemplate`, `getWorkflowSettings`, `updateWorkflowSettings`, `getWorkflowCalendar`, `updateWorkflowCalendar`,
  `getWorkflowSending`, `updateWorkflowSending`, `listWorkflowRuns`, `getWorkflowRun`, `cancelWorkflowRun`, `listWorkflowRunItems`,
  `listWorkflowHistory`, `listWorkflowAlerts`, `getWorkflowAlert`, `acknowledgeWorkflowAlert`, `resolveWorkflowAlert`.
- **The generator** reads two more shapes (its output for API-0's operations is unchanged): `oneOf` of one schema and `{type: null}` is that
  schema, nullable; `allOf` of one schema that is not an object is that schema (`WorkflowJob.State` was an empty class).
- **The plumbing** (3.7.1, three additions): a call's body may be a `JsonObject` (explicit nulls of a partial update) and an answer may be
  read as one (fields this build does not know kept); `ApiException.FieldErrors` carries the problem's field errors, bounded and cleaned,
  never logged. `ApiConnection.GetSession` opens the session outside the connection's lock, with a sign-in generation.
- **The logic** (`OpenPmsDentalBusiness/Api/Workflow/`, `#nullable enable`, no window): `ApiWorkflow` (one method per operation; ETags by
  resource path, the calendar by path and `ClinicNum`; lists paged by `Offset`, `Next` never followed, repeated rows dropped; lists that name
  patients one page at a time), `WorkflowForm` (a form from a JSON Schema: the kinds of 3.7.1, `$ref` inside the schema, `allOf`, nullable
  `oneOf`; bounded: 20 `$ref` hops, three levels with the rows windows, 500 fields, 200 enum values, titles 120 and descriptions 1,000
  characters, patterns of at most 500 characters run with `RegexOptions.ECMAScript` and 100 ms; what it cannot draw and what the schema does
  not name read-only and kept), `WorkflowSchemas` (the program's schemas of a job, its trigger, the settings, the calendar, sending, a
  template and a note, held to the generated types by a test), `WorkflowTime` (the practice's zone from the capabilities; the program runs
  with NLS, where Windows knows only its own zone names, so the IANA names of North America and a few others are mapped to Windows zones,
  and an unknown zone means UTC, marked, with times of day read-only), `WorkflowView` (who sees which tab and button, the grids' rows, the
  messages), `WorkflowLoader`, and `WorkflowAlertMonitor` (the toolbar's poll).
- **The windows** (WpfControlsOD): `FrmWorkflow` (Manage > Workflow: Jobs, Templates, Settings, Runs, History, Alerts; an ordinary window,
  one per program, every call on a background thread), `FrmWorkflowForm` (a generated form: a job, a template, a row, a note; OK saves
  through the API and stays open with its message when refused), `FrmWorkflowRows` (a list of objects: Add, Edit, Delete, Move up, Move
  down), `FrmWorkflowGrid` (a preview, a run's items, the job types to add from; Show more), `WorkflowFormPanel` (draws a form on the layout
  grid).
- **The main window** (`FormOpenDentalWorkflow.cs`): the poll on a thread of its own (`FormODThreadNames.WorkflowAlerts`) at
  `AlertCheckFrequencySeconds`, skipped while the user is inactive (the shortest of `AlertInactiveMinutes` and `SecurityLogOffAfterMinutes`,
  30 minutes when neither is set), stopped after "the session has ended"; **Workflow alerts (n)** at the end of the main toolbar (red when
  there are open alerts or the poll failed, "(?)" with the message as the tooltip, "sign in again" after the session ended); Manage >
  **Workflow** shown while workflow is served; the Family module's patient grid right-click **Workflow history**; the window and the monitor
  end at log off and exit. No new static: the monitor, the status and the window are the main window's fields.
- **Not here:** the event stream (the transport has no stream reader); a sample patient for a template preview; the toolbar button's own
  picture in a gallery (the main window is not drawn off screen).

## Tests

- `tests/OpenPmsApiTests` (its `[assembly: DoNotParallelize]`): the fake API's workflow part (`FakeWorkflowApi`: job types with settings
  schemas, jobs, templates, the settings, a calendar per clinic, sending, runs and 150 items, history, alerts; switches for 403, field errors
  and a repeated row) and 3 test classes:
  - `WorkflowApiTests`: the generated flags and types; the embedded schemas against the pin; jobs listed, read and changed with `If-Match`,
    `412` to the job's message; on and off with `Enabled` only, a billing-engine type refused (`job_type_unavailable`); a reminder's settings
    generated from its type's schema (every kind) with an unknown setting kept through the update; a sequence's steps as rows from `$defs`;
    field errors named by the form's titles and not logged; preview one page at a time by the server's `MaxPageSize`, `Next` never followed;
    run now (`202`) and `job_disabled`; add only where the type allows; templates with their preview and an unknown variable; the settings'
    partial update (a group sent whole, a cleared task list an explicit null, unknown fields untouched) and `412`; a clinic's calendar with
    its own ETag; the sending switch off with its reason; a part not served says so and is not asked; run items with a repeated row dropped;
    cancel; history; alerts, acknowledge, resolve and the count ("99+"); what each permission shows; `403`; no patient data in the log.
  - `WorkflowFormTests`: every kind and reference; a `$ref` loop, a `$ref` leaving the schema, depth, 550 fields, a long title; required (not
    in an optional group left empty), range, length, pattern, a slow and an invalid pattern; durations, times, nulls; the zone, a bad zone
    name, an unknown zone and its read-only times of day; the rows of the grids.
  - `WorkflowMonitorTests`: the inactivity limit; one count per poll, the capabilities once, no request while inactive, nothing without an
    address; not served, failed (logged once), ended (no more polls), the API gone.
  - `WorkflowWindowGallery`: the layout audit of 17 states (every tab, a job's and a sequence's form, the steps, a preview, run items, a
    template, a note, the Alerts tab without Workflow Setup, Settings with sending not offered); the gallery and the how-to pictures opt-in.

## The gallery

GALLERY_PLACEHOLDER

No approval was added to `tests/WindowChecksTests/UiApproved/approved.tsv`: the owner reviews the gallery first.

```powershell
$env:OPMS_API2_GALLERY = "$env:TEMP\api2-gallery"           # workflow-<state>-100.png and -150.png
$env:OPMS_UI_DOC_SCREENSHOTS = "docs\screenshots"            # howto-workflow-jobs.png, howto-workflow-job-form.png
vstest.console.exe tests\OpenPmsApiTests\bin\Debug\OpenPmsApiTests.dll /Platform:x64 /TestCaseFilter:"FullyQualifiedName~WorkflowWindowGallery"
```

## Questions

- For the API's session: a background poll should not count as activity on a `Client` session (as the `frontdesk` part's
  `Openpms-Background` header does for the tablets); whether a partial update of the workflow settings merges a nested object (`AlertTask`)
  or replaces it (the program sends it whole); the sending operations are not built in the service yet (the window says so).
- How-to: [see and set up the practice's workflow](../how-to/use-the-workflow-window.md).
