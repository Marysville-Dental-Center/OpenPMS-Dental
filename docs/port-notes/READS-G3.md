# READS-G3: how new a screen is (`ApiFreshness`)

Piece G3 of the groundwork for [reading through the OpenPMS API](../specs/api-reads.md#41-one-number-for-how-new). Nothing in the program uses it yet; the pieces G4 (events by number), G12 (a save names its screen) and L4 (lists follow events) do.

## What it is

`OpenPmsDentalBusiness/Api/ApiFreshness.cs`. One object for each open screen (one patient, one day) or list in memory. It keeps what is shown and what must be shown, and decides three things: may this answer be drawn, does this event count, when is the screen asked for again.
It sends nothing, starts no thread and no timer, and takes the time from a `TimeProvider`.

| The caller | when |
|---|---|
| `GetWait`, then `TryBeginRead` | after each thing it told: how long until a read is due, and the call when it is. One read at a time, whichever thread asks |
| `Take`, `TakeUnchanged`, `ReadFailed` | a read has ended. `Take` judges and draws in one step |
| `BeginSave`, then `SaveBrought` (the answer has the screen), `SaveAnswered` (it has not) or `SaveFailed` | around each save that changes the screen; [`ApiSaveScope`](READS-G.md#g12-a-save-names-its-screen) does it |
| `SaveDone`, before one of the first two | the save is answered, and the screen is still to be drawn, or comes with a later save of the same OK |
| `NoteEvent`, `NoteSeries`, `RequireAnew` | an event, a sign of life, and what has no number: lost events, midnight, Refresh |
| `IsEditing`, `IsChangedElsewhere` | somebody types |
| `Close` | the window closes or goes to another patient |

**For whoever uses it:** call `Take` and `SaveBrought` on the thread that draws, with the drawing as its argument, and never hand a judged answer on. The drawing must not wait for another thread. Which events concern the screen is decided before `NoteEvent` (G4).

## What the building changed in the design

Section 4.1 is corrected in the same commit. As it was written:

1. **One `AsOf` could not describe a save's answer** while an earlier number was open: either a colleague's change was taken for shown and lost, or the save's own screen was thrown away. Now the save's number says what its screens must have, and the screen in the answer has a number of its own (item 1 of
   [section 13](../specs/api-reads.md#13-what-the-specification-and-the-service-add)). A save without a number is a case of its own.
2. **"An answer below must-have is thrown away" kept a busy screen old:** with an event during every read, no answer was ever new enough. Only what is shown, and the saves of this computer, count for throwing away; a colleague's event only asks again.
3. **The save's own event often comes before its answer,** and then cost the call that naming the screen was to save. A read now waits up to 2 seconds for such a save.
4. **"One more call follows" had no pause:** a hundred changes in a second were up to a hundred calls, and an open number was asked about without end. There is a gap of a second for events, and a growing wait for an answer that stays behind.
5. **"Unchanged" could be believed of the wrong content,** when a save's screen was drawn while the read was on its way.
6. **A late answer of a former database could bring its series back.** The order in which the calls began decides.
7. **An answer judged on one thread and drawn on another** could be overtaken. Judging and drawing are one step.

## Tests

- `tests/OpenPmsApiTests/ApiFreshnessTests.cs`: each rule by itself, on a clock that the test moves.
- `tests/OpenPmsApiTests/ApiFreshnessOrdersTests.cs`: a small model of the API draws a number, writes the change, sends the event and answers, step by step. The test goes through **every** order of these steps for one or two saves (own, with the screen, without it and without a number, and others'), events that come twice, the first loading,
  and a database that is restored in the middle. At each drawing it compares with what the model really wrote: nothing that was certainly shown may be gone, and no save of this computer that was answered. At the end the screen must be at rest and show everything. It also counts the calls after an own save.
  One more test does the same with real threads.
