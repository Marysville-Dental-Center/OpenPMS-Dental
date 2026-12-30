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
| The same, with Appointments, Images or Manage open | the pop-ups last, while the window waited | in the background |
| A name in the patient menu | the family again, to know who was clicked | the family that the menu was filled from |
| A window or command that needs the whole patient and the family (Account, Chart, Family, payment plans) | the patient, then the family | the family, which has the patient |
| A claim opened in Account, in the service date view or among the preauthorizations | the claim, then the window's own answer | the window's own answer; it says when the claim is gone |

`ApiClickMemory` stands in the one place that plain rows are read (`ApiRowReader`, and a patient's family), so whatever else reads a row twice in one click asks once.

## Measuring

`ClickLog` (OpenPmsApiTests) notes for each request of the window tests when it was sent and answered, whether the window's thread waited for it, and which methods asked. It is off unless `OPMS_CLICKS_OUT` names a file. Each answer then waits 5 ms, so that a chain shows. The tests have a stand-in for each screen and not for every save, and 5 ms is not a practice's network: the numbers compare one click with another and say nothing about seconds.
