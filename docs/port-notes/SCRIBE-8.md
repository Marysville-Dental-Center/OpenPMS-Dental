# Port note: SCRIBE-8, recorded visits

Design: [scribe-orders-documents-visits.md](../specs/scribe-orders-documents-visits.md), section 3, and [scribing.md](../specs/scribing.md), sections 9 and 10.
Built on [SCRIBE-1](SCRIBE-1.md) (recorder, outbox, folder, jobs) and [SCRIBE-3](SCRIBE-3.md) (drafts). A feature of the fork's own (no Open Dental
code). How-to: [record a visit](../how-to/record-a-visit.md). Specification: OpenPMS-Dental-API 64ebad2, `openapi/speech.yaml`: `listSpeechConsents`, `recordSpeechConsent`, jobs of kind `Ambient`, drafts of kind
`AmbientNote`, the settings `Speech.Ambient.*`; from 7ab4cfd also `Speech.Ambient.AgreeSeconds` and `Speech.Ambient.OtherPatientSeconds`, whose defaults are used
with an older API.

## SCRIBE-8a: the part that needs no window

**Status: built.** In `OpenPmsDentalBusiness/Api/Speech/Visits/`:

| Part | Where |
|---|---|
| The practice's settings, and whether Record Visit is shown (`SpeechSetup.Visits`) | `VisitSettings` |
| The patient's answer in force; recording one; the consent line of Medical | `VisitConsents`, `VisitConsent` |
| What must be so before a visit is recorded, and which change of its appointment ends it | `VisitRules`, `VisitAppointment` |
| One recorded visit from Record Visit to its job: states, texts, buttons, every end | `VisitRecordingFlow` (`VisitFlowOptions`) |
| What every window's bar shows | `VisitIndicator` (`VisitRecordingFlow.Indicator`) |
| Recordings not sent; deleting what nobody agreed to | `VisitOutbox`, over `DictationOutbox` |
| The copy of a long file; the steps to its job | `VisitCopier`, `VisitSender` (a `DictationSender`) |
| The note read as untrusted text; its review; the text for the group note | `VisitNoteReader`, `VisitNoteReview`, `VisitNoteText` |
| What staff read | `VisitTexts` |

Shared classes changed, dictation's behaviour as it was: `DictationSender` can be derived from (the copy, the place, the refusals); `DictationUnsent` has
`IsAgreed` and `BytesCopied`, written for visits only; an accept may name the kind `AmbientNote`; `DictationDraftReader`'s checks are shared inside
the assembly.

## The rules, and what keeps them

- **Nobody is recorded who has not agreed.** The settings and the patient's answer are read from the API at each start, never from memory. No
  answer, another patient's answer in the list, or no reply: no recording. After **Agreed** is saved everything is checked again, the answer
  itself too. A decline stands even when the text has changed since; only a new answer ends it.
- **Whoever says no is not recorded, and nothing of them is kept.** The file of IDs says from before the microphone opens that nobody has agreed.
  Until "Did everyone agree?" is answered Yes, each end deletes the recording: No, no answer (2 minutes, besides the time to read the
  announcement), log off, the program closing, the microphone lost, a full disk, the appointment moved, the computer locked or asleep, a window without its bar. What a crash leaves is deleted by
  `VisitOutbox.Tidy`, whoever signs in next; so is a file another program held. `VisitSender` refuses a recording without the Yes, whoever gives it one.
- **A decline that comes later** (the front desk, while it records or before it is sent) deletes the recording everywhere: here, in the dictation
  folder, and the job if there is one. The answer is read every minute while it records, and again before it is copied.
- **It never runs on unnoticed or into another patient's visit:** the bar's data, the limit (warned 5 minutes before), the appointment read every 30
  seconds, the question when another patient is opened, and the end at log off.
- **Codes, teeth, surfaces and numbers never become data:** what leaves the review is `VisitNoteText`, a text and its job's number (a test looks at the types).

## Choices, and where they differ from the design

- **The consent text's version is not among the settings' values:** the API counts it, so it is in the catalog's entries (kind Derived). It is read
  before the text, so an answer to a text changed in between is refused (`consent_text_changed`) and the new text is shown.
- **Needed besides the consent text:** an announcement (it is read aloud every time, and the practice words it), and drafts turned on (without them
  no note could be written, so nobody is recorded for nothing).
- **Nothing is asked when the microphone is lost or the disk is full after the Yes.** A dictation asks whether to send what there is; a
  conversation cannot be said again, so what was recorded is sent and staff are told at what minute it ended.
- **Another patient opened, and nobody answers for a minute: it is paused.** Back at its own patient, Resume goes on. **Keep Recording** holds
  while that patient stays selected, 5 minutes at most (`VisitFlowOptions.OtherPatientKept`); opened again later, it may be their own visit, so it is asked again.
- **Recordings not sent are in a folder of their own** (`%LOCALAPPDATA%\OpenPMS-Dental\Visits`), so that no list of dictations offers one, that of an
  earlier version of the program included. The days kept are dictation's.
- **The copy starts when the recording is over.** It goes through one buffer of 1 MB, is put on the folder's disk every 16 MB and noted, and goes on
  from there after a failure; a copy that went on is read back whole and compared before it counts. One that is not the recording's
  beginning is made anew. What could not be sent is tried again each minute.
- **A provider hidden since the visit began** is left out of the job instead of asked about.
- **Stop and delete** at any time after the Yes. While the API does not answer, the recording is deleted now and its job later (`Tidy`),
  also a job it became just as it was thrown away (`VisitOutbox.DiscardJob`, noted before the API is asked).
- **The note's sections** are ticked one by one, or together where nothing in them is marked; one with a sentence not found in the conversation
  asks when it is ticked. Changing a section takes its tick away, and the marks of the sentences changed; the others are there in the next window too when this one closes
  without its user. A section with no words is not in the note. Questions hold nothing up.
- **A sentence that would read as an auto note's prompt** in the group note is left out, with a line that says so.
- **The job is accepted by the note as it was saved,** as a dictation is (`DictationNoteInserts`, `DictationOutbox.QueueAccept` with the kind `AmbientNote`).

## Which day, and which note

A recording not sent on its day is sent on another one, and its appointment can be moved meanwhile. **The note is of the day the recording began**, never of the day it was sent or
of the appointment's day now:

- The time is the outbox's own (`DictationUnsent.DateTimeCreated`), in the practice's time. It travels in the job's `Place.Keys` as `DateTimeRecorded`, the whole number
  202612210905, since the API's keys are whole numbers (`VisitRecorded`). It is checked as it comes back: one after the job, or a year before it, is not believed. A job without it
  (another client's) is taken as recorded when it was sent.
- The appointment is not asked for the day. When it began, the recording's day was the appointment's (only today's is recorded, and moving it stops the recording); where the two differ later, the
  appointment was moved, and the conversation is still that day's.
- The review's header, Dictations (the place, and Recorded) and the window that offers a recording again show that day.

`VisitRecords.GetNote` then finds the group note, on that day only:

1. What was charted for the recorded appointment. Its group note; with two that take text, staff are told; with none, one is made for a completed procedure before a planned one. A
   locked or signed note keeps its rules (`DictationRecords.GetNoteOfProcedure`).
2. Else what was charted that day for no other appointment of the day: with no appointment, or planned for one of another day.
3. Else a group note with nothing of another appointment attached.
4. What belongs to the patient's other appointment of that day is never taken (`VisitOthers`): **Add to Note** says so and what to do, and offers **Copy Text**. A note made for the visit leaves the
   other appointment's procedures out.

## SCRIBE-8b: the windows

**Status: built.**

| Part | Where |
|---|---|
| The host's duties for a visit; the review and Medical's answer | `DictationHost.Visits.cs`, `DictationHost.VisitNotes.cs`; its seams `DictationHostVisits.cs` |
| The program's own parts, the timer, lock and unlock | `FormOpenDentalVisits.cs`, `VisitRecords` |
| Record Visit | `FormApptEdit.RecordVisit.cs`, `ControlChart.Visits.cs`; the window `FrmVisit` |
| The red bar | `VisitBars` (every window), `VisitBar` (one), `VisitBarPlace` (where) |
| The review | `FrmVisitReview`, `VisitSectionPanel` |
| Medical's consent line; a new answer | `FormMedical.VisitConsent.cs`, `FrmVisitConsent` |
| Setup > Dictation, Practice | `DictationSetupTexts` (the settings' words, what is missing), `FrmDictationSetup` |

### The red bar

- **A window of its own above each window**, on the same screen: no window of the program has room for it inside, so none is asked for any. `VisitBars` works on the windows
  Windows knows of the process, not on a list the program keeps, so WinForms, WPF, blocking, modeless and module windows, the program's message boxes and Windows' own message and file
  windows all have one, opened before or while it records, on every screen at its scale. A window that opens is found by Windows' event, and all are looked at ten times a second.
- **It covers nothing of its window.** A window with no room above it (maximised, snapped, dragged to the top) moves down by the bar's height and gives up as much of its own height
  as would leave the screen at the bottom; it is put back when the recording ends. One that cannot get smaller has the bar in its title bar, clear of Minimize, Maximize and Close.
  A window that was maximised when the recording ended can come back about the bar's height lower when it is next restored; it can be moved as always.
- **It cannot be closed, takes no keyboard and is never turned off** by a blocking window: Stop is one click away behind one too. It is a top-level control and no Form, so nothing
  that closes, counts or lists the program's open forms sees it.
- **Another window of the program can lie over a bar only with a bar of its own above it.** When every window is minimised, or behind another program's, one bar stands on the screen
  itself, above everything; it can be dragged.
- **A window that has been without its bar for a second pauses the recording,** and the other bars and the Record Visit window say which; it goes on by itself once that window has one or is gone.
  A computer that is locked, or asleep, pauses it too, and only Resume goes on. **Before the Yes nothing is paused: it ends and is deleted**, since only the announcement was
  recorded, and that is to be whole on the recording. While the computer is locked or asleep no microphone opens, and one that is just being opened is let go of.
- **A window minimised when it ends** opens again where it was.
- **A window is listened to by `SetWindowSubclass`**, which can be taken away again whatever else listens to that window meanwhile: Windows' own dialogs, themes and screen readers do. `NativeWindow`
  would put Windows' default procedure in the place of theirs, and the window would be dead.
- **Windows' event comes for every control** that is shown, too: only top-level windows count, and all are looked at once in a turn of the message loop.

### Another copy of the program

Open PMS can be open twice on a computer. The copy that records has a named semaphore of the Windows session from before the microphone opens until it is the visit's no more (`VisitComputer`);
Windows frees it when the copy ends, also by a crash. The other copy

- refuses Record Visit, Dictate, voice perio, the exam by voice, the worn buttons and Setup's microphone test, in one plain sentence;
- has the red bar on its own windows (looked at once a second), without buttons: "A visit is being recorded on this computer". Whose visit it is, it does not know.
- **What gets none:** menus, lists, tool tips and calendars that open from a window.

### What could still escape it

- **Another copy of the program** is not asked about another patient it opens, and a window of it with no place for its bar does not pause the recording. A dictation that was under way in it before
  the visit began goes on.
- A window of **another process** (a web page in the browser, a vendor's helper, a print window of Windows itself) is not the program's; the bar of the program's window behind it, or the
  one on the screen, is what shows.
- While the program is **busy** (a long report), its bars stay as they are painted, but a progress window opened then has none, and Pause and Stop answer when it is done.
- A list or menu that opens upwards can lie over a bar for as long as it is open.
- A progress window of another thread that opens at the very top of the screen gets its bar a tenth of a second later, once its thread has moved it down.

### Choices, and where they differ from the design

- **The review is a window of its own,** not the Dictation window grown: five texts, each with its tick, need another layout, and the Dictation window's every state is about one text. It
  shares the marks, and the job's waiting and failures, with it.
- **Record Visit in the Chart is on the Print button's menu,** the toolbar's menu where Visit Summary is, looked up as it opens. Its first home is Edit Appointment.
- **The two waits** are the practice's settings; until the API has them, 120 and 60 seconds.
- **Stop on the bar before "Did everyone agree?" is answered** is a No: the recording is deleted.
- **Review Note behind a blocking window** (Edit Appointment, from which it was recorded) says which window to finish, since it would change the program's patient under it; the window stays,
  to press it again. Opening a visit from Dictations asks the same.
- **Medical's Record a New Answer can be closed while the answer is saved:** Medical says "saving the answer", then shows the new one, or that it was not saved.
- **A recording that could not be sent** makes room for the next visit and is offered again after it.
- **Copy Text** is not offered for a visit in Dictations: what was said leaves only as a reviewed note. In the review it is there where a visit has nothing charted, so no group note can be made.
- **The settings' names** in Setup are the program's words ("Record visits"), whatever the API's catalog calls them.
- **Edit Setting takes long texts** (over 200 characters, with line breaks) in a box of several lines, for the consent text and the announcement: it held 200 characters in one line before.
- **`VisitRecordingFlow` learned** to be paused while it is not seen (`SetNotShown`), and says how long its two questions still wait.

### What the host does

- `FormOpenDentalVisits.cs` hears of the lock (`SessionSwitch`) and of sleep (`PowerModeChanged`); waking up counts as having slept, whatever Windows said before.
- One `VisitRecordingFlow` at a time, held by the host and not by a window: about ten times a second it is ticked and told the patient the program shows (`TickVisit`); it reads the
  appointment on a signal and when Edit Appointment closes, the consent on `speech.consent.recorded`; it ends before the API's session does, at log off and at exit.
- At each sign-in, whoever signs in, and each minute `VisitOutbox.Tidy`, off the UI thread; at sign-in then `Purge` and `GetUnsent`, offered one after another.
- What else uses the microphone (`GetMode`: a note, perio, observations) pauses the visit before its microphone opens and gives it back (`TellVisitOfOthers`), and is refused while the
  visit is being started or its question is open (`GetVisitInTheWay`).
- A visit's job is in the list of dictations too, as "Recorded visit"; its **Open** is the review.
- `VisitOutbox.GetDiscards` is left out of the list of dictations: jobs thrown away that the API did not take yet.
- **Play** is not there for a visit: `DictationFolder.ReadForPlayback` reads at most 30 minutes, whole, into memory.

## Tests

`OpenPmsApiTests`, with the fake API and no window: `VisitConsentTests` (the settings, answers in every order, hostile answers, each check, the question),
`VisitFlowTests` (every end before and after the Yes, a crash at each moment, another patient, other uses of the microphone, the bar, the log and the
files), `VisitSendTests` (90 minutes through a small buffer, a copy cut off, changed or gone, a crash at each step, each refusal, a decline before
and while it is sent), `VisitNoteTests` (hostile notes, the ticks, the text, the accept), `VisitHostTests` (the host's duties with fakes), `VisitComputerTests` (two copies of the program, a crash), `VisitWindowGallery` (each state's
layout and buttons), `VisitNoteWindowTests` (the real Group Note and Medical windows, on a scratch database: sent
on a later day, two appointments in a day). `UiRefreshTests`: `VisitBarsTests` (real windows of every kind
the program has, before, during and after; the screen's edges; an exception in a window; what has no place for a bar; minimised when it ends; Windows' own file window; a window others listen to).

## Gallery

G-SCRIBE-8, at 100% and 150%, fictional patients: the Record Visit window's 40 states, the review's 14, the new answer and Dictations (`VisitWindowGallery`), Edit Appointment, the
Chart's Print menu and Medical before and after, and the red bar on real windows and in each state (`VisitGallery`), both with `OPMS_VISITS_GALLERY` (run each alone); Setup's
Practice tab (`DictationSetupGallery`). Approved by the owner on 2026-12-22 (the pictures shown on the page G-SCRIBE-FINAL).

Changed after the audit: the consent text could not be longer than 200 characters in Edit Setting; Copy Text took Add to Note's place in the review; the hint that the window can be closed was red with
every warning; the bar said "Paused" twice.

## Still to try

A real microphone for an hour; a real consultation, and how much of its note is marked. A computer that goes to sleep while it records. The bar on two screens of different scales. The practice's texts are its own to write, with legal
advice: recording laws differ by state.
