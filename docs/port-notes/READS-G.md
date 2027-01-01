# Port note: READS-G, the groundwork for reading through the OpenPMS API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Design: [api-reads.md](../specs/api-reads.md); the pieces are those of [its section 15.1](../specs/api-reads.md#151-groundwork-rd-0). A feature of the fork's own (no Open Dental code).
**Nothing changes for staff:** no window reads through the API yet. One chapter for each piece.

## G1: SendAsync beside Send

| Part | Where |
|---|---|
| The call, both ways | `ApiTransport.cs`: `Send`, `SendAsync` |
| The same in a session, with its token, refresh and 401 | `ApiSession.cs`: `Send`, `SendAsync` |
| Tests | `OpenPmsApiTests`: `ApiSendAsyncTests` |

- **One piece of code.** The steps are written once and take `isAsync`. With `false` they use `HttpClient.Send` and a synchronous read and never await anything that is not done, so the task is complete when they return and
  nobody waits for it. `TakeCompleted` takes the result out, and throws when a later change breaks that rule. `SendMultipart`, `SendX12`, `SendForMedia` and the event stream run through the same steps.
- **Nothing of an awaited call runs on the window's thread:** not making the request, not reading the JSON, not writing the log. The first line of `SendAsync` leaves it.
- **One token for giving up:** `ApiCall.CancellationToken`, as for `Send`. The call then throws `OperationCanceledException`, is not tried again and does not count as the API failing.
- **The session's lock.** It was held while the API was asked for new tokens, and an awaited call cannot hold a lock. Now a semaphore gives the turn to refresh or to sign out, and the lock covers the fields alone. So:
  - whoever only looks at the session (`IsOpen`, how it ended) no longer waits for a refresh under way;
  - a call that waits for others' refresh can be cancelled. A refresh that was sent is never given up, for its answer has the only refresh token that still works;
  - that wait ends after 90 seconds, as the wait for a session being opened does, with a message to try again. Before, it had no end.
- **Opening a session** (`ApiConnection.GetSession`) still waits. Who awaits uses `GetSessionAsync` ([L5](#l5-the-start-first-half)). `SendMultipart`, `SendX12` and `SendForMedia` have no awaited way, as nothing asks for one yet.

Measured with `ApiLatencyTests` and `MeasureTheWindow_AndOneAwaitedCall` (`OPMS_PERF`, against the tests' stand-in, a busy computer), milliseconds for one read on an open connection:

| Added to a trip | Before | Since |
|---|---|---|
| 0 | 1.0 to 2.1 | 0.6 to 1.0 |
| 0.3 | 0.8 to 1.0 | 0.9 to 1.1 |
| 3 | 3.5 to 3.8 | 3.8 to 4.1 |
| 10 | 10.8 to 10.9 | 10.8 to 11.0 |

In one run, 0.22 to 0.25 with `Send` and 0.26 with `SendAsync`. While an answer is held back for 2 seconds, a window that awaits it answers everything else within 1.4 milliseconds.

## G2: what an answer says of itself

| Part | Where |
|---|---|
| How new an answer is, the server's time, the screen of a save | `ApiAnswerSays.cs`: `ApiAnswerSays`, `ApiServerTiming`, `ApiNamedScreen`, `ApiNamedScreenAnswer` |
| Sent and read with every call | `ApiTransport.cs`: `ApiCall.IfNoneMatch`, `ApiCall.Screen`; `ApiResponse.AsOf`, `IsUnchanged`, `ServerTiming`, `Screen` |
| What the specification says of an operation | `ApiOperation.cs`: `IsReadsOnly`, `IsAsOfAlways`, `IsAnswerSecret`, `Screens` |
| Connections | `ApiTls.cs` |
| Tests | `OpenPmsApiTests`: `ApiAnswerSaysTests`, each case with `Send` and with `SendAsync`; the stand-in `FakeApiServer` gives each form |

- **How new (`Openpms-As-Of`).** Where the specification promises it, an answer without it, or with one that cannot be read, is a failed read and logged. Where it is not promised, the answer is used and its age is not known.
- **"Has it changed?"** The caller gives the ETag of what it shows. A 304 is an answer without a value (`IsUnchanged`) that still says how new it is. A 304 that nobody asked for is a failure. For a person's Refresh the caller leaves the ETag out.
- **Compression.** Only JSON is asked for with gzip, never a file, and never an answer with a token or another secret. An answer compressed in a way that was not asked for is refused as a whole. The limit of 16 MB counts what is unpacked.
- **A save names its screen** with the operation and its parameters, `$Saved` for the record that it makes. Asking a save for a screen that it does not offer is a mistake of the program and throws before anything is sent. A name over 4,000 characters
  is not sent: the program asks for the screen afterwards.
- **What became of the screen:** there, left out, not allowed, failed, and one the specification does not have, `NotAnswered`: the API does not know the header, or that part of the answer is broken. **Nothing that is wrong with the screen fails the save,** which is
  done. The log says what it was, without a value of the answer. Who names one: [G12](#g12-a-save-names-its-screen).
- **A POST that only reads** (`x-reads-only`) has no key against repeating and is sent again like a GET when the connection fails before an answer. It does not count as a write of the program.
- **Connections** stay for an hour without use (before: two minutes) and at most 12 hours (before: ten minutes). While one is unused, Windows asks every 30 seconds whether the server is still there, so one that died with the network is gone
  after some 40 seconds and no later click waits for it. How long the server keeps an unused connection is the server's setting: when that is shorter, the connection is made anew, as before.

Measured as G1, before and since in turns on the same busy computer, one read on an open connection: 0.37 to 0.79 ms before, 0.35 to 0.67 since, on average 0.49 and 0.46. A call did not get slower. With 0, 0.3, 3 and 10 ms added to a trip it is
0.5 to 1.0, 0.8 to 1.1, 3.9 to 5.1 and 10.8 to 11.1 ms. Four megabytes of rows like those of the lists are under 0.5 MB on the network, and a 304 has no body: both are counted in a test.

## G5: plain rows and lists (ApiRows)

| Part | Where |
|---|---|
| `Get`, `GetMany`, `List` and their pages | `OpenPmsDentalBusiness/Api/Rows/ApiRowReads.cs` |
| A class of filters for each table | `Generated/ApiRowFilters.g.cs`, made by `tools/api-client/generate_api_client.py` from the specification's `x-filter` |
| Columns that the API can leave out | `Rows/ApiLeftOut.cs` |
| Tests | `OpenPmsApiTests`: `ApiRowReadsTests`, `ApiRowTableTests`, `ApiLeftOutTests`; `tools/api-client/test_generate_api_client.py` |

- **400 filters on 152 tables.** Not made, each named in its class: 149 that no index serves, 15 that the specification describes in words only (a line of `rows.txt` with its reason makes one of these), and 13 that take something personal (`x-personal`), which no line brings back.
  `GetMany` reads 15 tables by their own keys, 500 keys a call; the other tables' lists take none, and it refuses them before a call.
- **A filter with many values** goes out as one value with commas, and in portions when it has more than one call takes (500). A row that fits two portions comes once.
- **What is read is what the database holds.** A save cleans texts and rounds numbers; a read does not. A test compares every column of every table with the program's own reader: full, NULL and empty.
- **A reference that is never null** (`PaySplit.FSplitNum`) is a number, 0 when it points to nothing; every other one is a key, null then.
- **Pages** overlap by one row, and the reading goes back when that row is no longer there. 60 made-up runs with rows added and deleted between the pages lost and doubled none. The service must keep each list in one order that ends with the key and that no change of a row moves
  ([api-reads.md](../specs/api-reads.md), section 13, item 7).
- **All reads go through one place** (`ApiRowReader`), so a version and "unchanged" can come later without a change of who calls it.
- **`ApiCovers.Read`** gives a screen the patients that its answer covers (`ApiScreenAnswer.PatNums`). The specification has `Covers` in two shapes, `{"PatNums":[...]}` and in `getFamilyModule` a bare list; both are read there and nowhere else, from the answer as JSON.
  Missing, or in any other shape, the answer cannot be used: read as nobody, the screen would no longer hear of the patients it shows. Tests: `ApiCoversTests`.
- **Task screens** are also compared by their lists and by whose marks they show (`TaskListNum`, `UserNum` in `x-changed-by`): `ApiCovers.ReadList` reads `TaskListNums` and `UserNums` of the answer for `ApiScreenAnswer`; null is any.
- **A word of `x-changed-by` that the generator does not know** is written as `Unknown` and warned of, not dropped: every event of that entry then concerns the screen, and a test fails, so it is noticed before a release.

## G9: each screen's budget as a test

| Part | Where (`OpenPmsApiTests`) |
|---|---|
| The budgets | `ReadBudgets.tsv`: the table of [section 1.1](../specs/api-reads.md#11-load-fast), one row for each screen. A test compares the two, so a budget is changed in both or not at all |
| The screens built so far | `ReadScreen.All` in `ReadBudgets.cs`. **Each package adds its screens there:** how staff open it through the API, and the same with today's reads |
| The tests | `ReadBudgetTests` |
| The network's latency | `LatencyRelay.cs`, taken out of `ApiLatencyTests`; it now stands before MariaDB too, so that both ways of reading pass the same one |

- **Calls are counted in every run,** at the stand-in API: a call too many fails however busy the computer is. Pictures that come one by one after the screen are counted apart, and only for a screen whose budget has them.
- **Times are taken with `OPMS_PERF=1` and `OPMS_PERF_OUT` only,** on a quiet computer: with 0, 0.3, 3 and 10 ms added, both ways in turn in one run, the middle of 15. A screen fails above its budget at 0.3 or 3 ms, and at any latency
  when it is slower than the direct read by more than 1 ms. The results go to `read-budgets.tsv`.
- **What the times leave out:** the stand-in answers with what the test gives it, so the service's own time is not in them. The service's session measures that against [section 10](../specs/api-reads.md)'s limits.
- **No screen reads through the API yet,** so the list is empty. Made-up screens prove that a call too many and a slow screen fail.

## G11: a screen's answer in the background (ScreenLoader)

`CodeBase/Utilities/ScreenLoader.cs`, the idea of `PictureLoader` for one answer. A window makes one for its screen and gives it the thread, and one place where Save and what says "loading" are set (`actionStateChanged`).

- **`Start`** is for another patient. The screen is `Loading` before `Start` returns, so Save is off although the patient before is still drawn. The call runs in the background as a whole, also what it does before its first
  `await`. Its answer is shown on the window's thread, and only then is the state `Shown`: an answer that could not be drawn is `Failed`, and there is nothing to save.
- **The patient before is given up:** by a new `Start`, `Cancel` or `Dispose`. Their answer is not shown, whether it was under way, or had come and waited for the window's thread. Giving up does not wait either: what a call does then is
  done in the background (`CancelAsync`).
- **`Reload`** is for the patient on the screen, after an event: the screen and Save stay as they are until the answer is there, and also when none comes. Whether an answer is new enough, and whether it may replace what somebody
  typed, is not decided here ([api-reads.md](../specs/api-reads.md), 4.1).
- **A search by letters** (`isOneAtATime`): a call begins only when the one before has ended, and only for the last letter.
- **A closed window** is called no more. An event that still comes for it does nothing.

Select Patient uses it ([READS-S1](READS-S1.md#e-built)); the schedule and Family keep themselves up to date and use `ScreenLoadNotice`, what a window shows while its answer is on the way ([READS-S2](READS-S2.md#f-built)). Tested by `ImagingTests/ScreenLoaderTests`, beside `PictureLoaderTests`: without a window, with answers that come when the test lets them, and once with a real one.

## G12: a save names its screen

| Part | Where |
|---|---|
| Whose save it is: `For`, `Several`, `Last` | `OpenPmsDentalBusiness/Api/ApiSaveScope.cs` |
| Named and told, for every save | `ApiSession.cs`: `SendAndTell`, around `Send`, `SendAsync` and `SendMultipart` |
| The open screen's side | `ApiScreenRefresh.cs`: `ApiScreenInSaves`, `IApiSavedScreen`; `ApiFreshness.SaveDone` |
| A read by POST as a screen | `ApiAnswerSays.cs`: `ApiNamedScreen.Of`; `ApiOperation.Personal` |
| Tests | `OpenPmsApiTests`: `ApiSaveScopeTests`; the saves drawn later and those of one OK in `ApiFreshnessOrdersTests`; `ApiAnswerSaysTests` |

**The schedule and the Family module use it** ([READS-S2](READS-S2.md#f-built), [READS-S3](READS-S3.md#e-built)), switched off as all reading is: without an open screen no save sends the header.

**For whoever builds a screen:** give `ApiScreenRefresh` an `ApiScreenInSaves`: the question as a header says it (`ApiNamedScreen.Of` of the same call) and the function that reads the answer. Then say whose the saves are:

- **A dialog over the screen:** `using(ApiSaveScope.For(screen)) { dialog.ShowDialog(); }`. Every save of the dialog, of a dialog over it, and of a task that they start names the screen below. No save's code knows of it.
- **A window that is not modal** is given the screen of whoever opened it and does this around its own save.
- **One OK that is several saves:** `using(ApiSaveScope scope=ApiSaveScope.Several())` around them, and `scope.Last()` before the last. Only that one brings the screen, and nothing is asked in between. When the last is not needed or is refused, the screen is asked for once at the end.
- **Two screens in each other:** the innermost one that the save can answer with is named; the other is told that it must have the save, and asks once.

What it does:

- **In the session, not in `ApiKeptSaves.Send`.** That is the common place of most areas, but the claims, the statements and the recalls send past it. All of them go through the session. Only a file of X12 (`SendX12`) tells no screen; its events do.
- **What the program sends by itself** (`IsBackground`) names nothing. Work that a dialog began and that is sent after it has closed no longer belongs to its screen.
- **The save's own code notices nothing:** its answer has no `Screen` in it, a deletion that answers 200 for the screen's sake is still an answer without a value, and nothing that goes wrong with the screen reaches it.
- **After the answer** the screen is drawn by the window's thread when it comes to it. From the answer on nothing older is drawn, also when the window is busy, and no event asks in between (`SaveDone`). Then every event above the number of what was drawn is judged once more.
- **Not there** (left out for time, failed, not known to the API, or not usable, as without its `Openpms-As-Of`): the screen is asked for once, in the background. **Not allowed:** it is not asked for because of the save. A save that was refused asks nothing; one that may have been done asks once.
- **A save repeated with the same `Idempotency-Key`** may name another screen than the first time, or one where the first named none; it stays the same save. What it brings is the screen as it is now.
- **The version for "has it changed?"** is kept with what is drawn (`ApiScreenAnswer.ETag`, `ApiScreenQuestion.ETag`), whichever answer it came with. One kept by the function that reads would be that of an answer that was never drawn, or that a save's screen has replaced, and an "unchanged" for it would be believed.
- **A read by POST,** as the mailbox, is named by the members of its body. When something personal is asked for, as the text that is searched for, no header says it, and the screen is asked for after the save. Which members are personal is written by the generator (`ApiOperation.Personal`); until it is, no POST is named.
- **`$Saved`,** the record that the save makes, in the screen's question: `ApiScreenInSaves` takes a function that is given the save's operation, so that only a save that makes a record asks for it (the pinboard of the schedule).
- **A save refused because of somebody else's change** (412) says that the screen is old: it is asked for once.
- **A hidden screen** (`IsPaused`) hears everything and asks nothing; a window that shows nothing yet hears why no answer came (`actionFailed`).

Counted against the stand-in, for a save with a value and a deletion, with the save's event before the answer, after it and never: 0 calls after a save that brought its screen, 1 after one that left it out, failed at it or did not know the header, 0 after three saves of one OK.

## L5: the start, first half

What of [L5](../specs/api-reads.md#152-lists-in-memory-and-the-start-rd-1) does not need the lists (L2). **Nothing of it runs yet:** no area is read through the API (`ApiRouting.AreasReadInThisBuild`, G6), so the main window makes no watch, and nobody calls `GetSessionAsync`. The [second half](#l5-the-start-second-half) does.

| Part | Where |
|---|---|
| The session in the background | `ApiConnection.GetSessionAsync`, `ApiSignInSession.GetSessionAsync` |
| What the stream is told, and whether it is open | `ApiStreamWatch.cs` |
| The main window | `FormOpenDentalEvents.cs`, `FormOpenDentalVisits.cs` (Windows woke), `ODGlobalUserActiveHandler` (input), `FormOpenDentalWorkflow.cs` (the text in Alerts), `UI/NoticeLine.cs` (the line across the window) |
| Tests | `OpenPmsApiTests`: `ApiSessionAsyncTests`, `ApiStreamWatchTests`; `UiRefreshTests`: `NoticeLineTests`; the pictures: `StreamLineGallery` (Alerts), `NoticeLineTests` with `OPMS_NOTICELINE_GALLERY` (the line), `WaitingWindowsGallery` (five modules and twelve windows without their answer), `NewMessagesGallery` (the new questions and messages; `TheTexts_AreThePrograms` compares its words with the program's) |

- **No window waits for the session.** An open one is there at once; else it is opened in the background, once for all who ask meanwhile. When the API is down, all of them learn it from that one attempt, where `GetSession` lets each try in turn.
  Who gives up is free at once, and what was asked before a log-off never gets the next user's session. With the sign-in or a refresh held back for 2 seconds, a window that awaits it, by itself and through `ScreenLoader`, answers everything else within 50 milliseconds.
- **Every key and each move of the mouse** passes the program's one message filter, the one that counts the time to the automatic log-off: in the main window, in dialogs, in WPF controls inside them and in WPF windows of their own (a test presses a key in each). The stream is told at most once a second.
- **Windows woke** is told in the background: Windows calls the main window for it, and a dead connection is closed there.
- **One place says that the stream is not open:** `ApiStreamWatch.Line` for Alerts, `ApiStreamWatch.GetNotice` for the line across the window, which says since [READS-ASOF](READS-ASOF.md) until when the module on the screen is right. After 5 seconds, so that a short cut is told nobody; never while the stream is closed because nobody is there; at once when the session has ended.
- **Shown across the main window,** under the menu bar (owner, 2026-12-27: "Somewhere more visible" than the Alerts window): "Since 10:42 AM, changes made on other computers may not show by themselves. Open PMS is reconnecting.", with Refresh of the module shown as its only button. When the session has ended, the line says that and has no button.
  It has no room until it is needed: then the modules move down by its 28 pixels, and back when it goes. It neither comes nor goes while a mouse button is down, so nobody's drag or click lands elsewhere. In a narrow window its text ends in dots and the button stays. A module in its own window does not show it.
- **Also where the program says today that the API could not be read:** Alerts (n?) and the line in its window. When the alerts themselves cannot be read, their reason stands there, as today.

## L5: the start, second half

The start of a program that reads through the API. **Off with everything else:** `ApiRouting.IsReadOn()` is false while `AreasReadInThisBuild` is empty; then the start, the session, the stream and the heartbeat are what they were, step by step, and nothing new is asked. A test holds that.

| Part | Where |
|---|---|
| May this program go on? One rule for both sources | `RunningProgramCheck` (its text and its order are those of `FormOpenDental.IsDbConnectionSafe`, which calls it), `Api/ProgramGate.cs` (from `getProgramStatus`) |
| The heartbeat, and being told to close | `Api/WorkstationHeartbeat.cs`, `ApiWorkstations.SendHeartbeat` |
| The session with its capabilities, the stream before the session | `ApiSession.Open`, `ApiSignInSession.GetEventsBeforeSession`, `ApiConnection.OpenSessionSoon`, `GetEvents` |
| The lists with the sign-in | `ApiLists.LoadForUserSoon` (`ListsInMemory.cs`) |
| The main window | `FormOpenDental.FormOpenDentalShown`, `MakeFromLists`, `PrefsStartup`; `FormOpenDentalEvents.cs` |
| Shutdown Workstations | `FormShutdown`, `ApiWorkstations.GetStaffSessions`, `CloseSessions` |
| Tests | `OpenPmsApiTests`: `ApiStartTests`, `ApiWorkstationStartTests`, `ReadAreaTests`; the measure: `PerfTests.MeasureStart_WithTheListsOfTheApi` |

**The order while something is read through the API:**

1. At once, beside everything else: `getProgramStatus` and the first heartbeat, with the computer's certificate.
2. The database is connected, as other areas still read it. When the status said that this build is the published one and the database has its steps, the start asks the database neither for its version nor for a release, and converts nothing. For any other answer, and for none, it goes the way it always went, with the same windows: an update that is running, one that failed,
   another release to pull, steps that are missing.
3. The log-on. As soon as the user is known, and before a new password is asked for, the session is opened with `WithCapabilities`, and `getReferenceData` waits for it with all lists and the versions kept on the computer. Then the event stream is opened, and the lists follow it from their first answer on (`ReferenceDataFollower`).
4. What is made from the lists: tool bars, module bar, menu, Imaging. Then the first module. When the lists do not come, the window of a lost connection says why, tries again and closes when they are here.

**Three calls of a signed-in user** at most, as the budget has it: the session, the lists, the first module; the stream is a connection of its own. `getCapabilities` is asked only when the session's answer left them out.

**Decided differently from the plan:**

- **The first module comes after the lists and not beside them.** Which module it is, whether the user may see it, and which view and day it shows all come from the lists. The start is one call longer in a row than planned; on the second start of a day that call is a few KB.
- **The stream belongs to the sign-in and not to its session.** It is there before the session and waits for it, so an API that is down at the start leaves nobody without it: it tries again each second, later every 5 and every 30. A session that is refused (a user who may not have one) is asked for again after 30 seconds.
- **What is read before the log-on comes from the database, as today:** the preferences that the log-on window uses (typing the user's name, the rules for passwords, signing in with Windows, badges), the languages, and the programs for plug-ins, as these take part in the log-on window. The API gives lists to a signed-in user only, and the specification has no answer yet for a client without one.
  `ApiLists` remembers which caches were filled that way and replaces them with the API's once those are here. **Open:** an answer for that before a session; without it no start is without a database.
- **A newer build that is only published** closes the program when nobody is at work: at the first stream of a sign-in, or when the user comes back. After a cut in the middle of the work it is let pass, as today. A database that the program does not fit, an update that is running and one that failed close it always; who is at work has the 15 seconds to save.
- **`IsReadRouted` is asked by reading methods only,** inside `ScreenLoader`'s function; a window asks `IsReadInThisBuild`, which waits for nothing (a test looks for it). The one exception are the lists' caches: they are read everywhere, also on the window's thread. At the start nothing waits there, as the lists are loaded before anything is made from them.

**When it is told to close:** `workstation.shutdown` for this workstation (no `Key`) or for its session (`Key`), or the heartbeat's answer: `DateTimeShutdown`, or `SessionsToldToClose` with a session that this very program opened. Only what was told since this program started counts, by the API's clock: one that was started again stays open. The heartbeat comes every three minutes, each minute
during an update and after one that failed, and never sooner than `SecondsBetween`. It always says the program's version: a program that starts has no lists yet in which to look whether it has to.

**Before the stream is opened again** (Windows woke, the API was away, the user is back) `getProgramStatus` is asked first. Signal processing then no longer asks the database the same (`IsDbConnectionSafe`). The timer of the signals runs until every area is read through the API.

**An Alerts window that is open** shows the line of the stream when it is lost and takes it away when it is back; any other line stays.

**Measured** with `PerfTests.MeasureStart_WithTheListsOfTheApi`: the program, a synthetic practice of 5,000 patients, and the stand-in with the same lists. Only the lists come through the API here; the first module and the other areas still read the database.

| The start | Today | With the lists of the API |
|---|---|---|
| Calls to the API | none | 5: the status and the first heartbeat (certificate alone), the session, the stream, the lists |
| Round trips to the database | 99 to 118 | 53 to 56 |
| Waiting for them at 10 ms a trip | 1.0 to 1.2 s | 0.5 to 0.6 s, and the calls |
| Received | 776 to 788 KB | 186 KB, and 1.6 MB of lists the first time (6 KB when nothing changed) |

On this computer, where a trip costs nothing, two series disagree as other builds ran beside them: 5.4 to 7.5 s today against 6.1 to 9.1 s (and once 20 s), then 8.4 and 9.4 s against 5.5 and 6.6 s. From the first connection to the first module both take 3.4 to 3.5 s. So the figures show fewer trips but not a shorter start; that is to be measured with a Release build on a quiet computer before the areas are put in.
What is left on the database: the sign-in and what it stores, what the log-on needs before it, and the areas that are not read through the API yet.

## L3: the lists kept on the computer (ReferenceDataStore)

`OpenPmsDentalBusiness/Api/ReferenceDataStore.cs`, against the published form of `getReferenceData`. It has its own small type for a list (`ReferenceDataList`: name, version, rows), so it waits for no generated client.

A start is `Read` (what is kept: it tells the versions and nothing else), the call with these versions, `Take` (the rows, as the API has now said which hold) and `Write`. A list whose version the API confirms and the computer has not, and
every list after a change of the series, is in `ListNamesToAskAgain`: asked for once more, without versions. A start in which nothing changed writes nothing.

**The file** is in the program's data folder of the Windows user, one for each practice, packed and then protected by Windows for this computer. It is thrown away as a whole, and all is loaded, when it is damaged or cut, from another computer, of
another build of the program or another practice, too large (16 MB, 64 MB unpacked), or holds a list or a version that it may not. A file that is only in use stays. A disk that refuses stops no start.

**Which lists are in it** is a list of names, not what is left after exceptions: 105 of the 116 of `getReferenceData`. A test holds it against the lists that the program has in memory, so a new one fails until somebody decides. Not in the file:

| Lists | Why |
|---|---|
| `Referrals`, `Employers`, `ProcMultiVisits` | patients: those who refer others, those who are their own employer, whose treatment is under way |
| `Providers`, `Employees`, `Userods`, `EmailAddresses`, `EmailAutographs` | the staff by name: the specification wants lists that name people in memory and not in a file |
| `GroupPermissions`, `ProgramProperties`, `UserOdPrefs` | they depend on the user (`PerUser`), and the file serves the next user too |

The specification leaves `ApiSubscriptions`, `ClinicErxs`, `EhrSummaryCcds` and `UserQueries` out of the operation itself; the program does not need `LimitedBetaFeatures`.

**A second lock:** the API leaves secrets and fields that need a right out of its answer. If one comes all the same (`PatNum`, a password, a column of `ApiLeftOut`, a preference that holds a credential), the list is used and not kept, and the log
names the list and the field, not the value.

**How much a normal start brings.** With nothing changed about 5 KB for the names and versions both ways (counted with versions of 12 characters), and the eleven lists that are not kept: under 8 KB packed for the rows of a new practice, more with many referral sources. The goal of 20 KB
holds while `Prefs` did not change: that list alone is 22 KB packed, and the jobs of the night write their dates into preferences, so the first start of a day brings it whole.
