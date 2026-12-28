# Port note: MA-ROUTE-CLAIMS, what a claim's save writes differently through the OpenPMS API

Design: [claims-move-program.md](../specs/claims-move-program.md); how the program sends each save is in [CLAIMS-MOVE-13](CLAIMS-MOVE-13.md) and the notes before it. The claims area is on in the released program. This note is the area's part of
the [trial](../specs/api-trial.md): each action is done twice, by the program's own code and through the API's real service (build `0647a301`), and every row and file is compared. What is a fault of that build is not here but in the list of
known faults (`tests/ApiTrialTests/KnownFaults/0647a301.tsv`), which goes away with the next build.

## Parity

A difference that stays, because the program's own way was wrong. `tests/ApiTrialTests/Allowed/Claims.tsv` names these rows; the trial accepts nothing else.

| # | Save | What the program did, and the row it left | Routed | Verdict |
|---|---|---|---|---|
| 1 | Edit Claim, Save, after somebody else changed the claim | It wrote the whole claim over it without a word: `claim.ClaimNote`, just typed at the other computer, was empty again | The save is refused, staff are told, and the other computer's change stays. The Audit Trail has no "Claim saved" and no "patient, date of service" for it, because nothing was saved (two people on one claim: one receives it and the other deletes it or saves its note, both enter a payment, a supplemental payment or the check). The trial counts the lines and signals of both: the one who is refused leaves nothing, but for a save of the claim that went through before | BUG |
| 2 | An ERA's payment, entered by hand or by Auto Process | The payer's control number was put into `claim.OrigRefNum` when the ERA found its claim, and the receive right after it wrote the claim as read before, so the number was empty again; for a correction or a void staff had to type it | `claim.OrigRefNum` keeps the payer's number | BUG |
| 3 | Edit Claim, "Insurance paid too much" or "too little" | The row that waits for the payer's correction got no day: `claimproc.DateEntry` was `0001-01-01` | `claimproc.DateEntry` is the day it was entered | BUG |
| 4 | Edit Claim, Save, after somebody else deleted the claim | The window broke off with an error (`NullReferenceException`), and the Audit Trail said "Claim saved" of a claim that was gone | Nothing is saved or logged; the window says that somebody deleted the claim, and closes | BUG; the program's own save does the same since 2026-12-26 |
| 5 | Legacy Open Dental claims is changed while claims are on their way | The setting is saved at once | The same, on build `0647a301`: only claims that wait for their seat or are being sent refuse it ([legacy-claims-sending.md](../specs/legacy-claims-sending.md)). Before, the API counted every waiting claim and refused | CLOSE (API), closed: seen the same on build `0647a301` |
| 6 | Edit Claim, Save, of a claim whose value code has more than two decimals (a row of an earlier version) | All value codes were written again and rounded: `claimvalcodelog.ValAmount` 100.005 became 100.01, though nobody touched it | The row stays as it is | BUG |
| 7 | Edit Claim, Save, of a claim with a negative clinic number (a row of an earlier version) | Saved, the clinic still wrong | Refused, "Clinic number: a key, 0 or null", until Database Maintenance has corrected the row (`TablesWithClinicNumNegative`) | BUG ([the deviation](../specs/claims-move-program.md), section 8) |
| 8 | Database Maintenance corrects negative clinic numbers | The other computers were not told of the appointments | They are told with the correction | BUG |
| 10 | Insurance Overpayments moves what a payer paid too much to other procedures and to unearned | The claim's own sum was not changed with its rows: `claim.InsPayAmt` stayed 1600.00 while the rows said 1400.00 | `claim.InsPayAmt` is the sum of its rows | BUG |
| 11 | Edit Claim: a save, and with it a payment, a split or a deletion | The Audit Trail had one line for the window, written when it closed, and none when the claim was deleted or split | Each save of the claim has its own "Claim saved" line, at its time. Each is true, and none of the program's lines is missing | DECISION (review of the trial, 2026-12-26) |
| 12 | The same lines' "previous edit" (`securitylog.DateTPrevious`) | The claim's last change as the window read it when it opened | The claim's last change before this save | DECISION (review of the trial, 2026-12-26) |
| 13 | A refusal | Its reason alone | What was not done, then the same reason: "The insurance payment cannot be deleted", "Not allowed to delete a payment attached to a deposit." The second of two people on one claim may get another reason, because the API checks first what changed meanwhile: "This item was changed on another computer. Close it and open it again to see the change." instead of "Please highlight procedures first." or of the reason why a claim with a payment is not deleted. A split whose procedure the first person moved says "The claim cannot be split. A procedure given is not on this claim." on build `0647a301`; build `1315ab14` says "This claim was changed on another computer. Close it and open it again to see the change." above the reason, as for the check of a claim. When the first one entered the payment or the check, the reason is the program's own under a title ("The insurance payment was not entered", "No insurance payment was made"). The rows end the same | DECISION (review of the trial, 2026-12-26) |
| 14 | Insurance Claims, Send, of a claim that is received at once as no payment (the patient gets the benefits) | The Audit Trail named the receipt first, "A claim was automatically received", and "Claim sent from Claims Send Window" after it | The send first, then the receipt that follows from it, as for a print | BUG ([the bug fix](../specs/claims-move-program.md), section 8) |
| 15 | Send in Edit Claim or Insurance Claims with Legacy Open Dental claims on, when the clearinghouse's folder is gone | A batch number was used up though no file was made: `clearinghouse.LastBatchNumber` 41 | The folder is asked for first, and no number is used: `clearinghouse.LastBatchNumber` 40. A number only has to be new, so the gap did no harm | BUG |
| 16 | Two people send the same claim at the same time, or one sends once more a claim that its first send received because the patient gets the benefits, with Legacy Open Dental claims on (the actions "Two people send the same claim" and "Two people send the same claim, when the patient gets the benefits") | The claim went to the payer twice: two files, two `etrans` rows, two batch numbers | The second save or send is refused, because the claim was changed on another computer, is being sent or was already sent, and the claim goes once. Only Resend sends it again ([legacy-claims-sending.md](../specs/legacy-claims-sending.md), section 4) | BUG |
| 17 | The payment window of an ERA: a procedure is split off (`splitEraClaim`), then Save (`receiveEraClaim`) | The ERA kept paying the claim that it paid before | Once, on build `1315ab14`: Save was refused, "the ERA claim is not matched to this claim". The new claim's `etrans835attach` row gets the time of the split, and the row with the earliest `DateTimeEntry` is the claim that is paid. When the ERA was attached in the same second, nothing says which of the two that is. The split by the ERA's posting moves its row behind the original (`Claims.MoveEraSplitAttachAfterOriginal`); the split in the window did not, in the program and in the API. The program does since 2026-12-26 (`Claims.InsertEraSplitAttach`) | CLOSE (API) |
| 18 | Auto Process of an ERA whose claims are left to staff | The message names the patient of each claim that was not entered, with the reason, and the claims of the ERA that match none | The message gave the reasons only, because the API answers numbers (`autoProcessEra`, `Left`). The program puts the names to them since 2026-12-26 (`ClaimsEraRouted.MakeAutomationResult`), so the messages are the same | CLOSE (program), closed |
| 19 | Edit Claim, Resend, by somebody who may send claims but may no longer change this one (Claim Sent Edit with a limit of days) | The correction was chosen in a window that saves nothing for such a user, and the send reads the stored claim. A replacement went out as a second original: frequency code 1 without the payer's number of the first claim (`REF*F8`), and `claim.CorrectionType` stayed 0. After a resend as the original `claim.DateResent` stayed empty; the program's own send writes it too since 2026-12-27. The Audit Trail said "Claim saved", though nothing was saved | The choice goes with the send: the replacement has code 7 and the payer's number, `claim.CorrectionType` is 1, `claim.DateResent` is the day it went again, and no "Claim saved" is written. The same for claims that the program sends for the API (Legacy Open Dental claims): `beginLegacyClaimSend` stores the choice before the program makes the file | BUG |
| 20 | Edit Claim, Save, by two people in the same moment, each with another field | Both changes stay when the second one's window read the claim after the first save; else as in row 1 | Both saves were answered with 200, and the first change was lost: the claim's note was empty again. `saveClaimEdit` compares the ETag before its write, and nothing keeps a second save out between the two. A save that comes later is refused (412), as it should be. Seen twice in three runs on build `346e0bc2` | CLOSE (API): the check and the write belong together, one save of a claim after the other |

Two people at once: who comes first, and how far the second one gets, is chance, so one run shows one way of each. These have been seen on the builds `0647a301`, `53c1499d`, `080576b7` and `346e0bc2`; another way is not tested:

| Two people | The ways seen |
|---|---|
| make a claim for the same work | the second one finds no work left to claim, as in the program |
| save the same claim | both saves go through, and both changes stay; the second one is refused because the claim changed; both go through, and the first change is lost (row 20) |
| split the same claim | the split is refused because the claim changed; the split is refused because its procedure is on the new claim |
| receive it and delete it | the deletion is refused because the claim is received; the deletion is refused because the claim changed |
| pay it; enter its check | the second payment or check is refused with the program's own reason; it is refused because the claim changed |
| enter a supplemental payment | the payment is refused, and the Save after it goes through; both are refused |
| print it | both prints count, the claim is received once |
| send it | the claim goes once: the second one is refused because the claim changed, because it is being sent, or because it was already sent |
| send it, when the patient gets the benefits | the claim goes once: the second one is refused because the claim was already sent, because it changed, or because it is being sent |

## Read, or run only as far as the refusal

The trial never calls a clearinghouse or a payer, and its service has none. So nobody should take these for tried to their end. The first three rows are **covered by tests with a stand-in only**: what the real
service does with a send, a resend, a retry or a request for benefits that goes out was never compared:

| Operation | What the trial shows |
|---|---|
| `sendClaims`, `resendClaim` | The API's refusal that it has no clearinghouse: nothing goes, no row changes, and there is a reason for staff. Send and Resend in Edit Claim are not run this far, because the words of their message on the direct side come from a made-up service. A send that goes was only read, on both sides, and is covered by tests with a stand-in only (`ClaimsSendApiTests`, `ClaimsSendOutcomeTests`) |
| `retryClaim` | The refusal for a claim that was never handed over. A failed delivery to send again exists only after a real send; it is covered by tests with a stand-in only (`ClaimsSendApiTests`, `ClaimsSendOutcomeTests`, `ClaimsReviewCallsTests`) |
| `requestEligibility` | The refusal for what the plan lacks. A payer's answer, and a request that finds no clearinghouse, were only read, and are covered by tests with a stand-in only (`ClaimsLastGapsApiTests`) |
| `settleLegacyClaimSend`, `beginLegacyRequest`, `finishLegacyRequest`, `importLegacyReport` | Only read: they belong to an answer that did not come, to a request for benefits and to a report of a clearinghouse |

The program's own sends with Legacy Open Dental claims on (`beginLegacyClaimSend`, `finishLegacyClaimSend`) run whole: the file is made in a folder of the action, and no program of a clearinghouse is started.

## Seen corrected

The first run was on build `0647a301`. Its faults that the actions met were run again on build `53c1499d`, and both sides now leave the same rows:

| Action | The fault that is gone |
|---|---|
| A claim that waited for its seat is split; two crowns of one claim are seated on different days | The split stopped half way (`409 record_changed`): the new claim was written and not finished |
| Resend with Legacy Open Dental claims on, when the patient gets the benefits | The claim that was sent already was received as no payment by the resend |
| Two people send the same claim, or one sends it twice, when the patient gets the benefits | The first send received the claim, and the second one went too; it is refused with `already_sent` (row 16) |
| Edit Claim marks the first plan's claim as sent, and it is received at once because the patient gets the benefits | Nobody was asked about the second plan's claim |

The program has no waiting for the seat: on its side the action splits and dates the claims by hand, as [seat-date-claims.md](../specs/seat-date-claims.md) says, and only the rows are compared.
