# Port note: SCRIBE-4b, treatment by voice in the Chart

Design: [Speaking into the chart](../specs/scribe-structured-entry.md), sections 4 and 6, and [scribing](../specs/scribing.md), 7.1 and 8.6. Built on the logic of
[SCRIBE-4](SCRIBE-4.md) and the tab of [SCRIBE-2b](SCRIBE-2b.md). A feature of the fork's own. How-to: [dictate-treatment.md](../how-to/dictate-treatment.md). Gallery: G-SCRIBE-4B6 (with
[SCRIBE-6](SCRIBE-6.md)), approved by the owner on 2026-12-22 (the pictures shown on the page G-SCRIBE-FINAL).

**The rule everything follows:** a completed procedure is a charge and a claim. Nothing is planned, completed or billed before a person presses **Add to Chart**, which shows how many it
will set complete and the money. A line that passes every check is ticked by itself; a completed one only when its own words say plainly that it was done
([below](#which-completed-lines-tick-themselves)). Everything else waits for a person's tick, and the line says plainly what will happen.

## What was built

| Part | Where |
|---|---|
| The kinds of dictation that become lines, their places, jobs and texts | `OpenPmsDentalBusiness/Api/Speech/DictationListKinds.cs` |
| The draft that asks for itself when the text is there: once for a job, on every computer | `DictationListDraft.cs` |
| Treatment in the list: what each line does, its fee, its pickers, the note's lines, the draft's questions | `Speech/Charting/DictatedExam.Treatment.cs`, `ChartTextLines.cs`, `ChartLines.cs` |
| Working lengths into lines for the note, live and recorded | `Speech/Charting/EndoSaid.cs` over `EndoReader` |
| **Dictate** as a drop-down, **More**, the money beside Add to Chart, what a recording is doing | `OpenPmsDental/Dictation/ChartDictationControl.cs`, `ObservationView.cs` |
| Which recording belongs to which list, Pause, the worn Treatment button | `DictationHost.Lists.cs` |
| The Chart's side: starting, adding, saving, what the Chart does afterwards | `Main Modules/ControlChart.DictatedLists.cs` |
| What the words name, and whether they say it was done | `Speech/Charting/TreatmentSaid.cs` |
| What was dictated and stands nowhere | `Speech/Charting/UnwrittenWords.cs` |
| The Dictation window for such a dictation | `WpfControlsOD/Frms/Speech/FrmDictation.Lines.cs` |

## How it goes

1. **Dictate > Treatment** makes a job of kind `TreatmentPlan`. With exactly one planned procedure selected in Progress Notes the menu also has **Treatment Done: #14 ...**: a
   `CompleteProcedure` job about that one.
2. The Dictation window records. The tab mirrors it: Recording, Paused, Transcribing, Writing the lines, or why there are none. **Stop and Send** and **Pause** are in both.
3. When the text is there, the draft is asked for with the practice's lists. While drafts are off for the practice nothing is asked: the window says so before anything is spoken,
   and offers the text for the visit's note.
4. **The lines go into the list by themselves** when the tab is on the screen for the same patient, nothing stands in the way, and nobody has changed the text. Otherwise the
   window, and Dictations, have **Add to List**.
5. **Add to Chart** saves the ticked lines (`ObservationSaver` with `ChartProcStatusUi`, into the selected treatment plans), then does what the Chart does after its own buttons: the
   preauthorization reminder, the planned-appointment prompt, the prompts of Set Complete, the refresh.
6. The words said of a procedure go into the group note of that procedure's visit, by its date (`DictationVisitNoteWriter`). A signed note, two notes or none: the lines are shown to be
   copied, and are in the list again.
7. The job is accepted once every line is added or removed, after the note was written.

## Which completed lines tick themselves

A completed line that matches one planned procedure ticks itself when all of this holds. Otherwise it is marked with the reason and waits.

- **Its words say it was done:** completed, finished, did, done, placed, extracted, delivered, seated, cemented, inserted, performed or obturated.
- **Nothing in them speaks against it:** no plan, need, will, not, no, future, next, if, should or question; no correction; nothing temporary or only prepared; no other time or place ("two years
  ago", "elsewhere"). The four words before and after the quote in its own clause count too: a draft can quote around a "not". A word this list does not know is not a yes.
- **The tooth, or the area, is named**, and each of the surfaces, and no others.
- **The work agrees** with the code, by how the tooth chart draws the code, else by its own description. Words that name no work are enough only when nothing else is planned at that place, and
  an extraction is said to be one.
- **Nothing else is marked.**

Dictated with **Treatment Done** of one planned procedure, the tooth, the surfaces and the work need not be said. A planned procedure picked by a person is that person's answer.

## Decisions made while building

- **A tooth, area or surface the words do not name** (`TreatmentDraftFault.OtherTooth`, `OtherArea`, `OtherSurfaces`): the quote is in the dictation and names teeth ("on fourteen"), and not each
  of the line's is among them. The API's check of the quotes cannot see it. The line is marked and not ticked. "Three to five" names four; "three and five" does not. Words that name no tooth, or a
  number that is not said to be a tooth ("two carpules"), do not mark planned or existing work.
- **Haderup numbering:** the sign of a tooth gives its jaw, and the API finds quoted words without signs ([SCRIBE-API](SCRIBE-API.md)). Every planned or completed line with a tooth is marked
  "Check the jaw" there, and is not ticked by itself.
- **The money stands beside Add to Chart** before it is pressed ("To set complete: 2, $1,334.00"), and in the question asked when another patient is selected.
- **Set complete is bold** and has a line of its own with the planned date and the fee. Existing work says that it is not billed.
- **The draft's own note** is offered a sentence a line, but for those that other lines write whole: every word of its quotes that says something is in those lines. So nothing stands twice in the
  visit's note, and nothing is left out because it began with the same words. Take such a line away, and its sentence comes back.
- **What was dictated and rests on no line** is listed as said, **Not read**, as an exam's is. **Put in the Note** makes it a line for the note. The recording stays while it is there.
- **The draft's questions** are lines without a tick, and hold nothing up.
- **Measurements** become a line only when the words are surely endodontic (a canal with a length); one whose tooth was not said asks for it; one a treatment line already quotes is left out.
- **The worn Treatment button** always makes a treatment plan job. "Completed" said in it is matched with the planned procedures just the same.
- **One Dictate, not a button for each kind:** Dictate the Exam became **Dictate > Exam**.
- **A visit that is recorded** ([SCRIBE-8](SCRIBE-8.md)) is paused before any of these recordings opens its microphone, as for a note, and goes on after it.
- **Leaving the patient** asks about these lines as about an exam's. Thrown away, a recording stays in Dictations, and the question says so.
- **Whose it is:** every line of the list is of the provider in **Dictated by**. Another provider's dictation waits until the lines that are there are added or thrown away. The provider ends with
  the patient, also one picked in the tab. An order is nobody's entry and holds nobody up.
- **Of which day:** treatment, existing work and a line for the note are entered with the day they were dictated. When that is not today, the line names the day, is not ticked, and
  the text beside Add to Chart says it ("1 for 12/21/2026"). A completed one meets the Chart's own checks for that day: the permission, the lock date, and no appointment after it. **More > Date**
  has today instead. The day is that of the recording's beginning: the job carries it (`VisitRecorded`), so it holds for one sent the day after. Past midnight it is yesterday's.
- **Added before:** what is on the chart of a dictation is noted in the outbox of this Windows account before it is saved (`DictationOutbox.NoteOnChart`, job numbers only), until the job is
  accepted. When the dictation comes again, after a crash or because the rest was thrown away, each line is marked and waits. On another computer the chart shows it: planned already, on the chart already,
  completed that day already, in the visit's note already.
- **Which planned procedure** is a question that only a person answers, also when just one is left by the time the chart is read again, or when the one that matched has gone and another matches.
- **A planned fee changed** on another computer unticks the line, which names both fees.
- **What is sent by itself:** a dictated treatment's text goes to the language model as soon as it is transcribed, since the lines are what was asked for. The setting that turns drafts on
  says so.

## Tests

- `tests/SpeechReaderTests`: `DictatedTreatmentLinesTests` (what each line says and offers, the fees, the note without repeats, measurements in both ways, another tooth than the
  words name), `TreatmentDraftTests`, `TreatmentItemsTests`.
- `tests/OpenPmsApiTests`: `ListDictationTests` (the draft asked once, late answers, drafts off, the worn button, one recorder at a time, Dictations, hostile drafts, nothing of the words
  in a log), `ListDictationWindowGallery` (every state of the window).
- `tests/FB2Tests/DictatedListsTabTests` (scratch database): the real Chart; its rows compared with those of the Chart's own buttons; another patient, a log off, a plan changed
  on another computer, two presses.
- `tests/UiRefreshTests/DictatedListsGallery` (opt-in, `OPMS_LISTS_GALLERY`): every state at 100% and 150% and in the smallest window, with a check that nothing is cut or covered.
- After the review: `DictatedTreatmentReviewTests` (SpeechReaderTests), `DictatedListsTabTests.Review.cs` (FB2Tests) and the region "Of which day" of `ListDictationTests`. Those that could be
  written against the code as it was were seen to fail there.

## After the review

An independent review of 2026-12-22 found that treatment could be completed as another provider's, with the wrong day, on a tooth nobody said, or by a line that answered its own question; that a
dictation could be added twice after the patient was left; and that words, and a note that was refused, could be lost with the recording. What the program does now is said above and in
[SCRIBE-6](SCRIBE-6.md). The same faults were mended for the exam by voice ([SCRIBE-2b](SCRIBE-2b.md)). **Add as Dictated** puts a treatment's text into the note of the day it was dictated.

**Left as it is:** in Edit Lab Case, words of a dictation that the draft did not use are not shown (from the Chart they are listed); and a dictation that an earlier version sent does not say when it was
recorded, so its day is that of the sending.

**Not tried** with a real voice, microphone, transcription computer or language model.
