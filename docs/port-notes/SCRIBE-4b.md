# Port note: SCRIBE-4b, treatment by voice in the Chart

Design: [Speaking into the chart](../specs/scribe-structured-entry.md), sections 4 and 6, and [scribing](../specs/scribing.md), 7.1 and 8.6. Built on the logic of
[SCRIBE-4](SCRIBE-4.md) and the tab of [SCRIBE-2b](SCRIBE-2b.md). A feature of the fork's own. How-to: [dictate-treatment.md](../how-to/dictate-treatment.md). Gallery: G-SCRIBE-4B6 (with
[SCRIBE-6](SCRIBE-6.md)), waiting for the owner's approval.

**The rule everything follows:** a completed procedure is a charge and a claim. Nothing is planned, completed or billed that a person did not tick, and the line says plainly what will happen.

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
   copied.
7. The job is accepted once every line is added or removed.

## Decisions made while building

- **A tooth the words do not name** (`TreatmentDraftFault.OtherTooth`): the quote is in the dictation and names teeth ("on fourteen"), and none of them is the line's. The API's
  check of the quotes cannot see it. The line is marked and not ticked. Words that name no tooth, or a number that is not said to be a tooth ("two carpules"), mark nothing.
- **Haderup numbering:** the sign of a tooth gives its jaw, and the API finds quoted words without signs ([SCRIBE-API](SCRIBE-API.md)). Every planned or completed line with a tooth is marked
  "Check the jaw" there, and is not ticked by itself.
- **The money stands beside Add to Chart** before it is pressed ("To set complete: 2, $1,334.00"), and in the question asked when another patient is selected.
- **Set complete is bold** and has a line of its own with the planned date and the fee. Existing work says that it is not billed.
- **The draft's own note** is offered only for sentences whose words no other line rests on, each as a line. So nothing stands twice in the visit's note.
- **The draft's questions** are lines without a tick, and hold nothing up.
- **Measurements** become a line only when the words are surely endodontic (a canal with a length); one whose tooth was not said asks for it; one a treatment line already quotes is left out.
- **The worn Treatment button** always makes a treatment plan job. "Completed" said in it is matched with the planned procedures just the same.
- **One Dictate, not a button for each kind:** Dictate the Exam became **Dictate > Exam**.
- **A visit that is recorded** ([SCRIBE-8](SCRIBE-8.md)) is paused before any of these recordings opens its microphone, as for a note, and goes on after it.
- **Leaving the patient** asks about these lines as about an exam's. Thrown away, a recording stays in Dictations, and the question says so.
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

**Not tried** with a real voice, microphone, transcription computer or language model.
