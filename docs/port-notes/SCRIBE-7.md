# Port note: SCRIBE-7, documents drafted from the chart

Design: [scribe-orders-documents-visits.md](../specs/scribe-orders-documents-visits.md), sections 2, 4 and 5, and [scribing.md](../specs/scribing.md), sections 7
and 10. Built on [SCRIBE-3](SCRIBE-3.md) (drafts, marks). A feature of the fork's own (no Open Dental code). Specification: OpenPMS-Dental-API 64ebad2, a job of
kind `Document` with its `SourceText`, and `createSpeechDraft` of kind `Document`. How-to: [claim narrative](../how-to/write-a-claim-narrative.md),
[referral letter](../how-to/write-a-referral-letter.md), [visit summary](../how-to/write-a-visit-summary.md).

## What was built

| Part | Where |
|---|---|
| The texts a document is written from, read from the database with where each came from | `DocumentSourceReader`, `PerioReadings` |
| The text sent, and the names put in after the draft came back | `DocumentRequestText`, `DocumentNames` (`DocumentParts.cs`) |
| The draft read as untrusted text, with `DictationDraftReader`'s bounds and checks | `DocumentDraftReader` |
| One document: its ticks, its jobs, the corrections, what is to check, whether it may go out | `DocumentDraft` |
| A drug, a strength or a dose that is not in the notes | `AftercareCheck` |
| The practice's own aftercare texts (Use This Next Time) | `AftercareTexts` ([the program's own settings table](../specs/fork-settings-table.md)) |
| How much of a claim's note each format and form takes | `ClaimNoteRoom` |
| The window, and which procedures a kept text is for | `FrmDocumentDraft`, `FrmAftercareKeep` |
| The sign-in, the closing of jobs, the open windows | `DictationHost.Documents.cs`, `DictationOutbox.QueueDiscard` |
| Opening the three documents, the practice's letters, print, e-mail, Images | `DocumentWindows` |
| Where each starts | `FormClaimEdit.Narrative.cs`, `FormApptEdit.VisitSummary.cs`, `ControlChart.VisitSummary.cs`, `FrmReferralsPatient` (through `DocumentDesk`) |

The first six rows are in `OpenPmsDentalBusiness/Api/Speech/`, without a window. The program never calls the language model's provider: the practice's OpenPMS API does
(`NoHqTests`).

## Choices, and where they differ from the design

- **What each is written from,** beyond the design's table: a referral's own note, its procedure and the kind of specialist (not their name). The teeth of a letter are those
  of the procedure referred and those the referral's note names (`#30`, `tooth 14`); with none, every finding and plan is offered. Its visit is the last one on or before the
  referral's date. Findings are the conditions charted (status Condition). Perio readings come from the last exam on or before the procedures, else from the first one after.
- **The program writes no name into the text sent.** The patient is `[patient]`, and a note's own words go as they are: the API takes the patient's identifiers out of them.
  A line typed for Write Again and the draft before it have the patient's names taken out again by the program.
- **Write Again** has no field in the API: the line, and the draft before it, go at the end of the source text under their own headings. Words found only there do not make a
  paragraph "found in the notes".
- **A letter's greeting and signature** are taken off the draft: the practice's letter prints its own.
- **The practice's letter** is its default Referral Letter (or Patient Letter, for the summary) when that has a static text that says `letter text`, as the program's own letters
  have; the draft takes that text's place. Any other layout has no place for it, and the program's own letter is used.
- **The claim's note** takes 400 characters, or what the claim's format carries: 80 for X12 4010 and for a medical 5010 claim, 200 for RAMQ, less the attachment's number where the
  format sends it in front. A printed form's Remarks box shows less than that: the window says how many characters it prints, in red, and does not refuse. The text goes in as one
  paragraph with plain quotes and dashes.
- **Attach as File** makes the PDF Attach Files makes of a text file (pages as pictures where the OpenPMS API prints pictures only) and ticks Narrative. Where the claim's
  attachments are sent from another window (DentalXChange, EDS), the button is **Copy Text**: that window has a narrative of its own.
- **While a narrative is open with a text that went nowhere,** its claim is not saved, sent or closed: the narrative comes forward and says so.
- **Clinical notes need the Chart's permission** (Chart Module), in Edit Claim too.
- **A visit summary can be for an earlier visit:** the window lists the patient's visits. One day with nothing completed has no summary.
- **The drug check covers the whole summary,** not the aftercare alone, and lets each confirmed place pass once.
- **The practice's own aftercare** is kept for the procedure codes ticked (exams and X-rays not at first) and used at visits that had all of them; two texts can stand together. While
  it is used the language model is not asked for aftercare, and the tick for it names the procedures it says nothing about. **Stop Using This** gives it up. It takes the Setup
  permission, is logged by code without its words, holds at most about 4,000 characters, and is refused while it names the patient.
- **Without Feature `Aftercare`** the API is not asked for any, and the summary has none unless the practice has its own text.
- **A summary may be used more than once** (printed, then filed); a narrative's and a letter's window closes when it did its work. A letter cancelled in its window is still in the draft's.
- **A job is closed whatever happens:** used, thrown away, replaced, or late. One the API could not be told of is noted in the dictation outbox (its number only) and closed by the next
  start. Documents are not counted in Dictations (n).

## Not in this part

- `Segments` and `TemplateAnswers`, which the pin brings with it: the Dictation window's.
- Prescriptions of the visit are not among a summary's sources.

## Tests

`OpenPmsApiTests`: `DocumentDraftTests` (what is sent, privacy, hostile drafts, aftercare, drugs, jobs, every electronic format and claim form),
`DocumentDraftWindowGallery` (every state's layout and buttons; nothing goes out without its button). `FB2Tests`: `DocumentDbTests` (what is in each document's sources and what
never is, kept aftercare, Edit Claim's note and attachment, the letter, the e-mail, the PDF).

## Gallery

G-SCRIBE-7, at 100% and 150%, fictional patients: the window's 26 states and Use This Next Time (`DocumentDraftWindowGallery`, `OPMS_DOCUMENTS_GALLERY`; run it alone), and where each
starts, before and after, with the letter (`DocumentGallery`, the same variable, on a scratch database). With the owner.

Changed after the audit: Edit Appointment's button says Visit Summary, which fits it; the line over the text it was written from fits its row; a day with nothing completed says what to
do; the tick for the practice's own aftercare names what it has no text for.

## Still to try

A real language model behind the API: how long a document takes, whether it follows the line of Write Again, and how often the drug check asks about something harmless.
