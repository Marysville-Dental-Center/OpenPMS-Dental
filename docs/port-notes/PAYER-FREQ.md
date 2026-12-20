# PAYER-FREQ: the payer's history and frequency limits before a visit, the program's part

Design: [payer-history-frequencies.md](../specs/payer-history-frequencies.md) (owner-confirmed 2026-12-20, sections 1.5 and 1.6 added by
the owner the same day). Specification: OpenPMS-Dental-API c292bee and 29015f8; the client is generated at edad3af
(`tools/api-client/spec-pin.txt`), which adds only the setting `Workflow.Reminders.DirectionsLink` after them. How-to:
[Know what the payer allows before a visit](../how-to/know-what-the-payer-allows-before-a-visit.md).

## What was built

| Part | Where |
|---|---|
| The pin to edad3af, `listWorkflowFrequencyChecks` and `readWorkflowFrequencyCheck` in the generated client | `tools/api-client/`, `ApiModels.g.cs` |
| 1.1 **Open** for `OpenTreatPlan`: the Treatment Plan module on the patient (`TPModule`), "Window to open: Treatment Plan", a missing patient said, the Patients and appointments tab | `AlertList.cs` (`AlertOpenKind.TreatPlan`), `FormOpenDentalWorkflow.cs` |
| 1.2 `SetupWindow` `PreferencesTreatPlan`: Preferences on Treat Plan - General's Frequency Limitations page (Freq Limit), Setup permission, "Window to open: Preferences, Treat Plan - General" | `AlertList.cs`, `FormOpenDentalWorkflow.cs`, `FormOpenDental.LaunchPrerencesWithMenuItem` (a page under the node), `FormPreferences.SelectedNodeChild` |
| 1.3 Edit Appointment's **Read Payer History** and its status line, read off the UI thread at open and on `workflow.frequencycheck.updated` (then the patient grid's estimates read again); the button's call, its two refusals in the API's words | `PayerHistory.cs` (`PayerHistoryClient`), `FormApptEdit.PayerHistory.cs`; `ApiTransport.CodesWithUserDetail` gains `payer_history_off` and `nothing_to_read` |
| 1.5 A Treatment Plan row at $0 for a limit says why on its description (" - Frequency Limitation", or " - " and the API's override note before its first comma), each plan's whole note in the description cell's tooltip | `TreatmentPlanModules.FrequencyReason.cs` (`TpFrequencyReason`), `TreatmentPlanModules.cs` (`TpRow.DescriptionToolTip`), `ControlTreat.PayerHistory.cs` |
| 1.6 The Appointments module's "$" and "?" marks, one read per view, the bubble's line, a double-click on "$" to the Treatment Plan module | `PayerHistoryMarks.cs`, `ControlAppt.PayerHistory.cs`, `ControlApptPanel.PayerHistory.cs` |
| 2 Shown only with the feature `PayerHistory` on `/workflow/jobs` and the operations listed | `PayerHistoryClient.IsServed`, `PayerHistoryMarks.IsServed` |

Settings (1.4): nothing to add; `Workflow.PayerHistory.*` come from the API's settings catalog. The estimate and Show Max/Ded do not change.

## Choices where the design leaves room

- **Missed** has no line in the design; Edit Appointment says "Payer history: not read before the visit".
- **The button's place:** Edit Appointment's empty column under Quick Add, its top aligned with InsPlan 1, as wide as Quick Add; the line
  under it down to the requirements' foot. A disabled button shows no tooltip in Windows, so the button sits in a panel of its size that
  carries the same tooltip.
- **The read again sends `{}`** (no `PlanNum`: each plan the check reaches); the generated transport sends a body for an operation that has one.
- **"Refreshes its estimates":** Edit Appointment shows the estimate only as the patient grid's Est. Patient Portion; after the event it
  reads the procedures' estimates again and recomputes that, unsaved edits kept.
- **The Setup window's line** is "Preferences, Treat Plan - General", in ALERT-OPEN's form for Preferences pages (the window, a comma,
  the page, each on its line under Open) and the tree's own name, not the design's "Setup > Preferences > Treatment Plan", which breaks
  inside the line at 100% (`WindowToOpen_EveryWindowName_FitsAt100And150`); it opens the page under that node, Frequency Limitations,
  where Freq Limit is.
- **The API's override** is recognised by an `InsEstTotalOverride` of 0 with its note, "Frequency limit ..." (the format agreed with the
  API's session: "Frequency limit 2 per 3 years, last 03/04/2025, per the payer"), in the remark (`Remarks`), where the API writes it as the first line,
  before any remark already there (its session, 2026-12-20: every recompute rewrites `EstimateNote`); the row reads that line only, so
  staff's own remarks stay out of the tooltip. The row also accepts the note in `EstimateNote` (the short form starts where
  "Frequency limit " starts, after any note of the program's), checked first; staff's own $0 with their own remark gets no reason.
  The program's limit needs the estimate's note "Frequency Limitation" and no override other than $0.
- **One mark per appointment:** owing ("$") wins over a line to check ("?"). The mark is drawn after the view's upper right elements, so it
  stacks as they do (down, or to the left), white with a black box like Open Dental's lettered marks, the letter in the theme's warning
  colour. The bubble's line is drawn after the bubble's fields, in the warning colour.
- **The bubble's reason is the API's** (`WorkflowFrequencyLine.Reason`, specification b94ae07, pinned at a120e06 for 0.5.2): a line
  over its limit shows its code and the reason as the API wrote it, "D1110: Frequency limit 2 per year, last 06/15/2026, per the payer",
  the same words as the estimate's remark and the Treatment Plan row's reason. A line to check keeps the program's own words for its
  `CheckReason` ("the payer names no tooth"), which are translated.
- **From an API without `Reason`**, the bubble makes its words from the line's `Limit` ("2 per year", "1 per 5 years per tooth", "2 per
  benefit year", "1 per lifetime") and the latest service, its date in the computer's culture ("last 6/15/2026" in en-US).
- **"Logged once":** a failed read of the view logs its code once, and again only after a read that succeeds or with another code.

## Deviations from Open Dental

- The Treatment Plan module's row says why insurance is $0 for every plan, not only for a discount plan (Open Dental shows " - Frequency
  Limitation" on the row for discount plans alone). The reason is part of the row's description, so it is on every printed, e-mailed,
  signed and saved plan, as the owner chose.
- Open Dental has no Read Payer History, no OpenTreatPlan alert and no payer history marks on appointments.

## Known limits

- **A frequency limit's $0 in both modes** (owner, 2026-12-20, "$0 in both modes"): with "Use Ins Max and Deduct" off, Pri Ins and
  Sec Ins are the base estimate (Open Dental's behaviour), which ignores an override; an override of 0 with a frequency limit's note
  (`TpFrequencyReason.IsZeroForFrequency`) now shows $0 there too, as the program's own "Frequency Limitation" already did for the
  primary. A deviation from Open Dental for the secondary and for the API's note; staff's own $0 is shown as before.

## Tests

- `OpenPmsApiTests`: `PayerHistoryApiTests` (the capability gate, the line for each state and none, a failed read logged with its code only,
  the button's call, key and body, a replay, the two refusals and another, the event's read again, the button by permission, appointment and
  capabilities, Edit Appointment's wiring), `PayerHistoryMarksTests` (the row's reason for the program's limit and the API's note in the
  three agreed formats, primary then secondary, the tooltip, the wiring outside Show Max/Ded with the discount plan's reason as before; each
  mark, the bubble's lines, the double-click's target, the capability and permissions, one read per view with its dates, 31 days a read,
  every page, a refusal logged once), `AlertOpenTests` (OpenTreatPlan, PreferencesTreatPlan, the tabs, the wiring), on
  `FakePayerHistoryApi`.
- Gallery G-PAYER-FREQ (`PayerFreqGallery`): Edit Appointment's button with each line and disabled, the Alerts window's two lines under
  Open, the Treatment Plan rows with their reasons (FitGallery states `payerfreq-*`, before with `OPMS_PAYERFREQ_BEFORE=1`); the
  appointment's marks and bubble lines and the row's tooltip (`Gallery_PayerFreqPictures`, `OPMS_PAYERFREQ_GALLERY`), at 100% and 150%.
  Approved by the owner on 2026-12-20: its 26 after pictures are rows of approved.tsv.
