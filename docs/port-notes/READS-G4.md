# READS-G4: events followed by number

Piece G4 of the groundwork for [reading through the OpenPMS API](../specs/api-reads.md#43-other-computers), on [READS-G3](READS-G3.md). No screen uses it yet: the first is the day of the schedule (S2). The stream itself is followed by number as soon as the API lists the feature `Position` on `/events`;
with an API that does not, it works as [API-EVENTS](API-EVENTS.md) describes it.

## What it is

| | |
|---|---|
| `ApiEvents.cs` | reads the line `position` ("up to N"), and `Types`, `Days`, `TaskListNums`, `UserNum` and `EmailAddressNums` of an event (an empty list of these is none of the user's mailboxes; everywhere else empty is not known). A line of a kind this program does not know is passed over |
| `ApiEventStream.cs` | one stream without a list of types. Goes on from the last "up to N"; notices a cut after three such lines missed, and a stream that stays behind a number the program knows of; opens again at once, then each second; tells the open screens (`IApiEventFollower`) what happened. `ComputerWoke` and `NoteInput` are for the main window (L5) |
| `ApiEventHistory.cs` | the events above the lowest number an open screen shows, 1,000 at most |
| `ApiChangedBy.cs` | `x-changed-by` of a screen's operation, and whether an event concerns an answer with these patients, days and clinics. It has no list of types: `system.screens_changed`, which stands for an event the user may not see, is an entry like any other. Without a patient (`PatNum` null) it concerns every open screen that lists it: so comes an event that screens compare by day, or with nothing. `When` (an entry that counts only while a parameter was sent or a preference is on), `Key` (the record asked for), the caller and the mailboxes are compared with `ApiScreenScope.WithRequest`; what is not given there counts. `With` is read (`IsKeyEnough`), but a screen asks for the whole for now, which is always right. An answer to some keys must not raise the number that the whole screen shows. A keyword that this program does not know makes every event count, and a test fails |
| `ApiScreenRefresh.cs` | one open screen: hears the stream, lets `ApiFreshness` decide, asks on a thread of its own, draws on the window's |

**For whoever builds a screen:** make an `ApiScreenRefresh` for each patient or day that is opened, give it the operation's `x-changed-by`, the practice's time zone (`ApiPracticeTime`) and the call as a function, `Start` it, and `Dispose` it when the window closes or goes on. Its saves tell it by themselves inside an [`ApiSaveScope`](READS-G.md#g12-a-save-names-its-screen); whoever tells its `Freshness` (READS-G3) something else calls `Check` after it.
`ApiScreenQuestion.Why` says what the call sends as `Openpms-Background`: nothing when the screen is opened, `reread` when a person asked again, `true` when it asks by itself. A 200 or 304 without `Openpms-As-Of` is no answer (return null). Where `ChangedBy.IsNewRows` is true, no event tells of a row that newly belongs in the list: never show a kept answer alone, and let the window offer Refresh.

## What the building changed in the design

Sections 4.3 and 4.4 are corrected in the same commit. As it was written:

1. **"An event during a read is looked at once more" lost events.** An answer's number stops before one that is still open, so it can be below an event heard before the question, which concerned nobody shown then. Now every event above the answer's number is judged again, whenever it came. The specification's guide says so too.
2. **Going on from the highest event lost a lower one** that was still on its way when the connection broke. The stream goes on from "up to N".
3. **A list of types in the request** would have opened the stream anew for a screen with other types, and left out their events between the screen's number and the stream's.
4. **Waits of 10 and 30 seconds after a short cut** could not hold the budget (right within 2 seconds after the connection is back). Each second for two minutes, then less often. The waits of the screens end when the stream is open.
5. **"Up to N does not move"** is no sign of a broken stream: at night nothing happens. Only a number that somebody needs and the stream does not reach is.
6. **Every screen would have asked all night** on a computer nobody uses, against a session that has ended. Now none does until somebody is there.

A fault of the stream as it was: opened again without a number to go on from (no event had come before the connection broke, or the numbers had begun again after a restored database), it missed what happened in between and told nobody. The subscribers read again now.

## Tests

- `ApiEventsFollowedTests`: the lines, the comparison, the kept events, and the stream against a small API in memory (`FollowedEventsApi`) on a clock that the test moves: events held back, twice, out of order, lost; cut, behind, reset, restored, asleep, nobody there.
- `ApiScreenRefreshTests`: when a screen asks and when it does not, and the two budgets of [1.2](../specs/api-reads.md#12-up-to-date-after-a-save):

  | | Allowed | Measured |
  |---|---|---|
  | 200 changes of another computer at any moment, through the real transport, a read of 30 ms; the times count on a quiet computer (`OPMS_PERF=1`), in any run each change is shown and no second has two reads | 1 second in 50 of 100, 2 seconds in 95 | 0.57 and 0.98 seconds, the longest 1.04; 18 reads |
  | The program's own part of it, from the event to the drawn screen: 2,040 changes by a clock that the test moves, so a busy computer changes nothing | a change that comes alone at once, any other when the second since the last question is over; and the read | 0.03 seconds alone; any other at most 1.03, half of them at most 0.6, which the test holds |
  | The cable out for a minute, three times (a clock five times as fast) | noticed within 15 seconds, right 2 seconds after | 12.6 to 14.8 seconds; 0.3 to 0.8 |
  | An event that concerns no screen | nothing on the window's thread | nothing; 0.6 microseconds on the stream's |

- 67 faults put into the code on purpose, one at a time, were each found by a test. Six of them only after a test was added: the list of types in the request, a stream that never says "up to N", the news that events were dropped, an answer without patients, a short absence, and midnight in UTC.
