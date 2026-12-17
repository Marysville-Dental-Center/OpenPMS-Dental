# CH-AUTO-2: the Alerts window as the one work list (program part, built)

The design: [clearinghouse-automation-program.md](../specs/clearinghouse-automation-program.md), part C; the owner's answer (2026-12-16,
question 1, "Grow Alerts (Recommended)"): [owner-questions.md](../decisions/owner-questions.md#ch-auto-the-work-list-the-attachment-prompt-its-images-and-payers-2026-12-16).
The window grown is ALERTS-ONE's ([port note](ALERTS-ONE.md)). The API's part: OpenPMS-Dental-API-Service `docs/clearinghouse-automation.md`;
the specification OpenPMS-Dental-API `adece29` (`WorkflowAlert.Action`, `ActionKeys`, `For`; `listWorkflowAlerts`' `ProvNum`), with no
feature flag: an alert without a known `Action` keeps its Open as before, one without `For` is for anyone. No schema change; the generated
client is unchanged.

## Done

- **Open by action** (`AlertList.GetOpenTarget`, logic without a window): an alert's `Action` with the number it needs from `ActionKeys` goes
  first: `OpenDelivery` (`DeliveryNum`) opens Claims to Send on the delivery's row, looked for in Held and then in Failed
  (`FormClaimsHeld.DeliveryNumShown`); `OpenMailing` (`MailingNum`) opens Claims to Send's To mail on the mailing (`MailingNumShown`);
  `OpenClaim` (`ClaimNum`) opens Edit Claim; `OpenEra` (`EtransNum`) the ERA's window, as the ERA list opens it; `OpenTask`
  (`ActionKeys.TaskNum`, not the alert's own `TaskNum`, the task filed for an alert left unacknowledged) the task, as Task Search opens it;
  `CompleteAttachments` (`ProcNum`, an `attachments_needed.<ProcNum>` entry, `For` the procedure's provider) Attachments for the Claim,
  CH-AUTO-3's window (`FormProcedureAttachments.ShowForProcedures`), for the alert's `PatNum` or else the procedure's patient: anyone may
  save a draft there, the procedure's provider completes them, and the count is read again after.
  `OpenIntervention` and `OpenPayer` go by `Resource`, as before. An action without its number, no action, or one this build does not know:
  today's Open. The line under Open names the window ("Claims to Send, the claim", "Claims to Send, To mail", "Edit Claim", "the ERA", "the
  task", "Attachments for the Claim"). When the delivery or mailing no longer waits in Claims to Send, the window says so ("This claim no longer waits in Claims to Send:
  it was sent, confirmed or cancelled."); a deleted claim, ERA or task is said as the windows that open them say it.
- **The For column** (`AlertList.GetForText`): the provider's abbreviation (`For.ProvNum`), the user's name (`For.UserNum`), both when both
  are set, blank when the alert names neither (anyone may act) and for the program's alerts; cleaned and bounded.
- **Mine** (`AlertList.IsMine`, `GetMineAlerts`): a check box under Resolve, made only when the window lists the API's alerts (an OpenPMS API
  address). Ticked, the list holds only the workflow alerts for the signed-in user (`For.UserNum`) or the user's provider (`userod.ProvNum`
  = `For.ProvNum`): no program alert and no update notice. The provider's alerts are read through `listWorkflowAlerts` with `ProvNum`
  (`ApiWorkflow.ListAlerts(provNum)`, `AlertList.ReadWorkflowForProvider`, on a background thread, again after each acknowledge or
  resolve), joined with those of the list read for everyone; every one is checked again here, so a server that ignored `ProvNum` shows
  nobody else's. If the provider's read fails, Mine keeps the user's entries of the list read for everyone, and the line under the detail
  says so.
- **Alerts (n)** counts as before (the program's unread and the API's open alerts, Mine or not). **Claims to Send** keeps the bulk work
  (several mailings printed at once, a payer's held claims sent together); the work list leads to it and copies none of its buttons.

## Choices where the design left one

- **Mine is not remembered** between openings of the window, and starts unticked: the work list opens whole, as Alerts (n) counts it.
- **Mine shows the API's entries only.** The program's alerts and this computer's update notice name nobody, so they are not "mine".
- **A delivery is looked for in Held first**, then in Failed: the alert names the delivery, not its view, and the two reads stay what
  Claims to Send already does (no extra operation).

>>>END

## Tests

`OpenPmsApiTests.WorkListTests` (6, new): Open for each action with its number (the alert's own TaskNum not used), today's Open for the
rest (by Resource, unknown or missing), CompleteAttachments with and without PatNum, Open offered; the For text (provider, user, both, blank, without names, cleaned and bounded); Mine
(provider or user, both reads joined, another provider's left out, without the provider's read); the provider's read sending `ProvNum`
against the fake API (`FakeWorkflowApi` filters on `For.ProvNum`) and its failure; Claims to Send's search (Held then Failed, the row's
index). `UiRefreshTests.AlertsWorkListTests` (4, new; built, never shown, no database): the For column, Mine keeping only the user's
entries and unticked showing all again, no Mine without an API address, and the Open line for an ERA, a delivery and a procedure's attachments.

## Gallery

G-CH-AUTO-2, 100% and 150%: the Alerts window with one program alert and the sample work list (a held delivery selected), before and
after (`FormAlerts#chauto2`), and after only with Mine ticked (`FormAlerts#chauto2-mine`), drawn by FitGallery with
`tests/UiRefreshTests/ChAuto2Gallery.cs`. The before pictures are drawn from the window before this package with the same rows.
