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

- **Edit Procedure shows no Dictate today.** Its note has been read-only since FB-3a (notes are typed in group notes only,
  [fb3-revisions.md](../specs/fb3-revisions.md) 2.2), and Dictate is not shown for a read-only note. The button, its place (under Search) and
  its save and closing are wired, so it shows the day that note can be typed in. For the same reason the worn Note button does not fall back
  to a single completed procedure, and a job for a procedure's own note opens the Chart with Copy Text.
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
- **A note signed by another user** is not opened as Append Note (section 4 says "signed or locked"): appending replaces the signature, and
  that user's note needs Group Note Edit Signed. Its dictation has Copy Text. A note the user signed, and a locked one, open as Append Note.
- **A refusal of a worn button** shows in the Dictation window with Close alone, above a blocking window when there is one.
- **Hold to talk asks Windows whether the button or key is still down,** 30 times a second: the Dictation window opens meanwhile and takes the
  mouse and the keyboard, so the release may never come to the note. Let go before the microphone was open, nothing is recorded. On the
  right-click menu, and with worn buttons ("press on, press off"), Dictate is always pressed twice.
- **The shortcut key works anywhere in the note's window,** and in Progress Notes while a note is typed there.
- **An idle computer asks nothing:** the minute's work stops with the alert poll's limit, so dictation keeps no session alive.
- **In the business layer:** a full disk leaves a whole file, so Send is offered beside Dictate Again; "live phrases still work" is gone from
  the text on the dictation folder until there are live phrases.

## Not in this part

- **A microphone picture on the button:** the icon library has none; the button says Dictate.
- The removal of SCRIBE-0's layer.

## Tests

`OpenPmsApiTests`: `DictationHostTests` (25, the host's rules over the fake API with fake windows, press or hold and privacy included), `DictationNoteWindowTests`
(7, the real Group Note and Append Note windows and the Chart's row over a scratch database: saved, cancelled, taken out, signed, locked),
`DictationWindowGallery` (every state's layout and buttons), `DictationWindowRulesTests`. `UiRefreshTests`: `DictationGallery`, `UiEntryPointTests`.

## Gallery

G-SCRIBE-1C, opt-in `OPMS_DICTATION_GALLERY`, at 100% and 150%: `DictationWindowGallery` (`OpenPmsApiTests`: the Dictation window in 25 states,
Dictations in 3; run it alone) and `DictationGallery` (`UiRefreshTests`: Group Note, Append Note, Edit Procedure, the note's
menu and the main toolbar, each before and after, and Dictate greyed). Awaiting the owner's approval.

Changed after the audit: the state's text larger (read from the chair); "0:42, 6:26 PM" became "Recorded 6:26 PM, 0:42 long"; who spoke stays
shown after sending; no sound is said in red, a copied text no longer is; the toolbar's count, which was not drawn; the empty list's headings.

## Still to try with real devices

The list of [SCRIBE-1b](SCRIBE-1b.md), and: how long the window says "Starting the microphone"; the level bar with a real voice; the tones; where
the window lands on two screens of different scales; a worn button with the program behind another; an OpenPMS API that serves the speech part.
