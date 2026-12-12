# Declined treatment plan options (TP-DECLINE)

Status: designed 2026-12-10; built ([port note TP-DECLINE](../port-notes/TP-DECLINE.md)), gallery G-TP-DECLINE approved by the owner
on 2026-12-11. The owner's decision (in the clearinghouse session, 2026-12-10): for one diagnosis the provider saves several
treatment plans as options; the patient signs the one they want in the patient portal or on the chairside tablet; the plan it was saved from
becomes the Active plan; "I still want a record of rejected options. OpenPMS doesn't have concept for rejected options": the options not
picked are "Shown as declined", nothing deleted, and Open PMS's Treatment Plan module labels a declined plan (shown in its own columns). On a patient changing their mind
(owner: "allow patient changing minds"): the provider saves the wanted option again, the patient signs the new saved plan, and the earlier
signed choice is then declined too (it keeps its signature).

## Who writes what

- **The OpenPMS API** signs the plan the patient chose, makes its source plan Active, and records each declined option. It is the only writer
  of the decline record (one writer per table).
- **The program** reads the record, shows declined plans in their own columns in the Treatment Plan module, and refuses to sign one. Treatment plans stay on the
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

- **The plan list** (`gridPlans`; owner, 2026-12-11: "Have it as its own column. Same for other data too instead of jamming everything to the
  heading"): each kind of data in its own column, the Heading cell holding the heading alone. After Open Dental's Date, Status, Heading and
  Signed: **Declined** (the decline's date) and **Chose** (the chosen plan's heading; empty when that plan is gone) when one of the patient's
  plans is declined, and **Resp Party** (the responsible party's name, which Open Dental added under the heading) when one names a responsible
  party. A plan signed and later declined has both Signed and Declined filled. A column shows only when the patient's plans have its data, so
  a patient with neither sees Open Dental's list unchanged; with more than Open Dental's four columns the list scrolls sideways (Open
  Dental's columns keep their widths). The columns and cells are made in `TreatPlanListGrid` (business layer), testable without a window.
- **The plan list is wider** (owner, 2026-12-11: "You can make the section wider too"): 626 px at 100% instead of 426, so the Declined and
  Chose columns fit beside Open Dental's without scrolling; the buttons (New TP, Save TP, Refresh, Plan Appt), the Show/Sort/Printing tabs
  and Pre Authorizations move 200 px right, into the empty space at the right of the module's top band (its content ended at 992 of 1195 px).
  A patient whose plans also name a responsible party still scrolls to see Resp Party.
- **Sign** refuses a declined plan: "The patient declined this plan on <date> and chose <heading>. To offer it again, save the option again."
- A declined plan opens, prints and e-mails as before.

## Predeterminations

A procedure that only declined options hold (on at least one declined saved plan and on no saved plan without a decline, and still TP or
TPi) gets no predetermination: the OpenPMS API's state `DeclinedOption` (specification `0c97d67`) and the program's own rule
(`TreatPlanDeclines.GetDeclinedOnly`) agree. The Predet column shows it read-only as `Declined <date>`, and the program never puts it
in a preauthorization it makes or reports it not sent ([predetermination-decision.md](predetermination-decision.md), section 8,
consistency audit F7).

## Not in this package

- Reopening a declined plan in the program (it would make the program a second writer of the API's record; the re-save route meets "allow
  patient changing minds").
- The portal's and the tablet's screens (the API's clients).

## Tests and gallery

- **Tests:** the step (the statement held to the declaration, the table on a scratch database, a second run changing nothing, the unique key),
  the plan list's columns (Open Dental's unless the plans need more) and cells (an unsigned and a signed declined plan, a
  chosen plan that is gone, the responsible party in its column), Sign's refusal, and the decline lookup on a scratch database.
- **Gallery** G-TP-DECLINE: the Treatment Plan module's plan list with an Active plan, a chosen signed plan, a declined option and a signed
  then declined plan, before and after, at 100% and 150%; and Sign's refusal.
- **Docs:** port note TP-DECLINE; a how-to section; the release notes.
