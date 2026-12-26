# LEGACY-LS5: reports, attachments and eligibility

The design: [legacy-claims-sending.md](../specs/legacy-claims-sending.md), slice LS-5 of its section 15. It builds on [LEGACY-LS4](LEGACY-LS4.md), and like it does nothing at any practice until `forksetting` has the
second row (slice LS-8) and the API lists `ClaimsLegacySending`; the one exception is the attachments' save below, a bug fix at every practice.

## Who does what, by who sends

`ApiClaims.GetSender` answers all three questions.

| | The program owns the claims | The API keeps them, the program sends | The API sends |
|---|---|---|---|
| Reports and ERAs | fetched, filed and posted by the program | fetched by the program's connections, imported by the API | the API's alone |
| Attachments, once the clearinghouse has them | what changed, by the program | what changed, by `saveClaimEdit` | the same |
| Eligibility | the program's connection, its own rows | the program's connection; the API gives the number and writes the rows | `requestEligibility` |

## Reports

- The connections fetch into the report folder as before. `LegacyReports.ImportFiles` gives each file to `importLegacyReport` and moves it into `Archive_<year>` **after** the API has it. What
  `Etranss.ProcessIncomingReport` wrote, an ERA's automatic posting included, is the API's.
- One key for one file (clearinghouse, creation time, content), so a report whose answer was lost is not filed twice.
- Stays in the folder, with a message: a file still being written, one the API cannot read (`report_unreadable`) or that is too large; the others go on. The first file without an answer ends the turn.
- An archived name that is there already gets a number: a file that stayed would be imported each time.
- The API away: nothing is fetched, by hand or by the timer, whose turn is due again. What a clearinghouse gives only once would otherwise wait in a folder.

## Attachments

`ClaimAttachmentSave` is made before a window changes its claim: the five attachment windows, Edit Claim's validation for attachments, a medical EOB put on the dental claim. `Save` reads the claim as it is by then and puts on it
only what the window changed: a flag, the attachment ID, the narrative, a file more or less. While the API keeps the claims it goes through `saveClaimEdit` with the claim's ETag, and once more on the newer claim when
somebody saved in between. When it fails after the clearinghouse took the attachments, the window offers to try again and names the attachment ID, which nothing else keeps. The API asks for the permission Claim Sent Edit
when the claim was sent already, as for any other change of a sent claim.

**The bug** (45 in the design's list): these windows wrote the whole claim as they had read it, over what others changed meanwhile; with claims through the API into the database beside it.

## Eligibility

`LegacyRequests.RequestBenefits`: `beginLegacyRequest` (`Eligibility270`) gives the number once the request is known to be complete, the practice's own connection asks the payer, `finishLegacyRequest` records both texts,
the benefits page and the note. No answer or one that is not X12 is recorded as failed, without the connection's words. An answer that cannot be recorded is said so; asking again does no harm. Edit Insurance Plan waits
with a progress window.

**A difference:** ClaimConnect's benefits page that comes with the answer is kept with it, as before (`ResponseHtml`). The window of a stored 271 (Print) can also ask for the page later. While the program sends for the API, a
page asked for that way is shown and not kept, for no operation adds one to a stored answer. It can be asked for again.

## Tests

- `BCLAIMTests/LegacyReportsTests`, on a scratch database: the reports with the API in memory (order, dates, names, a lost answer, a file in use, the API away) and an eligibility request through a stand-in ClaimConnect, with
  checksums that show that the program writes nothing; both again as released.
- `BCLAIMTests/ClaimAttachmentSaveTests` and `OpenPmsApiTests/LegacySendApiTests`: the attachments' save with a change by somebody else in between, on both paths, and a claim that is gone; the report's request.
- `BCLAIMTests/LegacySendWindowTests`: which window asks who sends.
