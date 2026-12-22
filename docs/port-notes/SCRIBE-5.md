# Port note: SCRIBE-5, voice perio charting

Design: [Speaking into the chart](../specs/scribe-structured-entry.md), sections 1, 2, 3, 7 and 8; the whole feature:
[scribing](../specs/scribing.md). This note covers the first part, **the logic without a window**: what is said, already transcribed, to
chart entries. Nothing user-visible yet: the Perio Chart does not use it, so there is no how-to guide or release note.

**The rule everything follows:** a wrong reading on a patient's chart is far worse than one not read. A phrase is entered whole or not at
all, and only when there is exactly one way to read it.

## What was built

`OpenPmsDentalBusiness/Speech/Readers/` (`#nullable enable`, C# 8; no window, database, API, preference or microphone; what is said is in
the answers only, never in a log or an exception):

| File | What it is |
|---|---|
| `SpokenDental.cs` | Words to tokens and numbers; a tooth in each numbering, through `Tooth.IsValidEntry` and `Tooth.Parse` with the numbering passed in; sides and surfaces; `Normalize` |
| `PerioReading.cs` | `PerioSite`, `IPerioPath` (the chart as the reader sees it), `PerioReading` with its ordered `PerioAction`s, the reasons a phrase is not read, `PerioReaderOptions` |
| `PerioGrammar.cs` | Every way the words can be put together |
| `PerioWalk.cs` | One such way walked through the exam without touching it |
| `PerioReader.cs` | Tries them all, enters the one that is left, keeps the state, undo |
| `PhraseCutter.cs` | 16 kHz samples in blocks of any size to `SpokenPhrase`s |
| `PhraseQueue.cs` | One phrase in flight, waiting ones joined, answers in order, losses, the ends |

**How the window uses it:** `PhraseCutter.Add` gives phrases to `PhraseQueue.Add`; the queue's `PhraseHeard` goes to `PerioReader.Read`
with the chart as an `IPerioPath`; the window does the actions in order, each at the site it names, then selects `Position`.
`RecordingStarted` at each new recording. `PositionSet(PhraseCutter.SamplesTaken)` with `PhraseQueue.Separate` whenever the operator clicks,
moves with the keys or types: a phrase begun before that is not entered at the new place. A chart that is not where the reader left it,
without `PositionSet`, is not trusted. `tests/SpeechReaderTests/GridPath.cs` answers `IPerioPath` from the real `ContrPerio`.

## The grammar as built

A phrase is one or more of these, in any order. *Side* is facial, buccal, labial or "buckle"; lingual or palatal. *N* is a tooth in the
practice's numbering. The teeth in the actions are always 1 to 32.

| Said | Read as |
|---|---|
| Numbers: "three two three", "323", "3-2-3", "3:23", "32 3", "3 to 3", "for 3 for" | Readings from the current site. As many as the side has sites left, or whole sides from its first (3, 6, 9...) |
| "tooth N", "tooth number N", "#N", "go to N", "select N", each with a side, mesial or distal | Goes there, in the probing row. Universal: one number. FDI: "one four", "fourteen". Haderup: "plus four", "four plus". Palmer: "upper right six", "UR6", also without "tooth" |
| "fourteen facial" | The same, for a number from 10 on, with its side, not right after readings |
| "two fourteen facial", "to 14 facial" | "Two", "to" and "too" for "tooth": only with a side |
| A side alone | The other side of the current tooth. Right after readings in the same breath, of the tooth just read |
| "bleeding", "suppuration", "plaque", "calculus", with "mark" or "and" before it | On the last reading; again, takes it off |
| The same with mesial, distal, facial or lingual | There, on the tooth just read, else the current one; facial and lingual are the middle site |
| "recession 2 2 1", "gingival margin", "MGJ", "furcation", with a side before the numbers | That row of the tooth just read, else the current one; the position stays in probing. "Plus two" is above the CEJ |
| "furcation two buccal", "recession 3 mesial" | One number and its place |
| "mobility one" | The tooth's mobility (0 to 3; furcation 0 to 4) |
| A row alone; "probing" | Goes to that row and stays until "probing" |
| "skip", "missing", "skip this tooth", "skip tooth N" | Skips it; the current one moves on |
| "next tooth" | The next side on the path |
| Whole phrases only: "undo", "back", "backspace", "delete", "left", "right", "resume path", "triplets", "check triplets", "uncheck triplets", the exam and feedback commands, "start listening" | The command. "Undo" takes back the last phrase as a whole, and goes back to where it was said. "Back" goes to the first site of the side, or from there of the side before |
| At the end of a phrase or alone: "stop", "stop listening", "repeat" | The command |

**Numbers.** A digit is a reading; "10" to "19" written so are one number, never two; "32" is 3 and 2; three digits or more are single
digits. "Twenty one" is always 21. A reading over 19 is not entered; one over 9 is marked `IsHigh`, to be said back.

**After a loss** (a phrase lost, without words, not understood, or not entered for any reason) the position is not known. Then:

- nothing is entered but what names its tooth **and its side**, because the lost phrase may have been "lingual". "Tooth fourteen" alone is
  taken, and then waits for the side (`PerioTrust.SideUnknown`);
- the lost phrase may have been "skip". Unless all that was heard is known to be something else, the chart does not go on by itself to a
  tooth not yet read or named, or past one whose skipping may have been undone (`PerioTrust.ToothDoubted`): the operator names it.
  `SkippedTeethConfirmed` ends that, and `IsSkipDoubtedAfterLoss` turns it off;
- "undo" is not done until a tooth is named again, and never goes back past the loss.

**Joined phrases** (`IsJoined`): words side by side may belong to two phrases, so "bleeding lingual", "skip tooth 5" and a row with its
numbers are not read, a side after readings neither, and "undo" does not take back a joined phrase.

## Decisions made while building

- **What is ambiguous is not read** (each is a line of `PerioReaderTests.NotRead`): "tooth twenty one two three" (20 and 1 2 3, or 21 and 2
  3); "to 23", "two 23", "2 23" and, in FDI, "to 2 3" ("tooth 23", or 2 2 3); "to 14" without its side; "two twelve"; "12 3"; "101112";
  "7 facial"; a flag with a side and then readings; three recession numbers and then a side; "plus two two one"; numbers after a row's own.
- **A side, or "next tooth", said alone after readings** is not read: the chart has already gone on, so it may mean the tooth just read or
  the one after.
- **A row named again** while working along a row, or for the site it was just entered at, is not read: a correction, or the next tooth?
- **A tooth named with readings while another row is in force** needs the row ("tooth 14 facial probing 323").
- **A tooth the chart skips** cannot be named; one with readings cannot be skipped by voice. An implant is the chart's own setting.
- **A count that is not right ends the trust**, like any phrase not read: whoever does not see the notice goes on with the next tooth.
- **"Attached gingiva" is not entered:** the chart calculates it from MGJ and probing. The design named it as a row and was corrected.
- **No words are skipped** ("um", "please", "millimeters", "and" between numbers). "Oh" is not zero.
- **Quadrants, sextants and millimetres** of the general normalising are left to the observations reader (SCRIBE-2), which needs them.

## Against today's voice commands

`VoiceCommandTests` reads every phrase of `VoiceCommandList` and checks what it does. What differs from `FormPerioVoice`:

| Today | Now |
|---|---|
| One or two numbers are entered from the selected cell | Entered when that many sites are left on the side; else refused, understood as a side not whole. `IsWholeSideRequired=false` enters any count, as today |
| "Bleeding" marks the last reading | The same (the design says the last three: `IsFlagOnLastThree`). With Triplets on, the three just entered; today it marks the next tooth's three |
| "Bleeding lingual" while probing facials looks for the last tooth with readings from the current one along the *lingual*, which can be another tooth than the one just read | The tooth just read |
| Teeth are Universal numbers, whatever the practice's numbering | The practice's numbering |
| "Go to tooth" goes to the left cell on a facial, which on the lower teeth with Facials First is the last of its path | The first site of the path |
| "Skip tooth" asks first | It does not; "undo" takes it back |
| "Plus one" outside the gingival margin row is a 1 | Not read |

## Measuring transcripts

`PerioTranscriptTests.Transcripts` is skipped unless `OPMS_CHARTING_TRANSCRIPTS` names a folder. It reads each `*.tsv` file there as one
exam and prints the readings right, wrong and not read, never the words. **Wrong** is the figure that matters. Synthetic exams only.

```
# numbering: Universal          (or FDI, Haderup, Palmer; the default is Universal)
# sequence: MaxillaryFirst      (or FacialsFirst)
# missing: 1 16                 (Universal numbers)
Tooth two facial, three two three.<TAB>2F 3 2 3
434<TAB>3F 4 3 4
(lost)<TAB>4F 3 2 3
tooth 6 facial 323 recession 221<TAB>6F 3 2 3; GingMargin 6F 2 2 1
```

A line is a phrase as transcribed, a tab, and what the speaker meant: the tooth (Universal), F or L, and the values in the order of the
exam's path (x for none), after a row's name (`GingMargin`, `MGJ`, `Furcation`, `Mobility`) when it is not probing. The exam starts at the
first tooth that is not missing.

## What needs real voices

- **"Tooth fourteen" written as "214".** Then it is a whole side of readings, 2 1 4, and nothing in the text tells. So can "tooth 12" to
  "tooth 32" be. The prompt, and the eye on the marked cells, are what is left; the measure decides whether readings need saying back.
- A digit misheard as another is entered: three digits are three digits.
- **Speech too soft to pass the floor** is a loss nobody is told of. The cutter takes what is doubtful for speech, but the margin (10 dB)
  and the floor's window (3 seconds) are guesses. A steady sound of 3 seconds is the room.
- **Talk with the patient, and noise that comes back without words,** end the trust each time. How often that happens decides whether some
  phrases may be passed over.
- Whether naming each unread tooth after a loss is bearable, or `IsSkipDoubtedAfterLoss` is better off with the window showing the skipped
  teeth for a confirmation.
- The pause of 500 ms, the 200 ms kept, and the timeout of 10 seconds.

## Tests

`tests/SpeechReaderTests` (new; class-level parallel, no database): the tables of `SpokenDentalTests` (every tooth in every form of the four
numberings) and `PerioReaderTests`; `VoiceCommandTests`; `GridPathTests`, which holds the tests' model of a mouth against the real
`ContrPerio` in both sequences with and without skipped teeth; `PerioLossTests`, whole exams in which each phrase, each pair and many at
random are lost or misheard, each number dropped and each two phrases joined, by an operator who never notices: whatever a phrase enters
is what that phrase was said for; `PhraseCutterTests` and `PhraseQueueTests`, on a clock of their own.
