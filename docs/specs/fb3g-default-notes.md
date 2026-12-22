# FB-3g: a code's default notes go into the visit's group note

Status: **approved and built** (owner, 2026-12-11: "ok, build it"; [port note FB-3g](../port-notes/FB-3g.md)). Follows
[FB-3a](fb3-revisions.md) (notes are typed only in group notes).
The owner's choice and words are in [owner-questions.md](../decisions/owner-questions.md), "FB-3: the staff's second round".

## 1. Why

FB-3a stopped staff from typing into a procedure's own note: notes are typed only in group notes, and Procedure Info shows a procedure's
note read-only. The program itself still writes into it: a procedure code can have a **default note** (Setup, Procedure Codes, Edit
Procedure Code: "Completed Note" and "TP'd Note", and per provider in "Notes and Times for Specific Providers"), and the program appends
that text to the procedure's note when the procedure is set complete, or treatment-planned. A default note usually has blanks to fill
(`""`, as Open Dental marks them). After FB-3a those blanks can no longer be filled, and Procedure Info keeps calling the note
Incomplete.

The owner asked whether the read-only box could go, and chose this option on 2026-12-11: the default notes go where staff type, the visit's
group note, so that procedures get no new notes.

## 2. Where default notes are written today

| Path | Code | Note written |
|---|---|---|
| Appointment set complete | `Procedures.SetCompleteInApptInList` | completed note |
| Chart, treatment entry with Complete (or TreatPlan), procedure buttons, Quick Procs | `ChartModules.AddProcHelper` | completed or TP note |
| Chart, right-click, set the status of the selected procedures | `ControlChart.MenuItemSetSelectedProcsStatus` | completed note |
| Procedure Info, Set Complete or Save as complete; a Quick Proc | `ProcNotes.SetProcCompleteNoteHelper` (from `FormProcEdit`) | completed note (Quick Procs: TP and completed) |
| A procedure added to an appointment, recall appointments | `Procedures.ConstructProcedureForAppt`, `Appointments.ConstructPerVisitProcForAppt`, `Appointments.FillAppointmentForRecall` | TP note |
| Group Note on the right-click menu | `ControlChart.menuItemGroupSelected_Click` | the `~GRP~` code's own default note (unless the procedures' notes are aggregated) |

Each path looks the text up with `ProcCodeNotes.GetNote` (the provider's own note for the code first, then the code's), and removes
Auto Note prompts (`[[...]]`) when the preference "Prompt for Auto Notes" is off.

## 3. The change

1. **No path writes a default note into a procedure any more.** Every path in section 2 except the last calls one business method instead,
   `GroupNoteDefaultNotes.AddForCompleted`, in OpenPmsDentalBusiness (its rules testable without a database).
2. **The texts go into the visit's group note.** The visit is the patient's procedures of one date (and one clinic, with clinics on). The
   method takes the visit's newest group note that is unsigned, not locked and not deleted; if there is none, it makes one, as the Group
   Note menu item does (its date, provider and clinic from `GroupNotes.GetDefault*`). The procedure is attached to that group note, and
   the text is added at its end on a new line, in the order the procedures were set complete. The visit's other completed procedures that
   are in no group note are attached to it too, so a Completed Procedures prompt in it lists the whole visit (AUTONOTE-PROCS, owner
   2026-12-21; [autonote-completed-procedures.md](autonote-completed-procedures.md)).
3. **A signed group note is never changed by the program:** if the visit's group notes are all signed, a new unsigned one is made for the
   texts, so no signature is cleared.
4. **No text, no group note:** a code with no default note makes no group note and changes none; staff make the group note from the menu,
   as now.
5. **Treatment-planned default notes** are no longer written when a procedure is planned; when the procedure is completed, its TP text
   goes into the group note before its completed text (as Quick Procs already put both). A plan has no visit yet, so this keeps
   "procedures get no new notes" true.
6. **Auto Note prompts** follow the preference as today: removed when it is off; kept when it is on, and filled from the group note's
   Auto Note... (FB-3a put it on the right-click menu).
7. **The Group Note menu item** is unchanged: its own default note, or the procedures' aggregated notes (the preference "When creating a
   Group Note, aggregate procedure notes"), which now only finds notes written before FB-3g.
8. **Procedure Info** keeps the read-only box for notes written before (and Open Dental's). For a procedure with no note of its own, the
   box says: "No note of its own. This visit's note is its group note, in the Chart's Progress Notes." Set Complete's caption, "changes
   date and adds note.", becomes "changes the date.".
9. **Edit Procedure Code** keeps both default notes; their captions say where they go: "Default Note: goes into the visit's group note
   when the procedure is completed" and "Default TP Note: goes into the visit's group note, before the completed note".

Not changed: notes already on procedures; group note signing; the per-provider default notes; the database (no schema change). Chart's
procedures stay on the database path, as their area does.

## 4. Tests

In FB2Tests (database): each path of section 2 completes procedures with default notes and finds no new procedure note and one group note
of the visit holding the texts in order; a second completion the same day adds to it; a signed group note is left as it is and a new one
made; a code with no default note makes no group note; TP text before completed text; the Auto Note preference off removes the prompts.
The window checks for the two changed captions.

## 5. Gallery

The mocks (commit 9cf1ca427, `FB3gMocks`) drew, at 100% and 150%, the program before FB-3g and the data FB-3g would write; since the
build, `FB3gGallery` (UiRefreshTests, opt-in `OPMS_FB3G_GALLERY`) draws the built program:

- the Chart after a visit's two procedures are set complete: today each has its default note under it; with FB-3g they have none, and
  the visit's group note holds both texts;
- the group note opened by a click, a blank filled in;
- Procedure Info of the completed filling: today its default note read-only and Incomplete; with FB-3g the pointer to the group note;
- Edit Procedure Code, Completed Note and TP'd Note, with the captions of 3.9.

The owner's four decisions on the mocks were taken as proposed: the program makes the visit's group note; a visit is one date and clinic;
treatment-planned default notes go in at completion, before the completed note; a code with no default note makes no group note.
