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
  checks and the preauthorization's EOBs; the API writes the security log.
- **Receiving a claim as no payment** (`Claims.ReceiveAsNoPaymentIfNeeded`, the practice's auto-receive without assignment) writes nothing: it
  is the API's send and print to do it (gap G15).
- The switch adds `undoClaimSends` to the operations it requires (29).
- **Tests:** `OpenPmsApiTests.ClaimsSendApiTests` (11: the send's body and the items marked sent; `claims_invalid` in the API's words with each
  claim's reason, nothing marked; a print's `markClaimsPrinted` and its transaction read back; Undo; no-payment receive writes nothing; the
  validation's findings on the items; Resend and Delete with `getClaim`'s ETag; Retry on its channel; Retry's `not_failed` in the API's
  words).

## Not done here

- **Gap G15:** the specification does not say that `sendClaims` and `markClaimsPrinted` receive a claim as no payment when the practice
  auto-receives claims without assignment (`InsAutoReceiveNoAssign`, `Claims.ReceiveAsNoPaymentIfNeeded`), nor that they then ask the
  secondary prompt (`ClaimL.PromptForPrimaryOrSecondaryClaim`) as a question. Until they do, those claims stay sent with the switch true.
- Edit Claim's Save before its Send and Resend (`UpdateClaim`) and its Delete: CLAIMS-MOVE-7.
