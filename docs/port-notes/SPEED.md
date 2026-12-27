# SPEED: fewer waits for the database, no repeated work, X-rays in the background

Design: [speed.md](../specs/speed.md). The owner chose all three steps on 2026-12-26
([owner-questions.md](../decisions/owner-questions.md#the-settings-new-places-speed-delete-eob-and-the-lists-labels-2026-12-26)).

## Step 1, one trip per question: built

- `DataConnectionBase/SessionSql.cs` decides which commands leave nothing in their session; `PlainConnections.cs` is the second pool, without the reset, and asks a connection that
  waited a second or longer whether it is alive; `DataConnection.OpenCon` chooses for each command. Nothing else takes a plain connection.
- `RunMySqlAction` empties the pools after `SET GLOBAL`; a command that is tried once more after a broken connection drops its pool first, as the reset did.
- The Connection Lost window's event is compared with the program's own connection string. Before, it was compared with the driver's, which has lost its password by then, so a thread
  that waited never heard that another one was connected again and found out by its own try half a second later.
- Tests (`DbConnectionSecurityTests`): `SessionSqlTests` (the rule, and every place in the source whose SQL changes its session: a new one fails until it is looked at) and
  `PlainConnectionTests` (one trip, counted by the relay of `PerfTests`; what each kind of command leaves, also after an error, is never met; killed connections; `SET GLOBAL`;
  a write whose answer never came is not sent again).

## Step 2, no repeated work: built

- `DataConnectionBase/ProgramWrites.cs` counts what this program wrote: commands that changed rows (not the audit trail, the signals or the computer's own row) and saves through the API.
  Edit Appointment closed without saving loads the schedule only when the count went up, when signals are not followed, when a day is shown for which none are sent (`ApptAutoRefreshRange`), or through the Middle Tier
  (`ControlAppt.IsScheduleMaybeOld`).
- A signal that arrives while the window is open is applied at once, beside the schedule and over it: the main window's timer ticks in the blocking window's message loop too, and hands
  the signals to `ControlAppt.ProcessSignals`. Signals that are held back, or given up after an error, count as "maybe old", so the schedule loads when the window closes.
- One read of the appointment for the window (`FormApptEdit(..., appointmentStored)`), one question for all notes (`Procedures.FillNotes`), three questions for the patient's portion
  (`Appointments.GetEstPatientPortion`, with the schedule's own code).
- Images: the list is filled once for each patient, and the rows of its small pictures come with one question.
- Start: the checks that follow each other share the version state; the question about switched off indexes runs after the window shows, except before an update.
- `InsSubs.RefreshForFam`, `Schedules.GetPeriodSchedule` and the schedule's adjustments no longer make the server write a table to its disk (5.3, 4.7 and 4.8 ms before; 0.4 each after,
  on the synthetic practice). `Schedules` no longer sets `group_concat_max_len`, which never reached its query.
- Bugs of Open Dental's found on the way and fixed: the week view took signals of the selected day only; **Cancel** after procedures were changed in the blocking window did not refresh the
  schedule (`HasProcsChangedAndCancel` was never set) nor tell the other computers; of two notes saved in the same second Edit Appointment and the day's list showed either one; a patient
  whose image folder cannot be used showed the last patient's list, and picture, behind the message.
- Not done: some lists kept in memory are read before the log-on and again after it (toolbar buttons, definitions, programs, permissions, preferences): the log-on window can wait for
  hours, and what changed meanwhile must be seen.
- Tests: `FB2Tests/SpeedStep2Tests.cs`, `BPROCTests/ImagesPatientChangeDbTests.cs`.

## Step 3, X-rays in the background: built

- `CodeBase/Utilities/PictureLoader.cs`: loads on background threads, at most four at once, and hands each picture over on the window's thread; a new `Start`, `Cancel` or `Dispose` gives
  up what is on its way and disposes it.
- `ControlImageDisplay`: a mount and a single image load through it (`LoadMountInBackground`, `LoadDocumentInBackground`). `ReadPicture` reads a file without touching the window, and
  `LoadBitmap` uses it too. `IsLoadingPictures`, `RunWhenPicturesLoaded` and `EventPicturesLoaded` are for what needs the pictures: the toolbar, the brightness slider, the unmounted
  bar, the enhance and viewer windows, the mount's small picture.
- A picture goes to the place that holds its document when it arrives, unless that place has one already, so a capture or a move while the mount loads is not undone.
- `ImageStore.OpenImageStream` opens a picture's file so that it can be deleted or replaced while it is unpacked.
- The list in Images and the Chart's strip use the same class. The strip shows its entries at once.
- PDFs, videos and images in cloud storage load as before.
- Known limit: leaving a mount before its last picture is there keeps the mount's previous small picture until the mount is opened next.
- Tests: `ImagingTests/PictureLoaderTests.cs`, `BPROCTests/PicturesInBackgroundDbTests.cs`.

## Before

`PerfTests` ([testing.md](../develop/testing.md)) with synthetic data: a practice of ordinary size, the program (Debug build) and the database on one computer, a relay
between them that counts trips. A trip is one question and its answer; the program takes a new connection from the pool for each, which costs a second trip.

| Click | Questions | Trips |
|---|---|---|
| Start of the program | 112 | 228 |
| Appointments: open the module | 18 | 36 |
| Another day | 17 | 34 |
| A week | 15 | 30 |
| Click an appointment | 5 | 10 |
| Open Edit Appointment | 39 the first time, then 34 | 78, 68 |
| Close it without saving | 19 | 38 |
| Another patient: Family | 28 to 32 | 56 to 64 |
| Another patient: Treatment Plan | 36 to 46 | 72 to 92 |
| Another patient: Chart | 48 | 96 |
| Another patient: Images | 17 | 34 |
| Another patient: Images, 42 pictures without a small picture yet | | 210 |
| Open a mount | 6 | 12 |
| Look for signals, nothing new | 3 | 6 |
| Look for signals, another computer changed an appointment | 15 | 30 |

## After step 1

The same steps with the same questions; only the trips changed.

| Click | Trips before | Trips after |
|---|---|---|
| Start of the program | 228 | 122 |
| Appointments: open the module | 36 | 19 |
| Another day | 34 | 17 |
| Click an appointment | 10 | 5 |
| Open Edit Appointment, the first time and then | 78, 68 | 39, 34 |
| Close it without saving | 38 | 19 to 20 |
| Another patient: Family | 56 to 64 | 28 to 32 |
| Another patient: Treatment Plan | 72 to 92 | 36 to 46 |
| Another patient: Chart | 96 | 48 |
| Another patient: Images | 34 | 17 |
| Images, 42 pictures without a small picture yet | 210 | 120 |
| Open a mount | 12 | 6 |
| Look for signals, nothing new | 6 | 3 |

One or two trips more than questions: a connection that waited a second or longer is asked first whether it is alive. The background tasks of a click may take a new connection,
which costs several.

How long the window stands still, in milliseconds, with time added to every trip (`MeasureLatency`). Both runs were made while the computer did other work too, so single
values are not exact; the difference in the last two columns is well above that, the first is not.

| Click | 0.3 ms added: before, after | 3 ms: before, after | 10 ms: before, after |
|---|---|---|---|
| Another day | 169, 140 | 485, 174 | 501, 312 |
| Open Edit Appointment | 219, 183 | 729, 334 | 965, 517 |
| Close it without saving | 223, 211 | 558, 220 | 661, 444 |
| Another patient: Family | 89, 48 | 307, 197 | 641, 315 |
| Another patient: Treatment Plan | 82, 59 | 304, 229 | 889, 399 |
| Another patient: Chart | 148, 116 | 423, 248 | 1198, 561 |

## After steps 2 and 3

Trips and data received, the clicks that changed; every other click is as after step 1.

| Click | Trips: before, after step 1, 2, 3 | KB: before, after step 1, 2, 3 |
|---|---|---|
| Start of the program | 228, 122, 115, 118 | 803, 791, 787, 788 |
| Open Edit Appointment, the first time | 78, 39, 26, 26 | 148, 144, 125, 125 |
| Open Edit Appointment, then | 68, 34, 21, 21 | 77, 73, 54, 54 |
| Close it without saving | 38, 19 to 20, 1, 1 | 62, 60, 0, 0 |
| Another patient: Images | 34, 17 to 18, 12 to 13, 12 | 23, 21, 18, 18 |
| Open Images, 42 pictures without a small picture yet | 210, 120, 61, 17 | 206, 195, 79, 40 |

- Another computer changed an appointment: 30, 16, 16, 16. The change is read and drawn as before.
- Step 3 asks nothing less; it takes the reading and unpacking of pictures off the window's thread. Its 17 trips for opening Images are not 42 small pictures for less: the list opens
  with every folder open and then closes those the user keeps closed, and what is not shown any more is given up. Before, those pictures were made for nobody. They are made when their
  folder is opened, with one question for each (its adjustments) and one for all.
- The times (`MeasureLatency`) are still to be measured on a quiet computer.

Connections one workstation holds open at the most (`MeasureOpenConnections`: the start, then Images and Appointments quickly after each other): 14 before, 5 after step 3. For 30
workstations at their peak at the same time that is 420 and 150; MariaDB allows 151 unless `max_connections` says otherwise.
