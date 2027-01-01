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
  A note that was not changed in the window goes as it is stored, read just before: the API asks for one. Once it takes `EraWindowClosed` alone, as
  its specification has it, that one request is enough.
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
  finalized, as the program does. Since 2026-12-26 the message names the patient of each claim left, as the program's does: a claim that was
  not posted with its reason, and a claim of the ERA that matches none by the name the payer gave
  (`ClaimsEraRouted.MakeAutomationResult`); the API answers numbers only.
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
  *Bug fixes* (2026-12-26; the program's own, `tests/BPROCTests/EraSplitProcsDbTests.cs`; `splitEraClaim` is to do the same):
  - A picked row of a procedure whose insurance payment is not 0 (`InsPayAmt`; a preauthorization's estimate does not count) stops the split before anything is written: "All selected procedures must have zero insurance payment
    amounts.", Edit Claim's rule and words (`Claims.HasPaymentToSplit`). The program checks it before the operation is sent.
  - The totals of both claims are made of the rows **as stored**, never of what the ERA filled in or staff typed, because the split is stored at once and the window may then be closed without Save. The first claim loses, for each picked
    row, the deductible, estimate, payment and write-off that row had as stored; the new claim's totals are the sums of its rows as they are stored after the split. The rows themselves move unchanged but for the claim, the payment
    plan and a supplemental row's fee, which is 0. A row that the window's opening added (a supplemental one) had nothing in the first claim's totals, so nothing is taken off for it, and it brings the new claim a total of 0.
  - Example: a claim of two procedures of 100.00, each stored with a deductible of 4.00, an estimate of 66.00 and a write-off of 15.00 (the claim: fee 200.00, deductible 8.00, estimate 132.00, paid 0.00, write-off 30.00). The ERA gives
    each 70.00 paid, 10.00 deductible, 20.00 write-off. The second procedure is picked with 0 typed as its payment. The program left the first claim with a deductible of -2.00 and a write-off of 10.00, and the new one with 10.00 and 20.00,
    while its row had 4.00 and 15.00; with nothing stored before, the first claim had -10.00 and -20.00. Now both claims have fee 100.00, deductible 4.00, estimate 66.00, paid 0.00, write-off 15.00, also when the window is closed without
    Save. After Save (`receiveEraClaim`) the first claim has deductible 10.00, estimate 66.00, paid 70.00, write-off 20.00, and the new claim is unchanged.
  *A condition of the next release: a payment row that nobody saw* (the API's fault, in version 0.5.3 too; found by the [API trial](../specs/api-trial.md), 2026-12-26). `receiveEraClaim` works the window's rows out again from the
  claim as it is **after** the split. The ERA's line of the split-off procedure belongs to no row of the claim any more, so a total payment row is made for it; the request does not name that row, and a row left out kept the API's values,
  so it was saved. Example: a claim of 200.00 and 1200.00, of which the ERA pays 100.00 and 500.00 with write-offs of 100.00 and 700.00; the second procedure is typed to 0, split off, and the window saved. The claim that stays had paid
  100.00 and write-off 100.00 when the program saved; through the API it had paid 600.00 and write-off 800.00, and the family owed 0.00 instead of 1200.00. With total payments not allowed (`EraAllowTotalPayments`) nothing is saved, and
  the refusal is about a row that is not on the screen. With a supplemental payment it is a supplemental row for the split-off procedure on the claim it left: that claim had paid 650.00 instead of 150.00, and the family owed 750.00
  instead of 1250.00. **What is needed of the API before the release:** a row the save itself made (a `RowKey` without a `ClaimProcNum`) that the request does not name is not written; a stored row left
  out keeps its values. The program names every row of its window and no other (`ClaimsPaymentApiTests.ReceiveEraClaim_AfterASplit_EveryRowOfTheWindow_AndNoOther`). When the ERA is opened again after a split, the total payment row is
  right: the program makes it too, and staff see it; with all its amounts set to 0 both claims come out right (tried, both ways).
  Auto Process splits before it works the rows out, so it has no such row. The trial compared it: a claim of 200.00 and 1200.00, the crown denied with a code that is not posted by itself (CO-97), the ERA paying 100.00 for the filling, and the
  automatic split on; the claims, their rows and the family's balance were alike.
  How staff correct a claim that already has such a row (each way tried, by the program's own code and through the API, with the same end):
  - *Not on an insurance payment:* open the claim, delete the row that belongs to no procedure (or set its amounts to 0), and save. Then open the split-off claim and enter its payment.
  - *On a finished insurance payment:* its window has no Detach. Open the payment, Edit, type another amount and confirm that it becomes a partial payment; Detach is there now. Detach the claim, delete the row in the claim, and enter the
    payment of the split-off claim. Open the payment again, attach both claims, and type the right amount: the claims add up to it, and it is finished again. Its amount stays what the payer sent.
  - *On a deposit slip too:* the program and the API refuse another amount, and a slip can't be changed after it was made. It has to be deleted and made again, or the payment stays where it is and only the write-off of the row is set to 0,
    which a finished payment allows. This is read in both sources, not tried; each such claim is decided by itself.

  How many claims to look at, with either row; it only reads and only counts, and is run only when the owner says so. A payment that staff entered knowingly after a split is counted too:

  ```sql
  SELECT 'Claims with an ERA payment row after a split' AS What,COUNT(DISTINCT cp.ClaimNum) AS HowMany,
  	COUNT(DISTINCT CASE WHEN cp.ProcNum<>0 THEN cp.ClaimNum END) AS OfTheseBySupplementalRow,
  	COUNT(DISTINCT CASE WHEN cp.ClaimPaymentNum<>0 THEN cp.ClaimNum END) AS OfTheseOnACheck,
  	COUNT(DISTINCT CASE WHEN pay.DepositNum<>0 THEN cp.ClaimNum END) AS OfTheseOnADeposit
  FROM claimproc cp
  INNER JOIN claim first ON first.ClaimNum=cp.ClaimNum
  INNER JOIN etrans835attach af ON af.ClaimNum=first.ClaimNum
  INNER JOIN etrans835attach an ON an.EtransNum=af.EtransNum AND an.ClpSegmentIndex=af.ClpSegmentIndex AND an.ClaimNum>af.ClaimNum
  INNER JOIN claim new ON new.ClaimNum=an.ClaimNum AND new.PatNum=first.PatNum AND new.DateService=first.DateService
  LEFT JOIN claimpayment pay ON pay.ClaimPaymentNum=cp.ClaimPaymentNum
  WHERE cp.Status IN (1,4)
  AND (cp.ProcNum=0 OR EXISTS (SELECT 1 FROM claimproc moved WHERE moved.ClaimNum=new.ClaimNum AND moved.ProcNum=cp.ProcNum))
  AND (cp.InsPayAmt<>0 OR cp.WriteOff<>0 OR cp.DedApplied<>0)
  AND cp.SecDateEntry>=DATE(an.DateTimeEntry);
  ```

  Tried on a scratch database with made-up rows: it counted a claim with such a payment, one with only the write-off (on a check) and one with a supplemental row of the procedure that left, and not a total payment without a split, one of zeros, one older than the split, or a claim whose ERA
  line is matched to another patient's claim too.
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
- *Deviation (G26):* a picked file is attached after the write, so a next insurance's claim the Send answer sent went without it (the
  program attaches it before sending). The claim's `EoB` paperwork flag (`AttachedFlags`) and the `ClaimEdit` security log "Medical EOB
  attached to the claim from" are written by the API since [CLAIMS-MOVE-11](CLAIMS-MOVE-11.md) (`createClaimAttach` with `MedicalEob`,
  OpenPMS-Dental-API 8d73825), and the codes and choices are the specification's.
- **Tests:** `OpenPmsApiTests.ClaimsMedicalEobApiTests` (8: the codes; Yes, then No to the files, the picked file copied and attached after
  the save; a Yes with no files question picked before the next claim and the last one after the save; no A to Z folder; a refused save
  attaching nothing; `createClaimAttach` refused, the copy removed; Step Others' medical EOB and Print answer printed after, and nothing printed
  when refused); `ClaimsAreaSwitchTests` (48).
