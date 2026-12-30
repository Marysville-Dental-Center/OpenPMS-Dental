# READS-ASOF: what is on the screen while the API is away

"What you see is as of 10:42 AM" in the line across the main window, and the other rows of [api-reads.md, section 6](../specs/api-reads.md#6-when-the-api-is-away), each compared with what is built. The design of the mark is [6.1](../specs/api-reads.md#61-what-you-see-is-as-of-1042-am) there.
Everything is switched off: no area is read through the API in this build (`ApiRouting.AreasReadInThisBuild`), so the main window makes no watch, asks no module and has no line.

## Where it is

| Part | What it does |
|---|---|
| `ApiFreshness.ShownAsOf`, `NoteUpToNow` | until when the screen is right, and whether it has been asked for in vain for 5 seconds. Moved by each answer that is drawn or says "unchanged", and by "up to N" while nothing is missing |
| `ApiScreenRefresh.ShownAsOf` | the same for an open screen; tells the stream when the line would read differently: no answer for a while, the first one after that, each one while the stream is away, and when the screen is closed |
| `ApiScreen`, `ApiPagedScreen`, `AppointmentPeriodScreen` | hand it on, while something of the question is shown |
| `ControlAppt`, `ControlFamily`, `ControlAccount`, `ControlTreat`, `ControlChart`, `ControlImages`, `ControlManage`: `ShownAsOf` | one line each; null while the module is read from the database |
| `ApiStreamWatch.GetNotice` | the words, and which of several modules counts |
| `FormOpenDentalEvents.cs` | asks the modules that somebody sees, also when another module is shown |
| Tests | `ShownAsOfTests` (without a window), `AccountModuleWindowTests`, `ImagesModuleTests`, `AppointmentsModuleTests`; `NoticeLineTests` for the line's place and size, and its pictures at 100% and 150% with `OPMS_NOTICELINE_GALLERY` |

## Corrected on the way

All of these are of the way through the API alone, which nobody uses yet.

| What | Test |
|---|---|
| Manage reads its employees anew after each punch at the time clock. A punch works while the API is away and waits on the computer, but the reading after it failed, with the program's message for an error, and the employee's new status did not show. Now the employees shown stay | `ShownAsOfTests`, `Manage_KeepsItsEmployees_WhenTheyCannotBeReadAgain` |
| The Chart's treatment notes that could not be saved were lost when the module was left or another patient was chosen: the program said that they were not saved, and not what they were. Now the text is shown to be copied, as that of the Account's notes | `ChartModuleTests`, `ATypedNoteThatCannotBeSaved_IsShownToBeCopied` |
| Refresh in the line did nothing for the Images module, and did not read Manage's messages | `ImagesModuleTests`, `WhileTheApiIsAway_TheImageOnTheScreenStays` |

## Deviations from the design as it was written

| Written | Built |
|---|---|
| The open screen is marked "as of 10:42" | in the one line of the main window, not in each screen: a mark in seven places would be seven to keep alike, and the line is where staff read already that something is not right |
| The open screen stays | the days of the schedule do, whatever is opened meanwhile. A patient's module stays while it is open. Left, it forgets its patient, so that the next look is an opening with its own permission and its own entry in the audit trail; without the API it then says that it cannot be shown now |
