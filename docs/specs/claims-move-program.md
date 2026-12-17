# The claims area moves to the OpenPMS API: the program's part (CLAIMS-MOVE)

**Status: designed 2026-12-16; being built in pieces (section 9).** The owner decided the move on 2026-12-16 ("Yes, in this effort";
payments "Yes, moves too (Recommended)"; estimates "Estimates move too") and kept the program's own claims code behind one setting (section
2; [owner-questions.md](../decisions/owner-questions.md), "CLAIMS-MOVE"). The API's side is the service's design (OpenPMS-Dental-API-Service
`docs/claims-move.md`, sections 1, 2, 4.5 and 5, stage 5) and the specification (OpenPMS-Dental-API `6631242`, `adece29`, `51b7a5a`:
`docs/reference/insurance.md`, the operations of the claims area). This document is the program's part: the setting, the switch, every
writer of the area's tables and the operation it calls, the windows in the order they are routed, and what no operation covers yet.

The rules it follows (CLAUDE.md): **a move keeps the program's logic** (the API does what the program did, step by step; the program's own
code stays unchanged behind the switch, as the reference the review compares against, and as the legacy path); **one writer per table**
(with the switch on, the program writes none of the area's tables); **no rows, columns or keys in Open Dental's tables** (the settings are
rows of the program's own table `forksetting`); **every schema change is a fork step**. It imitates the earlier moves: routine maintenance
([MAINT-API](maintenance-api.md)), e-mail ([OS-EMAIL](../port-notes/OS-EMAIL.md)), recalls ([SP-RECALL](../port-notes/SP-RECALL.md)) and
statements ([SP-STMT](../port-notes/SP-STMT.md)): an adapter class per area with one method per writer, `ApiRouting`'s area table, and
tests on the fake API.

## 1. The area

The tables the API becomes the one writer of (the service's design, section 1): `claim`, `claimproc` (every status: claim rows,
estimates, CapComplete, InsHist, adjustments), `claimattach`, `claimattachkind`, `claimtracking`, `claimvalcodelog`, `claimcondcodelog`,
`claimsnapshot`, `claimpayment`, `etrans` and `etransmessagetext` for claims, pre-authorizations, acknowledgements and claim reports (the
API already writes the eligibility and ERA ones), `etrans835`, `etrans835attach`, and `clearinghouse.LastBatchNumber`. Not in it:
procedures, plans and benefits, fee schedules, deposits, patient payments and splits: their saves stay the program's and call the API to
recompute estimates where they call `ComputeEstimates` today. With the switch true the program writes no eligibility request either:
`x270Controller.RequestBenefits` (the Insurance Plan window's Eligibility through the OpenPMS API connection, and the batch insurance
verification) is refused until an operation makes and records the 270 for it (G29); the 270 window's note goes through
**updateEtransNote** and its Delete is refused (G29), CLAIMS-MOVE-10.

## 2. The settings

Two settings of the program, kept in its own settings table `forksetting` ([fork-settings-table.md](fork-settings-table.md)), read by the
OpenPMS API from that table (specification `51b7a5a`):

| Key | Name in Setup | Values | Missing row | Written by |
|---|---|---|---|---|
| `ClaimsLegacyProgram` | **Legacy Open Dental claims** | `0` (trimmed) off: the API owns the claims area once it serves it. `1` on: the program owns it, with its own claim connections; any other value, blank or a missing row reads as on, by the API and the program alike (aligned 2026-12-16), so a value neither wrote never hands the area to the API | **on** (the program's), by the API and the program alike: the API cannot tell an older program from one whose default is off | the API's `setClaimsOwner`, which Setup calls; the program itself only while the API does not list that operation |
| `ClaimCreationTime` | **Make each day's claims at** | `HH:mm:ss`, the time the API's `ClaimCreation` job makes the day's claims | 19:00:00 | the program (Setup permission, security log) |

- **The default is written, not implied.** Missing never means off, so fork step **2026121651**
  (`db/migrations/2026121651_claims_legacy_program.sql`) inserts `ClaimsLegacyProgram` = `0` when the key has no row, and keeps any value
  already there; it is safe to run twice (`INSERT ... WHERE NOT EXISTS`). `ClaimCreationTime` gets no row: its missing value is its default.
  `db/init/new-database.sql` holds the row. The adoption check (`AdoptionRowCheck`) allows this one row in the new `forksetting` table and
  nothing else. Tests: `ForkMigrationTests.ClaimsLegacyProgramStepTests` (a database without the row gets it at `0`, a second run changes
  nothing, a row there keeps its value).
- **Where (ui-organization.md):** both in **Setup > Family / Insurance > Clearinghouses**, a **Claims** group under the list (U2: the
  setup of the claim connections, whose list the setting decides; U12: one window for the claim connections' setup). Shown when this
  computer has an OpenPMS API address (U8); the list is 62 px shorter for it. The setting's name is the owner's ("call it legacy Open
  Dental"), kept in `NoHqTests/Data/brand-kept.tsv` with that reason.
- **Changing Legacy Open Dental claims** (Save): with the API listing `getClaimsOwner` and `setClaimsOwner`, the program reads the owner
  (for its ETag and what is in flight) and calls `setClaimsOwner`; the API writes the row and the security log. Refused with `409
  claims_in_flight` while anything of the area is under way in the API: the window shows the API's words and what is under way
  ("3 claims queued or held for sending, ..."), and keeps the old value. With the capabilities read and those operations not listed (an
  API older than the move), the program writes the row itself (`ForkSettings.Save`, Setup, security log): nothing of the area is the
  API's then. With the capabilities unreadable (no address, the API not answering), the change is refused: only the API can tell whether
  anything is in flight. After a change, every computer reads the new value from the settings cache (the preferences' signal); the window
  asks staff to restart Open PMS on every computer, since a window open during the change keeps its state.
- **The time:** a valid time of day, saved as `HH:mm:ss` (seconds dropped), shown in the computer's time format.

## 3. The switch

`Api.ApiClaims.IsClaimsAreaServed()` decides, at each writer, whether it calls the API:

1. **Legacy Open Dental claims on** (or no row): false, without asking the API. The program's own code runs.
2. **No API address on this computer:** false. (A computer of a practice whose API owns the area has one: every other routed area needs it.)
3. **The capabilities** (this sign-in's, as `ApiRouting.IsRouted` reads them): true when they list the feature **`ClaimsArea`** on
   `/claims` and every operation of `ApiClaims.OperationIds`, in a specification version 1.x; false otherwise. **Until the API lists
   `ClaimsArea`, the switch is false and nothing changes**, so each piece of this package ships ahead of the API.
4. **The API not answering:** when the capabilities this sign-in's session read when it opened list the area, the writer is refused
   (`ApiAreaUnavailableException`, "the claims area cannot be used until it is back"): the area is never written directly while the API
   owns it. When they do not (or the session never opened), false: the API never took the area for this sign-in.

`ApiArea.Claims` is an area of `ApiRouting` (its operations, its feature, its step 2026121651 for the version guard: a computer on an
earlier release, which would write claims itself, stops there) but not of `AreasInThisBuild`, which `IsRouted` serves: it is the one area
with a setting (CLAUDE.md, the rule changed with the owner's decision of 2026-12-16). Windows decide their layout from local facts and
the capabilities read at sign-in, never by asking (`IsClaimsAreaServedKept`, U8). Tests decide the switch through
`ApiRouting.FuncIsRoutedOverride(ApiArea.Claims)`, so the database suites that set it to false keep running the program's code.

**How a routed writer works.** With the switch true, the writer calls its operation and then reads back the rows it changed (the
program still reads the area's tables directly; only writes go through the API), so the caller's lists and windows see what the API
wrote. With it false the existing code runs, unchanged. **Prompts** (the 409 `question` pattern): where the program asks staff during a
write (a $0 procedure, a medical EOB, whether to send the secondary now), the API answers `409` with code `question` and the problem's
`question` (its code, text and choices); the window shows the question with its choices and sends the same request again with the answer
in `Answers`, by the question's code, until the API saves or refuses.

## 4. The writers and the operations they call

Every place the program writes a table of the area (a survey of the program's code, 2026-12-16), with the operation it calls when the
switch is true. **Bold** operations are generated in the program's API client; *(spec)* marks an operation the specification has that
the client does not generate yet (the lead adds it to `tools/api-client/operations.txt`); *(G1, section 8)* and the like name a writer the survey found
without an operation, and the operation the specification gave it (section 8). Writers with no caller (`Claims.SetClaimSentForApi`, `EtransMessageTexts.Update`, `ClaimTrackings.Delete`,
`ClaimSnapshots.Delete`, `Etrans835Attaches.Update` and `Delete`, `ClaimProcs.UpdateProcDate`) are left as they are.

### 4.1 Estimates

| Writer | Operation |
|---|---|
| `Procedures.ComputeEstimates` (the full overload, `saveToDb` true: claimproc insert 3691, update 3787, delete 3612, the ortho case 3711, `ComputeForOrdinal` 4079) | **recomputeClaimEstimates** for the procedure (`PatNum`, `ProcNums`, `IsInitialEntry`, `IsClaimProcRemoveNeeded`, `UseProcDateOnProc`), called after the procedure is saved, then the rows read back into the caller's list as the program leaves it (section 7); built (CLAIMS-MOVE-2) |
| `Procedures.ComputeEstimatesForAll` (and through it `InsPlans.ComputeEstimatesForPatNums`, `PatPlans.Delete`, `InsSubs.MoveSubscribers`, `Patients.SynchClonePatPlans`, `InsPendings.RecomputeForPatient`, database maintenance's `RecalcEstimates`) | **recomputeClaimEstimates** once for the procedures (the Canadian labs left to their parents when the caller says so), then the rows read back; built (CLAIMS-MOVE-2) |
| `Procedures.ComputeEstimates` with `saveToDb` false (a computation: Edit Procedure's fee check, Treatment Plan's lists, `Claims.CalculateAndUpdate`, `CheckFrequency`, `ShouldFeesChange`), `ClaimProcs.CreateEst` (Edit Procedure's Add Estimate), the Treatment Plan lists' `ClaimProcs.Synch` (`GetActiveTpPlanTpRows`), Edit All Procedures' `RecomputeEstimates` | **previewClaimEstimates** (the estimate preview, lead 2026-12-16): it takes the procedures (saved or not) and the window's unsaved estimate rows, writes nothing and returns the claimproc values `ComputeEstimates` (`saveToDb` false) returns, so there is one estimate rule. Built (CLAIMS-MOVE-8) inside `Procedures.ComputeEstimates` for `saveToDb` false, one call per procedure (a Treatment Plan list in one call is not built yet); Edit All Procedures' save through **saveClaimProc** and **recomputeClaimEstimates** (CLAIMS-MOVE-9); Add Estimate (`CreateEst`) refused with the switch true (G27). The Treatment Plan lists' `Synch` is a save, not a cache (the Account, the Chart, Edit Procedure and the claims read the rows): **recomputeClaimEstimates** for the active plan's procedures in its order (`Cumulative`, `History`), the module's list left as `Synch` leaves it (CLAIMS-MOVE-10, E4; a scheduled procedure's appointment date not sent, G30) |
| `ComputeBaseEst`'s Canadian lab rows, `ClaimFeeForSecondary.UpdateForProcFeeChange` | **recomputeClaimEstimates** for the procedure (the API makes the rows the program would) |
| Edit Procedure's estimate edits (`butAddEstimate_Click`, `checkNoBillIns_Click`, `ClearClaimProcs`, `SaveAndClose`, `FormClosing`), Edit All Procedures (`InsertMany`, `UpdateMany`) | the estimate row's own edits: **saveClaimProc** for a claim row; an estimate row's override fields: **updateClaimProc**; then **recomputeClaimEstimates** after the procedure is saved. Built (CLAIMS-MOVE-8): No Bill Ins and the save's date change through **saveClaimProc**, a cancelled new procedure's rows through **deleteClaimProc**, `ClearClaimProcs` deletes nothing (the close's recompute updates the rows); Edit All Procedures' save: the rows it changes through **saveClaimProc**, a date change's estimates through **recomputeClaimEstimates** (CLAIMS-MOVE-9); Add Estimate refused with the switch true (G27, section 8) |
| `Procedures.Delete`'s `DELETE FROM claimproc WHERE ProcNum` (and its 20 callers) | **deleteProcedureClaimProcs** with `Force` (G6); built (CLAIMS-MOVE-9), before the adjustments' delete |
| `InsHistCategories` and `Procedures.InsertOrUpdateInsHistProcedure` (insurance history rows), `InsVerifies.CreateInsuranceAdjustmentIfNeeded`, Edit Insurance Adjustment (`FormInsAdj`) | `adjustInsuranceBenefits` *(spec)* for adjustments (it sets a benefit year's totals, so Edit Insurance Adjustment's add and edit are refused with the switch true, G28; its Delete through **deleteClaimProc**, CLAIMS-MOVE-10); **saveInsuranceHistoryClaimProcs** for insurance history rows (G7; built, CLAIMS-MOVE-9, inside `ClaimProcs.InsertClaimProcForInsHist` and `UpdateClaimProcForInsHist`) |
| `FormInsPlan`'s `UpdatePlanNumForInsHist`, its close's `DeleteMany`; `InsSubs.Delete`, `InsSubs.SynchPlanNumsForNewPlan`, `InsPlans.ChangeReferences` | **reassignClaimReferences** (G8: `InsHistPlan`, `SubscriberDeleted`, `SubscriberPlan`, `Plan`); built (CLAIMS-MOVE-9), the close's `DeleteMany` not called (the subscriber's delete did it) |

### 4.2 Making claims

| Writer | Operation |
|---|---|
| `ClaimL.CreateClaimFromWrapper` / `CreateClaim` / `AccountModules.CreateClaim` (Account: New Claim, Primary, Secondary, Medical, Other; Procedures Not Billed's New Claims) | **createClaimsFromProcedures** (`Source` `ProcNotBilled` for the report), with the question loop (section 3); built (CLAIMS-MOVE-4); New Claim's lead claim alone (`Step` `Lead`), the later ones after Edit Claim's OK (`Others`), the Primary menu item's dental primary (`PickMedicalClaim` false): built (G14) |
| Treatment Plan's Pre Auth (`ControlTreat.ToolBarMainPreAuth_Click`), `PreAuthClaims.Create` (`PreAuthL`; `PredetPreAuths`, PREDET-2's automatic ones) | **createClaimsFromProcedures** (`ClaimType` `PreAuth`); built (CLAIMS-MOVE-4) |
| Ortho Auto Claims (`Claims.CreateClaimForOrthoProc`), repeat charges' claims (`RepeatCharges.AddClaimsHelper`, `Claims.CreateClaimForRepeatCharge`) | **createClaimsFromProcedures** with `Source` `OrthoAuto` (the patient plan, plan, subscriber, relationship, banding date, months) or `RepeatCharge` (G5); built (CLAIMS-MOVE-9) |
| Edit Claim's Cancel of a new claim (`ClaimL.DeleteClaimHelper`) | **cancelNewClaim** (G9; If-Match: **getClaim**); built (CLAIMS-MOVE-4) |

### 4.3 Edit Claim and the Claim Procedure window

| Writer | Operation |
|---|---|
| `ClaimEdit.UpdateClaim` (the claim, `claimattach` rewritten, value and condition codes), Edit Claim's Save (`butSave_Click`, `UpdateClaim`'s `UpdateClinicNumForClaim`), Reverse, Mark All Received, `ClaimAttachKinds.Upsert`, `FormClaimEdit_Shown`'s `DeleteMany` | **saveClaimEdit** (If-Match: `getClaim`); built (CLAIMS-MOVE-7): Save, OK, Mark All Received and the attachments' kinds go in one call at the window's save (a kind is recorded at the save, not at the attach); `IsNew` at OK on a new claim (G14); the five columns `ClaimUpdate` does not carry go beside it (G20, built); Reverse is not reached (it needs a received payment, G23), `DeleteMany` stays the program's |
| Edit Claim's Recalculate and `SaveCleanup` (`Claims.CalculateAndUpdate` of the claim and its secondaries) | **saveClaimEdit** with `Recalculate` true (`Claims.CalculateAndUpdate` after the save; the dropped-plan refusal in the program's words); OK's save and the others send none, as `ClaimEdit.UpdateClaim` runs no recalculation (G20); built (CLAIMS-MOVE-7 and its follow-up), the next insurance's claims too |
| Edit Claim's By Total, By Procedure, Supplemental, Pay in Place (`PayAsTotal`, `butPayProc_Click`, `MakeSuppPayment`, `PayInPlace_Save`, `ClaimPayEntry.SaveSideEffects`: snapshot, tracking, audit), `ReceiveAsNoPaymentIfNeeded`, the secondary prompt (`ClaimL.PromptForPrimaryOrSecondaryClaim`: `SetClaimsWaitingToSend`, `CalculateAndUpdateSecondaries`, the printed secondary), Medical EOB (`MedicalEobL`: the file stays the program's; the row through the API) | **receiveClaimPayment** (If-Match: `getClaim`), the question loop; built (CLAIMS-MOVE-7 follow-up, G23): the windows' rows, new ones by key |
| Edit Claim's Split (`InsertSplitClaim`, `ProcMultiVisits.UpdateGroupForProc`) | **splitClaim**; built (CLAIMS-MOVE-7) |
| Edit Claim's Delete, Send Claims' Delete (`ClaimL.DeleteClaimHelper`: claimprocs, `DeleteEstimatesForDroppedPatPlan`, `Claims.Delete` with its 835 attaches) | **deleteClaimWithProcedures** (If-Match); built (Send Claims': CLAIMS-MOVE-5; Edit Claim's: CLAIMS-MOVE-10) |
| Edit Claim's check (`ClaimL.ClaimIsValid`): a preauthorization's rows set back to Preauth | **updateClaimProc** (`Status`; If-Match: **getClaimProc**); built (CLAIMS-MOVE-10) |
| `FormClaimEdit_Shown`'s `DeleteMany` (a new claim's procedures that are not complete) | **deleteClaimProc** for each; **cancelNewClaim** when they are every procedure of the claim; built (CLAIMS-MOVE-10) |
| Edit Claim's insurance check (`butCheckAdd_Click`, `FinalizePayment`, `FormFinalizePaymentHelper`: `ClaimPayments` insert, update, delete, `AttachAllOutstandingToPayment`, `DateInsFinalizedHelper`) | **createClaimPaymentBatch** with `FinalizeClaimNum` and `ThisClaimOnly`, then the payment windows' operations, **finalizeClaimPaymentDates** (G17); built (CLAIMS-MOVE-7 follow-up, G22) |
| Edit Claim's `FormClaimEdit_FormClosing` (`ClaimSnapshots.DeleteForClaimProcs`) | *(G9, section 8)* |
| Claim Procedure (`FormClaimProc`: Save, `UpdatePertinentLabStatuses`, `RemoveSupplementalTransfersForClaims`; Delete, `DeleteAfterValidating`) | **saveClaimProc** (If-Match: **getClaimProc**); Delete: **deleteClaimProc**; built (CLAIMS-MOVE-7); the blue book log and the procedure's no-bill flag stay the program's |
| Overpayment (`FormClaimOverpay`: `DeleteMany`, `UpdateMany`, `InsertMany`; To Supplemental) | the cleared pending rows through **deleteClaimProc**, the changed and new ones through **setPendingSupplementalClaimProc** (`InsOverpay` or `InsUnderpay`), To Supplemental through it with `ToSupplemental`; built (CLAIMS-MOVE-10) |
| Custom tracking (`FormClaimCustomTrackingUpdate`: `Claims.Update`, `ClaimTrackings.Insert`, `Update`) | new entries: **updateClaimsCustomTracking** (built, CLAIMS-MOVE-3); an entry's edit: **updateClaimTracking** (If-Match: **getClaimTracking**), built (CLAIMS-MOVE-7), the claim's custom tracking set with it by the API (G24, built in the follow-up) |
| Multi-visit groups (`FormMultiVisitGroup.butUngroup`, `ProcMultiVisits.CreateGroup`, `UpdateGroupForProc`: a claim between `I` and `W`) | **updateMultiVisitClaims** after the program writes `procmultivisit` (G4); built (CLAIMS-MOVE-9) |
| Edit Claim's Print (`SetClaimSentOrPrinted`), Claim Print's two prints | **markClaimsPrinted** |
| ClaimConnect (DentalXChange) attachment windows (`FormClaimAttachment`, `FormClaimAttachPasteDXC`, `FormClaimAttachSnipDXC`, `FormImagePickerDXC`, `FormClaimAttachHistory`), `ClaimConnect.ValidateClaim` | not reached: ClaimConnect is not offered with the switch true (section 5) |

### 4.4 Sending

| Writer | Operation |
|---|---|
| Send Claims' Send (`ClaimL.SendClaimSendQueueItems`, `Eclaims.SendBatch`: batch number, `etrans`, message text, `SetClaimSentOrPrinted`; the 837's claim fee correction) | **validateClaims**, then **sendClaims**; built (CLAIMS-MOVE-5) inside `Eclaims.SendBatch`, so Edit Claim's Send and the program's predeterminations too |
| Send Claims' Print and Preview (`SetClaimSentOrPrinted`, `ReceiveAsNoPaymentIfNeeded`), the mail path (`OpenPmsApiClaimsToSend.Mail`) | **markClaimsPrinted**; built (CLAIMS-MOVE-5) inside `SetClaimSentOrPrinted` for a printed transaction; the receive as no payment and the next insurance question are the API's send and print (G15, built): `ReceiveAsNoPaymentIfNeeded` writes nothing and reads back whether the API received the claim |
| Send Claims' Undo (`Etranss.Undo`) | **undoClaimSends** (G3); built (CLAIMS-MOVE-5) |
| Resend (Edit Claim's, Claims to Send's), Retry and Retry by Fax (`OpenPmsApiClaimsToSend.Retry`: `SetClaimSent`) | **resendClaim** (If-Match: **getClaim**), **retryClaim**; built (CLAIMS-MOVE-5) |
| Canadian (CDAnet: `Canadian`, `CanadianOutput`, `ItransNCpl`), RAMQ, the X12 writers' fee correction for other clearinghouses | not reached: those connections are not offered with the switch true; a practice that needs them keeps Legacy Open Dental claims on |

### 4.5 Insurance payments

| Writer | Operation |
|---|---|
| Batch Insurance Payment (`FormClaimPayBatch`: attach, detach, row order `SetPaymentRow`, delete, close's update) | **attachClaimsToClaimPayment**, **detachClaimsFromClaimPayment** (If-Match: **getClaimPayment**), **updateClaimPayment**, **deleteClaimPayment**, **setClaimPaymentRowOrder** (G10); built (CLAIMS-MOVE-7) inside `ClaimProcs.AttachToPayment`, `DetachFromPayment`, `SetPaymentRow` and `ClaimPaymentsRouted`; the close's `IsPartial` false is sent (G21, built) |
| Insurance Payment (`FormClaimPayEdit`: insert, update, `SynchDateCP`; `FormClaimPayEditOld`: `SetForClaimOld`, delete) | **createClaimPayment**, **updateClaimPayment** (If-Match: **getClaimPayment**); built (CLAIMS-MOVE-7) through `ClaimPaymentsRouted`; the claim procedures' dates (`SynchDateCP` for a changed `CheckDate`) and the security log are the API's (G21, built); `FormClaimPayEditOld` is not used |
| Edit Deposit (`FormDepositEdit.SaveToDB`: `ClaimPayments.Update`; `Deposits.Delete`, `DetachFromDeposit`: `claimpayment.DepositNum`) | **updateClaimPayment** with `DepositNum` (G21); built (CLAIMS-MOVE-7 follow-up): the save through `ClaimPaymentsRouted.Update`, the delete's and the detach's `DepositNum` 0 through `ClaimPaymentsRouted.DetachFromDeposit` (each payment read, one no longer on the deposit skipped); the customers' payments (`payment.DepositNum`) stay the program's. *Deviation:* the API writes `InsPayEdit` for each payment the deposit saves or detaches, which the program's deposit window does not |
| Ins Pay Fix (`FormInsPayFix`) | **fixInsurancePayments** (built, CLAIMS-MOVE-3; the window still names the future-dated claims it leaves, read as before) |
| Unfinalized Insurance Payments (`FormRpUnfinalizedInsPay`: Create Check, Delete EOB) | Create Check: **createClaimPaymentBatch** with `FinalizeClaimNum` and the row's `ClinicNum`, built (CLAIMS-MOVE-7 follow-up, G22); Delete EOB: **deleteClaimPayment**, built (CLAIMS-MOVE-7) |
| Income transfers and the family balancer (`PaymentEdit.TransferClaimsPayAsTotal`, `InsertInsOverpayResult`: claimprocs, a claim payment) | **transferClaimsPayAsTotal**, **transferInsuranceOverpayments** (G11); built (CLAIMS-MOVE-9) |
| Payment plan delete (`PayPlans.Delete`: claimprocs' `PayPlanNum`) | **detachClaimProcsFromPayPlan** (G11); built (CLAIMS-MOVE-9) |

### 4.6 ERAs and reports

| Writer | Operation |
|---|---|
| ERA window (`FormEtrans835Edit`): match a claim (`CreateForClaim`, `UpdateClaimIdentifier`), Detach, Find Claim Match | **attachEraClaim**, **detachEraClaim**; built (CLAIMS-MOVE-6) inside `Etrans835Attaches.CreateForClaim` and `DetachEraClaim`; the claim identifier picked by hand, the claimprocs' ERA link and the payer claim number with the match (G16, built) |
| ERA window's Auto Process (`TryAutoProcessEraEob`, `Etrans835s.Upsert`, `EraAutoSplit`) | **autoProcessEra**, an edited note first through **updateEtransNote** (G19); built (CLAIMS-MOVE-6 follow-up) |
| ERA window's Batch (`EtransL.FinalizeBatchPayment`, `TryFinalizeBatchPayment`) | **finalizeEraPayment** with `Partial`, the payment windows, **finalizeClaimPaymentDates** (G17); built (CLAIMS-MOVE-6 follow-up) |
| ERA window's note and status on close (`Etranss.Update`: `Note`, `AckCode`; `Etrans835s.Upsert`) | **updateEtransNote** with `EraWindowClosed` (G1); built (CLAIMS-MOVE-6) |
| ERA claim payment (`FormEtrans835ClaimPay`: `ImportEraClaimData`, `ReceiveEraPayment`, split, snapshot, the medical EOB) | **previewEraClaim**, **receiveEraClaim**, **splitEraClaim**, the question loop (G18); built (CLAIMS-MOVE-6 follow-up): nothing inserted before the window, its rows from the preview; the medical EOB's questions in the loop, a picked file through **createClaimAttach** (G26) |
| Automatically processed ERAs' Acknowledge (`FormRpEraAutoProcessed`) | **acknowledgeEras** (built, CLAIMS-MOVE-3: the summaries not yet approved, in one call) |
| Delete an ERA (`EtransL.TryDeleteEra`: `Delete835`), `AddMissingEtrans835s` | **deleteEra** (If-Match: **getEtrans**), **addMissingEraSummaries** (G2); built (CLAIMS-MOVE-6) |
| Report import (`Clearinghouses.ImportReportFiles`, `RetrieveReportsAutomatic`, `ProcessIncomingReport`: acks, 277, `PayerClaimNumbers`, 835 with `TryAutoProcessEras`) | the API's report import and ERA posting (features `ReportImport`, `EraPosting`; CH-AUTO): the program imports none with the switch true. Built (CLAIMS-MOVE-10): `RetrieveAndImport`, the report timer and the OpenPMS API connection's retrieval stop on the switch itself (not only the features), on every clearinghouse row; Get Reports says "The OpenPMS API imports this clearinghouse's reports itself." |
| Claim etrans's note (`FormEtransEdit`) | **updateEtransNote** (G1); built (CLAIMS-MOVE-6), the acknowledgement's note by its own call |

### 4.7 Outstanding Insurance

| Writer | Operation |
|---|---|
| Zero out (`RpOutstandingIns.ZeroClaims`) | **zeroOutClaims** (built, CLAIMS-MOVE-3) |
| Assign user (`ClaimTrackings.Assign`) | **assignClaimTrackings**, then the claims' `ClaimUser` entries read back as `Assign` returns them (built, CLAIMS-MOVE-3) |
| Custom tracking from the report | **updateClaimsCustomTracking**, then each claim's newest status entry read back (built, CLAIMS-MOVE-3) |

### 4.8 Merges and database maintenance

| Writer | Operation |
|---|---|
| Combine carriers (`Carriers.Combine`: `etrans.CarrierNum`), merge plans (`InsPlans.ChangeReferences`), merge providers (`Providers.Merge`: the claim's and claimproc's provider columns), merge referrals (`Referrals.MergeReferrals`: `claim.ReferringProv`) | **reassignClaimReferences** (G8: `Carrier`, one call per carrier combined; `Plan`; `Provider`; `Referral`) after the program's own tables; built (CLAIMS-MOVE-9) |
| Patient merge | already the API's (`mergePatients`, SP-STMT) |
| Database maintenance's claim checks (`DatabaseMaintenances`: about 40 checks that update or delete `claim`, `claimproc`, `claimpayment`, `etrans`, `etransmessagetext`, `etrans835`, `etrans835attach`; `TablesWithClinicNumNegative`, `DatesNoZeros` over every table) | **runClaimsMaintenanceCheck** with `Mode` `Fix` for each of the 34 claim checks' Fix (G12), the Check runs the program's; `DatesNoZeros` and `TablesWithClinicNumNegative` fix the area's tables through it and the rest themselves; built (CLAIMS-MOVE-9) |

## 5. Clearinghouses with the switch true

With the switch true at sign-in (`IsClaimsAreaServedKept`), Setup's Clearinghouses lists only the OpenPMS API connection, hides **Add**
and the report computer's **Automatic Report Settings** (the API imports every report), and keeps the default buttons for that row; the
Claims group stays. With it false the window is as before, every connection listed. Claims to Send's other connections are not offered
then, since the API sends every claim (section 4.4).

## 6. The windows, in the order they are routed

1. **Account: New Claim** (Primary, Secondary, Medical, Other, the toolbar's New Claim; Procedures Not Billed's New Claims; Treatment
   Plan's Pre Auth): `createClaimsFromProcedures`, the question loop; Edit Claim opens on the claim the API made.
2. **Edit Claim's Save** (and Recalculate, Reverse, Mark All Received, Split, Delete, Print): `saveClaimEdit`, `splitClaim`,
   `deleteClaimWithProcedures`, `markClaimsPrinted`; needs `getClaim` for the ETag.
3. **Send Claims** (Send, Print, Preview, Delete, Resend, Retry): `validateClaims`, `sendClaims`, `markClaimsPrinted`, `resendClaim`,
   `retryClaim`, `deleteClaimWithProcedures`.
4. **Payments** (Edit Claim's By Total, By Procedure, Supplemental, Pay in Place, the check; Claim Procedure; Batch Insurance Payment;
   Insurance Payment; Ins Pay Fix; Unfinalized Insurance Payments; Edit Deposit's claim payments): `receiveClaimPayment`,
   `saveClaimProc`, `attachClaimsToClaimPayment`, `detachClaimsFromClaimPayment`, `fixInsurancePayments`, and the claim payment
   operations the client does not generate yet.
5. **ERA windows** (ERA, ERA claim payment, automatically processed ERAs): `attachEraClaim`, `detachEraClaim`, `receiveEraClaim`,
   `autoProcessEra`, `finalizeEraPayment`, `acknowledgeEras`.
6. **Outstanding Insurance** (zero out, assign, custom tracking): `zeroOutClaims`, `assignClaimTrackings`, `updateClaimsCustomTracking`.
7. **Estimates** (section 7): `recomputeClaimEstimates` inside `Procedures.ComputeEstimates` and `ComputeEstimatesForAll`, so every
   caller is routed at once. Built early (CLAIMS-MOVE-2) because Account's New Claim relies on the estimates the API writes.

## 7. The estimate call sites

`Procedures.ComputeEstimates` is called from 36 places (37 calls, one the short overload forwarding to the full one); `ComputeEstimatesForAll`
from 7 more. The routing is inside the two methods, so these keep their code; each is checked in the review for an unsaved in-memory list
(a call that computes for a procedure or plan not yet saved, which the API cannot read).

**The routed path (CLAIMS-MOVE-2).** With the switch true, the full overload with `saveToDb` true and `ComputeEstimatesForAll` call
`recomputeClaimEstimates` instead of the program's estimate code (`ClaimEstimatesRouted`), then mirror what the program leaves in the
caller's list: rows updated in place (the same objects, by `ClaimProcNum`); when a row was added, the patient's rows read again (the
program's `ClaimProcs.Refresh`); deleted rows taken out only with `isClaimProcRemoveNeeded`; a treatment-planned procedure's `TaxAmt` set
from the API's answer (`TaxAmts`; the deviation below), or from the rows as the program sets it when the answer has none (not for the
hygiene copy). The short overload always saves. `saveToDb` false is left unchanged
(section 4.1: **previewClaimEstimates**, built in CLAIMS-MOVE-8: [port note](../port-notes/CLAIMS-MOVE-8.md)).

**The audit of the saving calls (2026-12-16).** The API reads the database, so a saving call must come after the procedure (and its plan
rows) are saved:

- Saved before the call (the routed path gives the program's result): `CreateProcForPat`, `SetCompleteInApptInList` (but a Canadian lab
  procedure's own `Update` is skipped, so its in-memory provider, clinic, place and date are not in the database), `ComputeBaseEstAsOf`
  (also reached from computation-only paths for a Canadian lab's parent: it always saved), `AutoCodes.ApplyAutoCodeToProcedure` (from
  Edit Procedure only `CodeNum` and `ProcFee` are saved before it), `BreakApptHelper`, `FillAppointmentForRecall`,
  `TryAddPerVisitProcCodesToAppt`, `ApptTypeMissingProcHelper`, `QuickAddProcs`, `AddProcHelper`, `GlobalUpdateWriteoffs`, `ProcessPR1`,
  `CanadianLabFeeHelper`, `MenuItemSetSelectedProcsStatus`, Edit Procedure's `FormClosing` (both), Ortho Auto Claims,
  `RepeatCharges.AddClaimsHelper` (an ortho-linked procedure's fee and base units are set in memory only), and every
  `ComputeEstimatesForAll` caller.
- **Not saved before the call** (open, to be fixed in their windows' pieces, CLAIMS-MOVE-8; with the switch true the API computes from the
  saved procedure): Edit Procedure's `textProcFee_Validating` (the typed fee), `butChange_Click` (the new code, fee and surfaces; the rows
  deleted from the database first), its revert, `checkNoBillIns_Click` (other unsaved edits), `SaveAndClose`'s treatment-planned fee block
  (other unsaved edits); Treatment Plan's `ToolBarMainUpdate_Click` (the fee is saved after the call); Edit Appointment's and Appointment
  Procedures' `butAdd_Click` (the procedure is in the database as deleted, treatment-planned only in memory). Edit Procedure's calls become
  previews (the estimate preview) with the save's recompute at close; the others save first. Built (CLAIMS-MOVE-8): Edit Procedure's four
  calls preview (`IsEstimateSavedWhileOpen`), the three others save first (`ClaimEstimatesRouted.SaveBeforeEstimates`).
- **Arguments the operation does not take:** the routed path sends the procedure, the patient and the three flags. Callers that pass more
  would get the API's own reading of the database: Ortho Auto Claims (one plan and `isForOrtho`), HL7's `ProcessPR1` (empty plan lists),
  and the callers that pass `histList` and `loopList` (Edit Appointment's Add, `AddProcHelper`, `MenuItemSetSelectedProcsStatus`,
  `SetCompleteInApptInList`, Edit Procedure's close, which also takes the procedure's own rows out of the history). The specification must
  say the API's history and loop match these (gap G13), or take them. Answered (bffdbba, 7897e7e): `PlanNums`, `IsForOrtho`, `History`,
  `Cumulative`, `ExcludeOwnHistory`, `HistoryDate` and `IgnoreExistingClaimProcs` (section 8, G13); CLAIMS-MOVE-8 sends them from these callers,
worked out from what each passes (`ClaimEstimatesRouted.MakeRecomputeRequestFor`; `HistoryDate` from `SetCompleteInApptInList`).

**Deviation: the sales tax estimate (7897e7e).** The program computes a treatment-planned procedure's `TaxAmt` after the estimates and
leaves it to the caller, which saves it with the procedure (or not). With the switch true the API saves it itself and answers it
(`TaxAmts`); the routed path sets it on the caller's procedure in memory from the answer (`ClaimEstimatesRouted.SetTaxAmtsFromResponse`;
an answer without `TaxAmts` keeps the program's computation in memory). A routed caller must not write `TaxAmt` again: one that saves the
procedure afterwards writes the same value, and one that saved nothing now has the tax saved. The API's design records the same deviation.

| File | Methods (calls) |
|---|---|
| Edit Appointment, Appointment Procedures (`FormApptEdit`, `FormApptProcs`) | `butAdd_Click` (1 each) |
| Ortho Auto Claims (`FormOrthoAutoClaims`) | `butGenerateClaims_Click` (1) |
| Edit Procedure (`FormProcEdit`) | `textProcFee_Validating`, `butChange_Click` (2), `checkNoBillIns_Click`, `SaveAndClose`, `FormProcEdit_FormClosing` (2): 7 |
| Edit All Procedures (`FormProcEditAll`) | `RecomputeEstimates` (1) |
| `AppointmentL` | `BreakApptHelper` (1) |
| Chart (`ControlChart`) | `CanadianLabFeeHelper`, `MenuItemSetSelectedProcsStatus` (2): 3 |
| Treatment Plan (`ControlTreat`) | `ToolBarMainUpdate_Click` (1) |
| `Appointments` | `FillAppointmentForRecall`, `TryAddPerVisitProcCodesToAppt` (2), `ApptTypeMissingProcHelper`: 4 |
| `AutoCodes`, `ClaimProcs`, `Claims`, `FeeScheds`, `RepeatCharges` | `ApplyAutoCodeToProcedure`, `ComputeBaseEstAsOf`, `CalculateAndUpdate`, `GlobalUpdateWriteoffs`, `AddClaimsHelper` (1 each) |
| `ApptEdit`, `ChartModules`, `TreatmentPlanModules` | `QuickAddProcs`, `AddProcHelper`, `GetActiveTpPlanTpRows` (2): 4 |
| HL7 (`MessageParser`) | `ProcessPR1` (1) |
| `Procedures` itself | `CreateProcForPat`, `ShouldFeesChange`, `CheckFrequency`, `ComputeEstimatesForAll`, `SetCompleteInApptInList` (2): 6 |
| `ComputeEstimatesForAll`'s callers | `FormSheetImport.ValidateAndImportInsurance`, `ControlFamily.AddSuperGuarPriInsToFam`, `DatabaseMaintenances.RecalcEstimates`, `InsPendings.RecomputeForPatient`, `InsPlans.ComputeEstimatesForPatNums`, `InsSubs.MoveSubscribers`, `Patients.SynchClonePatPlans` |

## 8. The operations for the writers the survey found

The writers section 4 found with no operation were sent to the specification's session through the lead (G1 to G12); the
specification answers them in OpenPMS-Dental-API 45e710c, generated in the client on `main` (bc5e25155). Each writer stays on the
program's code until its piece is built, and with the switch true it is never written directly (no table of the area is ever written by
two). C1 to C3 were the client's (6e04c4d5f); C4 is answered by the row operations (`getClaimTracking`, e1f815827), G13 by OpenPMS-Dental-API
bffdbba (pinned in 2b4007899) and 7897e7e (pinned in b70f4dd2d; the specification's commit calls it G14, not this table's G14). G14 to G19
are answered by OpenPMS-Dental-API 158811d (pinned in 79ed33912), G20 to G24 by 2bbb8e5 (pinned in 2e231329e), G25 by 66adf61 (pinned in
ba666a1da); G26 to G30 are open (sent to the specification's session through the lead), and so are E5, E6 and E8 of the close audit (the
rows after G30). A writer whose gap is answered but not built yet is refused with the switch true, with the gap's number in the message.

| # | Writer | Operation |
|---|---|---|
| C1 | Every If-Match operation (saveClaimEdit, deleteClaimWithProcedures, resendClaim, receiveClaimPayment, saveClaimProc, attach and detach on a claim payment) | **getClaim**, **getClaimProc**, **getClaimPayment** for the ETag |
| C2 | Claim payments, supplementals, tracking entries, plain claim procedure edits | **createClaimPayment**, **createClaimPaymentBatch**, **updateClaimPayment**, **deleteClaimPayment**, **createSupplementalClaimProc**, **setPendingSupplementalClaimProc**, **updateClaimProc**, **deleteClaimProc**, **createClaimTracking**, **updateClaimTracking**, **adjustInsuranceBenefits** |
| C3 | The question loop | `Answers`, a dictionary of strings by the question's code (the transport reads the problem's `question`, `ApiException.Question`) |
| C4 | An existing claim tracking entry's edit (`FormClaimCustomTrackingUpdate` from Edit Claim) | **getClaimTracking** (the ETag for **updateClaimTracking**); built (CLAIMS-MOVE-7) |
| G1 | The ERA window's note and its close (`FormEtrans835Edit`: `etrans.Note`, `AckCode`, `Etrans835s.Upsert`, the `InsPayCreate` log), Edit Transaction's note (`FormEtransEdit`) | **updateEtransNote** (If-Match; with `EraWindowClosed` it also does the window's close writes) |
| G2 | Delete an ERA (`EtransL.TryDeleteEra`: `Delete835`, which leaves the `etrans835` row); the ERA's missing summaries (`AddMissingEtrans835s`) | **deleteEra** (If-Match, the program's refusals); **addMissingEraSummaries** (`DateFrom`, `DateTo`) |
| G3 | Send Claims' Undo (`Etranss.Undo`) | **undoClaimSends** (sets `W` whatever the status was, keeps the etrans; 422 for the group rule) |
| G4 | Multi-visit groups (a claim between `I` and `W`) | **updateMultiVisitClaims** (`Kind` `Grouped`, `Changed` or `Ungrouped`); `procmultivisit` stays the program's: it writes it, then calls the operation. Built (CLAIMS-MOVE-9): `Grouped`, `Changed` (it returns the claims the API changed) and `Ungrouped` |
| G5 | Ortho Auto Claims (`CreateClaimForOrthoProc`), repeat charges' claims (`CreateClaimForRepeatCharge`) | **createClaimsFromProcedures** with `Source` `OrthoAuto` or `RepeatCharge`, and `PatPlanNum`, `OrthoDateBanding`, `OrthoMonthsTreat`. Built (CLAIMS-MOVE-9), with the patient plan, plan, subscriber and `PatRelat` too; a refused ortho row counted as failed |
| G6 | `Procedures.Delete`'s estimate rows | **deleteProcedureClaimProcs** (`ValidateDelete`'s claim checks, `Force`); the procedure itself stays the program's. Built (CLAIMS-MOVE-9), called before the adjustments' delete |
| G7 | Insurance history rows (`InsHistCategories`, `InsertOrUpdateInsHistProcedure`, `InsertInsHistProcedureForApi`) | **saveInsuranceHistoryClaimProcs** (`Action` `Inserted` or `DateChanged`). Built (CLAIMS-MOVE-9): `DateChanged` once per procedure after the rows are set in memory |
| G8 | Plan, subscriber, carrier, provider and referral merges and moves (`InsPlans.ChangeReferences`, `InsSubs.SynchPlanNumsForNewPlan`, `InsSubs.Delete`, `UpdatePlanNumForInsHist`, `Carriers.Combine`, `Providers.Merge`, `Referrals.MergeReferrals`) | **reassignClaimReferences** (`Kind` `Plan`, `SubscriberPlan`, `InsHistPlan`, `SubscriberDeleted`, `Carrier`, `Provider` or `Referral`; `FromNum`, `IntoNum`, `PatNum`), after the program's own merge; a provider merge also rewrites `claim.ReferringProv`, as the program does. Built (CLAIMS-MOVE-9): `SubscriberDeleted` refused in the program's words; *deviations:* one call per carrier combined; the provider merge's count leaves out `etrans` |
| G9 | Edit Claim's Cancel of a new claim (`DeleteClaimHelper`, `InsBlueBooks.DeleteByClaimNums`, `ClaimSnapshots.DeleteForClaimProcs`) | **cancelNewClaim** (If-Match: the claim, its blue book rows, its snapshots unless their trigger is `Service`) |
| G10 | Batch Insurance Payment's row order (`SetPaymentRow`) | **setClaimPaymentRowOrder** |
| G11 | Income transfers and the family balancer (`TransferClaimsPayAsTotal` with its `ZZZFIX` step, `InsertInsOverpayResult`), payment plan delete (`PayPlans.Delete`'s claimproc step) | **transferClaimsPayAsTotal**, **transferInsuranceOverpayments**, **detachClaimProcsFromPayPlan**. Built (CLAIMS-MOVE-9); *deviation:* the family balancer's overpayments are worked out again by the API, its numbers taken by position |
| G12 | Database maintenance's claim checks | **runClaimsMaintenanceCheck** (`Mode` `Check` or `Fix`, one of 36 `ClaimsMaintenanceCheckName`s; Fix writes `dbmlog` as the program does); the report-only checks stay the program's. Built (CLAIMS-MOVE-9) for the Fix of the 34 claim checks; `DatesNoZeros` and `TablesWithClinicNumNegative` send theirs for the area's tables; *deviation:* the log is the API's text |
| G13 | The estimate callers' extra arguments (section 7: one plan and `isForOrtho`, empty plan lists, `histList` and `loopList`) | **recomputeClaimEstimates**' optional `PlanNums` (null: the current plans; an empty list: none), `IsForOrtho`, `History`, `Cumulative` (the loop list, in `ProcNums` order) and `ExcludeOwnHistory` (Edit Procedure's close), each defaulting to the program's call without it (bffdbba); then `HistoryDate` (default today; `SetCompleteInApptInList` passes the appointment's date, as `Procedures.cs` does) and `IgnoreExistingClaimProcs` (the program's empty claim procedure list: Edit Procedure's `FormProcEdit.cs` 1564-1570, `Appointments.cs` 3194, 4127 and 4138, Ortho Auto Claims' `FormOrthoAutoClaims.cs` 174), and the answer's `TaxAmts` (7897e7e) |
| G14 | The Account's New Claim (`CreateClaimFromWrapper`, verbose) makes the primary, opens Edit Claim on it, and makes the secondary (`H`) and tertiary (`U`) only after its OK, then asks the medical EOB and secondary questions when the primary was received there; a Cancel makes none of them. The Primary menu item makes the primary alone. **createClaimsFromProcedures** with `P` makes them all at once | a way to make the lead claim alone and the later ones after it, for example `Step`: `Lead` (the primary, or medical as the program picks it) or `Others` (the secondary and tertiary after the lead claim, with its questions), absent for all at once as now; refused with the switch true, for a patient with a later dental plan, until then. **Answered (158811d):** `Step` (`Lead` or `Others`) and `LeadClaimNum`; `PickMedicalClaim` true (the default) for the verbose New Claim and Procedures Not Billed, false for the Primary menu item (the dental primary, or `422` `claim_not_made` in the program's words); **saveClaimEdit**'s `IsNew` logs "New claim created" at Edit Claim's OK (sent since CLAIMS-MOVE-7). Built (CLAIMS-MOVE-4 follow-up) |
| G15 | Receiving a sent or printed claim as no payment when the practice auto-receives claims without assignment (`InsAutoReceiveNoAssign`, `Claims.ReceiveAsNoPaymentIfNeeded`, after Send Claims' Send, Print and Preview, Edit Claim's Send and Print, the secondary prompt's send), and the secondary prompt after it (`ClaimL.PromptForPrimaryOrSecondaryClaim`) | **sendClaims** and **markClaimsPrinted** doing the receive as the program does, then asking the secondary prompt as a `409` `question` (with `Answers` on their requests); until then the program writes nothing and the claim stays sent. **Answered (158811d):** both do the receive, then ask `next_insurance_claims` (`primary_claims` after a medical claim) before anything is written: `WaitingToSend`, `Send`, `Print` or `DoNothing` (applied unless the force-status preference is on); the problem's `question.claimNums` are the claims to print; **markClaimsPrinted** takes `AskNextInsurance` (default true). Built (CLAIMS-MOVE-5 follow-up): the question asked as the program's prompt, Print's claims printed by the program and marked with `AskNextInsurance` false. *Deviations:* with the force-status preference on, Cancel answers `WaitingToSend` (the program's Cancel leaves the claims as they are); Send Claims' Print of several claims asks with each claim's mark, not once after the last |
| G16 | What the ERA window's match writes besides the match (`Etrans835Attaches.CreateForClaim`): the claimprocs already entered from that ERA claim keep their ERA link (`ClaimProcs.UpdateEtrans835AttachNum`), the claim's empty `OrigRefNum` takes the ERA claim's payer claim number (`PayerClaimNumbers.Take`, CLP07); and the claim identifier when the user picked the claim by hand (`FormEtrans835Edit.ClaimSelectionHelper`: `Claims.UpdateClaimIdentifier`; `ClaimUpdate` has no `ClaimIdentifier`) | **attachEraClaim** stating the first two, and an optional `ClaimIdentifier` on its request; until then the program writes no identifier with the switch true. **Answered (158811d):** it keeps the ERA links, fills an empty `OrigRefNum` from CLP07 and takes `ClaimIdentifier`. Built (CLAIMS-MOVE-6 follow-up) |
| G17 | The ERA window's Batch (`EtransL.FinalizeBatchPayment`): the program makes a partial payment (`IsPartial`, the claim rows attached), opens Edit Insurance Payment (`FormClaimPayEdit`, `IsFinalizePayment`) and the batch window (`FormClaimPayBatch`), deletes the payment when either is cancelled, then `ClaimProcs.DateInsFinalizedHelper` and the provider transfer window; **finalizeEraPayment** makes the automatic path's finished payment | `Partial: true` on **finalizeEraPayment** making the program's partial payment, the windows' saves and Cancel then by the claim payment operations (`updateClaimPayment`, `deleteClaimPayment`, CLAIMS-MOVE-7). **Answered (158811d):** `Partial` and `Answers` (it asks `detach_era_preauths` first); **finalizeClaimPaymentDates** (`POST /claimpayments/{ClaimPaymentNum}/FinalizeDates`, optional `OnlyClaimNum`) is `DateInsFinalizedHelper` after both windows' OK, and Edit Claim's insurance check's too. Built (CLAIMS-MOVE-6 follow-up), `finalizeClaimPaymentDates` inside `DateInsFinalizedHelper` |
| G18 | The ERA claim payment window (`EtransL.ImportEraClaimData`, `FormEtrans835ClaimPay`): before the window the program splits the claim and inserts the supplemental and total rows (`TryImportEraClaimData`, deleted again on Cancel); the window edits those rows, then saves allowed fees (`FeeL.SaveAllowedFeesFromClaimPayment`), the override and payment audit entries, the snapshot and the medical EOB prompt. **receiveEraClaim** takes one `ClaimPaymentEntry` whose rows need a `ClaimProcNum` | **previewEraClaim** (or `receiveEraClaim` with `Preview`) answering the rows the window shows, new ones with `ClaimProcNum` 0 and a key, and `ClaimPaymentEntry` rows naming those keys; the fee and audit writes stated. **Answered (158811d):** **previewEraClaim** (`POST /etranss/{EtransNum}/PreviewClaim`) writes nothing, asks the program's questions before the window opens (No: `409` `cancelled`) and answers rows with `RowKey` (`ClaimProcNum` 0 for new ones); `ClaimPaymentEntry` rows take `RowKey`; **receiveEraClaim** states the save in the program's order and takes `InsPayPlanNum` and `IncludeWriteOffPercCoPay`; also **splitEraClaim** (`POST /etranss/{EtransNum}/SplitClaim`) for Split Procs (`InsertSplitClaimForEra` with the etrans835attach row; the overpaid check's Continue is the question `overpaid_procedures`). Built (CLAIMS-MOVE-6 follow-up): the new rows' keys in `ClaimProc.TagOD`, `Supplemental` or `ByProcedure` as the payment's mode. Split Procs: `splitEraClaim` follows `butSplitProcs_Click` (94bbe06): the split claim as `Claims.InsertSplitClaim`, a plain `etrans835attach` row (not moved), and the multi-visit groups of every row that was on the claim updated inside the operation (`UpdateGroupForProc`); the program calls neither `updateMultiVisitClaims` nor its own update after it. *Deviations:* Split Procs checks the grid's values before the overpaid procedures, and the next insurance's question comes before the receive is written; the medical EOB prompt after a served save is offered again (G26) |
| G19 | The ERA window's Auto Process: the program writes the ERA's note from the result (`EraAutomationResult.CreateEtransNote`: its status, the name mismatches, the automatic splits), the summary's `AutoProcessed` (`SemiAutoComplete` or `SemiAutoIncomplete`), the security log, and finalizes the payment when every claim posts; **autoProcessEra** answers `Posted` and `Left` only | **autoProcessEra** stating those writes and answering the ERA's status, the note it wrote and the payment it made. **Answered (158811d):** it answers `Status`, `Note`, `ClaimPaymentNum`, `DepositNum` and `PaymentFinalizationError`, from the stored note (unsaved note edits go through **updateEtransNote** first). Built (CLAIMS-MOVE-6 follow-up). *Deviations:* the result's message lists the claims the API could not match among those it could not post (the program lists their names apart) and leaves out the automatic splits' lines (they are in the ERA's note) |
| G20 | Edit Claim's save (`ClaimEdit.UpdateClaim`, `Claims.Update`) writes `CorrectionType`, `ClaimIdentifier`, `OrigRefNum`, `AttachedImages` and `AttachedModels`; `ClaimUpdate` has none of them. The program's Recalculate and `SaveCleanup` run `Claims.CalculateAndUpdate`, which **saveClaimEdit** is assumed to do (design 4.3) but does not state | those five on `ClaimUpdate`, and **saveClaimEdit** stating that it recomputes the claim procedures' estimates and the claim's totals as `CalculateAndUpdate` does; until then a save that changes one of the five is refused before any call, naming them. **Answered (2bbb8e5):** the five beside `Claim` on `ClaimEditSave`, and `Recalculate` (default false): only Edit Claim's Recalculate and the next insurance's claims run `Claims.CalculateAndUpdate`, as the program's OK save (`ClaimEdit.UpdateClaim`) does not (this corrects the assumption above); the Recalculate save carries the dropped-plan refusal. Built (CLAIMS-MOVE-7 follow-up) |
| G21 | The claim payment's deposit (`FormDepositEdit.SaveToDB`, `Deposits.Delete`, `DetachFromDeposit`: `DepositNum`), the batch window's close (`IsPartial` false when the amounts match); Edit Insurance Payment changing the date of a payment with claims attached (`ClaimProcs.SynchDateCP`), which the specification refuses | `DepositNum` and `IsPartial` on `ClaimPaymentUpdate`; **updateClaimPayment** allowing `CheckDate` with claims attached and moving their `DateCP`, as `SynchDateCP` does; until then Edit Deposit stays the program's, `IsPartial` is taken from the API's answer and a refused date is shown in the API's words. **Answered (2bbb8e5):** both on `ClaimPaymentUpdate`; a `CheckDate` change moves the attached rows' `DateCP`, transfers excepted; the deposit's amount check in the program's words; `IsPartial` false only when the amount equals the attached total; the log `InsPayCreate` on a just-made payment's first save, else `InsPayEdit`; the API works out `isDepNew` itself. Built (CLAIMS-MOVE-7 follow-up): `IsPartial` is sent only by the batch window's close (the window that sets it) |
| G22 | Edit Claim's Batch and This Claim Only (`FinalizePayment`, `FormFinalizePaymentHelper`), Unfinalized Insurance Payments' Create Check: the program inserts the payment, attaches the outstanding rows (`AttachAllOutstandingToPayment`: `InsPayAmt` not zero, or `DateCP` on or after `DateClaimReceivedAfter` for one claim; every outstanding row for none), sets `CheckAmt` to their sum, opens Edit Insurance Payment and the batch window, deletes the payment on Cancel | **createClaimPaymentBatch** taking the program's selection (one claim or none) and answering the amount, the windows' saves then by the claim payment operations and **finalizeClaimPaymentDates**; until then refused with the switch true. **Answered (2bbb8e5):** **createClaimPaymentBatch** takes `FinalizeClaimNum` and `ThisClaimOnly`; `ClaimNums` and `CheckAmt` optional (without `FinalizeClaimNum`, missing ones get `422`); it attaches as `AttachAllOutstandingToPayment` and answers `CheckAmt`. Built (CLAIMS-MOVE-7 follow-up): the payment read back and the program's windows opened on it; their Cancel deletes it through `deleteClaimPayment` (the ERA window's Batch too). *Deviation:* the refusal for nothing to attach names the preference in the API's words |
| G23 | Edit Claim's payment entry: By Total (its total row), By Procedure and the preauthorization's estimates (`FormClaimPayTotal`, `FormClaimPayPreAuth`), Supplemental (`CreateSuppClaimProcs`), Pay in Place; `ClaimPayEntry.SaveSideEffects` (allowed fees, the snapshot, the tracking, the audit) | **receiveClaimPayment**'s `ClaimPaymentEntry` rows taking `PayPlanNum`, `ClaimPaymentTracking`, `Status` (`Preauth`, `CapClaim`), `InsPayEst` (the preauthorization's overrides), the labs' total row and new rows by `RowKey` (total, supplemental), as G18 does for the ERA, with the side effects stated; until then refused with the switch true. **Answered (2bbb8e5):** `Mode` `InPlace`; rows take `PayPlanNum`, `ClaimPaymentTracking`, `Status`, `InsPayEst`, `NewRow` (`Total`, `Supplemental`, `LabsTotal`), `FromClaimProcNum` and `SecDateTEdit`; new rows keyed by a client `RowKey`; `SaveSideEffects` stated; permission by mode (`InsPayCreate`, or for a preauthorization's By Procedure `ClaimView` with `ClaimSentEdit` or `PreAuthSentEdit` at the date sent). Built (CLAIMS-MOVE-7 follow-up): the rows the program inserts before its window (the total row, the supplemental rows, the labs' total row) made in memory with a key and saved with the window's rows; a Cancel deletes nothing. *Deviations:* the next insurance's question and the next insurance's recalculation come with the payment's write, not at Edit Claim's OK (the window's OK still recalculates, as before); a typed payment another user changed since is refused by the API (`row_changed`) in its words, without the reload the program does |
| G24 | A tracking entry's edit that changes its status (`FormClaimCustomTrackingUpdate`: `claim.CustomTracking` set with the entry) | **updateClaimTracking** setting the claim's `CustomTracking` when the entry is its status; until then refused with the switch true, the other edits routed. **Answered (2bbb8e5):** an update carrying `TrackingDefNum` sets the claim's `CustomTracking` on every save. Built (CLAIMS-MOVE-7 follow-up): the refusal is removed; the claim in memory takes the status as the window sets it |
| G25 | The automatically processed ERAs' Process Secondary Claims (`FormRpEraAutoProcessed.MenuItemProcessSecondaryClaims_Click`): the next insurance question for a received claim, asked by itself (`ClaimL.PromptForPrimaryOrSecondaryClaim`) | an operation that asks `next_insurance_claims` (or `primary_claims`) for a received claim and applies the answer as `sendClaims` does, for example **applyNextInsuranceClaims** (`ClaimNum`, `Answers`); until then refused with the switch true. **Answered (66adf61):** **applyNextInsuranceClaims** (`POST /etranss/{EtransNum}/NextInsuranceClaims`, `ClpSegmentIndex` and `ClaimNum`, `Answers`; answers `ClaimNums` and `Sent`): refused with `422` in the program's order and words, then always `409` `next_insurance_claims` with `question.claimNums`, applied as `sendClaims` does (G15); permission `Reports`. Built (CLAIMS-MOVE-5 follow-up): the report's own checks run first as before; the question through `ClaimsApiQuestionL.AskNextInsurance` and a Print answer's claims printed by the program (`ClaimsNextInsurance.SendAsking`) |
| G26 | The medical EOB prompt (`MedicalEobL.PromptToAttachMedicalEob`) after the ERA claim payment window's save, New Claim's later claims (`Step` `Others`) and Edit Claim's OK: `ClaimAttaches.AttachMedicalEob` and `AttachFileToClaim` copy the file into the claim attachment folder, add the row, add `EoB` to the claim's `AttachedFlags`, save the claim and write the `ClaimEdit` log "Medical EOB attached to the claim from {date}: {name}" | The specification's session (2026-12-17): **receiveEraClaim** and **createClaimsFromProcedures** with `Step` `Others` ask it themselves as `409` `question`, codes `medical_eob.{ClaimNum}` and `medical_eob_files.{ClaimNum}`, and attach the payment's EOB files in the API; only the file picker is the program's, its file attached through **createClaimAttach**. **Missing from the pin (66adf61):** the two codes and their choices (the descriptions name the medical EOB only), and how a picked file is attached as the program does: `createClaimAttach` makes the row only. Asked: `createClaimAttach` taking an optional `MedicalEob` (true: `EoB` added to the claim's `AttachedFlags` and the `ClaimEdit` log written, as `AttachFileToClaim` does), or the files answer carrying the copied file's `ActualFileName` and `DisplayedFileName` so the API attaches it before it sends the next insurance's claims. Built (CLAIMS-MOVE-6 follow-up, M6) on the codes as given: the questions asked as the program asks them, a picked file copied by the program and its row made through `createClaimAttach` after the write; Edit Claim's served prompt the same way. *Deviations until answered:* for a picked file and in Edit Claim's served prompt the flag and the log are not written; a picked file is attached after the write (a next insurance's claim sent by the Send answer goes without it) |
| G27 | Edit Procedure's Add Estimate (`butAddEstimate_Click`: `ClaimProcs.CreateEst` for the plan and subscriber picked, a capitation row's `WriteOff` and `CopayOverride`, `ComputeBaseEst` with the window's unsaved procedure, then the Claim Procedure window; its Cancel deletes the row). No pinned operation makes one estimate row for a chosen plan: **recomputeClaimEstimates** makes the rows of the patient's current plans from the saved procedure | an operation making that one row as `CreateEst` and `ComputeBaseEst` do, answering it with `ClaimProcNum` and ETag, for example **createClaimProcEstimate** (`POST /claimprocs/Estimate`: `ProcNum`, `PlanNum`, `InsSubNum`, optionally the window's procedure values); the window's Cancel then through **deleteClaimProc**. Until then refused with the switch true, naming G27 (CLAIMS-MOVE-9) |
| G28 | Edit Insurance Adjustment (`FormInsAdj`, from the Insurance Plan window's Adjustments): Add (`ClaimProcs.CreateInsPlanAdjustment` and `Insert`: an `InsAdj` row of the patient's plan and subscriber, `ProcDate`, `InsPayAmt`, `DedApplied`) and an edit's save (`Update` of those three). **adjustInsuranceBenefits** sets the benefit year's totals (it subtracts the practice's own claims and makes the year's adjustment rows one) and **updateClaimProc** refuses adjustment rows, so neither writes the row as the window does | an operation making and changing that one adjustment row as the window does, for example **createInsuranceAdjustment** (`PatNum`, `PlanNum`, `InsSubNum`, `ProcDate`, `InsPayAmt`, `DedApplied`; answers `ClaimProcNum` and ETag) and **updateClaimProc** accepting an `InsAdj` row's `ProcDate`, `InsPayAmt` and `DedApplied` (If-Match); permission as the program (none beyond opening the Insurance Plan window). Until then refused with the switch true, naming G28 (CLAIMS-MOVE-10); the Delete goes through **deleteClaimProc** (*deviation:* it asks `InsWriteOffEdit`) |
| G29 | Eligibility from the program (`x270Controller.RequestBenefits` through the OpenPMS API connection, also the batch insurance verification's `TryInsVerifyRequest`): the program takes `clearinghouse.LastBatchNumber`, builds the 270 (`X270.GenerateMessageText`), writes the 270's `etrans` and message text, sends it through **requestClearinghouseEligibility**, and writes the 271's (`ProcessResponse`, with `AckEtransNum`); the 270 window's Delete deletes both. No pinned operation makes and records them for the program | an operation that takes `PatNum`, `PlanNum` and `InsSubNum` (or the program's 270 without its batch number), takes the batch number, records the 270 and 271 `etrans` and message texts as the program does and answers the 270's `EtransNum` and the 271 (or **requestClearinghouseEligibility** extended so); and **deleteEligibilityRequest** (`EtransNum`: the 270, its 271 and their message texts). Until then both refused with the switch true, naming G29 (CLAIMS-MOVE-10); the window's note through **updateEtransNote** |
| G30 | The Treatment Plan module's save of the active plan's estimates (`GetActiveTpPlanTpRows`' `Synch`): a procedure on a scheduled appointment is estimated as of the appointment's date (`TpEstimateDates`: the date, the patient's age then, the coverage end check); **recomputeClaimEstimates** takes one `HistoryDate` for all | an optional date per procedure (for example `EstimateDates`: `ProcNum` and date) in **recomputeClaimEstimates**, as **previewClaimEstimates**' `EstimateDate`. Until then the save is as of today for every procedure (CLAIMS-MOVE-10, *deviation*) |
| E5 | The close audit: `ClaimFeeForSecondary.UpdateForProcFeeChange` → `Claims.CalculateAndUpdateSecondaries` → `Claims.CalculateAndUpdate`, with the option `ClaimUpdateFeeForSecondary` on (default off), after a procedure fee change saved by Edit Procedure's OK, Edit All Procedures' OK, Edit Appointment's provider or fee update (`Procedures.SetProvidersInAppointment`, `UpdateProcsInApptHelper`); no switch check. It writes each unsent secondary claim's `claimproc` FeeBilled and estimates, and the `claim`'s totals and attachments, and the program's `ClaimEdit` log | **saveClaimEdit** with `Recalculate` true for each claim, which is `Claims.CalculateAndUpdate` (G20), as Edit Claim does for the next insurance's claims; section 4.1 maps it to **recomputeClaimEstimates**, but that call covers estimate rows only, not the claim's FeeBilled and ClaimFee. Open (sent to the specification's session through the lead) |
| E6 | The close audit: Set Complete (`Procedures.SetCompleteInApptInList` → `ClaimProcs.SetProvForProc`) sets `claimproc.ProvNum` on every existing row of the procedure whose provider differs (estimates, and preauthorization and claim rows); the program's `ComputeEstimates` sets it only on new rows, so the routed recompute does not cover it | **updateClaimProc** (`ProvNum`) for each changed row, or the specification stating that **recomputeClaimEstimates** sets the procedure's provider on all its rows. Open (sent to the specification's session through the lead) |
| E8 | The close audit: Edit Claim's Split (`butSplit_Click`) calls `ProcMultiVisits.UpdateGroupForProc` for every row of the patient after the routed **splitClaim**; it writes `claim.ClaimStatus`, `DateService` and `claimproc.ProcDate` for claims in `U`, `W`, `I` or `H` | CLAIMS-MOVE-9 routes `UpdateGroupForProc` with the switch true (**updateMultiVisitClaims**, `Changed`), so nothing is written directly. Open: whether **splitClaim** updates the groups itself (as **splitEraClaim** does), which would make the call a second one, and the loop skipped with the switch true |
| Preview | The estimate computations (section 4.1) | **previewClaimEstimates** (saved or unsaved procedures, the window's unsaved estimate rows, `History`, `Cumulative` (the treatment plan's loop list), `EstimateDate`; writes nothing; new rows with `ClaimProcNum` 0); one call per treatment plan list |

## 9. Build plan and status

| Piece | Content | Status |
|---|---|---|
| CLAIMS-MOVE-1 | The settings and their fork step, the switch, Clearinghouses (section 5), the transport's `question`; [port note](../port-notes/CLAIMS-MOVE-1.md) | built |
| CLAIMS-MOVE-2 | Estimates, the saving paths (section 7); [port note](../port-notes/CLAIMS-MOVE-2.md) | built; the computation paths wait for the estimate preview; G13 open |
| CLAIMS-MOVE-3 | The batch writers: Outstanding Insurance (zero out, assign, custom tracking), Ins Pay Fix, the ERAs' Acknowledge; [port note](../port-notes/CLAIMS-MOVE-3.md) | built; a tracking entry's edit waits for C4 |
| CLAIMS-MOVE-4 | Account's New Claim, Procedures Not Billed, Pre Auth, Edit Claim's Cancel of a new claim; [port note](../port-notes/CLAIMS-MOVE-4.md) | built; the lead claim alone (G14) built |
| CLAIMS-MOVE-5 | Send Claims: Send, Print, Preview, Validate, Undo, Delete; Edit Claim's Resend; Claims to Send's Retry; [port note](../port-notes/CLAIMS-MOVE-5.md) | built; the no-payment receive and the next insurance question (G15) and Process Secondary Claims (G25) built in its follow-ups |
| CLAIMS-MOVE-6 | ERA windows: match, unmatch, Find Claim Match, the close and Edit Transaction's note, Delete, the missing summaries; [port note](../port-notes/CLAIMS-MOVE-6.md) | built, with the match's identifier (G16), Batch (G17), Auto Process (G19), the ERA claim payment window (G18) and the medical EOB after it (G26, its flag and log open) in its follow-ups |
| CLAIMS-MOVE-7 | Edit Claim, Claim Procedure, payments, a tracking entry's edit; [port note](../port-notes/CLAIMS-MOVE-7.md) | built, with G20, G21, G24, Finalize Payment and Create Check (G22) and the payment entry (G23) in its follow-ups |
| CLAIMS-MOVE-8 | Edit Procedure, Treatment Plan and the appointment windows' estimates (after the estimate preview); [port note](../port-notes/CLAIMS-MOVE-8.md) | built: the callers' arguments (G13), the preview for every computation, Edit Procedure's open-window calls, save first; open: Edit Procedure's Add Estimate (`CreateEst`), Edit All Procedures' save (`InsertMany`, `UpdateMany`), a Treatment Plan list's preview in one call |
| CLAIMS-MOVE-9 | The writers outside the claim windows: merges and moves (G8), a deleted procedure's rows (G6), insurance history (G7), multi-visit groups (G4), income transfers, the family balancer and a payment plan's delete (G11), Database Maintenance's claim fixes (G12), Ortho Auto Claims and repeat charges (G5), Edit All Procedures' save; [port note](../port-notes/CLAIMS-MOVE-9.md) | built; open: Edit Procedure's Add Estimate (G27, refused with the switch true) |
| CLAIMS-MOVE-10 | The close audit's holes: Edit Claim's Delete, a preauthorization's status repair, a new claim's incomplete procedures, Overpaid/Underpaid and To Supplemental; an insurance adjustment's Delete; the Treatment Plan module's save; report import stopped on the switch; eligibility; [port note](../port-notes/CLAIMS-MOVE-10.md) | built; refused with the switch true: an insurance adjustment's add and edit (G28), eligibility requests and their Delete (G29); open: the Treatment Plan's estimate dates (G30), E5, E6, E8 |

Before the release that ships the switch, the step-by-step review against the program's code (CLAUDE.md, "A move keeps the program's
logic"), with the API's deviations recorded in the service's design.

## 10. Tests

- `ForkMigrationTests.ClaimsLegacyProgramStepTests`: the step writes the row at `0` on a database without it, a second run changes
  nothing, an existing value is kept, the new database holds it.
- `OpenPmsApiTests.ClaimsAreaSwitchTests`: the switch (feature and operations, no address, not signed in, not answering with and without
  the area in the session), the setting's reading (missing is on), the time, the setting's change through the API with its ETag, the
  `409 claims_in_flight` in the API's words, the program's own write when the API has no owner operations.
- Each routed piece: a fake of the area on `FakeApiServer` and tests both ways: the switch true calls the operation with the body the
  window's values make; false runs the program's code (the database suites, which set `FuncIsRoutedOverride` to false).
- The window: `UiRefreshTests` (the Claims group, the list with the switch true), gallery G-CLAIMS-MOVE at 100% and 150%.
