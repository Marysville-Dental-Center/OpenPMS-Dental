# CLAIMS-MOVE-4: making claims through the OpenPMS API (program part, built)

The design: [claims-move-program.md](../specs/claims-move-program.md), sections 3, 4.2 and 6. The operations: `createClaimsFromProcedures`,
`getClaim` and `cancelNewClaim` of the specification (OpenPMS-Dental-API), generated in the client.

## Done

With the claims switch true, the program's claim creation calls `createClaimsFromProcedures` with the program's own choices, after its own
checks and selection (which only read), and opens or counts what the API made, read back from the database:

- **Account:** the toolbar's New Claim (`CreateClaimFromWrapper`, verbose: `ClaimType` `P`, `Source` `Account`; Edit Claim opens on the lead
  claim as a new claim, and the unearned payment is offered after its OK, as before); the Insurance menu's Primary, Secondary and Medical
  (`P`, `S`, `Med`) and Other (`Other` with the plan, subscriber and relationship chosen in its window).
- **Procedures Not Billed to Insurance's New Claims** (`CreateClaimFromWrapper`, not verbose: `Source` `ProcNotBilled`); the claims made are
  counted and a refusal is listed under the patient, as before.
- **Preauthorizations:** the Treatment Plan's PreAuthorization button and `PreAuthClaims.Create` (the Chart's Create Preauth Now and the
  predeterminations the program makes): `ClaimType` `PreAuth`, the plan, subscriber and relationship, `Source` `TreatPlan`, after the program's
  own checks.
- **The question loop** (`ApiClaims.SendAnswering`): a `409` `question` is asked as the program asked it (OK and Cancel, Yes and No, or Yes,
  No and Cancel as a message box, any other choices as a list; `ClaimsApiQuestionL`), and the same request is sent again with every answer so
  far in `Answers`. Cancel sends nothing more and makes nothing. A question asked again after its answer, or more than ten, is a refusal, not a
  loop. `PreAuthClaims.Create`'s confirmation (`funcConfirm`) answers the API's question: yes is its first choice.
- **Refusals** are shown in the API's words; `422` `claim_not_made` also shows the program's words, which the specification puts in the
  problem's detail (`ApiException.UserDetail`, kept only for that code, never logged). What the program shows afterwards without asking
  (`Messages`) is shown as the program shows its NoBillIns message.
- **The procedures' attachments** (CH-AUTO-3) are carried by the API with the switch true; with it false the program's own copy runs as before.
- **Edit Claim's Cancel of a new claim** calls `cancelNewClaim` with the claim's ETag from `getClaim`, after the program's own checks; the API
  writes the security log and deletes the claim, its blue book rows and its snapshots as the program's close does. A `409` `payment_entered`
  keeps the window open; any other refusal is shown and the window closes, as the program's own status check closes it.
- **The switch** now requires every operation the routed writers call: `ApiClaims.OperationIds` adds `getClaim` and `cancelNewClaim` (28).
- **Tests:** `OpenPmsApiTests.ClaimsCreateApiTests` (9: the request from the program's choices; a question asked and the same request sent
  again with the answer, the claims read back in the API's order; Cancel sends nothing more; a repeated question is a refusal; the program's
  words of a claim not made shown, any other detail never; the confirmation asker; the message box buttons by the choices' labels;
  `cancelNewClaim` with `getClaim`'s ETag; its `payment_entered` in the API's words); `ClaimsAreaSwitchTests` (the 28 operations).

## Not done here

- **The lead claim alone** (gap G14 of the design): the Account's New Claim makes the primary, opens Edit Claim on it, and makes the secondary
  and tertiary only after its OK (then asks the medical EOB and secondary questions when the primary was received there); the Primary menu
  item makes the primary alone. `createClaimsFromProcedures` with `P` makes all of them at once, so for a patient with a secondary or tertiary
  dental plan both are refused with the switch true, with a message, until the specification can make the lead claim alone and the later ones
  after it.
- Edit Claim's other writes (Save, the new claim's incomplete procedures, payments): CLAIMS-MOVE-7. Send Claims: CLAIMS-MOVE-5. Ortho Auto
  Claims and repeat charges' claims (`Source` `OrthoAuto`, `RepeatCharge`): CLAIMS-MOVE-9.
