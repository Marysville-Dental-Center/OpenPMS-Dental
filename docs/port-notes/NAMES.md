# Port note: NAMES, records named the way staff know them

Design: [record-names.md](../specs/record-names.md) (section 10 says how it was built). The owner, 2026-12-19: "program refers to claim
numbers, but it's hard for staff to figure out which claim it actual is. Fix this UX", then "not limited to alerts, look broarder. Make it
easier for staff to connect things. based on ID is not ideal"; on cards: a claim is named by its patient, date of service, carrier and
which insurance, amount and status; the number in the details only; a double-click opens the record; "Build it" (decision record:
[owner-questions.md](../decisions/owner-questions.md)).

## What changed

- **Alerts window:** an alert's row names what it is about ("An unpaid claim needs a follow-up: Testwell, Casey, 10/21/2026, Sample Mutual
  Dental"); its details put each record's name in place of its number ("Click Open to follow up the claim of Testwell, Casey, 10/21/2026,
  Sample Mutual Dental (primary), $98.00, Sent 10/23/2026 in Edit Claim"), add an **About:** line for a record the text does not name, and
  end with **Numbers:** for support. A name that opens is underlined; a double-click on it opens the claim (Edit Claim), the patient
  (Account), the appointment (Appointments on its day), the procedure (the patient's Chart), the task, the payment, the ERA, or the delivery
  or mailing (Claims to Send). The program's own alerts that say "PatNum: 2" show the patient's name.
- **Workflow window:** Runs' items and a patient's history have an **About** column (the item's claim or appointment), the Detail named,
  and a double-click opens the item's record.
- **The OpenPMS API's refusals** name the records their `references` give, with the Numbers line.
- **The program's own texts** that showed a number: the ERA auto split's notes, the statement run's and Billing's skipped patients, the
  e-mail rule's other chart, the capture recovery's patient line, Predetermination Setup's task list, Supply Stock's orders, the plan merge
  warning, the camera bar and CRM's patient match.
- Nothing stored or logged changed: the API's texts, the program's stored alerts and every log keep numbers only, so no patient's name is
  written where the rules keep patient data out.

## Code

- `RecordNames`, `RecordNameBook`, `RecordName`, `ClaimNameFacts` (OpenPmsDentalBusiness/Logic/RecordNames.cs): one name per kind, pure.
- `RecordNameText` (RecordNameText.cs): `FindByKeys`, `FindLabelled`, `FromApi`, `Combine`, `Render`, `GetSubject`, `GetNumbersLine`;
  `RecordNameOpen`: `CanOpen`, `ToSingleNewLines`. Pure.
- `RecordNameReader` (RecordNameReader.cs): the reads, in batches, each kind's read failing alone with a log line naming the kind only.
- `AlertList`: `GetReferences`, `GetResourceKey`, `ReadNames`, `GetProgramRecords`, `GetWorkflowDescription(alert,book)`, `GetNamedDetail`;
  `AlertListWorkflow.FuncReadNames`. `WorkflowView`: `GetItemReferences`, `ReadItemNames`, `GetItemRecord`, `GetItemAbout`, the About column.
- `FormAlerts`: the details a `RichTextBox` (framed by `UiInputFrame` as before), `RecordNameOpened`, the names read off the UI thread.
  `FormOpenDentalWorkflow.OpenRecordName`; `WorkflowWindowContext.FuncReadNames` and `ActionOpenRecord`; `FrmWorkflowGrid.ActionOpenRow`.
- `ApiException.References` (from `Problem.references`, checked in `ApiTransport`); `ClaimsAreaRouted.GetUserText(ex, funcReadNames)`.
- The generated client pinned to the specification a88010b (`RecordReference` generated as `ApiRecordReference`).

## The OpenPMS API's part

The specification a88010b adds `RecordKind`, `RecordReference`, `WorkflowAlert.References`, `WorkflowRunItem.References` and
`Problem.references`; the implementation's design is OpenPMS-Dental-API-Service `docs/record-references.md` (3723341), built by that
repository's session. Until it is deployed the program finds the words from the record keys (an alert's `ActionKeys` and `Resource`, a
run item's `ClaimNum`, `AptNum` and `PatNum`).

## Tests

- `RecordNamesTests` (OpenPmsApiTests): each kind's names, the words found by key and by label, Render (every place, a sentence's capital,
  the spans), the Numbers line, the Alerts rows and details, an alert's API references checked, a program alert, a run item, the spans in
  the box. `ClaimsCreateApiTests.Refusal_WithReferences_NamesTheClaim_KeepsTheNumberForSupport`.
- Updated for the texts: `EraAutoProcessDbTests` (BERATests), `UniqueEmailTests` and `PortalEmailKeptDbTests` (ForkMigrationTests),
  `CaptureRecoveryFilerTests` (ImagingCaptureTests).
- Gallery G-NAMES: the Alerts window before (`FormAlerts#names-before`) and after (`FormAlerts#names`), at 100% and 150%, drawn by
  FitGallery with `ChAuto2Gallery`.

## Known limits

- The Workflow window is WPF; its About column and named Detail are covered by the tests without a window, not by a picture.
- A recurring charge's patient that is not found keeps its number (there is no name), and so does an e-mail recipient its caller gave no
  name.
