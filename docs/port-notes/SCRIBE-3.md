# Port note: SCRIBE-3, drafts of a dictated note

Design: [scribe-structured-entry.md](../specs/scribe-structured-entry.md), section 5, and [scribing.md](../specs/scribing.md), sections 7 and 10. Built on
[SCRIBE-1](SCRIBE-1.md) (the flow and the Dictation window, [SCRIBE-1c](SCRIBE-1c.md)). A feature of the fork's own (no Open Dental code).
Specification: OpenPMS-Dental-API 4078a5a, `createSpeechDraft`. How-to: [dictate-a-note.md](../how-to/dictate-a-note.md),
[set-up-dictation.md](../how-to/set-up-dictation.md).

## What was built

| Part | Where |
|---|---|
| The operation, and `SpeechAccept`'s `DraftKind` with an accept, kept with it in the outbox | `SpeechClient.CreateDraft`, `AcceptJob`; `DictationOutbox.QueueAccept` |
| Whether the practice has drafts on: `Speech.DraftsEnabled`, with an API that serves the operation | `SpeechSetup.AreDraftsOn` |
| What is sent: the tooth numbering, and for a template the auto note's prompts | `DictationDraftRequest` |
| What comes back, read as untrusted text | `DictationDraftReader` |
| A draft's text with each sentence or blank, its words in the dictation and its mark, through the user's typing | `DictationDraftText` |
| As Dictated, Summary, Filled Template: asked, made, failed, dropped, corrected | `DictationDrafts` |
| What staff read | `DictationDraftTexts` |
| An auto note filled without its windows | `AutoNoteTemplate` (`Data Interface/`), sharing with `FrmAutoNoteCompose` how a response names an auto note (`AutoNotes.GetResponseText`, `GetNestedText`) |
| The window at Ready, and the marks over the text | `FrmDictation.Drafts.cs`, `DictationMarkLayer` |
| What a user sees first, and the auto note they used last | `DictationComputerSettings.GetDraftChoice`, `SetShowFirst`, `SetTemplate` ([a user's own choice](../specs/fork-settings-table.md)) |
| Choose Template: Auto Notes as a list to pick from, with nothing in it that changes them | `FormAutoNotes.IsPickOnly` |

The first six are in `OpenPmsDentalBusiness/Api/Speech/`, without a window. The program never calls the language model's provider: the
practice's OpenPMS API does (`NoHqTests`).

## Choices, and where they differ from the design

With an API that lists the Features `TemplateAnswers` and `PlaceholderKinds`, the first two points and the names in lists are different ([SCRIBE-API](SCRIBE-API.md)); what follows is for one that does not.

- **Notes are dictated as jobs of kind `Template` while drafts are on.** The API makes a template draft only of such a job, and a summary of
  either kind; which the user will want is not known when the recording is sent. A dictation made before drafts were turned on is a `Note`:
  Filled Template then says so, and a summary of it works. With drafts off, jobs are `Note` as before.
- **Several responses are several prompts.** The API's options allow one answer to a prompt, so a prompt that takes several is sent as
  one prompt for each response ("Anesthetic (Which anesthetic?): Articaine") with the only option Yes. Each response so has its own quotes. The
  answers are put in the practice's order with commas, as the prompt's window does.
- **Auto notes in auto notes go in the one request.** The blanks of a note that a response brings in are sent with the rest, named by the
  response ("After is Crown needed > Shade"), and used only when that response was answered. A note that brings itself in ends there.
- **The API's bounds:** at most 100 prompts and 100 responses each, 255 characters. What does not fit is not sent and stays open in the
  note; the auto note's own blanks come first. A longer response is sent cut, and stands for the whole one.
- **The patient's name in a list:** the API takes the patient's names out of the lists too, so for a patient named Crown the prompt Crown
  Shade comes back as "[patient] Shade". It is known again by its place, else by being the only one that fits; one that could be two is not used.
- **`[patient]` in a draft is marked:** it stands for something taken out before sending, and does not belong in a chart note.
- **Places are checked again:** a quote counts only when the transcript has its words where the API says. The transcript's places are carried over
  to the text shown (control characters out, new lines as Windows').
- **While a draft is made, or failed,** the dictated text is on the screen, read only, and the button says **Add as Dictated**. To correct it:
  Show, As Dictated.
- **Drafts are written from the dictation as transcribed.** The API has no operation that takes the user's corrections; the window says so when
  there are some.
- **Show first sends by itself** what the user chose to see first: with Summary or Filled Template each dictation's text goes to the provider as soon as it is ready. The preference says so
  beside itself, choosing it asks once, and so do the setting that turns drafts on and its question.
- **Marks:** a mark is cleared by changing its words, and only of what was changed: a text put in whole is compared with the one before sentence by sentence, then word by word
  (`TextChanges`). A window that closes without its user leaves the marks with the text for the next one (`DictationDraftTextKept`, in memory alone). Questions (the draft's own, and answers that are not the practice's) are in the list and are
  not asked about on Add to Note.
- **A draft on the job is used again** when the dictation is opened again: nothing is sent twice. A template's only for the same blanks.
- **The window is larger while a draft is shown** (640 x 600 at 100%), and stays so. With drafts off it is as it was.
- **Edit Setting** left gaps above and below a setting's description: the height it measured held the label's margin. Every described setting is
  laid out closer.

- **Auto Notes, when an auto note is picked in it** (Choose Template, and a procedure code's or a sheet field's auto note as before): its line "Select
  an Auto Note by double clicking." lay over the bottom of the list; the list now ends above it.

## Not in this part

- Play from a quote's words: built since ([SCRIBE-API](SCRIBE-API.md)).
- Efforts and fast output for each kind are settings of the API, edited in Setup > Dictation, Practice, as its catalog lists them.

## Tests

`OpenPmsApiTests`: `DictationDraftTests` (what is sent, privacy, every refusal, late and cancelled answers, marks, hostile answers, every type of
prompt, notes in notes, corrections, the host), `DictationDraftWindowGallery` (every state's layout and buttons, clicks and typing),
`DictationSetupGallery` (turning drafts on, Show first). `FB2Tests`: the visit's procedures in a filled template, never sent. `FORKSETTests`: the
user's rows. `DocumentReviewTests`: marks that outlive their window.

## Gallery

G-SCRIBE-3, at 100% and 150%, fictional patients: `DictationDraftWindowGallery` (opt-in `OPMS_DRAFTS_GALLERY`, 21 states; run it alone), Setup >
Dictation and Edit Setting (`DictationSetupGallery`, `OPMS_SCRIBE1D_GALLERY`: `computer1-drafts`, `practice-drafts`, `setting-drafts`), Choose Template
(`AutoNoteProceduresGallery`, `drafts-choose-template`). With the owner.

Changed after the audit: the words looked at are tinted, since a text box shows its selection only while it has the keyboard; the line over the text is
as tall as it is; the list fits its width; a marked place looked at keeps its own colour; a text kept after its dictation was closed elsewhere has no
tint; Edit Setting's gaps; the line under Auto Notes' list.

## Still to try

A real language model behind the API: how long a draft takes, how often a sentence is marked that is right, and how well the prompts' names say what a
blank is for.
