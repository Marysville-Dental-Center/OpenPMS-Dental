# Declined treatment plan options (TP-DECLINE)

Status: design, 2026-12-10. The owner's decision (in the clearinghouse session, 2026-12-10): for one diagnosis the provider saves several
treatment plans as options; the patient signs the one they want in the patient portal or on the chairside tablet; the plan it was saved from
becomes the Active plan; "I still want a record of rejected options. OpenPMS doesn't have concept for rejected options": the options not
picked are "Shown as declined", nothing deleted, and Open PMS's Treatment Plan module labels a declined plan. On a patient changing their mind
(owner: "allow patient changing minds"): the provider saves the wanted option again, the patient signs the new saved plan, and the earlier
signed choice is then declined too (it keeps its signature).

## Who writes what

- **The OpenPMS API** signs the plan the patient chose, makes its source plan Active, and records each declined option. It is the only writer
  of the decline record (one writer per table).
- **The program** reads the record, labels declined plans in the Treatment Plan module, and refuses to sign one. Treatment plans stay on the
  database path in the program (an addition follows its area), so the module reads the table directly. The program never writes it.

## The record: the fork table `treatplandecline`

Open Dental's `treatplan` gains nothing (fork schema rule: new data in fork-only tables). One row per declined saved plan:

| Column | |
|---|---|
| `TreatPlanDeclineNum` | the key |
| `TreatPlanNum` | the saved plan declined; unique: a plan is declined at most once (an option offered again is a new saved plan) |
| `TreatPlanNumChosen` | the saved plan the patient signed instead |
| `DateTDeclined` | when (the API's time of the signature) |

Fork migration step `2026121001`, the SQL file `db/migrations/2026121001_treatplan_declined.sql` (`CREATE TABLE IF NOT EXISTS`, safe to run
again), declared in `TreatPlanDeclineTables` (a `ForkTableSet`), in `db/init/new-database.sql`; the adoption tools hold it to empty. The API
applies the step at deploy like the others.

Which plans the API declines when the patient signs plan C (the API's rule, recorded here for the reader): every open option (a saved plan,
unsigned, with no decline row), and an earlier signed choice only when it belongs to the same decision (the chosen plan of a declined plan whose
procedures overlap C's), if it has no row yet.

## The Treatment Plan module

- **The plan list** (`gridPlans`): a declined plan's Heading cell gains a second line, as a responsible party does today:
  "Declined <date>, chose <the chosen plan's heading>" for an unsigned plan, "Signed <date>, later declined <date>, chose <heading>" for a
  signed one (the signature's date is the plan's `DateTSigned`). Columns and their widths are unchanged.
- **Sign** refuses a declined plan: "The patient declined this plan on <date> and chose <heading>. To offer it again, save the option again."
- A declined plan opens, prints and e-mails as before.

## Not in this package

- Reopening a declined plan in the program (it would make the program a second writer of the API's record; the re-save route meets "allow
  patient changing minds").
- The portal's and the tablet's screens (the API's clients).

## Tests and gallery

- **Tests:** the step (the statement held to the declaration, the table on a scratch database, a second run changing nothing, the unique key),
  the labels for an unsigned and a signed declined plan and for a plan whose chosen plan is gone, and the decline lookup on a scratch database.
- **Gallery** G-TP-DECLINE: the Treatment Plan module's plan list with an Active plan, a chosen signed plan, a declined option and a signed
  then declined plan, before and after, at 100% and 150%; and Sign's refusal.
- **Docs:** port note TP-DECLINE; a how-to section; the release notes.
