# MOVE-PRACTICE: an existing practice moves to the OpenPMS API server

The design: [move-an-existing-practice.md](../specs/move-an-existing-practice.md). This note says what of the program's half is built.

## Made-up practices to compare a conversion with (its section 6.3)

The server converts a practice's database with SQL steps of its own. They are right when they make the same rows as the program's steps, which are written in C# up to 2026112451. `AdoptionValidation examples` makes what
both are compared on:

```powershell
tools\AdoptionValidation\bin\Debug\AdoptionValidation.exe examples --source 26.2 --variant usual --out C:\Temp\examples
```

| File | |
|---|---|
| `26.2-usual-1-before.sql` | a practice with Open Dental 26.2 (`--source 25.3.48` for the other version), in that version's published structure |
| `26.2-usual-2-after-2026112451.sql` | the same after `Adoption.Run` with the steps up to 2026112451, the last one in C# |
| `26.2-usual-3-after.sql` | after `Adoption.Run` with every step |
| `26.2-usual-steps.tsv` | each step with the rows that it added, changed or deleted, by key, and the columns. The three settings in which the program notes how far it is are left out |
| `26.2-usual-cases.tsv` | each row that is there for a step: whether the step has to change it or to leave it, and why |
| `26.2-usual-times.tsv` | where the run wrote its own time or its computer's name, and the file has 2026-12-01 08:00:00 or SYNTHETIC-TOOL |

- **Two practices of each version,** since some rules exclude one another: `usual` is what most practices have, `rare` the other way through each rule, and values that are easy to get wrong.
- **The program's own code converts** ([StepRecorder.cs](../../tools/AdoptionValidation/StepRecorder.cs) runs its steps one after the other, compares after each the tables that it can have written into, and at the end every table). The cases are in
  [ConversionCases.cs](../../tools/AdoptionValidation/ConversionCases.cs). A case that comes out otherwise, and rows that a step written in C# changes without a case, are problems: exit code 6.
- **The same input gives the same files.** Each is read into a new database again and has to be equal to the one it was written from, by table, next number and exact FLOAT value (the dump program rounds those to six
  digits: statements at the end of the file put them right).
- **Plain SQL for a plain client,** into an empty database. People, telephone numbers and addresses are made up.

Tests: `ConversionExamplesTests` holds the program's steps to the cases of both practices from 25.3.48, reads a file back, and looks that no file holds anything of the run. The command itself checks every practice that it makes.

## The name of Open Dental's update server

`Adoption.Run` takes the setting `WebServiceServerName` out at its end. It often names the old database server, which never gets this program, and while another computer is named none is offered to publish the first release. The server's conversion has to do the same.
Test: `AdoptionDbTests`.

## The computers (its sections 4.1 and 4.3)

`tools/workstation/connect.cmd` ([public-install.md, section 3](../specs/public-install.md#3-a-computer-is-connected)):

- **Beside Open Dental** it installs and connects as before, and says that Open Dental stays as the way back.
- **Over a version before 1.0** it runs the setup that lies in the folder, which asks the practice's server itself whether it may.
- **`/look`** changes nothing and says what would stand in the way.
- **`/back`** puts the version before 1.0 back, with its connection.

What `/back` needs is kept by the connection settings tool when a save takes the old connection out (`/keepold`, `OldConnection`): the settings file, the office CA and the record of the certificate, for administrators only. The certificate itself stays in the computer's store. After 30 days or with the next release the
updater service has the tool delete all of it (`/forgetold`, `OldConnectionTimer`). The updater's number stays 1: a computer that moves gets the new updater with the setup, and no other one needs it.

Tests: `ConnectWorkstationTests`, `OldConnectionTests`, `OldConnectionTimerTests`. By hand, not done yet: the real uninstaller and the real setup of 0.5.3 in `/back`.

## The first start on a moved practice

`MovedPracticeRealServerTests` ([tests/ApiTrialTests](../../tests/ApiTrialTests/README.md), "A moved practice") tries it against a real server on a moved, made-up practice: the numbers of
[practice-numbers.sql](../../tests/ApiTrialTests/Moved/practice-numbers.sql) against those before the move, in the database and as the service answers them, then the program without a database for an administrator and for the front desk, each with
four saves. It runs only when its variables name a kit.

**Found while the practice for it was made:** `AdoptionValidation adopt` ended with a failure (exit code 6) for every practice without a patient portal. Its row check refused the column `patient._portal_active_email`, which step 2026120501 adds;
the conversion itself was right. The rehearsal's made-up practices all had the column before. `migration-preview` said for such a practice that nothing is added, and now says what is. Test:
`ThePortalColumn_ThatTheStepAdds_IsExpected_AndNoOtherGeneratedOne`.
