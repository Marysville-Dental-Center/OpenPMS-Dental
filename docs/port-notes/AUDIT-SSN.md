# Port note: AUDIT-SSN, Social Security numbers removed from the Audit Trail

Importing a patient form wrote one Sheet Edit entry into the Audit Trail (`securitylog`, `PermType` 42) with a line for each field it changed, among them `SSN changed from '<old>' to '<new>'`, the numbers in
plain text. Open Dental did so, with these same words in the oldest version this repository holds (24.3.1), and this program up to 0.5.3. The program now writes "SSN changed". The owner, on the lines already
stored, 2026-12-22: **"Remove the numbers"** ([decision](../decisions/owner-questions.md#social-security-numbers-already-in-the-audit-trail-2026-12-22)).

## The step

Fork step `2026122220`, `db/migrations/2026122220_audit_ssn_removed.sql`, two statements for the plain client:

1. The `securityloghash` rows of the entries concerned are deleted. The hash has no key and covers the entry's text, so a nine-digit number could be found again from it by trying them all.
2. In those entries, each line that starts with `SSN changed from '` becomes `SSN changed`, to the end of the line. The values are what a person typed, so the closing quote and the digits decide nothing. A
   value may hold line breaks (a form's box that is tall or grows takes them): every field's line has the words ` changed from '`, so a following line with text and without them belongs to the value and goes with
   it. The line break before the next field, or at the end of the text, stays.

Nothing else in an entry changes, and no other entry: not one of another permission, nor one that has the words inside another field's value. Run again, or cut off anywhere, it ends the same. The log gives
counts. It is a one-time change of rows of Open Dental's table, which the owner decided; only a backup undoes it. Backups and an archive database keep what they hold.

## Adoption

`AuditSsnPlan` counts the entries and hash rows in the original with the step's own pattern (a test holds the two together). `migration-preview` prints the counts; `AdoptionRowCheck` holds the adopted copy to
exactly the texts the step makes of the original's and to exactly those hash rows gone. `securityloghash` has its whole-table rule in `allowed-differences.adoption.json` again for this, held row by row by that
check. The rehearsal's fixture has three such entries, two with a synthetic number.

## Not covered

- **Subscriber IDs.** The same entries hold lines for the insurance subscriber IDs (`ins1SubscriberID changed from ...`), which some plans make the Social Security number; the 834 import and the removal of a
  subscriber from a plan log them too. They are left as they are.
- **Wording of Open Dental before 24.3.1**, which this repository does not hold.

No other place that writes a Social Security number into `securitylog` was found: Edit Patient, the Family module and Select Patient log only that it was shown, and the automatic eForm import never wrote it.

## Tests

`tests/ForkMigrationTests/AuditSsnRemovedStepTests.cs` (5): twenty-two texts, ten of them with line breaks in a value, seven entries to keep, no digit left, the hashes, and the step cut off. `RowCheck_HoldsTheAuditTrailToTheTextsTheSsnStepLeaves` in
`AdoptionValidation.Tests`: a number left, part of one, another line, another column, an entry without a number, a hash too many or too few, each caught without showing a text.

The gate (full build with analyzers, then the suites), all passed: ForkMigrationTests 158, 2 skipped; InitSqlTests 26; AdoptionValidation.Tests 73; BEFTests 30; ProjectFileTests 171, 1 skipped; NoHqTests 147.
Before the lines of a broken value were taken too: P262SchemaTests 30, 4 skipped; M201Tests 24, 2 skipped; BAUDITTests 79.
