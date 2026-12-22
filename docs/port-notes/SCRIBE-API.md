# Port note: SCRIBE-API, the speech part's five Features

Design: [scribe-orders-documents-visits.md](../specs/scribe-orders-documents-visits.md), section 4, and [scribe-1-dictation.md](../specs/scribe-1-dictation.md),
section 2 (Play). It completes [SCRIBE-3](SCRIBE-3.md) (drafts of a dictation) and [SCRIBE-7](SCRIBE-7.md) (documents). A feature of the fork's own (no Open
Dental code). Specification: OpenPMS-Dental-API 8a4a1db, `openapi/speech.yaml`. How-to: [dictate-a-note.md](../how-to/dictate-a-note.md),
[claim narrative](../how-to/write-a-claim-narrative.md), [referral letter](../how-to/write-a-referral-letter.md), [visit summary](../how-to/write-a-visit-summary.md).

## What each Feature does

An OpenPMS API lists its Features on `/speech/jobs`; `SpeechSetup` reads them with the sign-in's setup. Each is used by itself, and without it the program does what it did before.

| Feature | With it | Without it |
|---|---|---|
| `TemplateAnswers` | A prompt that takes several responses is sent as one (`Several`). An answer is the prompt's that has its place, and the responses that have theirs. Notes are dictated as `Note`, and any dictated note can be filled into a template, one from before drafts were turned on too | A prompt for each response, answered Yes; answers known by their texts; notes dictated as `Template` while drafts are on, and an older dictation cannot be filled into one |
| `Segments` | In the Dictation window a click in the text plays from that passage; the passage heard is underlined | Play, from the start |
| `DocumentChange` | Write Again sends the line as `Change` and the draft on the screen as `Previous`; the source text is the chart's alone | Both stand at the end of the source text, under headings of their own |
| `PlaceholderKinds` | What was taken out is named: `[birth date]`, `[phone]`, `[email]`, `[address]`, `[number]`, and `[patient]` for a name | `[patient]` for each |
| `Aftercare` | As in SCRIBE-7; a reason why it was withheld is shown | No visit summary |

## Where

| Part | Where |
|---|---|
| The Features | `SpeechSetup.HasTemplateAnswers`, `HasDocumentChange`, `HasPlaceholderKinds`; `SpeechClient.Feature...` |
| Prompts by place | `DictationDraftRequest.IsByPlace`, `DictationDraftReader.ReadAnswersByPlace` and `IsFor` |
| The passages, and the text's places while it is corrected | `DictationPassages` |
| The recording from a place on | `PcmWavFile.CutFrom`, `DictationAudio.From`, `DictationJobFlow.Play` |
| Clicks, and the line under the passage heard | `FrmDictation.Passages.cs`, `DictationMarkLayer.SetHeard` |
| What was taken out, by kind | `DraftPlaceholders` |
| Write Again, the line over a document's draft | `DocumentDraft.Write`, `GetDraftLine` |

## Choices

**A template's answers.**

- **A place that was not sent, or one that comes twice, refuses the whole draft:** the other answers may then be other prompts' too. A response's place that was not sent leaves that blank open, and the list
  says so; so does a pick list about which something unclear was said.
- **A draft kept on the job is used again only while its places mean the same:** the practice may have changed a list's order since. Each answer's text is compared with the response that has its place now.
  The texts are for that comparison only.

**Play from a passage.**

- **A click plays; nothing else does:** not the cursor moved by a key, not typing, not a selection (a double-click selects a word), not a click beside the text, not one on a line of To check. Play plays
  the whole recording, as before. A click elsewhere while it plays goes on from there.
- **In a draft** the click plays from the passage in which the first words of the sentence were said, those tinted in the dictation below. A sentence that nothing in the dictation says, and the auto note's own words,
  play nothing. In the dictation below, a click plays too.
- **A corrected text** keeps its passages through the typing. Words that were never said play nothing; so does a passage of which fewer than half of the words are left.
- **The API's list is checked:** every passage's words stand in the transcript after those of the one before, and the times are in order, else none is used (logged by the job's number, without a word). One that begins after
  the recording's end is left out. `End` is not used. The API's `Start` of a quote is not either: the passage at the quote's place says the same.
- **The file is read and checked whole at each click,** as for Play, and closed again before it plays, so nothing holds it when the job is closed.
- **Which passage is heard** goes by the clock from the moment the sound began, not by the sound card.

**Write Again.**

- **Each Write is still a job of its own:** ticks may have changed. The draft before goes along with the user's changes, the names in it turned back into the program's four words.
- **The line is cut at 500 characters** after its names were turned back, never within a word in brackets. A draft over 20,000 characters does not go along: the line alone does.
- **What only the line or the draft before says is not in the notes:** the marks and the check of medicines go by the chart's texts, as before. Aftercare is asked for with its own field at each Write; asking for it in the line does nothing.

**What was taken out.** Sent for documents, summaries and templates; not for a dictated treatment or a recorded visit. Every kind is marked, stops a document, and is never filled. `[patient]` alone keeps its words
("name or number"): a draft does not say whether the API that wrote it knew the kinds.

**Questions.** All of them are shown. In a document one that asks nothing (why aftercare was withheld, "Check paragraph 2: ...") says **Remark** beside it, not Question. When aftercare was asked for and none came, the line over the draft says so. A
document that came with questions and no text shows them, with an empty text to write or to ask for again; before, it was "No usable draft came back".

## For the other parts

- **Treatment (SCRIBE-4's window):** the API accepts Haderup's signs in a draft's teeth when the practice's numbering is Haderup, and looks for the quoted words without punctuation: "6-" is found where "6+" was said. On an item of a planned or completed
  treatment in that numbering the reviewer has to check the jaw, and the line says so: it is marked "Check the jaw: + is upper, - is lower" and not ticked until
  somebody ticks it or picks the tooth ([SCRIBE-4b](SCRIBE-4b.md)).
- **Recorded visits:** `Speech.Ambient.AgreeSeconds` and `Speech.Ambient.OtherPatientSeconds` are in the API's settings catalog, so Setup > Dictation lists them; the recording's part reads them. `Placeholders` is not sent for its note; its marks would know every kind.

## Tests

`OpenPmsApiTests`: `ScribeApiTests` (each Feature with and without it, hostile answers, the bounds, what is sent and logged), the clicks and the passage heard in `DictationDraftWindowGallery`, layouts in the three galleries.
The fake API (`FakeSpeechApi`) refuses each Feature's fields when a test takes the Feature away, as an older API does.

## Gallery

G-SCRIBE-API, at 100% and 150%, fictional patients: `DictationWindowGallery` (`dictation-31`), `DictationDraftWindowGallery` (`drafts-22` to `drafts-26`), `DocumentDraftWindowGallery` (`document-26` to `document-29`). Approved by the owner on 2026-12-22 (the pictures shown on the page G-SCRIBE-FINAL).

## Still to try

A real recording: how well the passage underlined keeps with the voice, whether passages are short enough to be worth a click, and whether a click that plays is in the way of correcting a text.
