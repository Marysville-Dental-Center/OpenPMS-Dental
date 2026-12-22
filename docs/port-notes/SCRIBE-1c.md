# Port note: SCRIBE-1c, what staff see when they dictate

Design: [scribe-1-dictation.md](../specs/scribe-1-dictation.md). Built on [SCRIBE-1a](SCRIBE-1.md) (the rules) and [SCRIBE-1b](SCRIBE-1b.md) (the
hardware). A feature of the fork's own (no Open Dental code). How-to: [dictate-a-note.md](../how-to/dictate-a-note.md).

## What was built

| Part | Where |
|---|---|
| `DictationHost`, one per main window, for one sign-in at a time: the setup, the devices, the outbox, the one Dictation window, My dictations' jobs, the worn buttons and tones | `OpenPmsDental/Dictation/DictationHost.cs`, `.Window.cs`, `.Buttons.cs`; what it works with, as seams: `DictationHostParts.cs` |
| Its place in the main window: start and end with the sign-in, the minute, the toolbar's **Dictations (n)**, the windows it opens | `FormOpenDentalDictation.cs`, hooks in `FormOpenDental.cs` |
| The Dictation window and the Dictations window (WPF) | `WpfControlsOD/Frms/Speech/`, beside Setup > Dictation's |
| Where the Dictation window opens | `DictationWindowPlace` (rules only) |
| A note box with its Dictate button, for WinForms windows | `DictationNoteBox`, one line in the load of Group Note, Append Note and Edit Procedure, one each in their save and closing |
| Dictate for a group note typed in its row | `ControlChart.Dictation.cs`, hooks in `ControlChart.NoteInRow.cs` |
| Press to start and stop, or hold to talk, for the button and the shortcut key | `DictationHold` |
| What it reads of the database | `DictationRecords` behind `IDictationRecords` |

**With Setup > Dictation** ([SCRIBE-1d](SCRIBE-1d.md)): the host reads this computer's microphone, key and tones (`DictationComputerSettings`) and
the user's press or hold with the rest of the setup. It opens Setup through `DictationHost.RunSetup`, with its one button source
(`ButtonSource`) and `ReadSetupAgain`. While Setup is open no press starts, ends or pauses anything, and which devices are listened to is
Setup's; after it the practice's are listened to again.

## Choices, and where they differ from the design

- **Edit Procedure's Dictate goes into the visit's group note** (owner, 2026-12-21, "go with the recommendation"). Its own note has been read-only
  since FB-3a (notes are typed in group notes only, [fb3-revisions.md](../specs/fb3-revisions.md) 2.2); where that note can be typed in, Dictate goes into
  it. `IDictationNotePlace.GetProcedure` says it for the window; `DictationRecords.GetNoteOfProcedure` finds the note, `DictationVisitNote.ChooseForProcedure`
  has the rule, `GroupNoteL` (moved out of `ControlChart`) makes one. A made note's own procedure keeps its note when `ProcGroupNoteDoesAggregate` moves the
  others' into the group note, since its window is open with it. A job for a procedure's own note opens the Chart with Copy Text.
- **Dictations, not My dictations:** the window, the toolbar's button and the texts use one name (U7).
- **The count is in the button's text.** The toolbar draws a button's `NotificationText` for drop-down buttons only.
- **Save is held while the text is there and not in the note** ("This text is not in the note yet..."), once the review is on the screen: a note
  saved without the text just dictated is the easiest mistake to make. Closing the Dictation window is enough to go on. A dictation being
  sent or transcribed holds nothing up. Closing the note is held only while it records, or when the text was corrected.
- **Questions are asked in the Dictation window,** not in a box over it: a recording goes on behind them.
- **Cancel asks** once 10 seconds are recorded. Cancel and Throw Away stand alone at the left, away from the default button, and the window's
  buttons are 32 high (the program's are 24), for a gloved hand.
- **Recordings never sent** are offered at the start, one window after another, and are rows of Dictations ("Not sent yet. It is on this
  computer only.") and part of its count until they are sent, so one closed at the start is not forgotten.
- **Another Dictate while a text waits** closes the window; the dictation stays in Dictations. While one records, or its text was corrected, the
  new one is refused with a line that says so.
- **The Dictation window stays usable when a blocking window opens after it** (`KeepEnabled`): a recording has to be stopped from somewhere.
- **A text never goes into another note.** The row of Progress Notes can hold another group note by the time the text comes, so the note is asked
  for by its procedure; when it is closed it is opened again, in its row or as the Group Note window.
- **A signed note opens in the Group Note window,** which asks before a signature is cleared, merges and alerts; Append Note is for locked notes.
  Another user's signed note needs Group Note Edit Signed; without it the dictation has Copy Text.
- **A refusal of a worn button** shows in the Dictation window with Close alone, above a blocking window when there is one.
- **Hold to talk asks Windows whether the button or key is still down,** 30 times a second: the Dictation window opens meanwhile and takes the
  mouse and the keyboard, so the release may never come to the note. Let go before the microphone was open, nothing is recorded. On the
  right-click menu, and with worn buttons ("press on, press off"), Dictate is always pressed twice.
- **The shortcut key works anywhere in the note's window,** and in Progress Notes while a note is typed there.
- **An idle computer asks nothing:** the minute's work stops with the alert poll's limit, so dictation keeps no session alive. Speaking is not
  idle (below).
- **In the business layer:** a full disk leaves a whole file, so Send is offered beside Dictate Again; "live phrases still work" is gone from
  the text on the dictation folder until there are live phrases.

## After the review of all of SCRIBE-1 (2026-12-21)

An independent review found eight faults; each is fixed with a test that failed before.

- **The row's draft:** every way from dictation to a note's window asks the Chart first (`IDictationDesk.PrepareNote`,
  `ControlChart.PrepareNoteWindow`): the row is saved with its questions; the window does not open past a draft that is kept.
- **Activity:** `DictationJobFlow` tells at most every 3 seconds that sound was heard; the main window sets `Security.DateTimeLastActivity`, as a key
  does, and speaking during the log-off warning cancels it, since a gloved hand has no Cancel. The floor is the one of "No sound": a quiet room is above
  it, so an open microphone holds the log-off until the 30-minute limit at most.
- **The sign-in's own session:** `DictationHostParts.FuncSignInSession` gives `ApiConnection.GetSession` with the sign-in's generation; the host makes
  its `SpeechClient` from it at each start. Setup > Dictation's client the same.
- **A recorder that cannot say what it saved** (`WriteFailed` with no length): `DictationJobFlow.LookAtFile` asks the file. `DictationOutbox.DeleteIfNothing`
  replaces the deletes that took the recorder's word. A microphone that is gone at once no longer costs the dictation it was to replace.
- **Corrections:** the window asks; the host keeps them in memory by user and job (`_dictCorrections`) at a forced close, or when the note did not open after
  all, and the window shows them when the dictation is opened again. When Windows shuts down, or the program ends without its windows being
  asked, they are lost: a transcript is never written to this computer's disk. So are those of a dictation closed on another computer, once the
  window is closed.
- **A press answered late:** the window in front and the note are looked at again when the answer comes ("The screen changed meanwhile. Press the
  button again."). A Dictation window that cannot be opened leaves no dictation under way.
- **What was written** is what accepts a job: `DictationNoteBox.Saved` gets the record's note, and in Append Note what of it was never in the box.

## Not in this part

- **A microphone picture on the button:** the icon library has none; the button says Dictate.
- The removal of SCRIBE-0's layer, done after it ([SCRIBE-0](SCRIBE-0.md)).

## Tests

`OpenPmsApiTests`: `DictationHostTests` (25, the host's rules over the fake API with fake windows, press or hold and privacy included), `DictationNoteWindowTests`
(14, the real Group Note, Append Note and Edit Procedure windows and the Chart's row over a scratch database: saved, cancelled, taken out, signed, locked,
typed in the row meanwhile, a group note made and cancelled),
`DictationKeptTests` (what must never be lost or go to another user or note), `DictationProcedureTests` (Dictate in Edit Procedure), `DictationWindowGallery`
(every state's layout and buttons),
`DictationWindowRulesTests`. `UiRefreshTests`: `DictationGallery`, `UiEntryPointTests`.

## Gallery

G-SCRIBE-1C, opt-in `OPMS_DICTATION_GALLERY`, at 100% and 150%: `DictationWindowGallery` (`OpenPmsApiTests`: the Dictation window in 30 states,
Dictations in 3; run it alone) and `DictationGallery` (`UiRefreshTests`: Group Note, Append Note, Edit Procedure, the note's
menu and the main toolbar, each before and after, and Dictate greyed). Approved by the owner on 2026-12-21 (25 states); states 26 to 30, made after the
review above, came later.

Changed after the audit: the state's text larger (read from the chair); "0:42, 6:26 PM" became "Recorded 6:26 PM, 0:42 long"; who spoke stays
shown after sending; no sound is said in red, a copied text no longer is; the toolbar's count, which was not drawn; the empty list's headings.

## Still to try with real devices

The list of [SCRIBE-1b](SCRIBE-1b.md), and: how long the window says "Starting the microphone"; the level bar with a real voice; the tones; where
the window lands on two screens of different scales; a worn button with the program behind another; an OpenPMS API that serves the speech part.
