# Port note: SCRIBE-6, next steps, lab cases and medical history by voice

Design: [Orders, documents and recorded visits](../specs/scribe-orders-documents-visits.md), section 1. Built on [SCRIBE-4b](SCRIBE-4b.md) (the list, its recordings and drafts). A feature
of the fork's own. How-to: [dictate-next-steps.md](../how-to/dictate-next-steps.md). Gallery: G-SCRIBE-4B6, approved by the owner on 2026-12-22 (the pictures shown on the page G-SCRIBE-FINAL).

**The rule everything follows:** no draft writes to the database. It fills a window the program already has, and that window's own Save saves it. Allergies, medications and problems are
never entered by the program. Prescriptions are not dictated.

## What was built

| Part | Where |
|---|---|
| Reading the three drafts as untrusted text | `OpenPmsDentalBusiness/Api/Speech/DictationDraftReader.Orders.cs`, `OrderDraft.cs` |
| Orders as lines; when all of a dictation's are done its job is accepted | `Speech/Charting/DictatedOrders.cs` |
| When it is due: a date only when the words make exactly one | `SpokenDueDate.cs` |
| A doctor's name in the words, against the practice's list | `SpokenReferral.cs` |
| Opening each window with its values | `Main Modules/ControlChart.DictatedLists.cs` |
| **Dictate** in Edit Lab Case and Medical | `FormLabCaseEdit.Dictated.cs`, `FormMedical.Dictated.cs`, `Dictation/DictationDraftBox.cs` |

## What the windows are given

| Window | How |
|---|---|
| Planned appointment | `AppointmentL.CreatePlannedAppt`, the Chart's own way. The note and the provider are in the window's fields, not in the row it inserts first (`FormApptEdit.NoteDictated`, `ProvNumDictated`) |
| Task | The program's list picker, with the list used last selected, then the task on the patient with its text |
| Referral | Referrals for Patient with a new Referred To. A doctor is selected only when exactly one of the list has the name, said with a doctor's title or the doctor's own first name ("Doctor Example", "Alex Example"), and a practice only by a name of more than one word; patients who refer are left out |
| Edit Lab Case | New, on the visit's appointment when there is exactly one today. The lab only when the practice has one |
| Medical | On the tab of the flag, the words beside the list |

- **A line is done when its window was saved.** Closed without saving, or deleted in the window, it stays.
- **Open pressed again** while the window is open brings it forward.
- **An appointment's procedures** are those of the codes named; when the words name teeth or a quadrant, only those of these.
- **Existing permissions hold:** the windows ask for their own.

## Decisions made while building

- **A prescription** is found by the program in the words themselves (prescribe, Rx, refill, a dose in milligrams), since the draft has no kind for it, also when the draft left it out.
- **Due dates** count from the day it was dictated. "Next Friday" and "ten business days" are left to staff: the words go into the instructions. A line of another day names it, and so does "When" in
  the window's note; a due date that has passed is written as that date and marked.
- **A due date dictated in Edit Lab Case** whose field has another one is written in the instructions, and the window says so.
- **Medical's Dictate** shows all that was said, each at its list; a line of the Chart opens Medical with its own flag. The tabs count what stands beside their lists ("Problems (1)"), and Save, which
  closes the dictation, asks while one of these tabs was not opened. The words and the marks stand under each flag.
- **What was said and rests on no line** is listed as said, **Not read**, and keeps the recording; in Medical it stands beside the lists.
- **A dictation of which a line was done** comes back with each line marked, as treatment does ([SCRIBE-4b](SCRIBE-4b.md)).
- **Edit Lab Case filled by a dictation has unsaved changes:** closing it asks, as after typing.
- **With drafts off** the text itself is put into the instructions, or beside Medical's lists.
- **The list beside Medical's** takes the free room at the right of the tab first, so the columns of the list keep their width.

## What the API's contract does not carry

`SpeechDraft` of kinds `NextSteps`, `LabSlip` and `MedHistory` works as it is. Not in it: a kind of next step for a prescription; the provider of a lab slip; quotes for each field of a lab
slip (it has one list for all); the words said of a due date once it is given as a date.

## Tests

- `tests/SpeechReaderTests/OrderDraftTests`: each kind, every invalid field, refusals, prescriptions, due dates, names.
- `tests/OpenPmsApiTests/ListDictationTests`: the jobs, drafts and lines of the three kinds.
- `tests/FB2Tests/DictatedListsTabTests` (scratch database): every window opened with its values; nothing in the database without its Save; closed without saving, the line stays.
- `tests/UiRefreshTests/DictatedListsGallery`: the list, the windows filled in, and Edit Lab Case and Medical before and after.

**Not tried** with a real voice, microphone, transcription computer or language model.
