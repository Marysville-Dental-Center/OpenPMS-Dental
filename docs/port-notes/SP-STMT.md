# SP-STMT: the statements area and aging through the OpenPMS API (built on the program's side)

2026-12-12. Design: [scheduled-processes-api.md](../specs/scheduled-processes-api.md), section 4; the rule for every area:
[openpms-api-mode.md](../specs/openpms-api-mode.md), section 3.1. Specification OpenPMS-Dental-API `40a9198` (the statements area) and
`1d7ec5c` (Merge Patients), pinned at a later commit of its main; the service's designs `docs/statements-area.md` (`4669547`, the
call-site table in its section 13) and `docs/patient-merge.md` (`0466894`).

The owner: the statements area moves to the API whole; mail and in-person statements go into a print batch; statements are drawn from the
practice's layouts; "Yes, to key store (Recommended)" for the e-statement sign-ins; "Merge through the API (Recommended)" for Merge
Patients (all 2026-12-12, [decisions](../decisions/owner-questions.md)).

## Done

- **Routing** (`OpenPmsDentalBusiness/Api/ApiRouting.cs`): two areas, `Statements` (feature `StatementsArea` on `/statements`,
  `Statements` and `Aging` on `/workflow/jobs`, and the 37 operations of `ApiStatements.OperationIds`) and `PatientMerge` (`mergePatients`,
  feature `PatientMerge` on `/patients`). Both route on every computer with this release; their step is
  `db/migrations/2026121240_statements_area_api.sql`, which also empties the program's aging lock (`AgingBeginDateTime`), now the API's.
  Without the API (no address, not served, down) every write of the area is refused with the area's message; nothing is written directly.
- **Business methods** (`Statements`, `StatementProds`, `Dunnings`, `Ebills`, `Ledgers`' aging, `AccountModules`, `RepeatCharges`): each
  write goes through `OpenPmsDentalBusiness/Api/ApiStatements.cs` when routed; the direct code stays only for the tests, which choose it
  with `ApiRouting.FuncIsRoutedOverride`. Aging of one family is `updateAccountAging`, of several `updateFamiliesAging`, of all `runAging`
  (`AgingRunL`, a progress window that polls `getAgingRunProgress`; A/R Manager, Finance Charges, Late Charges). The aging after a payment, a
  recurring charge, a claim payment batch, an ERA or an appointment's completion is shown or logged (IDs only) when the API refuses it; the
  payment itself stays saved.
- **Billing Options > Create List** (`FormBillingOptions`): `createBillingStatements` with the window's options
  (`StatementRunText.MakeBillingOptions`), then `getStatementRun` every 1.5 seconds in a progress window that never blocks the UI thread;
  the per-clinic result text as before. Saved defaults, `AgingServiceTimeDue` and the Scheduled Processes rows stay the program's
  preferences.
- **Billing List** (`FormBilling`): **Send** is `sendStatements` in chunks of 10,000, then the run's results (printed, e-mailed, sent,
  skipped with the reason, the files to save for Output to File, ClaimX and EDS, offered with a Save dialog or saved to the folder the
  preference names). A statement skipped `ChannelUnavailable` (specification `cd92d6b`) says which service is not set up, by the
  statement's mode: "not e-mailed: e-mail is not set up in the OpenPMS API" (the API has no e-mail area, or the clinic's sending address is
  not set) or "not sent electronically: the statement service is not set up in the OpenPMS API" (`StatementRunText.GetReasonText`). **Cancel** in the progress window cancels the run (`cancelWorkflowRun`); there is no Pause. The mail and in-person
  statements of a run come back as a print batch, shown in a print preview (`FormPdfPreview`, with the inserter barcode stamped when it is
  on); printed, it is marked printed (`markStatementMailingPrinted`). A new **Print Batches** button opens the batches still waiting.
  **E-mail From** is fixed: the API sends from the clinic's or practice's statement address. Delete is `deleteStatements` (Documents
  Never, From BillingList); the bulk edits are one `updateStatement` each.
- **Statement window** (`FormStatementOptions`): save and new are `updateStatement` / `createStatement`; unchecking Sent is
  `deleteStatementDocument`; Print and Preview show the API's PDF (`getStatementPdf`, Fresh for Preview) and mark the statement sent once
  printed; E-mail files the PDF (`createStatementDocument`) and opens the e-mail window as before; delete and cancel are
  `deleteStatements`.
- **Account module** (`ControlAccount`): invoices (`createStatementInvoice`, cancel deletes it), Limited and Limited Custom
  (`createLimitedStatement`), and the receipt, walkout, statement, e-mail and print paths (`createStatement`, `createStatementDocument`,
  `getStatementPdf`). Deleting an image that a statement points to takes it off the statement afterwards (`detachStatementDocument`, only for statement
  documents): the API refuses it (409 `document_exists`) while the document is there. Until this fix the program asked first, so no statement's document could be deleted in Imaging.
  A camera session deletes its photos in the same order (`OdPhotoStore.DeleteDocument`). `BillingL.PrintBatch` detaches a document that stays, for an electronic statement without a PDF, which the API would refuse;
  no way leads there with statements routed: `BillingL.SendStatements` has one caller, the Billing List's Send, which goes to `sendStatements` before it.
- **Electronic Billing** (`FormEbillSetup`): the e-bill rows through the API, the sign-ins through `setEbillCredentials` into the API's key
  store. They are never shown back: the boxes are empty, with "(kept)" in grey when the API holds one, and left blank keep it. The
  API takes the stored ones over at its deploy and empties the database columns.
- **Dunning messages** (`FormDunningEdit`, `FormDunningSetup`): `createDunning`, `updateDunning`, `deleteDunning`.
- **Create List with "All" clinics** sends no clinic numbers (`StatementRunText.GetClinicNumsToSend`): only an empty `ClinicNums` makes the API take the dunning messages of "All" clinics (`ClinicNum` -2),
  as the program did. Until this fix the window sent every clinic's number, and such a message was on no statement. For a user who is limited to some clinics "All" means those, so they are still
  sent, with -2 for the messages of "All" clinics when the API lists the feature `DunningAllClinics` on `/workflow/jobs`; an API without it would refuse the number, and those messages are then not on the statements this user makes.
- **Late charges** (`FormLateCharges`): `setStatementProdsLateCharge` and `clearStatementProdsLateCharge`. The statement products (the
  rows Late Charges reads) are now written for statements sent from the Billing List as well, which Open Dental's Billing sends never did
  (owner, 2026-12-12, "Fix the bug, consistently"; electronic statements sent without a PDF get rows with DocNum 0), so Late Charges may now
  reach statements sent from Billing. The program writes no statement product itself: a single statement's come with
  `createStatementDocument`; the old direct calls (`Statements.SyncStatementProdsForStatement` in Statement Options, the Account module
  and `Documents.CreateAndSaveStatementPDF`) are only on the path a test chooses and refuse to run while the area is routed.
- **Merge Patients** (`FormPatientMerge`): the window's checks and questions stay (the same patient, insurance plus a discount plan, both
  with discount plans, different names or birth dates, a merged chart that heads a family), and it now asks the per-field question itself
  (`ApiPatientMerge.GetPatFieldConflicts`; Cancel calls nothing). Merge is `mergePatients` with PatNumFrom, PatNumInto and the fields
  answered Yes (PatFieldsFromMerged), in a progress window; the API moves the records, the image files, the aging, the signals and the
  security log. The window then counts the documents left on the merged chart ("Some files belonging to the from patient were not
  copied.") and switches to the kept patient as before. The program writes no row in a merge: the API moves the statements and
  e-mail rows, leaves the merged chart's recalls in place and syncs the kept chart's recalls, as Open Dental did (owner, 2026-12-12: Merge
  Patients through the API ships with SP-RECALL, in the same release), and moves the EHR record (`ehrpatient`) when only the merged patient
  has one, the bug fix the owner chose the same day.

## Removed

- **Preferences > Account - General: Clear aging lock** and the aging lock's date and time: the API keeps one aging at a time itself.
- `BillingL.RunFromODService` and its five tests (`BillingTests`, the Open Dental Service's billing run): the API's `Statements` job does it.
  Their scenarios (the run's aging, the unsent statements deleted, the statements made by clinic, the e-mail and electronic ones sent, the
  result) are the service's to test.
- The Billing List's **Pause** (now Cancel in the progress window).
- `Patients.MergeTwoPatients`, `Patients.MergeTwoPatientPointOfNoReturn` and the helpers only they called (`Patients.MoveEmailForMerge`,
  `PatientNotes.Merge`, `InsPendings.FixRelationshipAfterMerge`, `PatientLinks.UpdateFromPatientClonesAfterMerge` and
  `DeleteCloneBetweenToAndFrom`, `Documents.MergePatientDocument(s)`, `CustReferences.GetOneByPatNum`), and the window's own image copy.
  `Patients.StringArrayPatNumForeignKeys` stays: the API's merge follows it (step 9), and `Patient_MergeTwoPatientPointOfNoReturn_ForeignKeyCheck`
  still checks it. The merge's database tests move to the service: insurance makes HasIns "I"; the kept chart keeps its discount plan, gets
  the merged one's only without insurance or a plan; eForms and their fields move; the e-mail address moves (and its log line); insurance
  pending rows move and a row whose patient is its subscriber becomes Self; the ortho placement date override is kept unless unset (owner,
  2026-12-05); inventory ledger and awaiting rows follow the procedures. The capture recovery tests now make the merged state themselves.

## Tests

`tests/OpenPmsApiTests`: `StatementsApiTests` (every routed business method against the fake API, `FakeStatementsApi`), `StatementRunTextTests`
(the run texts, `ChannelUnavailable` by the statement's mode, and the billing options), `PatientMergeApiTests` (the per-field question, the request, the refusals, the feature),
`ApiAreaTests` and `ApiSettingsTests` (three areas). `tests/PdfLibraryTests/StatementMailingPdfTests` (the print batch with and without the
inserter barcode). The database suites (`StatementTests`, `BPRINTTests`, `ODOPTSTests`, `BillingTests`, `LedgersTests`, `AgingDataTests` and
the rest) choose the direct path on their scratch databases.

**For the service:** `tests/StatementTests/StatementGoldenTests.cs` writes `tests/StatementTests/Golden/` (with
`OPMS_WRITE_STATEMENT_GOLDEN=1`): for four synthetic families, `AccountModules.GetStatementDataSet` as JSON and the statement drawn from the
default layout as a PDF, to compare the API's statement engine with; the test checks that the program's data set keeps its shape.

## For an office

Update the OpenPMS API to the release that serves the statements area and Merge Patients first, then the computers
([set up the OpenPMS API](../how-to/set-up-the-openpms-api.md#parts-of-the-program-that-use-the-api)). The API takes the e-statement
sign-ins into its key store at its deploy and empties the columns; nothing to enter again. How-to: [send statements and age accounts](../how-to/send-statements-and-age-accounts.md).

## Gallery

G-SP-STMT: Billing List (Print Batches; E-mail From fixed), Electronic Billing setup (sign-ins kept by the API, shown "(kept)") and
Preferences > Account - General without the aging lock, at 100% and 150%. Approved by the owner (2026-12-12, "Approve"; the after pictures
are rows of [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv)).
