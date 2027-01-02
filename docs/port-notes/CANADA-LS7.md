# CANADA-LS7: claims to Canada's networks with the claims in the OpenPMS API

The design: [Canada's claims, the program's side](../specs/canada-claims-program.md), which carries out slice LS-7 of [Legacy Open Dental claims](../specs/legacy-claims-sending.md).
**Open PMS writes the files without the certification** by the Canadian Dental Association ([decision](../decisions/owner-questions.md#canadas-claims-go-out-without-the-certification-2027-01-01)). Edit Clearinghouse says so, and once more when such a
connection is switched on; no claim asks. Each message has the software number that the practice got from its network (field A06, kept in the clearinghouse's `ISA08`); without one no file is written, and the reason says so.
An OpenPMS API that doesn't list `ClaimsCanada` is asked for nothing of Canada's: 1.0.0 doesn't know it, and a later one lists it only while its own setting for Canada is on, which is off at first. The program does not start in Canada with such an
API, as before (`ClaimsLegacySetting.GetCanadaSendRefusal`).

## What was built

| Part | Where |
|---|---|
| The practice's software number, that there must be one, and that ITRANS 1 is no more: the one place, which every message passes (`Canadian.GetServiceFolder`) | `CdaCertification`, in `Eclaims/CdaExchange.cs` |
| A message as a file for the CDA service, its answer, and one that is found later | `Eclaims/CdaExchange.cs` (`CdaExchange`, `CdaLateAnswer`) |
| The note on this computer's disk: a message's number, type and text, and the carrier's answer, both protected by Windows | `LegacySendJournal`, `LegacySendRecovery` |
| Each message in two steps: what it is made of, read and checked (`Load...`), then its text from the API's numbers (`Make...`). Neither saves anything | `Canadian.cs`, `CanadianOutput.cs`, `CanadianMessageData.cs` |
| An answer read into the fields that the API records and posts | `CanadianAnswerReader.cs` |
| A claim, a predetermination, a claim to the second plan: through `LegacySender`, as every claim of the program's own connections | `CanadianSender.cs`; the window's part `FormClaimEdit.Canada.cs` |
| Reversals, attachments, eligibility, a mailbox's items, both reconciliations | `CanadianRequester.cs`, `CanadianOutput.Routed.cs` |
| The folder of a connection to Canada's networks: what it is for, and a button to choose it, in Edit Clearinghouse; **Use Claim Export Path** is not shown there, for it changes nothing. For the format Canadian also the software number, in the place of Location ID, and that Open PMS is not certified | `FormClearinghouseEdit.Canada.cs`, the words in `Canadian.TextServiceFolder` and `CdaCertification` |
| RAMQ's file | `RamqSender.cs`, `Ramq.cs` |
| The form of an answer: everything beside the answer is read once, before the window | `CcdPrintData.cs`, `FormCCDPrint.cs`, `Api/Claims/CanadaRows.cs` |
| A stored EOB entered by hand | `ApiClaims.PostCanadianEob`, `FormCCDPrint` |
| The start: an API without Canada's rules, and a practice and a computer of which only one is in Canada | `ClaimsLegacySetting`, `FormOpenDental` |

## Worth knowing

- **The order that keeps an answer.** The note says that the message is handed over before `input.NNN` has its name; the answer is in the note before `output.NNN` is deleted; the note goes only when the API has the answer. An answer that the API
  refuses over its fields is told again with its text alone, and is never given up after 30 days, as other notes are.
- **The setting Legacy Open Dental claims says nothing of Canada,** and a new practice has it off. So whatever the program does of its own sends asks `ApiClaims.HasProgramSends`, never the setting alone: a claim of which nobody knows whether it went
  is shown and settled (`LegacyOpenSends.IsUsed`, `LegacySendL.CanSendOrPrint`, `LegacySender.GetClaimNumsOpen`), and the timer fetches the networks' mailboxes (`Clearinghouses.RetrieveReportsAutomatic`).
- **A reversal has its claim's number,** so it has the same file name, and a message is known by its number and its type (`CdaMessage.IsAnsweredBy`). The form of an answer finds the message that was answered in the same way (`CcdPrintData.FindSent`).
- **What comes late is the API's to say.** An answer that is found after the window is gone goes to the API without a word of the program's. What it asks of staff (a claim rejected or wanted on paper, a payment that cannot be entered, a
  reversal that was not done) is an alert, and it opens the claim.
- **An answer that somebody else's note waits for** (another Windows user's, another computer's) is put aside as `unread-<number>.NNN` when a newer message needs the name, and its note finds it there. One that no note came for in 30 days is removed, as notes without an answer are.
- **The API says when a mailbox is done** (`IsLastItem`): when it is empty, and also after an answer that nobody can use, or from a carrier that takes no such request, which would come again for ever. The next item is asked for only after a finish that
  says it is not the last. Unless the mailbox was simply empty, staff read why it ended.
- **The API takes a result from the user who began,** and a mailbox's from anyone (403 `other_user` else). With somebody else signed in the note stays, and the first user's next sign-in on this computer brings the answer.
- **The birth date** is in every claim's message, in a question about eligibility and with attachments. For a user from whom it is hidden the API answers it (`ForClaim`) only for a claim that waits or a message that is begun, so the program begins first
  and reads it then (`CanadianBirthdates`): the message is begun and noted, but not made, let alone handed over. When it cannot be read, the message did not go, and the API is told so.
- **The checks of a Canadian claim stay the program's** (`Canadian.GetMissingData`), for it makes the message.
- **The path without the API** (`Canadian.SendClaim` and what follows it) stays for the tests, as every routed area's does. Its messages come from the same code.

## Corrected on the way

Numbers as in [the design's section 13](../specs/legacy-claims-sending.md#13-bugs-found-on-the-way). Each was seen to fail first.

| Bug | Test |
|---|---|
| 22 a refused claim left a transaction behind | `CanadaSendTests.AClaimThatCannotBeSent_IsNotEvenAsked` |
| 46 a notice opened where nobody is | `CanadaExchangeTests.ItemsInTheMailbox_AreToldOnlyWhereSomebodyIs` |
| 47 the second carrier's answer was lost | `CanadaSendTests.AnAnswerInsideTheAnswer_IsToldWhole` |
| 48 an answer that came late was deleted unread | `CanadaExchangeTests.AnAnswerThatComesLate_IsFound`, `CanadaSendTests.WithoutAnAnswerInTime_NobodyKnows_UntilItComes` |
| 49 an answer was deleted before it was stored | `CanadaExchangeTests.TheAnswer_IsInTheNoteBeforeItsFileGoes`, `CanadaSendTests.AnAnswer_IsToldOnceTheApiIsBack_AndOnlyOnce` |
| 50 the summary of a carrier, and of every carrier | `CanadaMessageTests.TheSummary_OfACarrier_AndOfEveryCarrier_IsAsked` |
| 51 a reversal without an answer was told as an error | `CanadaRequestTests.AReversal_TakenRefusedOrNotKnown` |
| 52 attachments that went were sent again | `CanadaRequestTests.AttachmentsThatWent_AreNamed_AndDoNotGoAgain` |
| 54 a remark was the name of a class | `CanadaAnswerTests.TheNotesOfVersion02_AreTheirText` |
| 55 one carrier's refusal kept the others' payments waiting | `CanadaRequestTests.ACarrierThatRefuses_DoesNotKeepTheOthersWaiting` |

53 is the API's.

A review of the finished code (2027-01-01) found these, each seen to fail before it was cured:

| What | Test |
|---|---|
| The second carrier's amounts could be written on the first claim: from the form of the answer inside the first one, and in the EOB that goes along with a second claim sent by hand | `LegacySendWindowTests.Canada_AnAnswerInsideAnother_IsNotWrittenOnTheFirstClaim`, `CanadaSendTests.TheFirstCarriersEob_GoesWithoutTheAnswerInsideIt` |
| On a full disk a message went without a note, or the note of one that had gone was deleted, and its answer's file with nobody to look for it | `CanadaExchangeTests.TheDiskIsFull_NothingIsHandedOverWithoutANote`, `TheDiskIsFullWhenTheAnswerComes_TheNoteStillLeadsToItsFile`, `LegacySenderTests.TheDiskIsFullAfterTheHandOver_TheNoteOfItStays` |
| The folder's drive goes away at the hand-over: told as not sent. Every connection that writes a file had it | `CanadaExchangeTests.TheFoldersDriveGoesAwayAtTheHandOver_NobodyKnows`, `LegacySenderTests.TheFoldersDriveGoesAway_NobodyKnowsWhetherTheClaimsWent` |
| The API does not take the answer's fields: the window said that the claim went, and the API that nobody knows | `CanadaSendTests.AnAnswerThatTheApiRefuses_IsNotLost` |
| A reversal that the carrier did was told under "Failed to reverse claim" while the API was away | `CanadaRequestTests.AReversal_TakenRefusedOrNotKnown` |
| A message 1000 numbers later took, or deleted, an answer that was not its own | `CanadaExchangeTests.AnOldMessagesAnswer_ThatComesMeanwhile_IsNotTaken`, `AnAnswerThatNobodyHasReadYet_IsKeptForItsNote` |
| An answer's file stayed in the service's folder after the API had it | `CanadaSendTests.OnceTheApiHasTheAnswer_NothingStaysInTheFolder` |
| RAMQ: a stop after the file was written, and the API heard that there was none | `CanadaRequestTests.RamqsFile_IsKnownAfterAStop`, which also holds that without room for the note there is no file |
| A printer that failed ended what follows a claim that went | `CanadaSendTests.WhatFollowsAClaim_GoesOnWhenAPrintFails` (the order of it is in `CanadianFollowUp.cs` now, apart from the window) |
| A number too long for its field was cut, and named another message | `CanadaSendTests.ANumberThatIsTooLongForItsField_IsNotSent` |

## Tests

- `BCLAIMTests/CanadaMessageTests`: 21 messages, byte for byte as the program wrote them before (`Golden/CanadaMessages.txt`).
- `CanadaExchangeTests`, `CanadaSendTests`, `CanadaRequestTests`: the CDA service is played by the test and the API is in memory; stops before, during and after the hand-over, an API that is away or refuses, one that does not know Canada.
- `CanadaAnswerTests`: what is read, held against the rows that `Canadian.EOBImportHelper` writes of the same answer.

**Not done:** the real service on a scratch database; Canada in the other areas (labs on claims and in estimates, statements); the guides for staff. **Cannot be done here:** a network's own answers, the CDA service itself, RAMQ.
