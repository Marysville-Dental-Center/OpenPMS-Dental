# The Completed Procedures prompt: a note's completed procedures filled into its auto note (AUTONOTE-PROCS)

Status (2026-12-21): **built** ([port note AUTONOTE-PROCS](../port-notes/AUTONOTE-PROCS.md)), from the owner's request and answers of
2026-12-21 ([owner-questions.md](../decisions/owner-questions.md#autonote-procs-the-completed-procedures-prompt-2026-12-21)); its
gallery G-AUTONOTE-PROCS approved by the owner on 2026-12-22.

## Why

The request (owner, 2026-12-21, quoted exactly): "I want you to add another feature into "Available Prompts" in the Auto Note setup. I want
one Prompt that is linked to the completed procedures attached to the notes. When I insert that prompt into the Autonote, that prompt will
automaticcaly fill in Completed procedures into the autonote. for example, on the appoitnment it shows tooth number, surface and code
abbreviation. Once completed, those will be put into the note. Each on it's own line." With it, Auto Note Edit's Available Prompts and two
appointments' procedure text as the Appointments module shows it (`#4-MO-CompP2, #5-OD-CompP2, ...`; `CompExam, PA, PA+, 4BW, ...`).

Today an auto note's prompts (Setup > Chart > Auto Notes, Auto Note Edit, **Available Prompts**, **Insert**) are of three types: Text, One
Response and Multi Response. Each asks staff something when the auto note is composed. None knows the note's procedures, so staff type
the teeth, surfaces and codes a second time.

## 1. The prompt

- **Built in.** Auto Note Edit's **Available Prompts** lists **Completed Procedures** first, on every computer, with no setup. **Insert**
  puts `[Prompt:"Completed Procedures"]` into the auto note's text, as for any prompt. A double-click on it says what it does (below)
  instead of opening Auto Note Prompt Edit: it has nothing to edit.
- **No database row.** It is not an `autonotecontrol` row (the fork adds no rows to Open Dental's tables); the program knows it by its
  name. A prompt the practice already has with that name keeps its own type and behaviour, and the built-in one is then not listed beside
  it. **Add** refuses the name for a new prompt: "Completed Procedures is a built-in prompt."
- **It asks nothing.** When the auto note is composed, the prompt is filled in, not asked.

## 2. What it writes

One line for each **completed** procedure (status C) **attached to the note**, in the order they were entered, as the Appointments module
writes each procedure in an appointment's procedure text (`Appointments.SetProcDescript`):

| The code's treatment area | The line |
|---|---|
| Surface | `#4-MO-CompP2`: tooth, surfaces, the code's abbreviation |
| Tooth | `#30-PFM`: tooth and abbreviation |
| Quadrant, arch | `UL-SRP`: the area and abbreviation |
| Sextant | `S2-...`: the sextant and abbreviation |
| Mouth, tooth range | `CompExam`: the abbreviation alone |

The teeth follow the practice's tooth numbering, as the appointment's text does. The lines take the prompt's place; the text around it is
kept.

**Attached to the note:** for a group note, the procedures attached to it (the Group Note window's list; the procedures listed above it in
Progress Notes). For a procedure's own note (a note appended to a locked procedure), the procedure itself.

## 3. When it is filled

The owner's choice (2026-12-21): "When complete".

1. **When the auto note is composed** (Auto Note... and Edit Auto Note in Progress Notes and in the Group Note window; Insert Auto Note...
   in the note's right-click menu; a `[[auto note]]` from a default note prompted for): when at least one attached procedure is complete,
   the prompt is replaced by the lines of the attached procedures complete at that moment, before the other prompts are asked.
2. **When none is complete yet** (a group note written on an appointment's planned procedures), the prompt stays in the note. It is filled
   by itself as soon as procedures attached to the note are set complete, by every path that sets procedures complete (the paths FB-3g's
   default notes take: Procedure Info, the Chart's Set Complete, an appointment set complete, the Chart's procedure buttons). A code's
   default note can carry the prompt too: the visit's group note then lists its procedures with no clicks. It lists the procedures the
   group note has attached. The owner's choice (2026-12-21): "All of the visit". The group note FB-3g takes or makes for the default notes
   is given every procedure completed at the visit (the patient's, of its date and clinic) that is in no group note yet, so a procedure
   whose code has no default note is listed too (`GroupNoteDefaultNotes.GetProcNumsToAttach`).
3. **When the note is saved** (the Group Note window's OK, the note in Progress Notes saved), a prompt still in it is filled when an
   attached procedure is complete by then (a completed procedure attached after the auto note was composed).

Once filled, the lines are ordinary text: a procedure completed or attached later is not added, and staff may edit the lines.

The program never changes a signed or locked note (FB-3g's rule): a prompt left in one stays. While the prompt waits, the note counts as
having auto note prompts left, as today: **Edit Auto Note** is offered, and **Sign Note** does not sign it when the practice blocks
signatures on notes with prompts left. Filling a note on completion is written as a new note revision by the user who set the procedures
complete, as FB-3g writes default notes.

**A note that is not a procedure's** (a task, a commlog, a sheet, a patient field, the ortho chart) has no procedures: the prompt is
removed when that note's auto note is composed.

## 4. Where it lives

| Part | Where |
|---|---|
| The prompt's name, its lines, the fill rule (no database) | `OpenPmsDentalBusiness`, `AutoNoteProcedures` (new) |
| The appointment's line for one procedure | `Appointments.GetProcDescriptOne`, taken out of `SetProcDescript` (which calls it, unchanged) |
| Filled on completion | `GroupNoteDefaultNotes.AddForCompleted` (every path that sets procedures complete already calls it), after the default notes |
| The whole visit attached | `GroupNoteDefaultNotes.GetProcNumsToAttach`: the default notes' group note takes the visit's other completed procedures in no group note |
| Filled when composed | `FrmAutoNoteCompose`: the note's procedures given by the window that opens it (`ListProceduresNote`; none for a note that is not a procedure's) |
| The callers | the Chart's note in Progress Notes (`ControlChart.NoteInRow`), the Group Note window (`FormProcGroup`), the note box's own menu (`ODtextBox`), Append (`FormProcNoteAppend`), Procedure Info (`FormProcEdit`, its own procedure) |
| Filled when saved | `FormProcGroup` and the Chart's note commit |
| Listed | Auto Note Edit's Available Prompts (`FormAutoNoteEdit`); Auto Note Prompt Edit refuses the name |

The auto notes and procedures stay on the database path, as their area does. No schema change.

## 5. Tests

- `AutoNoteProcedures` without a database: each treatment area's line; completed procedures only, in the order entered; the prompt
  replaced in place with the text around it kept; left when none is complete; removed for a note with no procedures; a practice prompt of
  the same name left alone.
- With a database (`FB2Tests`, as FB-3g's): a group note on two planned procedures with the prompt; both set complete: the note lists them,
  one per line, by the user who set them complete; a signed group note is left as it is; a default note carrying the prompt fills the
  visit's group note, with a procedure whose code has no default note listed too. In `GroupNoteDefaultNotesTests`: which procedures the
  group note takes (the rule), and a visit's procedure with no default note attached.

## 6. Gallery

G-AUTONOTE-PROCS, at 100% and 150% on the screenshots' fictional practice: Auto Note Edit with **Completed Procedures** at the top of
Available Prompts; a visit's group note written from an auto note holding the prompt while its fillings were planned, after they are set
complete, its procedures listed; before (the same pictures on the program before this package: the prompt not listed, left as typed).
