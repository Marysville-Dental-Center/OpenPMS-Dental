# Legacy Open Dental claims: sending only (LEGACY-SEND)

Status (2026-12-27): **slices LS-0, LS-4, LS-5 and LS-6 built** ([port notes](../port-notes/LEGACY-LS0.md), [LS-4](../port-notes/LEGACY-LS4.md), [LS-5](../port-notes/LEGACY-LS5.md), [LS-6](../port-notes/LEGACY-LS6.md)); with the version that works through the OpenPMS API they are in force: whatever the setting, the API makes, keeps and changes the claims, and the setting says only who sends them. The guide for staff: [send claims through your own clearinghouse connection](../how-to/send-claims-through-your-own-clearinghouse.md). The owner, 2026-12-22: "no. Just lagacy sending claims stay in the program. Everything else go to API"
([decision](../decisions/owner-questions.md#legacy-open-dental-claims-is-for-sending-only-2026-12-22)). Part of [the full move](api-migration.md), section 3; it changes
[claims-move-program.md](claims-move-program.md), which describes the released program. The owner answered the questions of section 11 the same day, and
the API's session those of section 12 the day after.

Read from the program's code at `16e1bd658`, the specification at `b6429d1` and the service's code at `363547e`. File names in the text are short; the folders:

| Short name | Folder |
|---|---|
| `Eclaims.cs`, `Canadian.cs`, `CanadianOutput.cs`, `ClaimConnect.cs`, `WebMD.cs` and the other connections, `x270Controller.cs`, `x837Controller.cs`, `OpenPmsApi*.cs` | `OpenPmsDentalBusiness/Eclaims/` |
| `Etranss.cs`, `Claims.cs`, `Clearinghouses.cs`, `PredetPreAuths.cs` | `OpenPmsDentalBusiness/Data Interface/` |
| `ApiClaims.cs` | `OpenPmsDentalBusiness/Api/` |
| `Claims*Routed*.cs`, `ClaimsLegacySetting.cs`, `ClaimsNextInsurance.cs` | `OpenPmsDentalBusiness/Logic/` |
| `X837_5010.cs`, `X837_4010.cs`, `X270.cs` | `OpenPmsDentalBusiness/X12/` |
| `Form*.cs`; `ClaimL.cs` | `OpenPmsDental/Forms/`; `OpenPmsDental/Logic/` |
| `*.rs` | the service's repository (`crates/...`) |

## 1. The rule (decided)

| | Setting off | Setting on |
|---|---|---|
| Sending a claim, and fetching reports and ERAs | the API | **the program, through its own connections** |
| Making, editing and deleting claims, estimates, payments, tracking, holds | the API | the API (today: the program) |
| Procedures, appointments, treatment plans, insurance setup | the API, once moved | the API, once moved |

`claim`, `claimproc` and the rest of the area then have one writer at every practice: the program talks to the payer, the API writes. Nothing changes at a practice with the
setting off.

**The two calls (decided).** A claim must never go out twice by itself, also when the program or the computer stops between the payer having it and the API knowing. So the
program asks first:

1. **Begin.** The API checks, gives the numbers, writes the `etrans` rows and marks the claims as being sent. A refusal sends nothing.
2. The program builds the file and sends it through its connection.
3. **Result.** Sent, not sent with the reason, or unknown. With no result the claim is "being sent, unknown", which a person settles. It is never sent again by itself.

**One correction to the first draft.** It said Begin checks what the API's own sending checks, "the claim's data" included. The API can check only the data of the formats
it builds: its validation refuses any clearinghouse that is not the OpenPMS API connection, and any format but the 5010 (`claims/x837/validate.rs`, `check` and
`missing_data`). So the checks of a connection's own format stay in the program and run before Begin, as today (`Eclaims.GetMissingData`, Eclaims.cs:284-363; XConnect;
EDS); Begin checks everything that does not depend on the connection (section 6.2).

**With the feature `ClaimsLegacyFiles`** (owner, 2026-12-28: one maker of the files) the API makes the formats of the program's own connections too, checks their data (`validateClaims`), and
answers Begin with the finished files (`WithFiles`). The program then reads, checks and writes no claim: it names the files, saves or uploads them, and says what became of them. It asks for this
once the claims are read through the API; until then, and with an API without the feature, the paragraph above holds ([READS-RD6](../port-notes/READS-RD6.md#18-insurance-claims-as-built)).

## 2. How a claim is sent today with the setting on

> Sections 2 to 4 describe the program before this change, when it wrote the claims into the database itself. They are kept as the ground of the design. What holds now is in sections 1 and 6 to 10.

### 2.1 The paths

| Path | Where | What it checks right before |
|---|---|---|
| Send Claims, E-Claims (and a clearinghouse from its menu) | FormClaimsSend.cs:740-891 -> `ClaimL.SendClaimSendQueueItems` (ClaimL.cs:1040-1124) -> `Eclaims.SendBatch` | validation of the selection (FormClaimsSend.cs:928-1002), XConnect and EDS, then one clinic, clearinghouse, MedType, `NoSendElect` (ClaimL.cs:1045-1102). **Not** the claim's status now |
| Edit Claim, Send and Resend | FormClaimEdit.cs:3157, 3443 -> `SendClaim` (3254-3378) -> `Eclaims.SendBatch` (3371) or `SendClaimCanadian` (3361) | the window saved first (3279); held in process (3258); `NoSendElect` (3289-3297); missing data; ClaimConnect's validation (3322-3358) |
| Edit Claim, Send Now after a failed delivery | FormClaimEdit.Delivery.cs:131-146 | the same `SendClaim` |
| The next insurance's claims, "Send ... now" | `ClaimL.PromptForPrimaryOrSecondaryClaim` (ClaimL.cs:883-998), after a send, a print, a payment or an ERA | XConnect and EDS filters (954-956), then `SendClaimSendQueueItems` |
| Predeterminations the program sends by itself | `PredetPreAuths.Send` (PredetPreAuths.cs:209-251), from the Treatment Plan module and its catch-up | status `W` (215), an 837 format, missing data (234) |
| A preauthorization made in the Treatment Plan or the Chart by hand | waits in Send Claims, or Edit Claim's Send | as above |
| Printing | Send Claims (FormClaimsSend.cs:643), Claim Print (FormClaimPrint.cs:4985), Edit Claim (FormClaimEdit.cs:3147), the next insurance's print (ClaimL.cs:994), a mailing (OpenPmsApiClaimsToSend.Mail.cs:281) | none |
| Retry of a failed delivery (the OpenPMS API connection) | OpenPmsApiClaimsToSend.Retry.cs:192-240 | the API's own |
| Canada: claim, predetermination, COB | only Edit Claim: `Eclaims.SendBatch` refuses the Canadian format (Eclaims.cs:60-63) | `Canadian.SendClaim`, section 2.4 |
| Canada: reversal, attachments | FormClaimEdit.cs:3482-3519, 3175-3210 | section 2.4 |

### 2.2 What a batch writes, in order (every format but Canada's and RAMQ)

| # | Write | Where |
|---|---|---|
| 1 | Edit Claim only: the whole claim as the window holds it, also the correction type and the dates resent, before anything is sent | FormClaimEdit.cs:3274-3279, 3452-3461 |
| 2 | `clearinghouse.LastBatchNumber` + 1 (999 wraps to 1), read and then written; kept also when nothing is sent | Eclaims.cs:78; Clearinghouses.cs:109-140 |
| 3 | While the 837 is written: the whole claim, when its fee differs from the sum of its rows | X837_5010.cs:670-672; X837_4010.cs:661-663 |
| 4 | The file in the export folder and its copy in `archive` | x837Controller.cs:136-154 |
| 5 | **The payer's or the vendor's program gets it** (the table below) | Eclaims.cs:105-214 |
| 6 | One `etransmessagetext` (the 837; the word "Sent" for Renaissance and Dutch) | Eclaims.cs:230-232 |
| 7 | Per claim: `claim` `S`, `DateSent` the server's date, `DateSentOrig` the first time, unless the claim is `R` or `I` | Etranss.cs:499-503; Claims.cs:537-548 |
| 8 | Per claim: an `etrans` (`ClaimSent` or `Claim_Ren`, both carriers, batch number, user), then its message text number | Etranss.cs:497-505; Eclaims.cs:249-250 |
| 9 | The OpenPMS API connection only: the 999 imported (section 3) | Eclaims.cs:255-258 |
| 10 | The claim received as no payment, when the practice does that, with its rows, a log line and the next insurance's estimates | Claims.cs:1911-1970 |
| 11 | Security log `ClaimSend` per claim: "Claim sent from Claims Send Window." or "... Claim Edit Window." | FormClaimsSend.cs:873; FormClaimEdit.cs:3376 |

Everything after step 5 can be lost while the payer has the claim. A send writes nothing to `claimtracking`, and to `claimproc` only in step 10. Edit Claim then brings the
blue book's rows up to date (FormClaimEdit.cs:4576), sent or not.

**RAMQ is the other way round:** the claims are marked sent and their `etrans` written first, then the XML is made (Ramq.cs:26-31, 157-164), then a zip (170-187), and
nothing uploads it (211-217).

### 2.3 Connection by connection: what "sent" is worth

"Before" and "after" say on which side of the hand-over a failure can fall. After it, today's program calls the claims unsent although the receiver may have them.

| Connection | Hand-over | Failure told as "not sent" although it is after the hand-over |
|---|---|---|
| None, Renaissance's program, PostnTrack (`AttemptLaunch`, Eclaims.cs:263) | a file; the user's program started if there is one | none: always "sent" once the file is there |
| ClaimConnect (ClaimConnect.cs:43-238) | HTTPS upload, answer with a status | the answer lost or late (187), longer than 300 characters (196), a parameter it does not know (215), the uploaded file or its folder not deletable (229-230) |
| WebMD (WebMD.cs:20-118) | its program uploads the folder; the exit code is not read | a cancel or an error while cleaning up after the program ended (76-102) |
| MercuryDE (MercuryDE.cs:119-155), DentiCal (DentiCal.cs:131-171) | SFTP: temporary name, then rename; **every** file in the folder goes | a cancel or an error after the rename (MercuryDE.cs:146-153, DentiCal.cs:167-168) |
| Emdeon Medical (EmdeonMedical.cs:20-65) | SOAP, answer with a code | the answer lost (44) |
| EDS, EDS Medical (EDS.cs:95-140, EdsMedical.cs:32) | HTTPS, answer in XML | the answer lost or unreadable (122-128) |
| RECS, Inmediata, AOS, ClaimX (Eclaims.cs:126-157) | a file; their program started | none: "sent" also when their program does not start, with a message |
| Lantek, VyneDental (Eclaims.cs:194-205) | a file; their program started | their program does not start: "not sent", and the file stays |
| NHS (NHS.cs:26-31) | a file | none |
| OpenPMS API (OpenPmsApiClearinghouse.cs:148-163) | `submitClearinghouseBatch`, keyed by batch number and content | the answer lost; the same key gives the first answer again |
| Canada (`Canadian.PassToIca`, Canadian.cs:1568-1767) | a file the CDA service picks up; the answer in a file within 120 seconds | no answer in time (1663-1674), an unreadable one (1677-1682, 1762-1764) |

What the outside programs do with a file, whether a vendor drops a batch it already has, and what WebMD's exit codes mean cannot be found out from the code.

**Writes to the claim before a send.** Attachments sent to DentalXChange or EDS put the attachment ID, the narrative, the flags and the `claimattach` rows on the claim, as
separate acts of the user before the send: FormClaimAttachment.cs:712, 735, 749, 853; FormClaimAttachPasteDXC.cs:257, 353; FormClaimAttachSnipDXC.cs:330, 412;
FormImagePickerDXC.cs:206, 393; FormClaimAttachHistory.cs:61, 272; Edit Claim's flags after its validation, FormClaimEdit.cs:4509, 4523, 4532. All write the whole claim
row. ClaimConnect's validation takes a batch number and writes an `etrans` with its text (ClaimConnect.cs:369-432, 831-848); XConnect's writes two (1410-1438). Neither
happens inside `Eclaims.SendBatch`.

### 2.4 Canada (CDAnet)

`Canadian.SendClaim` (Canadian.cs:47-1126), one claim, waiting on the UI thread:

| # | Write | Line |
|---|---|---|
| 1 | The request's `etrans` with the next `OfficeSequenceNumber` (highest in the table + 1) and carrier counters; before most of the checks | 88-159, 1130-1141; Etranss.cs:352-427 |
| 2 | The message handed to the CDA service, the answer awaited | 889 |
| 3 | An answer: the claim `S` with its dates, whatever the answer says, a rejection (`R`) too. An error: `etrans.Note` "failed", an `AckError` row, the claim as it was | 901-921 |
| 4 | An answer inside the answer, for the same carrier: posted first | 930-960 |
| 5 | The answer's `etrans` and text, the request's text and link | 961-965 |
| 6 | **An EOB (type 21) or predetermination EOB (23), when benefits are assigned and the clearinghouse takes EOBs: the payment posted** (section 7), log `InsPayCreate` | 969-982 |
| 7 | `CanadaTransRefNum` from the answer, unless rejected; the whole claim | 983-998 |
| 8 | Printed. After an EOB with a second plan: the secondary claim made, then sent (this same method again), or printed, or answered from the embedded message | 999-1125 |

`CanadianOutput`: a reversal (554-737; then Edit Claim clears `CanadaTransRefNum`, FormClaimEdit.cs:3511-3516), attachments (27-208), eligibility (212-497), payment and
summary reconciliations (to 983) and the request for outstanding transactions (1050-1319) each write a request row with its sequence number, the answer's row, both texts
and the link. Only the last one writes to a claim: section 3.

## 3. How reports and ERAs come in today with the setting on

| Path | Where |
|---|---|
| By hand: Send Claims, Reports (Get Reports) | FormClaimReports.cs:59-139 -> `Clearinghouses.RetrieveAndImport` (Clearinghouses.cs:827-876) |
| Each time Send Claims opens: the report folder is imported, nothing fetched (not with random keys and clinics) | FormClaimsSend.cs:108-115 -> FormClaimReports.cs:43-57 |
| Automatic, on the report computer: every interval or at a set time | FormOpenDentalThreads.cs:238-272 -> `RetrieveReportsAutomatic` (Clearinghouses.cs:488-630) |
| Canada, automatic: outstanding transactions of each office number | Clearinghouses.cs:594-618 -> `CanadianOutput.GetOutstandingForDefault` |
| Canada, by hand: Send Claims, Outstanding, Payment and Summary Reconciliation | FormCanadaOutstandingTransactions.cs:82, FormCanadaPaymentReconciliation.cs:80, FormCanadaSummaryReconciliation.cs:85-99 |
| The OpenPMS API connection's reports, when the API does not import them itself | OpenPmsApiClearinghouse.cs:175-250 |

A connection writes what it fetched as files into the report folder; `ImportReportFiles` (Clearinghouses.cs:750-824) moves each into `Archive_<year>` and gives its text to
`Etranss.ProcessIncomingReport` (Etranss.cs:542-767), which writes:

| Report | Writes |
|---|---|
| Any | an `etransmessagetext`, then an `etrans` of its type, dated by the file's creation time |
| TA1 (551), text or unknown X12 (758, 763) | nothing more |
| 997, 999 (557-628) | `AckCode` and `AckEtransNum` of the batch's `etrans` (same clearinghouse and batch number, 14 days back, none yet); partly accepted: by `TransSetNum` |
| 277 (629-680) | the same per claim found, over an earlier one; `claim.OrigRefNum` when empty ([payer's claim number](payer-claim-number.md)). Which claim an answer is about, and what counts as a status: [status answers](claim-status-answers.md) |
| ERA 835 (682-756) | an `etrans` per transaction, `etrans835attach` for the claims found, `AckCode` `A` on their sends; then **posted at once** when the carriers' or the practice's ERA setting is fully automatic (771-790, 819-879): `claimproc`, `claim`, `claimpayment`, a deposit, `etrans835`, logs |

Canada's outstanding transactions are fetched one at a time, and each item leaves the carrier's mailbox when it is fetched. For the claim it belongs to: `A` receives it,
`H`, `B`, `C`, `N` set it `S`, an EOB is posted (CanadianOutput.cs:1213-1303).

## 4. Resend, undo, print, "sent" by hand, corrections, holds

| Case | Today with the setting on | After |
|---|---|---|
| **Resend** (Edit Claim) | sets the correction type or the dates and saves, then sends (FormClaimEdit.cs:3443-3465) | the window saves without the dates; Begin with `IsResend` and, for a replacement, `AsReplacement`; the dates are written with Result. *Deviation (a bug of the program):* it does so too for somebody who may send but no longer change the claim. The window saved nothing for them, so their replacement went as a second original and the day of the resend stayed empty ([row 19](../port-notes/MA-ROUTE-CLAIMS.md)) |
| **Send on a claim already `S`**, or on one that is `R` because its newest send received it as no payment (the patient gets the benefits) | sends it again without asking | refused, `already_sent`, as with the setting off, but for a claim whose last answer was a rejection or whose send was reversed (Canada). A claim that is `R` from an entered payment is not concerned, and Resend sends both again on purpose. The case of `R` was missing in the API, in its own sends too: two people with the same claim open sent it twice (found in the [trial](api-trial.md), 2026-12-26) |
| **Replacement or void** | the correction type picks CLM05-3 (X837_5010.cs:655-664), the payer's number goes with it | `AsReplacement` in Begin, or as the claim is saved; the API writes it before the file is built |
| **Undo** (Send Claims' history) | the claim to `W` whatever it was; the `etrans` stays (Etranss.cs:447-469) | **undoClaimSends**, as with the setting off; refused while the claim is being sent or unknown |
| **Printed** | `SetClaimSentOrPrinted` with `ClaimPrinted` | **markClaimsPrinted** as it is: no two calls. The paper is in the user's hand, and a missing mark leaves the claim waiting, which staff see |
| **Printed because the payer's answer says so** (Canada, `M`) | inside the send (Canadian.cs:911-913) | after Result, else the print would be refused as "being sent" |
| **"Sent" picked in Claim Status** | the window's save, no `etrans` | **saveClaimEdit**, as with the setting off; refused while being sent |
| **Seat hold** ([seat-date-claims.md](seat-date-claims.md)) | not there: the program's own New Claim makes none | shows at every practice. Begin refuses a waiting claim (`claim_seat_held`). **Released, it goes to Waiting to Send and stays there: a person sends it** |

## 5. What an operation covers already, and what it does not

| Write | Operation | Limit with the setting on |
|---|---|---|
| Making, editing, deleting, splitting, paying, tracking claims; estimates | those of [claims-move-program.md](claims-move-program.md), section 4 | `409 claims_owned_by_program` today; to be answered |
| Attachment ID, flags, narrative, attachments (section 2.3) | **saveClaimEdit** (`ClaimUpdate` has `AttachedFlags`, `AttachmentID`, `Narrative`; `claimattach` with `ImageReferenceId`) | send only these fields, with If-Match, never the whole claim. A failure after the vendor took the files must show the attachment ID |
| Batch number, `etrans`, message text, claim sent | **sendClaims**, **resendClaim** | the API's own sending: stays refused, with a new code `claims_sent_by_program` |
| The checks | **validateClaims** | answers "the program sends it" for every other connection; the program keeps its own checks (with the feature `ClaimsLegacyFiles` it checks these too) |
| Marked sent outside | **markClaimSent** | no batch number and no text; not used for this |
| Undo, print | **undoClaimSends**, **markClaimsPrinted** | to be answered |
| Eligibility | **requestEligibility** | sends only through the API's own clearinghouse, whatever the practice's default for eligibility is |
| Reports, ERAs | the jobs `ReportImport`, `EraPosting` | only the API clearinghouse's own; no operation takes a text |
| Canada: numbers, answers, EOB, reversal, secondary | none | new |
| Rows of a validation (ClaimConnect, XConnect) | none | new |

## 6. The new operations

Names in the specification's style; all in the feature **`ClaimsLegacySending`** on `/claims`, all with `Idempotency-Key` (every `POST`), all refused with `409
claims_sent_by_api` while the setting is off. Not for Canada's formats (corrected 2027-01-01): the program sends those whatever the setting says, for only the CDA service on a computer reaches the networks.

| Operation | Path | Permission |
|---|---|---|
| **beginLegacyClaimSend** | `POST /claims/LegacySends` | `ClaimSend` |
| **finishLegacyClaimSend** | `POST /claims/LegacySends/{LegacySendNum}/Finish` | `ClaimSend` |
| **listLegacyClaimSends**, **getLegacyClaimSend** | `GET /claims/LegacySends` (`State`, `ClaimNum`), `GET .../{LegacySendNum}` | `ClaimSend` or `ClaimView` |
| **settleLegacyClaimSend** | `POST /claims/LegacySends/{LegacySendNum}/Settle` | `ClaimSend` |
| **beginLegacyRequest**, **finishLegacyRequest** | `POST /etranss/LegacyRequests`, `.../{LegacyRequestNum}/Finish` | by kind, section 6.6 |
| **importLegacyReport** | `POST /etranss/ImportReport` | any signed-in user (section 11, 2) |
| **postCanadianEob** | `POST /etranss/{EtransNum}/PostEob` | `InsPayCreate` |

### 6.1 The states of a send

| State | Meaning | `claim.ClaimStatus` | `etrans` |
|---|---|---|---|
| `Sending` | Begin answered; the result is awaited until `DateTimeExpected`, 15 minutes later | unchanged | written, note "Being sent" |
| `Unknown` | the program said it cannot tell, or `DateTimeExpected` passed | unchanged | note "May have been sent" |
| `Sent` | by result, by evidence or by a person | `S`, unless `R` or `I` | note empty, text if known |
| `NotSent` | by result or by a person | unchanged | removed; Canada: kept, "failed" |

**A person settles a send as `NotSent` only when the clearinghouse, the carrier or the network said that it does not have the claim** (owner, 2026-12-24). That it is not listed yet proves nothing, and the window's words for
**It Did Not Go Out** say so ([LEGACY-LS0](../port-notes/LEGACY-LS0.md)).

**The status letter does not change while a claim is being sent.** The mark is the API's record, served on each claim as `LegacySend` (state, since when, by whom, on which
computer), as `SeatHold` is. The letter `P`, "Probably Sent" (`TableTypes/Claim.cs:359-362`), is not used: Send Claims lists it as sendable (Claims.cs:434), and a resend
starts from `S` or `R`, where a refused send has nothing to put back.

The records live in the API's own database: the send, its claims, clearinghouse, numbers, user, computer, times, outcome and how it was reached. No patient data beside the
claim's number.

### 6.2 beginLegacyClaimSend

**Request:** `ClaimNums` (1 to 1000; Canada: 1), `ClearinghouseNum` (the practice's row staff chose), `Context` (`SendClaims`, `EditClaim`, `Predetermination`), `IsResend`,
`AsReplacement`, `ComputerName`, `Answers` (the next insurance's question, asked now as `sendClaims` asks it).

**Checks, before any write, in this order.** A refusal refuses the batch, names every claim it concerns and sends nothing:

| Check | Answer | Words (today's where there are any) |
|---|---|---|
| The setting is on | `409 claims_sent_by_api` | new |
| The claims are there | `404` | "Unable to find claim data.  Exit claim window and try again." (Edit Claim) |
| Not being sent, not unknown | `409 claim_being_sent` | "{claim} is being sent to the insurance since {time} by {user} on {computer}." or "It is not known whether {claim} went out. Settle it first." |
| Waiting for its seat | `409 claim_seat_held` | the API's |
| Not sent yet, unless `IsResend` (the exceptions: section 4) | `409 already_sent` | the API's, "To send it again on purpose, use Resend." |
| The API's own send of it, from before the setting changed, is over (specification `9fce35d`): not still being entered at the payer or waiting, `IsResend` or not | `409 already_sent` | the API's; nothing of the batch goes, and no claim changes |
| From Insurance Claims (`Context` `SendClaims`), unless `IsResend`: none was received, sent or printed, held or set to unsent since the window read its list | `409 claim_received`, `already_sent`, `claim_not_waiting` | the API's; these claims leave the list and the others stay selected. Edit Claim sends whatever the status is |
| None may be with the payer from such a send | `409 may_be_with_payer`, unless `SendAnyway` names the delivery | the warning of [MAY-BE-WITH-PAYER](../port-notes/MAY-BE-WITH-PAYER.md), with No as the default; Yes begins again with those deliveries. No: nothing of the batch goes, and no claim changes |
| Not held in process | `422 claims_invalid` | "Cannot send a claim with a status of Hold for In Process." |
| One clinic, one clearinghouse, one MedType, the MedType the format takes | `422 claims_invalid` | ClaimL.cs:1050, 1060, 1065, 1071, 1077 |
| The carrier takes e-claims; secondary ones | `422 claims_invalid` | "Not allowed to send e-claims.", "Only allowed to send primary insurance e-claims."; for `EditClaim` FormClaimEdit.cs:3290, 3295 |
| The providers' term dates, not for a resend | `422 claims_invalid` | FormClaimsSend.cs:914, 917, 920 |
| An X12 format: the practice as sender | `422 claims_invalid` | `X12Sender.GetSender`'s |
| The procedures' attachments completed by their provider | `409 attachments_incomplete` | the API's; new for these practices (section 11, 4) |

**Writes, in this order:** the record (`Sending`, not yet answered); the batch number in one statement, or Canada's sequence number and counters under a lock; the claim's
fee as the sum of its rows, and the correction type when `AsReplacement`; an `etrans` per claim (`ClaimSent`, `Claim_Ren`, `Claim_Ramq`, `Claim_CA`, `ClaimCOB_CA` or
`Predeterm_CA` by the format and the claim's type). The claims' ETags change. Events: `claim.updated`.

**Answer:** `LegacySendNum`, `State`, `BatchNumber`, `DateTimeExpected`, and per claim `ClaimNum`, `EtransNum`, `SecDateTEdit`. Canada's numbers (`OfficeSequenceNumber`,
`CarrierTransCounter`, `CarrierTransCounter2`) come with slice LS-7; the RAMQ file needs them too, so the program refuses that format until then, before it asks.

**While a claim is `Sending` or `Unknown`,** what changes its content, status or existence is refused with `claim_being_sent`: saveClaimEdit, splitClaim,
deleteClaimWithProcedures, cancelNewClaim, undoClaimSends, markClaimsPrinted, markClaimSent, a second Begin. updateMultiVisitClaims leaves such a claim as it is. Payments,
ERAs, tracking, notes and estimates are not refused.

### 6.3 finishLegacyClaimSend

**Request:** `Result` (`Sent`, `NotSent`, `Unknown`), `Reason` (the connection's words, at most 255 characters), `HandedOver` (`Answered`, `FileWritten`, `ProgramStarted`:
what "sent" rests on), `MessageText` (what went out), `ClaimResults` (a result per claim, for the two formats that write a file per claim), `Acknowledgment` (the OpenPMS
API connection's 999 or TA1), `CanadianAnswer` (section 7).

| Result | What the API writes, in order |
|---|---|
| `Sent` | the message text and its number on each `etrans`; each claim as `SetClaimSentOrPrinted` marks it, and `DateResent` for a resend; one `ClaimSend` log line per claim, in today's words by `Context` (FormClaimsSend.cs:873, FormClaimEdit.cs:3376, PredetPreAuths.cs:248); the acknowledgment; the claims received as no payment; the next insurance's answer carried out; `claim.sent` |
| `NotSent` | the `etrans` rows removed; Canada: kept with "failed" and an `AckError` row with the reason, as today. The claim is not touched. The batch number stays used, as today |
| `Unknown` | the note, the text if given, an alert |

**The next insurance's "Send" answer** cannot be the API's here. It sets those claims waiting and recalculates them; the program then sends them itself with a new Begin,
exactly as it prints them after "Print" (`ClaimsNextInsurance.SendAsking`, 47-73). The same holds for the question in `markClaimsPrinted`, `receiveClaimPayment`,
`receiveEraClaim`, `createClaimsFromProcedures` and `applyNextInsuranceClaims`.

**Sent again:** the same `Idempotency-Key` gives the first answer; another key with the same result gives the send as it is, nothing written twice; a different result, `409
send_settled` with the state. **A result that comes after a person settled it** is worth more than a guess: `Sent` after "it did not go out" makes the claim sent when it is
not being sent again, and raises an alert in either case.

### 6.4 What happens after a stop at each point

The program keeps a small journal on the computer, one file per send: the request and the key it asks with, the send's number, and the step it is about to take, written to the
disk **before** the step (`LegacySendJournal`). IDs, times, and the batch's own files with their path, size and hash (LS-4: they are removed after a stop, and a clinic's own export
folder cannot be told from the IDs); no name, no text of a claim, no words of a connection. The acknowledgment that came back with the batch is kept until the API has it, protected by
Windows for the Windows user: the OpenPMS API's own holds control numbers, positions and codes only, but a 999 may quote what it refuses. The file is held open while the send runs, so another program on the computer cannot
take a running send for one that stopped.

**Where the hand-over begins** (LS-4). For a connection that uploads the batch, with the upload. For one whose program, or staff, take a file from the folder, with the writing
of the file: a program that is running may take it at once.

**Only the batch's own file is removed** (LS-4), known by its hash, or, cut short by the stop, by its first 512 bytes: RECS and Dutch claims have one name for every batch or every send, and
X12 numbers repeat after 999, so another batch's file may stand there, whose claims count as sent. A Dutch claim that is sent again unchanged has even the same content. So the program asks the API for the
send first; while the API cannot say, the files stay for now. Then:

- None of the send's claims went: the file goes, when it has this send's content and was written within 10 minutes of the note, which is as far as the clock of the folder's computer may be off. When a claim is
  settled as not sent, it may have been sent again, from any computer. Nobody can settle it before the API stopped awaiting the result, so the time tells the two files apart only when that was more than 10 minutes
  after the note. The note has the API's own time for it (a setting there, 15 minutes by default), not a number of the program's.
- A claim went, the API does not know the send any more, the file is open somewhere, or its time leaves it unsure: it stays. When a program would still find it there, the note is **shown to a person**: which file, in
  which folder, whose claims, and what to do. No note goes without a word while such a file is there, after 30 days neither, and of another address neither.

It is done once; what it came to is noted before the API is told, and not done again while the API is away.

**WebMD's folder is held** (LS-4) from before the batch's file is written until the vendor's program ended, by a file that is held open in `NotSent`: that program uploads every file of the folder, so
two computers with one folder would send each other's. A second sender, or a report retrieval, is told to try again; nothing of it is written, so its claims certainly did not go. An automatic retrieval that finds the folder held does not count as done: it is due again at its next turn. A folder of its own
for each send was not chosen: nobody can say that the vendor's program takes any path. An older version of Open PMS does not know that the folder is held. So another batch's file that comes after this one's, or a
file of this batch that is gone, makes the result `Unknown`, after a stop too.

**In the Windows user's own profile** (LS-4), because the program removes files and ends sends by what the journal says, so nobody else's account may write it. A send that
another Windows user of the computer left is ended by the API's clock: not known, and a person.

**Not begun too late** (LS-4). No hand-over begins in the last 5 minutes before the API stops awaiting the result, or in the last third of a short time (a question about the folder stood open, the computer slept):
the result is `NotSent`. From then on a person may settle the send, and send the claims again from another computer. The time is the difference of `DateTimeExpected` and `DateTimeBegun`, counted by this computer from
its own asking: its clock is never compared with the API's. It counts by the longer of its two clocks: the one that only counts (`Stopwatch`: on Windows it goes on while the computer sleeps,
as Microsoft documents QueryPerformanceCounter) and the wall clock, in case it does not. The check stands directly before each hand-over, after the file is written, and before each file of a connection that takes files.

**Read again after a sleep** (LS-4). When more than a minute has passed since the API's last word (the computer slept, a message stood open), the program reads the send again before it hands over: only one that is still
being sent goes. Without an answer nothing goes. This closes the order "computer 1 begins and hangs, somebody says that nothing went, computer 2 sends, computer 1 wakes up and hands over". For the OpenPMS API's
connection the API closes it too: `submitClearinghouseBatch` answers `409` `send_settled` with `LegacySendNum`, nothing of the batch is taken in, and the program shows what somebody said and tells nothing over it.

**A busy API** (LS-4) answers a begin, and a result or a settling as `NotSent`, with `409` `record_busy` after about 10 seconds; nothing is written. It is asked again at once, four times in all; then nothing goes, or the
result is told later.

| The stop | What is known | What happens |
|---|---|---|
| Before Begin's answer is stored by the API | the program has no number, so nothing can have gone | the API ends the record itself as `NotSent` and removes its rows |
| The answer lost on the way | nothing sent yet | the call is made twice with the same key; if no answer comes, nothing goes, and `NotSent` from the journal within minutes: the same key gives the send, or, for another user of the program and for a key that is known with another request, the API's list does, also when the send is `Unknown` by then (a `422` `idempotency_mismatch` names the send, `LegacySendNum`; an older API does not, and the list is searched). One that is not found is not taken for one that never was: the note stays its 30 days |
| After Begin, before the hand-over | the journal says so | with the next heartbeat after a sign-in on that computer, or before its next send: the file removed, then `NotSent`, by itself |
| During the hand-over | nobody knows | `Unknown`: by the program at its next sign-in, or by the API when `DateTimeExpected` passes. The OpenPMS API connection asks again with its batch key while the program runs, until 130 seconds after the first try began (section 8.4), and knows; after a stop, or when that gave no answer, the batch's text is gone, and asking again could send it now, so the program looks for the batch instead, by its own number (`listClearinghouseBatches`, `GS06`), so that no other send of the claim answers for it: there is one, `Sent`, with its acknowledgment, which is fetched later when it cannot be read now; one it rejected as a whole did not go, `NotSent` when the acknowledgment cannot be read for an hour; none 5 minutes after the hand-over proves nothing, `Unknown` |
| After the hand-over, before Result | the journal says it was taken | the same way: `Sent`, by itself; the text from the archive copy when its hash is this batch's, else none; the acknowledgment from the journal. One that could not be kept (too large, or Windows could not protect it) is read again from the batch; that it was a rejection is kept beside it in any case |
| The API away at Result | the program knows | Result is told from the journal, with every heartbeat (3 minutes) and before the next send, whatever window is open; staff read "The claims went out. Open PMS will record it when the OpenPMS API is back." |
| The API refuses a late Result (it does not know the send, or has it settled another way) | nobody is at the window that sent it | a person reads it, with the claims' names, at once on that computer or before its next send; the journal's note stays until then (LS-4). Not when the program itself did not know: a person's word, or the insurance's, stands. `409` `send_settled` with the state `Sent` (the insurance answered, or the API's own clearinghouse has the batch) is the result, not a disagreement; a person reads it only when the program had told that the claims did not go: they did |
| The computer never comes back | - | `Unknown` after `DateTimeExpected`; a person |

**The journal is cleaned** (LS-4). After 30 days a note goes, also one of another API's address or one that cannot be read, but never one that holds a result nobody has heard: of this practice, it is
shown; of another address it stays, for its claims cannot be named here.

**An older API** (LS-4) answers all of this with `404` `not_found`, as it answers for a send that is not there. So the program reads what the API serves before a send, and before it tells what is left: an API put back
to an older version is told nothing, and the notes wait.

**Evidence settles it too.** An acknowledgment for the batch, a 277 or an ERA for the claim, or a Canadian answer to its sequence number proves that it went: the import
makes the send `Sent`, closes the alert and says so in the claim's history. Silence proves nothing: the API never decides "not sent" from time alone.

**Nothing left behind may go later.** Before `NotSent` the program removes the file it wrote, or moves it out of the folder; if it cannot, the result is `Unknown`. A file that a program would still find there (LS-4: every connection that takes files, and WebMD, whose program uploads the
whole folder) makes it `Unknown`; one that no connection uploads any more does not. For
Canada that is the `input.NNN` file: it is removed when no answer came, so it cannot go later. The result is still `Unknown`: the service renames the file only after it has
processed it (Canadian.cs:1655), so it may have had it in hand. The message to staff says whether the file was still there, which usually means that the service is not
running. This rule ends bugs 1 and 4.

### 6.5 Settling an unknown send

**settleLegacyClaimSend:** `Outcome` (`Sent` or `NotSent`), `ClaimNums` when only some of the batch. Before `DateTimeExpected` it is refused, `409 send_running`, but for
the same user on the same computer. `Sent` writes what the result `Sent` writes, without a text, and the log line "Marked as sent by hand after an interrupted send.";
`NotSent` what `NotSent` writes, and "Marked as not sent after an interrupted send." Permission **Send Claims**: who may send a claim may say whether it went. Asked before
"It did not go out", with No as the default: "Check with the payer or the clearinghouse first. A claim that is not listed there may still have arrived. If a claim did go out, it will reach the payer twice when it is
sent again. Did the payer or the clearinghouse say that they do not have it?" "It went out" asks nothing more. When other claims of the same send are open too, the window names them and asks whether the answer is the
same for them (Yes, No, Cancel).

### 6.6 Requests that are not a claim's send

**beginLegacyRequest** gives the numbers and writes the request's row; **finishLegacyRequest** writes the answer's row, the two texts, the link, the code and the note, as
the program does (section 2.4). `Kind`:

| Kind | Permission, as today | What finish adds |
|---|---|---|
| `ClaimReversal` (with `ClaimNum`) | `ClaimSend`; today none is checked (bug 17) | accepted: `CanadaTransRefNum` cleared, a log line |
| `ClaimAttachments` (with `ClaimNum`) | `ClaimSend` (FormClaimEdit.cs:3176) | the log line of FormClaimEdit.cs:3208 |
| `ClaimValidation` (with `ClaimNum`; `WithFiles` answers the claim's file for ClaimConnect, and for XConnect, with `NeedsBatchNumber` false, the JSON that it checks) | any signed-in user, as today | ClaimConnect: one row; XConnect: two |
| `Eligibility270`, `EligibilityCanada` | any signed-in user, as today | the 270's note as `ProcessResponse` writes it (x270Controller.cs:104-275); a failed 270 removed. Sent through the practice's own connection (section 11, 3) |
| `OutstandingTransactions` | any signed-in user (section 11, 2) | the answer matched by its sequence number, then as section 7 |
| `PaymentReconciliation`, `SummaryReconciliation` | `ClaimSend`, as the window that opens them | nothing |

**The benefits page** (LS-5) that the 270's window fetches from ClaimConnect later is shown and not kept: no operation adds it to an answer.

They take no claim and block nothing. A request without its finish is closed by the API as "failed" after `DateTimeExpected`: asking twice does no harm. A reversal without
its finish keeps the claim's number, so it can be tried again the same day.

**Canada's requests are another matter** (corrected 2027-01-01). Asking for outstanding transactions takes an item out of the carrier's mailbox, a payment perhaps, so its answer must not be lost; a reversal without an
answer may have been done. So each of Canada's requests is noted in the journal as a claim's send is (section 6.4), its answer is kept there until the API has it, and the next item is asked for only then. One without
an answer ends as "not known", not as "failed". Attachments go to Canada's network in messages that hold as many files as fit: the kind is one of its own, for `ClaimAttachments` has been, since 2026-12-29, the kind of ClaimConnect's and EDS's
attachments, without a transaction. The kinds and their fields: [Canada's claims, the program's side](canada-claims-program.md).

### 6.7 importLegacyReport

**Request:** `ClearinghouseNum`, `MessageText`, `DateTimeReport` (the file's creation time, which anchors the 14 days). **Answer:** `EtransNums`, `Etype`,
`AlreadyImported`, per ERA its status and what automatic posting left.

- It is `ProcessIncomingReport` step for step, on the code the API's two jobs already use (`core/reports.rs`, `core/era/`), for any clearinghouse row; an ERA is posted at
  once when it is fully automatic, as today.
- **Read whole before anything is written;** what cannot be read is `422 report_unreadable`, nothing written, and the file stays in the folder. Today a failure half way
  leaves rows and the file is imported again (bug 12).
- **Once:** the same X12 text of the same clearinghouse is not imported twice while its rows are there: `AlreadyImported` with the first rows. A deviation, a fix of bug 13. An ERA that was deleted comes in again with
  its file, with the server that comes with Open PMS 1.1 ([deleted-era-again.md](deleted-era-again.md)). Text that is not X12 is always filed.
- An ERA imported and not posted (an error while posting) stays imported; the work list shows it as any ERA waiting for staff.
- The rows carry the signed-in user, as today (Clearinghouses.cs:807).
- **A file leaves the report folder only once the API has it** (LS-5); one key for one file. With the API away nothing is fetched: some clearinghouses give a report only once.

## 7. Canada: an answer that carries the payment

The program keeps building and reading CDAnet messages; the API posts. So `CanadianAnswer` carries the raw text, kept as the message text, **and what the program read from
it**: the message type, `AckCode`, `TransRefNum`, and, for an EOB, per line the benefit, deductible, percentage and note numbers for the procedure and its two labs, the
notes, and the carrier-issued procedures with the lines they refer to. `Embedded` is the same for a message inside it, with whether it is the first carrier's or the
second's. The alternative, a CDAnet reader in the API, is question 5 to its session.

**The raw text is kept whole, as it came** (corrected 2027-01-01): today the embedded answer of the second carrier is cut out of the text before it is stored, and is gone when the second claim cannot be made (bug 47).

**Posting is `EOBImportHelper` (Canadian.cs:1160-1443) in the API, step for step:** nothing when the claim has received rows, unless additive; total rows removed; amounts,
deductibles, percentages and remarks per line and lab; a total row for a line the claim has not; the carrier-issued amounts moved; for a predetermination the estimates'
overrides; the claim's totals and, when the clearinghouse receives automatically, `R`; the estimates, the blue book, the secondary's estimates; the log line of
Canadian.cs:979-981. The provider transfer window stays the program's, after the call.

**The secondary claim.** After an EOB with a second plan and money left, the API makes it (Canadian.cs:1015-1061) and answers with its number. The program then does what it
does today: sends it with a new Begin and Result, prints it, or gives the embedded answer with it. If that second send fails, the first claim is already recorded, which
ends bug 5.

**Import again by hand** (FormCCDPrint.cs:374-418): **postCanadianEob**, the same posting from what the program reads in the stored message, with today's three refusals in
their words (380, 384, 388) and `InsPayCreate`.

**The form of a payer's answer** (`FormCCDPrint`; read through the API it only says that it isn't available yet). It needs no new operation. The patient, the plans, the claim and its procedures have
readers through the API already. The message that was sent (`Etranss.GetForSequenceNumberCanada`), for fields that the answer lacks, is the newest row of `listEtrans` with that `OfficeSequenceNumber`, if
its `ClaimNum` is the answer's (the form of today does not compare it; an answer without a claim takes the newest), and its text comes from `getEtransEdit`. The predetermination number (G01 of the newest
`PredetermEOB_CA`) is in the claim's rows of `listEtrans` and that row's text. The form asks all of it once, behind the progress window, and gives it to the copies and the embedded answers that it opens itself.

**The size of this part** (read again 2027-01-01, in the published specification). Since this was written the API has learned some of Canada: a procedure with its labs (`saveProcedure`, `attachProcedureLab`,
`detachProcedureLab`), no second claim made beside the first, the labs' total of Write Off Unpaid, the order of lab rows, the carrier list, and which practice is Canadian (the preference `LanguageAndRegion`).
The specification still says nothing of a claim made with the labs of its procedures (`createClaimsFromProcedures`), of their estimates, or of the limit of seven procedures (ClaimL.cs, `InsCanadaValidateProcs`; the
program asks for no more than seven itself). So Canada needs the claims area ported for its rules first, not only its sending.

## 8. The program

### 8.1 Two questions instead of one

| Question | Answer |
|---|---|
| **Does the API serve the claims area?** `ApiClaims.IsClaimsAreaServed()`, `IsClaimsAreaServedKept()` | as today, but the setting no longer answers it (ApiClaims.cs:84, 129): with the setting on, the capabilities must also list `ClaimsLegacySending`. All of this only once the second row of section 9 is there: without it, setting on is the program's area, as today, and the API is not asked. The row there and the feature missing (or no API address, or no answer): the area is refused, "This version of Open PMS needs a newer OpenPMS API for claims.", never written directly |
| **Who sends?** new `ApiClaims.IsSendingTheApis()` | the area is served and the setting is off. `ApiClaims.GetSender()` gives the three cases of a send: the program alone, the API, the program asking the API |

The setting itself is read in three places: ApiClaims.cs:84 and 129, FormClearinghouses.cs:230-303 (Setup), and `ClaimsLegacySetting.SaveLegacy`. Everything else asks
through the two functions above.

**These ask who sends** (all other callers become "whatever the setting", without a change in them):

| Caller | With the setting on |
|---|---|
| `Eclaims.SendBatch` (Eclaims.cs:49) | Begin, the connection, Result |
| Edit Claim's Resend (FormClaimEdit.ClaimsMove.cs:139) and Reverse (:46) | Begin with `IsResend`; the reversal's request |
| Send Claims' validation (FormClaimsSend.ClaimsMove.cs:20) | the program's own checks |
| `OpenPmsApiClearinghouse.IsClaimsAreaTheApis` (OpenPmsApiClearinghouse.cs:105), asked at Clearinghouses.cs:490 and 832, FormClaimReports.cs:64, FormEtrans270Edit.cs:363 and OpenPmsApiClearinghouse.cs:178 | the program fetches; its OpenPMS API connection's reports are left to the API's jobs |
| Eligibility (x270Controller.cs:28) | the connection chosen for eligibility, through the requests of section 6.6; **requestEligibility** only when that is the OpenPMS API connection |
| Retry of a failed delivery (OpenPmsApiClaimsToSend.Retry.cs:195) | a person's retry through **retryClaim**, as with the setting off: the claim went out through the API's clearinghouse |
| Clearinghouses' list (FormClearinghouses.cs:52) | every connection, Add, the report computer's settings |
| The question before a claim in doubt is sent again (`ClaimL.ConfirmUnconfirmed`), and the check of a predetermination the program sends by itself (PredetPreAuths.cs:218); both came with LS-0 | asked and checked, for doubts from before the API kept the claims; a claim whose doubt the API keeps is not asked about, for the API refuses it |

**These follow the area, whatever the setting:** FormClaimCustomTrackingUpdate:120; FormClaimEdit.ClaimsMove:39, 191 (and through :39 the 17 places in FormClaimEdit and
PayInPlace:461); FormClaimOverpay:244, 277; FormClaimProc:1180; FormClaimsSend.ClaimsMove:36, 52 (delete, undo); FormEtrans270Edit:475; FormEtrans835Edit.ClaimsMove:39;
FormInsAdj:41, 66; FormInsPayFix:32; FormProcEdit.ClaimsMove:19; FormRpEraAutoProcessed:545; FormRpUnfinalizedInsPay:180; ClaimL:268, 499, 885, 1354; EtransL:203;
MedicalEobL:27; ControlTreat:2612; ClaimProcs:1750, 1776, 3327; Claims:1028, 1912; ClaimTrackings:149; Deposits:129, 155; Etrans835Attaches:171, 202; Etranss:452 (undo),
493 (print); PreAuthClaims:126; Procedures:3563, 4354, 4426; ClaimEstimatesRouted.Preview:63; ClaimsAreaRouted:250; ClaimsEditRouted:412-499; ClaimsEraRouted:16, 118;
ClaimsOutsideRouted:36; ClaimsPaymentRouted:183; RpOutstandingIns:128; ApiClaims.SeatDate:51 (so the seat's parts show at every practice).

### 8.2 The functions that change

| Function | Change |
|---|---|
| `Eclaims.SendBatch` | the checks that need no number first; Begin; build; hand over; Result; `ImportAck` goes with Result. The program's own marking (223-254) is reached only without the second row of section 9 |
| Each `Launch` | returns `Sent`, `NotSent` or `Unknown` with the reason, by the side of the hand-over the failure is on (section 2.3), instead of true or false; none opens a message box itself; the static `ErrorMessage` goes |
| `X837_5010` | takes the batch number; the fee in memory only: Begin wrote it. 4010 is no longer written: a connection set to it is refused by its name before the API is asked (`ClaimFormat4010`) |
| `Renaissance`, `Dutch`, `Ramq` | a result per claim; RAMQ no longer marks anything (bug 8) |
| `Canadian.SendClaim`, `CanadianOutput.*` | take the numbers from Begin; read the answer into the fields of section 7; write nothing |
| `ClaimConnect.ValidateClaim`, `Benefits270`, `XConnect.LogValidation`, `x270Controller`, `X270` | the requests of section 6.6 |
| `Etranss.ProcessIncomingReport`, `ImportReportFiles`, the OpenPMS API connection's `RetrieveReports` | **importLegacyReport**, then the file into the archive; a refused or unanswered one stays in the folder for the next time |
| The attachment windows and Edit Claim's flags (section 2.3) | **saveClaimEdit** with those fields |
| `ProcedureAttachmentsClaim.ApplyToClaim` (ProcedureAttachmentsClaim.cs:141) | not reached: createClaimsFromProcedures carries the attachments |
| Edit Claim's `SendClaim` | the send's result decides the log, which is the API's now, and whether the window closes (bug 15) |

**Read only already, and staying:** building the 837 and the other formats but for the fee, `GetMissingData`, the X12 readers, the ERA windows' lists, the claim form, the
history lists. The program's direct writers of the area stay in the code for the tests, as for every routed area, but no setting reaches them any more; `DirectWriters.tsv`
keeps them listed as routed, and a test fails on a direct write with the setting on as with it off.

### 8.3 What the windows show with the setting on

**No window freezes** (LS-4): each call that may take minutes (the API, the hand-over, a validation) runs beside the program's progress window. Cancel is offered before the hand-over: nothing goes
then, and a send that was begun is ended from the journal. During the hand-over and the result it is not. The file itself is made on the window's thread, for Renaissance's needs the claim form's window.

**The next insurance's claims** that staff wanted sent or printed are named when Result was not recorded at once (LS-4): the API sets them waiting when it hears of the send, and nothing sends them then.


**What a person reads after a stop** (LS-4; `LegacySendRecovery`): a late result the API refused; a batch that the clearinghouse rejected as a whole; and a file that is still there: "Open PMS stopped on 12/25/2026
3:05 PM while it was sending claims, and this file of them is still in the export folder: ... Look in the clearinghouse's own program first. If the claims are there already, or were sent again since with another file, delete
this file. Otherwise they could go twice.", with the claims' names.

**Settling by hand** (LS-6): `409` `send_settled` with the state `Sent` means that the API found the batch at its own clearinghouse. The window shows the API's
words and "So it counts as sent, and there is nothing more to do.", and shows them as sent.

Places by [ui-organization.md](ui-organization.md): no new window, main menu item or toolbar button (U1, U12); the state shows where the claim is.

| Window | Shows |
|---|---|
| **Insurance Claims** (Send Claims) | as today. A claim being sent stays in the list; a send or a print with it selected stops with the reason and leaves the others selected, and with nothing selected it is left out. Missing Info "Being sent since 3:05 PM by {user} on {computer}" or, unknown, "May have been sent (12/22/2026 3:05 PM). Settle it before sending again.", in the grid's right-click menu **It Went Out** and **It Did Not Go Out**. The history's Note says the same |
| **Edit Claim** | the Delivery row, which exists for the API's deliveries, shows a send through any connection: "Being sent ...", "May have been sent ...", with the same two buttons in the row. Send, Resend, Save, Delete and Print give the reason when pressed. Reverse works again with LS-7 |
| **Get Reports** | as today; a report the API refuses is named with its reason and stays in the folder |
| **Claims to Send** | as with the setting off; an unknown send of the program is not there: its home is Send Claims |
| **Alerts** | one alert while a send is unknown: "A claim may have been sent: settle it", opening Edit Claim; for a batch on its first claim, where one answer can settle all of them |
| **Clearinghouses**, the setting's line (`ClaimsLegacySetting.TextLegacyHelp`, :43) | "On: Open PMS sends claims and gets reports through the clearinghouses above. Off: the OpenPMS API does. Claims are made and kept by the OpenPMS API either way." The setting keeps its name |

With the API away nothing is sent or printed: "The OpenPMS API does not answer, so no claim was sent or printed. Try again in a minute." The guide for staff:
[send claims through your own clearinghouse connection](../how-to/send-claims-through-your-own-clearinghouse.md), with what to do about an unknown send.

### 8.4 When the answer cannot be trusted (LS-4)

**The setting could not be read.** A missing row is the program's area, as released. A row that could not be read says nothing: nothing is sent or written, and staff read so
(`ApiAreaUnavailableException.MakeClaimsSettingNotRead`). Every refresh of the preferences clears what was read last (`Prefs`), so the setting is read again after it, and a value is never older than the
preferences. This holds at every practice, and for every part of the claims area, not only a send.

**The OpenPMS API as the connection.** Its transport tries a request once more by itself when the connection breaks, and the second answer may be about the first try. So `409`
`idempotency_in_progress` and `record_busy` (this request took nothing, but an earlier one of the same batch may still run), a server error and a break all mean that the batch may be taken. The program asks for the very same batch, under the same key, until 130 seconds after the
first try began: the API keeps the key for 120 seconds, and the same request then runs anew, after it has looked for the batch. An acknowledgement is sure, and so is a refusal: nothing was taken. Neither
in time, or staff stop waiting: `Unknown`. The same rule holds while the program owns the area, where such a batch was "not sent" until now (bug 40): the doubt is recorded before the
hand-over, as for every connection, and taken back once the answer is sure. A refusal counts as the API's only with a problem code; one without may be a proxy's. A server error the program does not know means that nobody knows.

**What the API answers** (specification of 2026-12-25): `503` `acknowledgement_unavailable`: it has the batch, and only its acknowledgement cannot be read now. It is asked for again; the claims went in any case, and
the acknowledgement stays among the API's reports. `503` `batch_unreadable`: nobody knows.

**A claim in doubt that went to the OpenPMS API** (LS-4). Before it is sent again, the API is asked for the batch by its number, not staff: it is the clearinghouse they would have to ask. It has the batch: the claims
are marked as sent, as their send would have marked them (sent on the day of the try, with its transaction, the acknowledgment filed by its report's number), the other claims of the batch too; staff read that they had
gone, and what follows a send follows. While the API keeps the claims, it marks them (`saveClaimEdit`). It does not have it 5 minutes after the try, or rejected it as a whole: nothing went, and there is no question. It cannot say: staff are asked, once, and
"Ask the payer" does not ask about the same claims again.

**No file, no "sent"** (owner, 2026-12-25; at every practice). With **Use Claim Export Path** off no file is made. Only EDS, EDS Medical and the OpenPMS API take the claims without one. For the others a send is refused before
it has a number: the claims stay waiting, and staff read what to turn on. A plug-in may do the sending (the hook after the client program's launch): with one that has hooks the send goes on, and
counts as sent only when the plug-in took it.

## 9. The order of releases, and changing the setting

1. **The API first**, with the feature and the operations. It reads a second row of `forksetting`, **`ClaimsLegacySendingOnly`** = `1`. Without the row and with the setting
   on, it answers as today: `claims_owned_by_program`, no features that write `claimproc`, `ClaimCreation` and `ClaimSubmission` off.
2. **The program's release** adds that row in its schema step ([2026123001](../../db/migrations/2026123001_areas_through_the_api.sql), which doesn't run while Open PMS is open on a computer), whatever the setting's value, and routes the area. The row says "every program on this database leaves the
   area to the API"; it is never edited. `new-database.sql` and the adoption check get it too, as for step
   [2026121651](../../db/migrations/2026121651_claims_legacy_program.sql).
3. **Then** the first group that writes estimates ([api-migration.md](api-migration.md), section 5).

| Program | API | Row | Setting on |
|---|---|---|---|
| old | old or new | no | as today: the program writes, the API refuses |
| new | old | yes | claims work is refused with "needs a newer OpenPMS API"; nothing is written directly |
| old | new | yes | the version guard stops the old program **when it starts** (FormOpenDental.cs:1254, 1336) |
| new | new | yes | this design |

**The gap in the third line:** a program left running is not stopped by the guard, and an old one with the setting on writes claims directly for as long as it runs. So the
step is applied with Open PMS closed on every computer, and the runbook and the release notes say so for practices with the setting on. Question 6 to the API's session: may
it refuse the area while a computer signed in with an older program is active?

**Changing the setting** (Setup, `setClaimsOwner`): refused with `claims_in_flight` while a program's send is `Sending` or `Unknown` (new: `LegacySendsOpen` in `InFlight`),
and while a delivery of the API is open. **No longer because claims wait** (`ClaimsQueued` counts every claim in `W`): waiting claims belong to the API either way, and
whoever sends next takes them. One that waits for its procedures' seat still counts. The API's text for staff gets "2 claims being sent by Open PMS, or not known to have
gone out". After the change every computer restarts Open PMS, as today; an open Send Claims gets `claims_sent_by_api` or `claims_sent_by_program` and says so. Off: reports
of claims sent earlier through the old connections no longer arrive by themselves; Clearinghouses says "Get Reports first" when such sends are younger than 14 days, and asks whether to
switch anyway.

## 10. The API's jobs with the setting on

| Job or part | Today | After |
|---|---|---|
| `ClaimCreation` (`claim_creation.rs`) | skipped | **runs**: claims are the API's to make |
| `ClaimSubmission` (`claim_submission.rs`) | skipped, seat releases with it | **sends nothing**; the release of seat holds and their alerts, which run only inside its pass (111-124), **must run**, so they move out of the sending part |
| Automatic retry, the hold after a failed electronic try (`clearinghouse_retries.rs`, `failed_claim.rs`, `clearinghouse_entries.rs`) | off | stay off: sending is the program's and a person's |
| `ReportImport`, `EraPosting` | run for the API clearinghouse's own reports, whatever the setting; the program leaves both kinds to them (OpenPmsApiClearinghouse.cs:201-211), so a report has one importer | the same. `EraPosting` waits while Edit Claim holds the claim (A1) |
| The next insurance's claims after a payment (`claims_next.rs`) | - | set waiting, never sent (section 6.3) |
| `ClaimsSentCheck` | runs | runs; also counts sends unknown for a day, and says "send them in Insurance Claims" instead of waiting for its own send |
| Rules of who pays first (`cob_rule.rs`), the work list's ERA part (`work_list.rs`) | leave estimates to the program | write them |
| Claim snapshots, payer history, benefit limits, predeterminations | run | run; a predetermination is sent by the program, by itself, as today |
| New: end of `DateTimeExpected`, evidence (section 6.4) | - | each minute with the scheduler, and at each import; catches up after downtime |

In the API's code this is one more question beside `owner::read(..).api_owns()`: **owns the area** (the setting off, or both rows on) and **sends** (the setting off).

## 11. The owner's answers (2026-12-22)

1. **Canada comes later, as its own step: "Yes, later".** (Begun 2027-01-01, section 15, LS-7, [decision](../decisions/owner-questions.md#the-daycare-goes-hl7-and-canadian-claims-come-2027-01-01).) Claims made and paid by the API need Canada's rules there first (labs, the seven procedures, its payment answers),
   a large piece that no other practice needs. Until it is built, this release and those after it do not start with the setting on at a computer set to Canada, and say why;
   a Canadian practice stays on the release it has. It follows that the same holds with the setting off, since the API's claims code leaves Canada out there too (section 7): as soon as a release takes the
   claims of every practice to the API, its start, its update and an adoption stop at a Canadian practice in the same words, whatever the setting says, by the region of the computer or, for the update and the
   adoption, of the practice (`LanguageAndRegion`). Who keeps the claims decides a second time at each send, for a computer whose region was changed later.
2. **The automatic report fetch keeps running as whoever is signed in: "Yes, anyone".** Also when it posts an ERA's payments. The user is named on each record.
3. **Eligibility stays on the practice's own connection: "Yes, keep it".** The one chosen for eligibility (ClaimConnect, EDS, WebMD, CDAnet), since the practice's contracts
   are there; the API keeps the requests and answers. It goes through the API's clearinghouse only when that one is chosen.
4. **A claim waiting for a provider's attachments is held here too: "Yes, hold them".** As when the API sends: until the provider has completed the attachments the payer
   asks for, with no way to send it anyway.

## 12. What the API's session answered (2026-12-23)

Nine questions were asked; all are agreed, and LS-1 to LS-3 are built from this:

1. The names, paths, codes and the feature `ClaimsLegacySending` of section 6: as written.
2. `LegacySend` on the claim (get and list) like `SeatHold`, the state in the API's own database.
3. The `etrans` rows of Begin: the service's only reader of `ClaimSent` rows is the matching of acknowledgments, whose match is evidence of the send. `sent_once` asks the new
   records too. A send settled late is dated by Begin, not by the day someone settled it. After evidence made it `Sent`, a late result `Sent` still adds its text; `NotSent` is 409
   `send_settled`.
4. `MessageText` up to 15 MiB of UTF-8 (the column holds 16 MiB less one byte). Larger: 422 `message_too_large`, nothing written, the file stays in its folder. A result whose text is
   too large is sent without it: **a result never fails over its text.**
5. Canada's answer is read by the program and posted by the API, the raw text kept. Until LS-7 Begin and `beginLegacyRequest` refuse the Canadian format (`422` `canada_not_served`). How the service knows a
   Canadian practice is settled there, as a stored setting, not a computer's region: the preference `LanguageAndRegion`, as several operations ask it already.
6. (Program: LS-4; since 2027-01-01 `ApiWorkstations.SendHeartbeat` says the version in every heartbeat, whatever the settings are, the last one too.) **An older program still running** cannot say its version, so its silence is the sign. `recordComputerHeartbeat` takes `ProgramVersion`. With the setting on and the row of section 9
   there, the claims area answers 409 `older_program_running`, naming the computers, while a computer's heartbeat is fresh and no version came for it. The program writes a heartbeat at
   start, then every 3 minutes, skipping one that is less than 3 minutes old, so fresh means **7 minutes** here. From this release on it sends its version at start, before its first claims
   call, and with each heartbeat. The runbook's line (Open PMS closed everywhere) stays; this is the net under it.
7. `createClaimsFromProcedures` finds nothing missing for formats the API does not check; the program checks them before Begin.
8. `claim_being_sent` also refuses deleting the clearinghouse and a maintenance check that would delete the claim or change its status or rows (it skips that claim and names it). Merging
   patients, plans, providers or referrals is not refused: they move foreign keys only. An ERA's split and any payment are evidence, so they settle the send as `Sent`.
9. The fee sum at Begin: the same rows and one function for both (rows with a procedure, each procedure once).

The 15 minutes after which a send counts as unknown are a setting, 15 its default. A Begin that failed inside the API is not replayed for the same key: it begins anew.

## 13. Bugs found on the way

**Serious** (a claim twice, a claim never, or money and reports lost) are marked **!**. "Program": fixed in this package, each with its test; what the API replaces is fixed
there with the move. What LS-0 fixed,
and how a claim is marked of which nobody knows whether it went: [port note](../port-notes/LEGACY-LS0.md). Line numbers are those before the fixes.

| # | Where | What goes wrong | Fix in |
|---|---|---|---|
| 1 **!** | MercuryDE.cs:59-65, 129-147; DentiCal.cs:56-60, 140-168 | a failed batch's file stays in the export folder while its claims stay Waiting to Send; the next send uploads every file there: **the claims go twice** | **Fixed (LS-0):** only the batch's own file goes; earlier ones are moved aside; a failed batch's file is removed |
| 2 **!** | ClaimConnect.cs:187-236 | a failure after the upload (answer lost or odd, file not deletable) says "Error sending": the claims are sent again. And any status but 0, 1, 2, blank too, counts as sent (218-227) | **Fixed (LS-0):** only status 0 is sent, 1 and 2 are refusals, anything else after the upload is "not known" |
| 3 **!** | WebMD.cs:72-117 | the exit code is never read: claims are marked sent and the file deleted even when nothing was uploaded. A cancel after the upload says "not sent" | **Fixed (LS-0):** the exit code is read; nothing after a good end says "not sent" |
| 4 **!** | Canadian.cs:1647-1674, 901-905 | no answer within 120 seconds is "failed", but the message stays for the service, which may still send it: sent again by staff, **twice** | **Fixed (LS-0):** "not known", and the message is taken back from the service's folder |
| 5 **!** | Canadian.cs:1070, 1080; FormClaimEdit.cs:3406-3422, 3361 | the primary went out, the secondary's send fails: the window stays open on the old claim and its save puts the primary back to Waiting to Send without its reference number. No log line either | **Window fixed (LS-0):** it ends as after a send. API: the secondary's own send |
| 6 **!** | FormClaimsSend.cs:714; ClaimL.cs:1103-1122; Eclaims.cs:44-78 | nothing looks at the claim's status right before a send: two computers can send the same claim. Line 714 tests the old list's status, so the warning at 726 never shows | API (Begin) |
| 7 **!** | Eclaims.cs:105-253 | a stop or a database error after the hand-over leaves the claims Waiting to Send | API (the two calls) |
| 8 **!** | Ramq.cs:26-31, 165-187, 211-217 | RAMQ claims are marked sent before the file exists, also when it fails, and nothing uploads it: marked sent, **never sent** | **Fixed (LS-0):** not marked sent; the file is made to upload by hand, and staff are told |
| 9 **!** | Renaissance.cs:293-294, 318-345 | a file that cannot be saved (no folder, no space) shows a message and the claim is marked sent all the same | **Fixed (LS-0):** not sent; the batch's files saved before it are taken back |
| 10 **!** | MercuryDE.cs:95-116 | a report whose download fails is still moved to the server's archive: lost | **Fixed (LS-0):** it stays on the server for the next time |
| 11 **!** | ClaimConnect.cs:876-923 | ERAs already fetched are dropped when a later request fails or the user cancels. Whether the vendor gives them again cannot be told from the code | **Fixed (LS-0):** each is written as it comes |
| 12 **!** | Clearinghouses.cs:795-813; Etranss.cs:712-756 | the file is archived before the import (a stop: never imported), and an import failing half way is imported again: an ERA twice | Program, API |
| 13 | Etranss.cs:542 | nothing notices a report imported before | API |
| 14 | Etranss.cs:582, 618; `core/reports.rs` | a partly accepted 997 or 999 is matched by `TransSetNum`, which no code ever sets: its claims never show an answer | API: match by the set's claims |
| 15 | FormClaimEdit.cs:3371-3377 | the send's result is ignored: the log says "Claim sent ..." and the window closes when nothing went | **Fixed (LS-0):** while the program sends: no line, and the window stays open or, when nobody knows, closes |
| 16 | FormClaimEdit.cs:3389-3400, 3359-3363 | Cancel at the warning leaves the flag set: Send does nothing until the window is opened again, and the wait cursor stays | **Fixed (LS-0):** the mark is set after the question; the cursor is always put back |
| 17 | FormClaimEdit.cs:3482-3519 | Reverse checks no permission, writes no log line and saves the whole claim as the window holds it | API |
| 18 | CanadianOutput.cs:733 | tests the request's code instead of the answer's: a rejected reversal is not told | **Fixed (LS-0):** the answer's code is tested |
| 19 | Canadian.cs:919, 996 | a resend overwrites the date first sent (`DateSentOrig`) | API |
| 20 | Canadian.cs:1097 | the embedded answer's code is put on the wrong object: the secondary's answer has none | API |
| 21 **!** | CanadianOutput.cs:1228-1229; Clearinghouses.cs:614 | an answer from a carrier not in the list stops the fetch after the item left the mailbox: its payment is not posted, in the automatic fetch without a word | Program, API |
| 22 | Canadian.cs:88-198 | the row is written before the checks: a refused send stays in the history as if sent | API |
| 23 | Clearinghouses.cs:114-138; Etranss.cs:361-369, 373-424 | numbers are read, then written: two computers can get the same one | API |
| 24 | X837_5010.cs:672; X837_4010.cs:663 | building the file, for a validation too, writes the whole claim over another computer's change | **Fixed (LS-4)** where the API keeps the claims: the fee is in the file only |
| 25 | FormClaimEdit.cs:3274-3279, 3458-3460 | the dates sent and resent are saved before the send, and stay when it fails | **Fixed (LS-0):** saved once the claim went |
| 26 | Clearinghouses.cs:503-517; FormOpenDentalThreads.cs:268 | "last retrieved" is set before the fetch, and its errors are swallowed: a failed fetch waits for the next day, unseen | Program: retry, and an alert |
| 27 | FormClaimEdit.cs:4389-4391 | the secondary's result replaces the primary's: a primary received as no payment is not followed up | API |
| 28 | Eclaims.cs:96-101, 216-220 | a clearinghouse with no format, or a plugin's error after the hand-over: nothing is sent or marked, and nothing is said | **Fixed (LS-0):** both are told |
| 29 **!** | DentiCal.cs:114-128 | after one failed download the later reports were fetched and left on the server: imported again the next time, an ERA twice | **Fixed (LS-0)** |
| 30 **!** | EDS.cs:122-138; EdsMedical.cs; EmdeonMedical.cs:44-53 | an answer lost or unreadable after the hand-over said "Error sending": sent again, **twice** | **Fixed (LS-0):** "not known" |
| 31 **!** | Lantek.cs:17-23; VyneDental.cs:18-24 | their program does not start: the claims wait and the file stays for its next start: **twice** | **Fixed (LS-0):** the file is removed |
| 32 | ClaimConnect.cs:894-898 | an approved answer without a payment crashed the fetch, and staff read that their password might be wrong | **Fixed (LS-0)** |
| 33 | Ramq.cs:78 | a claim whose plan was dropped from the patient since stopped the whole batch halfway | **Fixed (LS-0)** |
| 34 **!** | FormClaimEdit.cs (SendClaim); FormClaimEdit.ClaimsMove.cs (ResendClaimRouted) | setting off: the API refuses the claim or its answer is lost, and Edit Claim dates it, logs "Claim sent ..." and closes | **Fixed (LS-0):** one table decides; a lost answer is looked into first |
| 35 | FormClaimsSend.cs:880; FormClaimEdit.cs | setting off: the API logs each claim it sends, and the window logged it again | **Fixed (LS-0):** only what the program sent |
| 36 **!** | Eclaims.cs (`SendBatch`); Canadian.cs (`SendClaim`) | the claims are marked sent, or in doubt, only after the hand-over: the program, the computer or the database stops in between, and the claims wait as if they had never gone: **twice** | **Fixed ([MAY-BE-WITH-PAYER](../port-notes/MAY-BE-WITH-PAYER.md)):** in doubt from before the hand-over until the outcome is known |
| 37 **!** | Lantek.cs, VyneDental.cs | their program does not start because it is running already, and has taken the file: "Error sending", and the claims are sent again, **twice** | **Fixed (LS-4):** the file is gone, so it is not known |
| 38 **!** | x837Controller.cs (`SendBatch`) | an X12 file cut short (no space left) stays in the folder for the vendor's program, and its claims are sent again | **Fixed (LS-4):** it is removed |
| 39 **!** | Dutch.cs (`SendBatch`) | a file for each claim: when one cannot be saved, those before it stay in the folder, and all the batch's claims are sent again, **twice** | **Fixed (LS-4):** they are taken back; one already taken makes it not known |
| 40 **!** | OpenPmsApiClearinghouse.cs (`SendBatch`); ApiTransport.cs (`SendWithRetry`) | the OpenPMS API as the connection: the connection breaks, or the API is busy or fails, after the batch arrived: "Error sending", and the claims are sent again under the next number, **twice** | **Fixed (LS-4):** the same batch is asked for again; without a sure answer it is not known |
| 41 **!** | ClaimHandOver.cs (`TakeBack`); x837Controller.cs | a file of a failed batch that cannot be deleted (somebody has it open) counted as not sent, and stayed to be sent | **Fixed (LS-4):** not known |
| 42 **!** | WebMD.cs | two computers with one export folder: between the look into the folder and the upload another's file could come, and go **twice** | **Fixed (LS-4):** the folder is held (section 6.4) |
| 43 **!** | Eclaims.cs (`SendBatch`) | **Use Claim Export Path** off: no file is made, and a connection that takes files says "sent" | **Fixed (LS-4):** refused, unless a plug-in does the sending (section 8.4) |
| 44 **!** | ForkSettings.cs; ClaimsLegacySetting.cs | the setting cannot be read, and the claims go the program's own way, although the API may keep them | **Fixed (LS-4):** nothing goes |
| 45 | FormClaimAttachment.cs, FormClaimAttachPasteDXC.cs, FormClaimAttachSnipDXC.cs, FormImagePickerDXC.cs, FormClaimAttachHistory.cs, FormClaimEdit.cs; ClaimAttaches.MedicalEob.cs | saving attachments writes the whole claim as the window had read it, over what others changed; with claims through the API into the database beside it | **Fixed (LS-5):** only what the window changed, on the claim as it is by then (`ClaimAttachmentSave`); `saveClaimEdit` while the API keeps the claims |
| 46 | Canadian.cs (`PassToIca`) | the notice that items wait in the mailbox opens in the automatic fetch too, where nobody may be, when the answer says `Y` (only `O` asks whether it is automatic): the fetch stands until somebody closes it | **Fixed (LS-7, [CANADA-LS7](../port-notes/CANADA-LS7.md))** |
| 47 **!** | Canadian.cs (`SendClaim`, `TryCreateSecondaryClaim`) | the second carrier's answer, embedded in the first's, is cut out of the stored text before the second claim is made; when that claim cannot be made, the answer is lost, though staff read that it is in the history | **Fixed (LS-7):** the text goes to the API whole |
| 48 **!** | Canadian.cs (`PassToIca`) | an answer that comes after the 120 seconds, or while the program is not running, stays in the folder unread, and the message 1000 numbers later deletes it: an EOB from the mailbox too | **Fixed (LS-7, [CANADA-LS7](../port-notes/CANADA-LS7.md))** |
| 49 **!** | Canadian.cs (`PassToIca`) | the answer's file is deleted before the answer is stored: a stop, or a database that does not answer then, loses it | **Fixed (LS-7, [CANADA-LS7](../port-notes/CANADA-LS7.md))** |
| 50 | FormCanadaSummaryReconciliation.cs; CanadianOutput.cs (`GetSummaryReconciliation`) | the summary of one carrier ends in an error (its network is not given, and is read), that of all carriers in "does not support": only the one of a network works | **Fixed (LS-7, [CANADA-LS7](../port-notes/CANADA-LS7.md))** |
| 51 | CanadianOutput.cs (`SendClaimReversal`) | a reversal without an answer in time is noted as "failed" and told as an error, though it may have been done | **Fixed (LS-7, [CANADA-LS7](../port-notes/CANADA-LS7.md))** |
| 52 | CanadianOutput.cs (`SendAttachments`) | a file for each message: when one fails, staff are not told that those before it went, and sending again sends them twice | **Fixed (LS-7, [CANADA-LS7](../port-notes/CANADA-LS7.md))** |
| 53 | CanadianOutput.cs (`GetOutstandingForCarrier`) | a late acknowledgment (`H`, `B`, `C`, `N`) sets a claim that was received meanwhile back to Sent | API |
| 54 | CCDFieldInputter.cs (`GetExplantionNotesDict`) | the notes of an EOB in version 02 became the name of a class of the program, and so did the remark on the claim | **Fixed (LS-7)** |
| 55 **!** | CanadianOutput.cs (`GetOutstandingForClearinghouse`) | the first carrier that refuses to give its mailbox's items ends the fetch: those of all carriers after it, payments too, stay there, each time | **Fixed (LS-7):** the others are asked, and staff read which one refused |
| 56 **!** | LegacySendJournal.cs (`LegacySendFile.FindAt`) | the export folder's network drive goes away while the claims' file is written: "folder not found" was read as "no file", so the claims were told as not sent, though the file may be there whole and go: twice, when they are sent again | **Fixed:** nobody is said to know; staff settle it |
| 57 | LegacySendJournal.cs (`LegacySendNote.Add`) | on a full disk the note of claims that were being handed over was deleted; with the API away, staff read that it would be recorded, and the API made the send "not known" when its time was over | **Fixed:** the note stays, and the send is settled when the API is back |
| A1 | `era_posting.rs` | no second importer, as this design first said: the specification's words were wrong and are corrected. What was wrong: `EraPosting` did not look at Edit Claim's record lock, so with the setting on the window's save could take a posted payment back | API: written, it waits until the window closes |
| A2 | `claims_edit.rs` (`owner_view`) | every waiting claim counts as in flight: the setting can hardly be turned on | API, LS-2: only a claim waiting for its seat counts |
| A3 | `claims/x837/validate.rs` (`missing_for_new_claim`) | with "require no missing data", a new claim for any format but 5010 is refused, always | API, LS-2 |
| A4 | `claim_submission.rs` (`pass`) | seat holds are released only by the sending pass | API, LS-2 |
| A5 | `claims/x270.rs`, `eligibility.rs` | the 270 goes to the API's own clearinghouse whatever the practice's default is | section 11, 3: the practice's own connection is asked |

## 14. Tests, by behaviour

The program's run against the stand-in API and stand-in connections; none reaches a vendor.

- **Never twice.** For every connection: a stop before, during and after the hand-over, an answer lost, an API that does not take the result. Afterwards the claim is sent,
  not sent or unknown, never offered for a send while it may have gone, and the export folder holds nothing of a batch called not sent. Two computers beginning the same
  claim: one goes, the other is told.
- **Begin refuses, nothing leaves:** each check of 6.2 in its words, no number used, no file, no call to the connection.
- **What is written:** each path of 2.1 against today's rows, column by column, on a scratch database: `claim`, `etrans`, `etransmessagetext`, `LastBatchNumber`, the log
  lines.
- **The journal:** each step's entry, the recovery at sign-in, IDs only, removed when done.
- **Settling:** each outcome, too early, by another user, a late result, evidence by 999, 277, ERA.
- **Reports:** each kind against today's rows; the same file twice; an unreadable one; the API away; the file's place in every case.
- **Canada:** the certification messages in the test data read into fields and posted, against `EOBImportHelper`'s rows; embedded answers; the secondary failing; no answer,
  with the file still there and with it taken.
- **The setting:** each caller of 8.1 with the setting on and off; no direct write of the area's tables with it on; an old API; the row missing; changing it with a send
  open.
- **Windows:** the texts and what is enabled in each state; the sweep and the grid rules; the gallery.
- **The service's:** the state table, each stop between two statements, repeats, the jobs with the setting on.

## 15. The build, in slices

| Slice | What | Needs |
|---|---|---|
| LS-0 | **Built** ([port note](../port-notes/LEGACY-LS0.md)), in the released paths: bugs 1 to 4, 8 to 11, 15, 16, 18, 25, 28 to 35 and the window's part of 5, each with its test. They needed no new operation | - |
| LS-1 | The specification: section 6, the feature, the changed texts of `ClaimsOwner`, the jobs and the question's `Send` | the answers of 12 |
| LS-2 | The service: the two questions "owns" and "sends", the second row, the area answered with the setting on, the jobs of section 10, A2 to A4 | LS-1 |
| LS-3 | The service: sends, settling, evidence, the import | LS-1 |
| LS-4 | **Built** ([port note](../port-notes/LEGACY-LS4.md)), off until the feature and the second row are there. The program: the two switches, the connections' three results, Begin and Result, the journal, the validations' requests, the version with the heartbeat, Canada refused. An acknowledgement of `submitClearinghouseBatch` is always this batch's own (specification `fe8ef7e`): the same 837 asked for again, also with other dates and times in `ISA`, `GS` and `BHT`, gets its first one. Another batch with the same numbers within 14 days is `409` `batch_number_in_use`: not sent, and the claims go with the next number. The service also answers `409` `record_busy` while a batch with the same numbers is being taken in (ask again), and a rejected batch holds no numbers; the specification does not say either yet. The program does both (`OpenPmsApiClearinghouse.SendBatch`) | LS-1, the stand-in API |
| LS-5 | **Built** ([port note](../port-notes/LEGACY-LS5.md)), off as LS-4 is, but for the attachments' save. The program: reports, attachments' saves, eligibility | LS-4 |
| LS-6 | **Built** ([port note](../port-notes/LEGACY-LS6.md)), off as LS-4 is. There already from LS-4 and LS-5: the texts of a send and of its refusals, those after a stop, the calls for settling, the history's Note, the alert that opens Edit Claim, a refused report. Built: Insurance Claims' and Edit Claim's states with It Went Out and It Did Not Go Out, the check before each send and print, Clearinghouses' line and "Get Reports first", the guide, the gallery | LS-4 |
| LS-7 | **The program's side written** ([port note](../port-notes/CANADA-LS7.md)), begun 2027-01-01. Canada: the service's rules, then sending, answers, reversal, outstanding transactions, RAMQ. The program's side, its windows and its pieces: [Canada's claims](canada-claims-program.md) | the specification of Canada's numbers and answers |
| LS-8 | The step-by-step review of sections 2 to 4 against both sides; the program against the real service on a scratch database; the schema step, last, with the release | all but LS-7 |

LS-2 and LS-3, and LS-4 to LS-6, run side by side. With the setting off nothing changes in any slice but LS-0's fixes. When it is built:
[claims-move-program.md](claims-move-program.md) sections 1, 2, 3, 4.4, 4.6 and 5, [seat-date-claims.md](seat-date-claims.md), [the differences](../differences.md), the
release notes and the port note.
