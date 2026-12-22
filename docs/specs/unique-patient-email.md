# Each patient has a different e-mail address (UNIQUE-EMAIL)

Package **UNIQUE-EMAIL**. Owner decisions of 2026-11-25 (owner question 12 in [decisions/owner-questions.md](../decisions/owner-questions.md)),
2026-11-26 (deferred) and **2026-12-05** (this design; [decision](../decisions/owner-questions.md#schema-steps-applied-by-the-openpms-api-the-patient-e-mail-index-2026-12-05)).

> **Status: approved (owner, 2026-12-05: "Approve and build"), built ([port note](../port-notes/UNIQUE-EMAIL.md)).** Open points 1 and 2 answered (section 9). It replaces the 2026-11-26 design's on/off setting, which is kept below under
> "The earlier design (2026-11-25, superseded)" with its review findings.

## The owner's answers (2026-12-05)

- **Keep the index, as a schema step** ("A: keep the index"; "Build it"): the one recorded exception to "never change Open Dental's tables"
  ([CLAUDE.md](../../CLAUDE.md)).
- **For every patient, not just active ones** ("Unique for all"): no two patients share a non-empty e-mail address. **Narrowed the same
  day** (owner, 2026-12-05, through the OpenPMS API session: "allow nonpatient and deleted patient", then "allow nonpatient, deleted and
  archived patient"; confirmed here, "Yes, exempt 1, 3 and 4"): **Non-patient (1), Archived (3) and Deleted (4) charts are exempt**; they
  may share an address with anyone. Every other status (Patient, Inactive, Deceased, Prospective) is covered. A merge archives the chart it
  merges from, so a merge alone settles a duplicate.
- **A save that hits it gets the program's own message** ("Own message").
- **"Same for family" and Add Family copy phones only**, never the e-mail.
- **Before the upgrade, the patients who share an address are listed and corrected** ("prompt which patients share. correct it before
  upgrade"): the upgrade does not run until there are none.

## 1. The rule and the schema

- The rule: two charts the rule covers (every status but Non-patient, Archived and Deleted) never have the same e-mail address. The comparison is the key's: the column's collation (`utf8mb3_general_ci`,
  `PAD SPACE`), so case and trailing spaces are ignored. An empty address is no address and never conflicts.
- The column keeps its name, `patient._portal_active_email` (a patient portal signs in by it), with a new expression, and its unique key
  `portal_active_email_uniq` stays:
  ``varchar(100) GENERATED ALWAYS AS (case when `Email` <> '' and `PatStatus` not in (1,3,4) then `Email` else NULL end) VIRTUAL``,
  ``UNIQUE KEY `portal_active_email_uniq` (`_portal_active_email`)``.
  The name now says less than the rule (it holds for inactive and prospective patients too); renaming it would break the portal's sign-in,
  so it stays.
- `SchemaVerifier.PortalActiveEmailColumnDefinition` becomes the new expression. The verifier also accepts the old one (`PatStatus` = 0) only
  below the step's level, so an adopted database that has the old column still matches until the step runs. Open Dental's next schema still
  applies on top: it never touches the column. An Open Dental conversion that rebuilds `patient` would have to keep it (review finding 1);
  the verifier reports any other definition.

## 2. The schema step

`db/migrations/<level>_patient_email_unique.sql`, plain SQL (runs in the program's runner and in the OpenPMS API's `db apply`), safe to run
twice:

```sql
ALTER TABLE `patient` ADD COLUMN IF NOT EXISTS `_portal_active_email` varchar(100) GENERATED ALWAYS AS (case when `Email` <> '' and `PatStatus` not in (1,3,4) then `Email` else NULL end) VIRTUAL;
ALTER TABLE `patient` MODIFY COLUMN `_portal_active_email` varchar(100) GENERATED ALWAYS AS (case when `Email` <> '' and `PatStatus` not in (1,3,4) then `Email` else NULL end) VIRTUAL;
ALTER TABLE `patient` ADD UNIQUE KEY IF NOT EXISTS `portal_active_email_uniq` (`_portal_active_email`);
```

A database where the column is there with the active-only expression gets the new one (`MODIFY`); where it is already new, nothing changes.
Each `ALTER` either completes or leaves the table as it was. With any two covered charts sharing an address, the `MODIFY` or the key fails (1062)
and the step stops; section 3 keeps that from happening. `db/init/new-database.sql` gets the column and key.

## 3. Before the upgrade: patients who share an address

- **The check:** one read, `PatientEmailRule.GetShared()`: every non-empty `Email` that two or more covered charts have (both sides filtered
  by `PatStatus NOT IN (1,3,4)`), compared as the key compares, with each patient's name, PatNum, status and birthdate. Parameterless SQL, no patient
  data in any log (counts and PatNums only).
- **In the program:** when the start-up check finds this step pending (`ForkVersionGuard`, before the backup and the runner), it runs the
  check. With any found, it does not upgrade: a window **Patients sharing an e-mail address** lists them, grouped by address, with Print
  and Export, and says to give each a different address (or none) in the current version, then start this version again. The program then
  exits without changing the database, so the workstations keep running the current version meanwhile. With none, the upgrade runs.
- **Before installing:** the same list in the current release (a report under Reports > Lists, added with this package's predecessor
  release) so an office can clean up ahead of time. (Open point 1.)
- **The OpenPMS API's `db apply`:** runs the same check (the query is in the step's comment, `-- check:`) before this step and refuses with
  the count and the PatNums only; its design is the API implementation's (coordinated, section 8).

## 4. Saves

- **The message**, one text: "This e-mail address is already on another patient's chart: <LName, FName>, born <birth date>. Each patient must
  have a different e-mail address, or none (Non-patient, Archived and Deleted charts are exempt)."
- **Before saving**, `PatientEmailRule.GetSaveProblem(email,patNum,status)` (nothing for an exempt status), through `GetOtherWithEmail`
  (parameterized, covered charts only, comparing as the key compares): Edit Patient (OK), Add Family (also among its own new members, before the first insert), sheet and eForm import, the
  Patient Status tool. Each shows the message and saves nothing; the Patient Status tool leaves only the patients concerned as they are.
- **Nobody to ask, or many patients** (2026-12-22, [api-patients.md](api-patients.md), section 9): auto import of an eForm, the 834 import and the
  Paperless Technology file watcher leave a taken address out (`PatientEmailRule.KeepEmailIfTaken`), import the rest and say so. **An HL7
  message** too (owner, 2026-12-22; [inventory-answers.md](inventory-answers.md), A7): the patient, or the guarantor it names, keeps the address
  they had, or none when new, and the message's note says "The e-mail address was left out: it is already on another patient's chart." with the
  PatNum. **Clones** and a
  family member added in the Family module never get the patient's address.
- **Every other save** (bridges, the API paths, the Middle Tier) goes through `Patients.Insert`/`Update`: a `MySqlException`
  1062 naming `portal_active_email_uniq` becomes an `ODException` with the message, on the server side of the Middle Tier (review finding
  5). No other duplicate-key error changes.
- **"Same for family"** (`checkEmailPhoneSame`, `Patients.UpdateEmailPhoneForFam`) copies the phones and text permission only; its label
  becomes "Phones same for entire family", and a note under the e-mail box says each patient has their own. **Add Family** no longer fills
  members 2 to 5's e-mail from member 1's.
- **Merging patients:** the patient merged from keeps its record (archived, which the rule exempts). The address moves to the chart kept:
  the merge clears the from-patient's e-mail, copying it to the target first when the target has none (logged). (Open point 2.)

## 5. Adoption and the checks

- Adoption keeps an existing column and key as today (`Adoption.KeepPortalActiveEmail`); the step then gives every database the new
  definition. A database without them gets them from the step.
- `migration-preview`, the rehearsal (V5) and `HeadlessAdoption` accept the old or new definition before the step, only the new after.
- The tools' allowed differences and `AdoptionValidation` stay as they are (they already allow the column and key).

## 6. Tests

- Unit: the message; `IsPortalEmailDuplicateKeyError` (1062 on that key only); the step file passes `sql_steps.py`'s rules.
- Database (`UniqueEmailTests`, scratch `test_uniqueemail_*`): the step on a database without the column, with the old one, with the new
  one, twice; refused with duplicates (and the database unchanged); the check finds duplicates ignoring case and trailing spaces, across
  statuses, and not empty addresses; `Patients.Update` with a duplicate throws the message; "same for family" leaves e-mail alone; merge;
  `SchemaVerifier` matches after the step; `new-database.sql` has the column and key.
- UI: the duplicates window and the changed Edit Patient label on the layout grid, a before/after gallery at 100% and 150%.

## 7. Documents

Port note `docs/port-notes/UNIQUE-EMAIL.md`; a how-to, "Each patient has a different e-mail address" (what staff see, fixing the list before
an upgrade); ADOPT-PORTAL-EMAIL and the adoption runbook (the new definition); release notes (the upgrade may stop and list patients).

## 8. Outside this repository

- **The OpenPMS API** applies the step at deploy (section 3, its check); its patient writes get the same 1062 and answer with the same
  rule (done on 2026-12-05: `409 email_taken`, and the intake's `EmailInUse`; specification OpenPMS-Dental-API e150d38 and 9e26920).
- **A patient portal** that signs in by `_portal_active_email` now finds inactive and prospective patients' addresses too (never Non-patient,
  Archived or Deleted ones): it must check the patient's status itself if only active patients may sign in.

## 9. Open points

1. The report in the release before (section 3): **added** (owner, 2026-12-05: "Add the report").
2. Merge: clear the from-patient's e-mail, copying it to the target when the target has none: **yes** (owner, 2026-12-05: "Move it").
3. Patients with no address are unaffected; offices that keep one family address on every member's chart lose that habit: the address
   stays on one member (the guarantor, by the office's choice during cleanup).

## The earlier design (2026-11-25, superseded)

### The setting

- Preference row `ForkPatientEmailUnique` (fork name, like the other `Fork*` rows): `1` on, missing or `0` off. Off by default.
- The setting is **on exactly when the column and key exist** with the expected definitions (`SchemaVerifier.PortalActiveEmail*`). The
  preference records the choice; the program reads the schema (once per start and after a change) and, when the two disagree, follows the
  schema and writes the preference to match, with a log line. So an adopted database that has the key is "on" without any step, and adoption
  itself writes the preference (`Adoption.KeepPortalActiveEmail`: `1` when the key is kept).
- The column and key are the only addition to an Open Dental table this program makes. The schema rule otherwise forbids it; this one is the
  owner's decision, and the verifier already allows exactly this column and key against every reference, so a database with them still
  matches Open Dental's reference schema and Open Dental's next schema still applies on top (it never touches the column).

### Where it is set

Setup, Preferences, Family, General: a row "Each active patient has a different e-mail address" with its state ("On" / "Off") and a
button **Change...**, which opens the window **Patient e-mail addresses** (a native standalone window, Setup and Security Admin
permissions):

- **Turning on.** The window lists the active patients (`PatStatus` Patient) whose e-mail address another active patient also has, grouped
  by address (name, PatNum, birthdate; double-click opens the patient). With any listed, **Turn on** is disabled and the text says to give
  each a different address first. With none, **Turn on** runs, with a progress window, `ALTER TABLE patient` + `SchemaVerifier.PortalActiveEmailAddDdl`
  (MariaDB builds the key; on a large table this takes a while and locks `patient`, which the window says), writes the preference and a
  Setup security log entry, and refreshes the preference cache everywhere (signal).
- **Turning off.** Asks for confirmation ("A patient portal that signs patients in by e-mail address may rely on this rule"), then drops the
  key and the column, writes the preference and the log entry.
- A failure (a duplicate added in the meantime, a lock timeout) leaves the schema as it was and shows the reason; the list refreshes.

### Where it is checked

When on, a save that would give an active patient an address another active patient has is stopped with one message:

> Another active patient, <LName, FName> (PatNum <n>), already has the e-mail address <address>. Each active patient must have a
> different e-mail address (Setup, Preferences, Family).

- **Before saving**, through `Patients.GetActiveWithEmail(email,patNumExclude)` (a parameterized `SELECT ... WHERE PatStatus=0 AND
  Email=@email AND PatNum<>@patNum`, so the comparison uses the column's collation, as the key does: case and trailing spaces ignored):
  Edit Patient (FormPatientEdit OK), Add Family (FormPatientAddAll), the recall list's e-mail edits (FormRecallList), sheet import
  (FormSheetImport) and eForm import (FrmEFormFillEdit / the import rules), and reactivating a patient (a change of `PatStatus` to Patient:
  FormPatientEdit, FormPatientStatusTool, which reports each patient it skips).
- **Every other save** (HL7, X834, bridges, the API paths, the Middle Tier) goes through `Patients.Insert` and `Patients.Update`. There a
  `MySqlException` with error 1062 on `portal_active_email_uniq` becomes an `ODException` with the same message (looking up the other
  patient), so the caller's usual error handling shows or logs it. No other duplicate-key error is changed.
- Merging patients (FormPatientMerge) is not affected: the patient merged from becomes inactive.

### Tests

- Unit: the message text; `IsPortalEmailDuplicateKeyError` recognizes 1062 on that key only.
- Database (new suite `UniqueEmailTests`, scratch databases `test_uniqueemail_*`): turning on with duplicates is refused and lists them;
  turning on creates exactly the verifier's definitions and `SchemaVerifier` still reports a match; the pre-save check finds a duplicate
  ignoring case and trailing spaces and ignores inactive patients and the patient itself; `Patients.Update` with a duplicate throws the
  message; turning off drops both; the preference follows the schema when they disagree; adoption of a database with the key writes `1`.
- UI: the Family General row and the new window on the layout grid at 100% and 150% (`GridRulesTests`), a before/after gallery.

### Documents

Port note `docs/port-notes/UNIQUE-EMAIL.md`; a how-to guide with screenshots, "Require a different e-mail address for each patient"
([how-to/](../how-to/README.md)); ADOPT-PORTAL-EMAIL and the runbook say adoption turns the setting on; the roadmap entry moves to "Done".

### Open points

- The window's permission: Setup, plus Security Admin because turning off can break a portal's sign-in. Recommended as written.

### Review findings (2026-11-26)

A separate review agent checked this design before implementation. Its findings, to settle when the work resumes:

1. **The schema rule.** Owner decision 12 lets adoption *keep* an existing `_portal_active_email` column and its key. It does not let the
   program add them to `patient`, or drop an office's key. Either the owner makes an explicit exception (recorded with the owner's words,
   and in the standing rules), or the rule's data moves to a fork-only table. An Open Dental conversion that rebuilds `patient` (`CONVERT TO`,
   a changed `Email`) would also change a generated column's definition, and `SchemaVerifier` would report it.
2. **Not every save goes through `Patients.Insert`/`Update`.** `Patients.UpdateEmailPhoneForFam` writes `Email` for a whole family with
   raw SQL (Edit Patient's "same for family" box). With a unique key on, it fails for any family with two active members, after the
   patient row itself was saved (MyISAM, no transaction). The design must skip or pre-check that propagation.
3. **The save paths.** Add Family is `WpfControlsOD/Frms/FrmPatientAddAll.xaml.cs`; it copies member 1's address to the others and inserts
   in a loop, so its check must also catch duplicates among its own members before the first insert. The Recall List edits no patient
   e-mail (drop it from the list). The eForm import saves in `OpenPmsDentalBusiness/EForms/EFormImport.cs`. The Patient Status tool can
   reactivate patients, so its check stays.
4. **The duplicate query.** `Db`/`DataCore` reads take no parameters, so a read either uses `POut` or a new parameterized read. Compare on
   the key's own expression (`_portal_active_email`, utf8mb3_general_ci, PAD SPACE) so the check and the key agree, and test a non-ASCII
   address (the connection is utf8mb4).
5. **The duplicate-key error** is detectable: `RunDbAction` rethrows `MySqlException` unchanged, and the existing portal tests already see
   `DuplicateKeyEntry` and the key name. Translate it on the server side of the Middle Tier, because `DtoProcessor` passes only an exact
   `ODException` to the client.
6. **The preference duplicates the schema.** Every workstation writing it when the two disagree is racy; derive "on" from one server-side
   method, or let only the setting window and adoption write it.
