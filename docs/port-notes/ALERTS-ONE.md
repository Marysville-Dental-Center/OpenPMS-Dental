# ALERTS-ONE: one alert list, in the Alerts menu (built)

Design: [consistency-fixes.md](../specs/consistency-fixes.md), section 4 (F9; the owner's answers of 2026-12-11, section 7: "all
recommended": the API's alerts are seen by every user and not filtered by Alert Categories; the API session's answer A4 on where a
failed delivery's alert points). The API mode design's [3.7.1](../specs/openpms-api-mode.md) and [ui-organization.md](../specs/ui-organization.md)
#6, #7 and #39 are brought in line. No API change: only the operations the program already calls (`listWorkflowAlerts`,
`acknowledgeWorkflowAlert`, `resolveWorkflowAlert`, CH-INTERVENE's intervention operations). No schema change. How-to: [See and set up the
practice's workflow](../how-to/use-the-workflow-window.md), "See what failed".

## Done

- **The logic** (`OpenPmsDentalBusiness/Api/Workflow/AlertList.cs`, new, no window):
  - `GetMenuText`: the user's unread program alerts plus the API's open ones; red above 0; "99+" above 99 (or a full page of the API's);
    the program's followed by "?" when the API's cannot be read ("Alerts (2?)") with the window's line saying why; after the session
    ended, "sign in again"; before the first answer, or with no workflow served, the program's alone.
  - `GetRows`: the program's alerts first, as Open Dental lists them, then the API's not resolved, open first (the API's order kept
    otherwise), numbered "W" and the alert number; **From** Program or Workflow; **Read** "Ack" once acknowledged; an open error drawn in
    the danger colour. Text from the API bounded and cleaned as `WorkflowView.Clean` does.
  - `GetActions`: a program row keeps Open Dental's buttons (its `Actions`); a workflow row gets View Details, Open when it points
    somewhere, Mark Read and Acknowledge while open, Resolve until resolved (each only when the server serves the operation), never Delete.
  - `GetOpenTarget`, from the alert's `Resource`, matched whole (bounded, positive numbers only, anything else refused):
    `/clearinghouse/interventions/{n}` (`OpenPmsApiInterventions.GetInterventionNum`) opens Payer Site Needs a Person;
    `/clearinghouse/deliveries/{n}` and `/clearinghouse/batches/{n}` open Claims to Send on Failed (A4); `/clearinghouse/payers/{n}` opens
    Edit Payer; `/workflow/runs/{n}` and `/workflow/jobs/{n}` open Workflow on Runs with the run, or the job's newest run, selected (A4); an
    alert with no resource but a run or job number goes to that run, or edits its job in Workflow Setup (the Alerts tab's Open job).
  - `GetDetail` (the Alerts tab's detail and its columns: raised, last occurred, occurrences, source, who acknowledged and the note),
    `ReadWorkflow` (through the alert monitor: the capabilities polled first when this session has not read them, the access and the
    practice's time zone with the alerts), `Act` (acknowledge or resolve each alert with the note; the API's refusal as its message).
- **The Alerts window** (`FormAlerts`, Open Dental's, changed as the design shows): the **From** column; the grid shorter and the selected
  alert's detail under it; a **Resolve** button under Acknowledge; the "Window to open" line three lines tall, the window's name on its own
  line (the API's targets have longer names than Open Dental's), Acknowledge and its note moved down to make room; a line under the detail saying when the API's alerts cannot be read.
  The window shows the program's alerts at once and the API's when their read (a background thread) is back. On a workflow row:
  **Open** closes the window and opens the target; **Mark Read** and **Acknowledge** acknowledge it and **Resolve** resolves it, each with
  the note form (optional note) and Workflow Setup (the click says if it is missing); **View Details** shows the detail; **Delete** is
  disabled. Acknowledge with several rows selected acknowledges the program's as before and the open workflow alerts with one note.
- **The main window**: Alerts (n) set from `GetMenuText` whenever the program's alerts are counted and whenever the poll answers
  (`ApplyWorkflowStatus`, also at once on `workflow.alert.*`); the poll (`WorkflowAlertMonitor`, its thread and interval) is unchanged.
  The toolbar's **Workflow alerts (n)** and its click are gone. Open's targets: Payer Site Needs a Person (Claim Send checked first),
  Claims to Send on Failed (CH-DELIVERY's `FormClaimsHeld.ViewStart`), Edit Payer (Carrier Edit checked first), the Workflow window
  (`FrmWorkflow.SelectRun`, `FrmWorkflow.EditJobOnOpen`, also on a window already open).
- **The Workflow window** (`FrmWorkflow`): the Alerts tab, its buttons (Acknowledge, Resolve, Open job, Respond...) and its grid logic
  (`WorkflowView.GetAlerts`) removed; the daily part is Runs and History and opens on Runs (`WorkflowEntry.GetTabs`); the Manage
  module's Workflow button opens on Runs. A user with neither Workflow Setup nor the Family module now sees the daily part's "no
  permission" state (the Alerts tab was everyone's; the alerts are in the Alerts window for everyone).
- `entry-points.tsv` (the toolbar count's row removed, the daily window's row on Runs), the layout snapshot (FormAlerts), the colour
  literals and the element inventory regenerated.

## Choices where the design left one

- **Mark Read on a workflow row acknowledges it**, as the design's table pairs them; there is no per-user read for the API's alerts.
- **Open job** (the Alerts tab's) is reached through Open for an alert that names only its job. An alert pointing at a run or a job by its
  resource opens Runs (A4); from there the job is in Workflow Setup > Jobs.
- **A program-only count above 99 now shows "99+"** (it showed "(99)" before), the same rule for both kinds.
- **The note form** is the Workflow window's (`FrmWorkflowForm` with the note schema), opened from the main window, the call on a
  background thread.

## Tests

`OpenPmsApiTests`: `AlertListTests` (12, new): the menu text (both counts, "99+", "?", sign in again, never below 0); the rows merged and
ordered, Read "Ack", no resolved row; the description bounded; the buttons per kind, state, what is served and the permission; Open's
target for each resource and the refused ones; the detail; the read, acknowledge and resolve against `FakeWorkflowApi` (the note sent,
an empty note not; the API's refusal said); the read failing and the session ended; the read through the monitor (capabilities first,
access and time). `WorkflowEntryTests`: the daily part is Runs and History, no Alerts tab, the toolbar count gone, the no-permission state.
`WorkflowFormTests` and `WorkflowApiTests`: the poll's states as the menu shows them. `WorkflowWindowGallery`'s alerts states removed.
`UiRefreshTests` and `WindowChecksTests` (the layout snapshot, the window's fit at 100% and 150%, the main toolbar's counts).

## Gallery

G-ALERTS-ONE, 100% and 150%: the menu bar's Alerts (n) (`menubar`), the main toolbar without Workflow alerts (n) (`main-toolbar`), the
Alerts window with a program alert selected (`alerts-window-program`), with the failed delivery selected (`alerts-window-workflow`) and
(after only) with the acknowledged payer site's alert selected (`alerts-window-acknowledged`),
drawn by `tests/UiRefreshTests/AlertsOneGallery.cs` (`OPMS_ALERTSONE_GALLERY`, `OPMS_ALERTSONE_SIDE`), and the Workflow window's daily part
without its Alerts tab (`workflow-runs`, `WorkflowWindowGallery`). The before pictures are drawn from the tree before this package with
the same fictional alerts. The how-to's screenshot is `howto-alerts-window.png` (`HowToScreenshot_AlertsWindow`).
