# The visit's group note made when the patient arrives, with its procedures' auto notes (AUTONOTE-ARRIVE)

Status (2026-12-21): **built** ([port note AUTONOTE-ARRIVE](../port-notes/AUTONOTE-ARRIVE.md)), from the owner's answers of 2026-12-21
([owner-questions.md](../decisions/owner-questions.md#autonote-arrive-the-visits-group-note-made-on-arrival-2026-12-21); "Yes, build
it"); its gallery G-AUTONOTE-ARRIVE approved by the owner on 2026-12-22.

## Why

Asked whether the program should make a group note listing the completed procedures at every visit, the owner (2026-12-21, quoted
exactly): "can you make the program create a group note for the visit right at the time of the appointment, with the autonotes already
inserted into the group note?" Asked when and which auto notes: "When patient arrives", and "By procedure, but only insert once. If the
procedure is for 3 fillings, only 1 autonote needs to be insterted, not 2 times. Also some procedures like Builld-up and crown are together,
just need one note". Shown a link on each procedure code, the owner: "I think that's too many procedure codes to go through, is there a
faster more efficient way?"; shown the link on each auto note, with code ranges: "Yes, build it".

Today a visit's group note is made by staff (Group Note in the Chart) or by the program when procedures with default notes are set complete
([FB-3g](fb3g-default-notes.md)), and auto notes go in only when staff pick them (**Auto Note...**). The note is written at the end of the
visit, from memory, and staff pick the same auto notes visit after visit.

## 1. Each auto note names its procedure codes

- **Auto Note Edit** (Setup > Chart > Auto Notes, an auto note opened or added) gets one more box under the description: **Procedure codes**, where
  the practice types the codes the auto note goes with, single codes and ranges separated by commas: `D2330-D2394`, or
  `D2710-D2799, D2950`. Empty on every auto note until the practice fills it. One line per auto note, so a practice with hundreds of codes
  sets up only its auto notes, and a code added later inside a range is covered.
- **The list reads as a code group's does** (Setup > Chart > Code Groups, `ProcCodeRanges`), so the program has one way of writing codes and
  ranges: a range is two codes with the same letters and as many digits (`D2330-D2394` takes every D code of four digits from 2330 to
  2394); anything else is one code, compared without case. On Save the list is tidied as Code Group Edit tidies one (spaces removed, empty
  and repeated items dropped); a range that runs backwards, or a list over 4,000 characters, is refused with the reason.
- **Codes that go together share one auto note:** a crown and its build-up are both in "Crown and build-up"'s list.
- **Kept in a fork-only table** `autonoteproccode` (one row per auto note that has codes, unique on `AutoNoteNum`, the list as typed):
  Open Dental's `autonote` and `procedurecode` are not changed. Deleting an auto note deletes its row.

## 2. When the patient arrives

The appointment is marked arrived as Open Dental records it: its confirmation status is set to the one the practice chose as the arrival
trigger (Setup > Appointments, **Time Arrived trigger**), on the Appointments module's right-click menu, in the Confirmation List (since
2026-12-22, [inventory-answers.md](inventory-answers.md), A5), in Edit Appointment or by any path that sets it; or Edit Appointment's **Time Arrived** is filled in. At that moment, when the appointment is a visit (scheduled, or complete when it is marked arrived
and complete in one save; not broken, planned or on the unscheduled list) and at least one auto note's list takes one of its procedures'
codes:

1. **The visit's group note** is the one PickGroupNote takes ([FB-3g](fb3g-default-notes.md), section 3: unsigned, unlocked, of the
   appointment's date and clinic); if there is none, one is made as the Group Note menu item makes one: the appointment's date, clinic and
   provider, the `~GRP~` code's own default note first, written by the user who marked the patient arrived.
2. **The auto notes go in once each.** The appointment's procedures are taken in the order the appointment lists them; every auto note
   whose list takes the procedure's code is added the first time it comes up and never again (two auto notes that take the same code, in
   the order of their descriptions). Three fillings bring the filling auto note once; a crown and a build-up in one auto note's list bring
   it once. Each auto note's text goes in on its own lines, at the end of the note.
3. **The appointment's procedures are attached** to the group note (still planned), so its Completed Procedures prompt
   ([AUTONOTE-PROCS](autonote-completed-procedures.md)) fills itself when they are set complete.
4. **The questions wait for staff.** Nobody is asked anything at the front desk: each auto note's prompts stay in the note as they are, and
   the note shows **Edit Auto Note**, which asks them when the provider or assistant writes the note, as for any note with prompts left.

**Once per visit.** When the appointment's procedures are already attached to a group note (the patient was marked arrived before, or
staff made the note), arrival changes nothing. A procedure added to the appointment after arrival brings no auto note; staff add it with
**Auto Note...**. A signed or locked group note is never changed (FB-3g's rule).

**At completion** nothing new: FB-3g puts the codes' default notes into the same group note (it is attached to the procedures, so
PickGroupNote takes it first) and the Completed Procedures prompt fills.

**A practice that records no arrival** (no Time Arrived trigger and nobody fills the box) gets no note on arrival; nothing else changes.

## 3. Where it lives

| Part | Where |
|---|---|
| An auto note's codes | new `AutoNoteProcCodes` (OpenPmsDentalBusiness) over the fork-only table; Auto Note Edit's box; `AutoNotes.Delete` deletes the row |
| The list tidied and matched, which auto notes in which order, once each (no database) | `AutoNoteProcCodes.Tidy` and Code Groups' `ProcCodeRanges`; new `ArrivalGroupNotes.GetAutoNoteNums` |
| The note made or added to | `ArrivalGroupNotes.MakeForArrived(appointment,userNum)`, using `GroupNoteDefaultNotes.PickGroupNote` and the Group Note menu item's way of making one |
| Called from | every path that sets the arrival time: `Appointments.SetConfirmed`, Edit Appointment's save, the appointment upsert that sets the confirmation |
| Schema | SQL step `db/migrations/2026122101_auto_note_proc_codes.sql` (level 2026122101; 2026122102 to 2026122109 kept for this feature), `AutoNoteProcCodeTables` (a `ForkTableSet`), `new-database.sql` regenerated |

The procedure codes, auto notes and notes stay on the database path, as their areas do (an addition follows its area). No setting: a
practice that gives no auto note any codes sees no change.

**Not in this package:** an arrival the OpenPMS API records (a patient services check-in) makes no note until the API's operation calls the
same rule; that part is written for the API's specification when the owner wants it.

## 4. Tests

- Without a database: the list tidied (spaces, repeats, case; a backwards range and a long list refused); the auto notes of an appointment's
  procedures in order, once each (three fillings; a crown and a build-up sharing one; a code in no list; two auto notes taking one code).
- With a database (`FB2Tests`): an appointment marked arrived by its confirmation status makes the visit's group note with the auto notes
  once each and the procedures attached; arrival again changes nothing; an existing unsigned group note of the day is added to; a signed
  one is left and a new one made; no code with an auto note, no note; set complete afterwards, the Completed Procedures prompt in an auto
  note fills; deleting an auto note deletes its row.
- The schema: the step's table matches the declaration (the fork tables' test); `SchemaVerifier` still matches Open Dental's reference.

## 5. Gallery

G-AUTONOTE-ARRIVE, at 100% and 150% on the screenshots' fictional practice: Auto Note Edit before and after (the new box, filled), and
Progress Notes after a patient with three fillings and a crown with its build-up is marked arrived (one group note, each auto
note once, its prompts waiting).
