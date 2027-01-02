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
| ERA window, the note | It is sent only when it was changed there: closing the window sent the old one back over a colleague's. Changed by both, it is asked about, also before Auto Process (`ClaimsEraRouted.CloseEraWindow`). One that this window sent without an answer counts as its own (`EraNoteBegun`) |
| Perio Chart, Skip Teeth | What was marked and unmarked here is added to what is stored by now, and nothing is asked (`PerioMeasures.ChangeSkipped`) |
| Fee schedule group | Name, schedule and clinics are compared with those that the window loaded |
| Edit Email Address, Edit Email Template, Edit Autograph | `ApiEmail.UpdateAddress`, `UpdateTemplate`, `UpdateAutograph` with the row as the window read it. Saved again in the same window, it goes on from its own last save |
| Electronic Billing, the accounts of the clinics | `ApiStatements.UpdateEbill` for each account. The question names the clinic. What was saved before a refusal is not saved again (`Ebills.Sync`) |
| Medical: Med Urgent, Medical Summary, Medical History, Service Notes, smoking status | `HealthSaves.SaveMedical` reads what is stored of those that were changed, just before it saves. What arrives while the window is open shows in the notes that nobody typed in; a typed one keeps the text it began from, so that Save finds the other person's |
| Edit Lab Case, the products; Edit Laboratory, the turnaround times | One list is one field, compared with what the window loaded, before the second try. Changed by somebody else alone, theirs stays and a lab case shows it; changed by both, the save is refused with a message, and nothing is asked. A lab case whose products came from somebody else with the save is not sent to its laboratory before they have been seen |
| Edit Supply: reorder level, lot tracking, implant | Only those changed here are sent. One that is stored as something else by now refuses the save, also when the supply itself is as it was: the version of the supply does not cover them. The list of supplies is read again then. Between that read and the save is one request, in which a change is not noticed |
| Edit Dunning Message, Edit Recall Type, Supplies Needed | `ChangedFields.Save` with the row as the window read it |
| Payor Type, Payment Terminal, Payment Plan Template, Edit Insurance Span, a filing code's subtype, an answer of an old questionnaire, the note of an HL7 message | The same |
| A field of an appointment (Edit Appointment Field) | What is stored is read just before the save, and asked about (`AppointmentSaves.SetField`) |
| The images of a lab order, the default materials of a code, the clinics a program link is hidden for, the specialties of a clinic | What somebody else added or took out meanwhile stays so (`ChangedWhole`) |
| Insurance Blue Book, QuickBooks setup, OID registry | Each setting by itself (`ChangedWhole`) |
| The orthodontic chart's tabs, and Display Fields of it | Tab by tab, and each tab column by column, also when somebody else has hidden the tab. A column that somebody else put on another tab is not deleted. A new tab or column that is stored already, because the answer was lost, is found by its name (`OrthoSaves`) |
| Edit Recall Type, its triggers and its blockouts | One that somebody else added or took out meanwhile stays so (`ChangedWhole`) |
| Time Card, the note of the pay period | What is stored is read just before the save, and asked about when it is neither what the window showed nor what was typed (`ChangedWhole`) |

**A save that the API takes whole, and without a version** (`ChangedWhole`, [ChangedWhole.cs](../../OpenPmsDentalBusiness/Api/Rows/ChangedWhole.cs)) is put together from three states just before it is sent: as the window opened it, as it is there, and as
it is stored now. What was not touched here goes as it is stored now.

- A list of values, such as procedure codes, is a set: what was added and taken out here is done to what is stored now, and nothing is ever asked.
- A list of records is merged record by record. One that both changed is asked about, and so is the order when both changed it. "Yes" replaces what was asked about; what somebody else did beside it stays.
- A change between that reading and the save is noticed by the API where it takes each value as it was read beside the new one (`NoteOld` beside `Note`): it answers 409 `changed_elsewhere`. `ChangedWhole.WithOld` sends it for the members
  that the generated client has. The API's server 1.0.0 refuses a member that it does not know, so the members of a later server (the medical history's and the note of a pay period) go only to a server whose version is later than 1.0.0. After such an answer the save reads and compares again, up to three times.

In the lab case, the laboratory and the supply, a save whose answer never came goes first, word for word, when something more was changed since: what it stored is the window's own and nobody else's change.

**Edit Appointment's procedures** ([AppointmentProceduresMerge.cs](../../OpenPmsDentalBusiness/Api/Appointments/AppointmentProceduresMerge.cs)). Its save says all the procedures that the appointment is to have. One that somebody else put on it
while the window was open came off again, and one that was deleted meanwhile made the API refuse the save. Each is now compared three ways: as it was stored when the window read it, as it is stored now, and as it is ticked.

- What the user did not touch stays as it is stored, in both directions. What they ticked or unticked is theirs.
- One that is gone is taken off, and named. When it is deleted between the reading and the save, the API refuses the save (400, `ProcNums`, `not_found`): the user is told, and the next Save takes it off.
- After a Save without an answer, that request goes once more, word for word, before anything else (`AppointmentEdits.Save`), and the next one has only what was changed since. What the first one did is this window's own, not somebody
  else's, and an appointment that it broke is not broken again. One that was to complete or break the visit, and that is surely not stored, goes again only when the same is wanted still (below).
- The window reads again before an ordinary save only when an event told of a change of the patient, after a refused save, or when the event stream gave no sign of life for 15 seconds.
- What the window itself did (Add, Quick Add, Edit Procedure, a save that keeps it open) is no news to its user.

*A visit is completed or broken only as the user saw it.* The save completes, and so charges, every procedure that it names. Going by the window's old ticks, it attached one again that a colleague had taken off, and it completed one unseen whose
fee, provider or status was another by then.

- The window keeps each procedure as its user knows it: as it was first shown, as this window changed it, or as they were told (`ProcedureChangedElsewhere`). What counts is the code, tooth, surface and range, the status, the fee with its
  quantity, the discount and the provider.
- A save that sets the visit to Complete or Broken, or breaks it on its way to the Unscheduled List, always reads the procedures first. When the user then answered questions or filled in the broken procedure, they are read once more just before the
  save is sent.
- Is anything another, nothing is sent. One message names each procedure (code, tooth, description) and what happened: taken off, put on, deleted, set complete, another fee, discount, provider or code, with the value before. The grid shows it, what
  was typed stays, and Save has to be clicked again.
- What a save that kept the window open took over without a word is told then, too.
- After a completing Save without an answer the procedures are read before the request goes again: did it never arrive, it would be done only now, with what changed since. That its own procedures are complete is no news.
- When something else is wanted by then (Scheduled again, or another procedure ticked), that request does not go first any more: it completed the visit and charged it, to set it back a moment later. The reading before says what became of it. The
  visit is complete: its answer is fetched, as before. It has its old status, and still the version that the request was made for: it is not stored, is given up, and only the new save goes. Its old status with another version: the request goes, and
  the API refuses it for its version unless it was stored. No answer to the reading: the window says so and sends nothing.
- Only the ticks are sent, never a procedure's fee or provider: what a colleague changed of those stays theirs.
- **Set Complete on the schedule and in the Chart** has no list of its own: the API completes what is stored on the appointment, so one that was taken off is never charged. One that the screen did not show yet was. The schedule's appointment is
  compared by its description of the procedures when its version is another, the Chart's always; the message says what the screen showed and what the appointment has now, and the screen is drawn anew.
- **Left:** the moment between the last reading and the save. A procedure put on, taken off or deleted then changes the appointment's description, so its version, and the save is refused. Another fee, provider or status of a procedure does
  not. Neither does Set Complete on the schedule and in the Chart notice those. For both the API is to compare the versions of the procedures that the window
  read (`ProcedureETags`, refused with 412 and the procedures' numbers); the program sends them once the API says that it takes them. And a completing request that was given up could still
  complete the visit when it reached the API only after a new save that changed nothing in the appointment itself: requests that have arrived are done in their order, and the program has closed that connection by then, so nothing is done about it.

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

Tests: `PatientNoteTests`, `TasksMailWindowTests.ADraftRefusedAtTheLogOff_StopsIt_AndAForcedOneKeepsTheText`, `AccountModuleWindowTests.ANoteRefusedInTheBackground_ComesBackToItsBox_OrIsShown`, `AppointmentListsTests.OtherAppointments_ANoteThatIsRefused_IsNotLost`, `AppointmentEditTests` ("What others do with the procedures"), `ProcedureChangedElsewhereTests`, `ProceduresSaveTests.CompleteAppointment_FollowsTheAppointmentTheUserSees`, `ApiStartTests.WorkOfASignInThatEnded_NeverGetsTheNextUsersSession`.

## What is left, and the tests

**The last one wins on purpose** where the person chose one value just then (a status, a color, a quantity counted), for the order of a list, for a user's or a computer's own settings, for drawings, and for a new password.

**So that no new one is added,** three tests read the program's source (`ChangedElsewhereTests`), each with the list of what there is and why it is right:

- `NoNewSave_WithoutTheRowAsItWasRead`: a plain row that is saved without the row as it was read.
- `NoNewSave_WithoutAVersion`: a save of a state that the API takes without a version and without the values as they were read.
- `NoNewSave_WithAVersionReadJustBefore_AndNothingCompared`: a method that reads the version itself and compares nothing.

Tests: `ChangedWholeTests` (the three states), `ChangedElsewhereTests` (each save against the stand-in of the API) and `ChangedElsewhereWindowTests` (the windows, with their own steps one after the other), in `tests/OpenPmsApiTests`. The lab case, the laboratory and the supply: `AppointmentsSetupTests`, `AppointmentListsTests` and `SupplySavesTests`. The e-mail setup and the accounts of Electronic Billing: `EmailApiTests` and `StatementsApiTests`.
