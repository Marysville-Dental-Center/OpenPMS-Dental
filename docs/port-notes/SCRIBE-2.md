# Port note: SCRIBE-2, a spoken exam into tooth-chart items

Design: [Speaking into the chart](../specs/scribe-structured-entry.md), sections 1, 2, 4, 7 and 8, and [scribing](../specs/scribing.md), 7.1 and 8.5. A
feature of the fork's own (no Open Dental code). This note covers the first part (SCRIBE-2a), **the logic without a window**: what is said, already
transcribed, to items, checked, coded and saved. The Chart's Dictation tab, which uses it, is [SCRIBE-2b](SCRIBE-2b.md).

**The rule everything follows:** a wrong item on a patient's chart is far worse than one not read. A sentence is read whole or not at all, and only when
there is exactly one way to read it. What is not understood is given back as said, for a person to enter.

## What was built

| File | What it is |
|---|---|
| `OpenPmsDentalBusiness/Speech/Readers/ConditionsReader.cs` | Live phrases or a whole recording in, items out; what waits, corrections, undo, doubts |
| `.../ConditionGrammar.cs`, `ConditionStatement.cs`, `ConditionWords.cs` | Every way the words of a sentence can be put together; the words with their commas, capitals and places |
| `.../ConditionReading.cs` | `SpokenCondition`, `WordsNotRead`, `ConditionDoubt` and the answer |
| `.../WorkWords.cs` | The kinds of work and the ways they are said. No code and no text of a code set |
| `.../EndoReader.cs` | Working lengths into a line for the note |
| `OpenPmsDentalBusiness/Speech/Charting/WorkCodeChoices.cs` | The practice's saved codes for kinds of work, and its code for findings |
| `.../ConditionCodes.cs` | Kind of work, tooth and surfaces to the practice's own code |
| `.../ObservationItems.cs` | The pending list: checks, marks, ticks, changes by hand |
| `.../ObservationSaver.cs` | The ticked items onto the chart |

`SpokenDental` is shared with perio; it gained `ReadPrimaryLetter`, and `ReadQuadrant` is public.

**How the window uses it** (through `DictatedExam`, [SCRIBE-2b](SCRIBE-2b.md)): `new ObservationItems(patNum, ConditionCodes.Load(), ChartFacts.FromPatientData(Pd))` and `new ConditionsReader(numbering)` for the
patient. Each `PhraseQueue` answer goes to `reader.Read(phraseHeard)`, a recording's text to `ReadTranscript`, and each answer to `items.Apply`. After some
seconds of quiet, and when the mode ends, `Finish()`: the last words of a phrase may wait for what follows (`WordsHeld`, to be shown). The list is
`ListItems` with `GetMarkTexts`, and `ListNotRead`. **Add to Chart** is `new ObservationSaver(provNum, date, numbering).Save(items)`; the window then
refreshes the chart, shows `ListWarnings`, and appends `ListNoteLines` to the visit's note. `HasPending` is what leaving the patient asks about.

## The grammar as built

*Teeth* are in the practice's numbering, permanent and primary: Universal, FDI ("one four", "14"), Haderup ("four plus"), Palmer ("upper right six", and
"upper right six and seven"). Lists ("1, 16, 17 and 32", with or without commas), ranges ("fourteen to sixteen", "14 through 16", "14-16", within one arch),
"all wisdom teeth", "both lower third molars". Primary letters after "tooth" or "teeth", in a list ("A, J, K and T"), or alone as a capital that is no surface and
no word.

| Said | Read as |
|---|---|
| "missing 1, 16 and 17", "nineteen is missing", "missing all lower teeth", "edentulous upper arch", "completely edentulous" | Missing teeth, one item a tooth |
| "[existing] crown on 14", "fourteen has a crown", "14 crown", "on 14 there is a crown", "two crowns on 8 and 9" | Existing work |
| "MO amalgam on 3", "3 MO amalgam", "amalgam on 3, MO", "M.O.D.", "mesial occlusal" | The same with surfaces |
| "root canal and crown on thirty", "root canal, crown on 30" | One item for each kind |
| "bridge 3 to 5 with pontic on 4", "4 is the pontic", "abutments 3 and 5"; "PFM bridge", "zirconia three unit bridge", "gold pontic on 4" | A pontic and its retainers, of the material said (SCRIBE-2b): PFM, ceramic or zirconia, or full metal. Without its pontics, each tooth is marked: they are never worked out |
| "upper denture", "lower partial replacing 18 and 19", "night guard", "scaling and root planing upper right" | Of an arch, the mouth, a quadrant |
| "done here", "placed here", "done in our office", also alone in the next phrase | Existing Current Provider. "Done elsewhere" and nothing said: Existing Other |
| "watch 19 occlusal", "caries on 3 mesial", "broken MO amalgam on 3", "recurrent decay under the crown on 14", "generalized attrition" | A finding: its place, its surfaces and its words |
| "no, seventeen", "sorry, DO", "no, composite", "correction, crown on fifteen"; "sixteen, no, seventeen" in a list | Corrects the last tooth, surfaces, kind or statement |
| "undo", "scratch that", "strike that" and the like | Takes back the last phrase as a whole; in a recording, the last sentence |
| "stop" | Ends the mode |

**The first word the grammar does not know ends the reading of its sentence.** "Not", "or", "except", "used to be", "maybe" are such words, so a sentence that says
the opposite is never half read. A question is not read.

**Treatment is given back,** with the reason `Treatment`, for **Dictate** > **Treatment** ([SCRIBE-4](SCRIBE-4.md)): a sentence with "plan", "needs", "replace", "completed", "today", "do a" and
the like ("three MO caries, plan composite"). "We'll plan a", then "crown on fourteen": the second phrase too.

**A phrase that is only a beginning waits** ("existing crown on", "root canal and", "nineteen") and is read together with the next one, or given back when nothing
completes it. "Crown on fourteen, nineteen missing" waits too, since "one and sixteen" may follow.

**A phrase that goes on with the last one** changes it: "and nineteen", "done here", "occlusal", "with pontic on four", "is missing" (of the last tooth said). A tooth alone
after a pause is one more of a list of two or more, not of a single crown.

**Doubts.** An item that may mean something else because of what was said beside it is given with its doubt, marked and not ticked: after a lost phrase or words not
understood; "to fourteen" for "tooth fourteen"; "three missing" (a count?); "crown on twenty", "three" (23?); "crowns on 14 and 19", "missing"; a finding, then words of
treatment; work on the tooth of a finding in the same sentence; a teeth list and a tooth-first statement that meet at a pause.

## Decisions made while building

- **Every reading of a sentence is worked out; one is taken only when it is the only one that takes in every word.** Commas decide nothing about teeth, because where
  speech recognition puts them is no evidence. They decide only whose surface it is in "caries on three mesial, fracture on eight".
- **"Two fourteen"** (tooth 14, or 2 and 14), **"twenty, three"** and **"twenty 3"** (23, or 20 and 3), **"one to sixteen"** ("one, two, sixteen" sounds the same) and
  "missing fifteen, thirty two has a veneer" (32, or 30 and 2) are not read.
  "Three crowns" and "one crown" are counts, never teeth.
- **"To" is a range,** and "tooth" only at the beginning of a statement before a number above nine; then the item is marked.
- **Mobility, recession and furcation are not findings here:** the number after them is their value, and would be read as a tooth.
- **Surfaces after several teeth** ("composites on 8 and 9 mesial") and surfaces that differ by tooth without the work repeated ("12 DO, 13 MOD amalgams") are not read.
- **"No, caries on three"** is not a correction: speech recognition writes "no caries on three" so. After a mere "no," only a tooth, surfaces, a kind of work, or a
  statement of the same kind that begins with its tooth corrects. "No. 17" is neither read nor taken for a correction.
- **A correction or "undo" after the item was changed by hand** marks it instead; after it was added to the chart it is reported (`ListChangedAfterSaving`), and the
  chart is not changed.
- **B and F are one surface:** it is stored as the program does, B for a posterior and F for an anterior tooth. An O of an anterior tooth or an I of a posterior one is marked.

**Ticks.** A line without a mark ticks itself; a new mark takes the tick away. A line a person unticked is never ticked again but by a person, whatever changes afterwards: the
chart, the line itself, a correction by voice, an "undo" that takes it out and gives it back.

**Codes.** In this order: the practice's saved choice; what its AutoCodes, procedure buttons and quick buttons *of that very name* decide, when all of them decide the
same; none ("No code for 'Veneer'").

- An AutoCode counts only when all conditions of an item are met. `AutoCodeItems.GetCodeNum` gives its first code when none is met; here that is no code.
- A button of several codes (a crown and its delivery) decides nothing. A quick button for surfaces ("MO") counts under a label that names the work ("Post. Composite",
  "Amalgam"), for exactly its surfaces.
- **Remember** keeps a choice with what a code of that kind depends on: the number of surfaces, anterior or posterior (premolar or molar for a root canal), the arch,
  primary or permanent. So a choice made for two surfaces is not used for three.
- When the practice's AutoCodes suggest another code than the one an item has, it is marked, as the Chart asks after an entry (`VerifyCode`).
- The settings are `DictationWorkCodes` and `DictationFindingCode` in `forksetting` ([fork-settings-table.md](../specs/fork-settings-table.md)), for the whole practice, saved with the
  Setup permission and one security-log entry. No table changed.

**Saving.** Missing teeth, then existing work, then findings, one after another, through `ToothInitials.SetValue` and `ChartModules.AddProcHelper` with
`AddProcSetCompleteHelper`, the methods the Chart's buttons use. The chart is read again first: an item with a mark the user has not seen stays. One that fails stays with
its reason (never a database message, which can quote values) and the others are saved. Only a line that was ticked when **Add to Chart** was pressed is saved, and only while it
is still ticked and as it was: one whose mark goes as the chart is read again ticks itself, and waits for the next press. One that was inserted before something after it failed counts as added, with a
warning, so that it is not added twice.

- **Permissions** are the Chart's: it asks for none to enter Existing Other, Existing Current Provider, a condition or a missing tooth.
- **The security log:** the Chart writes nothing for these entries. Dictated ones write one line each under Edit Procedure ("#14, code, EO, entered from dictation."), never
  what was said.
- **The provider** of a procedure is the one speaking, whatever the procedure code's, the appointment's or the patient's is.
- **A finding's note** is its words, and `ListNoteLines` has its line for the visit's note ("#19 O: watch nineteen, incipient caries on the occlusal"). Without a code for
  findings, or with one whose treatment area does not take the place, only the line.

**Moved out of the Chart:** `ControlChart.IsToothSelectionValidForTxArea`, unchanged, to `ChartModules`, where the saving uses it too. `ChartModules.AddProcHelper` has two
optional parameters, the provider and the note; the Chart's calls are as before. The rest of what the buttons do was in `ChartModules` already.

**Endodontic measurements** (`EndoReader`): "tooth thirty, MB twenty-one and a half, reference MB cusp, size 25" gives "#30: MB 21.5 mm, reference MB cusp, file 25". The
tooth holds for the phrases after it, until one is lost or not read. "MB 21 25" is not read: a file size is said as one ("size 25", "25 file"). Lengths from 10 to 35 mm,
and the sizes files are made in.

## Measuring transcripts

`ConditionTranscriptTests.Transcripts` is skipped unless `OPMS_CONDITION_TRANSCRIPTS` names a folder (not the perio one: each test reads every `*.tsv` of its folder). It
reads each file as one exam and prints the items right, wrong and not read, never the words. **Wrong** (given without a doubt, and not meant) is the figure that
matters. Synthetic exams only.

```
# numbering: Universal
Missing one, sixteen,<TAB>-1, -16
17 and 32.<TAB>-17, -32
Existing crown on fourteen, done here.<TAB>14 Crown here
(lost)<TAB>15 Crown
MO amalgam on three.<TAB>3 Amalgam MO
Watch nineteen occlusal<TAB>19 finding O
```

A line is a phrase as transcribed, a tab, and what the speaker meant: `-` and the tooth (Universal) for a missing one; the tooth or area, the key in `WorkWords`, the
surfaces in the order M O I D B F L, and `here`; `finding` with its surfaces.

## What needs real voices

- **A number misheard as another** ("thirteen" for "thirty") is entered: no text can tell. The pending mark on the tooth is what shows it.
- How often dentists run statements together without a pause, and how often a phrase is cut inside one: that decides how many items come doubted.
- Which of the words not in the list are said often ("porcelain bridge", "class five", "treated root canal", "area"), and which kinds of work are missing.
- The mishearings of dental words besides those of the design ("mode" for MOD, letters written as words: "be", "see", "jay").
- How long the quiet before `Finish()` should be.

**Open ambiguities.** They are read in the one way that takes in every word, and may be wrong:

- "Crown on fourteen, nineteen missing" at the end of what is said: 14 has the crown and 19 is missing.
- "Missing one four" written "1 4" is two teeth in Universal, and 14 in FDI.
- "Done here" at the end of a sentence with several statements is of the last one.
- "A crown twenty | seven is missing", with no pause between "twenty" and "seven", is 27 to the ear and to the text.

## Tests

`tests/SpeechReaderTests` (no database): `ConditionsReaderTests` (every spoken form, every tooth of the four numberings and the primary teeth, the phrases that must not be read,
phrases cut in awkward places, corrections, doubts), `ConditionCodesTests` and `ObservationItemsTests` with a made-up practice, `EndoReaderTests`, `ConditionTranscriptTests`, and
`ConditionLossTests`: whole exams with no punctuation, cut in two and three phrases at every word, with a phrase lost and with talk between them. **Whatever is given
without a doubt must have been said**; a statement cut in two may come without its surface. A larger run (seeds 62 to 65,
2026-12-21), items given without a doubt / doubted / meant: cut anywhere 680,320 / 32,393 / 818,859; a phrase lost as well 62,853 / 81,625 / 757,944; talk in the middle 18,009 /
25,150 / 188,668; statements run together two by two 90,260 / 2,220 / 97,674. None given without a doubt was wrong. These exams have no commas or periods and are cut in the middle
of statements, so they say nothing of how much is read in real use.

`tests/FB2Tests/DictatedExamDbTests` (scratch database): the same exam entered on one patient by the Chart module's own buttons and dictated on another, every column of
`procedurelog` and `toothinitial` compared; provider, statuses, dates, notes and log; one item failing; the chart changed meanwhile; Remember and its permission.
