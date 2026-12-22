# Port note: AUTONOTE-ARRIVE, the visit's group note made when the patient arrives

Design: [autonote-on-arrival.md](../specs/autonote-on-arrival.md). The owner's answers, 2026-12-21:
[owner-questions.md](../decisions/owner-questions.md#autonote-arrive-the-visits-group-note-made-on-arrival-2026-12-21) ("When patient
arrives"; by procedure, each auto note once; the codes listed on each auto note, "Yes, build it").

## What changed

- **Schema:** the SQL step `db/migrations/2026122101_auto_note_proc_codes.sql` creates the fork-only table `autonoteproccode` (one row per
  auto note with codes, unique on `AutoNoteNum`), declared in `AutoNoteProcCodeTables` (a `ForkTableSet`); `db/init/new-database.sql`
  regenerated; the adoption rule (`allowed-differences.adoption.json`, `TableAdded`, empty), the migrations README and the adoption
  runbook name it. Open Dental's tables are not changed.
- `OpenPmsDentalBusiness/Data Interface/AutoNoteProcCodes.cs` (new): `Tidy` (the list tidied by Code Groups' `ProcCodeRanges.Normalize`,
  a backwards range or a list over 4,000 characters refused), `GetAll`, `GetForAutoNote`, `Save` (an empty list deletes the row),
  `DeleteForAutoNote`, called by `AutoNotes.Delete`. The list is matched by Code Groups' `ProcCodeRanges`, so the program reads codes and
  ranges one way.
- `OpenPmsDentalBusiness/Data Interface/ArrivalGroupNotes.cs` (new): the rules without a database (`IsArrival`: an arrival time where there
  was none; `IsVisit`: scheduled or complete; `GetAutoNoteNums`: in the appointment's order, each auto note once, two taking one code by
  name; `GetText`), then `MakeIfArrived` and `MakeForArrived`: the visit's unsigned group note of the date and clinic
  (`GroupNoteDefaultNotes.PickGroupNote`) or a new one (`GroupNoteDefaultNotes.NewGroupNote`, taken out of FB-3g's `AddForVisit`, which
  calls it unchanged; the appointment's provider), the auto notes' texts at its end, the appointment's procedures attached; nothing when
  they are already attached to a group note.
- Called from `Appointments.SetConfirmed` (the arrival status: the Appointments module's menu and every path that sets it),
  `Appointments.ApptSaveHelper` (Edit Appointment's save: the status or Time Arrived) and `Appointments.UpsertApptFromWeb`.
- Auto Note Edit (`FormAutoNoteEdit`): **Procedure codes** under Name, with "added on arrival" beside it and a tooltip on how to type it;
  Text moved down one row. Save refuses a list `Tidy` refuses, with the reason. Read-only for a user without Auto Note edit.
- [ui-organization.md](../specs/ui-organization.md) row 80.

No setting: a practice that gives no auto note codes sees no change. The areas stay on the database path. An arrival the OpenPMS API
records makes no note yet (design, section 3).

## Tests

- `tests/FB2Tests/ArrivalGroupNotesTests.cs`: the rules (6); on the scratch database (9): marked arrived by the status (one group note,
  each auto note once, the procedures attached and still planned, the appointment's provider, the user who marked it), arrived again (no
  change), Time Arrived filled in and a corrected time, the day's unsigned note added to, a signed one left and a new one made, no auto note
  for the codes, a broken appointment, the Completed Procedures prompt in the auto note filled at completion, an auto note deleted with its
  codes.
- `tests/ForkMigrationTests/AutoNoteProcCodeStepTests.cs`: the step is the SQL file at its level, its statement the declaration character
  for character, the table a fork table the schema verifier allows, the README, design, adoption rule and `new-database.sql` name it; on a
  scratch database it is created as declared, one list per auto note, a second run changes nothing.

## Gallery

G-AUTONOTE-ARRIVE (`AutoNoteArrivalGallery`, `OPMS_AUTONOTE_ARRIVE_GALLERY`), 100% and 150%: Auto Note Edit before and after (the
Procedure codes box), and the Chart after a fictional patient with three fillings, a crown and its build-up is marked arrived (before: no
note; after: one group note, each auto note once). The same file draws both: it saves the codes through reflection only when the program has
`AutoNoteProcCodes`. Approved by the owner on 2026-12-22 ("approve"); its four after pictures are in approved.tsv (`arrive-*`, at
110400834).
