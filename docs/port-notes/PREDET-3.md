# PREDET-3: scheduling while the predetermination's answer is out

Package PREDET-3 of [predetermination-decision.md](../specs/predetermination-decision.md) (section 6): section 5's part in the program, the
expected date and the appointment window's notes. The tasks (a portion that rose, no answer before the appointment) are the OpenPMS API's
follow-up job's (PREDET-1); the program files none. Its settings are edited in the setup window [PREDET-2](PREDET-2.md) built.

## What is built

- **The Sent cell's hover** says when the answer is expected, from the API's `DateExpected` (the payer's usual time to answer, measured
  by the API): "Predetermination sent on 12/6/2026; the answer is expected about 12/13/2026."
- **Edit Appointment** (`FormApptEdit.Predet.cs`; `FormApptEdit.cs` only gains the call marked PREDET-3): with an OpenPMS API address,
  the states of the treatment-planned procedures on the appointment are read in the background when the window opens (never waited for),
  and a note shows between the requirements and the appointment note (`PredetApptNotes.GetNote`, without a window or database):
  - booked before the expected date: the design's sentence, once however many are out: "Predetermination expected about 12/13: the
    patient's portion is an estimate until then.";
  - otherwise, while it is out: "Predetermination sent 12/06, expected about 12/13." (or "not answered yet" without an expected date);
  - answered: "Predetermination answered for D2950: the plan pays $155, the patient $155.";
  - **a warning** (in the danger colour, first) when the payer's estimate lapses before the visit ("Estimate for D2950 lapses 6/12/2027,
    before this visit: tick it again in Treatment Plan."), or has lapsed; short enough for one line, so the figures still show under it.
  A planned or unscheduled appointment has no day: it gets the sent and answered lines, never the date comparisons. Nothing is said when
  the states cannot be read (the Treatment Plan module says why).

## Decided here (for the owner's review)

- **"Says so once" is one line in the window**, not a message box: the note is there each time the window is opened while it applies, and
  never repeated per procedure. A message box would interrupt booking, which the design says is not blocked.
- **The note's place** is the empty foot of the middle column, above the appointment note; it holds two lines, the warnings first in the
  danger colour and the rest in the text colour (one panel drawing each line), and a longer note ends with an ellipsis.
- **The payer's figures** go in the window's note; the appointment's PreAuth tag on the schedule is Open Dental's flag, which a
  preauthorization clears, so the tag does not turn into the figures (design section 5, "the appointment's tag turns to the payer's
  figures"; question 1).
- **The lapse warning** compares the appointment's day with the estimate's lapse date: on the lapse date itself the estimate still holds.
- **The warning's wording is short** ("Estimate for D2950 lapses 6/12/2027, before this visit: tick it again in Treatment Plan.") so it
  fits one line and the figures still show under it.
- **No entry-points row**: the note is part of Edit Appointment, not a way in; [ui-organization.md](../specs/ui-organization.md) #45
  gives its place.

## The owner's answer (2026-12-09)

1. **The figures on the schedule:** "Window is enough (Recommended)": the appointment window's note shows them; the schedule's tag is
   as built. Gallery G-PREDET was approved the same day (`approved.tsv`).

## Tests

- `M2CARRIERTests.PredetApptNotesTests` (5, no database): booked before the expected date (the sentence once), on or after it and
  unscheduled, no expected date, the figures and the lapse warning (and not on the lapse date), lapsed, nothing decided; the Sent hover's
  expected date.
- `PredetGallery`: Edit Appointment with the note (`appt-expected`, `appt-lapse`) before and after, and the Sent hover, at 100% and 150%.

**How-to:** [decide predeterminations](../how-to/decide-predeterminations.md#booking-while-the-answer-is-out).
