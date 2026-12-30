# The start of the API trial

The trial of the areas does the same action twice, by the program itself and through the OpenPMS API, from the same rows, and compares the two databases. This folder makes those rows: one dump, which both sides load. All of it is
made up: fictional names, telephone numbers 555-01xx, addresses at example.com.

```powershell
.\tools\ApiTrial\New-TrialStart.ps1 -Out C:\trial\start.sql
.\tools\ApiTrial\New-TrialStart.ps1 -Out C:\trial\start-hl7.sql -WithHl7 -TrialFolder C:\trial
```

It needs MariaDB 10.11 on `127.0.0.1:3306` (root; a password, if any, in `SYNTH_DB_PASSWORD`) and, unless `-SkipBuild` is given, what [building](../../docs/develop/building.md) needs. It takes about 20 seconds.

| File | What |
|---|---|
| `New-TrialStart.ps1` | makes a scratch database of its own, fills it, checks it, writes the dump and drops the database, whatever happened |
| `practice.sql` | what [SyntheticData](../SyntheticData/README.md) leaves out: three clinics, the trial's users, supplies, the time clock; and every outside connection off |
| `old-rows.sql` | the kinds of rows that an older database carries. Plain SQL that needs only a new database, so it can be run over another start too |
| `column-rows.sql` | after `old-rows.sql`: a row with a zero date for each date column, and one with NULL for each text column that may hold it. Made by `New-ColumnRows.ps1` |
| `read-rows.sql` | made-up patients that no action uses, with what the reads of Edit Patient, its referral windows, the Images module and the letters show; evaluations of the dental school with their rows; two files of a payer (ERAs) with the claims that they pay; a lab slip, the paper of a prescription and referral slips, which are found by what they were made from |
| `left-out-rows.sql` | a made-up text, "sample-...", for every password, key or number that the OpenPMS API leaves out of its lists and that is empty: program links, preferences, clearinghouses, e-mail accounts, clinics, employees, providers. So a window that stops at such a column stops in the trial too. Everything stays off; what `outside-connections.sql` takes for a connection stays empty, and the file names it |
| `New-ColumnRows.ps1`, `column-values.txt` | the script that writes `column-rows.sql` from the schema, and what the rows hold where the schema does not say it |
| `Run-ApiTrial.ps1` | runs the trial against the service's kit ([how](../../tests/ApiTrialTests/README.md)) |
| `outside-connections.sql` | names every outside connection that is not off; it only reads |

`tests/InitSqlTests` (`ApiTrialSqlTests`) runs the SQL files on a new database, and `tools/SyntheticData/SyntheticData.Tests` (`FillTests`) the filling.

## What the script promises

- **Only its own data.** Everything comes from this checkout: `db/init/new-database.sql`, `SyntheticData fill` (120 families, about 280 patients, one year back and 90 days ahead), then the four SQL files. The script takes no database and no
  dump as a source, and writes only to the database that it has just made (`synth_trial_...`). It refuses when `db/init/new-database.sql` differs from the commit of the checkout.
- **The same again.** The same commit, seed (`-Seed`), date (`-Date`, today by default) and size (`-Families`) give the same dump, byte for byte.
- **Nothing reaches outside.** Program links, e-mail accounts, texting, card processors, clearinghouses, electronic statements and HL7 interfaces are off, and no user or account has a password. The script checks it at the end and writes no
  dump otherwise. A kit that has a stand-in for the mail server gives the start one e-mail address with it, after the script (docs/specs/api-trial.md, 4.13).
- **It says what is in it:** the rows of each table, and the tables that the program writes and that are empty.

**One schema for the start and the program.** Make the start anew, from the commit of the program that runs on the kit: its database then has all fork steps. A kit gives the service its rights for the tables that are there when it is set up,
so a step that comes later leaves a table that the service sees and may not read. A dump that lacks steps needs their files from `db/migrations` before the kit gives the rights (the option for more SQL of the kit's setup).

With `-WithHl7` one HL7 interface (version 2.6, files) is on, with the folders `hl7\in` and `hl7\out` of `-TrialFolder`. Nothing else differs. The script does not make the folders.

## The trial's own tables

They are in the trial's dump and nowhere else: not in `db/init/new-database.sql` and in no fork step. The comparison leaves them out.

| Table | Columns | What |
|---|---|---|
| `openpms_trial_start` | `SchemaCommit`, `Seed`, `MadeOn` | one row, written last: this is a made-up start. Whoever loads a dump for the trial refuses one without it. `MadeOn` is the day the data was made for |
| `openpms_trial_row` | `Kind`, `TableName`, `KeyNum` | the old kinds of rows by name, made by `old-rows.sql` and `column-rows.sql` |

Both databases of the trial are loaded from one dump, so `openpms_trial_start` is the same in both. What tells the two apart is another table, `openpms_trial_mark`: the kit that loads the dump writes it into each, different on
purpose. It is not in the dump.

An action that needs "a procedure with a zero date" asks:

```sql
SELECT KeyNum FROM openpms_trial_row WHERE Kind='zero-date' AND TableName='procedurelog';
```

## Users

| User | Number | Rights |
|---|---|---|
| `trial.admin` | 6000001 | a group of the trial's own, with nobody else in it: every permission type of `grouppermission` and `forkgrouppermission` but AdjustmentTypeDeny, which takes rights away; no limit of a date or days |
| `trial.frontdesk` | 6000002 | a group of the trial's own: the seven modules and the everyday rights of a front desk (appointments, patients, procedures, claims, payments, commlogs, insurance, reports), without a date limit; no setup and no security |
| `trial.nopermission` | 6000003 | a group without a permission, for trying what is refused |
| `trial.dayslimit` | 6000004 | as the front desk; where a permission takes a limit, it is 7 days |
| `trial.oneclinic` | 6000005 | as the front desk, restricted to the Harbor Clinic (6000001) |
| `trial.instructor` | 6000006 | an instructor of the dental school (the user's provider): the modules but the Account, completed procedures, Instructor Edit; no Admin Evaluation Edit |
| `trial.student` | 6000007 | a student (the user's provider): as the instructor, without Instructor Edit. The kit gives these two a password only when it is told to: `trial.sh setup --sign-ins` takes a file with their names |

The group Regular Users of a new database has none of the seven modules, so no user of the trial is in it. The groups of a new database stay as they are.

None has a password: the kit sets how they sign in. The clinics are Harbor (6000001), Hillside (6000002) and Old Mill (6000003); a family is in one of them, an operatory too.

## The old rows

Every key in `old-rows.sql` is 7,000,000 or higher and says its block: block 12 has 7001200 to 7001299 in every table. The patients are called Oldrow and the number of the block. The number 7999999 is in no table: what points nowhere points
there. Dates count from the day (`SET @trial_day='2026-12-01'` before the file, or it is today), but for the signed ones, where the date is part of what was signed.

| Block | What | Met by | Kinds |
|---|---|---|---|
| 00 | What the other blocks stand on: providers, clinics, codes, a carrier and a plan of their own | every area | (none: what the others stand on) |
| 01 | Zero dates (0000-00-00) beside 0001-01-01, the "no date" of today | Patients, Appointments, Ledger, Claims, Treatment plans, Tasks and commlog, Clinical | `zero-date`, `no-date` |
| 02 | NULL where a new row has an empty text | every area that reads a text | `null-text` |
| 03 | Numbers that point nowhere: provider, clinic, operatory, definition, code, referral, problem, allergy, medication | Patients, Appointments, Procedures, Clinical | `provider-gone`, `provider-zero`, `clinic-gone`, `clinic-negative`, `operatory-gone`, `patient-gone`, `appointment-gone`, `procedure-code-gone`, `procedure-code-zero`, `procedure-gone`, `definition-gone`, `list-entry-gone`, `not-on-the-list` |
| 04 | Rows that still point at a deleted procedure (ProcStatus 6) | Procedures, Ledger, Claims, Treatment plans | `deleted-procedure`, `deleted-procedure-in-use` |
| 05 | Insurance that points nowhere: patplan without inssub, inssub without plan or subscriber, plan without carrier, claim rows without a claim | Insurance setup, Claims | `patplan-without-inssub`, `inssub-without-plan`, `inssub-without-subscriber`, `plan-without-carrier`, `plan-gone`, `plan-of-another-inssub`, `claim-gone`, `procedure-gone`, `claimpayment-gone`, `patient-gone`, `patplan-gone`, `claimpayment-without-claims` |
| 06 | Families that do not fit together: a guarantor who is another one's dependant, who is gone or deleted; a super family without its head | Patients, Ledger | `guarantor-is-a-dependant`, `guarantor-gone`, `guarantor-zero`, `guarantor-deleted`, `guarantors-of-each-other`, `super-family-head-gone` |
| 07 | Hidden and deleted things that are in use | Appointments, Procedures, Setup lists, Insurance setup, Time clock | `hidden-in-use` |
| 08 | Every patient status, each with something still open; merged patients | Patients, Appointments, Ledger | `patient-non-patient`, `patient-inactive`, `patient-archived`, `patient-deleted`, `patient-deceased`, `patient-prospective`, `merged-away`, `merged-into`, `clone` |
| 09 | Values of earlier versions that are no longer written | Appointments, Claims, Insurance setup, Tasks and commlog | `old-value`, `zero-date` |
| 10 | Appointments that do not agree with their procedures: planned ones without a place in the order, complete ones without procedures | Appointments, Procedures | `planned-without-place`, `planned-twice-scheduled`, `complete-without-procedures`, `complete-with-open-procedure`, `scheduled-with-complete-procedure`, `without-pattern`, `strange-pattern`, `over-midnight`, `scheduled-without-date`, `scheduled-without-operatory`, `scheduled-in-the-past`, `overlapping`, `on-another-patients-appointment` |
| 11 | Signatures as earlier versions wrote them | Procedures, Treatment plans, Tasks and commlog, Forms | `signature-valid`, `signature-over-windows-line-ends`, `signature-broken`, `signature-typed`, `signature-topaz`, `signature-second-signer` |
| 12 | Rows that are there twice: estimates, recalls, insurance checks, fees, user settings, plans with the same place, fields, measurements | Claims, Appointments, Insurance setup, Setup lists, Clinical, Preferences | `double`, `same-ordinal`, `ordinal-from-two`, `ordinal-zero` |
| 13 | Texts with characters that need care: apostrophes, backslashes, lone line feeds and returns, tabs, symbols, blanks at the ends, markup | every area that writes a text | `text-special`, `text-empty`, `text-long`, `text-control-character` |
| 14 | Amounts with more than two decimals, splits that do not add up, write-offs above the fee | Ledger, Claims | `many-decimals`, `negative-fee`, `splits-do-not-add-up`, `payment-without-split`, `negative-payment`, `income-transfer`, `write-off-above-fee`, `negative-write-off`, `paid-above-fee`, `check-does-not-add-up`, `empty-deposit` |
| 15 | Splits that point nowhere, at themselves or at what does not fit | Ledger | `procedure-gone`, `split-of-itself`, `payplan-gone`, `unearned-on-a-procedure`, `unearned-not-in-account`, `payment-gone`, `payment-zero`, `patient-gone`, `transfer-not-zero`, `future-date`, `clinic-negative`, `code-gone` |
| 16 | Claims in every state and of every type; claims whose rows say something else than the claim | Claims, Ledger | `claim-unsent`, `claim-held`, `claim-waiting`, `claim-probably-sent`, `claim-sent`, `claim-received`, `claim-secondary`, `claim-predetermination`, `claim-other`, `claim-capitation`, `claim-supplemental`, `claim-rows-disagree`, `claim-without-dates`, `claim-total-payment`, `claim-without-rows`, `claim-without-status`, `claim-partly-paid`, `claim-resent`, `another-patients-row` |
| 17 | Payment plans: static, dynamic, closed, of insurance; charges and guarantors that point nowhere | Ledger | `payplan-static`, `payplan-dynamic`, `payplan-closed`, `payplan-insurance`, `guarantor-gone`, `patient-gone`, `payplan-gone`, `provider-gone`, `provider-zero`, `procedure-gone`, `zero-date` |
| 18 | Treatment plans: rows without a plan, plans without rows, two active ones, procedures in no plan | Treatment plans | `active-twice`, `without-rows`, `patient-gone`, `plan-gone`, `plan-zero`, `procedure-gone`, `planned-in-no-plan`, `complete-in-a-plan` |
| 19 | Chart: teeth, surfaces and ranges that are not valid, units of 0, group notes, exams, drawings | Procedures, Clinical | `tooth-empty`, `tooth-invalid`, `quadrant-empty`, `units-zero`, `future-date`, `status-zero`, `locked`, `group-note`, `procedure-gone`, `invalid-measurement`, `exam-gone`, `invalid-drawing`, `invalid-code`, `zero-date` |
| 20 | Recalls: intervals of nothing, dates that do not agree, disabled ones | Appointments | `interval-zero`, `dates-disagree`, `disabled`, `type-zero` |
| 21 | Tasks in lists that are gone or go in a circle, done tasks without a time, notes and marks of no task | Tasks and commlog | `list-in-a-circle`, `list-gone`, `done-without-time`, `open-with-finish-time`, `patient-gone`, `appointment-gone`, `list-archived`, `task-gone`, `user-gone` |
| 22 | Messages of nobody, to nobody and in odd forms; e-mails with their files gone | Tasks and commlog, Email | `patient-gone`, `patient-zero`, `several-addresses`, `file-gone`, `zero-date` |
| 23 | Pictures without a category, a file, a patient or a mount | Images | `category-gone`, `category-zero`, `file-name-empty`, `mount-gone`, `patient-gone`, `place-used-twice`, `picture-in-the-database`, `zero-date` |
| 24 | Forms without fields, of a definition that is gone, not finished | Images and forms | `without-fields`, `definition-gone`, `form-gone`, `not-finished`, `zero-date` |
| 25 | Users and groups: in no group, restricted without a clinic, two of a name, grants of nothing | Security | `user-without-group`, `restricted-without-clinic`, `same-user-name`, `empty-user-name`, `group-gone`, `grant-twice`, `many-days`, `user-gone`, `zero-date` |
| 26 | Time clock: events without an end, in the future, of nobody; pay periods that overlap | Accounting, time and supplies | `without-end`, `end-before-start`, `future-date`, `employee-gone`, `over-midnight`, `overlapping`, `zero-date` |
| 27 | Supplies, orders, equipment and labs that point nowhere | Accounting, time and supplies | `supplier-gone`, `same-place`, `double`, `supply-gone`, `order-gone`, `not-placed`, `equipment-gone`, `zero-date` |
| 28 | Accounting: entries without a transaction or an account, a transaction out of balance | Accounting, time and supplies | `out-of-balance`, `without-entries`, `transaction-gone`, `account-gone`, `future-date` |
| 29 | Discount plans: gone, hidden, ended, beside insurance | Insurance setup, Ledger | `discount-plan-gone`, `discount-plan-ended`, `double` |
| 30 | Contact data in forms that nobody checks: phones, states, birth dates, e-mail addresses, languages | Patients | `phone-odd`, `birthdate-odd`, `email-invalid`, `no-birthdate` |
| 31 | Bridge messages that wait or belong to nobody | HL7 | `hl7-pending`, `hl7-patient-gone` |
| 32 | Tables that no other block has a row in, a plain row and odd ones each: products of statements, procedures in several visits, EOB scans, labs, the insurance log, auto notes, automations, appointment views, coverage, vaccines, vital signs, medicines | Ledger, Procedures, Claims, Clinical, Insurance setup, Setup lists, Appointments | `statement-product`, `product-gone`, `statement-gone`, `late-charge-gone`, `statement-zero`, `in-several-visits`, `visits-disagree`, `procedure-gone`, `visits-without-group`, `file-name-empty`, `file-gone`, `claimpayment-gone`, `picture-in-the-database`, `lab`, `patient-gone`, `lab-empty`, `lab-gone`, `patient-zero`, `invalid-code`, `insurance-log`, `benefit-gone`, `plan-gone`, `without-field`, `prompt`, `prompt-without-options`, `note-with-prompts`, `category-gone`, `name-empty`, `double`, `automation`, `form-gone`, `definition-gone`, `appointment-type-gone`, `invalid-value`, `automation-gone`, `view`, `view-without-items`, `operatory-gone`, `provider-gone`, `old-value`, `view-gone`, `view-of-a-user`, `user-gone`, `clinic-gone`, `percent-odd`, `span`, `span-backwards`, `span-empty`, `vaccine`, `measurement`, `measurement-zero`, `invalid-measurement`, `medicine`, `medicine-gone` |
| 33 | One thing gone and all the rest in order: the patient of a procedure, an appointment, a statement and a payment plan; the code of a procedure, and an appointment, a statement and a payment plan with that procedure | Procedures, Appointments, Ledger | `only-patient-gone`, `only-code-gone`, `with-a-gone-code` |
| 34 | Tooth ranges in forms that the program does not write today: `20-18`, `A-C`, `332`, `1718`, `112`, `123`, `A-5`, `1-4,2`, `3, 4`, only commas; each on a completed and on a planned procedure. Two more on claims that wait to be sent, `1-4` and `112` | Procedures, Claims | `tooth-range-backwards`, `tooth-range-backwards-planned`, `tooth-range-letters-only`, `tooth-range-letters-only-planned`, `tooth-range-run-together-332`, `tooth-range-run-together-332-planned`, `tooth-range-run-together-1718`, `tooth-range-run-together-1718-planned`, `tooth-range-run-together-112`, `tooth-range-run-together-112-planned`, `tooth-range-run-together-123`, `tooth-range-run-together-123-planned`, `tooth-range-letter-to-number`, `tooth-range-letter-to-number-planned`, `tooth-range-span-and-tooth`, `tooth-range-span-and-tooth-planned`, `tooth-range-with-a-blank`, `tooth-range-with-a-blank-planned`, `tooth-range-commas-only`, `tooth-range-commas-only-planned`, `tooth-range-readable-on-a-claim`, `tooth-range-unreadable-on-a-claim` |
| 35 | `ClinicNum` -1 in the tables of claims and their payments, payments, payment plans, the history of appointments, cards, schedules, prescriptions and sheets. The other tables with such a row have it in the blocks 03, 15, 22 and 26, by the same name | Claims, Ledger, Appointments, Clinical, Forms | `clinic-negative` |
| 36 | NULL where a new row has a number: the place of an insurance filing code in its list | Insurance setup | `null-number` |

The names are the same in every block: `patient-gone` is a row of any table whose patient is gone.

### By column

`column-rows.sql` has 682 names: `zero-date-<column>` for each column of the type date or datetime, `null-text-<column>` for each text column that may be NULL. 209 of them are rows of `old-rows.sql`, the others rows of
their own, with keys of 7,100,000 and higher, in which that one column is odd and the others are as today. A table whose rows belong to a patient has one of its own for them, called Oldrow and the table; what can be hidden is hidden.

```sql
SELECT KeyNum FROM openpms_trial_row WHERE Kind='zero-date-AdjDate' AND TableName='adjustment';
SELECT KeyNum FROM openpms_trial_row WHERE Kind='null-text-LName' AND TableName='patient';
```

Its first lines name the tables without such rows: those of features that this program does not have, those that a running program keeps of itself, and the wiki. After a change of the schema, or of `old-rows.sql`, run
`.\tools\ApiTrial\New-ColumnRows.ps1`; the test `EveryDateAndText_HasARowThatIsOddInIt` fails until then. The numbers can change with it, the names do not.

**Left out:**

- **Zero in a column of the type timestamp.** The database fills those by itself.
- **Emoji of four bytes.** The tables hold characters of up to three bytes (`utf8mb3`), so none can be stored; block 13 has symbols of three bytes, and question marks where an emoji was.
- **A planned appointment without its `plannedappt` row.** The current schema has no such table; the place is `appointment.ItemOrderPlanned`, and block 10 has the ones without a place.
- **Signatures of payment plans, pictures and orthodontic charts.** Those of procedure notes, treatment plans, the commlog and forms are there.
