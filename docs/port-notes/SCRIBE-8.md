# Port note: SCRIBE-8, recorded visits

Design: [scribe-orders-documents-visits.md](../specs/scribe-orders-documents-visits.md), section 3, and [scribing.md](../specs/scribing.md), sections 9 and 10.
Built on [SCRIBE-1](SCRIBE-1.md) (recorder, outbox, folder, jobs) and [SCRIBE-3](SCRIBE-3.md) (drafts). A feature of the fork's own (no Open Dental
code). Specification: OpenPMS-Dental-API 64ebad2, `openapi/speech.yaml`: `listSpeechConsents`, `recordSpeechConsent`, jobs of kind `Ambient`, drafts of kind
`AmbientNote`, the settings `Speech.Ambient.*`.

## SCRIBE-8a: the part that needs no window

**Status: built, with no window or menu item**, so nobody can record a visit yet. In `OpenPmsDentalBusiness/Api/Speech/Visits/`:

| Part | Where |
|---|---|
| The practice's settings, and whether Record Visit is shown (`SpeechSetup.Visits`) | `VisitSettings` |
| The patient's answer in force; recording one; the consent line of Medical | `VisitConsents`, `VisitConsent` |
| What must be so before a visit is recorded, and which change of its appointment ends it | `VisitRules`, `VisitAppointment` |
| One recorded visit from Record Visit to its job: states, texts, buttons, every end | `VisitRecordingFlow` (`VisitFlowOptions`) |
| What every window's bar shows | `VisitIndicator` (`VisitRecordingFlow.Indicator`) |
| Recordings not sent; deleting what nobody agreed to | `VisitOutbox`, over `DictationOutbox` |
| The copy of a long file; the steps to its job | `VisitCopier`, `VisitSender` (a `DictationSender`) |
| The note read as untrusted text; its review; the text for the group note | `VisitNoteReader`, `VisitNoteReview`, `VisitNoteText` |
| What staff read | `VisitTexts` |

Shared classes changed, dictation's behaviour as it was: `DictationSender` can be derived from (the copy, the place, the refusals); `DictationUnsent` has
`IsAgreed` and `BytesCopied`, written for visits only; an accept may name the kind `AmbientNote`; `DictationDraftReader`'s checks are shared inside
the assembly.

## The rules, and what keeps them

- **Nobody is recorded who has not agreed.** The settings and the patient's answer are read from the API at each start, never from memory. No
  answer, another patient's answer in the list, or no reply: no recording. After **Agreed** is saved everything is checked again, the answer
  itself too. A decline stands even when the text has changed since; only a new answer ends it.
- **Whoever says no is not recorded, and nothing of them is kept.** The file of IDs says from before the microphone opens that nobody has agreed.
  Until "Did everyone agree?" is answered Yes, each end deletes the recording: No, no answer (2 minutes, besides the time to read the
  announcement), log off, the program closing, the microphone lost, a full disk, the appointment moved. What a crash leaves is deleted by
  `VisitOutbox.Tidy`, whoever signs in next; so is a file another program held. `VisitSender` refuses a recording without the Yes, whoever gives it one.
- **A decline that comes later** (the front desk, while it records or before it is sent) deletes the recording everywhere: here, in the dictation
  folder, and the job if there is one. The answer is read every minute while it records, and again before it is copied.
- **It never runs on unnoticed or into another patient's visit:** the bar's data, the limit (warned 5 minutes before), the appointment read every 30
  seconds, the question when another patient is opened, and the end at log off.
- **Codes, teeth, surfaces and numbers never become data:** what leaves the review is `VisitNoteText`, a text and its job's number (a test looks at the types).

## Choices, and where they differ from the design

- **The consent text's version is not among the settings' values:** the API counts it, so it is in the catalog's entries (kind Derived). It is read
  before the text, so an answer to a text changed in between is refused (`consent_text_changed`) and the new text is shown.
- **Needed besides the consent text:** an announcement (it is read aloud every time, and the practice words it), and drafts turned on (without them
  no note could be written, so nobody is recorded for nothing).
- **Nothing is asked when the microphone is lost or the disk is full after the Yes.** A dictation asks whether to send what there is; a
  conversation cannot be said again, so what was recorded is sent and staff are told at what minute it ended.
- **Another patient opened, and nobody answers for a minute: it is paused.** Back at its own patient, Resume goes on. **Keep Recording** holds
  while that patient stays selected, 5 minutes at most (`VisitFlowOptions.OtherPatientKept`); opened again later, it may be their own visit, so it is asked again.
- **Recordings not sent are in a folder of their own** (`%LOCALAPPDATA%\OpenPMS-Dental\Visits`), so that no list of dictations offers one, that of an
  earlier version of the program included. The days kept are dictation's.
- **The copy starts when the recording is over.** It goes through one buffer of 1 MB, is put on the folder's disk every 16 MB and noted, and goes on
  from there after a failure; a copy that went on is read back whole and compared before it counts. One that is not the recording's
  beginning is made anew. What could not be sent is tried again each minute.
- **A provider hidden since the visit began** is left out of the job instead of asked about.
- **Stop and delete** at any time after the Yes. While the API does not answer, the recording is deleted now and its job later (`Tidy`),
  also a job it became just as it was thrown away (`VisitOutbox.DiscardJob`, noted before the API is asked).
- **The note's sections** are ticked one by one, or together where nothing in them is marked; one with a sentence not found in the conversation
  asks when it is ticked. Changing a section takes its tick away, and the marks of the sentences changed; the others are there in the next window too when this one closes
  without its user. A section with no words is not in the note. Questions hold nothing up.
- **A sentence that would read as an auto note's prompt** in the group note is left out, with a line that says so.
- **The job is accepted by the note as it was saved,** as a dictation is (`DictationNoteInserts`, `DictationOutbox.QueueAccept` with the kind `AmbientNote`).

## For the part with windows

- One `VisitRecordingFlow` at a time, held by the host and not by a window: call `Tick` about ten times a second, `SelectPatient` on each change of
  patient, `ReadAppointment` on an appointment's signal, `ReadConsent` on `speech.consent.recorded`, `Dispose` before the API's session ends,
  `Dispose(ProgramClosing)` when the program closes. The bar is shown wherever `Indicator.IsShown`.
- At each sign-in and each minute `VisitOutbox.Tidy`, off the UI thread; at sign-in then `Purge` and `GetUnsent`, to offer (`OpenUnsent`).
- Dictation, voice charting and observations ask `BeginOther` before they open the microphone and call `EndOther` when they are done; `FuncOtherRecording`
  says when one of them is under way.
- Leave `VisitOutbox.GetDiscards` out of the list of dictations: jobs thrown away that the API did not take yet.
- A visit's job is in the list of dictations too: `VisitNoteReview.IsVisit` says which, and its **Open** belongs to the review.
- **Play** is not there for a visit: `DictationFolder.ReadForPlayback` reads at most 30 minutes, whole, into memory.
- Medical's consent line: `VisitConsents.Read` and `Record`, `VisitConsent.GetLine`.

## Tests

`OpenPmsApiTests`, with the fake API and no window: `VisitConsentTests` (the settings, answers in every order, hostile answers, each check, the question),
`VisitFlowTests` (every end before and after the Yes, a crash at each moment, another patient, other uses of the microphone, the bar, the log and the
files), `VisitSendTests` (90 minutes through a small buffer, a copy cut off, changed or gone, a crash at each step, each refusal, a decline before
and while it is sent), `VisitNoteTests` (hostile notes, the ticks, the text, the accept).

## Still to try

A real microphone for an hour; a real consultation, and how much of its note is marked. The practice's texts are its own to write, with legal
advice: recording laws differ by state.
