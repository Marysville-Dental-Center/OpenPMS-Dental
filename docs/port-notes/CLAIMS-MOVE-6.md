# CLAIMS-MOVE-6: the ERA windows through the OpenPMS API (program part)

The design: [claims-move-program.md](../specs/claims-move-program.md), section 4.6. The operations: `attachEraClaim`, `detachEraClaim`,
`updateEtransNote`, `deleteEra`, `addMissingEraSummaries` and `getEtrans` of the specification (OpenPMS-Dental-API), generated in the client.

## Done

With the claims switch true, each writer is routed where the program's own code writes:

- **A claim of an ERA matched** (`Etrans835Attaches.CreateForClaim`: the ERA window's double-click, Add Tracking Status and Find Claim Match;
  the program's automatic posting) calls `attachEraClaim`; the ERA claim (and, where the caller asks for it, the list of matches, read back)
  is left as the program leaves it. Nothing is sent when the claim is already matched and no new match is asked for, as before.
- **Unmatched** (`Etrans835Attaches.DetachEraClaim`: Detach, Add Tracking Status with an error code, the skipped preauthorizations at
  Batch) calls `detachEraClaim`; the ERA claim counts as matched to claim 0, as the program's row says.
- **The ERA window's close** calls `updateEtransNote` with `EraWindowClosed` and the transaction's ETag from `getEtrans`: the note, and what
  the close writes (the acknowledgement code, the ERA's summary, the security log). The window sets the acknowledgement code in memory as before.
- **Edit Transaction's Save and Print** call `updateEtransNote` for the transaction, and Save for its acknowledgement's note too; a refusal
  is shown in the API's words and the window stays open.
- **Delete an ERA** (`EtransL.TryDeleteEra`), after the program's status check and question, calls `deleteEra` with the ETag; a refusal
  (`409` `era_has_received_claims`) is shown in the API's words.
- **The ERAs' missing summaries** (`EtransL.AddMissingEtrans835s`, before the ERAs window and the automatically processed ERAs report list
  them) call `addMissingEraSummaries` for the range; a refusal is logged and the list shows what is there.
- **The claim picked by hand** (`Claims.UpdateClaimIdentifier`) writes nothing with the switch true until gap G16 is answered.
- The switch adds `getEtrans`, `updateEtransNote`, `deleteEra` and `addMissingEraSummaries` to the operations it requires (33).
- **Tests:** `OpenPmsApiTests.ClaimsEraApiTests` (8: a match's body and the ERA claim in memory; no call for a claim already matched; an
  unmatch; the identifier written nowhere; the close's and a note's `updateEtransNote` with the ETag; not served, no call; `deleteEra` with the
  ETag and its refusal; the summaries' date range and a refusal only logged).

## Follow-up: the match, Batch and Auto Process (G16, G17, G19, OpenPMS-Dental-API 158811d)

- **The match** (G16): `attachEraClaim` keeps the ERA links of the claim procedures entered from that ERA claim and fills an empty
  `OrigRefNum` from its payer claim number, as the program's `CreateForClaim` does. A claim picked by hand (`ClaimSelectionHelper`) sends the
  ERA claim's tracking number (not empty or `0`) as `ClaimIdentifier` with its match (`CreateForClaim`'s `claimIdentifierPicked`, from both
  places the window picks a claim); `Claims.UpdateClaimIdentifier` writes nothing with the switch true.
- **Batch** (G17): after the program's own row check, `finalizeEraPayment` with `Partial` (its question `detach_era_preauths` asked as the
  program asks it, a No making nothing; its refusals shown in the API's words in the copy-paste box the program uses), then the program's
  payment windows on the payment it made (`FormFinalizePaymentHelper`: their saves and Cancel are the claim payment operations of
  CLAIMS-MOVE-7), then `finalizeClaimPaymentDates` for the date finalized (`ClaimProcs.DateInsFinalizedHelper`, also Edit Claim's insurance
  check's once G22 is built).
- **Auto Process** (G19): after the program's permission checks, the window's note is saved first when it was edited (`updateEtransNote`),
  then `autoProcessEra`; the window reads the ERA again, shows the note the API wrote, and shows the program's result message made from the
  answer (`Status`, the claims posted, the payment, `PaymentFinalizationError`, each claim left with its reason), closing when the ERA is
  finalized, as the program does. *Deviations:* the message lists the claims the API could not match among the claims it could not post
  (the program lists their names apart), and leaves out the automatic splits' lines, which are in the ERA's note.
- The question loop's choice values keep their capitals (`Yes`, `No`, `WaitingToSend`; CLAIMS-MOVE-5 follow-up).
- The switch adds `finalizeClaimPaymentDates` to the operations it requires (43).
- **Tests:** `ClaimsEraApiTests` (+7, one changed: the identifier with the match, none when not picked by hand; Auto Process with the note
  first and its answer as the program's result, a refusal in the program's words; Batch's question and partial payment read back, a No
  making nothing, a refusal in the API's words; `finalizeClaimPaymentDates` with and without one claim); `ClaimsAreaSwitchTests` (43).

## Follow-up: the ERA claim payment window (G18, OpenPMS-Dental-API 158811d, pinned at 2bbb8e5)

- **Before the window** (`EtransL.ImportEraClaimData`): `previewEraClaim` asks the program's questions (entered already from this ERA claim,
  the same payment from another ERA, a supplemental payment: Yes or No as the program asks them, a No making nothing; the insurance payment
  plan in the program's `FormPayPlanSelect`, whose Cancel goes on with none) and answers the window's rows. Nothing is inserted before the
  window: the rows the preview makes (the supplemental rows, the total row) have `ClaimProcNum` 0 and their `RowKey`, kept in the claim
  procedure's `TagOD` so the window's copies keep it (`ClaimsPaymentRouted.PreviewEraClaim`); a supplemental row copies the received row of
  its procedure and the total row is made from the claim, as `TryImportEraClaimData` makes them. A Cancel of the window deletes nothing.
- **Save** (`butSave_Click`): the window's own checks (the overpaid check, the grid's values, the total rows, the EOB totals' question) run
  as before; then `receiveEraClaim` with the window's rows (`ClaimPaymentEntry`, `Supplemental` for a supplemental payment, else
  `ByProcedure`; new rows by `RowKey`), `InsPayPlanNum` and the window's `IncludeWriteOffPercCoPay` box. The allowed fees' question
  (`save_allowed_fees`) and the next insurance's question (CLAIMS-MOVE-5's asker, a Print answer's claims printed by the program) come back
  as its questions; the receive, the audit entries, the snapshot and the security log are the API's.
- **Split Procs** (`butSplitProcs_Click`): the empty selection and the grid's values are checked here; `splitEraClaim` makes the program's
  other checks in its order and words (the overpaid check's Continue as the question `overpaid_procedures`); for a preauthorization whose rows
  were not `Preauth`, the API sets them back and splits nothing (`409` `claimprocs_changed`), and the window sets them so in memory, as
  `ClaimL.ClaimIsValid` does. `splitEraClaim` follows `butSplitProcs_Click` (OpenPMS-Dental-API 94bbe06): the split claim inserted as
  `Claims.InsertSplitClaim` does, a plain `etrans835attach` row for it (not moved), and the multi-visit groups of every row that was on the
  claim updated as `ProcMultiVisits.UpdateGroupForProc` does, inside the operation; so the window neither calls `updateMultiVisitClaims`
  nor updates the groups itself when served. After a split the claim's totals are read back.
- **The Claim Procedure window** opened from it deletes a row the preview made (`ClaimProcNum` 0) only from the window's list.
- *Deviations:* Split Procs checks the grid's values before the overpaid procedures (the program checks the overpaid procedures first); the
  next insurance's question is asked before the receive is written (the API asks every question first). The medical EOB prompt, not offered
  here at first, is offered again (the follow-up below).
- The switch adds `previewEraClaim` and `splitEraClaim` to the operations it requires (45).
- **Tests:** `OpenPmsApiTests.ClaimsPaymentApiTests` (8: not served, nothing sent; the questions first, then the rows as the program's claim
  procedures with their keys; a No and a refusal; the save's body with the window's rows, new ones by key, and the answers in the payment; a
  refusal and `ByProcedure`; Split Procs by number or key with the overpaid question, the totals read back; a preauthorization's rows set
  back; the payment plan question); `ClaimsAreaSwitchTests` (45).

## Follow-up: the medical EOB after a served save (G26, CLAIMS-MOVE M6)

The program's medical EOB prompt (`MedicalEobL.PromptToAttachMedicalEob`, on when Preferences, Account, Claim Receive asks for it) after the
ERA claim payment window's Save, and after New Claim's later claims (`createClaimsFromProcedures` with `Step` `Others`), with the claims switch
true. The API asks it itself (the specification's session, 2026-12-17); only the file picker stays the program's.

- **The questions:** `receiveEraClaim` and `Step` `Others` ask `medical_eob.{ClaimNum}` ("Attach the medical EOB to the primary dental
  claim?", the claim's date of service and carrier) and, when the medical claim's payment has EOB files, `medical_eob_files.{ClaimNum}`
  ("Attach them? Choose No to pick a file instead."), each as `409` `question` before anything is written. The program answers them with its
  own Yes and No boxes titled Medical EOB (`MedicalEobAsking`, made by `MedicalEobL.MakeAsking`); every other question goes to the program's
  asker as before. Yes to the files: the API attaches them (`ClaimAttaches.AttachMedicalEob`). When the A to Z folder is not used, the
  program's message is shown after a Yes, No is answered and the other claims are answered No without asking, as the program stops asking.
- **The file picker:** No to the files, or Yes to a claim with no files question after it, opens the program's picker (Select the medical
  EOB) at the point the program opens it (before the next claim is asked about; the last claim's after the save). After the save succeeded the
  program copies each picked file into the claim attachment folder under a new name, as `ClaimAttaches.AttachFileToClaim` copies it, and
  makes its row through `createClaimAttach` (`ClaimsMedicalEob.AttachFileRouted`; a refusal removes the copy and is shown in the API's words).
  A save cancelled or refused attaches nothing.
- **Edit Claim's own prompt** at OK (after a payment entered) attaches the same way with the switch true (`ClaimsMedicalEob`): the payment's
  EOB files and a picked file are copied by the program and their rows made through `createClaimAttach`; nothing writes the claim directly.
- **New Claim's later claims** go through `ClaimsAreaRouted.CreateClaimsAsking`, so a Print answer to the next insurance's question prints
  those claims after they are made, as `ClaimsNextInsurance` prints them for the other operations (it was not printed before).
- The transport keeps a question's code with dots between its parts (`ApiTransport.CleanQuestionCode`: a to z, 0 to 9, `_` and `.`, at most
  80 characters, not starting or ending with a dot); a code was letters, digits and `_` only, so these questions were dropped as refusals.
- The switch adds `createClaimAttach` to the operations it requires (48).
- *Deviations (G26, open):* the pinned specification (66adf61) names the medical EOB among the questions of `receiveEraClaim` and `Step`
  `Others` but gives neither the codes nor their choices, and `createClaimAttach` makes the row only: for a picked file, and in Edit Claim's
  served prompt, the claim's `EoB` paperwork flag (`AttachedFlags`) and the `ClaimEdit` security log "Medical EOB attached to the claim from"
  are not written; and a picked file is attached after the write, so a next insurance's claim the Send answer sent went without it (the
  program attaches it before sending).
- **Tests:** `OpenPmsApiTests.ClaimsMedicalEobApiTests` (8: the codes; Yes, then No to the files, the picked file copied and attached after
  the save; a Yes with no files question picked before the next claim and the last one after the save; no A to Z folder; a refused save
  attaching nothing; `createClaimAttach` refused, the copy removed; Step Others' medical EOB and Print answer printed after, and nothing printed
  when refused); `ClaimsAreaSwitchTests` (48).
