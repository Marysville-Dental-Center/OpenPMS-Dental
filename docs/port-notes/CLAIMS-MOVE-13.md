# CLAIMS-MOVE-13: the parts that waited on the specification's answers (program part)

The design: [claims-move-program.md](../specs/claims-move-program.md), sections 4 and 8. [CLAIMS-MOVE-12](CLAIMS-MOVE-12.md) fixed what the
step-by-step review found on the program's side and marked the parts that waited on the specification `CLAIMS-MOVE-12: after S<n>`. The
specification session accepted every ask, S1 to S26 (OpenPMS-Dental-API 4dd8770, 700a2bf and e404dcf, pinned in 36e28cde9). This piece
builds the program's side of those answers, closes four gaps the review left, and corrects the docs. With the claims switch false the
program's own code runs unchanged, except the bug fix of S24, made on both paths.

## (a) The code

**The payment entry (Edit Claim's By Total, By Procedure, the preauthorization's estimates, Supplemental, Pay in Place; the ERA claim
payment window):**

- **S1:** each row sends the columns the window changed besides the amounts, compared with the row as the window opened on it: its
  estimate (the Deductible button), provider, procedure and payment dates, code sent, fee billed and the estimate overrides; an unchanged
  column is left out.
- **S2:** By Total sends the total row's date (typed in its Claim Procedure window) as the entry's `DateCP`.
- **S3:** a total row deleted in its Claim Procedure window before it was saved sends By Total with zero amounts and no row, so the
  procedures are received with no payment and no total row, as the program leaves them.
- **S5:** the Claim Procedure window opened from Edit Claim's payment windows (`IsLogTheApis`) writes none of its security logs or audit
  entries: `receiveClaimPayment` writes them. Opened from the ERA claim payment window it still writes its own (`receiveEraClaim` does not
  state them; asked).
- **S6:** Yes to "mark them all as received?" after By Procedure or Pay in Place writes the rows (and their labs) at once,
  `updateClaimProc` with `Context` `MarkAllReceived`, as the program writes them there; OK's own question keeps them for the save.
- **What a payment doesn't send** can't be changed in the Claim Procedure window opened from it (`FormClaimProc.Payment.cs`, 2027-01-01). The payment's rows have no Percentage and no Patient Copay override, and an ERA's have no status and no
  payment plan: what was typed there was lost without a word. They are read-only there, and the window says "Change this in Edit Claim, before the payment." A status that the payment can't give, such as Not Received, is refused when it is chosen.
  `BPAYTests/PaymentRowFieldsTests` changes every field that the window lets a person change and compares what the payment sends; `UiRefreshTests/PaymentRowWindowTests` holds the words at 100% and 150%.
- **The ERA window's rows** no longer send a row's `Status` or `PayPlanNum`, which `receiveEraClaim` and `splitEraClaim` refuse (400): the
  preview sets the status and the request's `InsPayPlanNum` the plan.

**The Claim Procedure window:**

- Its Delete and Save read the claims switch without letting an outage escape the click (gap a): when the API cannot say, the area counts
  as served, so the call that follows fails in the API's words and nothing is written.
- Its save through `saveClaimProc` leaves the overpaid and write-off checks to the API (e404dcf): the overpaid Warn is the API's question
  `overpaid_procedures`, asked as the program asks it (OK and Cancel under "Overpaid Procedure Warning"; Cancel sends nothing), the Block a
  refusal in the program's words. Opened from Edit Procedure's insurance grid it sends `Context` `ProcEdit` (the save) and `Opener`
  `ProcEdit` (the delete), so the API checks the procedure as `NoPermissionProc` does. Opened from an ERA's payment, its delete sends
  `Opener` `EraClaimPay`, which says so (2026-12-27); from Edit Claim and the other payment windows it sends none.

**Edit Claim and Edit Procedure (S11 to S14):**

- **S11:** Edit Claim's ortho zeroing (`OrthoAutoZero`), Edit Procedure's Do Not Bill to Ins (`ProcEditNoBillIns`, `NoBillIns` alone), its
  date carried to the claim procedures (`ProcFieldsToRows`, `ProcDate` alone, as `UpdateComparison` writes it) and Edit All Procedures'
  provider, clinic and date (`ProcFieldsToRows`, what changed) go through `updateClaimProc` with their case and fields only, with no
  permission and no log, as the program writes them. Before the close's recompute Edit Procedure sends each stored row whose provider
  (`TrySetProvFromProc`) or clinic changed (F18), against the rows as stored when the save began.
- **S12:** Edit Claim's OK recalculating the next insurance's claims sends `Context` `NextInsuranceRecalc` (`ClaimView`, no log). The body is
  `Recalculate` alone: the API refuses this context with anything beside it (`422`, `recalculation_only`), and until this was corrected it refused every one.
- **S13:** Split makes no follow-up save of the new claim: `splitClaim` sets it `I` to `W` itself; the original claim's `I` to `W` goes
  with the window's own save, as the program's does.
- **S14:** Resend asks the next insurance's question the API asks back (`resendClaim` with `Answers`), as Send Claims asks it, a Print
  answer's claims printed by the program; the API receives the claim as no payment when the practice does that.

**Payments, sending, making claims and the writers outside the windows:**

- **S7:** a new insurance payment on the automatic deposit is made on it by `createClaimPayment` (`DepositNum`); the follow-up update is
  gone. **S8:** Edit Deposit's save, delete and detach send `Context` `DepositEdit` with `DepositNum` alone (Deposit Slips, as Edit Deposit
  checks it).
- **S15:** Claims to Send's Retry sends the delivery the window showed (`DeliveryNum`); the API logs the program's two texts.
- **S16:** the Send answer's `icd9_codes` question is asked in the program's words ("There are ICD-9 codes attached to a procedure. Would
  you like to send the claim without the ICD-9 codes?").
- **S18:** Procedures Not Billed's group with a claim already sends `HasPriClaim`, `HasSecClaim` or `HasTertiaryClaim`, as the program
  passes them; the missing claims alone are made.
- **S22:** a blank insurance adjustment date is sent as `0001-01-01` (no date) on Add and on an edit, as the program stores it.
- **S24:** the Income Transfer window's pay-as-total transfer of a claim with no procedure rows sends the program's current clinic for the
  unearned split and has the splits the API made by their numbers (the Family Balancer, which told their amounts, runs in the API since). **A bug fix on both paths:** the program put the
  claim's number into the unearned payment's `ClinicNum`; it now puts the claim's clinic there, as the API does (the owner accepted it, 2026-12-17).
- **S26:** the plan repair (`InsSubs.ValidatePlanNum`) drops the subscriber's claim procedures with `Context` `PlanRepair` (no permission).
- **Gap (b):** the skipped preauthorizations' detach at the ERA window's Batch (`EtransL.FinalizeBatchPayment`) and the ERA automation's
  finalization (`Etranss`) catch the API's failure: the window shows it and finalizes nothing; the automation reports it as the payment's
  finalization error.
- **Gap (c):** the new Existing Other procedure that insurance history deletes again when the API could not make its row is deleted with
  no API call when it has no claim procedure rows (a forced delete of no rows), so the undo works while the API is not answering: one
  message, nothing half done.
- **Gap (d):** New Claim's later claims (`Step` `Others`) refused after the API made the secondary are headed "Tertiary Claim Error", the
  secondary counted and read back: the program reads the procedures' secondary claims before and after the call.

S4, S9, S10, S17, S19, S20, S21, S23 and S25 change nothing on the program's side: the API does what the program did (the medical EOB
stays at Edit Claim's OK; a detach and a delete on the payment's own automatic deposit; `DateInsFinalized`; the questions only after a
secondary made in the call; Zero Out's steps; the assignment with no permission and `UserNum` 0 removing the follow-up rows; Reports for
the ERAs' acknowledge and missing summaries; the program's patient-mode texts; each procedure's own history in a Cumulative call).

## (b) The docs

The design's section 4.3 (Split), section 8 (the answers' commits, E8, the bug fix of S24) and section 9; the deviations of
[CLAIMS-MOVE-12](CLAIMS-MOVE-12.md) and [CLAIMS-MOVE-7](CLAIMS-MOVE-7.md) that S5, S7 and S8 closed; E8 in
[CLAIMS-MOVE-11](CLAIMS-MOVE-11.md). None of the deviations prepared for a declined answer is recorded: every answer was yes.

## Deviations

The owner accepted every difference of the claims move on 2026-12-17 ([owner-questions.md](../decisions/owner-questions.md#the-claims-moves-differences-accepted-g-ch-auto-5-approved-release-held-2026-12-17)).


- **The pay-as-total unearned payment's clinic** (a bug fix, both paths, accepted by the owner on 2026-12-17): the claim's clinic, where the program
  put the claim's number.
- **The ICD-9 question is asked once for all the claims** (the API's answer, S16): `sendClaims` asks `icd9_codes` once for the claims of
  the call, where the program asked "There are ICD-9 codes attached to a procedure..." for each claim.
- The deviations of [CLAIMS-MOVE-12](CLAIMS-MOVE-12.md) that remain: a merge's Retry, every Edit Insurance Plan save reaching the API, the
  next insurance's claim before the medical EOB, Send Claims' received-as-no-payment refresh, a tracking entry with no error code, Request
  Benefits' Cancel, Canadian Reverse.

## Follow-up: the tertiary refused after the secondary (Q3, OpenPMS-Dental-API 15880a3)

OpenPMS-Dental-API d4c17a0 states what the program does when Step Others makes the secondary and the tertiary is refused: the secondary
stays written with its log, and the answer is `200`. 15880a3 gives the refusal in `ClaimCreateResult`'s `ErrorText` and `ErrorTitle`
("Tertiary Claim Error"), no longer among the `Messages`. `ClaimsAreaRouted.CreateClaims` keeps them (`PartialErrorText`,
`PartialErrorTitle`), and `ClaimL.ReadBackCreated` shows the notices and then logs the refusal with `LogClaimError` under its heading, as
the program's `CreateClaim` does (the wrapper's `HasError` and `ErrorMessage`; a message box when verbose). This covers the Account's New
Claim and Procedures Not Billed. OpenPMS-Dental-API 267e456 widens the fields to every secondary or tertiary refused after a claim was made
(with or without `Step`, "Secondary Claim Error" or "Tertiary Claim Error"), read on the same paths; with no claim made it is the `422` as
before. Gap (d)'s read-back stays for a refusal of the whole call.

The ERA claim payment window's Claim Procedure window no longer writes its own logs while served (`formClaimProc.IsLogTheApis`):
`receiveEraClaim` writes them for the rows changed there (d4c17a0, built in the API service), as `receiveClaimPayment` does for Edit
Claim's payment windows (S5). The program release and the API deploy go together. Tests:
`ClaimsCreateApiTests.CreateClaims_TertiaryRefusedAfterTheSecondary_ClaimsReadBackAndTheRefusalApart` and
`CreateClaims_NothingRefused_NoPartialError`.

## Tests

`OpenPmsApiTests.ClaimsMove13Tests` (new): a payment row's changed columns only (S1) and matched to its old row by number or key; By
Total's date (S2); the deleted total row (S3) and its wiring; the ERA rows without status or plan; `updateClaimProc`'s four cases in the
query with their fields only, a refusal's words; `ProcFieldsToRows` only what differs, sent once; `saveClaimEdit`'s
`NextInsuranceRecalc`; Edit Claim's and Edit Procedure's wiring (Mark All Received at the payment, the ortho zeroing, the next insurance's
recalculation, Split without the follow-up save, Do Not Bill to Ins, the date loop, the provider and clinic, Edit All Procedures);
`saveClaimProc`'s overpaid question answered and cancelled, and `ProcEdit`; `deleteClaimProc`'s `Opener`; the Claim Procedure window's
outage, checks and logs (source order); Edit Deposit's case; Resend's question; Procedures Not Billed's flags; a blank adjustment date;
the pay-as-total clinic and splits; the plan repair's case; gaps (b) and (c) in source order. `ClaimsReviewCallsTests`,
`ClaimsEditApiTests`, `ClaimsPaymentApiTests` and `ClaimsReviewFailureTests` follow the changes (the deposit on the create, Retry's
delivery, the later claims' heading, Edit Deposit's case, the ERA rows' status). `InsuranceTests.PayAsTotalClinicDbTests` (new): the
legacy transfer's unearned payment has the claim's clinic. The switch false runs the program's code, covered by the database suites.
