# FB-3g: a code's default notes go into the visit's group note (built)

Design: [fb3g-default-notes.md](../specs/fb3g-default-notes.md), after [FB-3a](FB-3.md) (notes typed only in group notes). The owner chose
it on 2026-12-11 and approved the mocks the same day ("ok, build it").

## Done

- **One rule** (new `GroupNoteDefaultNotes`, OpenPmsDentalBusiness): when procedures are set complete, each one's code's default notes
  (the treatment-planned one, then the completed one; the provider's own first) go into the visit's group note: the newest unsigned,
  unlocked group note of the patient's date and clinic, one the procedure is already attached to first; if there is none, one is made as
  the Group Note menu item makes one (the `~GRP~` code's own default note first). The procedure is attached to it, with the visit's other
  completed procedures that are in no group note ([AUTONOTE-PROCS](AUTONOTE-PROCS.md), owner 2026-12-21). A code with no default
  note changes nothing; a signed group note is never changed (a new one is made). Auto Note prompts are removed when the practice is not
  prompted for them.
- **Every completion path calls it, and none writes a default note into the procedure:** an appointment set complete
  (`Procedures.SetCompleteInApptInList`), treatment entry and procedure buttons (`ChartModules.AddProcHelper`), the Chart's right-click
  status change (`ControlChart.MenuItemSetSelectedProcsStatus`) and Procedure Info's Set Complete, Save and Quick Procs (`FormProcEdit`).
  Planned procedures no longer get the treatment-planned default note (`Procedures.ConstructProcedureForAppt`,
  `Appointments.FillAppointmentForRecall`, `Appointments.ConstructPerVisitProcForAppt`). `ProcNotes.SetProcCompleteNoteHelper` is removed
  (no caller left).
- **Procedure Info:** a procedure with no note of its own says in its note box: "No note of its own. This visit's note is its group note,
  in the Chart's Progress Notes." (a label in the box, so the window never saves it as the note). Set Complete's caption says "changes the
  date.".
- **Edit Procedure Code:** the captions "Default Note: goes into the visit's group note when the procedure is completed" and "Default TP
  Note: goes into the visit's group note, before the completed note".

## Found while building

- **Notes saved in the same second:** the program adds to a group note several times a second (a procedure button with several codes).
  Three readers took "the newest note" by its time alone, so with two notes in one second they could return the older one, or the
  procedure twice: `Procedures.GetOneProc` and `Procedures.GetManyProc` (with notes) and the Chart's Progress Notes
  (`ChartModules`). Each now breaks the tie by `ProcNoteNum`, as `ProcNotes.GetNewestForProc` already did. A test caught it.
- **FB-3a at 150%:** a group note open for typing could be a line taller than its text: the list kept the row at least as tall as the
  saved note, which it wraps a little narrower than the box. The open row is now exactly the box's height (`GridOld.ComputeRows`).

## Tests

`tests/FB2Tests/GroupNoteDefaultNotesTests.cs`: the rules (the text, appending, which group note takes it); on the scratch database, an
appointment set complete (one group note, the texts in order, the TP text first, the procedures attached and without notes), a second
completion the same day (the same group note), a signed group note (left alone, a new one made), a code with no default note (no group
note), the Auto Note preference off; and a source check that only `GroupNoteDefaultNotes` and the Group Note menu item read default notes.

## Gallery

G-FB3g, approved by the owner (2026-12-12, "All approved"; the after pictures are rows of
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv)). `FB3gGallery` (UiRefreshTests, `OPMS_FB3G_GALLERY`) draws the built windows at 100% and 150%: the Chart after the visit is completed, the
group note open with a blank filled in, Procedure Info of the completed filling, Edit Procedure Code's two default note tabs. The before
pictures are the mock version's (commit 9cf1ca427), drawn on the program before FB-3g. It copies the Chart picture as the how-to's
`howto-default-notes-in-group-note.png`.
