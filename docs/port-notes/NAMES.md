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

## The API names the records (0.5.1)

The owner, 2026-12-19: "No patient names leave the API: this is unnecessary. We'll replace db with all API eventually."; refusals: "Confirm:
names in refusals" (record-names.md, section 8).

- **The repin:** `tools/api-client/spec-pin.txt` to OpenPMS-Dental-API 1751e4f (from a88010b): `RecordReference.Name` (9411f13) and
  `Problem.references[].name` (59ea637), generated as `ApiRecordReference.Name`, `ProblemReferencesItem.Name` and
  `AuthRefreshRefusedReferencesItem.Name`; nothing else in the generated client changed. The specification's other changes between the two
  pins are additive and need nothing here now: a mailing's `Contents` value `Eob` (Claims to Send's packet text leaves out a value it does
  not know), the COB rule alerts (`cob_rule_set`, `cob_rule_unknown`, `cob_rule_differs`) and the setting `Workflow.CobRule.SetFromPayer`
  (shown as any alert and any catalog setting), a description of `ClearinghouseNum`, and the speech drafts (244d468: cached requests,
  quote-checked items, `SpeechSettings.Fast`, `CodeNum` and `TreatArea` per code for TreatmentPlan and CompleteProcedure drafts; 1751e4f:
  `Fast` a setting per kind through updateSpeechSettings, `DoneHere` and `DoneHereQuote` on a procedures item), which no operation of the
  client reaches yet; they wait for SCRIBE-1 and SCRIBE-4.
- **Shown in place of the words:** an alert's, a run item's and a refusal's reference with a name is shown by it, and the practice database
  is not read for it (`RecordNameText.ReadNames`, `RecordNames.GetFromApi`). A name the API withheld (below) shows the record by its kind
  and is not read either. Without either (an older API, no name) the program names the record, and names a record the user may not see by
  its kind alone (`RecordNameReader.ReadAsSeen`, `RecordNames.HideUnseen`). Double-click opens are unchanged.
- **Logs:** an exception's message keeps numbers only (`ClaimsAreaRouted.GetPlainText`), so a crash report or a log never has a name; the
  windows that show a `ClaimsAreaFailedException` (Merge Providers, Merge Referrals, Insurance History) name the records with its
  `GetUserText()`.
- **Tests:** `RecordNamesTests`: the API's name in the row and the details without a read, no name or a bad one read by the program, a
  hidden record by its kind, a run item's API name, and the source check that no named text reaches an exception's message or a log line;
  `ClaimsCreateApiTests.Refusal_TheApisNames_InTheMessageBox_NeverInTheLogOrTheException`.
- **A withheld name (0.5.1):** the pin to OpenPMS-Dental-API 78577c9 (from 1751e4f): `RecordReference.Withheld` and
  `Problem.references[].withheld` (78577c9), generated as `ApiRecordReference.Withheld`, `ProblemReferencesItem.Withheld` and
  `AuthRefreshRefusedReferencesItem.Withheld`; nothing else in the generated client changed. The specification's other changes between the
  two pins: `RecordReference.Name`'s description names a patient as Open Dental's lists do (2cf6966, descriptions only), and
  `SpeechDraftQuote`'s required list names `Start`, the property it defines, in place of `Time`, which it never defined (f08e96b; a
  correction, not additive in form, and no operation of the client reaches it yet). A withheld name is shown by the record's kind alone and
  never read from the practice database (`RecordNames.GetFromApi`, `RecordNameText.FromApi`, `RecordReference.IsWithheld`).
- **The clinic rule:** the program's own names also hide by clinic as the API does (`RecordName.ClinicNum`, `RecordNames.HideUnseen` with
  the clinics seen, `RecordNames.GetClinicNumsSeen`, `RecordNameReader.GetClinicNumsSeen`; record-names.md, section 8).
- **Tests:** `RecordNamesTests.Alerts_AWithheldName_ByItsKindAlone_NeverReadFromTheDatabase_NotOpened`,
  `ClinicRestricted_TheProgramsName_HiddenForAnotherClinic_ClinicZeroIsEveryones`, `ClinicNumsSeen_ClinicsOff_NotRestricted_OrNoClinic_NoRestriction`;
  `ClaimsCreateApiTests.Refusal_AWithheldName_TheClaimByItsKindAlone_NeverReadFromTheDatabase`.

## Known limits

- The Workflow window is WPF; its About column and named Detail are covered by the tests without a window, not by a picture.
- A recurring charge's patient that is not found keeps its number (there is no name), and so does an e-mail recipient its caller gave no
  name.
- A refusal that comes as an `ApplicationException`, `ODException` or `Exception` of the claims area's writers (not a
  `ClaimsAreaFailedException`) shows the API's words with numbers in the window that catches it, as before NAMES: its message is what the
  logs write. The Workflow window's Patient column still reads the patient's name from the practice database, as before NAMES.
- A question's text (`Problem.question.text`) is shown as the API words it; its references are not used yet.
