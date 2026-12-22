# Port note: AUTONOTE-PROCS, the Completed Procedures auto note prompt

Design: [autonote-completed-procedures.md](../specs/autonote-completed-procedures.md). The owner's request and answers, 2026-12-21:
[owner-questions.md](../decisions/owner-questions.md#autonote-procs-the-completed-procedures-prompt-2026-12-21) ("Built in", "When
complete").

## What changed

- `OpenPmsDentalBusiness/Data Interface/AutoNoteProcedures.cs` (new): the prompt's name (`PROMPT_NAME`, "Completed Procedures") and text;
  the rules without a database (`GetLines`: completed procedures only, by `ProcNum`, each once; `Fill`: the prompt replaced in place, one
  line each, left while none is complete, removed for a note that is not a procedure's, left alone when the practice has its own prompt of
  the name); `IsBuiltIn`, `GetLine`, `FillForProcedures`, `GetProceduresForNote` (a group note's `procgroupitem` procedures, else the
  procedure); `FillForCompleted` (the group notes the completed procedures are attached to, when they hold the prompt and
  `GroupNoteDefaultNotes.CanTakeText`: a new `procnote` row by the user who set them complete).
- `Appointments.GetProcDescriptOne`: one procedure's text taken out of `SetProcDescript`, which calls it unchanged.
- `GroupNoteDefaultNotes.AddForCompleted`: the default notes (now `AddDefaultNotes`), then `AutoNoteProcedures.FillForCompleted`, so every
  completion path fills a waiting prompt, one a default note just brought included.
- `FrmAutoNoteCompose.ListProceduresNote`: the note's procedures; `PromptForAutoNotes` fills the prompt before the others are asked. A
  waiting prompt is not an `autonotecontrol` row, so the prompt loop passes it by and it stays in the text.
- The callers pass the procedures: the Chart's note in Progress Notes (`NoteRow_InsertAutoNote`, `NoteRow_EditAutoNote`,
  `NoteRow_PromptForAutoNotes`), the Group Note window (Auto Note, Edit Auto Note, and its note box's own menu), Append
  (`FormProcNoteAppend`), Procedure Info (`FormProcEdit`, its procedure; its note box is read-only since FB-3). `ODtextBox` gains
  `FuncGetAutoNoteProcedures` for its Insert and Edit Auto Note; null elsewhere (tasks, sheets, the ortho chart, broken appointments): the
  prompt is removed there.
- Saving: the Group Note window's Save and Lock (`FillCompletedProceduresPrompt`) and the Chart's note save (`NoteRow_Save`) fill a prompt
  still in an unsigned note.
- Auto Note Edit (`FormAutoNoteEdit`): **Completed Procedures** first in Available Prompts (the rows now carry their prompt in `Tag`; the
  built-in row none), unless the practice has a prompt of that name; a double-click on it says what it does. Auto Note Prompt Edit
  (`FormAutoNoteControlEdit`) refuses the name for a new prompt or a rename.

No schema change; no fork step; the area stays on the database path.

## Not as designed

- A code's default note carrying the prompt lists the procedures FB-3g attaches to the visit's group note: those whose codes brought a
  default note. A completed procedure with no default note is not attached by FB-3g, so it is not listed. The design says so (section 3).

## Tests

`tests/FB2Tests/AutoNoteProceduresTests.cs`: the rules (6); on the scratch database, each treatment area's line, a group note on planned
procedures filled when they are set complete (by that user), a signed one left with its prompt, a default note carrying the prompt, and
`GetProceduresForNote` (5). Targeted runs: FB2Tests 189 passed (2 skipped), M2NOTESTests 51, NoHqTests 147, UiRefreshTests 458 (106
opt-in skipped).

## Gallery

G-AUTONOTE-PROCS (`tests/UiRefreshTests/AutoNoteProceduresGallery.cs`, `OPMS_AUTONOTE_PROCS_GALLERY`), at 100% and 150% on the screenshots'
fictional practice: Auto Note Edit on a fictional "Fillings" auto note holding the prompt; the Chart with a visit's group note written
while its two fillings were planned, after they are set complete. The file uses no API of this package: before, drawn on the program at
95e4177ce, the prompt stays as typed and is not listed.
