# Port note: TYPED-TEXT, what is typed in a module stays until it is saved

The boxes of a module have no Save button: they are saved when they are left. Between the typing and the save the module can be drawn again, somebody else can save the same text, the save can be refused, and the user can log off. In each of
these a typed text could be lost, or a colleague's text written over without a word. What the windows with a Save button do is in [LOST-CHANGES](LOST-CHANGES.md).

| Box | Before | Now |
|---|---|---|
| Chart, a group note typed in its row | Drawn again while it was typed (a procedure from the tooth chart is enough), the draft went on from the newest note. A colleague's note was written over, and Procedure Note Merge did not come | The draft keeps the note it was begun from (`_dictNoteDraftsBegun`), with its signatures. The save asks as it does in the Group Note window. What the user's own procedure has added meanwhile, a default note, is put at the end of the draft without a question (`ProcNoteEditing.AddToDraft`) |
| The same, when somebody else has deleted, signed or locked the note | The draft was dropped with the message, or stayed in the list and could not be opened | It is shown to be copied, with the reason |
| The same, at the log-off | A draft whose save was refused stayed in the module. The next user could save it under their own name | It is shown to be copied and dropped. When the program logs off by itself, it asks nothing, and the text waits for the same user (`PatientNoteL.Tell`) |
| The same, when the program is closed | The note open in its row was not saved, and nobody was told | It is saved, or shown to be copied (`ControlChart.ProgramCloses`) |
| Chart, the treatment note | After a refused save the next drawing of the same patient put the stored text back into the box | A typed text stays in every drawing of the same patient (`ControlChart.TreatmentNote.cs`) |
| The same, saved by a colleague meanwhile | Drawn meanwhile, the save took the colleague's text for the one it began from, and wrote over it | The question of `ChangedElsewhereL`, with both texts. No: the colleague's text takes the place of the typed one |
| Treatment Plan, the note under the plan | The question of [LOST-CHANGES](LOST-CHANGES.md) did not come when the colleague's note was drawn already while somebody typed | The plan keeps the note from when the typing began (`TreatView.NoteBegun`). What cannot be saved is shown to be copied |
| Perio Chart, the exam's note | The refusal was shown, and then the window closed, or another exam's note took the box | The window asks before it closes, and another exam, Add, Copy Previous and Default wait until the note is saved. Every other drawing of the same exam keeps the typed text (`FormPerio.FillNote`) |
| The same, saved by a colleague meanwhile | It was written over | The question of `ChangedElsewhereL` (`PerioExams.UpdateNote`) |
| Perio Chart, when the program logs off by itself | The refusal and the questions stood on the screen, and the user stayed signed in | The note and the readings are saved without a question; what could not be saved is told at the user's next sign-in |
| Treatment Plan: Print, Email and Save TP while the note is still in its box | They took the note without the last words, since a click on the toolbar leaves no box | They save the note first, as Sign did (`TrySaveTPNote`) |
| Images, a text or another drawing | A refused text went from the screen without its words being shown. A log-off by the program stood still at Retry and Cancel. A drawing made beside another module could be saved in the next user's session, or be lost when the program closed | The message has the words. The log-off asks nothing (`DrawingSaves.GiveUp`), and the user is told at the next sign-in. Each save belongs to the sign-in it was made in, and the log-off and the closing wait for it (`ControlImages.UserLeaves`) |
| Any of these questions, when the program logs off while it stands on the screen | Closing it counted as No, and the typed text was dropped | It is no answer: the text waits for its user (`TypedTextOwner`). A text that is shown to be copied comes again when the log-off has closed it |
| Account, the financial notes when the program is closed | Refused in the background they went back into their box, and the program ended | They are saved, or shown to be copied (`ControlAccount.ProgramCloses`) |

A log-off by hand can be overtaken by one of the program, while a question of the first stands on the screen. The first one then ends (`FormOpenDental.IsLoggedOffMeanwhile`); before, it logged off whoever had signed in since.

The Perio Chart can always be left, also with the API away: the question is asked once, and Yes closes. Many windows read their lists again as they close (`DataValid.SetInvalid`), and with the API away the exception stopped the closing. While a
window closes it goes to the log instead (`DataValid.WhileClosing`, in `FormODBase` and `FormFrame`).

Tests: `ChartTypedTextTests` (a part of `ChartModuleTests`), `PerioWindowTests`, `TreatModuleTests`, `PatientNoteTests` and `DrawingsRouteTests`, in `tests/OpenPmsApiTests`.
