# PREDET-2: predeterminations decided by the provider, the program

Package PREDET-2 of [predetermination-decision.md](../specs/predetermination-decision.md) (section 6): the permission, the Treatment Plan
module's **Predet** column, **Setup > Family / Insurance > Predeterminations**, the program making and sending the preauthorization by
itself, and the `[PreAuth]` marker, the Chart reminder and the appointment tag reading the decision (sections 2 to 4). The OpenPMS API's
part (PREDET-1) is in its specification, pinned at OpenPMS-Dental-API `e0a021f`; this package does not change it. Section 5 is
[PREDET-3](PREDET-3.md).

## The client

`tools/api-client/operations.txt` gained `listWorkflowPredeterminations` and `decideWorkflowPredeterminations`; the generated client gained
their operations and the `WorkflowPredetermination*` models (`generate_api_client.py --check` passes). The follow-up settings are the
`Settings` of the API's `PredeterminationFollowUp` job (`WorkflowPredeterminationSettings`), read and saved with the workflow job
operations the client already had (`listWorkflowJobs`, `getWorkflowJob`, `updateWorkflowJob` with `If-Match`).

## What is built

**Permission.** `PredeterminationDecide` (10205, "Predetermination Decision"), under Security's OpenPMS API group beside the other API
permissions ([openpms-api-permissions.md](../specs/openpms-api-permissions.md)). No upgrade grant and no fork step: the administrator
grants it. The API checks it on every decision; the program only makes the column read-only without it.

**Logic, without a window or database** (`OpenPmsDentalBusiness/Api/Workflow/PredetLogic.cs`):

- `IsCandidateCode` (the carrier's list or the practice's, with `CarrierPreAuths`' range parser), `GetPrimary` (the lowest ordinal).
- `GetCell`: each state's text and hover text: blank, `?` (highlighted as the `[PreAuth]` flag), ☑ (Waiting), ☐ (Declined), `Sent 12/06`,
  `$820.50 / $430` (Answered; `? / ?` before the figures are known), `Lapsed`; a state this version does not know is shown and never
  changed. `MakeReadOnly` drops the click sentences from the hover text and says why. Dates in the culture's order (`FormatMonthDay`).
- `GetDecisionForClick` and `GetDecisionForSelection` (Space: yes unless every selected cell is ticked), `GetProcNumsForDecision`.
- `GetPreAuthNeed` and `FilterNeeds`: a declined (or sent, answered or lapsed) procedure needs no preauthorization; a ticked one is on its
  way. `GetApptTag` for the appointment: "PreAuth on its way" when every flagged procedure is ticked, none when all are decided otherwise.
- `GetPlan`: what the program makes and sends for one patient: the ticked treatment-planned procedures not in a preauthorization of the
  primary plan (and the lapsed ones the provider ticked again) go into one new preauthorization; one already made and not sent is sent;
  nothing is made twice. No insurance is a reason, not a claim.
- `ParseQuietMinutes` (1 to 240, default 15).

**Client** (`PredetClient.cs`): shown when the capabilities list both operations. `Read` never throws: a server without the operations, one
not answering, a 403 or any failure gives a `PredetRead` whose `NotShownMessage` says why in staff words. `Decide` sends an idempotency key
(the patient, the decision, a hash of the procedures and the time); a 403 names the Predetermination Decision permission, a 409 says a sent
predetermination is withdrawn with Withdraw, a 422 gives the API's words. `ReadFollowUp` and `SaveFollowUp` read and save the follow-up job's
settings (`PredetFollowUpSettings`: the specification's defaults for a value left out, its bounds checked before saving, a key this
version does not know kept, no task list sent as `null` for the API's default); a 412 says the settings changed on another computer.
`PredetStatesCache` keeps each patient's states for two minutes for the appointment tags.

**Making and sending** (`OpenPmsDentalBusiness/Data Interface`):

- `PreAuthClaims.Create`: the PreAuthorization button's rows (the claim, a preauth claimproc and estimate per procedure, the codes' default
  claim notes, the billing provider and claim form), moved out of `PreAuthL` so the button and the program make the same rows; the button
  now calls it. `GetClearinghouseProblem` and `GetProcedureProblem` are the button's checks, pure.
- `PredetPreAuths.Run(patNum,states,renewed)`: reads the patient's procedures, plans and claims again, applies `GetPlan`, makes the
  preauthorization (security log ClaimEdit, as the button's) and sends each claim to send (`Send`: the claim's queue item, its
  clearinghouse or else the default dental one; Send Claims' checks for that one claim (`GetSendProblem`: an 837 format, the claim's type,
  the carrier's electronic setting, ICD-9, missing data); then `Eclaims.SendBatch` without a window; security log ClaimSend). A check that
  stops it makes nothing, leaves the procedure ticked and raises an alert (below); a run with no problem clears the patient's alerts.
- `FileWithdrawTask`: the task Withdraw files ("Withdraw the predetermination of D2740 #3 with the payer: sent 12/6/2026, preauthorization
  501."), in the task list chosen, with the patient attached.
- `PredetSettings`: the candidate list (`PredetCandidateCodes`, stored as `carrier.PreAuthCodes` is) and the quiet time
  (`PredetQuietMinutes`) in `forksetting`, saved with a Setup security log entry. Defaults: empty, 15 minutes.

**The module** (`ControlTreat.Predet.cs`; `ControlTreat.cs` only gains the calls marked PREDET-2):

- The **Predet** display field is first in the Treatment Plan category's defaults and available list, 92 wide, centred. It is shown only
  on a computer with an OpenPMS API address, and never printed or on the treatment plan sheet.
- The states are read on a worker thread when the module fills; the cells are blank until then and the module never waits for the API.
  When they cannot be read, the grid's title says "(predeterminations not shown)" and each cell's hover says why.
- A click on the cell, or Space on the selected rows, records the decision through the API on a worker thread and fills the column again,
  keeping the selection and scroll. Read-only (the hover says why) on a saved plan, on a procedure no longer treatment planned, and
  without the permission.
- **The quiet time:** each decision restarts a timer; when it ends, or when the provider moves to another patient or leaves the module,
  the program runs `PredetPreAuths.Run` on a worker thread. Decisions already waiting longer than the quiet time when the module reads
  them (another computer's, or the program closed) are run then, once per visit.
- The hover text is the program's own tooltip on the grid. A Sent cell's right-click menu has **Withdraw Predetermination...** for a user
  who may decide; it asks for the task list and files the task.

**The existing flags:** the `[PreAuth]` marker leaves declined procedures and shows ticked ones as `[PreAuth on its way]` in the secondary
text colour; the Chart's reminder lists only undecided ones; the appointment's PreAuth tag reads the states (cached two minutes, read in
the background, redrawn when read) and shows "PreAuth on its way" in the secondary colour, its bubble line "PreAuth on its way: D2950".
The appointment table carries the flagged procedures (`preAuthProcs`, `ProcNum:code`) for it.

**The alert:** `AlertType.PredeterminationNotSent` (111, in the OpenPMS API's block of fork alert types), "Predetermination not sent:
patient #42", its value the reason and that the procedures stay ticked; one per patient and reason; Mark as Read, Delete, Open. Linked to
the practice's alert categories that show every alert type. **Superseded by [PREDET-4](PREDET-4.md)** (the owner, 2026-12-09: "API
workflow alert"): the program now reports the reason to the OpenPMS API, which raises the alert; value 111 stays defined but is no longer
raised.

**Setup > Family / Insurance > Predeterminations** (`FormPredeterminationSetup`, after Payer IDs, shown with an API address; Setup to open,
a Setup security log entry): the candidate codes (checked as Edit Carrier's list, **...** picks from the procedure codes), the quiet time
(1 to 240 minutes), and the follow-up settings the API keeps: the patient portion's rise that files a task, the days before the appointment
to warn, the default days to an answer, the answers measured and needed, and the task list (the front desk's by default). Without the
API, without Workflow Setup or without the job, that part is read-only and says why; the program's own settings can still be saved.
[ui-organization.md](../specs/ui-organization.md) #45; `entry-points.tsv` `predeterminations`.

## Decided here (for the owner's review)

- **Primary plan only**, as the design says; the candidates are the primary carrier's codes and the practice's.
- **A cell shows only for a patient with insurance** and a treatment-planned procedure (or one with a state already).
- **The $0 procedure warning proceeds** when the program makes the claim (the button asks; the practice's Block setting still stops it).
- **The alert is the program's own alert type**, not a workflow alert: the API's specification has no operation to raise one (question 1;
  answered 2026-12-09, "API workflow alert": [PREDET-4](PREDET-4.md)).
- **The clearinghouse** is the claim's (Send Claims' choice for its carrier), else the practice's default dental one; a format other than an
  837 is not sent and alerted, so the claim waits in Send Claims.
- **Automatic creation does not check ClaimEdit**: it acts on the provider's decision, which the API checked.
- **Withdraw** is on Sent cells only, for users with the permission; the user picks the task list (the follow-up job's list needs Workflow
  Setup to read).
- **The column is hidden without an API address**, never printed and not on the sheet; a practice that customised its Treatment Plan
  display fields adds Predet itself in Setup > Display Fields.
- **Waiting decisions older than the quiet time** are made when the module reads them, once per visit (Refresh tries again).
- **The appointment tag's states** are cached for two minutes per panel; a tag drawn before they are read shows the carrier's flag as today.
- **A lapsed procedure ticked again** is renewed in this visit's memory: the new preauthorization is made at the quiet time; if the
  program closes first, the API still says Lapsed and the provider ticks it again. Where the server sends (PREDET-SERVER), it is the server's as soon as it is ticked.
- **Two computers at once:** `Run` reads the database again before making anything, so a preauthorization made meanwhile is not made twice.
- **The menu item shows only with an API address**, as Online Scheduling's.

## The owner's answers (2026-12-09)

1. **Workflow alerts:** "API workflow alert". The program's own alert (AlertType 111) is to be replaced by a report to the
   OpenPMS API, which raises the workflow alert; built in [PREDET-4](PREDET-4.md).
2. **A secondary plan's predetermination:** "Primary only (Recommended)": it stays the PreAuthorization button's, by hand.

Gallery G-PREDET (with PREDET-3's pictures) was approved by the owner on 2026-12-09 (`approved.tsv`, after at 59c25af5d).

## Tests

- `M2CARRIERTests.PredetLogicTests` (17, no database): candidates, every cell and hover, read-only cells, click and Space, the needs and
  the appointment's procedures, `GetPlan`, the button's checks, Send Claims' checks, the alert and task texts, the quiet time, the
  follow-up settings' JSON and bounds, the cache.
- `M2CARRIERTests.PredetDbTests` (6, scratch database): `PreAuthClaims.Create`'s rows; a stopped run makes nothing and alerts once; a run
  makes one claim, tries to send it and never makes a second; a lapsed procedure ticked again gets a new one; the appointment table's
  procedures; the settings' defaults.
- `OpenPmsApiTests.PredeterminationsTests` (11, fake API `FakePredeterminationsApi`): list; decide yes and no (body and key); 403, 409,
  422; the API not answering; not served; no API address; the marker, reminder and tag reading the decisions; the follow-up settings read
  and saved with `If-Match`, unknown keys kept; without Workflow Setup or the job.
- Updated: `RegistryTests` (the permission, alert type 111), `P262ClaimsTests.WindowSourceTests` (the claim form chosen in
  `PreAuthClaims`), `M2CARRIERTests.ApptViewAndHookTests`, `OpenPmsApiTests.WorkflowApiTests` (29 workflow operations).

## The pictures

`PredetGallery` (UiRefreshTests): the Treatment Plan module through FitGallery (`OPMS_UI_PREDET_GALLERY_STATE`: `before`, `after`,
`hover-sent`, `hover-answered`, `readonly`, `notshown`), the setup window (`shown`, `notshown`, `noapi`), and, with `OPMS_PREDET_GALLERY`,
Setup > Family / Insurance and the appointment's tag and bubble line (`needed`, `onitsway`), at 100% and 150%. The before pictures are drawn
by the same file on main, its after parts left out. The hover texts are drawn as a label where Windows shows the tooltip.

**How-to:** [decide predeterminations](../how-to/decide-predeterminations.md).
