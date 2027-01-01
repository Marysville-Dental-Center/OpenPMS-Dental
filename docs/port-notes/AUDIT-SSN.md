# Port note: AUDIT-SSN, Social Security numbers and the Audit Trail

Importing a patient form wrote one Sheet Edit entry into the Audit Trail (`securitylog`, `PermType` 42) with a line for each field it changed. For the
Social Security number the program writes "SSN changed": the Audit Trail says what was changed, and not from what to what.

The step below changes no entry that is stored already.

## The step

Fork step `2026122220`, `db/migrations/2026122220_audit_ssn_removed.sql`, has a level and no statement: running it changes nothing and logs nothing. The level stays because databases and
`db/init/new-database.sql` name it.

## Adoption

Adoption changes no existing entry and no old hash. `AdoptionRowCheck` compares `securitylog` (only adoption's own entries are added) and `securityloghash` with the original row by row, and
`allowed-differences.adoption.json` has no rule for `securityloghash`.

## Not covered

- **Subscriber IDs** are written as before.
- **Wording of Open Dental before 24.3.1**, which this repository does not hold.

No other place that writes a Social Security number into `securitylog` was found: Edit Patient, the Family module and Select Patient log only that it was shown, and the automatic eForm import never wrote it.

## Tests

`tests/ForkMigrationTests/AuditSsnRemovedStepTests.cs`: the step has no statement, and twenty-nine entries, their hashes and a hash without an entry are the same before and after it, run twice.
`RowCheck_HoldsTheOldEntriesAndNotesToWhatWasWritten` in `AdoptionValidation.Tests`: an adopted copy holds the source's texts, and a number taken out, another line, another column and a hash that is gone
are each caught without showing a text.
