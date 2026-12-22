# Port note: SCRIBE-4, a dictated treatment into chart items

Design: [Speaking into the chart](../specs/scribe-structured-entry.md), section 6, and [scribing](../specs/scribing.md), 7.1 and 8.6. Built on
[SCRIBE-2](SCRIBE-2.md) (the list, its checks and its saving) and [SCRIBE-3](SCRIBE-3.md) (drafts). Specification: OpenPMS-Dental-API 4078a5a, `createSpeechDraft`, kinds
`TreatmentPlan` and `CompleteProcedure`. This note covers the first part (SCRIBE-4a), **the logic without a window**; the window is [SCRIBE-4b](SCRIBE-4b.md).

**The rule everything follows:** a completed procedure is a charge on the patient's account and a claim to a payer. Only a planned procedure of the patient is ever set complete, only
one that a ticked line names, and only as the Chart's own Set Complete does it.

## What was built

| File | What it is |
|---|---|
| `OpenPmsDentalBusiness/Api/Speech/TreatmentDraftLists.cs` | The practice's lists the draft chooses from, within the API's bounds |
| `.../DictationDraftRequest.ForTreatment` | What `SpeechClient.CreateDraft` is asked with |
| `.../DictationDraftReader.Treatment.cs`, `TreatmentDraft.cs` | What comes back, read as untrusted text: `ReadTreatment` |
| `OpenPmsDentalBusiness/Speech/Charting/ObservationItems.Treatment.cs` | Its items in the list beside the observations: checks, planned procedures matched, changes by hand |
| `.../ConditionCodes.Treatment.cs` | What the practice's AutoCodes decide of a code |
| `.../ObservationSaver.Treatment.cs` | Saving: planned treatment, Set Complete, lines for the visit's note |
| `OpenPmsDentalBusiness/Db Multi Table/ProcStatusChange.cs` | The Chart's change of status (Set Complete, Set EO, Set EC), moved out of the Chart |
| `OpenPmsDental/Logic/ChartProcStatusUi.cs` | The Chart's side of it: message boxes, the plugins' hook, automation |

**How the window uses it:**

1. The recording is a job of kind `TreatmentPlan` (`DictationDraftRequest.KindTreatmentPlan`), or `CompleteProcedure` when it is started from a planned procedure.
2. `lists=TreatmentDraftLists.Load()`; `request=DictationDraftRequest.ForTreatment(lists,isCompleteProcedure)`; `speechClient.CreateDraft(jobNum,request,...)`. `lists.GetLeftOutText()` is
   shown when it is not empty.
3. `draft=DictationDraftReader.ReadTreatment(speechDraft,request,transcript)`; an `InvalidDataException` is `DictationDraftTexts.Unusable`.
4. `items.AddDraft(draft,jobNum,procNumStarted,dateSaid,isAddedBefore)` on the tab's own `ObservationItems`. False: this dictation is in the list already. When some of it is on the chart, each line is
   marked and waits.
5. A line is an `ObservationItem` with a `Draft`: its quotes, `Question`, `PriorityDefNum`, `ListCandidates`; `GetMarkTexts` says what to look at and `GetPlannedText` names a planned
   procedure to choose. By hand: `SetKind`, `SetCode`, `SetTooth`, `SetTeeth`, `SetArea`, `SetSurfaces`, `SetPriority`, `SetPrognosis`, `SetUnits`, `SetPlanned`, `SetNotPlanned`,
   `SetDoneHere`, `SetTicked`.
6. **Add to Chart:** `new ObservationSaver(provNum,date,numbering,new ChartProcStatusUi(controlChart),treatPlanNumsSelected).Save(items)`. Then the Chart is refreshed; `ListProcNumsPlanned` goes
   to the Chart's preauthorization reminder and planned-appointment prompt; `ListVisitLines` to the visits' group notes; `ListWarnings` is shown. The attachment prompt and Materials
   used come by themselves.
7. `ListDraftQuestions` is listed and holds nothing up. `ListDraftNotes` are the drafts' notes, for the visit's note.

## The lists

- Codes not hidden, by `CodeNum`; the priorities and prognoses not hidden, in the practice's order; the code for findings, when the practice has set it; the tooth numbering. The program's
  own codes (`~GRP~`) and Canadian lab fees are left out.
- **Read from the program's caches each time a draft is asked for,** not once per sign-in: it is never older than the caches, and gives the same text while the lists are the same.
- **The API's bounds** (3000 codes, 500,000 characters): with more codes, those on the practice's buttons and in its AutoCodes come first, then those that look like CDT codes, then the
  others. Descriptions are cut to 120 and then to 80 characters before a code is left out for length.
- No patient, provider or procedure is taken by any of these methods (`NothingOfAPatientCanBeSent`).

## Reading the draft

A content of another shape, over 500 items or over the text bounds is refused as a whole. An item never is: a field that is not valid is left empty and named (`TreatmentDraftFault`), and the
line waits for a person. That holds for a kind that is none of the four, a tooth that is not one, surfaces, areas, a code, priority or prognosis that was not sent, units,
a text over 1000 characters, a field of another type, something of the patient's taken out, and "done here" without its words. Since SCRIBE-4b also teeth
of which the quoted words name others and not each of the item's (`OtherTooth`), and the same of areas and surfaces.

- **Teeth** are all read or none: "3", "8,9", "3-5" (within one arch and dentition), in the practice's numbering. A supernumerary tooth is not taken from speech.
- **Verified** is checked again: the quotes at their places, and the item's `Words` in the transcript.

## The checks

Those of the design, each a mark (`ObservationMark`) that unticks the line until someone has looked:

| Mark | When |
|---|---|
| `NotFoundInDictation`, `Question`, `DraftNotValid` | The words are not in the dictation; the draft asks; a field was not valid |
| `TeethOfRange` | "Crowns 3 to 5": a line for each tooth, and the middle ones were not named. "8 and 9" is two clean lines |
| `NoCode`, `CodeDoesNotFit`, `SurfacesNotSaid`, `SurfacesDoNotFit` | It cannot be saved until it is settled |
| `CodeByAutoCodes` | The practice's AutoCodes decide another code than the draft's: theirs is used, and both are named |
| `AutoCodesGiveNone` | The code's AutoCode has no code for this tooth and these surfaces |
| `PlaceNotKept` | A tooth said of a code of the whole mouth, surfaces said of a crown: it is saved without them |
| `ToothMissing`, `ToothNotMissing`, `OtherDentition` | As for observations. A bridge, a space maintainer and the crown of an implant may be on a missing tooth; an implant is right where an extraction is planned |
| `UnitsSaid` | Another number of units than one, or than planned |
| `AlreadyPlanned`, `AlreadyOnChart`, `Repeat` | A duplicate of the chart or of the list |
| `CompletedThatDay`, `InNote`, `AddedBefore` | The same is complete on that day already; the visit's note has the line; some of the dictation was added before |
| `OtherDay` | Dictated on another day, which it is entered with |
| `WordsToCheck` | A completed line whose words do not say plainly that this was done ([SCRIBE-4b](SCRIBE-4b.md#which-completed-lines-tick-themselves)) |
| `FeeChanged` | The planned fee is another than was shown |

- **AutoCodes** are read as in SCRIBE-2: only when all conditions of an item are met. A code for "each additional" one counts as right. An AutoCode set not to ask decides nothing.
- **The quadrant or arch** is that of the teeth when only they were said, as the Chart enters it with those teeth selected.
- **A missing tooth** has no field in the draft: it comes as existing work without a code. It becomes a missing tooth when the program's own reader (SCRIBE-2) reads the quoted words so, of these
  teeth. Otherwise a code is asked for.

## Treatment said to be done

Compared with the patient's planned procedures, by code and by what the code's treatment area uses: tooth and surfaces, tooth, quadrant (and its teeth, when both name them), teeth, or
the code alone.

| Found | The line |
|---|---|
| Exactly one in the active plan (TP) | Completes it; ticked when nothing else is marked, `WordsToCheck` included |
| Several | `SeveralPlanned`: a question with the candidates. The one the dictation was started from decides. From then on only a person answers it, also when one is left, or when the one that matched is gone |
| None, but the same tooth with a code of the same AutoCode group, other surfaces or teeth, a plan that is not active, or a code that was not said | `OtherPlanned`: a question naming it |
| None | `NotPlanned`: existing work of the one speaking, Existing Current Provider (EC), since they did it; never billed. It is said on the line, with what is planned for the tooth, and is not ticked. `SetDoneHere` makes it Existing Other |

- **One picked of another code or surfaces is completed as it is planned,** and stays marked, with that said, until it is ticked. To bill what was done, the planned procedure is
  corrected in Edit Procedure first.
- A planned procedure is one line's only. A procedure completed before is never matched; the same work already complete is marked `AlreadyOnChart`.
- **A tick is for the planned procedure it was given for.** When another one matches meanwhile, or the one picked is no longer planned, the line is unticked and asks; one a person unticked is not
  ticked again by itself, as any line. "Completed", with nothing of it named, dictated from a planned procedure, asks whether it was that one.
- **On an appointment of another day** (`OtherDate`), Set Complete gives the procedure that day's date, as the Chart does. The line says so first.
- Multi-visit groups need nothing of their own: one of them is set complete, and the group goes on as it does from the Chart. The program has no field for canals.

## Saving

Missing teeth, existing work, findings, planned treatment, completed treatment; one after another. A line that fails keeps its reason and the others are saved.

- **Planned treatment** needs no permission, as in the Chart, and goes through `ChartModules.AddProcHelper` as its buttons do: fee, clinic, diagnostic codes, estimates, the active treatment plan (made when there is
  none) or the plans selected while the Chart charts into them.
- **Set Complete** is `ProcStatusChange.CanChange` and `Change`, for one procedure at a time, after it was read again: completed, changed or deleted meanwhile, it is not done.
- **The provider** is the one speaking, also of a procedure planned with another: `Change` has a parameter for it. The estimates follow; the fee stays as planned.
- **Refusals** (permission, lock date, future appointment, a locked procedure, the preference) are the Chart's words on the line, not a box for each.
- **Only what was ticked when the button was pressed,** and is still in the list, ticked and as it was when its turn comes. The prompts of a completed procedure (automation) let the user
  go on in the list: a line removed or unticked meanwhile is not saved, and one that was changed stays with that as its reason. What is on the chart already is told in the result
  whatever happens to the list or fails afterwards.
- **Never twice:** a line leaves the list when it is saved; a press while one is at work does nothing; a failure after the procedure is complete counts as done, with a warning; a planned procedure
  that is not the one the user saw on the line is not completed in its place.
- **The security log:** the Chart's own entries, and one line each under Edit Procedure ("#14, code, TP, entered from dictation."), never what was said.

**The words.** The program keeps a visit's notes in its group note, and a procedure's own note is read only ([FB-3](FB-3.md)), so nothing is written into a procedure. What was said of an
item is a line for the visit's note ("#3 MO D0000, completed: two carpules lidocaine with epi, shade A2"), with the visit it belongs to (`ObservationNoteLine`: date and clinic). A code's default
notes go into that group note by themselves when it is completed ([FB-3g](FB-3g.md)).

## What was moved out of the Chart

| From | To | Changed |
|---|---|---|
| `ControlChart.CanChangeProcsStatus`, all but its check of the selection | `ProcStatusChange.CanChange` | The row's values and the date box are parameters; its boxes go through `IProcStatusChangeUi` |
| `ControlChart.MenuItemSetSelectedProcsStatus`, all but the selection and the refresh | `ProcStatusChange.Change` | The same; the plugins' hook and automation through the interface; an optional provider |
| `ProcedureL.IsProcCompleteAttachedToClaim`'s rule | `ProcStatusChange.IsProcCompleteAttachedToClaim` | `ProcedureL`'s calls it |

Shown to be unchanged: the text was moved by a script that allows only the listed replacements, and the rows the Chart's menu writes were compared before and after the move, every column of
`procedurelog`, `claimproc`, `treatplan`, `treatplanattach`, `recall`, `toothinitial`, `procnote`, `procgroupitem`, `encounter`, `procmultivisit`, `adjustment` and the security log, for: several at
once, a typed date, Set EO, Set EC, complete and back to EO, an old appointment, a multi-visit group, and every status asked for with and without permission, with the preference off, of complete, locked
and deleted procedures.

**Kept as it was, and looks wrong:** Set Complete updates the patient's date of first visit only for the codes of broken and cancelled appointments (`D9986`, `D9987`), where its comment says all but
those. It is so in Open Dental's 24.3.1.

## Tests

- `tests/SpeechReaderTests`: `TreatmentDraftTests` (the lists, their bounds and privacy; every kind, every invalid field, refusals, the four numberings) and `TreatmentItemsTests` (every check and tick,
  the AutoCodes, every way a planned procedure matches or does not, changes by hand).
- `tests/FB2Tests/DictatedTreatmentDbTests` (scratch database, a patient with insurance): the same treatment by the Chart's buttons and its Set Complete, and dictated, every column of
  the tables above compared; the provider speaking; every refusal with the Chart's words and nothing changed; completed, deleted or changed elsewhere, before and during the saving; lines that tick themselves under the button, or are removed, unticked or changed under a prompt; two presses; failures
  before and after the change; the order; the log without words.

## To try with a real language model

How often it chooses the right code of a long list, gives "3-5" for teeth said one by one, fills Surfaces for a finding on a crown's tooth (marked `PlaceNotKept`), and quotes a missing tooth in
words the reader reads.
