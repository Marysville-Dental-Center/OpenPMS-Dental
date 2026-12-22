# Port note: SCRIBE-2b, the exam by voice in the Chart

Design: [Speaking into the chart](../specs/scribe-structured-entry.md), sections 1, 2 and 4. Built on the logic of [SCRIBE-2](SCRIBE-2.md), the live phrases of
[SCRIBE-5b](SCRIBE-5b.md) and the host and windows of [SCRIBE-1c](SCRIBE-1c.md) and [SCRIBE-1d](SCRIBE-1d.md). A feature of the fork's own. How-to:
[chart-an-exam-by-voice.md](../how-to/chart-an-exam-by-voice.md), and Words in [set-up-dictation.md](../how-to/set-up-dictation.md). Gallery: G-SCRIBE-2B, waiting for the owner's
approval.

**The rule everything follows:** a wrong item on a patient's chart is far worse than one not read. Nothing is saved before **Add to Chart**, and what waits never
goes to another patient.

## What was built

| Part | Where |
|---|---|
| `LiveVoiceSession`: microphone, cutter, queue, start, pause, end, buttons in their order. Moved out of `PerioVoiceSession`, which keeps perio's own part and works as before | `OpenPmsDentalBusiness/Api/Speech/LiveVoiceSession.cs` |
| `ObservationSession`: the phrases read into one exam; quiet, undo, end. What staff read, and the words phrases are transcribed with | `ObservationSession.cs`, `ObservationTexts.cs` |
| `DictatedExam`: one patient's exam: the reader, the pending list, the recordings read into it | `Speech/Charting/DictatedExam.cs` |
| The lines of the list for any source (`IChartLine`, `IChartLineSource`), and what of them the tooth chart draws (`PendingChart`) | `Speech/Charting/ChartLines.cs` |
| The tab | `OpenPmsDental/Dictation/ChartDictationControl.cs`, `ObservationView.cs`; in the Chart: `ControlChart.Observations.cs` |
| One recorder at a time, the worn button, Dictate the Exam, the log off | `DictationHost.Observations.cs`, `DictationHost.Buttons.cs` |
| Findings into the visit's group note | `DictationVisitNoteWriter.cs` |
| What waits, at half strength on the tooth chart | `SparksToothChart/ToothChartWrapper.Pending.cs` |
| Bridges by material | `WorkWords.cs`, `ConditionGrammar.cs`, `ConditionCodes.cs` |
| Setup > Dictation, **Words**: the matcher, the page, its window | `Speech/Charting/WorkCodeMatcher.cs`, `WorkCodeTable.cs`; `FrmDictationSetup.Words.cs`, `FrmDictationWordEdit` |

The sound of a phrase is in memory only. What is said is on the screen only: never in a log, an exception or a file.

## How a line stays with its patient

- **An exam belongs to one patient** (`DictatedExam.PatNum`), and a session reads into the exam it was started for. It cannot be given another while it is on. An answer
  that comes after the end is dropped.
- **Selecting another patient asks first:** Add to Chart, Throw Away, or Stay with This Patient. The microphone closes before it asks, and the question says when the last words were
  not read. After Add, lines that were not ticked or could not be saved are asked about again.
- **A patient changed without the question** (another program, a message from another workstation): the Chart shows none of the lines and dictates nothing for the
  new patient, and the program asks at once, with **Go Back to That Patient** in place of Stay.
- **A refresh of the module** keeps the list and checks it again: a crown charted on another computer meanwhile is marked and unticked.
- **Another module:** the microphone closes, the words said before are still read, and the lines wait.
- **A log off that cannot ask** forgets the lines. The same user is told what they were at the next log on, once, while the program runs; nothing is on a disk.
- **A recording of the exam** goes into the list of its own patient only, in its Chart, after **Add to List**. Its job is closed once every line of the list is added or removed;
  thrown away, it stays in Dictations.
- **Add to Chart** saves the lines that were ticked when it was pressed and still are, as they were ([SCRIBE-2](SCRIBE-2.md)). A line that ticks itself as the chart is read again
  waits for the next press, and one a person unticked is never ticked again but by a person. When the chart cannot be read a message says so and the lines stay; what was saved,
  and the lines for the note, are told whatever fails after it.
- **A correction or "undo" said of a line that is on the chart by then** changes nothing there. The panel says so at once ("On the chart already: correct it there"), and not "Taken back".

## What waits, on the tooth chart

The tooth chart draws itself twice, as it is and as it would be with what waits, and the screen shows the two mixed half and half: what is on the chart keeps its look, and
what waits is there at half strength in its own shape and colour. A line that has no picture of its own (a finding without a code, a kind of work without one) is a dot at
its tooth. What waits is a second `ToothChartData`, never in the chart's own, so `GetBitmap` (prints, sheets, Images) and the dashboard's picture cannot hold it.
It works on the 3D and the Simple 2D chart. A computer set to the quick live view shows the drawn picture while something waits. Nothing that waits is drawn
while the date slider is on an earlier day.

## Decisions made while building

- **The tab is higher than the others** while it is selected (150 pixels at 100%), as long as Progress Notes keeps 220: it is read from the chair and its list is the work at hand. In a small
  window its content keeps to the width that is seen.
- **Who dictated** is the wearer of the microphone whose button was pressed; else whose microphone it is; else the provider of today's appointment, or the patient's. A choice in the
  tab stays for that patient until a worn button, or a recording, says who it is. Another provider's button is refused while lines wait.
- **The date** of what is added is today, whatever stands in Enter Treatment's date, which is not seen from this tab.
- **Back does what Undo does,** since a list has no place to go back to; **Next Tooth** does nothing here.
- **The last words of a phrase** that may go on wait 4 seconds of quiet, then they are read as they stand. The tab shows them meanwhile.
- **It pauses itself** after the minutes set for voice perio on the computer.
- **"Also mark #19 missing"** is a tick box, never ticked by itself. The tooth is marked after the implant or pontic is saved; if that fails, a message says so.
- **A signed group note is left alone,** since adding to it would clear the signature. Two group notes of today, or none: nothing is guessed. The lines are shown to be copied.
- **A bridge without its material** is always asked, also when the practice has a button named only "Bridge". "Porcelain bridge" is not read: it can mean PFM or ceramic.
- **A bridge's teeth must follow each other,** and a tooth followed by "unit" may be a count ("PFM three | unit bridge"): marked. The tests that cut every sentence at every word found these.
- **A zirconia crown** falls back to a code described as ceramic only as a suggestion to check.
- **Dictate the Exam, Undo:** a transcript is read as said, with its "undo" and "no, ..."; the tab's Undo takes back what was read last.

## Setup > Dictation, Words

`WorkCodeMatcher` compares each kind of work with the descriptions, abbreviations and layman's terms of the practice's own code list. A code fits only when its text names the kind,
its treatment area takes it, and nothing in the text says another material, tooth, arch, dentition, number of surfaces or a different service (repair, recement, temporary, removal).
Exactly one that fits is suggested; several are named and none is. What the practice's AutoCodes and buttons answer is used today and comes first. The product and its tests
hold no code list and no descriptor of one.

**How it is saved:** two settings of the practice in `forksetting` ([fork-settings-table.md](../specs/fork-settings-table.md)), as text:

- `DictationWorkCodes`: `kind|surfaces|teeth|arch|dentition=code`, joined by `;`. Kind is a key of `WorkWords`. Surfaces is 1 to 5, teeth Anterior, Posterior, Premolar or Molar, arch U or L,
  dentition Primary or Permanent; a part left empty is for every case. The entry that says the most wins. At most 4,000 characters; one bad entry and none of them is used.
  Example: `Composite|2|Posterior||Permanent=CODE;Crown||||=CODE;Denture|||U|=CODE;PonticPfm||||=CODE`.
- `DictationFindingCode`: one procedure code, or empty.

The kinds: Amalgam, Composite, GlassIonomer, Filling, Inlay, Onlay, Sealant, Veneer, Crown, CrownPfm, CrownZirconia, CrownCeramic, CrownGold, CrownStainless, RootCanal, Apicoectomy, PostCore,
Post, Buildup, Implant, ImplantCrown, PonticPfm, PonticCeramic, PonticMetal, BridgeRetainerPfm, BridgeRetainerCeramic, BridgeRetainerMetal, Denture, PartialDenture, NightGuard,
BondedRetainer, ScalingRootPlaning.

## For SCRIBE-4 and SCRIBE-6

- **Dictated treatment** ([SCRIBE-4](SCRIBE-4.md)) has its items in the same `ObservationItems` as the exam: `Observations_GetExam().Items.AddDraft(...)` puts them into this list, and the ticks, the tooth
  chart, the questions about leaving and the log off work for them. What the tab still needs for it: in `DictatedExam.ExamLine`, the edits of a planned item (kind, priority, prognosis, units, which
  planned procedure) as `Edits` and `ListChoices`; in `DictatedExam.Save`, the saver with the Chart's `ChartProcStatusUi` and the selected treatment plans; and, after it, the visits' notes and
  prompts that [SCRIBE-4](SCRIBE-4.md) lists. Kind already says Planned and Completed.
- **Lines of another source:** make a class that implements `IChartLineSource` for its patient and gives `IChartLine`s, and hand it to
  `ControlChart.Observations_AddSource`. The list, the ticks, the tooth chart, the questions about leaving, the log off and Add to Chart then work for it. The source's `Save` saves its ticked lines and says what
  went wrong; each line's `AddTo` says what the tooth chart draws of it while it waits.
- **Buttons of one line** are its `ListChoices`: a tick box and up to three buttons, shown under the list while the line is selected. A drop-down (SCRIBE-6) is one more kind of choice there.
- **Dictate Treatment** goes beside Dictate the Exam in `ChartDictationControl`; its job goes through `DictationJobFlow` with a place of its own, as `DictationPlaceKind.Exam`.

## Not built

- **Endodontic measurements** (section 4 of the design): the reader is there (`EndoReader`), nothing in the program uses it yet.
- **Not tried** with a real voice, microphone or transcription computer.

## Tests

- `tests/SpeechReaderTests`: `ObservationSessionTests` (late answers, another patient in the middle of a phrase, lost phrases, words that wait, pause, the computer off, the prompt heard back),
  a list that fails behind a phrase, a button, the timer and the end, `ConditionLossTests.BridgesByMaterial_NothingWrong`, `WorkCodeTableTests` (the matcher and the page on a made-up practice).
- `tests/OpenPmsApiTests`: `ObservationHostTests` (the worn buttons, one recorder at a time with a note and with perio, the exam's job and its list, the log off), `DictationSetupGallery` (Words).
- `tests/FB2Tests/ObservationsTabTests` (scratch database): the real Chart with the tab; the rows compared with those of its own buttons; leaving, refreshing, the note, and what waits in no picture;
  lines that tick themselves, are unticked by hand or corrected after they were added; a database that refuses.
- `tests/ToothChartImageTests/PendingTests`: half strength on the screen of both engines, and nothing in a picture.
- `tests/UiRefreshTests/ObservationsGallery` (opt-in, `OPMS_OBSERVATIONS_GALLERY`): every state at 100% and 150% and in a small window, with a check that nothing is cut or covered. In a session without a
  display WPF draws no 3D, and the pictures show the Simple 2D tooth chart.
