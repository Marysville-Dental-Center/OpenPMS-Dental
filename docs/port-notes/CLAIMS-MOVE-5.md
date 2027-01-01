# CLAIMS-MOVE-5: sending claims through the OpenPMS API (program part, built)

The design: [claims-move-program.md](../specs/claims-move-program.md), sections 4.4 and 6. The operations: `validateClaims`, `sendClaims`,
`markClaimsPrinted`, `undoClaimSends`, `resendClaim`, `retryClaim`, `deleteClaimWithProcedures` and `getClaim` of the specification
(OpenPMS-Dental-API), generated in the client.

## Done

With the claims switch true, each writer is routed where the program's own code writes, so every window that sends, prints or undoes goes
through it (`ClaimsSendRouted`):

- **The send** (`Eclaims.SendBatch`: Send Claims' Send, Edit Claim's Send, the predeterminations the program sends) calls `sendClaims` for the
  batch after the windows' own checks; the queue items are marked sent in memory as the program marks them. A refusal (`422`
  `claims_invalid` with each claim's reason from the problem's field errors, `409` `attachments_incomplete`) is shown in the API's words and
  nothing is marked.
- **A print** (`Etranss.SetClaimSentOrPrinted` with a printed transaction: Send Claims' Print and Preview, Claim Print, Edit Claim's Print,
  the mailings' print) calls `markClaimsPrinted`; the claim's newest transaction is read back as the program's code returns it.
- **Send Claims' Validate** (and the validation before a send) takes `validateClaims`' findings onto the queue items: the missing data and
  warnings in the program's words, valid when the API can send the claim; a claim held only for its procedures' attachments says so.
- **Undo** (`Etranss.Undo`) calls `undoClaimSends` for the transaction: the claim back to waiting to send whatever its status was, the
  transaction kept, as the program writes it.
- **Edit Claim's Resend** calls `resendClaim` (as a replacement, or the original again) with the claim's ETag from `getClaim`, after the
  window's own checks and save.
- **Claims to Send's Retry and Retry by Fax** call `retryClaim` (the failed parts sent again on the channel chosen, the claim marked sent with
  its security log) instead of the delivery retry and the program's own mark.
- **Send Claims' Delete Claim** for a claim with no procedures calls `deleteClaimWithProcedures` with the claim's ETag, after the window's
  checks and its question about a preauthorization's EOBs, which the API deletes with the claim; the API writes the security log.
- **Receiving a claim as no payment** (`Claims.ReceiveAsNoPaymentIfNeeded`, the practice's auto-receive without assignment) writes nothing: it
  is the API's send and print to do it (gap G15, built in the follow-up below).
- The switch adds `undoClaimSends` to the operations it requires (29).
- **Tests:** `OpenPmsApiTests.ClaimsSendApiTests` (11: the send's body and the items marked sent; `claims_invalid` in the API's words with each
  claim's reason, nothing marked; a print's `markClaimsPrinted` and its transaction read back; Undo; no-payment receive writes nothing; the
  validation's findings on the items; Resend and Delete with `getClaim`'s ETag; Retry on its channel; Retry's `not_failed` in the API's
  words).

## Follow-up: the receive as no payment and the next insurance question (G15, OpenPMS-Dental-API 158811d)

- **`sendClaims` and `markClaimsPrinted`** receive a sent or printed claim as no payment when the practice auto-receives claims without
  assignment, and ask the next insurance question (`next_insurance_claims`; `primary_claims` after a medical claim) as a `409` `question`
  before anything is written; the program answers it in `Answers` and sends the same request again (`ClaimsNextInsurance.SendAsking`).
- **The question is the program's prompt** (`ClaimsApiQuestionL.AskNextInsurance`): `PromptForPrimaryOrSecondaryClaim`'s title, words and radio
  buttons, for the choices the API offers (`WaitingToSend`, `Send`, `Print`, and `DoNothing` unless the practice forces the status). Since the
  send and print reach it from the business layer, the program registers its asker and its print at start-up (`ProgramEntry`, as
  `CrashReport.FuncAppState`); where none is registered a question is cancelled and nothing is sent.
- **Print** leaves the claims the question names (`question.claimNums`) waiting to send; the program then prints them as the prompt prints
  them (`ClaimL.PrintClaimsChosenByQuestion`: the same printer question, the retry on a failed print) and marks each with
  `markClaimsPrinted` and `AskNextInsurance` false, so it is received as no payment if needed and not asked about again.
- **`Claims.ReceiveAsNoPaymentIfNeeded`** writes nothing with the switch true and answers whether the API's send or print received the claim
  as no payment (received today, not a preauthorization, nothing paid, every row received but a capitation or overpayment row), so the
  callers refresh what they show as before; **`PromptForPrimaryOrSecondaryClaim`** asks and writes nothing then (the API asked it). Edit Claim
  takes a claim the API received on its send or print as received (`ReceiveAsNoPaymentIfNeeded` of the window), and leaves the next
  insurance's recalculation to the API there.
- **Deviations** (recorded in the design, section 8, G15): Cancel on the question with the force-status preference on answers
  `WaitingToSend` (the program's Cancel leaves the claims as they are; with no Do nothing offered the API needs an answer); Send Claims'
  Print of several claims asks the question with each claim's mark, where the program asks it once after the last print.
- **Gap G25:** the automatically processed ERAs' Process Secondary Claims (`FormRpEraAutoProcessed`) asks the question for a received claim by
  itself; built in the follow-up below.
- **Tests:** `ClaimsSendApiTests` (+4, one changed: the receive read back, the program writing nothing; the send's question asked and the same
  request sent with the answer, the question's claims; no one to ask sends nothing; Print's claims printed after the mark, their marks not
  asking again; Cancel's answer).

## Follow-up: Process Unsent Claims of the Next Insurance (G25, OpenPMS-Dental-API 66adf61)

- The automatically processed ERAs report's **Process Unsent Claims of the Next Insurance**
  (`FormRpEraAutoProcessed.MenuItemProcessSecondaryClaims_Click`) goes through `applyNextInsuranceClaims` with the ERA, the ERA's claim
  (`ClpSegmentIndex`) and the claim matched to it (`ClaimsEraRouted.ApplyNextInsuranceClaims`). The report's own checks run first as before;
  the API checks again in the program's order and words (`422`, shown), then always asks `next_insurance_claims` (the program's question with
  the default argument), answered through `ClaimsApiQuestionL.AskNextInsurance`, and applies the answer as `sendClaims` does; a Print
  answer's claims (`question.claimNums`) are printed by the program after it (`ClaimsNextInsurance.SendAsking`). Cancel writes nothing.
- The switch adds `applyNextInsuranceClaims` to the operations it requires (47).
- **Tests:** `OpenPmsApiTests.ClaimsPaymentApiTests` (+3: always asked, the answer sent and a Print answer's claims printed; a refusal in
  the program's words with nothing asked; a cancelled question writing and printing nothing); `ClaimsAreaSwitchTests` (47).

## Not done here

- Edit Claim's Save before its Send and Resend (`UpdateClaim`) and its Delete: CLAIMS-MOVE-7.
