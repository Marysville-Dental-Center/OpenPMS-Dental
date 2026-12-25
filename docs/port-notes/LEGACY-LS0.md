# LEGACY-LS0: the program's own claim connections never send twice, and never say sent when it did not go

The design: [legacy-claims-sending.md](../specs/legacy-claims-sending.md), slice LS-0 of its section 15; the bugs are numbered as in its section 13. It concerns practices with **Legacy Open Dental claims** on. With
the setting off, only "Edit Claim, whoever sends" below applies. No new operation, no schema change.

## The rule

A claim never goes out twice by itself, and is never marked sent when it did not go. A send can fail on two sides of the hand-over:

| Where it failed | What staff see | The claim | The file |
|---|---|---|---|
| Before: the receiver cannot have it | "Error sending." and the reason | as it was | removed, so nothing sends it later |
| After: nobody knows | "It is not known whether these claims were sent.", the reason, and what to look at first | stays Waiting to Send, **marked** | removed |

**Not listed is not "not arrived"** (owner, 2026-12-24): a clearinghouse, carrier or network can list a claim late. So when a claim is not there, the message says to ask them before it is sent again, and the question before a send
asks whether they said that they do not have it. The warning on the claim in Send Claims, and the transaction's note, say to ask, not to look. No text tells staff to send because a claim was not found.

**How a claim is marked** (`UnconfirmedSends`): it gets its transaction as a sent claim does, with the batch number and the text, and a note that starts with "May have been sent". So a later acknowledgment, 277 or ERA
finds it, and the history of Send Claims shows it. Send Claims shows the warning on the claim from the moment it is listed; before it is sent again, from Send Claims, Edit Claim or for the next insurance, a person is asked,
with No as the default. A predetermination that the program sends by itself is not sent again at all. The doubt ends with the next send, print or mailing, or when a person sets Claim Status to Sent.

**What counts as before:** the address not found, no connection, no secure connection, an HTTP status of 400 to 499, or an answer that refuses. Everything else is after: no answer in time, a connection cut off, an
answer that cannot be read, a server error (`ClaimHandOver.IsNotReached`).

## By connection

| Connection | Bugs | What changed |
|---|---|---|
| **MercuryDE, Denti-Cal** | 1 | Only the batch's own file is uploaded. Claim files of earlier batches, 10 minutes old or more, are moved to `NotSent` in the export folder and named in a message and the log; younger ones are another computer's and are left alone. A rename whose answer is lost: not known |
| **MercuryDE** | 10 | A report that fails to download stays on the server for the next time |
| **Denti-Cal** | 29 | After one failed download the later reports were fetched but left on the server, and imported again the next time |
| **WebMD (ChangeHealthcare)** | 3 | The program's exit code is read: anything but 0 is "not known". An error or a cancel after a good end no longer says "not sent". Its program uploads whatever is in the folder, so earlier files are moved aside first, before a retrieval too; with another computer's batch in the folder nothing is started |
| **ClaimConnect** | 2, 11, 32 | Only status 0 is sent (a blank or unknown one counted as sent); 1 and 2 are refusals; anything else after the upload is "not known". A file that cannot be deleted afterwards does not change that. An earlier file in the computer's folder is moved aside; it used to stop the batch, and both files were deleted. Each ERA is written to the report folder as it comes; when none is waiting, that is no error |
| **EDS, EDS Medical, Emdeon Medical** | 30 | An answer that is lost or cannot be read is "not known"; it was "Error sending", and the claims went again |
| **Lantek, Vyne Dental** | 31 | When their program does not start, the file is removed; it went with the program's next start |
| **Renaissance** | 9 | A claim whose file cannot be saved is not sent, and the batch's files saved before it are taken back; if Renaissance's program took one already: not known |
| **RAMQ** | 8, 33 | Not marked sent any more: the program has no upload to RAMQ and says so. **Chosen:** the file is still made, in the export folder, for the office to upload by hand, and staff set Claim Status to Sent then. Each claim keeps its transaction, for the numbers in the file and the copy of its text, with the note "Not sent" and the file's name. Without the folder nothing is written. A claim whose plan was dropped from the patient no longer stops the batch |
| **CDAnet** | 4, 18, 5, 16 | No answer within 120 seconds, an unreadable one, or a code that says the answer was lost: not known; the message is taken back from the service's folder, so it is not sent later. A rejected reversal is told. When a claim went and what followed failed (its secondary's send), Edit Claim ends as after a send; its Save used to put the claim back to Waiting to Send. Cancel at the warnings leaves Send working |
| Any | 28 | A clearinghouse without a format, and a plug-in's error after the hand-over, are told; nothing was said |

**Edit Claim** (15, 25): when the claim did not go, nothing in the security log says it did and the window stays open; when nobody knows, it closes, because Cancel on a new claim deletes it. The dates of a claim sent again are saved
once it went (`Claims.SetDatesResent`). "Upload successful." is shown after the claims are marked, no longer before.

## Edit Claim, whoever sends

Bug 15 was there with the OpenPMS API sending too (34): a refusal was shown, and Edit Claim then wrote "Claim sent from Claim Edit Window." and closed as after a send; Resend did not even tell the window. What follows a send is
now one table outside the window (`ClaimSendDecision`):

| What became of it | Log line | Dates sent and resent | The window |
|---|---|---|---|
| **Sent** | by whoever sent it, once: the API writes the same words itself, so both windows had doubled them (35) | as before, but after the send; the API dates its own | closes as after a send |
| **Not sent:** refused, stopped, a question cancelled | none | none | stays open; with the API sending, on the claim read again as it is stored now |
| **Not known** | none | none | closes: Cancel of a new claim deletes it |

**A lost answer of the API** (`ClaimsSendRouted.IsTakenAnyway`; Send, Resend, Send Claims, the next insurance's claims and predeterminations). The request went out and no answer came, the API failed while it worked (it hands the
batch over before it marks the claims), or its answer cannot be read. The program then looks: at the claim's sent transaction of the last seconds, then at its newest delivery. Either one means sent, and the claim leaves Send Claims' list.
Neither, after an error the API itself answered with: not sent. Otherwise staff read that it is not known, and to look at Claim Status in a few minutes. The transport tries a call twice; a lost first try counts although the second
was refused (`ApiUnavailableException.MayHaveReachedApi`). A send waiting in a queue at the API is sent, as before.

**When the API stops answering after it took the claim,** Edit Claim and Send Claims still finish: what only reads no longer needs its answer.

## Kept on purpose

- **"Claims Send Window" in the log for Edit Claim's plain Send through the API.** `sendClaims` writes those words whichever window sent; the program's second line is gone. A Resend has Edit Claim's words.
- **Dates after a refused Resend through the API.** The API saves the correction type and the dates before its own checks, so a refusal there leaves them; the window shows them as stored. It is the API's to change.

- **The bytes.** Every claim file, form post, SOAP message and SFTP name is what it was. MercuryDE's remote name has a counter for the files of one upload; it is now always 000.
- **WebMD's exit codes** are not documented in the code. Zero is taken as a good end, as is usual. If the program ends with another code after a good upload at some practice, its claims would be marked "May have been sent" each time: the message names the code.
- **RECS, Inmediata, AOS, ClaimX, NHS and connections with no bridge** still mark claims sent once the file is there: the file is what the program hands over, and it says so when the vendor's program does not start.
- **The program's own connection to the OpenPMS API** (its clearinghouse, with the setting on) is unchanged. An answer lost there still says "Error sending"; its own batch key settles that with LS-4.

## Seams for the tests

`ClaimHandOver.FuncPostForTests` (ClaimConnect's and EDS's posts), `ClaimHandOver.FuncSftpForTests` (`ISftpSession`, which `SftpSession` now implements), `WebMD.FuncRunForTests`, `Canadian.TimeSpanWaitForAnswer`; SOAP through the
existing `SoapCaller.HttpHandlerForTests`. All internal but `ISftpSession`. Tests: `tests/BCLAIMTests/LegacySend*.cs` and
`tests/OpenPmsApiTests/ClaimsSendOutcomeTests.cs`. What Edit Claim does after a send is tested as a table; that the windows use it is checked in their source, as they need the program.

## Proposed lines for the release notes

For practices with Legacy Open Dental claims on:

- **MercuryDE and Denti-Cal:** after a failed send, the next one no longer sends the failed batch's claims a second time. Old claim files found in the export folder are moved to its NotSent folder and named: look whether their claims still wait.
- **ClaimConnect:** when DentalXChange took the claims but its answer was lost or unclear, Open PMS says that it does not know, instead of "Error sending", and does not count an unclear answer as sent. ERAs already fetched are kept when the
  connection breaks off.
- **WebMD (ChangeHealthcare):** claims are marked sent only when its program ends well.
- **EDS and Emdeon Medical:** the same when an answer is lost.
- **Renaissance:** a claim whose file could not be saved is no longer marked sent.
- **RAMQ:** Open PMS cannot upload to RAMQ, and says so now. It makes the file for you to upload, and the claims wait until you set them to Sent. **Claims it marked sent before were not sent by it: check them with RAMQ.**
- **CDAnet:** when no answer comes, the claim's message is taken back and Open PMS says that it does not know whether it went; a rejected reversal is told.
- **MercuryDE and Denti-Cal reports:** one that fails to download is fetched the next time, and none is imported twice because of it.
- **Every connection:** a claim that may have been sent has a warning in Send Claims, and Open PMS asks before it is sent again.
- **Edit Claim:** the log says "Claim sent" only when it was, and a resent claim gets its new dates only then.
