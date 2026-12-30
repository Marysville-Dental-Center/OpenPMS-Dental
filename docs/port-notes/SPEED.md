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

## A page view asks the printer once: built

- A report's window asked the printer four times before it drew anything: three times for the printable area, once for the paper, each about 0.2 s with a printer of this computer. Every page view and every printout
  asked at least three times.
- `CodeBase/Utilities/PrinterReadings.cs` keeps what a printer answered, by its name, while the program runs. `ODprintout` and the zoom of the page views read it there. Whether printing works on the computer
  and has a printer, and which one is the default, are asked of Windows each time; that takes a few milliseconds.
- Only a good answer is kept: a printer that does not answer is asked again each time. It is asked anew to print, and after Printer Setup. A change of the paper made in Windows itself is seen when something is
  printed or when the program starts again.
- The page breaks do not depend on it: a report has pages of 850 by 1100, whatever the printer has.
- In a page view of a report .NET asked the driver for the paper again at each page. Each page now names the paper that was answered before (`ODprintout.KeepPaperInPreview`); printing itself asks as before.
  With Microsoft Print to PDF, in milliseconds, before and after: 1 page 540 and 340, 4 pages 1,320 and 640, 18 pages 4,930 and 1,920, 100 pages 25,530 and 8,590. `BPRINTTests/PreviewPaperTests.cs` compares the
  pages of both ways point by point, at 100% and 150%, upright and sideways, with two sets of margins.
- Tests: `BPRINTTests/PrinterReadingsTests.cs`, with a reader of their own: no printer, one that does not answer, another default printer, one without a printable area; and one with the computer's own printer.

Until the pages of a report are there, on a computer whose default printer makes PDFs:

| Pages | The printer's settings | Drawing | Together, before |
|---|---|---|---|
| 1 | 0.9 s | 0.6 s | 1.6 s |
| 4 | 0.9 s | 1.3 s | 2.2 s |
| 18 | 0.9 s | 3.6 s | 4.4 s |

The settings' part is now there for the first page view after the start alone. The drawing is as before.

## Print Preview shows first: built

- What took the time, by a profile: nothing but questions to the printer's driver, 98% of 3 seconds; drawing the pages takes milliseconds. Before the window showed, the printer was asked whether it can be used, for its
  printable area, its paper (up to eight times for the zoom), its two hard margins, and whether it can draw (FB-4j). 43% was .NET looking for Windows' default printer again at each of these.
- `ODprintout` names the default printer in its document (`NameDefaultPrinter`), so .NET doesn't look for it. That helps every report and everything that is printed too. One that is changed before printing is followed.
- `PrinterL.AskForPreview` asks everything in one round (`AskPrinter`: can it draw, the hard margins, the number of its paper), on another thread, while Print Preview is open already. A network printer that takes long
  doesn't hold the program, and the window can be closed. The document is given to the window after the answer; until then only the area around the pages is drawn (`ODPrintPreviewControl.IsWaiting`).
- The paper that the printer answered before is good only while Windows has the same paper for it; when it was changed, the printer is asked again.
- What was said in a message before the window is said over it now: a printer that can't be used, and no printer that can draw. The window closes then.
- The pages, margins, zoom and the print are as before.
- Tests: `FB2Tests/PreviewOpeningTests.cs`: how often the printer is asked for its sizes, the window that shows while a printer takes long, and margins and paper as .NET says them. `OPMS_PREVIEW_MEASURE` names a file
  for the times.

With Microsoft Print to PDF, the median of six, in milliseconds:

| Print Preview | Window, before | Pages, before | Window | Pages |
|---|---|---|---|---|
| 1 page | 3,530 | 3,480 | 59 | 586 |
| 1 page with a paper of its own | 2,740 | 2,640 | 60 | 536 |
| 5 pages | 6,160 | 6,100 | 69 | 995 |

## Graphic Reports without tabs of their own: built

The default tabs were added one after the other. Each built all those before it again, and the ones by provider and by clinic read all the data again. `DashboardTabCtrl.AddDefaultTabs` builds and reads them once. Tabs that
were saved were always read once. Test: `BPROCTests` `GraphicReports_TheDefaultTabsAreBuiltOnce`; three tabs took 2,890 milliseconds there, now 980.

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

The times are under [How long the window stands still](#how-long-the-window-stands-still).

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

Connections one workstation holds open at the most (`MeasureOpenConnections`: the start, then Images and Appointments quickly after each other): 12 before (14 in an earlier count), 11 after
step 1, 13 after step 2, 5 after step 3 (5 in the earlier count too). Before step 3 each small picture loaded on a thread of its own, so the number depended on how many met. For 30
workstations at their peak at the same time that is 360 to 420 before and 150 now; MariaDB allows 151 unless `max_connections` says otherwise.

## How long the window stands still

In milliseconds, from the click until the window answers again (`MeasureLatency`, Debug build, synthetic data). Every build was measured in two rounds while no other build or test ran on
the computer. One number is the mean of both rounds; where they differ by more than a tenth, both are given. Most of those are short clicks, where 10 to 20 ms are chance.

With 10 ms added to every trip:

| Click | Before | After step 1 | After step 2 | After step 3 |
|---|---|---|---|---|
| Appointments: open the module | 517 | 330 | 326 | 329 |
| Another day | 452 | 275 | 265 | 269 |
| Click an appointment | 114 | 68 | 70 | 66 |
| Open Edit Appointment, the first time | 882 | 517 | 375 | 375 |
| Close it without saving | 553 | 335 | 108 | 108 |
| Another patient: Family | 599 | 313 | 304 | 305 |
| Another patient: Account | 589 | 326 | 331 | 328 |
| Another patient: Treatment Plan | 765 | 400 | 396 | 391 |
| Another patient: Chart | 1058 | 566 | 559 | 563 |
| Images: open the module | 328 | 191 / 174 | 136 | 119 / 158 |
| Another patient: Images | 366 | 202 | 144 | 135 |
| Open a mount | 475 | 414 | 415 | 90 |
| Open a large image | 480 | 433 | 435 | 61 / 80 |
| Open a small image | 178 | 152 | 163 | 72 / 52 |
| **All 28 clicks together** | 14504 | 8584 | 7995 | 7182 |

With 3 ms added to every trip:

| Click | Before | After step 1 | After step 2 | After step 3 |
|---|---|---|---|---|
| Appointments: open the module | 274 | 211 | 202 / 235 | 200 |
| Another day | 234 / 212 | 165 | 176 | 150 / 178 |
| Click an appointment | 54 | 37 / 27 | 37 / 24 | 36 / 29 |
| Open Edit Appointment, the first time | 380 | 264 | 200 / 225 | 207 / 188 |
| Close it without saving | 333 | 220 | 109 | 110 |
| Another patient: Family | 208 | 124 | 111 | 117 |
| Another patient: Account | 228 | 144 | 162 | 151 |
| Another patient: Treatment Plan | 266 | 158 | 140 | 144 |
| Another patient: Chart | 385 | 238 | 221 | 232 |
| Images: open the module | 117 / 132 | 90 | 61 / 72 | 75 / 63 |
| Another patient: Images | 135 | 95 / 84 | 50 / 64 | 66 |
| Open a mount | 400 | 387 | 396 | 30 / 59 |
| Open a large image | 414 | 486 / 427 | 423 | 60 / 53 |
| Open a small image | 107 / 143 | 154 | 105 | 32 / 57 |
| **All 28 clicks together** | 6439 | 4734 | 4295 | 3480 |

With 0.3 ms added to every trip:

| Click | Before | After step 1 | After step 2 | After step 3 |
|---|---|---|---|---|
| Appointments: open the module | 196 | 197 / 178 | 144 / 165 | 166 / 146 |
| Another day | 129 / 150 | 121 / 148 | 127 | 136 / 122 |
| Click an appointment | 37 / 24 | 32 / 11 | 26 / 22 | 25 / 27 |
| Open Edit Appointment, the first time | 185 | 155 | 154 | 144 |
| Close it without saving | 217 | 218 | 111 | 110 |
| Another patient: Family | 81 / 72 | 51 | 25 / 51 | 61 |
| Another patient: Account | 97 / 112 | 106 / 74 | 82 / 93 | 120 / 92 |
| Another patient: Treatment Plan | 76 / 102 | 58 / 83 | 50 / 67 | 48 / 79 |
| Another patient: Chart | 126 | 127 / 107 | 125 | 116 / 132 |
| Images: open the module | 48 / 39 | 58 / 24 | 54 | 44 / 51 |
| Another patient: Images | 42 / 60 | 56 / 40 | 30 / 28 | 32 |
| Open a mount | 365 | 383 | 371 | 28 / 39 |
| Open a large image | 396 | 411 | 387 | 45 |
| Open a small image | 120 / 102 | 136 / 120 | 122 / 140 | 54 / 21 |
| **All 28 clicks together** | 3444 | 3240 | 3016 | 2316 |

- Step 1 counts where the network is slow: with 10 ms a trip the clicks together take 41 % less, with 3 ms 26 %. With 0.3 ms, a good wired network, its gain is within the measurement's chance.
- Step 2 shows in Edit Appointment: closing it without saving takes about half the time or less on every network, because the schedule is not loaded and drawn again.
- Step 3 shows on every network: a mount, a large image and a small one let go of the window after about 20 to 95 ms instead of 100 to 485. The pictures themselves come after that, so this is
  not the time until a picture is seen.
- All three together: 51 % less with 10 ms, 46 % with 3 ms, 33 % with 0.3 ms.
- Most of what is left with 0.3 ms is the program's own work, not the database's trips.
- The time until everything is loaded and drawn was recorded too, but the rounds differ up to several times over, so it shows nothing about the steps and is not given here.
