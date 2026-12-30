# Port note: LOST-CHANGES, two people change one record

Two people open the same record, and both save. A save that sends the whole record, or that reads its version just before it writes, puts back what the other person changed, and nobody is told. The windows below did that. Now each
sends what was changed in it since it read the record, and nothing else.

| Somebody else changed meanwhile | What happens at Save |
|---|---|
| Another field | It stays, and nothing is asked: a statement that was sent while its window was open stays sent |
| The same field, to the same value | Nothing is asked |
| The same field, to another value | The window says what is stored now and asks whether to replace it. No: nothing is saved, and the window stays open with what was typed |

| Window | What is new |
|---|---|
| Statement, for one | `ApiStatements.Update` with the statement as the window read it. A new statement is still saved whole: nobody else has it |
| Statement, E-mail | When the API doesn't answer after the e-mail was sent, it is said, and Save marks the statement as sent |
| Statement, for many | What the window showed for all of them and was left so is not sent |
| Edit Recall, and "Remove" in the ASAP list | `ApiRecalls.Update` with the recall as it was read; the due date that the server works out stays |
| Account, Auto Ortho setup | `PatPlans.UpdateAutoOrtho`: the fee and the next claim date alone, not the position of the coverage as the module read it. Refused, the window comes again with what was entered |
| Treatment Plan module, the note under the plan | `TreatPlans.UpdateNote` with the plan as it is shown. No: the other person's note takes the place of the typed one, which the message has shown |
| Procedure Info, Add Existing Adjustment | `Adjustments.UpdateChanged`: the procedure and its date alone. One that is on another procedure by now is refused. Cancel of a new procedure deletes only the adjustments that came with it or were made in its window, also when an answer was lost |
| Edit Reactivation | `Reactivations.Update` with both rows |
| Vital signs, after the window of what was not performed | Only the link to it is taken over (`HealthSaves.TakeNotPerformedLink`) |
| Fee schedule group | Name, schedule and clinics are compared with those that the window loaded |
| Medical: Med Urgent, Medical Summary, Medical History, Service Notes | `HealthSaves.SaveMedical` reads what is stored of the notes that were changed, just before it saves. What arrives while the window is open shows in the notes that nobody typed in; a typed one keeps the text it began from, so that Save finds the other person's |

`ChangedFields.Save` ([ChangedFields.cs](../../OpenPmsDentalBusiness/Api/Rows/ChangedFields.cs)) does it for all but the note, the adjustment and the group, and `ChangedElsewhereL` asks. After each save the row to compare with has what was
stored, so the window's next save is not taken for somebody else's change. Line ends that a text box writes in its own way are no change.

The question shows texts, dates and amounts of money. Of the number of a record it shows the field's name alone, unless the window gives its words.

## Notes that are saved without a button

The Account's two financial notes and the Chart's treatment note are saved when their box is left, when the program loses the focus and when another patient is selected (`PatientNoteL`, [PatientNoteL.cs](../../OpenPmsDental/Logic/PatientNoteL.cs)).
Nobody waits for the last two, so their save can fail after the box has changed.

- Not saved, the note goes back into its box as typed and unsaved, with the text it began from, also when the module was drawn anew meanwhile. When the box shows another patient or something else was typed in it, a window shows the text, to be copied.
- A save belongs to the sign-in it was made in (`ApiConnection.RunInSignIn`): after the log-off it is refused before anything is sent, and never runs as the next user. A log-off waits up to five seconds for what is under way.
- The program waits as long when it is closed. A note that has no answer by then is shown, since nobody knows whether it was saved (`PatientNoteL.TellUnderWay`).
- What cannot be shown because the user is logged off, or because the program logs off by itself, waits in memory for the same user's next sign-in on this computer. It never shows at the log-on window or to anybody else, and is gone when the
  program is closed. A log-off that the program does by itself asks nothing and shows no message for these notes.

The patient's note in Other Appointments is saved when its box is left and when the window closes. Not saved, it stays in the box, and no other member of the family is shown meanwhile; at the closing a window shows the text, to be
copied. When Make Appointment or Make Recall goes on with the patient into whom this one was merged, the box shows that patient's note: it kept the first one's, and the closing saved it as the other patient's.

An open e-mail is saved at a log-off too. When a draft cannot be saved, its window says why and stays open, and the log-off stops (`FormEmailMessageEdit.IsDraftNotSaved`). When the program logs off by itself, the draft waits as the notes do, without its
attachments.

Tests: `PatientNoteTests`, `TasksMailWindowTests.ADraftRefusedAtTheLogOff_StopsIt_AndAForcedOneKeepsTheText`, `AccountModuleWindowTests.ANoteRefusedInTheBackground_ComesBackToItsBox_OrIsShown`, `AppointmentListsTests.OtherAppointments_ANoteThatIsRefused_IsNotLost`, `ApiStartTests.WorkOfASignInThatEnded_NeverGetsTheNextUsersSession`.

## What is left, and the tests

**Not yet:** the procedures of Edit Appointment and Edit Treatment Plan, the amounts of a dynamic payment plan, the products of a lab case, skipped teeth and some setup windows still save their whole list or record, as before the API.

A plain row that is saved without the row as it was read has the same fault. `ChangedElsewhereTests.NoNewSave_WithoutTheRowAsItWasRead` lists those that there are, so that none is added.

Tests: `ChangedElsewhereTests` (each save against the stand-in of the API) and `ChangedElsewhereWindowTests` (the windows, with their own steps one after the other), in `tests/OpenPmsApiTests`.
