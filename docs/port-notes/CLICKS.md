# CLICKS: what one click asks the OpenPMS API for

With every area read through the API a click is as fast as its questions: how many there are, which of them wait for another, and which of them the window waits for. This note says what is done about it. Everything here is switched off with the areas themselves ([api-reads.md](../specs/api-reads.md)).

## The rules

- **The same question once in a click.** Many methods on the way of a click read the same patient (the title bar, the schedule, a pop-up, the window that opens). `ApiClickMemory` keeps the plain answers that a window's thread got, and forgets them as soon as that thread takes its next message, when anything is changed by this program (`ProgramWrites`), and after two seconds at the latest. So nothing outlives the click, and what others change shows with the next one. Every caller gets rows of its own.
- **Side by side, not one behind the other,** where one question does not need the other's answer.
- **Not on the window's thread,** where what comes is no part of what the user waits for.
- **A window that reads its record itself gets only its number.** Whoever opens it does not read the record first.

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
| Module opened: Family, Account, Treatment Plan, Chart | 1 | 1 | 1 | 0 | 0 | measured |
| Images opened | 2 | 2 | 2 | 0 | 0 | measured; the second looks for files that the folder has and the list has not |
| Appointments opened | 2 | 2 | 1 | 1 | 1 | the schedule, and the patient beside it |
| A patient chosen, with Family, Account, Treatment Plan or Chart open | 2 | 2 | 1 | 1 | 1 | module measured, the rest by code |
| The same with Appointments open | 2 (before 3) | 3 | 2 | 3 | 1 | by code |
| The same with Images open | 4 | 4 | 2 | 2 | 1 | by code |
| Select Patient: a pause in the typing | 1 | 1 | 1 | 0 | 0 | measured; letters typed without a pause ask nothing |
| The next day in the schedule | 1 | 1 | 1 | 0 | 0 | measured |
| An appointment dragged to another time | 3 | 3 | 3 | 3 | 3 | measured: the patient, the move, the patient again, because an operatory can change the patient's status; the schedule comes with the move's answer |
| Edit Appointment opened; saved | 1; 1 | 1 | 1 | 0; 1 | 0; 1 | measured |
| Edit Procedure opened | 1 | 1 | 1 | 0 | 0 | measured |
| Edit Claim opened from Account | 3 (before 5) | 5 | 3 | 3 | 1 | the window's two measured (the claim, then the hold on it), the rest by code |
| New Payment opened | 1 | 1 | 1 | 0 | 0 | measured |
| A task opened | 1 | 1 | 1 | 0 | 0 | measured |
| A commlog opened; saved | 1; 1 | 1 | 1 | 1; 1 | 1; 1 | the save measured, the name by code |

In the tests of these windows 418 of about 3,000 questions repeated one of the same click and are no longer sent, 151 of them for the same family. Some of them are the tests' own.

**Not counted:** Manage, and the saves of Edit Procedure, Edit Claim, a payment and a task, whose tests have no stand-in for all areas at once.

## Measuring

`ClickLog` (OpenPmsApiTests) notes for each request of the window tests when it was sent and answered, whether the window's thread waited for it, and which methods asked. It is off unless `OPMS_CLICKS_OUT` names a file. Each answer then waits 5 ms, so that a chain shows. The tests have a stand-in for each screen and not for every save, and 5 ms is not a practice's network: the numbers compare one click with another and say nothing about seconds.
