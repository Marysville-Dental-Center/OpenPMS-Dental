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
| The sentences of a text; where two texts differ | `TextSentences`, `TextChanges` |
| The draft read as untrusted text, with `DictationDraftReader`'s bounds and checks | `DocumentDraftReader` |
| One document: its ticks, its jobs, the corrections, what is to check, whether it may go out | `DocumentDraft` |
| Every medicine, dose, and how often or how long one is taken; whether the same phrase is in the notes | `AftercareCheck` |
| The practice's own aftercare texts (Use This Next Time) | `AftercareTexts` ([the program's own settings table](../specs/fork-settings-table.md)) |
| How much of a claim's note each format and form takes | `ClaimNoteRoom` |
| The window, and which procedures a kept text is for | `FrmDocumentDraft`, `FrmAftercareKeep` |
| The sign-in, the closing of jobs, the open windows | `DictationHost.Documents.cs`, `DictationOutbox.QueueDiscard` |
| Opening the three documents, the practice's letters, print, e-mail, Images | `DocumentWindows` |
| Where each starts | `FormClaimEdit.Narrative.cs`, `FormApptEdit.VisitSummary.cs`, `ControlChart.VisitSummary.cs`, `FrmReferralsPatient` (through `DocumentDesk`) |

The first seven rows are in `OpenPmsDentalBusiness/Api/Speech/`, without a window. The program never calls the language model's provider: the practice's OpenPMS API does
(`NoHqTests`).

## Choices, and where they differ from the design

- **What each is written from,** beyond the design's table: a referral's own note, its procedure and the kind of specialist (not their name). The teeth of a letter are those
  of the procedure referred and those the referral's note names (`#30`, `tooth 14`); with none, every finding and plan is offered. Its visit is the last one on or before the
  referral's date. Findings are the conditions charted (status Condition). Perio readings come from the last exam on or before the procedures, else from the first one after.
- **The program writes no name into the text sent.** It has four words of its own in brackets, and no other: `[patient name]`, `[doctor]`, `[practice]`, `[practice phone]`
  (`DocumentNames.Tokens`; a test fixes the list, since the API's redaction leaves exactly these alone). They alone are filled in when the draft is back. A note's own words go as
  they are, but for one of these four in brackets, which loses them; the API takes the patient's identifiers out.
- **`[patient]` is the API's, and is never filled.** It stands for whatever was taken out: the patient's name, the same surname of their mother or of a doctor, a birth date, a phone
  number, a word that is also the name. Like anything else in brackets (`[date]`, a word misspelled, half a bracket) it is shown under To Check, and the text cannot be used until it
  is written in or taken out.
- **A line typed for Write Again and the draft before it** have the provider, the practice, its telephone and the patient's whole name turned back into those four, and any other name of
  the patient into `[patient]`.
- **Write Again** sends the line and the draft before it beside the source text ([SCRIBE-API](SCRIBE-API.md)). To an API without Feature `DocumentChange` they go at the end of the source text under their own
  headings. Words found only there do not make a paragraph "found in the notes".
- **A letter's greeting and signature** are taken off the draft: the practice's letter prints its own. A signature is a closing with nothing after it but names and titles: "Thank you, and
  please send us your report" stays.
- **Marks are by sentence.** The API says of a paragraph whether it is found in the notes; each of its sentences then has the mark, and an edit touches the sentence edited alone. "Not
  found in the notes" stays until the sentence is confirmed (**Confirm**), taken out, or written anew (fewer than half of its words left); taken out and put in again it has its mark again.
- **The practice's letter** is its default Referral Letter (or Patient Letter, for the summary) when that has a static text that says `letter text`, as the program's own letters
  have; the draft takes that text's place. Any other layout has no place for it, and the program's own letter is used.
- **The claim's note** takes 400 characters, or what the claim's format carries: 80 for X12 4010 and for a medical 5010 claim, 200 for RAMQ, less the attachment's number where the
  format sends it in front. A printed form's Remarks box shows less than that: the window says how many characters it prints, in red, and does not refuse. The text goes in as one
  paragraph with plain quotes and dashes.
- **Attach as File** makes the PDF Attach Files makes of a text file (pages as pictures where the OpenPMS API prints pictures only) and ticks Narrative. Where the claim's
  attachments are sent from another window (DentalXChange, EDS), the button is **Copy Text**: that window has a narrative of its own.
- **While a narrative is open with a text that went nowhere,** its claim is not saved, sent or closed: the narrative comes forward and says so. A text that was copied (**Copy Text**) went
  somewhere, and holds the claim up again only once it is changed.
- **Clinical notes need the Chart's permission** (Chart Module), in Edit Claim too.
- **A visit summary can be for an earlier visit:** the window lists the patient's visits. One day with nothing completed has no summary. Each visit has a window of its own, named by
  its day; the appointment it was opened from goes with the job only for its own day.
- **Medicines are checked in the whole summary.** In the aftercare every medicine, dose, and how often or how long one is taken is listed and confirmed one by one, whatever the notes
  say. In the rest one is not asked about only where the same phrase (the medicine with its dose and times, however written: "800 mg", "eight hundred milligrams") stands in a
  ticked text, in a sentence that speaks of no allergy or intolerance and has no "not" before it; a summary's own "do not take" is always asked about. How long to bite on the gauze and how often to rinse is no medicine's. A confirmation
  is for one place, of one medicine.
- **The practice's own aftercare** is kept for the procedure codes ticked (exams and X-rays not at first) and used at visits that had all of them; two texts can stand together. While
  it is used the language model is not asked for aftercare, and the tick for it names the procedures it says nothing about. **Stop Using This** gives it up. It takes the Setup
  permission, is logged by code without its words, holds at most about 4,000 characters, and is refused while it names the patient, or a medicine, a dose or how long to take one: what
  is right for one patient is no advice for the next. A text kept before that rule is used as it is, and its medicines are confirmed each time.
- **Without Feature `Aftercare` there is no visit summary.** An API without it writes general aftercare into the text like the rest, where no tick stands over it. Edit Appointment shows
  Visit Summary greyed with "Needs a newer OpenPMS API" under it (to users with Chart Module), and the Chart's Print menu says so in the item.
- **A summary may be used more than once** (printed, then filed); a narrative's and a letter's window closes when it did its work. A letter cancelled in its window is still in the draft's.
- **A job is closed whatever happens:** used, thrown away, replaced, or late. One the API could not be told of is noted in the dictation outbox (its number only) and closed by the next
  start. Documents are not counted in Dictations (n).
- **A job whose creation got no answer** (the API may have it, and the text in it) has no recording's name to be found by, as a dictation or a visit has. So a document's place carries a random
  number, `DocumentId`, beside its keys. The outbox notes the number (never the text), and each minute, also after the next start, looks for it among the user's jobs and throws the job
  away; after 15 minutes without one it stops looking. A program that crashes with a draft on the screen still leaves its job to expire after the practice's days.

## After the review (2026-12-22)

Changed after a review of the package, each with a test (`DocumentReviewTests`): the four words of the program's own and the API's `[patient]` left alone; no visit summary without Feature
`Aftercare`; medicines, doses and times as above; no medicine in Use This Next Time; marks by sentence, and nothing used with a word in brackets; a window for each visit; Copy Text and the
claim's Save; signatures; a creation without an answer. What Show first sends by itself: [SCRIBE-3](SCRIBE-3.md).

The API's Features `DocumentChange` and `PlaceholderKinds` are used since [SCRIBE-API](SCRIBE-API.md); the program is right without them.

## Not in this part

- Prescriptions of the visit are not among a summary's sources.

## Tests

`OpenPmsApiTests`: `DocumentDraftTests` (what is sent, privacy, hostile drafts, aftercare, drugs, jobs, every electronic format and claim form),
`DocumentReviewTests` (the review's findings), `DocumentDraftWindowGallery` (every state's layout and buttons; nothing goes out without its button). `FB2Tests`: `DocumentDbTests` (what is in each document's sources and what
never is, kept aftercare, two visits side by side, Edit Appointment with an older API, Edit Claim's note and attachment, the letter, the e-mail, the PDF).

## Gallery

G-SCRIBE-7, at 100% and 150%, fictional patients: the window's 29 states and Use This Next Time (`DocumentDraftWindowGallery`, `OPMS_DOCUMENTS_GALLERY`; run it alone), and where each
starts, before and after, and with an OpenPMS API without Feature `Aftercare`, with the letter (`DocumentGallery`, the same variable, on a scratch database). Approved by the owner on 2026-12-22 (the pictures shown on the page G-SCRIBE-FINAL).

Changed after the audit: Edit Appointment's button says Visit Summary, which fits it; the line over the text it was written from fits its row; a day with nothing completed says what to
do; the tick for the practice's own aftercare names what it has no text for.

## Still to try

A real language model behind the API: how long a document takes, whether it follows the line of Write Again, and how often the drug check asks about something harmless.
