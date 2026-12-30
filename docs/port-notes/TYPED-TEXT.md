# Port note: TYPED-TEXT, what is typed in a module stays until it is saved

The boxes of a module have no Save button: they are saved when they are left. Between the typing and the save the module can be drawn again, somebody else can save the same text, the save can be refused, and the user can log off. In each of
these a typed text could be lost, or a colleague's text written over without a word. What the windows with a Save button do is in [LOST-CHANGES](LOST-CHANGES.md).

| Box | Before | Now |
|---|---|---|
| Chart, a group note typed in its row | Drawn again while it was typed (a procedure from the tooth chart is enough), the draft went on from the newest note. A colleague's note was written over, and Procedure Note Merge did not come | The draft keeps the note it was begun from (`_dictNoteDraftsBegun`), with its signatures. The save asks as it does in the Group Note window |
| The same, when somebody else has deleted, signed or locked the note | The draft was dropped with the message, or stayed in the list and could not be opened | It is shown to be copied, with the reason |
| The same, at the log-off | A draft whose save was refused stayed in the module. The next user could save it under their own name | It is shown to be copied and dropped. When the program logs off by itself, it asks nothing, and the text waits for the same user (`PatientNoteL.Tell`) |
| The same, when the program is closed | The note open in its row was not saved, and nobody was told | It is saved, or shown to be copied (`ControlChart.ProgramCloses`) |
| Chart, the treatment note | After a refused save the next drawing of the same patient put the stored text back into the box | A typed text stays in every drawing of the same patient (`ControlChart.TreatmentNote.cs`) |
| The same, saved by a colleague meanwhile | Drawn meanwhile, the save took the colleague's text for the one it began from, and wrote over it | The question of `ChangedElsewhereL`, with both texts. No: the colleague's text takes the place of the typed one |

Tests: `ChartTypedTextTests` (a part of `ChartModuleTests`), in `tests/OpenPmsApiTests`.
