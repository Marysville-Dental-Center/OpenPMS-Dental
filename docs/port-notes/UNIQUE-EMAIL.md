# UNIQUE-EMAIL: each patient has a different e-mail address (built)

Design: [unique-patient-email.md](../specs/unique-patient-email.md) (owner, 2026-12-05: "Approve and build"). It follows
[ADOPT-PORTAL-EMAIL](ADOPT-PORTAL-EMAIL.md), which kept the patient portal column and key.

## Done

- **The schema step** `db/migrations/2026120501_patient_email_unique.sql` (design, section 2): `patient._portal_active_email` becomes
  the non-empty address of every chart but Non-patient (1), Archived (3) and Deleted (4) ones (``case when `Email` <> '' and `PatStatus` not in (1,3,4) then `Email` else NULL end``; owner, 2026-12-05,
  narrowed the same day: "allow nonpatient, deleted and archived patient"), with its unique key
  `portal_active_email_uniq`: added when missing, redefined from the earlier active-patients-only expression, safe to run twice. The one
  recorded exception to Open Dental's tables (CLAUDE.md). The key compares by the column's collation: case and trailing spaces are ignored.
  `db/init/new-database.sql` is regenerated with it.
- **The step's check**, a new rule for every SQL step (migrations README, "A check"): one `-- check: SELECT ...` line before the first
  statement; every row it returns blocks the step before it is marked in progress, so nothing changes and the step is not left
  "interrupted". The refusal names the count and the first column only (PatNums here). The program's runner
  (`ForkMigrationStep.CheckBeforeRun`, called by `ForkMigrationRunner` before the in-progress mark), `tools/sql_steps.py` and the OpenPMS
  API's `db apply` honour it.
- **Before the update** (section 3): `PrefL.RunForkMigrations` reads `PatientEmailRule.GetShared()` when step 2026120501 is pending, before
  the question, the backup and any change. While patients share an address it shows **Patients Sharing an E-mail Address**
  (`FormPatientEmailShared`, Print and Export) and exits with code 177; the patients are corrected in the release run before.
- **The report** Reports > Standard > Lists > **Patients Sharing an E-mail Address**, the same window. The program's entries of the Lists
  (Supply Usage and this one) now go in their alphabetical places through `ForkStandardReports.MergeOrder`.
- **Saves** (section 4): `Patients.Insert` and `Patients.Update` turn MariaDB's 1062 on `portal_active_email_uniq` into an `ODException` with
  the rule's message, "This e-mail address is already on another patient's chart: <LName, FName> (PatNum <n>). Each patient must have a
  different e-mail address, or none." (on the server side of the Middle Tier, so every save path gets it). Checked before saving, with
  `PatientEmailRule.GetOtherWithEmail` (parameterized): Edit Patient (`Patients.ValidatePatientEdit`) and Add Family (the members among
  themselves and against every patient). Nothing is checked before the step has run.
- **Family copy**: "same for family" copies the phones and the text permission only (`UpdateEmailPhoneForFam`); Edit Patient's box reads
  **Phones same for entire family** and compares phones only; Add Family never copies the first member's address, and its setting in
  Setup > Preferences > Family is shown unavailable (kept as stored).
- **Merge** (`Patients.MoveEmailForMerge`): the patient merged from loses its address, which goes to the patient merged into when that one
  has none; logged under Patient Merge with the PatNums only.
- **Schema verifier**: the column's current definition everywhere; the earlier one only on a database step 2026120501 has not run on
  (`SchemaVerifier.WithBeforeStep`, `IsPortalEmailStepApplied`). The adoption tools (preview, rehearsal V5) and texts follow.

## Tests

`tests/ForkMigrationTests/UniqueEmailTests.cs`: the step file (three statements, its check), the check line's rules and refusal text, the
verifier's two definitions, the address comparison, the texts, the Lists order, and on a scratch database the check refusing with PatNums
only, `GetShared`, the step run twice and `IsPortalEmailStepApplied`. `PortalEmailKeptDbTests` now adopts a database with the earlier
definition and checks the step's result, the message on insert and update for every covered status and none for the exempt ones, the check before a save, Edit Patient's
validation, the family copy and the merge. `tools/test_sql_tools.py`: the check in `sql_steps.py`, and the real step on a patient table as a
patient portal made it. Gallery: `tests/UiRefreshTests/UniqueEmailGallery.cs` (`OPMS_UNIQUE_EMAIL_GALLERY`), at 100% and 150%, audited, approved by the owner on
2026-12-05 (`approved.tsv`, G-UNIQUE-EMAIL). The new window is on the layout grid (`grid-windows/6.tsv`, the layout snapshot).

Tests adapted to the rule: the schema checks of migrated databases (P262SchemaTests, M201Tests, InventoryTests) allow the column and key
by `SchemaVerifier.IsPortalEmailDifference`, and leave the `patient` table's checksum out (the virtual column changes it, not a stored value);
fixtures that gave several patients one address (M2DUNTests, P262BillingTests, UnitTests' Billing and eRx tests) give each its own; the
family copy's audit test (BAUDITTests) expects the phone, not the e-mail; the audit hook test (M2AUDITTests) allows the e-mail key's catch.
The adoption rehearsal (`tools/AdoptionValidation`) does runbook step 2 on its synthetic office before the baseline, as staff would; the
report comparison allows the portal column's changed values and count (`allowed-differences.adoption.json`; the count only as a number, through
a rule's new `AfterRegex`), and `adopt`'s row check holds every row to its own address (`AdoptionRowCheck.CheckPortalEmail`).

## Outside this repository

The OpenPMS API's `db apply` runs the step with its check and maps 1062 on patient writes to the same rule (PatNums only); the patient
portal's sign-in reads active patients through the API, not through this column. Done on 2026-12-05 (specification OpenPMS-Dental-API
e150d38 and 9e26920, and its implementation): the API holds the same rule with the same exempt statuses; `createPatient` and `updatePatient`
answer `409 email_taken`, the patient registration never sets an address another chart holds, the new-patient intake reuses the same
person's prospective chart (first and last name and birth date) or answers `EmailInUse` without writing, and a `MergeDuplicateCharts`
workflow job merges an intake's prospective chart into the same person's chart as Merge Patients does.
