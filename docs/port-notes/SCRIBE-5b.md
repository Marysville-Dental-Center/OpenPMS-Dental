# Port note: SCRIBE-5b, voice charting in the Perio Chart

Design: [Speaking into the chart](../specs/scribe-structured-entry.md), sections 1, 2, 3 and 8; the worn microphone:
[scribe-1-dictation.md](../specs/scribe-1-dictation.md), section 7. Built on the reader of [SCRIBE-5](SCRIBE-5.md) and the recorder, buttons
and host of [SCRIBE-1b](SCRIBE-1b.md) and [SCRIBE-1c](SCRIBE-1c.md). A feature of the fork's own. How-to:
[chart-perio-by-voice.md](../how-to/chart-perio-by-voice.md). Gallery: G-SCRIBE-5B, approved by the owner on 2026-12-21.

**The rule everything follows:** a wrong reading on a patient's chart is far worse than one not read.

## What was built

| Part | Where |
|---|---|
| `SpeechClient.TranscribePhrase` (`transcribeSpeechPhrase`): once, never tried again; 503 `transcriber_offline` and `transcriber_paused` end the mode, anything else is that phrase lost | `OpenPmsDentalBusiness/Api/Speech/SpeechClient.cs`; `SpeechSetup.HasPhrases` |
| `PerioVoiceSession`: microphone, cutter, queue, reader, chart; start, pause, end, the operator's clicks, buttons in their order. No window. What it shares with the exam by voice ([SCRIBE-2b](SCRIBE-2b.md)) is `LiveVoiceSession` | `PerioVoiceSession.cs`, `PerioVoiceParts.cs`, `LiveVoiceSession.cs` |
| What staff read, and the words phrases are transcribed with (`PerioPrompt`) | `PerioVoiceTexts.cs` |
| The grid as the session uses it (`ContrPerio.VoiceChart`), the marks drawn in it, `OperatorMoved`, `OperatorTyped`, `OptionChosen` | `ContrPerio.Voice.cs` |
| The window: Start Voice Charting in place of Listen, the panel, the exams, the closing | `FormPerio.VoiceCharting.cs`; `PerioVoiceView` (what the panel says), `PerioVoicePanel` (draws it) |
| The microphone, the tones, one recorder at a time, the worn buttons | `DictationHost.Perio.cs`, `DictationHost.Buttons.cs` |
| A recorder that writes no file | `MicrophoneRecorder.CreateLive` |
| "Repeat" said aloud with Windows' own voice | `SpokenReadings.cs` |

The sound of a phrase is in memory only, and what is said is in the panel only: never in a log, an exception or a file.

## How a reading stays where it belongs

- **Each value goes into the cell of the site it names,** found by the exam's layout at that moment, whatever is selected, scrolled or resized. After a
  phrase the chart is read back: when a value, a flag, a skipped tooth or the selected cell is not what it should be, charting stops, the
  places are marked, and the panel says so.
- **A click, a key that moved the cell or changed a value, Triplets, Ging Marg +, the direction, the advance sequence, teeth marked skipped, the exam loaded again** are
  moments: what was said before one is not entered after it. The moment is counted in the microphone's samples plus 100 ms, for what it has not given yet.
- **Only some of them say where the readings go** (`PositionSet`): a click on a cell, the arrow keys, Backspace and Delete, the letters that go to a row. After the others
  (`OptionChanged`) the tooth and side must be said, whatever cell is selected. "3 2 3" has moved the chart to the next tooth, so an option that counted as a
  position made "recession 2 2 1" the next tooth's. Before anything was said or clicked in the exam an option changes nothing: it starts at the first tooth.
- **"Say the tooth and side" stays** until a tooth and side are named, a cell is clicked, or a key moves the cell or changes a value. Ctrl or Shift alone, a flag put on the
  reading before (`b`, `s`, `p`, `c`), a click beside the cells, an option, the exam loaded again and the panel's **Next Tooth** do not end it.
  A flag that makes the chart go on (with Triplets, or at its first cell) is as an option.
- **A value typed** goes on as the keys do, and readings said next go on from there. But a row, a flag, a side or "next tooth" said when the typed value has moved the chart
  to another side is not read, since the tooth just typed may be meant (`ValueTyped`), and "undo" does not take back the phrase before it.
- **The same exam loaded again** (Show previous exams or probing values, Graphical, Save to Images, a double-click on the exam, a change from another computer) went to the first
  tooth, where the next readings would go over what is there. While voice charting is on the cell stays where it was, and the tooth and side are asked
  for in any case. While it is off the window does as it always did.
- **A phrase that goes on across such a moment** is not entered either, and the tooth and side must be said: "okay", click, "3 2 3" in one breath
  would leave the next readings one side too early. This is the session's rule, beside the reader's.
- **Another exam:** a phrase begun before the change is never entered in the other exam, also when it names its tooth. An exam of
  another day that is only selected to be looked at stops the charting. When a phrase lost there may have been "skip", the skipped teeth are asked about once that exam is back.
- **A window or message over the chart:** nothing is entered, and the tooth must be said again.
- **Words that will never be answered** (the window closed by the program, the microphone gone in the middle of a phrase, the transcription computer off) end the trust
  as a lost phrase does, also for the next start.
- **Undo, Back and Next Tooth** wait for what was said before them. "Undo" pressed right after a misspoken phrase takes back that phrase, not the one before.
- **Ging Marg + ticked, or the direction set to Reverse:** readings that rely on it are not guessed at; the panel says what to do.
- **A chart that fails** (the database refuses a skipped tooth, for one) ends the charting with "Voice charting stopped: Open PMS could not enter what was heard", also behind a button,
  the timer and the last words (`LiveVoiceSession.Guard`, which the Chart's exam by voice shares). The skipped teeth shown are those that were saved. `PerioMeasures.SetSkipped` writes only the teeth that differ: it deleted all of
  them and inserted them again, and a failure in between lost the exam's skipped teeth (the table has no transactions). Its other callers get the same teeth; rows that are
  right keep their keys and dates.
- **The prompt come back as text,** as recognizers do on noise, is a phrase without words (`PerioPrompt.IsEcho`), and the prompt holds nothing
  that reads as an entry.
- **The program's own sounds** are not heard: the microphone is closed while "repeat" speaks, and the half second of a tone is let go by.

## Decisions made while building

- **The panel is at the lower left,** under the exam's notes, where the window has room at every size; the chart does not move when charting starts or
  stops. It is over the place of the Plaque Index History, which the window has always hidden. In a larger window its text grows.
- **An exam that is not of today is asked about** before charting starts: Add Today's Exam, or Chart in This Exam. The window opens on the last
  exam, which can be last year's. The worn button adds today's instead (below).
- **It starts at the selected cell when that is empty** or was clicked; on a cell that is filled it asks for the tooth and side.
- **Closing while words are on their way** waits for them, then the window closes by itself; it stays open when they were not entered. When the program closes it
  (another patient selected), it closes at once and a message says that the last words were not entered.
- **A reading over 9** is framed and asked about, not said back: the microphone would hear it, and closing the microphone would miss the next tooth. For the
  same reason entries are not said aloud as they come ("give feedback").
- **After 5 minutes without an entry it pauses,** so that a microphone forgotten in a room does not go on listening and keep the user signed in. The
  minutes are a setting of the computer (below).
- **Bola AI's button** stays in place of the program's own, as today; the worn microphone still works there.

## The owner's answers of 2026-12-21

- **"Add today's exam by itself":** the worn Perio button with no exam of today in the list. The host asks the window whether there is one to add
  (`GetQuestion(canAddExam)`, `IsExamToAdd`), finds the microphone, and only then has it added (`AddTodaysExam`), so a press that finds no
  microphone, or a second press meanwhile, leaves no exam behind. The window adds it with the code of its Add button (`FormPerio.AddExam`: permission,
  provider, skipped teeth, the log entry). Just before, the database is asked for an exam of today: one made on another computer since the list was
  read is shown and charted in, and none is added. The tone `StartedInNewExam` takes the place of the start's, within the half second that is let
  go by; the panel says "Today's exam was added." until something is heard.
- **It still asks** when the user may not add an exam, when a window is over the chart, when an exam of today is in the list but an older one is
  selected, and always on the screen. After **Chart in This Exam** the button goes on in that exam. An older exam the user may not change is read-only: without the
  permission for today either, the panel says so.
- **An exam the database refuses** is said ("Today's exam could not be added."), and what is typed next is saved in the exam that is shown.
- **An exam added and left empty stays.** Staff delete it as any exam.
- **"No beep":** nothing was built. No sound marked a phrase that is not entered; a test now keeps it so (`APhraseNotEntered_MakesNoSound`).
- **"5 minutes", a setting:** `DictationComputerSettings.PerioPauseMinutes` in the computer's `dictation.xml`, 0 (never) to 60, 5 by default and in a file
  saved before; **Setup > Dictation**, This Computer: "Voice charting pauses itself after ... minutes without a reading". Read when charting starts.

## Against today's voice commands

`VoiceCommandTests` reads every phrase of `VoiceCommandList`. All of them work the new way but the feedback commands ("give feedback", "stop giving
feedback" and their like), which answer that "repeat" says the last readings; they stay with this computer's own speech recognition
(`FormPerioVoice.cs`), which is unchanged. It is offered when the transcription computer cannot be used, and is all there is while dictation is off or
the API does not serve live phrases. What a command does differently is listed in [SCRIBE-5](SCRIBE-5.md), "Against today's voice commands".

## Tests

- `tests/SpeechReaderTests`: `PerioVoiceExamTests`, whole exams from the texts of phrases to every cell of the program's own `ContrPerio`, both advance
  sequences, three numberings, missing teeth, losses, clicks, undo, skips, rows and flags; and an exam said faster than its answers. `PerioVoiceTests`, each way
  of getting it wrong, options, keys and failures among them. `GridPathTests` holds `VoiceChart` against the tests' model of a mouth.
- `tests/OpenPmsApiTests/PerioVoiceHostTests`: the operation against the fake API, one recorder at a time, the worn buttons, today's exam added once, the
  tones, the pause's minutes, log off. `DictationSetupTests` and `DictationSetupGallery`: the setting's bounds, default, box and layout.
- `tests/FB2Tests/PerioVoiceWindowTests`: the window on a scratch database: what is saved, other days' exams, exams by voice and by the worn
  button, the closing; each option, the keys, the exam loaded again and a database that refuses, through the window's own controls.
- `tests/FB2Tests/PerioVoiceWindowLossTests`: **the loss proof through the real window.** Someone who never looks at the panel dictates 150 phrases (sides, rows, flags, mobility,
  the other side, "skip", "undo", lost phrases) on two exams of the day, while every option, reload, key without effect, trip to the notes and to the other exam,
  click, typed value and flag comes at random between phrases, in the middle of them and while they are being read. After every phrase each value, flag and skipped tooth is
  compared: what changed is exactly what that phrase was said for, or nothing. Eight exams in each run; `OPMS_PERIO_VOICE_EXAMS` multiplies them. It found the
  "skip" lost as another exam was selected, above.
- `tests/DictationTests`: a live recorder writes no file, however it ends.
- `tests/UiRefreshTests/PerioVoiceGallery` (`OPMS_PERIO_VOICE_GALLERY` names the folder): the pictures.

## What only real voices, microphones and buttons can prove

- What [SCRIBE-5](SCRIBE-5.md) lists: missed digits, "tooth fourteen" as "214", the pause, the noise of suction, talk with the patient.
- That 100 ms covers what a wireless microphone gives late. A microphone that is later could give words said before a click as said after it.
- That the tone's half second is over before the wearer speaks, and that a worn microphone does not hear the tone longer.
- The delay with several rooms, and how often the prompt comes back on noise.
- How long a worn button takes to wake, which decides what "Undo" means to its wearer.
