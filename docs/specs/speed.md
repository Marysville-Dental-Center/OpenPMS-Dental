# Speed: fewer waits for the database, no repeated work, X-rays in the background

The owner, 2026-12-26, after seeing the measurements: "Yes. Do those, but you call the API now. The API call db. What does fewer trip to
db mean?" ([owner-questions.md](../decisions/owner-questions.md#the-settings-new-places-speed-delete-eob-and-the-lists-labels-2026-12-26)).
Three steps are built, in this order; section 6 (the way to the API) and section 7 (a precompiled program) are proposals with figures, not
built. Package **SPEED**. Status: **all three steps built** ([port note](../port-notes/SPEED.md)).

**Written before version 1.0.** Since then a computer asks the database nothing: it reads and saves through the OpenPMS API ([api-reads.md](api-reads.md)). "The program asks the database" is what it did until then. How a click is kept fast now:
[CLICKS](../port-notes/CLICKS.md).

## Contents

1. [What the program asks the database, and what it asks the API](#1-what-the-program-asks-the-database-and-what-it-asks-the-api)
2. [Step 1: one trip per question](#2-step-1-one-trip-per-question)
3. [Step 2: no repeated work](#3-step-2-no-repeated-work)
4. [Step 3: X-rays in the background](#4-step-3-x-rays-in-the-background)
5. [Tests and measuring](#5-tests-and-measuring)
6. [Proposal: the way to the API](#6-proposal-the-way-to-the-api)
7. [Proposal: a precompiled program](#7-proposal-a-precompiled-program)

## 1. What the program asks the database, and what it asks the API

A **trip** is one question and its answer over the network. Nothing can go on before the answer is there, so ten questions one after the
other wait ten times, however small they are. On a cabled network one trip takes about 0.3 ms, on Wi-Fi about 3 ms, to another building
10 ms or more.

| | Asked of | Why |
|---|---|---|
| **Saves** of the areas that go through the OpenPMS API (claims, recalls, statements, e-mail and the others that a release switches on) | the API, which asks the database itself | one writer per table; the API checks the permission and writes the log |
| **Everything the program reads** to show a window: the schedule, the Chart, the Account, Edit Appointment, the list of images, the lists kept in memory (definitions, codes, providers), the signals of other computers | the database, directly | the reads of the API are designed and not built ([api-reads.md](api-reads.md)) |
| Saves of areas not switched on yet | the database, directly | they move with their area |

So "fewer trips to the database" is about what the program reads itself, which is nearly every wait staff notice today: opening Edit
Appointment asked the database 34 to 39 questions, the Chart of a patient 48. **The reads stay direct** until an area's reads move to
the API ([api-reads.md](api-reads.md): one call for one screen). Steps 1 and 2 help until then, and step 2 afterwards too: a question that is not asked needs no answer from the API either, and the
places that ask forty questions in a row are the ones that need one operation "everything this window shows".

## 2. Step 1: one trip per question

**Now.** The driver (MySqlConnector) keeps connections open and hands them out again (a pool). Before each use it sends the server a reset, so
that a new user of the connection finds nothing of the last one. The program takes a connection for every single question, so **every question
costs two trips**: the reset, then the question.

**Change.** A question that cannot leave anything behind in its connection goes over a connection that is not reset. Everything else keeps the
reset, exactly as today. The two never meet, because the driver keeps them in two pools:

- **the plain pool** (`ConnectionReset=False`): only commands of `DataConnection` whose text `SessionSql.IsPlain` accepts;
- **the pool with the reset**, as now: every other command, and every connection the program opens itself (`DbConnectionSecurity.NewMySqlConnection`).

`SessionSql.IsPlain` is a list of what is allowed, not of what is forbidden. It reads the text outside quotes and comments and accepts it when
every statement starts with SELECT, INSERT, UPDATE, DELETE, REPLACE, SHOW or WITH and has none of: a user variable (`@x`, unless it is a
parameter of the command), `GET_LOCK` and its relatives, `LAST_INSERT_ID`, `FOUND_ROWS`, `ROW_COUNT`, `LASTVAL`, `SHOW WARNINGS` or `ERRORS`, or
a comment the server executes (`/*!`). A text it cannot read to the end (an open quote) is not plain. A wrong "no" costs one trip, as today.

What is left in a session today, and what happens to it:

| | Where | With this step |
|---|---|---|
| `SET SESSION sql_mode` | `DatabaseMaintenances` (in code that is commented out) | not plain |
| `SET SESSION sql_log_bin=0; …; =1` | `MiscData.DisableBinaryLoggingForCommand`: after an error the second SET does not run | not plain: the reset puts it back, also after an error |
| `SET group_concat_max_len` | `Schedules.GetPeriodSchedule` (a command of its own, so the reset has undone it before the query it was for: it never worked), `DatabaseMaintenances` (in one text with its query) | not plain; step 2 took the first one away |
| User variables (`SET @pos=0`, `@row:=`) | reports, letters, `LargeTableHelper`, `Procedures`, `FeeScheds`, `FormXChargeReconcile` | not plain |
| `SET STATEMENT … FOR` | the fork's migration steps: holds for its one statement only | not plain |
| Temporary tables | none in the program; a User Query may make them | CREATE and DROP are not plain: a query run twice does not find its own table |
| `GET_LOCK` | `EhrLabs.SaveWindow`, `ImagingDeviceSettings.Save` | connections of their own, with the reset; released in a `finally`, and by the reset |
| Transactions | `Documents.MoveToPatient` | a connection of its own, with the reset; an open one is rolled back when it is disposed |
| `LOCK TABLES`, `SET TRANSACTION`, `autocommit`, `PREPARE`, `HANDLER`, `USE` | none | not plain |
| `LAST_INSERT_ID` | none: the new key comes with the answer of the INSERT (`LastInsertedId`) | the function is not plain |
| `SET NAMES`, the time zone | the driver's only, when a connection is opened; the program sets neither | unchanged |
| A statement over several texts that needs one connection | none: each question took its own connection already | unchanged |

**Three things the reset did besides**, and what does them now:

1. **It noticed a dead connection** (the server restarted, a network was gone) and the driver took a new one unseen. For a plain connection that
   was idle for a second or longer the program asks first (`Ping`, one trip); a dead one is dropped with its whole pool, and a new one opened. Questions
   that follow each other, which is what makes a window slow, pay nothing. A server that goes away between two questions in the same second is
   met as one that goes away during a question: the Connection Lost window.
2. **It took over the server's settings that somebody changed meanwhile** (`SET GLOBAL`). The program's own (`MiscData.SetSqlMode`, `max_allowed_packet`)
   empty the plain pool. Another computer's change reaches a plain connection when it is five minutes old at the latest, because plain connections
   live no longer (`ConnectionLifeTime=300`); a new one costs about five trips.
3. **It ended what a command that failed half way left.** A plain command leaves nothing. A connection that broke is closed by the driver, as before.

**A write is never sent twice.** The question whether a connection is alive comes before the command, never after it. When the connection breaks during an INSERT or
UPDATE, nobody knows whether the server did it, so the error reaches the window, as before; neither the driver nor `PlainConnections` sends it again
(test `AWriteWhoseAnswerNeverCame_IsNotSentAgain`).

**Where it holds.** The choice is in `DataConnection`, so it is the same for all who use it:

- **the program directly on the database, and the Central Manager** (each database it opens has its own two pools);
- **the Middle Tier's server**: its questions go through the same `DataConnection`; a client of the Middle Tier has no database connection;
- **the reporting server and the read-only server**: their connection strings get the same treatment; the login, the certificate check and the rule for
  connections over the network do not change, because only the driver's string gets the two options;
- **not**: User Query's cancellable connection (outside any pool), the report engine's, the document viewer's and the updater's own connections. They keep the reset;
- the OpenPMS API has its own connections, which this does not touch.

Two pools alone would keep one or two connections more open per computer. With step 3 a workstation holds fewer than before, 5 instead of 12 to 14 at its peak, because small pictures no longer
load on a thread each ([SPEED.md](../port-notes/SPEED.md#after-steps-2-and-3)); the driver closes what is idle after three minutes.

## 3. Step 2: no repeated work

What staff see stays the same, also when another computer changed something meanwhile. Each row of the measurements:

| Row | Now | Change | Why nothing gets old |
|---|---|---|---|
| 2 | Closing Edit Appointment without saving loads the whole schedule again (19 questions) | It is loaded again when the window saved, or when this program wrote anything while it was open (`ProgramWrites`: a count of the writing commands and API calls; an added procedure, a lab case, a commlog all count) | another computer's change comes with its signal, as with no window open: the timer goes on behind the window. When signals are not followed (no interval set, held back while the computer is idle, given up after an error), or none are sent for a day shown (before today, or after the days of the setting "auto refresh range"), it loads as before. Through the Middle Tier the count is not known, so it loads as today. The blocking window's `HasProcsChangedAndCancel`, which nothing set any more, gets the same rule |
| 3 | Opening it reads the appointment three times, the note of each procedure with a question of its own, and a whole day's schedule query set for one amount | one read, handed on; one question for the notes of all procedures; the patient portion from the same code with the one appointment | same moment, fewer questions |
| 4 | A patient in Images: the list of images is filled twice, and each picture's row read again by itself | filled once; the rows of all pictures in one question | the list is read when the patient is chosen, as now |
| 7 | At the start: the version state is read five times, the server's version twice | the version state is read once more only after something could have changed it (a conversion, a window that waited for somebody) | the checks that follow each other at once share one answer. Not changed: some lists kept in memory are read once before the log-on and again after it, because the log-on window can wait for hours |
| 8 | At every start: "are indexes of a restored backup switched off?", a question that opens every table (0.4 to 0.6 s after the server started) | asked in the background after the window shows; only when it finds one does the known progress window come | same check, same repair. A silent update, and a start that has steps of a new version to run, keep it in its place |
| 10 | Three queries make a table on the server's disk (a text column in a UNION, GROUP BY or GROUP_CONCAT) | coverage and adjustments: the server puts the keys together, not the whole rows; schedules: one row for each operatory, put together here | the same rows in the same order; a test compares them with the old queries on data with ties, empty and double values |

## 4. Step 3: X-rays in the background

**Now.** A mount of 18 X-rays reads, unpacks and adjusts one after the other on the window's own thread, which stands still for half a second to a
second. The small pictures of the list are loaded in the background, all at once and without an end: those of the last patient go on after the patient
was changed.

**Change.** One class (`PictureLoader`, without a window, so it can be tested) loads pictures on background threads and hands each over on
the window's thread:

- **Several at once, not all:** as many as the computer has processor cores, at most four, for each place that loads (the image or mount, the list, the Chart's strip). That also
  bounds the memory: a place unpacks at most four pictures at any time.
- **The order on screen** is that of the mount's positions and of the list, never of the loading. The mount appears at once with its frame, texts and
  drawings; each picture appears in its place when it is ready. Position numbers show on empty places only, not on one whose picture is coming.
- **Another patient, another image, a closed window:** each load belongs to what was chosen when it began. A new choice cancels it; a picture that
  comes afterwards is thrown away, never shown. The check is made on the window's thread, where the choice is made, so there is no gap between the two.
- **A broken or missing file** stops no other. The message "Files not found for mount" comes once, after the last picture, with the same positions and reasons.
- **Capture into a mount while it loads:** a loaded picture goes to the place that holds its document, and only if that place has no picture yet. So a
  new X-ray is never covered by an older one, and moving or adding a place meanwhile does no harm. Which places are free is known from the database at once,
  not from the pictures.
- **Buttons and menus that work on a picture** (Print, Export, Copy, Delete, drawing, brightness) wait until the last one is there: grey for that moment, and the small picture of the
  mount is made then. Pan, zoom and choosing something else work at once.
- **One large image** loads the same way: the window is there at once, the image comes into it. Its file can be deleted or replaced meanwhile.
- **Memory and disposal:** each picture has one owner, the loader until it is handed over, then the window; a cancelled one is disposed by the loader.
- **The Chart's strip of small pictures** and the list in Images use the same loader. The strip shows its entries at once.
- Cloud storage keeps its progress window, as now.

Nothing on the window's thread waits for a picture: no `.Result`, no `.Wait()`.

## 5. Tests and measuring

| Step | Tests |
|---|---|
| 1 | `SessionSql`: every row of section 2's table, quotes, comments, parameters. On the database: one trip for a plain question, counted; a variable, a temporary table, `sql_log_bin` and `group_concat_max_len` set by one command, also one that failed, are not there for the next; the server's `KILL` of idle connections is not noticed; `SET GLOBAL` reaches the next question. `SessionSqlScanTests` searches the source for SQL that changes a session and compares it with the list above: a new place fails until it is looked at |
| 2 | each row: the count of questions, and the same result as before after another computer's change |
| 3 | `PictureLoader`: order, cancel, broken file, at most four at once, disposal. In the module: change of patient while loading, capture while loading |

Before and after each step the opt-in `PerfTests` count the trips and measure each click with 0, 0.3, 3 and 10 ms added per trip
([testing.md](../develop/testing.md)). The figures go into the [port note](../port-notes/SPEED.md).

## 6. Proposal: the way to the API

Not built. Measured on 2026-12-26 with synthetic data: the program's own client, TLS 1.3 with both certificates, against the stand-in API of the tests, with
a network's trip added (`ApiLatencyTests`).

| | Trips | Added 0 ms | 0.3 ms | 3 ms | 10 ms |
|---|---|---|---|---|---|
| Sign-in: a new connection and the session | 4 | 27 ms | 29 ms | 22 ms | 47 ms |
| One call on the open connection | 1 | 1.7 ms | 1.1 ms | 3.7 ms | 14 ms |
| One save: a read of the record's version, then the write | 2 | 1.3 ms | 2.4 ms | 7.5 ms | 23 ms |

(The computer was busy with other work; the differences below 5 ms are not exact. The real API's own work and its questions to the database are not in them.)

What is good already: connections are kept open and used again (for an hour without use since [READS-G](../port-notes/READS-G.md#g2-what-an-answer-says-of-itself), two minutes before), one save is one operation, and a
call never costs more than its one trip.

What could be better, by its worth:

1. **Save without reading first.** Nearly every save asks for the record's version (ETag) and then sends the change: two trips, 97 places in the client. If the
   API accepted the version the window was opened with, one would do. It comes by itself when the windows read through the API; until then the
   API could take the values the window loaded in place of the ETag and compare them itself, as the program does now. The specification decides.
2. **One call for several.** The files of a series of captures (one call each, then one for the series), the enhancement of all images of a mount (one each) and lab cases
   attached together (one each) could each be one operation.
3. **Not on the window's thread.** The saves of a window's OK wait on the window's own thread: over a slow line, or while the API does long work, the program stands
   still. The transport is ready for a background thread; a window would show that it is saving. This needs a design of its own, since staff must
   not go on typing in what is being saved.
4. **Keep the connection longer than two idle minutes.** Done in the program ([READS-G](../port-notes/READS-G.md#g2-what-an-answer-says-of-itself)); the server must keep it as long. It saves three trips and
   the TLS handshake, about 20 ms, on the first save after a pause. Small.
5. **The reads** ([api-reads.md](api-reads.md)): one operation per screen, never one per question. The Chart's 48 questions sent as 48 calls
   would be slower than today: a call costs about 1 ms more than a question to the database, whatever the network.

## 7. Proposal: a precompiled program

Not decided, not built. .NET compiles each method when it is first used; the program could be shipped precompiled (ReadyToRun), as .NET's own libraries are.
Measured on a Debug build, two runs, on a busy computer, so only the size of the effect counts:

| | Now | Precompiled |
|---|---|---|
| Methods compiled at the start | 9,100 to 10,700 | 4,900 to 6,000 |
| Time spent compiling, all threads | 2.8 to 3.5 s | 1.7 to 2.2 s |
| From start to the first window | 5.1 to 9.9 s | 3.7 to 7.5 s |
| Size of the 70 files | 84 MB | 182 MB |

The first use of each window gets faster too; afterwards there is no difference.

**Measured on a Release build, 2026-12-30: no clear gain, so it isn't built in.** Four rounds, in turns, of the program as it is built, of a release whose own 14 largest files were precompiled
(55 MB became 120 MB, about 33 MB more in each update), and of the program with all 70 files precompiled. Medians; the 14 steps are patients, days, an appointment, and every module but Manage:

| | Now | Own 14 files | All 70 files |
|---|---|---|---|
| Start: methods compiled | 9,800 | 8,100 | 4,800 |
| Start: time spent compiling, all threads | 3.6 s | 2.8 s | 1.9 s |
| Start: processor time | 6.8 s | 6.6 s | 5.7 s |
| First use of the 14 steps together: processor time | 7.8 s | 6.5 s | 7.2 s |
| Second use of the 14 steps together: processor time | 5.1 s | 4.8 s | 5.4 s |

The time from the start to the first window says nothing here: other work ran on the computer, and the same program took between 4.1 and 12.2 s. Even by the processor's time the own files save
0.2 s at the start and 0.1 s at the first use of a window, once a day. A start right after Windows itself has started was not measured. To take it up again, measure on a quiet computer first
(`PerfRuntimeTests`, with `OPMS_PERF_OTHER` naming the other program folder).
