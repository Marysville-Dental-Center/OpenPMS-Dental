# CLICKS: what one click asks the OpenPMS API for

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

With every area read through the API a click is as fast as its questions: how many there are, which of them wait for another, and which of them the window waits for. This note says what is done about it. Everything here came with the areas themselves, in 1.0 ([api-reads.md](../specs/api-reads.md)).

## The rules

- **The same question once in a click.** Many methods on the way of a click read the same patient (the title bar, the schedule, a pop-up, the window that opens). `ApiClickMemory` keeps the plain answers that a window's thread got, and forgets them as soon as that thread takes its next message, when anything is changed by this program (`ProgramWrites`), when the API tells of any event, and when the thread has done something else than wait for the API's answers for two seconds (a handler that waits for another program must not get what it read before). The wait for the answers does not count: it did in 1.0, so that a click with many questions and slow answers forgot in the middle and asked everything again. So nothing outlives the click, and what others change shows with the next one. Every caller gets rows of its own.
- **Side by side, not one behind the other,** where one question does not need the other's answer.
- **Not on the window's thread,** where what comes is no part of what the user waits for.
- **A window that reads its record itself gets only its number.** Whoever opens it does not read the record first.
- **A short read shows no progress window.** What staff wait for at a click (`ApiListWindow.TryRead`: Make Appointment, for one) is waited for with the wait cursor; only after 300 ms the progress window comes, with Cancel
  (`ProgressWin.ShowDelayMS`). A click made meanwhile is dropped, as the open window dropped it.

## What a click no longer asks

| Click | Before | Now |
|---|---|---|
| A patient chosen in Select Patient, or in the patient menu | the patient, then the module's screen | both at once; somebody who is gone since leaves the one before |
| The schedule opened | the patient, then the schedule | both at once |
| A patient chosen, with Appointments, Images or Manage open | the pop-ups last, while the window waited | in the background |
| A name in the patient menu | the family again, to know who was clicked | the family that the menu was filled from |
| A window or command that needs the whole patient and the family (Account, Chart, Family, payment plans) | the patient, then the family | the family, which has the patient |
| A claim opened in Account, in the service date view or among the preauthorizations | the claim, then the window's own answer | the window's own answer; it says when the claim is gone |

`ApiClickMemory` stands in the one place that plain rows are read (`ApiRowReader`, and a patient's family), so whatever else reads a row twice in one click asks once.

## What a click asks for, counted

Every area read and saved through the API, each answer after 5 ms. "One after another": the longest chain, which is what a slow network multiplies. "The window waits": for how many of them the window cannot take a click.

| Click | Requests | One after another, before | Now | The window waits, before | Now | |
|---|---|---|---|---|---|---|
| Module opened: Family, Account | 1 | 1 | 1 | 0 | 0 | measured |
| Treatment Plan opened | 2 | 2 | 2 | 0 | 0 | measured; then the predeterminations, in the background |
| Chart opened | 2 | 1 | 1 | 1 | 1 | measured; the module, and beside it the patient |
| Manage opened | 1 | 1 | 1 | 1 | 1 | measured; whether the list of employees has changed |
| Images opened | 2 | 2 | 2 | 0 | 0 | measured; the second looks for files that the folder has and the list has not |
| Appointments opened | 3 | 3 | 2 | 1 | 1 | measured; the schedule and the patient beside it, then the marks of the payer's limits in the background |
| A patient chosen, with Family, Account or Chart open | 2 | 2 | 1 | 1 | 1 | measured |
| The same with Treatment Plan open | 3 | 3 | 2 | 1 | 1 | measured; then the predeterminations, in the background |
| The same with Appointments open | 2 (before 3) | 3 | 2 | 3 | 1 | by code |
| The same with Images open | 4 | 4 | 3 | 2 | 1 | measured |
| The same with Manage open | 3 | 3 | 3 | 2 | 2 | measured; the employees, the patient, then the pop-ups in the background |
| Select Patient: a pause in the typing | 1 | 1 | 1 | 0 | 0 | measured; letters typed without a pause ask nothing |
| The next day in the schedule | 2 | 2 | 2 | 0 | 0 | measured; then the marks of the payer's limits in the background |
| An appointment dragged to another time | 2 (before 4) | 4 | 2 | 3 | 1 | measured; the window waits for the move alone, when its patient is on the screen, and the marks of the payer's limits follow in the background. The schedule comes with the move's answer, and the patient is read again only after a break, or a Yes to the question whether their status follows the operatory |
| Set Complete in the schedule | 3 (before 7) | 7 | 3 | 7 | 2 | by code and by test; the procedures, which others can have changed, and the save; then the patient in the background. The appointment goes with the version that is drawn, and the answer has it as it is stored; the family is read only for an HL7 message |
| An appointment dropped from the pinboard | 1 (before 3, and 4 for one that was not scheduled) | 4 | 1 | 4 | 1 | by code and by test; the move. The patient was read as the appointment was chosen on the pinboard, and is read again only after a Yes to the question whether their status follows the operatory; the procedures only for an automation of scheduled ones |
| An appointment made longer or shorter in the schedule | 1 (before 2) | 2 | 1 | 2 | 1 | by code and by test; the new length |
| A double click on a free place in the schedule, for the patient shown: until Edit Appointment is there | 2 (before 3) | 3 | 2 | 2 | 1 | by code; the patient's appointments, then the window. The provider's hours are those on the screen |
| Edit Appointment opened | 3 | 2 | 2 | 0 | 0 | measured; the appointment, then its predeterminations and the check of the payer's limits in the background |
| Edit Appointment saved | 3 | 3 | 3 | 2 | 1 | measured; the save, then the patient and the marks of the payer's limits, both in the background |
| Edit Procedure opened | 1 | 1 | 1 | 0 | 0 | measured |
| Edit Claim opened from Account | 4 (before 5) | 5 | 3 | 3 | 1 | measured; the family, the claim and beside it its transactions, then the hold on the claim |
| New Payment opened | 1 | 1 | 1 | 0 | 0 | measured |
| A task opened | 1 | 1 | 1 | 0 | 0 | measured |
| Income Transfer Manager opened | 2 (before 3, and one for each row that was moved) | 2 | 1 | 1 | 0 | by code; the save that puts claim payments by total onto procedures brings the charges, the transfers are asked for beside it |
| Edit Procedure saved | 2 (before 3; 4 with the claims' area) | 3 | 1 | 3 | 1 | measured; the save, and Chart anew beside it. Mostly a third in the background, a procedure's own data, which the window does not wait for |
| Edit Claim: Save, a claim that does not wait to be sent | 4 (before 6) | 5 | 3 | 4 | 1 | the requests measured, but for the claim before the save, which is not read any more since. The save; then Account anew, the hold on the claim given back and the transactions, all in the background |
| Edit Claim: Save, a claim that waits to be sent | 5 (before 9) | 8 | 3 | 7 | 1 | as the one above, and the claim once more in the background, since this save does not bring it; its row for sending and the check of what is missing come with the save when the server has `ClaimsToSendValidation`, else 3 more. One more when the window stays open because something is missing |
| A payment saved, with its splits | 2 | 1 | 1 | 1 | 1 | measured; the save, and Account anew beside it |
| A task saved | 1 (before 2) | 2 | 1 | 2 | 1 | by code; the user's own mark is taken off in the background |
| A commlog opened; saved | 1; 1 | 1 | 1 | 1; 1 | 1; 1 | the save measured, the name by code |

In the tests of these windows 418 of about 3,000 questions repeated one of the same click and are no longer sent, 151 of them for the same family. Some of them are the tests' own.

### A window that saves as it opens

The save goes first, in the background, and names the window's list, so its answer brings the list (`ApiFirstSave`, given to the list's question). Refused, or by an API that does not bring it, the list is asked for as ever.

### One request for a save

A save says which version of the record it is about. The window has it already, with the answer that filled it, so nothing is read before the save: `ETagShown` (Edit Procedure, a task, an appointment, a payment, an adjustment, a payment plan), and for Edit Claim the claim as it is shown. Only when somebody changed the record since does the API refuse, and the record is read then: a change beside what is saved stays and the save is sent again, any other one stops it, in the program's words as before.

Edit Procedure no longer looks for a newer note before each save: the save itself says that there is one (`note_merge`), and the merge window opens then.

More than one request is left where the window has more to do:

- **Edit Procedure:** another provider for a procedure with payments or adjustments, a completed procedure set back, one set complete that is on an appointment, a changed lab fee (Canada), and a note signed on a pad or with a digital signature, which is signed when it is stored.
- **Edit Claim:** another place of service (its procedures first), and after a payment on a received claim the next insurance's claims and the transfer of the patient's payments.
- **A payment without splits:** the family's balances, for the question whether part of it is for the others.

## Measuring

**Against a service:** `Run-ApiTrial.ps1 -Areas Clicks` ([the complete run](../specs/complete-run.md#the-clicks)) does the clicks of the table above in the whole program and sets what it measures beside these counts. Whoever changes a count here changes `tests/ApiTrialTests/Windows/clicks.tsv` too.

**In the window tests:** `ClickLog` (OpenPmsApiTests) notes for each request of the window tests when it was sent and answered, whether the window's thread waited for it, and which methods asked. It is off unless `OPMS_CLICKS_OUT` names a file. Each answer then waits 5 ms, so that a chain shows. The tests have a stand-in for each screen and not for every save, and 5 ms is not a practice's network: the numbers compare one click with another and say nothing about seconds.
