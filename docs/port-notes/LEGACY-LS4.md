# LEGACY-LS4: the program sends claims, the OpenPMS API keeps them

The design: [legacy-claims-sending.md](../specs/legacy-claims-sending.md), slice LS-4 of its section 15. It builds on [LEGACY-LS0](LEGACY-LS0.md) and [MAY-BE-WITH-PAYER](MAY-BE-WITH-PAYER.md).

**Off at every practice.** It takes effect only when `forksetting` has the second row `ClaimsLegacySendingOnly` = `1`, which no schema step of this release adds (slice LS-8), with **Legacy Open Dental
claims** on. The API must then list `ClaimsLegacySending`. Without the row the program asks nothing and does what it did, with the setting on and off.

## Whose the area is, and who sends

`ClaimsLegacySetting.GetOwner` reads the two rows as the API reads them; `ApiClaims.GetSender` answers for a send.

| Setting | Second row | The claims area | A send |
|---|---|---|---|
| off | any | the API's, once served | `sendClaims` |
| on, or no row of its own | none, or not `1` | the program's | as before |
| on | `1` | the API's, or refused: never written directly | the program, asking the API |

With the row there, an API that does not list the feature, no API address, or no answer refuses claims work ("This version of Open PMS needs a newer OpenPMS API for claims."). What only asks whose the area is
(`IsClaimsAreaServed`, `IsClaimsAreaTheApis`) needed no change. These ask who sends now: `Eclaims.SendBatch`, Edit Claim's Resend, Send Claims' checks, the list in Clearinghouses, the question before a claim
in doubt goes again, and the check of a predetermination the program sends by itself.

## A send

`LegacySender`, from `Eclaims.SendBatch` (Send Claims, Edit Claim's Send and Resend, the next insurance's claims, predeterminations):

1. The checks that need no number (sender, format, folder). A refusal here asks the API nothing.
2. **Begin.** Its questions are asked before anything goes: the next insurance's, and a claim that may be with the payer from the API's own earlier delivery (No is the default). A refusal is shown in the
   API's words. No answer: nothing goes.
3. The file, with the API's batch number. The bytes are those of before, for each connection. The claim's fee is no longer written to the claim here.
4. The hand-over.
5. **Result.** The API writes the transactions, the text, the claim's status and dates, the log line, and the receipt as no payment. The program writes none of it.
6. The claims of the next insurance that the API set waiting are printed or sent by the program, with a send of their own. The same holds for the question of every other operation that asks it.

**Every connection answers with one of three results** (`ClaimLaunchResult`): sent, not sent with the reason, or nobody knows. The static `ErrorMessage` of the connections is gone, but for the three whose report
retrieval still uses one (LS-5). `Eclaims.MakeFile` and `Eclaims.HandOver` serve both ways of recording a send.

**The OpenPMS API as the connection:** while the program runs, a lost answer is asked for again under the batch's own key, twice; then nobody knows.

## A stop

`LegacySendJournal` keeps one small file for each send in `%LOCALAPPDATA%\OpenPMS-Dental\ClaimSends`: the request's numbers and key, the send's number, the batch's file paths, and each step before it is taken,
written through to the disk. It goes when the API has the result. `LegacySendRecovery` reads what a program that ended left: with each heartbeat (3 minutes, so also after a sign-in) and before the next send.
It never sends a claim.

| The last step noted | What the API is told |
|---|---|
| asking | not sent, if a send was begun: found by its key, or for another user in the API's list |
| begun, or a file named for a connection that uploads | the file is removed; not sent |
| handing over | not known; a file still there is removed. The OpenPMS API as the connection: sent, when it has a delivery of the claim |
| known | that result, with the text from the archive copy |

- A line cut short by a power failure was about a step that was not taken.
- Without a note (the disk is full, another Windows user, the computer never comes back) the API's own clock makes the send not known after its time, and a person settles it.
- A note that can neither be written nor removed stops the send before the hand-over.
- A note removes only files with the names the program gives a batch's file.

## Requests

A claim's validation at ClaimConnect or XConnect goes through `beginLegacyRequest` and `finishLegacyRequest` (`LegacyRequests`): the API gives the number and writes the rows. A failure to record is logged and hides no
answer.

## Canada and RAMQ

Refused until LS-7, where their transaction begins (`Etranss.SetCanadianEtransFields`): claims, predeterminations, reversals, eligibility, outstanding transactions, reconciliations. The program does not start on a
computer set to Canada for such a practice, and says why.

## The version

With the second row there, the heartbeat says the program's version (`ProgramVersion`), through the API even while the workstations' rows are still the program's: the API takes a computer that says none for one
that writes claims itself, and closes the area. When the API is away the heartbeat is written as before.

## Bugs fixed on the way

Numbers 37 to 39 of the [design's list](../specs/legacy-claims-sending.md#13-bugs-found-on-the-way), at practices with the setting on today: Lantek's or Vyne Dental's program already running took the file and the claims
were sent again; an X12 file cut short by a full disk stayed for the vendor's program; Dutch claims' files stayed when a later one of the batch failed.

## Tests

- `BCLAIMTests/LegacySenderTests`: the API and the connection in memory. Every point where the program or the computer can stop, for a connection that uploads, one that takes files and WebMD, with the same and another
  user afterwards, a stop during the recovery itself, and a computer that never comes back: the receiver has the claim at most once, "not sent" is never said of what it has, and no file is left to go later.
- `BCLAIMTests/LegacySendAskingDbTests`, on a scratch database: 16 connections and formats get the same bytes as before, and checksums of the area's tables show that the program writes nothing; the two rows; Canada;
  the validations; the heartbeat.
- `OpenPmsApiTests/LegacySendApiTests`: the switch against the capabilities, the requests as specified, the refusals.
- The tests of LS-0 run unchanged in what they expect of a practice without the second row.

## What the next slices find

- **LS-5, reports:** `OpenPmsApiClearinghouse.IsClaimsAreaTheApis` still answers for the retrieval (`Clearinghouses`, Get Reports, `RetrieveReports`, the 270 window), so with the row there nothing is fetched and nothing
  written directly. `IsSendingTheApis` is the question to ask there, then `importLegacyReport`, for which `ILegacySendApi` has its place.
- **LS-5, eligibility:** `x270Controller` goes to `requestEligibility`; `LegacyRequests` takes the kind `Eligibility270`.
- **LS-6:** `ApiClaims.SettleLegacyClaimSend` and `ListLegacyClaimSendsOpen` are there and tested; no window calls the first. The texts of a send are in `LegacySender`, and the setting's line in Clearinghouses
  (`ClaimsLegacySetting.TextLegacyHelp`) is the old one.
- **LS-8:** the schema step, then the note in [api-migration.md](../specs/api-migration.md) and the documents the design's section 15 names.
