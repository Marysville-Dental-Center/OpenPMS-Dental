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
recompute estimates where they call `ComputeEstimates` today.

## 2. The settings

Two settings of the program, kept in its own settings table `forksetting` ([fork-settings-table.md](fork-settings-table.md)), read by the
OpenPMS API from that table (specification `51b7a5a`):

| Key | Name in Setup | Values | Missing row | Written by |
|---|---|---|---|---|
| `ClaimsLegacyProgram` | **Legacy Open Dental claims** | `0` off: the API owns the claims area once it serves it. `1` on: the program owns it, with its own claim connections | **on** (the program's), by the API and the program alike: the API cannot tell an older program from one whose default is off | the API's `setClaimsOwner`, which Setup calls; the program itself only while the API does not list that operation |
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
the client does not generate yet (the lead adds it to `tools/api-client/operations.txt`); *(gap)* marks a writer no operation covers
(section 8). Writers with no caller (`Claims.SetClaimSentForApi`, `EtransMessageTexts.Update`, `ClaimTrackings.Delete`,
`ClaimSnapshots.Delete`, `Etrans835Attaches.Update` and `Delete`, `ClaimProcs.UpdateProcDate`) are left as they are.

### 4.1 Estimates

| Writer | Operation |
|---|---|
| `Procedures.ComputeEstimates` (the full overload, `saveToDb` true: claimproc insert 3691, update 3787, delete 3612, the ortho case 3711, `ComputeForOrdinal` 4079) | **recomputeClaimEstimates** for the procedure (`ProcNums`, `IsInitialEntry`, `UseProcDateOnProc`), then the procedure's claimprocs read back into the caller's list. With `saveToDb` false (Treatment Plan's in-memory estimates) nothing changes: nothing is written |
| `Procedures.ComputeEstimatesForAll` (and through it `InsPlans.ComputeEstimatesForPatNums`, `PatPlans.Delete`, `InsSubs.MoveSubscribers`, `Patients.SynchClonePatPlans`, `InsPendings.RecomputeForPatient`, database maintenance's `RecalcEstimates`) | **recomputeClaimEstimates** for the patient (no `ProcNums`), then the patient's claimprocs read back |
| `ClaimProcs.CreateEst` (Edit Procedure's Add Estimate), `ComputeBaseEst`'s Canadian lab rows, `ClaimProcs.Synch` (Treatment Plan's `GetActiveTpPlanTpRows`), `ClaimFeeForSecondary.UpdateForProcFeeChange` | **recomputeClaimEstimates** for the procedure (the API makes the rows the program would) |
| Edit Procedure's estimate edits (`butAddEstimate_Click`, `checkNoBillIns_Click`, `ClearClaimProcs`, `SaveAndClose`, `FormClosing`), Edit All Procedures (`InsertMany`, `UpdateMany`) | the estimate row's own edits: **saveClaimProc** for a claim row; an estimate row's override fields: `updateClaimProc` *(spec)*; then **recomputeClaimEstimates** |
| `Procedures.Delete`'s `DELETE FROM claimproc WHERE ProcNum` (and its 20 callers) | *(gap G6)* |
| `InsHistCategories` and `Procedures.InsertOrUpdateInsHistProcedure` (insurance history rows), `InsVerifies.CreateInsuranceAdjustmentIfNeeded`, Edit Insurance Adjustment (`FormInsAdj`) | `adjustInsuranceBenefits` *(spec)* for adjustments; *(gap G7)* for insurance history rows |
| `FormInsPlan`'s `UpdatePlanNumForInsHist`, its close's `DeleteMany`; `InsSubs.Delete`, `InsSubs.SynchPlanNumsForNewPlan`, `InsPlans.ChangeReferences` | *(gap G8)* |

### 4.2 Making claims

| Writer | Operation |
|---|---|
| `ClaimL.CreateClaimFromWrapper` / `CreateClaim` / `AccountModules.CreateClaim` (Account: New Claim, Primary, Secondary, Medical, Other; Procedures Not Billed's New Claims) | **createClaimsFromProcedures** (`Source` `ProcNotBilled` for the report), with the question loop (section 3) |
| Treatment Plan's Pre Auth (`ControlTreat.ToolBarMainPreAuth_Click`), `PreAuthClaims.Create` (`PreAuthL`; `PredetPreAuths`, PREDET-2's automatic ones) | **createClaimsFromProcedures** (`ClaimType` `PreAuth`) |
| Ortho Auto Claims (`Claims.CreateClaimForOrthoProc`), repeat charges' claims (`RepeatCharges.AddClaimsHelper`, `Claims.CreateClaimForRepeatCharge`) | *(gap G5)* |
| Edit Claim's Cancel of a new claim (`ClaimL.DeleteClaimHelper`) | **deleteClaimWithProcedures** (If-Match: `getClaim` *(spec)*) |

### 4.3 Edit Claim and the Claim Procedure window

| Writer | Operation |
|---|---|
| `ClaimEdit.UpdateClaim` (the claim, `claimattach` rewritten, value and condition codes), Edit Claim's Save (`butSave_Click`, `UpdateClaim`'s `UpdateClinicNumForClaim`), Reverse, Mark All Received, `ClaimAttachKinds.Upsert`, `FormClaimEdit_Shown`'s `DeleteMany` | **saveClaimEdit** (If-Match: `getClaim` *(spec)*) |
| Edit Claim's Recalculate and `SaveCleanup` (`Claims.CalculateAndUpdate` of the claim and its secondaries) | **saveClaimEdit** (the API recomputes the totals and estimates on save) |
| Edit Claim's By Total, By Procedure, Supplemental, Pay in Place (`PayAsTotal`, `butPayProc_Click`, `MakeSuppPayment`, `PayInPlace_Save`, `ClaimPayEntry.SaveSideEffects`: snapshot, tracking, audit), `ReceiveAsNoPaymentIfNeeded`, the secondary prompt (`ClaimL.PromptForPrimaryOrSecondaryClaim`: `SetClaimsWaitingToSend`, `CalculateAndUpdateSecondaries`, the printed secondary), Medical EOB (`MedicalEobL`: the file stays the program's; the row through the API) | **receiveClaimPayment** (If-Match: `getClaim` *(spec)*), the question loop |
| Edit Claim's Split (`InsertSplitClaim`, `ProcMultiVisits.UpdateGroupForProc`) | **splitClaim** |
| Edit Claim's Delete, Send Claims' Delete (`ClaimL.DeleteClaimHelper`: claimprocs, `DeleteEstimatesForDroppedPatPlan`, `Claims.Delete` with its 835 attaches) | **deleteClaimWithProcedures** (If-Match) |
| Edit Claim's insurance check (`butCheckAdd_Click`, `FinalizePayment`, `FormFinalizePaymentHelper`: `ClaimPayments` insert, update, delete, `AttachAllOutstandingToPayment`, `DateInsFinalizedHelper`) | `createClaimPayment` *(spec)*, **attachClaimsToClaimPayment**, `updateClaimPayment`, `deleteClaimPayment` *(spec)* |
| Edit Claim's `FormClaimEdit_FormClosing` (`ClaimSnapshots.DeleteForClaimProcs`) | *(gap G9)* |
| Claim Procedure (`FormClaimProc`: Save, `UpdatePertinentLabStatuses`, `RemoveSupplementalTransfersForClaims`; Delete, `DeleteAfterValidating`) | **saveClaimProc** (If-Match: `getClaimProc` *(spec)*); Delete: `deleteClaimProc` *(spec)* |
| Overpayment (`FormClaimOverpay`: `DeleteMany`, `UpdateMany`, `InsertMany`; To Supplemental) | `setPendingSupplementalClaimProc`, `createSupplementalClaimProc` *(spec)* |
| Custom tracking (`FormClaimCustomTrackingUpdate`: `Claims.Update`, `ClaimTrackings.Insert`, `Update`) | **updateClaimsCustomTracking**; an entry's edit: `updateClaimTracking` *(spec)* |
| Multi-visit groups (`FormMultiVisitGroup.butUngroup`, `ProcMultiVisits.CreateGroup`, `UpdateGroupForProc`: a claim between `I` and `W`) | *(gap G4)* |
| Edit Claim's Print (`SetClaimSentOrPrinted`), Claim Print's two prints | **markClaimsPrinted** |
| ClaimConnect (DentalXChange) attachment windows (`FormClaimAttachment`, `FormClaimAttachPasteDXC`, `FormClaimAttachSnipDXC`, `FormImagePickerDXC`, `FormClaimAttachHistory`), `ClaimConnect.ValidateClaim` | not reached: ClaimConnect is not offered with the switch true (section 5) |

### 4.4 Sending

| Writer | Operation |
|---|---|
| Send Claims' Send (`ClaimL.SendClaimSendQueueItems`, `Eclaims.SendBatch`: batch number, `etrans`, message text, `SetClaimSentOrPrinted`; the 837's claim fee correction) | **validateClaims**, then **sendClaims** |
| Send Claims' Print and Preview (`SetClaimSentOrPrinted`, `ReceiveAsNoPaymentIfNeeded`), the mail path (`OpenPmsApiClaimsToSend.Mail`) | **markClaimsPrinted** |
| Send Claims' Undo (`Etranss.Undo`) | *(gap G3)* |
| Resend (Edit Claim's, Claims to Send's), Retry and Retry by Fax (`OpenPmsApiClaimsToSend.Retry`: `SetClaimSent`) | **resendClaim** (If-Match: `getClaim` *(spec)*), **retryClaim** |
| Canadian (CDAnet: `Canadian`, `CanadianOutput`, `ItransNCpl`), RAMQ, the X12 writers' fee correction for other clearinghouses | not reached: those connections are not offered with the switch true; a practice that needs them keeps Legacy Open Dental claims on |

### 4.5 Insurance payments

| Writer | Operation |
|---|---|
| Batch Insurance Payment (`FormClaimPayBatch`: attach, detach, row order `SetPaymentRow`, delete, close's update) | **attachClaimsToClaimPayment**, **detachClaimsFromClaimPayment** (If-Match: `getClaimPayment` *(spec)*), `updateClaimPayment`, `deleteClaimPayment` *(spec)*; row order *(gap G10)* |
| Insurance Payment (`FormClaimPayEdit`: insert, update, `SynchDateCP`; `FormClaimPayEditOld`: `SetForClaimOld`, delete) | `createClaimPayment`, `updateClaimPayment`, `deleteClaimPayment` *(spec)* |
| Edit Deposit (`FormDepositEdit.SaveToDB`: `ClaimPayments.Update`; `Deposits.Delete`, `DetachFromDeposit`: `claimpayment.DepositNum`) | `updateClaimPayment` *(spec)* (`DepositNum`) |
| Ins Pay Fix (`FormInsPayFix`) | **fixInsurancePayments** |
| Unfinalized Insurance Payments (`FormRpUnfinalizedInsPay`: Create Check, Delete EOB) | `createClaimPaymentBatch` *(spec)*; `deleteClaimPayment` *(spec)* |
| Income transfers and the family balancer (`PaymentEdit.TransferClaimsPayAsTotal`, `InsertInsOverpayResult`: claimprocs, a claim payment) | *(gap G11)* |
| Payment plan delete (`PayPlans.Delete`: claimprocs' `PayPlanNum`) | *(gap G11)* |

### 4.6 ERAs and reports

| Writer | Operation |
|---|---|
| ERA window (`FormEtrans835Edit`): match a claim (`CreateForClaim`, `UpdateClaimIdentifier`), Detach, Find Claim Match | **attachEraClaim**, **detachEraClaim** |
| ERA window's Auto Process (`TryAutoProcessEraEob`, `Etrans835s.Upsert`, `EraAutoSplit`) | **autoProcessEra** |
| ERA window's Batch (`EtransL.FinalizeBatchPayment`, `TryFinalizeBatchPayment`) | **finalizeEraPayment** (`Note`, `PayType`) |
| ERA window's note and status on close (`Etranss.Update`: `Note`, `AckCode`; `Etrans835s.Upsert`) | *(gap G1)*; the status: **finalizeEraPayment** sets it when it finalizes |
| ERA claim payment (`FormEtrans835ClaimPay`: `ImportEraClaimData`, `ReceiveEraPayment`, split, snapshot) | **receiveEraClaim**, the question loop |
| Automatically processed ERAs' Acknowledge (`FormRpEraAutoProcessed`) | **acknowledgeEras** |
| Delete an ERA (`EtransL.TryDeleteEra`: `Delete835`), `AddMissingEtrans835s` | *(gap G2)* |
| Report import (`Clearinghouses.ImportReportFiles`, `RetrieveReportsAutomatic`, `ProcessIncomingReport`: acks, 277, `PayerClaimNumbers`, 835 with `TryAutoProcessEras`) | the API's report import and ERA posting (features `ReportImport`, `EraPosting`; CH-AUTO): the program imports none with the switch true |
| Claim etrans's note (`FormEtransEdit`) | *(gap G1)* |

### 4.7 Outstanding Insurance

| Writer | Operation |
|---|---|
| Zero out (`RpOutstandingIns.ZeroClaims`) | **zeroOutClaims** |
| Assign user (`ClaimTrackings.Assign`) | **assignClaimTrackings** |
| Custom tracking from the report | **updateClaimsCustomTracking** |

### 4.8 Merges and database maintenance

| Writer | Operation |
|---|---|
| Combine carriers (`Carriers.Combine`: `etrans.CarrierNum`), merge plans (`InsPlans.ChangeReferences`), merge providers (`Providers.Merge`: the claim's and claimproc's provider columns), merge referrals (`Referrals.MergeReferrals`: `claim.ReferringProv`) | *(gap G8)* |
| Patient merge | already the API's (`mergePatients`, SP-STMT) |
| Database maintenance's claim checks (`DatabaseMaintenances`: about 40 checks that update or delete `claim`, `claimproc`, `claimpayment`, `etrans`, `etransmessagetext`, `etrans835`, `etrans835attach`; `TablesWithClinicNumNegative`, `DatesNoZeros` over every table) | *(gap G12)* |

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

## 8. Gaps: what no operation covers yet

Sent to the specification's session through the lead; each writer stays on the program's code until its shape exists, and with the
switch true it is refused with the API's area message rather than written directly (no table of the area is ever written by two).

| # | Writer | The shape it needs |
|---|---|---|
| C1 | Every If-Match operation (saveClaimEdit, deleteClaimWithProcedures, resendClaim, receiveClaimPayment, saveClaimProc, attach and detach on a claim payment) | `getClaim`, `getClaimProc`, `getClaimPayment` in the generated client (they are in the specification) |
| C2 | Claim payments, supplementals, tracking entries, plain claim procedure edits | `createClaimPayment`, `createClaimPaymentBatch`, `updateClaimPayment`, `deleteClaimPayment`, `createSupplementalClaimProc`, `setPendingSupplementalClaimProc`, `updateClaimProc`, `deleteClaimProc`, `createClaimTracking`, `updateClaimTracking`, `adjustInsuranceBenefits` in the generated client (in the specification) |
| C3 | The question loop | `ClaimAnswers` is generated as an empty object: the program sends `Answers` as a JSON object by the question's code (the transport now reads the problem's `question`, `ApiException.Question`) |
| G1 | The ERA window's note (`FormEtrans835Edit`, `etrans.Note`) and Edit Transaction's note (`FormEtransEdit`) | `updateEtrans` with `Note` only (If-Match), or a note on `finalizeEraPayment` and an `updateEtransNote` operation |
| G2 | Delete an ERA (`EtransL.TryDeleteEra`); the ERA's missing summaries (`AddMissingEtrans835s`) | `deleteEra` (the program's refusals: a claim attached and received); the summaries written by the API's import |
| G3 | Send Claims' Undo (`Etranss.Undo`: a sent claim back to `W`, its etrans kept) | `undoClaimSend` on the claim, or `updateClaim` with `ClaimStatus` `W` and the program's rule |
| G4 | Multi-visit groups (a claim between `I` and `W`) | `updateClaim` allowing `I`, or the group's claims set by the API when a procedure of the group changes status |
| G5 | Ortho Auto Claims (`CreateClaimForOrthoProc`), repeat charges' claims (`CreateClaimForRepeatCharge`) | `createClaimsFromProcedures` `Source` values `OrthoAuto` and `RepeatCharge` with the program's steps |
| G6 | `Procedures.Delete`'s estimate rows | `recomputeClaimEstimates` removing the rows of a deleted procedure (or `IsClaimProcRemoveNeeded` with the deleted `ProcNums`) |
| G7 | Insurance history rows (`InsHistCategories`, `InsertOrUpdateInsHistProcedure`, `InsertInsHistProcedureForApi`) | `saveInsHistory` (patient, coverage, category, date) |
| G8 | Plan, subscriber, carrier, provider and referral merges and moves (`InsPlans.ChangeReferences`, `InsSubs.SynchPlanNumsForNewPlan`, `InsSubs.Delete`, `UpdatePlanNumForInsHist`, `Carriers.Combine`, `Providers.Merge`, `Referrals.MergeReferrals`) | one `reassignClaimReferences` (`Kind`, `FromNum`, `IntoNum`) for the area's columns, called after the program's own merge |
| G9 | Edit Claim's close (`ClaimSnapshots.DeleteForClaimProcs`) | part of `saveClaimEdit` and `deleteClaimWithProcedures` (the API keeps the snapshots) |
| G10 | Batch Insurance Payment's row order (`SetPaymentRow`) | `PaymentRow` on `updateClaimProc`, or an order list on `attachClaimsToClaimPayment` |
| G11 | Income transfers and the family balancer (`TransferClaimsPayAsTotal`, `InsertInsOverpayResult`), payment plan delete | `transferClaimsAsTotal` (patient), an overpayment result operation, `PayPlanNum` cleared by the payment plan's delete in the API |
| G12 | Database maintenance's claim checks | the checks run as the API's database maintenance (the `Maintenance` area), or each check's fix as an operation |

## 9. Build plan and status

| Piece | Content | Status |
|---|---|---|
| CLAIMS-MOVE-1 | The settings and their fork step, the switch, Clearinghouses (section 5), the transport's `question`; [port note](../port-notes/CLAIMS-MOVE-1.md) | built |
| CLAIMS-MOVE-2 | Estimates (section 7) | next |
| CLAIMS-MOVE-3 | Account's New Claim, Procedures Not Billed, Pre Auth | |
| CLAIMS-MOVE-4 | Send Claims | |
| CLAIMS-MOVE-5 | Outstanding Insurance | |
| CLAIMS-MOVE-6 | ERA windows | |
| CLAIMS-MOVE-7 | Edit Claim, Claim Procedure, payments (after C1 and C2) | |
| CLAIMS-MOVE-8 | Merges and maintenance (after G8, G12) | |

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
