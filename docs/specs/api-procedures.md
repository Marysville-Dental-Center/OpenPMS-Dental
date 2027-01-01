# M-B, Procedures: the inventory of its writers and the operations they need

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Status: in version 1.0. Inventory and design from the code (2026-12-22). The program side is built ([MA-ROUTE-PROC](../port-notes/MA-ROUTE-PROC.md)): 7.1 says how, and is right where the sections before it differ. The bugs of section 9 are fixed in the program (owner, 2026-12-22: "fix all bugs as you find them"), and the API builds the fixed behaviour. The questions of section 10 are answered (owner, 2026-12-22): as recommended.

Source: the program at `bb3c95a45`. Paths are relative to the program's repository; short names: **BLL** = `OpenPmsDentalBusiness/Data Interface/`, **MULTI** =
`OpenPmsDentalBusiness/Db Multi Table/`, **FRM** = `OpenPmsDental/Forms/`, **MOD** = `OpenPmsDental/Main Modules/`, **LOG** = `OpenPmsDental/Logic/`. A line number without a file
is `BLL/Procedures.cs`. "Served" and "specified" are the specification's catalog and the service's code as given with the brief. Statuses: TP 1, C 2, EC 3, EO 4, R 5, D 6, Cn 7,
TPi 8.

## 1. Summary

- 11 tables, all kept; one of them (`procedurelog`) carries nearly all the risk: 1 insert, 1 update and 1 soft delete method, 3 whole-row helpers and 45 SQL statements, reached
  from about 70 call sites.
- `Procedures.Insert`, `Update` and `Delete` are not plain writers: they also write adjustments, payments, payment plan charges, claims (multi-visit), notes and inventory
  (section 3). Port them first, as three internal functions.
- Every save that prices or completes a procedure is today "procedure, then `recomputeClaimEstimates`". Each becomes **one operation that runs the recompute inside itself**
  (section 5.2 gives the arguments per path).
- **`completeAppointment`** is defined step by step in section 5.3; Edit Appointment (M-D) must call the same function.
- Hard: (1) completion's chain across the ledger, orthodontics, notes, inventory, recalls and estimates; (2) Edit Procedure, which writes while it is open, asks questions half
  way and saves the rest at its close; (3) group note signatures, whose key holds row numbers that do not exist until the links are written (section 4.4).
- Order: codes, code notes and code groups (generic) → the three core functions with estimates → delete → chart entry → Edit Procedure → status changes and `completeAppointment`
  → notes and group notes → Edit All, multi-visit, orthodontic cases → fee tools and database maintenance.
- The service already serves `updateProcedure` (appointment and priority only) and `deleteProcedure` (planned, not in a multi-visit group): both are subsets and refuse in other
  words than the program (section 5.6).
- 24 bugs found (section 9), 22 of them fixed in the program, 2 left to the API; 5 owner questions (section 10).

## 2. Tables

| Table | Kept | Note |
|---|---|---|
| `procedurelog` | kept | never deleted (`IsDeleteForbidden`): a delete sets status D. Written by 8 other areas' classes (section 3.6) |
| `procnote` | kept | append only: a change is a new row; the newest (`EntryDateTime` DESC, `ProcNoteNum` DESC) is the note |
| `procgroupitem` | kept | links a group note (a procedure with code `~GRP~`, status EC) to procedures; its row numbers are part of the group note's signature key |
| `procmultivisit` | kept | cached (`InvalidType.ProcMultiVisits`); each change recalculates claims (claims area, served) |
| `procedurecode` | kept | cached (`InvalidType.ProcCodes`); no delete except unused T codes |
| `proccodenote` | kept | cached with `ProcCodes`: a provider's default note and time for a code |
| `codegroup` | kept | cached (`InvalidType.CodeGroups`); saved whole (`Crud.Sync`) |
| `orthocase`, `orthoschedule`, `orthoplanlink`, `orthoproclink` | kept | not cached, no signal, no permission, no log today |
| `proclingualclassv` | kept | fork table (step 2026122201, [lingual-class-v.md](lingual-class-v.md)): one row per procedure whose L surface is a lingual Class V (L5); written with the procedure's surfaces (Enter Treatment, Edit Procedure), removed when saved without L5; ignored when the procedure has no L. **Missing in the specification** |

**Dead writers** (no caller in the program; do not port): `UpdatePriority` 1727, `AttachToApt` 1811 and 1818, `AttachToApptForApi` 1843, `DetachFromApt` 1864, `DetachFromInvoice`
1889, `DetachAllFromInvoices` 1898, `CreateProcsForPat` 2516, `CompleteProcedureAutomation` 5703, `InsertOrUpdateInsHistProcedure` 5979 and `InsertInsHistProcedureForApi` 6006
(replaced by `InsHistCategories.InsertOrUpdateProcedure`), `Appointments.UpsertApptFromWeb`, `RepeatCharges.RunRepeatingCharges` (the run is the API's `runRepeatingCharges`;
`AddProcForRepeatCharge` still has one live caller, W30). Everything behind `AvaTax` is dead: `OpenPmsDentalBusiness/WebBridges/AvaTax.cs` answers false for every call, so
`Procedure.TaxAmt` is set only by the estimates, and `CreateOrUpdateSalesTaxIfNeeded` does nothing. The Middle Tier branches (`Meth.*`) are not ported.

Tables of other areas written in these saves: `claimproc`, `claim` (claims, served); `adjustment`, `payment`, `paysplit`, `payplancharge`, `payplan`, `payplanlink` (M-J);
`appointment` (M-D); `treatplan`, `treatplanattach` (M-E); `toothinitial`, `encounter` (M-G); `patient.DateFirstVisit`, `patientnote` (M-C); `patplan` (M-F); `supplyprocpending`,
`supplyledger` (M-L); `alertitem` (M-I); `recall` (served). See section 8.

## 3. Writers

### 3.1 `Procedures.Insert` (1365): **INS**

Arguments: `skipDiscountPlanAdjustment` (true when the procedure will be linked to an orthodontic case). In order:

1. `SecUserNumEntry` = the acting user.
2. `DiscountPlanAmt` = `GetDiscountAmountForDiscountPlanAndValidate` (1421), for every status: 0 without a subscription or plan, outside its dates, past a frequency limit or when
   the fee schedule has no fee; else `ProcFeeTotal` less the plan's fee times the quantity, not below 0, cut at the annual maximum. The plan's fee: its schedule, then the
   procedure provider's, the patient's primary provider's, the practice's default provider's (1497).
3. `DateComplete` = today when status is C, else 0001-01-01.
4. The row. `DateEntryC` and `SecDateEntry` are always the server's NOW() on insert, whatever the caller set; `DateTStamp` is the database's.
5. Status C and not skipped: `Adjustments.CreateAdjustmentForDiscountPlan` (3.4).
6. `Note` not empty: one `procnote` row (`PatNum`, `ProcNum`, `UserNum` = the procedure's `UserNum`, `Note`), unsigned.
7. Status C: inventory, **INV+** (3.4); the program opens the Materials used panel and the attachments prompt (client).

INS writes no security log, no signal, no appointment description, no recall and no estimate: those are the callers' (3.5). It does **not** apply the `Discount` adjustment (only
UPD does).

### 3.2 `Procedures.Update` (1601): **UPD**(new, old, `isProcLinkedToOrthoCase`)

Writes only the changed columns of new against **old as the caller holds it** (not as the database is). In order:

1. New status TP, status changed, `AptNum` not 0: if that appointment is complete, `AptNum` = 0 (`PlannedAptNum` untouched).
2. Became C and not linked to an orthodontic case: `DiscountPlanAmt` = `CreateAdjustmentForDiscountPlan`'s amount; then, if `Discount` is not 0 and no adjustment of type
   `TreatPlanDiscountAdjustmentType` with amount −`Discount` exists on the procedure, `Adjustments.CreateAdjustmentForDiscount` (3.4).
3. Was C and is not: `Adjustments.DeleteForProcedure` (3.4).
4. `DateComplete`: became C and empty → today; not C and it is today → 0001-01-01.
5. The changed columns (`SecUserNumEntry` and `SecDateEntry` never).
6. Status changed, and one side is C or TP: `PayPlanCharges.UpdateAttachedPayPlanCharges` (BLL/PayPlanCharges.cs:273): each charge of the procedure on a plan that is not dynamic
   gets `ChargeDate` = `ProcDate` when C, else 9999-12-31; then the plans' completed amounts are worked out again (with their own audit lines).
7. A column changed and TP → C: `Payments.CreateTransferForTpProcs` (BLL/Payments.cs:1042) with the procedure's unearned splits: splits on a payment plan charge are left out;
   none or a sum of 0: nothing. One `payment` (today, amount 0, type 0, note `Automatic transfer from treatment planned procedure prepayment.`), and per split a negative one
   (unearned type kept, no procedure), the original taken off the procedure, a positive one on it. Log `PaymentCreate`:
   `Automatic transfer of funds for treatment plan procedure pre-payments.`
8. Status changed: **MV** (3.4) with the new status.
9. A `procnote` row when the note, its user, `Signature`, `SigIsTopaz` or the second signature differ from old (`ProcNotes.IsNoteRowNeeded`, BLL/ProcNotes.cs:43; the text is
   compared exactly, notes are stored with `\r\n`). Second signature: as the caller set it; dropped when the text changed; else carried from the newest row with the same text
   (`SetSecondSignature`, 66).
10. Became C: INV+. Left C: INV− (3.4).

Returns whether a column changed. No log, signal, recall, appointment description or estimate.

### 3.3 `Procedures.Delete` (2173): **DEL**(procNum, `forceDelete`, `hideGraphics`)

1. Canada: each lab fee of it (`ProcNumLab` = it, not D) is deleted first by DEL, unforced (2270), after step 2's checks of the procedure and of every lab fee.
2. Forced: `refattach` rows deleted, `paysplit.ProcNum` set to 0. Not forced: `ValidateDelete` (2369), first that applies:

| Check | Message |
|---|---|
| `claimproc` with `ClaimNum` > 0, status not Preauth | `Not allowed to delete a procedure that is attached to a claim.` |
| `claimproc` with `InsPayAmt` > 0, status Received, Supplemental, CapClaim or CapComplete | `Not allowed to delete a procedure that is attached to an insurance payment.` |
| `refattach.ProcNum` | `Not allowed to delete a procedure with referrals attached.` |
| `paysplit.ProcNum` | `Not allowed to delete a procedure that is attached to a patient payment.` |
| `adjustment.ProcNum` | `Not allowed to delete a procedure that is attached to an adjustment.` |
| `rxpat.ProcNum` | `Not allowed to delete a procedure that is attached to a prescription.` |
| `payplancharge.ProcNum`; `payplanlink.FKey` with `LinkType` Procedure | `Not allowed to delete a procedure that is attached to a payment plan.` |

3. The claim procedures: `deleteProcedureClaimProcs` (G6), before anything else is written; not called when forced and there are none.
4. `Adjustments.DeleteForProcedure` (only a forced delete can still find one).
5. `procedurelog.ProcNumLab` = 0 on its labs. 6. `PayPlanCharges.DeleteForProc` (forced only in effect). 7. MV with status D.
8. The row: `ProcStatus` D, `AptNum` 0, `PlannedAptNum` 0; `DateComplete` cleared when it is today; `HideGraphics` 1 when asked.
9. INV− (deleted). 10. `Appointments.SetProcDescript` and `Update` of the appointment and of the planned appointment it was on (each update sends the appointment's signal and
   history row).

No log and no recall sync: the callers'. `procgroupitem` rows of the procedure and of a deleted group note stay, as a record; those of a deleted
note count nowhere.

### 3.4 The shared steps

**Adjustments.** `CreateAdjustmentForDiscount` (BLL/Adjustments.cs:366): today, type `TreatPlanDiscountAdjustmentType`, −`Discount`, the procedure's date, provider and clinic; no
log. `CreateAdjustmentForDiscountPlan` (383): amount as INS 2 worked out again; when above 0: today, type the plan's `DefNum`, negative; log `AdjustmentCreate`:
`Adjustment made for discount plan: ` + amount (`f`); `procedurelog.DiscountPlanAmt` = amount (SQL 2148); both end with `TsiTransLogs.CheckAndInsertLogsIfAdjTypeExcluded`.
`DeleteForProcedure` (539): one `AdjustmentEdit` log per row: `Delete adjustment for <patient reference>, <amount, c>`; deletes them; clears the late charge numbers on
`statementprod`. **Sales tax**, `AfterProcsSetComplete` (5722), after a completion when the preference `SalesTaxDoAutomate` is on, per procedure: skipped when it is linked to an
orthodontic case, has an adjustment of `SalesTaxAdjustmentType`, is the practice's sales tax procedure, or its code is not `IsTaxed`; else an adjustment of today:
`ClaimProcs.ComputeSalesTax` (needs the estimates, so it runs last), provider `SalesTaxDefaultProvider`, else the clinic's default, else the practice's. Log `AdjustmentCreate`:
`Adjustment made for sales tax: ` + amount.

**MV**, `ProcMultiVisits.UpdateGroupForProc` (BLL/ProcMultiVisits.cs:179): no row for the procedure: nothing. D: its row is deleted; if it was the head, the group's
`GroupProcMultiVisitNum` becomes the first remaining row's. Else its `ProcStatus` is set. `IsInProcess` of the whole group is set when it changed (in process = at least one TP or
TPi and at least one C). Always signal `ProcMultiVisits`, then the group's claims: `updateMultiVisitClaims` (`Changed`).

**INV+**, `InventoryTracking.OnProcSetComplete` (MULTI/InventoryTracking.cs:155): tracking on and materials set for the code: a `supplyprocpending` row if missing. **INV−**,
`OnProcNoLongerComplete` (219): what the procedure used is put back in the ledger (reason deleted or uncompleted) and its pending row deleted. Neither may stop the save: a
failure is logged.

**ORTHO link**, `OrthoCaseProcedureLinker.LinkProcedureToActiveOrthoCaseIfNeeded` (MULTI/OrthoCaseProcedureLinker.cs:157). Links only when (107): a preference
`OrthoBandingCodes`, `OrthoVisitCodes` or `OrthoDebondCodes` is set; the patient has an active case with a schedule; no debond is linked; the procedure is C and its code is in
one of the three lists; the case's banding, if any, is C or is this procedure; a second banding is never linked, nor a banding to a transfer case, nor a visit twice. Then: the
linked banding: `orthocase.BandingDate` = `ProcDate`; a visit: a link row; a debond: a link row, `DebondDate`, and case, schedule and schedule link inactive. The procedure's fee:
the schedule's banding or debond amount; a visit's `VisitAmount`, the planned last visit the rest of (fee − banding − debond), more visits than planned 0; `BaseUnits` 0,
`UnitQty` 1. If the case has an open, unlocked patient payment plan and the procedure is on none: a `payplanlink`. `CreateOrUpdateOrthoProcLink` (35), used by Edit Procedure: the
same when it became C; else the existing link, and when the date changed `OrthoCases.UpdateDatesByLinkedProc` (the banding date by a banding that is C, or TP on
an appointment; the debond date by a debond).

**ORTHO complete**, `SetOrthoProcComplete` (4578): code in `OrthoDebondCodes` and `OrthoDebondProcCompletedSetsMonthsTreat`: `patientnote.OrthoMonthsTreatOverride` = the months
from the first placement (its override, else the earliest C procedure of the placement codes, else this date), a started month counting from 15 days; done. Else, code in
`OrthoPlacementProcsList` (when empty: any code starting D8, then only D8080 and D8090 when that list is empty too): each patient plan with no `OrthoAutoNextClaimDate` on an
`InitialPlusPeriodic` plan gets the first of the month after (`ProcDate` + `OrthoAutoClaimDaysWait`), and `OrthoMonthsTreatOverride` −1 becomes `OrthoDefaultMonthsTreat`.

**ENC**, `Encounters.InsertDefaultEncounter`: with `CQMDefaultEncounterCodeSystem` set and `CQMDefaultEncounterCodeValue` not `none`: one per patient, provider and date if there
is none.

**EXT**: status C, EC or EO and the code's `PaintType` Extraction: `toothinitial` Missing for `ToothNum`.

**GN**, `GroupNoteDefaultNotes.AddForCompleted` (BLL/GroupNoteDefaultNotes.cs:83), after the procedures are saved complete. Text of a procedure: the TP default note, then the
completed one (the provider's `proccodenote`, else the code's), each on its own line, `[[...]]` prompts removed when `ProcPromptForAutoNote` is off. By patient, date and clinic:
no text → nothing. Else the group note that can take text (EC, that date and clinic, not locked, unsigned in both boxes; one the procedures are attached to first, else the
highest `ProcNum`) gets a new `procnote` row with the text at its end; none → a new group note by INS (EC, provider: the procedures' if they agree, else the user's, else the
practice's; its code's own default note first). Then links are added for these procedures and for the visit's other C procedures in no group note. Last,
`AutoNoteProcedures.FillForCompleted` fills the Completed Procedures prompt in every unsigned, unlocked group note these procedures are attached to (a new `procnote` row when the
text changes). **No path writes a default note into a procedure.**

**DFV**, `SetDateFirstVisit` (1769): situation 1 (any chart entry) only when `patient.DateFirstVisit` is empty; 2 (completing) also when it is not older than 7 days; 3 (a new
patient's appointment deleted) clears it; 4 (that appointment moved) sets it. Never when the patient has a C procedure other than D9986 and D9987. Callers skip it for those two
codes.

**FPEU**, `FormProcEditUpdate` (1547), Edit Procedure's and the Chart's status change: UPD (Canada: not for a lab) → `Appointments.UpdateProcDescriptionForAppt` (description,
signal) → discount log (`TreatPlanDiscountEdit`:
`Discount created or changed from Proc Edit window for procedure: <code>  Dated: <date>  With a Fee of: <fee c>.  Changed the discount value from <c> to <c>`) → status TP: the
active plan's `treatplanattach.Priority` for it = `Priority` → became C: ENC, ORTHO complete, log L1; else new and C: L1; else was C, EO or EC and not new: status changed →
`ProcCompleteStatusEdit`: `<code> (<old>),  changed from <old> to <new>`, then `ProcExistingEdit` (EO, EC) or `ProcCompleteEdit` (C):
`<code> (<old>), [Teeth: <teeth>, ]Fee: <F>, <description>. [Provider was changed from <abbr> to <abbr>.]` and, for C, a line for each of code with fees, `ProcDate`, `Surf`,
`ToothNum`, `ToothRange` that changed (`SecurityLogs.AppendProcCompleteEditSecurityLog`, BLL/SecurityLogs.cs:389) → EXT → Canada: the labs follow (3.7).

**L1**, `LogProcComplCreate` (4745), `ProcComplCreate`: `<code>, [Teeth: <teeth>, ]Fee: <F>, <description>`.

**EST**: `ComputeEstimates`, today `recomputeClaimEstimates`, saved after the procedure (section 5.2).

**RC**: `Recalls.Synch` (`synchRecalls`, served).

### 3.5 Every path that writes a procedure

Perm: the permission and the date it is checked at. "L" columns give the log. Signals: `BL` = `BillingList`, `Appt` = the appointment's own.

| # | Path (window, button) | Code | Chain, in order |
|---|---|---|---|
| W1 | Chart: a typed code, a quick button, a procedure button, Add (complete entry) | MOD/ControlChart.cs:1865, 8707, 8883 → `AddQuick` 8538 → `AddProcHelper` 8364 → MULTI/ChartModules.cs:2180 | status C: `AllowSettingProcsComplete`, `ProcComplCreate` at the entry date; DFV 1 → per procedure 3.5.1; after all: multi-visit groups for a button with `IsMultiVisit` (3.5.2); client: `ProcedureComplete` automation; signal BL |
| W2 | Chart: an entry with a tooth, surface or area missing | `AddProcedure` 8316 | as W1 with status D and no plan attached, then Edit Procedure as new (W5); OK: attached to the plans selected in the Chart, if any (3.5.1 step 6; else the audit does it), ENC, sales tax, RC, L1; Cancel: DEL |
| W3 | Treatment Plan: Add Procedures | BLL/ProcAddHelper.cs:406 | every line checked first (messages 67 to 312); active plan made if none; DFV 1; per procedure 3.5.1 as TP; log `ProcEdit`: `<code>[, tooth n][, teeth list][, surf], <fee c>, treatment planned from the Treatment Plan module.` |
| W4 | Dictation: exam items | Speech/Charting/ObservationSaver.cs:83 | refuses without a visible provider; an item whose chart mark changed is skipped with a message; missing tooth: `toothinitial`; a finding or planned treatment: 3.5.1 with the speaker as provider and the words as note (not for C or TP); treatment done: W8 with the speaker as provider; log `ProcEdit`: `<place>, <code>, <status>, entered from dictation.`; BL |
| W5 | Edit Procedure, Save | FRM/FormProcEdit.cs:2439 and 2831 | section 4.1 |
| W6 | Edit Procedure, Set Complete | 1794 | section 4.1, status C, date the appointment's (or now), `SiteNum` the patient's |
| W7 | Edit All Procedures, Save | FRM/FormProcEditAll.cs:353 | section 4.2 |
| W8 | Chart: right-click Set Complete, Set EO, Set EC (one or several) | MULTI/ProcStatusChange.cs:205 | 3.5.3 |
| W9 | Appointments module: Complete | MOD/ControlAppt.cs:1007 → BLL/Appointments.cs:5292 | section 5.3 |
| W10 | Chart: Set Complete on an appointment row | MOD/ControlChart.cs:1273 | section 5.3 |
| W11 | Edit Appointment, Save (and Pin; and the eCW Complete button) | FRM/FormApptEdit.cs:2334 → `ApptSaveHelper` BLL/Appointments.cs:3493 | section 4.6 (M-D's save, with this area's part) |
| W12 | Edit Appointment: Quick Add list | MULTI/ApptEdit.cs:41 | DFV 1 at the appointment's date; per code (`D0220#7` = code and tooth; an unknown code or tooth is skipped): `ConstructProcedureForAppt` (3.5.4), INS, EST |
| W13 | Edit Appointment and Appointment Procedures: Add | FormApptEdit.cs:955, FormApptProcs.cs:114 | constructed, INS as D, saved TP, EST, Edit Procedure as new; Cancel: DEL. FormApptProcs: provider the patient's (secondary for a hygiene code) |
| W14 | Edit Appointment: Delete (procedures) | FormApptEdit.cs:760 | 3.5.5 |
| W15 | Edit Appointment: a row opened in Edit Procedure | 1095 | W5, then `AptNum` put back to this appointment by UPD (UPD step 1 had taken it off) |
| W16 | Appointment type chosen (Edit Appointment); automation Set Appointment Type | BLL/Appointments.cs:5119; BLL/Automations.cs:253 | codes of the type not already there: constructed, INS, EST; DFV 1; automation then `UpdateAptNums` (SQL, no date or provider change) |
| W17 | Recall appointment made | BLL/Appointments.cs:3137 | appointment inserted (unscheduled); per code: TP, provider the patient's primary (0 if none), fee, INS, EST; description |
| W18 | Per visit procedures (`PerVisitPatAmountProcCode`, `PerVisitInsAmountProcCode`) | 4101 | when an appointment becomes Scheduled or Complete and the primary plan has amounts: INS with the plan's amount as fee, EST, log `ProcEdit`: `<code> treatment planned via per visit automation.`; appointment complete: **all** its procedures are completed (3.6 SCA, `removeCompletedProcs` true), sales tax; description |
| W19 | Appointment dragged, moved, resized provider; pinboard; planned appointment scheduled | MOD/ControlAppt.cs:466, 1819; UI/Appt/PinBoard.cs:343; BLL/Appointments.cs:4537 → `SetProvidersInAppointment` 1913 | 3.5.6 |
| W20 | Planned appointment scheduled | BLL/Appointments.cs:4645 | `AptNum` = the new appointment for the plan's procedures on none (SQL 1721), W18 |
| W21 | Appointment deleted (one, several) | 3730, 3801 | DFV 3 when `IsNewPatient`; TP procedures with a date before 1880: `ProcDate` today; `PlannedAptNum` or `AptNum` = 0 |
| W22 | Break Appointment (missed, cancelled) | LOG/AppointmentL.cs:61 | section 4.7 |
| W23 | Treatment Plan: Update Fees | MOD/ControlTreat.cs:2158 | per TP or TPi procedure of the plan (Canada: not labs): `GetProcFee`, EST, `DiscountPlanAmt`, UPD when a value changed. No permission, no log |
| W24 | Treatment Plan: Discount | FRM/FormTreatPlanDiscount.cs:28 | procedures of an orthodontic case are skipped with `Procedures attached to ortho cases cannot have discounts. Procedures skipped: <n>`; `Discount` = fee × percent; UPD. Log `TreatPlanDiscountEdit`: `Discount created or changed from Treat Plan module for procedure: <code>  Dated: <date>  With a Fee of: <c>.  Attributed a <n> percent discount, changing the discount value from <c> to <c>`. The permission is not checked |
| W25 | Treatment Plan: Delete procedures | BLL/TreatPlanProcDelete.cs:118 | 3.5.5 |
| W26 | Treatment plan made active, edited, audited | BLL/TreatPlans.cs:336, 526 | M-E: UPD (status TP or TPi, priority, `DiscountPlanAmt`), SQL 2063 and 2071, MV. **Runs every time the Chart or Treatment Plan module opens a patient** |
| W27 | Auto code suggestion accepted (Chart entry, Edit Procedure, Treatment Plan) | BLL/AutoCodes.cs:159 | the new code and (C, TP, TPi, Cn) its fee, UPD, EST, RC; EO or EC: log `ProcExistingEdit`: `<code> (<status>), [Teeth: , ]Fee: <F>, <description>`; C: no log (section 9, 8: the API logs it) |
| W28 | Account module: quick procedure | MOD/ControlAccount.cs:4271 | INS as D (date now, fee looked up, no dx), ORTHO complete and link with UPD, then Edit Procedure silently (`isQuickAdd`: no permission checks, no automation or tax inside); failed: DEL; then automation and sales tax by the caller. `AccountProcsQuickAdd` is checked, and logged once per click (MOD/ControlAccount.cs:1831, 1857, 2257, 2888): `The following procedures were added via the Quick Charge button from the Account module: <codes>` |
| W29 | Account module: sales tax procedure | MOD/ControlAccount.SalesTax.cs:40 | W28 with the tax as fee, no orthodontic link; `ProcComplCreate` today; log `AccountProcsQuickAdd` (`SalesTaxProcs.GetAuditNote`); BL |
| W30 | Repeating charge: Manual | FRM/FormRepeatChargeEdit.cs:226 → BLL/RepeatCharges.cs:538 | `ProcComplCreate` today with code and fee; DFV 1; INS as C (no estimate, no L1, no GN, no tax); unearned allocated; RC; BL |
| W31 | Ortho Auto Claims | FRM/FormOrthoAutoClaims.cs:167 | C, fee 0, INS, EST (one plan, `isForOrtho`), claim. Already `createClaimsFromProcedures`' neighbour in the service (`claims/create/ortho_auto.rs`); log `ProcComplCreate`: `Automatic ortho procedure and claim generated for <date>` |
| W32 | Insurance history (Edit Insurance History, plan window) | BLL/InsHistCategories.cs:362, InsHistDates.cs | EO made, moved or deleted with its InsHist row; RC; logs `ProcExistingEdit` and `ProcDelete` with `Insurance History, <category>: ...` |
| W33 | Income Transfer Manager's dummy procedure | BLL/ClaimProcs.cs:604 | code `ClaimPayAsTotalFix` made if missing (log `Setup`: `Income Transfer Manager automatically added Procedure Code: <code>`), INS as C with fee 0, L1-like log. Claims area, served |
| W34 | Edit Claim: place of service; prosthesis | MULTI/ClaimEdit.cs:54, FormClaimEdit.ClaimsMove.cs:100; FormClaimEdit.cs:2652 | UPD per procedure of `PlaceService`; of `Prosthesis` and `DateOriginalProsth` with log `ClaimEdit`: `Edit Claim set the procedure's Prosthesis Replacement (<code>): <value> <date>` |
| W35 | Invoice made (Account) | MOD/ControlAccount.cs:1440, 1472 | `StatementNum`; statements area, served |
| W36 | Screening | BLL/Screens.cs:215, 341, 350 | `CreateProcForPatNum` (2434): C or TP with fee, INS, EST; an existing TP sealant completed by UPD, ENC, EST, GN and sales tax; logs `ProcEdit` (planned) and `ProcComplCreate` (completed) |
| W37 | HL7 inbound DFT/ORM (`PR1`) | OpenPmsDentalBusiness/HL7/MessageParser.cs:1837 | DFV 1, INS, C: ENC, ORTHO complete, `ProcComplCreate` (source HL7); EXT; EST with empty plans; `oidexternal`. No GN, RC, L1 or appointment |
| W38 | Radiology orders approved | FRM/FormRadOrderList.cs:126, 134 | `IsCpoe` = 1 (SQL). Window needs `FamilyModule` / `ChartModule` only for its other buttons; no log |
| W39 | Procedure Lock Tool | FRM/FormProcLockTool.cs:43 | section 3.8 |
| W40 | Canada: attach, detach a lab fee (Chart) | MOD/ControlChart.cs:1047, 1084 | UPD of `ProcNumLab`; refused on a claim: `Cannot attach a lab fee to a procedure already on a claim.`, `Cannot detach a lab procedure already on a claim.`; then EST of the parent unless on a claim |
| W41 | Notes: Progress Notes row, Sign Note, Append, group notes, on arrival | sections 3.9, 3.10, 4.4 | |

#### 3.5.1 Chart entry, one procedure (`ChartModules.AddProcHelper`)

1. Refused before: hidden category `Cannot add procedure because it is in a hidden category: <code>`; C in the future without `FutureTransDatesAllowed`:
   `Completed procedures cannot be set for future dates.` (today the date box refuses first: `Procedure cannot be set for future date.`; the helper's own check reads an empty
   date and never fires, so **the API must make it on `DateTP`**).
2. `ProcDate` = the entry date (not for EO, whose date stays empty); `Priority`, `Dx`, `Prognosis` as sent; provider: the code's default; else today's first appointment that is
   not planned (hygienist for a hygiene code, when set and not hidden), else the patient's primary (hidden: the clinic's or practice's default); a dictated item's speaker
   overrides all. `ClinicNum`: the patient's, or that appointment's.
3. R, EO, EC: fee 0 and the note; else `MedicalCode` and `GetProcFee` (848). C: `ProcComplCreate` at `ProcDate` with code and fee, else nothing is added.
4. `BaseUnits`, `SiteNum` (patient), `RevCode`, diagnosis codes from the code (else `ICD9DefaultForNewProcs`), `PlaceService` (clinic's, else `DefaultProcedurePlaceService`),
   `IsCpoe` for a CPOE user. `ToothNum` is stored empty for every area but Tooth and Surf.
5. INS (`skipDiscountPlanAdjustment` when it will link), ORTHO link with its own UPD (`isProcLinkedToOrthoCase` true).
6. TP: made on the plans (`AttachProcToTPs`, 2041): no active plan → one is made (`Active Treatment Plan`, note `TreatmentPlanNote`, type by discount plan); a `treatplanattach`
   on each selected plan (else the active one); all of them inactive → TPi by UPD.
7. C: GN. EXT. EST: `isInitialEntry`, history, and the TP procedures before it as the loop.
8. C: ORTHO complete; then the auto code question (W27); then ENC and sales tax; C, EC, EO: RC (not with eCW tight or full); C: L1 (`Teeth` = the chart's selected teeth); client:
   the preauthorization reminder.

#### 3.5.2 Multi-visit groups made by a procedure button

After all are added: read again, not D. With auto codes in the button: one group of all. Else a group per tooth (without a range), then one of those with no tooth. A "group"
needs 2 (`CreateGroup`, 3.9).

#### 3.5.3 Status change from the Chart (`ProcStatusChange`)

`CanChange` per procedure, first refusal stops all (messages are `ControlChart`'s): C without `AllowSettingProcsComplete`:
`Only single appointments and tasks may be set complete. If you want to be able to set procedures complete, you must turn on that option in Setup | Preferences | Chart - General | Procedures.`;
group note: `Only procedures, single appointments, or single tasks may be set complete.`; hidden: `Procedure is in a hidden category: <code>`; gone:
`Procedure has been deleted.`; `Locked procedures cannot be edited.`; `Procedure's status already is <status>`; appointment in the future:
`Not allowed because a procedure is attached to a future appointment with a date of <date>`; from C, EO, EC: `CheckPermissionsAndGlobalLockDate` (3.8); from C: question
`adjustments_deleted` `This procedure has adjustments attached to it. Changing the status from completed will delete any adjustments for the procedure. Continue?`, payments:
`Not allowed to modify the status of a procedure that has payments attached to it. Detach payments from the procedure first.` (only when the splits' sum is not 0), claim:
`This is a completed procedure that is attached to a claim.  You must remove the procedure from the claim or delete the claim before editing the status.`, orthodontic case:
`Cannot change the status of completed procedures that are linked to an ortho cases. Detach the procedure from the ortho case first.`; to C: `ProcComplCreate` at the
appointment's date (else the entry date) with code and fee, and `Completed procedures cannot be set for future dates.`

`Change`, per procedure not already in the status: to C: `DateEntryC` now, empty diagnosis filled with `IcdVersion` = `DxIcdVersion`, on an
appointment that exists: its clinic, `ProcDate` and place, else the entry date and the patient's clinic's place; date before 1880: now; to C: DFV 2 by that date (not D9986, D9987); `SiteNum`; to EC or EO: `DiagnosticCode` emptied;
CPOE; the dictating provider; ORTHO link; **FPEU**; EST (history, the TP procedures before it as the loop). After all: RC; to C: GN, client automation, sales tax.

#### 3.5.4 `ConstructProcedureForAppt` (4800)

TP, `ProcDate` and `DateTP` today, provider: the code's default, else the appointment's hygienist for a hygiene code when it has one, else its provider; clinic the appointment's;
`MedicalCode`, `GetProcFee`, units, `SiteNum`, `RevCode`, diagnosis, place, CPOE. No note.

#### 3.5.5 Deletes: what is checked beside `ValidateDelete`

| Path | Checks, in order; message | Log |
|---|---|---|
| Edit Procedure, Delete (FormProcEdit.cs:2342 → `DeleteProcedure` 5775) | not C, EO, EC: `ProcDelete` at `DateEntryC`; C, EO, EC: `ProcCompleteEdit` or `ProcExistingEdit` with code and fee (and the button needs `ProcCompleteStatusEdit`); confirm; last of a preauth: `Not allowed to delete the last procedure from a preauthorization. The entire preauthorization would have to be deleted.`; orthodontic: `Not allowed to delete a procedure that is linked to an ortho case. Detach the procedure from the ortho case or delete the ortho case first.`; `ApptsRequireProc`: `Not allowed to delete the last procedure from an appointment.`; the appointment type's required codes (`CheckRequiredProcForApptType`, BLL/Appointments.cs:5548); DEL; RC | `ProcDelete`: `<code> (<status>), <fee c>`; C: `ProcCompleteStatusEdit`, EO and EC: `ProcExistingEdit`, with `, Deleted`. BL |
| Edit Procedure, Invalidate (locked) 2229 | `ProcCompleteStatusEdit` (EO, EC: `ProcExistingEdit`) at the date; on a claim: `This procedure is attached to a claim and cannot be invalidated without first deleting the claim.`; DEL with `hideGraphics` | same permission: `Invalidated: <code> (<status>), <date>, <fee c>, Deleted` |
| Chart, Delete 8565 | required codes, then `At least one procedure must be attached to the appointment.` refuse all; per row skipped and counted: C, EC, EO or locked `Not allowed to delete completed procedures from here.`; ortho `Not allowed to delete procedures that are linked to ortho cases. Detach the procedure or delete the ortho case first.`; `ProcDelete` at `DateEntryC` (TP, TPi; else `ProcDate`) `Not allowed to delete procedures due to security.`; all of a preauth's procedures selected (skipped silently); `Not allowed to delete TP procedures with payments attached.`; DEL; parent's EST for a lab; RC once | `ProcDelete`: `<code> (<status>), <fee c>` |
| Treatment Plan, Delete (TreatPlanProcDelete.cs:45, 118) | the same rules (locked or not TP or TPi: not here); refusals returned with their reason | `ProcDelete`, same text |
| Edit Appointment, Delete 760 | `ApptsRequireProc` and another appointment would be emptied: `One or more selected procedures are attached to another appointment.`; required codes; empty planned appointments: `Deleting selected procedures will leave empty planned appointment(s), resulting in deletion.\r\nContinue?` with `AppointmentDelete`; else `Permanently delete all selected procedure(s)?`; skipped with counts: `ProcCompleteStatusEdit`, `ProcDelete`, ortho, last of a preauth; empty planned appointments deleted; DEL (the first refusal stops the rest) | C: `ProcCompleteStatusEdit`, EO and EC: `ProcExistingEdit` with `, Deleted`; else `ProcDelete` |
| Cancel of a new procedure (W2, W13, W22, W28) | none: DEL (forced in W1's and W3's auto code refusal) | none |
| Group note: Delete, Invalidate, Cancel of a new one | 3.10 | |

#### 3.5.6 An appointment's provider, date or clinic changed (`SetProvidersInAppointment` 1913, `UpdateProcsInApptHelper` 2079)

Per procedure of the appointment; one that is C, EO or EC without `ProcCompleteEdit` (`ProcExistingEdit`) at its date is left alone: not C → provider (3.5.4's rule); `ClinicNum`
= the appointment's; TP with an appointment date, and the appointment not planned (or planned and the procedure on no other): `ProcDate`. A linked banding still TP:
`UpdateDatesByLinkedProc`. **Fees** only when a provider changed and `ProcFeeUpdatePrompt` says so (2910): 0 never; 1 always; 2 when the patient portion changes, question
`The procedure's newly selected provider will change the fee.  Would you like to update the procedure's fee to the newly selected provider's fee?`; 3 when the fee changes,
`Would you like to update procedure fee amounts to the newly selected provider's fees?`; then `GetProcFee` (a procedure completed before today keeps its fee), not for one linked
to an orthodontic case in Edit Appointment. Written: `SetProvidersInAppointment` by `Crud.Sync` of changed columns (no UPD chain; statuses do not change here),
`UpdateProcsInApptHelper` by UPD. Then `updateSecondaryClaimFees`. **Estimates are not recomputed**, and nothing is logged for the procedures.

### 3.6 Completing an appointment's procedures (`SetCompleteInAppt` 4772, `SetCompleteInApptInList` 4396): **SCA**

Procedures: every one with that `AptNum`, any status but D; with `removeCompletedProcs` only those not C. None: nothing. The newest note, user and signature are read onto each.
Read once before the loop: the patient's claim procedures, benefits, the **history as of the appointment's date**, an empty loop list, the active orthodontic case. Per procedure:

1. EXT (always, before anything is saved).
2. Status C. Was not C: `ProcDate` = the appointment's date (before 1880: today), `DateEntryC` now, an empty diagnosis filled from the code and `IcdVersion` = `DxIcdVersion`.
3. All, also those already C: `ClinicNum` the appointment's, `SiteNum` the patient's, `PlaceService` the clinic's, `ProvNum` by 3.5.4's rule. CPOE user: `IsCpoe` 1.
4. ORTHO link (sets fee and units). 5. ORTHO complete. 6. Canada: the labs completed (3.7).
7. UPD with `isProcLinkedToOrthoCase` (Canada: not for a lab, step 6 did it).
8. EST for it: history as of the appointment's date, the procedures before it in this loop as the loop list, and afterwards the provider on all its claim procedures not on a
   claim (`SetProvForProc`).
9. Was not C: its provider goes on the list for encounters.

After the loop: GN for those that became C; ENC per distinct provider at the appointment's date; RC. Then the logs: L1 for each that became C; for each already C:
`ProcCompleteEdit` (FKey the procedure): `Completed procedure <code> edited by setting appointment complete.[ Provider was changed from <abbr> to <abbr>.]`. DFV is not run.
Discounts, discount plan, prepayments, payment plans, multi-visit, inventory: all inside UPD.

`removeCompletedProcs` (LOG/ProcedureL.cs:81): asked before. No C procedure: false. All C ones already have the provider 3.5.4 gives: true. Otherwise, in order, each ending in
true (left alone): `ProcProvChangesClaimProcWithClaim` and one is on a Received, Supplemental or CapClaim row:
`The appointment provider does not match the provider on at least one procedure that is attached to a claim.\r\nThe provider on the procedure(s) cannot be changed.`; payments:
`The appointment provider does not match the provider on at least one completed procedure.\r\nThe procedure provider cannot be changed to match the appointment provider because the paysplit provider would no longer match.  Any change to the provider on the completed procedure(s) or paysplit(s) will have to be made manually.`;
global lock: silently; `ProcCompleteEdit`:
`The appointment provider does not match the provider on at least one completed procedure.\r\nNot authorized for: <permission>\r\nAny change to the provider on the completed procedure(s) will have to be made manually.`;
question
`The appointment provider does not match the provider on at least one completed procedure.\r\nChange the provider on the completed procedure(s) to match the provider on the appointment?`:
Yes → false.

### 3.7 Canada

Only with the workstation's culture ending in CA. The API needs a practice setting for it (it has no culture); until it is served, a Canadian practice cannot use the area. Labs
are procedures with `ProcNumLab`: completing the parent completes its labs with its appointment, type codes, clinic, dates, place, site and user (1959); completing a lab
completes the parent and its other labs; any other status is copied the same way (2007). Edit Procedure's two lab fees (5526): 0 → `TryDeleteLab` (2253: DEL, refused → fee 0 by
UPD); a value → the existing lab's fee, else a new lab with code 99111, made if missing (`+L Commercial Laboratory Procedures`, `Lab Fee`, category
`Adjunctive General Services`). A lab's estimates are the parent's.

### 3.8 The other SQL and small writers of `procedurelog`

| Writer | What | Caller | Perm, log, signal |
|---|---|---|---|
| `Lock` 2035 | `IsLocked` = 1 for C procedures and group notes between two dates | Procedure Lock Tool | `Setup`; over 7 days `SecurityAdmin`: `Admin permission is required for date spans greater than 7 days.`; `Date 1 cannot be greater than Date 2.`; log `Setup` or `SecurityAdmin`: `Proc Lock Tool <d1> - <d2>`; no signal |
| `UpdateCpoeForProcs` 1748 | `IsCpoe` | Radiology; **Edit Procedure's close, also on Cancel**, for a CPOE user | close logs `ProcEdit`: `<code>, <fee c>, automatically flagged as CPOE.` |
| `SetNoBillInsFromUser`, `ClearNoBillInsForBilledClaimProc`, `UpdateNoBillIns` (Procedures.NoBillIns.cs:72, 89, 105) | `NoBillIns` | Edit Procedure's Do Not Bill to Ins; a claim procedure set to bill | `InsWriteOffEdit` at `DateEntryC`; log `ProcCompleteEditMisc` (C, EC, EO) or `ProcEdit`, FKey: `<code> <date>: Do Not Bill to Ins changed from <checked, unchecked, mixed> to <...>[ (cleared because a claimproc was set to bill insurance)]` |
| `UpdateDiscountPlanAmts` 2153 | `DiscountPlanAmt` of TP procedures | discount plan subscription added, changed, dropped (BLL/DiscountPlanSubs.cs:108, FeeScheds.cs:412) | M-F's saves; none |
| `GlobalUpdateFees` 2965 | fees of all TP and TPi procedures of a clinic to the current schedules (3066 to 3180; not `GetProcFee`: its own order of schedules) | Fee Tools, Update Fees | no estimates; ends `Treatment planned procedure fees changed: <n>`; becomes a job |
| `SetTPActive` 2058 | TP ↔ TPi by plan | M-E | |
| `Clinics.Delete` (BLL/Clinics.cs:411) | `ClinicNum` 0 on D procedures, then refuses if others use it | M-K | |
| `Defs.MergeBillingTypeDefNums` (BLL/Defs.cs:622, 626) | `BillingTypeOne`, `BillingTypeTwo` | M-A | |
| `Statements.DeleteAll` (BLL/Statements.cs:518) | `StatementNum` 0 | statements, served | |
| `Providers.Merge` (BLL/Providers.cs:942) | `procedurelog.ProvNum`, `ProvOrderOverride`, `procedurecode.ProvNumDefault`, `proccodenote.ProvNum`, `orthocase.ProvNum` | M-K; the rough count missed it (table names in a list) | |
| `mergePatients` (BLL/Patients.cs:96) | `orthocase`, `procedurelog`, `procnote` `PatNum`; `procmultivisit.PatNum` is commented out in the list | served | |

**`CheckPermissionsAndGlobalLockDate`** (5139), used by W5, W8 for a procedure that was C, EO or EC: status changes → `ProcCompleteStatusEdit` (EO, EC: `ProcExistingEdit`) at the
old date; stays in C, EO, EC with another status → also at the new date: from C `ProcCompleteStatusEdit`, to C `ProcComplCreate`, else `ProcExistingEdit`; date, fee or code
changed → `ProcCompleteEdit` (`ProcExistingEdit`) at the new date with code and fee. **The date** (2686): `ProcDate` for C, R, Cn; `DateEntryC` for EO, EC, TP, TPi. **The checks
themselves** (MULTI/Security.cs:186): the permission; the global lock (`SecurityLockDate`, `SecurityLockDays`; `ProcComplCreate`, `ProcCompleteEdit`, `ProcCompleteStatusEdit`;
not for a `SecurityAdmin` unless `SecurityLockIncludesAdmin`; not for a code with `BypassIfZero` and a fee of 0): `Locked by Administrator before <date>` or `... <n> days.`; the
group's date limit: `Not authorized for\r\n<permission>\r\nDate limitation`; a date before 1880 passes when there is no limit.

### 3.9 Procedure notes and multi-visit groups

**A note typed in the Chart's Progress Notes row**, a dictated note, `ProcNoteEditing.Save` (BLL/ProcNoteEditing.cs:346). The procedure is read again; then, first that applies:
gone: `The procedure was deleted by another user.`; same text (line breaks aside): nothing to save; may not edit (below); 50 consecutive blank lines:
`The notes contain 50 or more consecutive blank lines. Probably unintentional and must be fixed.`; a newer note than the one opened (unless `ProcNoteConcurrencyMerge` is on): the
merge window. Then the user becomes the note's, both signatures are cleared, UPD writes one `procnote` row. A group note whose second signature was cleared: `ProcEdit` log as in
3.10.

| May edit (order) | Refusal |
|---|---|
| audit mode; status not TP, TPi, C, EC, EO, R, Cn | `Audit mode: notes are read-only.`; `This procedure's note is not edited here.` |
| locked | `Locked: use Append... to add to the note.` |
| neither `ProcedureNoteFull` nor `ProcedureNoteUser` | `You need the Procedure Note (full or user) permission to edit notes.` |
| only `ProcedureNoteUser`, the note is another's and signed | `Signed by another user: you may edit only your own or unsigned notes.` |
| C without `ProcCompleteNote`, EO or EC without `ProcExistingEdit`, at `GetDateForPermCheck` | `You need the completed procedure note permission for this procedure's date.` |

The window asks first when a signature of someone else goes: `Saving this note removes another user's signature from it. Continue?`, and afterwards alerts each such signer who
subscribes to `SignatureCleared` (an `alertitem`, low, MarkAsRead and Delete: `Procedure Note Changed for PatNum: <n> Date: <date> Procedure Code: <code>`; a group note:
`Group Note Changed for PatNum: <n> Provider: <abbr> Date: <date> Procedure Code: <code>`).

**Merge** (`ProcNoteMerges`): choices Keep Mine, Keep Theirs, Save Merged, Cancel; only Keep Theirs and Cancel when the user may not edit the newer note. Log per resolved merge,
under `ProcCompleteNote` (C, EC, EO) or `ProcEdit`, FKey: `<code> <date>: ` + `Procedure note merged with changes by <user>.`, `Procedure note saved over changes by <user>.` or
`Procedure note changes discarded; kept the note saved by <user>.` With `ProcNoteConcurrencyMerge` on, `SetNote` (5472) instead joins them without asking:
`<now>  <user>\r\n<new text>\r\n------------------------------------------------------\r\n<entry time>  <user>\r\n<their text>`.

**Sign Note** (`Sign`, 400): per procedure: `Notes can only be signed by providers.`; `The note has unsaved changes in its row: save them first.`; the refusals above;
`Already signed.`; `The note is empty.`; with `ProcNoteSigsBlockedAutoNoteIncomplete` and a prompt left:
`Remaining auto note prompts must be completed to sign this note. Use Edit Auto Note to resume.`; UPD with the signer as user and the signature: a new row with the same text. No
log. **Append** to a locked note (FRM/FormProcNoteAppend.cs): text + `\r\n<date> <time> <user name>:  ` + the addition, the user, the signature; the first signer's alert when it
was signed: `Locked <Procedure or Group> Note Changed for PatNum: ...`; no log.

**Signature key** of a procedure's note: note + `UserNum`, `\r\n` as `\n` (5731); the signature is the drawn points encrypted with its MD5.

**Multi-visit groups.** `CreateGroup` (BLL/ProcMultiVisits.cs:112), Chart, right-click Group for Multi Visit, and procedure buttons. Refusals in the Chart:
`Some of the selected items are not procedures.\r\nSelect only procedures and try again.`; `Cannot create a multiple visit group with a group note.`;
`At least two procedures must be selected to create a multiple visit group.`;
`Some of the selected items belong to existing multiple visit groups.\r\nSelect only procedures which are not part of a multiple visit group and try again.\r\nConsider ungrouping an existing group before adding new procedures to the group if needed.`
Writes the first row, then sets its own number as its head, then the others; claims (`updateMultiVisitClaims`, `Grouped`); signal `ProcMultiVisits`. The claims only when the group is in process, never a
preauthorization. No permission, no log.
**Ungroup** (FRM/FormMultiVisitGroup.cs:60): the selected rows deleted (all of them when one would be left), `IsInProcess` of the rest when changed, signal, claims (`Ungrouped`,
every procedure shown). When the head is taken out its number stays the others' head: harmless, it only names the group.

### 3.10 Group notes

New (LOG/GroupNoteL.cs:28): procedures of any status that may be attached (`You may only attach a group note to procedures.`,
`You cannot attach a group note to another group note.`, `Locked procedures cannot be attached to a group note.`,
`Deleted or invalidated procedures cannot be attached to a group note.`, `Completed procedures cannot be set complete for days in the future.`), or none. INS: code `~GRP~`, EC,
date the latest of theirs (none: today), clinic theirs if one, else the current; provider theirs if one, else the user's, else the practice's; note: with
`ProcGroupNoteDoesAggregate` their notes joined, else the code's default note. One link each. It is written **before** the window opens; closing without Save: DEL and the links
deleted. After a kept aggregate: the attached, unsigned procedures' notes are emptied by UPD (`Kept`, 75). Making one checks no permission (`CanAddGroupNote`,
MOD/ControlChart.cs:5224); saving it does.

Save (FRM/FormProcGroup.cs:841). Permissions (`GroupNotes.GetSaveChecks`, BLL/GroupNotes.cs:145): "complete" = something C, EO or EC is attached, or nothing is. Date, provider or
attached procedures changed: `ProcCompleteEdit` (complete) or `ProcDelete`, as it was at its old date and as it will be at its new date; the date is `ProcDate` (complete) or
`DateEntryC`. Note or signature changed: `ProcCompleteNote` or `ProcDelete`. A note signed by another needs `GroupNoteEditSigned`. Messages: `Please enter a procedure date.`;
`Group notes cannot be dated in the future.` (new date, `FutureTransDatesAllowed` off); `Your signature is invalid. Please sign and click OK again.`;
`Signature 2 is invalid. Please sign it again, or clear it, and click OK again.`; the two signers must differ (`GroupNoteSignatures.GetSignersError`). Writes: the links
(`ProcGroupItems.SyncForGroup`: only what changed, so the kept links keep their numbers) → signature 1 and 2 → UPD → log `ProcEdit`, FKey:
`Group note <date>. Date changed from <d> to <d>. Provider changed from <a> to <a>. Procedures added: <code> (<status>, <date>), .... Procedures removed: ....` with the second
signature's part appended → merge logs. Lock (`ProcLockingIsAllowed`) = Save with `IsLocked` 1. **Signature key** (188): `ProcDate` and `DateEntryC` as short dates in the
workstation's culture, `UserNum`, the note, then **every `ProcGroupItemNum` in `ProcNum` order**. Key 2 adds the second user (`GroupNoteSignatures.GetSignatureKey2`).

Delete (895): `Delete this group note?`; DEL; its links deleted; log `ProcCompleteStatusEdit` (complete) or `ProcDelete`: `:~GRP~ (EC), <date>`. Invalidate (752): `ProcDelete` at
`DateEntryC` and `GroupNoteEditSigned`; DEL (its links stay and count nowhere); log `ProcDelete`: `Invalidated: ~GRP~, <date>`.

**On arrival** (`ArrivalGroupNotes.MakeIfArrived`, BLL/ArrivalGroupNotes.cs:63), when an appointment's `DateTimeArrived` gets a time and it is Scheduled or Complete
(BLL/Appointments.cs:3345 a confirmation change, 3703 Edit Appointment; **the service's `arriveAppointment` and `confirmAppointment` do not do it yet**): the auto notes whose
code lists take its procedures, in the procedures' order, each once; nothing when one of its procedures is in a group note already; into the visit's group note as GN picks it,
else a new one (provider the appointment's); the procedures that may be attached are linked. No log.

### 3.11 Procedure codes and their notes

| Writer | Caller | Perm | Log, signal | Validation and message |
|---|---|---|---|---|
| `ProcedureCodes.Insert` | New Procedure Code (FRM/FormProcCodeNew.cs:314) | `ProcCodeEdit`, else the buttons are hidden (FormProcCodes2.cs:83) | `Setup`: `Added Procedure Code: <code>`; `ProcCodes` when the list closes | `Code not allowed to be blank.`; `Codes can't be longer than <n> characters: <code>`; `Codes can't contain commas or hyphens: <code>` (also U+2011); `That code already exists.`; `Description not allowed to be blank.`; `Abbreviation not allowed to be blank.` |
| `ProcedureCodes.Update` (changed columns) | Edit Procedure Code (FormProcCodeEdit.cs:410) | `ProcCodeEdit` | only when something changed: `ProcCodeEdit`, FKey `CodeNum`, a line per field: `Code <code> <field> changed from '<old>' to  '<new>'` (two spaces; 26 fields, 479 to 504; the text is empty when only another field, such as the colour or paint type, changed); `ProcCodes` | `Invalid medical code.  It must refer to an existing procedure code entered separately`; `Invalid substitution code.  It must refer to an existing procedure code entered separately`; `Please fix data entry errors first.`; diagnostic codes (`ValidateDiagnosticCodes`) |
| `ProcCodeNotes.Insert`, `Update`, `Delete` | Edit Provider Note (FormProcCodeNoteEdit.cs) | the code window's | none; `ProcCodes` at close | `Please select a provider first.`; delete asks `Delete?` |
| `TcodesClear` (807) | Procedure Code Tools (FormProcTools.cs:291); New Code's Delete T Codes | `SecurityAdmin` and `ProcCodeEdit` | deletes T codes in no procedure, auto code, button, recall trigger or type, benefit or CDT encounter, with their fees and notes; moves the rest to a hidden `Obsolete` category; hides `Never Used`; `DefEdit` lines; `ProcCodeEdit`: `T Codes deleted.`; `Defs`, `ProcCodes` | |
| `ImportProcCodes` (FormProcCodes2.cs:1182, an XML file) | Import | `DefEdit` | per code `ProcCodeEdit`: `Code<code> added from procedure code import.`; `Setup`: `Imported Procedure Codes`; `Defs`, `ProcCodes` | existing codes left; categories made by name |
| `ProcCodeImports.Apply` (643), `ProcCodesOther.Apply` (594) | Tools: CDT, CDA; Other Codes | `SecurityAdmin` and `ProcCodeEdit` | per code and one for the run; texts at ProcCodeImports.cs:656, 667, 688, 702 and ProcCodesOther.cs:627, 647 | the client parses the file and shows the plan; the API applies the plan and skips codes added meanwhile |
| code 99111, `~BAD~`, `ClaimPayAsTotalFix` | Canada labs; database maintenance; income transfers | none | the last logs `Setup` | |

A code is never deleted or renamed. `procedurecode.ProcTime` is stored in 5 minute steps.

### 3.12 Code groups

`CodeGroups.Sync` (whole list) from Code Groups' Save (FRM/FormCodeGroups.cs:177). `Setup`. In use on delete: benefits (`benefit.CodeGroupNum`, plans counted):
`This code group is used by benefits on <n> insurance plan(s) and can not be deleted.\r\nCheck Hidden instead to retire it.` (checked in the window; the API checks it again).
`Group Name is required.`; the ranges by `ProcCodeRanges.Normalize` (duplicates and spaces out, a range that runs backwards refused; codes need not exist); history:
`Perio Four Quadrants requires Show In History.`, `History Proc Code is required when Show In History is checked.`, `History Proc Code must be a single procedure code.`,
`History Proc Code is not a valid procedure code: <code>`; order: `Hidden CodeGroups cannot be ordered above visible codegroups.` Logs `Setup`: `Code group deleted: <name>`;
`Code group '<new name>' edited: ` + the changes joined by `; ` (`name from 'a' to 'b'`, `proc codes from 'a' to 'b'`, `hidden` or `unhidden`, `display options`,
`shown in history` or `removed from history`, `history proc code from 'a' to 'b'`, `perio four quadrants on` or `off`); `Code group added: <name> (<codes>)`. Signal `CodeGroups`.

`CodeGroupResets.Reset` (BLL/CodeGroupResets.cs:197), Tools: insert the defaults (`CodeGroupDefaults`, CDT or CDA) → move benefits to the matching new group → hide the unmatched
used ones, at the end of the order → delete the rest. With unmatched groups and no `doKeepUnmatched`: nothing is written
(`Code groups were changed by someone else. Nothing was reset. Please run the tool again.`). Log `ProcCodeEdit` (`GetLogText`, 286); signal `CodeGroups`. Writes `benefit` (M-F).

### 3.13 Orthodontic cases

**No permission, no log and no signal on any of them** (FRM/FormOrthoCase.cs; MOD/ControlAccount.cs:157, 215, 771). Only the payment plan button checks `PayPlanEdit`.

| Writer | Writes | Checks |
|---|---|---|
| Save, new (1005) | `orthocase` (active; `BandingDate` = the banding's `ProcDate` when it is on an appointment), `orthoschedule`, `orthoplanlink` (OrthoSchedule), the banding's `orthoproclink` unless a transfer, `orthoplanlink` (PatPayPlan) when a plan was made | 816: `Expected Debond Date cannot be earlier than Banding Date.`; `Sum of Patient Portion and insurance fees must equal Total Fee.`; `Sum of Banding, Debond, and All Visits amounts must equal the Total Fee.`; `Percent or amount per visit cannot exceed percent or amount for all visits.`; `Transfers cannot have a banding procedure.`; `Please fix data entry errors first.`; `Number of Visits cannot be zero if an amount is entered for All Visits.`; `All fields must be completed.` |
| Save, existing (961) | case, schedule; no debond linked: the expected debond date and `DebondDate` empty; the banding link deleted (now a transfer), added or pointed to another; then the links detached in the window deleted | the same |
| Close (935) | the same with case, schedule and schedule link inactive | the same |
| Delete (947), detaching the banding (772) | case, schedule, links to schedule, procedures and payment plan | `OrthoCases.Delete` 221: `Error: Failed to delete ortho case. Attempted to delete an ortho plan link for an ortho schedule that does not belong to the ortho case.` and three like it |
| Make Active (BLL/OrthoCases.cs:103) | this case, its schedule and link active, the patient's others inactive | afterwards, with a debond: `The activated Ortho Case has a completed debond procedure. This procedure must be detached before others can be added.` |
| Payment plan deleted (BLL/PayPlans.cs:645) | its `orthoplanlink` rows | M-J |

Add is disabled while the patient has an active case (MOD/ControlAccount.cs:3051, as read when the module filled, so two workstations can make two: the API refuses a second). No
estimate is recomputed by any of these saves: a detached or linked procedure keeps its rows until its next recompute. The program is right; the specification says otherwise
(5.4).

### 3.14 Database maintenance

`BLL/DatabaseMaintenances.cs`; each fix writes a `dbmlog` row per procedure or code with the text at the line; `Setup` opens the tool (MOD/FormOpenDental.cs:6132); no signal but
where named.

| Method | Fix |
|---|---|
| `AppointmentsNoPattern` 997 | `AptNum`, `PlannedAptNum` = 0 for appointments without a pattern (which it deletes) |
| `GroupNoteWithInvalidAptNum` 4760, `GroupNoteWithInvalidProcStatus` 4797 | `~GRP~`: `AptNum` 0; status EC |
| `ProcedurecodeCategoryNotSet` 8214, `ProcedurecodeFixDuplicateProcedureCodes` 8256, `ProcedurecodeInvalidPaintType` 8305, `ProcedurecodeInvalidProvNum` 8343 | first category; `-1`, `-2` added to duplicates; None; 0. The first signals `ProcCodes` |
| `ProcedurelogAttachedToApptWithProcStatusDeleted` 8376, `ProcedurelogAttachedToWrongApptDate` 8453, `ProcedurelogWithInvalidAptNum` 9332 | appointments detached; the last moves a wrong `PlannedAptNum` to an empty `AptNum` |
| `ProcedurelogBaseUnitsZero` 8499, `ProcedurelogUnitQtyZero` 9261 | `BaseUnits` 0 where the code's is 0; `UnitQty` 0 → 1 |
| `ProcedurelogCodeNumInvalid` 8557 | code `~BAD~`, made if missing (also run for one patient) |
| `ProcedurelogFixInvalidToothranges` 8760 | a known word that is the whole range (`LA`) becomes its teeth; digits without their comma are split only with one reading (`332`, not `112` or `189`; `Tooth.RepairRange`), two primary teeth (`AB`) too; the rest stays as it is stored and is counted as to be looked at |
| `ProcedurelogToothNums` 9000 | lower case raised, else tooth 1 |
| `ProcedurelogLabAttachedToDeletedProc` 8857 | Canada: `ProcNumLab` 0 |
| `ProcedurelogWithInvalidProvNum` 9297, `ProcedurelogWithInvalidClinicNum` 9391 | the practice's provider; 0 |
| `SpecialCharactersInNotes` 503, and the character check of `DatabaseMaintenances.InvalidCharsGdi.cs` | `procnote.Note` among others |

## 4. Saves

Each becomes the operation named. "A" numbers are the order of writes inside it; every check of the operation comes before A1.

### 4.1 Edit Procedure: `saveProcedure`

**Written while the window is open today**, not undone by Cancel: Do Not Bill to Ins (rows, `NoBillIns`, log, estimates; then the `DoNotBillInsuranceCheck` automation), Add
Estimate and the Claim Procedure window (claims area), referrals, adjustments (M-J), and the auto code accepted (W27). Of these, Do Not Bill to Ins goes into the
save; the others are windows of their own and stay operations of their own. The first visit date and an extraction's missing tooth are written by the save.

**The close is a second save today**: the estimates are recomputed in `FormClosing`, after the window's OK. That recompute goes into `saveProcedure`.

Checks, in the program's order (4862 to 5048; the window's own at FormProcEdit.cs:2373, 2439 and 2784). A window check that only reads what was typed stays in the window; the API
repeats those marked *.

| # | Condition | Message, or question code |
|---|---|---|
| V1 | dates, fee, discount not valid; no date (not EO) | `Please fix data entry errors first.`; `Please enter a date first.` * ; Canada `Please fix lab fees.` |
| V2 | signing with auto note prompts left, `ProcNoteSigsBlockedAutoNoteIncomplete` | `Remaining auto note prompts must be completed to sign this note. Use Edit Auto Note to resume.` * |
| V3 | 50 blank lines in the note | `The notes contain 50 or more consecutive blank lines. Probably unintentional and must be fixed.` * |
| V4 | times; quantity below 1; no provider | `Start time is invalid.`, `End time is invalid.`; `Qty not valid.  Typical value is 1.` * ; `You must select a provider first.` * |
| V5 | area Surf, Sextant, Arch, Tooth, Quad, range without its value | `Please fix tooth number or surfaces first.`, `Please fix sextant first.`, `Please fix arch first.`, `Please fix tooth number first.`, `Please select a quadrant.`, `Must pick at least 1 tooth` * |
| V6 | medical code not in the list | `Invalid medical code.  It must refer to an existing procedure code.` * |
| V7 | drug code without unit or quantity | question `drug_quantity`: `Drug quantity and unit are not entered.  Continue anyway?`; not a number: `Please fix drug qty first.` |
| V8 | to C with eCW tight or full | `Procedures cannot be set complete in this window.  Set the procedure complete by setting the appointment complete.` * |
| V9 | C with a future date, `FutureTransDatesAllowed` off | `Completed procedures cannot have future dates.` * |
| V10 | became C on an appointment after today | `Not allowed because procedure is attached to a future appointment with a date of <date>` * ; else the procedure's date becomes the appointment's (from 1880 on) |
| V11 | became C, or new and C (not quick add) | `ProcComplCreate` at that date (new: with code and fee) * |
| V12 | was C, EO or EC | `CheckPermissionsAndGlobalLockDate` (3.8) * |
| V13 | Canada: type code X with others; prosthesis without type code or date | `If type code 'none' is checked, no other type codes may be checked.`; questions `prosthesis_type_code` `At least one type code should be checked for prosthesis.  Continue anyway?`, `prosthesis_date` `Prosthesis date not entered. Continue anyway?` |
| V14 | provider changed, `ProcProvChangesClaimProcWithClaim`, a Received, Supplemental or CapClaim row | `The provider cannot be changed when this procedure is attached to a claim.` * |
| V15 | orthodontic link, was C and is not | `The status of a completed procedure that is attached to an ortho case cannot be changed. Detach the procedure from the ortho case or delete the ortho case first.` * |
| V16 | the code is gone | `The procedure code you were trying to chart appears not to exist any more. Please use the change button to select a new procedure code.` * |
| V17 | was C on a claim (not a preauth), status changed | 3.5.3's text; the window puts C back * |
| V18 | note, user or signature changed and a newer note exists | `409 note_merge` with the newer note (user, time, text, signed); the client shows the merge window and sends its choice * |
| V19 | the note's permissions (3.9), when the note changes | 3.9 * (today only the window locks the box) |
| V20 | TP or TPi, a typed fee that differs, no `ProcTPEditFee` | `Treatment planned fees cannot be changed without the permission <name>. The fee was restored to <F>.` * (the client says `IsFeeTyped`) |
| V21 | provider changed and splits have another | per split `PaymentEdit` at its payment's date; question `split_provider`: `The provider for the associated payment splits will be changed to match the provider on the procedure. Continue?` * |
| V22 | same for adjustments: `AdjustmentEdit` at `AdjDate` of every one; `RigorousAdjustments` EnforceFully | question `adjustment_provider`: `The provider for the associated adjustments will be changed to match the provider on the procedure. Continue?` * |
| V23 | was C and is not | question `adjustments_deleted`: `This procedure has adjustments attached to it. Changing the status from completed will delete any adjustments for the procedure. Continue?`; payments: `Not allowed to modify the status of a procedure that has payments attached to it. Detach payments from the procedure first.` * |
| V24 | became C, hidden category | `Procedure cannot be set complete because it is in a hidden category: <code>` * |
| V25 | provider changed, fee not: `ProcFeeUpdatePrompt` (3.5.6) | question `provider_fee` with 3.5.6's text; Yes: `GetProcFee` * |
| V26 | an auto code suggests another code (`AutoCodeItems.GetRecommendedCodeNum`), when not completed or with the edit permission | question `auto_code` with the code; `ProcEditRequireAutoCodes`: must be accepted or the window stays. Yes: W27 inside this save |

The controls also need: `ProcCompleteEdit` (code, provider, clinic, fee, priority, referral), `ProcCompleteStatusEdit` (status, delete), `ProcCompleteNote` (note, claim note),
`ProcCompleteEditMisc` (surfaces, dx, misc and medical tabs), all at `GetDateForPermCheck`; EO and EC: `ProcExistingEdit` for everything. Attached to a claim: code, date,
provider, fee, status only after Edit Anyway: `ClaimSentEdit` at the oldest claim's date and `PreAuthSentEdit` at the oldest preauth's when one is sent or received (5834).
Locked: only Append and Invalidate. An orthodontic procedure's fee, code and discount are fixed. **The API checks these by which fields changed.**

Writes:

- A1 estimates' own rows: provider, clinic and `ProcDate` on the procedure's claim procedures as `ProcFieldsToRows` does (not the date of a row on a claim whose group is
  complete). A2 the auto code (W27), when accepted: code and fee into the same row, its own log. A3 `paysplit.ProvNum`; the adjustments' `ProvNum`.
- A4 Canada: the two lab fees (3.7). A5 ORTHO link (`CreateOrUpdateOrthoProcLink`). A6 **FPEU** with `NoBillIns`, `IsLocked` and the note, signature and user in the row. A7
  became C: GN. A8 log `ProcTPEditFee`, FKey: `Fee for <code> changed from <F> to <F>` (a typed fee of a TP or TPi procedure that changed).
- A9 DFV 2 when it became C (not D9986, D9987). A10 EST, unless the procedure became attached to a claim, left it, or its rows are on other claims than those the client saw. A11
  the fee update of unsent secondary claims (in EST). A12 a lab: the parent's EST. A13 RC. A14 became C and not quick add: sales tax.
- A15 the no longer valid signers' alerts, the merge logs; `NoBillIns` changed: its log; a CPOE user: `IsCpoe` 1 and its log. Signal BL, the appointments'.
- Client afterwards: `DoNotBillInsuranceCheck` and `ProcedureComplete` automation, Materials used, attachments prompt.

A new procedure is made by its caller before the window opens (W2, W13), as status D. With the API: the caller asks for a preview (`previewClaimEstimates` takes an unsaved
procedure) and opens the window on an **unsaved** procedure; Save calls `createProcedures` with one entry and all of the window's fields; Cancel writes nothing. Until every
caller is changed, create then `saveProcedure` with `IsNew` true (old status D, so that UPD sees the status change), and `deleteProcedure` on Cancel, works the same as today.

### 4.2 Edit All Procedures: `updateProcedures`

Fields: date, provider, clinic, each blank for unchanged. Checks: `Locked procedures cannot be edited.`; the new date: `ProcCompleteEdit` (some C) at the oldest and the new date,
`ProcExistingEdit` (some EO, EC) at the oldest `DateEntryC` (FormProcEditAll.cs:62, 87 to 110); on a claim, the date only after Edit Anyway;
`Completed procedures cannot have future dates.`; question `appointment_date`, first mismatch only:
`Date does not match appointment date for a procedure dated: <date>\r\nContinue anyway?`; V14; provider changed: V25 for the whole list (fees looked up with the new provider at
the chosen clinic); TP and TPi fees need `ProcTPEditFee`, else they alone are left: `Fees of treatment planned procedures were not changed.\r\nRequires the permission <name>`.
Per procedure that changed: UPD → its claim procedures' provider and clinic → date changed: linked orthodontic dates, EST (`UseProcDateOnProc`). Then the secondary claims of the
others; RC; logs, one each for C (`ProcCompleteEdit`), EO and EC (`ProcExistingEdit`), others (`ProcEdit`), a line per procedure and field:
`Procedure code <code> <Proc Date, Provider or Clinic> changed from '<old>' to '<new>'`; TP fees `ProcTPEditFee`, a line each. **Unlike W5 the attached payment splits and
adjustments keep their provider, and the appointment's description is not rebuilt.** One operation instead of up to 3 calls per procedure.

### 4.3 Chart entry: `createProcedures`

One call per click: the entries already placed on teeth and areas, the status, date, priority, diagnosis, prognosis, plans, provider and note, and `MultiVisitGroups` (3.5.2, as
indexes). The auto code question is asked before anything is written: `409 question` `auto_code` for the entry, with the suggested code; the answer per entry. An entry with
something missing opens Edit Procedure unsaved (4.1).

### 4.4 Group notes: `saveProcedureGroupNote`

One operation for new and existing, Save and Lock: date, provider, clinic, members, note, `IsLocked`, the two signatures. Because the key holds the links' numbers, the client
cannot sign before the links exist. The service already seals a drawn signature with the program's key (`crates/core/src/tpsig.rs`, for treatment plans): the client sends the
**drawn points and the signer**, the API writes the links, builds the key as 3.10 does (short dates in the practice's culture, which must become a setting) and stores the
encrypted text, so existing signatures and the program's check stay valid. A signature from a pad driven by the 32-bit helper is encrypted on the device with the key: when links
or a new note are involved the client saves with `SignatureWait` true, gets the key text back, signs, and calls `signProcedureNotes`; if the pad's signature is then lost the note
stays unsigned, and the window says so as today. Order: checks → links → UPD or INS (`procnote` with signatures) → aggregate: the members' notes emptied → log → merge logs →
alerts. A new group note is no longer written before the window opens; Cancel writes nothing.

### 4.5 Notes: `saveProcedureNote`, `signProcedureNotes`

3.9 as one call each: `ProcNoteNumSeen` for the merge, `MergeChoice`, `ConfirmSignaturesCleared`. Append: `AppendNote` with the text; the server builds the header line with its
own time and the user's name.

### 4.6 Edit Appointment's save (M-D), this area's part

Order in `ApptSaveHelper` (BLL/Appointments.cs:3493): the appointment inserted or updated; planned appointment links; `ProcsAptNumHelper` (4664); `UpdateProcsInApptHelper`
(2079); W18; logs; HL7; `ArrivalGroupNotes`; then the client's automation, sales tax, Break Appointment, empty appointments deleted. `ProcsAptNumHelper`, per procedure in the
grid: unselected and on this appointment: detached; selected and not attached at the start: attached, and when it was on another appointment two logs `AppointmentEdit`
(`Procedure <abbr> moved from [planned ]appointment ... to ...`, 4689 to 4713) and that appointment's description rebuilt; UPD. `UpdateProcsInApptHelper`: appointment not
complete: 3.5.6; complete and a selected procedure is not: **SCA**, then the log (`AppointmentCompleteEdit` if it was complete, else `AppointmentEdit`):
`<date>, <procedures>, Procedures automatically set complete due to appt being set complete`. M-D's `saveAppointment` calls these three functions inside; nothing here needs its
own public operation once it exists. Its checks for completing are 5.3's C1 to C9.

### 4.7 Break Appointment (M-D's `breakAppointment`, specified, not served)

This area's part (LOG/AppointmentL.cs:119 to 192): the code D9986 or D9987; C, today, provider the code's default or the appointment's, clinic the appointment's; note
`Appt BROKEN for <procedures> <ddd date time>`; fee by `FeeScheds.GetFeeSched` (without the plan's schedule when the code is not billed to it), PPO not medical: the higher of it
and the provider's; else, `TpPrePayIsNonRefundable`, D9986 and prepayments on the appointment's procedures (`PrePayAllowedForTpProcs`): the sum of those splits. INS; EST; the
Broken Procedure window (FRM/FormProcBroken.cs:83): `Please fix data entry errors first.`, `Please enter a date first.`, `Completed procedures cannot be set for future dates.`,
`Please enter an amount.`, V14; UPD; log `ProcComplCreate`: `<code> (C), Fee: <c>, <description>`; Cancel: DEL. Then sales tax, the broken adjustment, commlog and prepayments
(M-J). In one operation the client asks the window's questions **first** (fee and note previewed by the API) and sends the answers; Cancel then breaks without a procedure, as
today.

## 5. Operations needed

### 5.1 Rules for all of them

- **One internal function each for INS, UPD, DEL, MV, ORTHO, GN, EXT, ENC, DFV, EST**, called by every operation of this and other areas (appointments, treatment plans, ledger,
  screening, HL7), never the public operations by each other.
- Checks first: all rows read, every permission, every refusal and every question before the first write. A question is `409` with `code` `question` (`common.yaml`,
  `question.code`, `question.text`), answered in the request's `Answers`; several questions are asked one after another in the order given above.
- A lock per patient while it writes (MySQL `GET_LOCK` or the service's own), the writes in the order above, `Idempotency-Key`: a repeat answers the first result.
- **After a failure half way** the operation can be sent again: each step looks at what is there (UPD's status, `supplyprocpending` if missing, links if missing, one encounter a
  day, an existing discount or tax adjustment, a transfer only while an unearned split is on the procedure). The row's status is written before its follow-ups except the
  adjustments, which UPD writes first: check for the adjustment of that type, amount and procedure before inserting, as the program does for `Discount` (add it for the discount
  plan's).
- `If-Match` on the procedure (the ETag must include `DateTStamp` and the newest `ProcNoteNum`); on the appointment for `completeAppointment`; lists carry an ETag per procedure
  (`{ProcNum, ETag}`): one stale one refuses all with 412 naming it. The program compares with **its own old copy** and writes only what the user changed, so the API must take
  **only the fields sent** and compare them with the row as it is now.
- Times: "today" and "now" are the practice's wall clock (the program uses the workstation's for dates and the database's for `DateEntryC` and appointment dates).
- Signals written as today until every area has moved: `BillingList` (W1, W2, W4 to W6, W9, W11, W28 to W30), `ProcMultiVisits`, `ProcCodes`, `CodeGroups`, `Defs`, and the
  appointment's own with each `Appointments.Update`. **There is no signal type for a changed procedure**: another workstation sees it at its next refresh. Events:
  `procedure.created`, `.updated`, `.completed`, `.deleted`, `appointment.updated`, `claimproc.updated`, `procnote.created`, `procgroupitem.*`, `procmultivisit.*`.
- The answer of every write of procedures: the procedures as stored with their ETag and newest note, their claim procedures, `ProcNumsCompleted` (the client opens Materials used
  and the attachments prompt and runs `ProcedureComplete`), `Warnings`.
- `SecUserNumEntry`, `UserNum` of notes and the logs' user: the signed-in user; `LogSource` as the program's.

### 5.2 Estimates inside the save

The estimate rule is the service's (`claims/recompute.rs`). Today the program calls `recomputeClaimEstimates` after its own save; inside the operations the same function runs
with the arguments each path passes. Omitted = the operation's default.

| Path | Procedures | `IsInitialEntry` | History, loop | Other |
|---|---|---|---|---|
| W1, W3, W4 chart entry | each as added | true | history today; loop: the patient's TP procedures before it in the program's list order | orthodontic objects; fees of the entry's codes |
| W2, W13 then W5 | the one | only for quick add | history today without its own rows, empty loop (`ExcludeOwnHistory`) | `ProcFeeOld` |
| W5, W6 Edit Procedure | the one; a lab: then its parent (no history) | quick add only | as above | `ProcFeeOld`; skipped when claims changed meanwhile |
| W7 Edit All | those whose date changed | false | history today, empty loop | `UseProcDateOnProc`, `ProcFeeOld`; the others: the secondary fee update alone |
| W8 status change | each | false | history, loop: TP procedures before it; linked to an orthodontic case: neither | read again for each |
| W9 to W11 SCA | each, in the appointment's order | false | history **as of the appointment's date**, loop: those completed before it | `ProvNum` on its rows afterwards; blue book |
| W12, W16 construct for an appointment | each | true | none | |
| W17 recall appointment | each | false | none, `IgnoreExistingClaimProcs` | |
| W18 per visit | each | true | none, `IgnoreExistingClaimProcs` | then SCA's when complete |
| W19 provider, date, clinic, fee | none | | | `updateSecondaryClaimFees` only |
| W22 broken | the one | false | none | |
| W23 Update Fees | each TP, TPi | false | none | the new fee saved first; blue book |
| W27 auto code | the one | true | none | |
| W30 repeating, manual | none | | | |
| W31 Ortho Auto Claims | none with the procedure: `createClaimsFromProcedures` makes it with the claim | true | none | `PlanNums` one, `IsForOrtho` |
| W32 insurance history | none: `saveInsuranceHistoryClaimProcs`' row | | | |
| W36 screening | each made; also for a TP completed | true | none | |
| W37 HL7 | the one | true | none | `PlanNums` empty: no row |
| W40 lab attached, detached | the parent | false | none | not when on a claim |
| W24, W25, W34, W35, W38, W39 | none | | | |

The tax estimate (`TaxAmt`) of a TP procedure is written by the recompute, as decided for claims. With these inside, `recomputeClaimEstimates` stays for plan, benefit, coverage
and fee changes (M-F) and for the program while it still saves a procedure itself.

### 5.3 `completeAppointment`

`POST /appointments/{AptNum}/Complete`. Specified, not served, and thinner than the program (5.4). For W9 and W10; W11 calls the same function from step 4.

**Request**: `ChangeCompletedProviders` (null, true, false), `Answers`. `DateTimeDismissed` of the specification goes: the program sets no such time here. `If-Match`: the
appointment.

**Checks, in order** (from ControlAppt.cs:1008 to 1061, ControlChart.cs:5316 to 5412 and FormApptEdit.cs:2357 to 2556):

| # | Check | Refusal |
|---|---|---|
| C1 | `AppointmentEdit` (W9; the Chart does not check it: keep W9's for both) | the permission's words |
| C2 | the appointment exists; PtNoteCompleted: nothing to do, answers as it is; the Chart refuses Complete `Already complete.` and Planned, UnschedList, PtNote `Not allowed for that status.`; the Appointments module completes a complete one again (3.6: new procedures on it, and providers) | 404; 409 |
| C3 | date after today and `ApptAllowFutureComplete` off | `Not allowed to set future appointments complete.` |
| C4 | a procedure's code in a hidden category | `Cannot complete appointment because the following procedures are in a hidden category: <codes>` |
| C5 | no procedures and `ApptAllowEmptyComplete` off (not a patient note) | `Appointments without procedures attached cannot be set complete.` |
| C6 | `ProcComplCreate` at the appointment's date: when some code may bypass the lock, per procedure with its code and fee; else once | the permission's words (3.8) |
| C7 | procedures, date after today, `FutureTransDatesAllowed` off | `Not allowed to set procedures complete with future dates.` |
| C8 | a provider past the end of their term (`Providers.CheckApptProvidersTermDates`) | its message |
| C9 | completed procedures with another provider: `removeCompletedProcs` as 3.6. Each reason that leaves them alone comes back in `Warnings`; else question `completed_provider`, answered by `ChangeCompletedProviders` | |

**Writes**:

1. A patient note (`PtNote`): status `PtNoteCompleted` with signal and history; log `AppointmentEdit`, FKey: `<date time>, Patient NOTE Set Complete`; answer. Nothing below.
2. `appointment`: status Complete, `InsPlan1` and `InsPlan2` = the plans of the patient's primary and secondary dental coverage now; callback alerts of the appointment deleted;
   signal; `histappointment` (Changed).
3. Per visit procedures (W18), when it was not complete: made, estimated and logged; the description rebuilt. They are completed by step 4 with the others (**not** in a pass of
   their own: that is bug 6).
4. **SCA** (3.6) over the appointment's procedures with `removeCompletedProcs`: steps 1 to 9 for each, then GN, ENC, the logs. The appointment's description is not rebuilt
   (nothing in it changes).
5. Log with FKey the appointment: `AppointmentCompleteEdit` when it was complete already, else `AppointmentEdit`: `<ProcDescript>, <AptDateTime>, Set Complete`.
6. Recalls once, with the scheduled dates (`Recalls.SynchScheduledApptFull`; SCA's own RC is the same call: run one, last).
7. Sales tax (3.4) for every procedure of the appointment, with the rows **as stored** (bug 7).
8. The family's aging, as `updateAccountAging` (only W9 does it today; for both).
9. Signal BL. `hiequeue`: a row for the patient when an HIE clinic is set up (`HieClinics.IsEnabled`).
10. Events `appointment.updated`, `procedure.completed` per procedure, `procedure.created` for the per visit ones and a group note.

**Answer**: the appointment, its procedures with notes and claim procedures, `ProcNumsCompleted`, `GroupNoteProcNums`, `Warnings`. **The client then**, as today: HL7 `SIU` S14
through its own message code and `hl7msg` until those move (it reads the enabled definition; not for eCW, which has its own button); automation `ApptComplete` when it was not
complete, then `ProcedureComplete` with the codes; the plugin hooks (the one inside the loop, `Procedures.SetCompleteInAppt_procLoop`, runs after the answer with the rows before
and after); Materials used and the attachments prompt per completed procedure; the module refreshed. **If it fails**: before step 2 nothing is written. After it, the appointment
is Complete with procedures still planned, which is what a crash leaves today; the same request (same key, or a new one) finishes it, since step 4 only takes what is not C, and
`If-Match` is waived when the appointment is Complete and has unfinished procedures.

### 5.4 The operations

S served, P part served, N specified and not served, M missing.

| Operation | State | Request, beyond the obvious | Permission | Notes |
|---|---|---|---|---|
| `createProcedures` `POST /procedurelogs/Batch` | M (`createProcedure` N takes one) | `PatNum`, `Source` (`Chart`, `TreatmentPlan`, `Dictation`, `Appointment`, `AppointmentType`, `Recall`, `Account`, `SalesTax`, `Screening`), `Entries[]` (code, tooth, surface, range, status, date, provider, clinic, fee, note, priority, dx, prognosis, `TreatPlanNums`, `AutoCodeAccepted`), `AptNum`, `MultiVisitGroups[][]` | C `ProcComplCreate`; EO, EC and TP: none beyond `ChartModule`, `TPModule` or the appointment's, as today | 4.3, W1 to W4, W12, W13, W16, W17, W28, W29, W36. `Source` picks the log's text and the arguments of 5.2 |
| `saveProcedure` (as `updateProcedure`, `PUT /procedurelogs/{ProcNum}`) | P: `AptNum`, `PlannedAptNum`, `Priority` of a TP or TPi | any field, `Note`, `Signature`, `SigIsTopaz`, `NoteUserNum`, `ProcNoteNumSeen`, `MergeChoice`, `NoBillIns`, `IsFeeTyped`, `IsLocked`, `CanadianLabFees`, `ClaimNumsSeen`, `Answers` | by field, 4.1 | the specification makes it refuse code, tooth, surface and discount of a completed procedure: **the program allows them** with `ProcCompleteEdit` (not the discount); and it needs any one of five permissions where the program needs a certain one by status and field |
| `updateProcedures` | M | 4.2 | 4.2 | Edit All |
| `changeProcedureStatuses` | M (`completeProcedure` N, one, to C only) | `ProcNums`, `ProcStatus` C, EO or EC, `ProcDate`, `ProvNum` | 3.5.3 | W8, dictation. `completeProcedure`'s note argument has no equal in the program; "adds the code's completion note" is wrong since default notes go into the group note |
| `completeAppointment` | N | 5.3 | `AppointmentEdit` **and** `ProcComplCreate` (the catalog reads as any one) | |
| `deleteProcedure` | P: TP, TPi, R, Cn; not in a multi-visit group | `HideGraphics` (Invalidate) | 3.5.5 by status | specified: C with `ProcCompleteStatusEdit`; the program also needs `ProcCompleteEdit` with code and fee |
| `deleteProcedures` | M | `ProcNums`, `Source` (`Chart`, `TreatmentPlan`, `Appointment`), `DeleteEmptyPlannedAppointments` | 3.5.5 | answers `Deleted` and `Skipped[{ProcNum, Reason, Detail}]`; the whole refused for required codes or an emptied appointment |
| `saveProcedureNote` (as `createProcNote`) | N | `ProcNoteNumSeen`, `MergeChoice`, `NoteMerged`, `ConfirmSignaturesCleared`, `AppendNote` | 3.9 | specified: `ProcCompleteNote` needed for C but the list reads any one of three: the program needs the note permission **and** the status one |
| `signProcedureNotes` | M | `ProcNums`, the drawn signature or one text per procedure, `SignerUserNum` with their session as `changeUser` works | signer may sign (`Userods.CanUserSignNote`), 3.9 | answers signed and skipped with reasons |
| `saveProcedureGroupNote` | N as `createProcedureGroupNote`, `updateProcedureGroupNote` | 4.4: add date, clinic, aggregate, second signature, `IsLocked`, `SignatureWait` | 3.10 (`GetSaveChecks`), not `ProcedureNoteFull` or `ProcedureNoteUser` | specified: "existing-current, dated the latest member's date" is only the default |
| `deleteProcedureGroupNote` | M (use `deleteProcedure` for the row, but the links go too) | `Invalidate` | 3.10 | |
| `groupProcMultiVisits` | N | at least 2, none grouped | none today (specified `ProcEdit`: no such check exists; keep the call to `ChartModule`) | emits claims' recalculation |
| `ungroupProcMultiVisits` | M (`deleteProcMultiVisit` N, one row) | `ProcNums` | none today | all go when one would be left; claims `Ungrouped` over all shown |
| `lockProcedures` | M | `DateFrom`, `DateTo` | `Setup`; over 7 days `SecurityAdmin` | 3.8 |
| `setProceduresCpoe` | M | `ProcNums` | a CPOE provider's user (`Userods.IsUserCpoe`) | only to true |
| `updateTreatPlanFees` | M | `PatNum`, `TreatPlanNum` | `TPModule` | W23, per plan |
| `discountProcedures` | M | `ProcNums`, `Percent` | `TPModule` (log `TreatPlanDiscountEdit`) | W24; question `discount_exists`: `One or more of the selected procedures has a discount value already set.  This will overwrite current discount values with a new value.  Continue?` |
| `updatePlannedProcedureFees` | M | `ClinicNums` | the Fee Tools' (`Setup`) | a workflow job with progress; one at a time (`Global update fees tool is already running.`) |
| `attachProcedureLab`, `detachProcedureLab` | M | Canada | none beyond the Chart | W40 |
| `saveOrthoCase` | N, split over `createOrthoCase`, `updateOrthoCase`, `updateOrthoSchedule`, `createOrthoProcLink`, `deleteOrthoProcLink`, `createOrthoPlanLink` | the case, its schedule, `BandingProcNum`, `DetachedProcNums`, `PayPlanNum`, `IsClosed` | none today (question 3) | the specification recomputes estimates and logs: the program does neither |
| `activateOrthoCase`, `deleteOrthoCase` | M (`updateOrthoCase` N with `IsActive`), N | | none today | deactivates the others with schedule and link |
| `createProcedureCode`, `updateProcedureCode` | N, N | 3.11 | `ProcCodeEdit` for both; the catalog's "any of `ProcCodeEdit`, `Setup`" is wider | list and get are served |
| `createProcCodeNote`, `updateProcCodeNote`, `deleteProcCodeNote` | N | | `ProcCodeEdit` | generic |
| `replaceCodeGroups` | M (`createCodeGroup`... N, by row) | the whole list, `If-Match` on the list | `Setup` | 3.12 |
| `resetCodeGroups` | M | `CodeSystem`, `KeepUnmatched` | `SecurityAdmin` and `ProcCodeEdit` | writes `benefit` |
| `applyProcedureCodeImport`, `clearTCodes` | M | the plan's adds and changes; source `Cdt`, `Cda`, `Other`, `Xml` | 3.11 | question 5 |
| `runProcedureMaintenanceFix` | M | method name, check or fix, patient | `Setup` | 3.14, as `runClaimsMaintenanceCheck` does for claims |

Internal only, no public operation: per visit procedures, arrival group note, provider and date following an appointment, deleting an appointment's links, invoice numbers.

### 5.5 Reads the windows need with them

`previewClaimEstimates` (served) for Edit Procedure, Edit All's fee question and the auto code; `getProcedureEditData` (missing): Edit Procedure's load (`ProcEdit.GetLoadData`)
in one call can wait for the reads. `ShouldFeesChange` case 2 and the auto code suggestion are answered by the operation's own question, so the client no longer computes them
before saving.

### 5.6 What the service serves today and must change

- `updateProcedure`, `deleteProcedure`: the log and refusal texts are the service's own (`<code> edited from the API.`; `The procedure is on a claim`). For the program they must
  be 3.3's and 3.5's; keep the codes.
- `deleteProcedure` refuses a multi-visit procedure; port MV and drop the refusal. It does not do INV−, `AdjustmentEdit` lines or `ApptsRequireProc` and required codes.
- `core/procedures.rs` `add_to_appointment` still writes the code's TP note into a new procedure (`tp_note`). The program stopped on every path (FB-3g): it must go into the group
  note at completion. Its `INSERT` also leaves `IsCpoe` 0 and `SecUserNumEntry` the booking user, as W16.
- `arriveAppointment` and `confirmAppointment` do not make the arrival group note (3.10).
- `workflow/billing/repeating.rs`, `core/balancer.rs`, `core/inshist.rs`, `claims/create/ortho_auto.rs`, `routes/scheduling/actions.rs` each have their own
  `INSERT INTO procedurelog`: replace them with INS (discount plan, inventory, note) when it exists, and compare what each leaves out.
- `core/orthocases.rs` has the link without the banding (its caller never had one); completing an appointment needs the banding's branch and `UpdateDatesByLinkedProc`.

## 6. Generic or by hand

| Table | Layer | Permission | Required | In use on delete | Log | Signal | Extra |
|---|---|---|---|---|---|---|---|
| `proccodenote` | generic, by row | `ProcCodeEdit` | `CodeNum`, `ProvNum`, `ProcStatus` TP or C | none | none | `ProcCodes` | ETag |
| `codegroup` | generic, replace the list | `Setup` | `GroupName` | `benefit.CodeGroupNum` | a hook for 3.12's texts | `CodeGroups` | a hook for ranges and history rules |
| `procedurecode` | generic with a hook | `ProcCodeEdit` | `ProcCode`, `Descript`, `AbbrDesc`, `ProcCat` | no delete | hook: old and new per field | `ProcCodes` | unique `ProcCode`, text rule, medical and substitution codes exist |
| `orthocase` and its three | by hand | | | | | | one save over four tables |
| `procedurelog`, `procnote`, `procgroupitem`, `procmultivisit` | by hand | | | | | | sections 3 to 5; never expose generic `PUT` or `DELETE` on them. `createProcGroupItem` and `deleteProcGroupItem` as specified would break signatures: leave them unserved |

## 7. Program side

- **Routing** goes in the business methods where the save already is one method: `ProcAddHelper.AddToActivePlan`, `ProcStatusChange.Change`, `Appointments.CompleteClick`,
  `ApptSaveHelper`, `ProcNoteEditing.Save` and `Sign`, `TreatPlanProcDelete.Delete`, `ProcMultiVisits.CreateGroup`, `Procedures.Lock`, `UpdateCpoeForProcs`, `GlobalUpdateFees`,
  `ApptEdit.QuickAddProcs`, `CodeGroups.Sync`, `CodeGroupResets.Reset`, `ProcCodeImports.Apply`, `ProcCodesOther.Apply`, `ProcedureCodes.Insert` and `Update`, `ProcCodeNotes.*`.
- **`Procedures.Insert`, `Update` and `Delete` must not be routed one by one**: with the area on they throw, so that a path nobody moved shows itself (F0-1's test), and each
  caller goes to its operation.
- **Windows whose save must become one call**: Edit Procedure (`SaveAndClose` with `FormClosing`, and `checkNoBillIns_Click`, `comboProcStatus_SelectionChangeCommitted`,
  `butSetComplete_Click`), Edit All Procedures, Group Note, Edit Appointment (Add, Delete, Quick Add, `gridProc_CellDoubleClick`'s second update), Appointment Procedures, Broken
  Procedure, the Chart's entry (`AddProcHelper`, `AddProcedure`, the button's groups), the Account module's two quick adds, Ortho Case, Multi-visit Group, Treatment Plan's Update
  Fees and Discount, `FrmAutoCodeLessIntrusive` (it saves by itself today: with the area on it only answers).
- **Move first, before the operations exist**: (a) make a new procedure's window work on an unsaved procedure; (b) take the writes out of the status box and Do Not Bill to Ins;
  (c) put the close's recompute into the save. These are safe on the direct path too, and shrink the review.
- **Drafts**: note drafts in the Progress Notes row and dictation's outbox already survive a refusal; keep them when the API is away. Edit Procedure and Group Note keep their
  window open on any failure, as they do for a refused signature.
- **Caches and events**: `procedure.*` events refresh the Chart's Progress Notes, the account and the appointment's bubble of the same patient (new: today nothing does);
  `procedurecode.*`, `proccodenote.*` → `ProcCodes`; `codegroup.*` → `CodeGroups`; `procmultivisit.*` → `ProcMultiVisits` (its cache holds only groups in process and is read by
  claims code: `IsProcInProcess`).
- **Written on opening, not by the user**: `TreatPlans.AuditPlans` on every selection of a patient in the Chart (MOD/ControlChart.cs:684, 803, 2098, 4781) and Treatment Plan
  (MULTI/TreatmentPlanModules.cs:37) saves each TP and TPi procedure (`Update` writes nothing when nothing changed, but its adjustment reads run). It must become one call that
  writes only when needed (M-E), and must not fail the module when the API is away. Nothing of this area runs on a timer or at start-up.
- **Raw SQL on these tables outside their classes**: Appointments.cs 3746 to 3842, Clinics.cs 414, Defs.cs 622 and 626, Statements.cs 518, DiscountPlanSubs (through 2158),
  PayPlans.cs 645 (`orthoplanlink`), Providers.cs 946 (list), Patients.cs 96 (list, served), DatabaseMaintenances.cs (3.14), Adjustments.cs 625 (a whole-row
  `ProcedureCrud.Update`, dead with AvaTax), `Crud/ProcedureCrud.cs` 1279 (a sync's delete calls DEL). Conversions and fork steps are left out.
- **Plugins**: hooks around these saves (`Procedures.SetCompleteInAppt_procLoop`, `FormProcEdit.butSetComplete_Click_end`, `FormProcEdit.butOK_Click_end`,
  `FormProcEdit.butDelete_Click_end`, `ContrChart.AddQuick_begin`, `ContrAppt.OnComplete_Click_end`, `FormApptEdit.butOK_Click_end`) keep firing, after the answer; one that
  changes the procedure inside the completion loop can no longer do so.
- **Not in the program**: HL7 `PR1` is read by the HL7 service's code (`MessageParser`); it needs `createProcedures` (or the HL7 area moved) before the area is switched on, or
  `procedurelog` has two writers.

### 7.1 As built, switched off (MA-ROUTE-PROC, 2026-12-22)

`ApiArea.Procedures` is outside `ApiRouting.AreasInThisBuild`: the program is unchanged until a release lists it. What was routed, with its test and what is left, is in the
[port note](../port-notes/MA-ROUTE-PROC.md). Specification `b6429d1`, `682c7be` for the N Codes, `c4193ac` for the second build (2026-12-23): Change User, the lock, the sources, labs, maintenance and ETags; and `a71cb52` for round three (2026-12-23): drafts, the lab fees, quick charges in one request, insurance history. Where this section differs from the sections before it, this one is right.

**The calls** are in `OpenPmsDentalBusiness/Api/Procedures/` (namespace `OpenPmsDentalBusiness.Api.Procs`: a namespace `Api.Procedures` would hide the class `Procedures`):

| File | What |
|---|---|
| `ProceduresArea.cs` | the area's feature (`ProceduresArea` on `/procedurelogs`) and operations, `IsRouted` (throws when the API cannot be used), `IsOn` (for a window's layout), `CheckDirect` |
| `ProcedureCalls.cs` | one save: the kept `Idempotency-Key` after a lost answer, the question loop, the text a refusal shows |
| `ProcedureSaves.cs`, `ChartEntry.cs`, `ProcedurePrompts.cs` | `saveProcedure`, `createProcedures`, the deletes, the lists of procedures |
| `ProcedureNotesApi.cs`, `GroupNotesApi.cs` | notes, signatures, group notes, multi-visit groups |
| `ApiSigners.cs` (in `Api/`) | the people who sign with Change User in one window |
| `ScreeningApi.cs`, `InsuranceHistoryApi.cs`, `ProcedureMaintenance.cs`, `ProviderMergeApi.cs` (in `Api/`) | screenings, insurance history, Database Maintenance's fixes, the merge of providers |
| `LabFeesApi.cs` | what Edit Procedure checks before Canada's typed lab fees go with its save |
| `OrthoCasesApi.cs`, `ProcedureCodesApi.cs`, `AppointmentCompletion.cs` | the rest |

The four plain tables (`Procedure`, `ProcedureCode`, `ProcCodeNote`, `CodeGroup`) are described with the others, in `Generated/ApiRowTables.g.cs`. Nothing saves a `Procedure` through the adapter: its
description turns what a save changes into the request, and an answer into the row.

**Guards.** `Procedures.Insert`, `Update` and `Delete`, and every other writer of these tables that no routed path calls, start with `CheckDirect`: with the area on they stop with an
`InvalidOperationException` that names them, before anything is written. A path nobody moved shows itself.

**A new procedure or group note is not stored until its window's Save.** Its `ProcNum` is -1 until then. What needs a procedure's number (Referral, the tabs' Add buttons, an estimate's window) stores it first, as a planned draft
(`ProcedureSaves.StoreNew`, `IsDraft`); the window's Save then says what it is, and Cancel takes it back with what was added (`cancelNewProcedure`), without a permission or a line. Else Cancel sends nothing and leaves nothing in the audit view (section 10, 4).

**What the window tidies by itself is no change.** Edit Procedure fills some fields anew at every save: a surface of a code that takes none
is emptied, a gap between diagnosis codes is closed, a fee is rounded to what its box shows. For completed and existing work and for a
procedure on a claim or a preauthorization, `ProcedureSaves.KeepStored` puts back what is stored wherever nobody touched the value, and the
window doesn't ask to correct a tooth, surface or quadrant that nobody can change there: also when a planned procedure on a
preauthorization is set complete. Sent as a change, it would be refused (409 `on_claim`) or need a permission. A value that the user does
change is sent, and may be refused. On a claim or a preauthorization the service, too, leaves the tooth, the surfaces and the range as they
are stored while the code stays; otherwise it tidies them itself, and the program takes what is stored from the answer.

**A save follows the user's changes only.** `saveProcedure` takes the changed fields. The procedure is read just before, for its ETag, and compared with what the window loaded: when a
column this save changes, the status, the code or the lock was changed by someone else, the save is refused and the window stays open. What others changed beside it stays. TP and TPi
count as one status, since the plans' audit moves a procedure between them.

**Several procedures at once** go with each one's ETag (`ETags`), read just before and compared in the same way. One that someone else changed, deleted ones included, refuses them all (a delete leaves out those already deleted): the message names it by its date, code and tooth, and the log by nothing.
This is a read for each procedure of the save.

**Questions.** A `question` is shown in the API's words with its choices, and the same request goes again with the answer. Those the window asks itself before the save go along as answers,
so nobody is asked twice. An answer that stops the save sends nothing more.

**Refusals** are shown in the API's words (`detail`, never logged) and the window stays open with what was typed.

**Estimates.** The operation computes and stores them. While Edit Procedure is open the program shows a preview: `previewClaimEstimates` when the API serves the claims, else its own
computation, which stores nothing.

**Legacy Open Dental claims.** With the setting on as it works today (`ClaimsLegacyProgram`: the claims are the program's), the service does not offer an area that writes `claimproc`, this
one included: `ProceduresArea` is not among its features. A release that lists the area would then find it unavailable and refuse every save here, never write directly. So the area can
be switched on only with the setting for sending only ([legacy-claims-sending.md](legacy-claims-sending.md)), where the claims' data is the API's whatever the setting.

**Signatures.** A drawn one is sent as its strokes and sealed by the API. A signature pad's or a digital one is made by the program: the note is saved first, then sealed over the key text
that `getProcedureNoteSignatureKey` gives, and stored by `signProcedureNotes`, on the row of that save (`IsSameSave`); on text added to a locked note it is sealed over the key text of `getAppendedNoteSignatureKey` and sent with it. A lock goes with such a signature (`IsLocked`; a group note's comes after it). An emptied box is
sent with no strokes: the signature goes and the text stays.

**Change User.** Once the program has checked the other person's password (its own, or the domain's), it opens an API session for them on this computer's client, for this window only. Their access token goes in `Openpms-Signer` (`Openpms-Signer2` for a
group note's second box) of the calls that take one (`ApiOperation.Signers`, from `x-signer`; the transport refuses any other), and nowhere else: not in the kept saves, a log or a message. The signed-in user's permissions decide, the note and signature
are the other person's. Quick charges of several persons go in one request (specification `55490c0`): the header has each, at most 10, and each entry names its own (`SignerUserNum`). After a domain sign-in `logSignerChange` writes the program's log line, for a new procedure or group note once it is stored. The session is signed out when the window closes, or once a quick charge is stored whose window closed before, and when it is disposed, which an exception does too;
a CPOE mark still being sent at the close takes the session with it and signs it out after. When it ended by itself meanwhile, the save says so and Change User is clicked again.

**Mixed saves, written by the program after the API's answer:** the Canadian lingual surfaces (`proclingualclassv`; `IsLingualClassV` waits for the table's schema step, in a release), the unearned money of a manual
repeating charge, and the HL7 message of a completed appointment.

**Not served, so not routed.** With the area on each of these stops, and each has to be served, or moved with its own area, before the area is switched on:

| Path | What is missing |
|---|---|
| `TreatPlans.AuditPlans`, `SetTPActive`, the discount plan's amounts | the treatment plans area |
| HL7 `PR1` | its own design; `createProcedures` has the `Source` (`Hl7`, with `ExternalId`) |
| Income transfer's own procedure and code | the claims area |

`getProcedureEditData` and `getProcedureInsuranceHistory` are reads and come later: Edit Procedure and Insurance History read the database as before.

**What the operations cannot carry yet**, and what the program does meanwhile:

| Gap | Routed, the program |
|---|---|
| Ortho Auto Claims' monthly procedure (W31): `createProcedures` needs the `Source` `OrthoAuto`: completed entries only, unattended, no suggested code; the row as `claims/create/ortho_auto.rs` writes it (the fee 0 and the other fields as sent, nothing filled in from the code), no estimate (`createClaimsFromProcedures` makes it) and no log line of its own (the program writes `Automatic ortho procedure and claim generated for <date>` once the claim is there), with the permission of the window, `ClaimView` (owner, 2026-12-26). `cancelNewProcedure` takes such a procedure back with the same permission, and answers `409 not_new` once a claim is made with it. None of the sources served fits: `Chart` estimates on every plan and asks the chart's setting, `RepeatingCharge` needs a repeating charge | sends `Source` `OrthoAuto` (2026-12-26). Until it is served the row is refused with the API's words, and nothing is made. **To be served before the area is switched on** |
| a completed procedure of a screening needs `ProcComplCreate` | shows the refusal in the screening window. The same without the API since [ANS-ACCESS](../port-notes/ANS-ACCESS.md), in the same words ([owner, 2026-12-23](../decisions/owner-questions.md#card-payments-time-cards-accounting-and-screenings-2026-12-23)) |

Closed by `a71cb52`, served at `842ec40dd`: the procedure's own Do Not Bill to Ins mark (`IsNoBillInsOwnOnly`), the lab fees of a save (`LabFees`), one line for a click of several quick charges (`EditedEntries`), the ETags of `discountProcedures`, and one line for a run of several of Procedure Code
Tools (`IsRunEntered`).

Closed by `c4193ac`: the lock of one procedure, the removal of a signature, a pad's signature on added text, the size of a drawn signature (stored for the box of its own window), the sources, Edit Claim's permission and log line, the ETags, the second
signature and the joined notes of a new group note, and `getAppointment` for a user with the Chart alone.

## 8. Ties to other areas

| Save | Also writes | Until that area has moved |
|---|---|---|
| any completion, reopening, delete | `adjustment`, `payment`, `paysplit`, `payplancharge`, `payplan`, `payplanlink` (M-J), with their logs | the API writes them itself inside UPD and DEL (it already writes adjustments and payments in the billing engine); the ledger's windows keep their direct writes. Two writers of those tables for a while: allowed only because each insert is its own row; M-J's design lists it |
| `completeAppointment`, `breakAppointment`, deletes | `appointment`, `histappointment`, `alertitem`, HL7 messages (M-D) | the API writes status, plans, description and history (it does so today in scheduling); HL7 stays the client's |
| chart entry, status, delete | `treatplan`, `treatplanattach` (M-E) | the API writes them (`saveTreatPlan` is served); `AuditPlans` stays direct until M-E, which means the program would still write TP, TPi, priority and `DiscountPlanAmt`: **M-B cannot be switched on without `AuditPlans`, `SetTPActive` and the discount plan amounts going through the API** |
| entry, completion | `toothinitial`, `encounter` (M-G); `patient.DateFirstVisit`, `patientnote` (M-C); `patplan.OrthoAutoNextClaimDate` (M-F) | the API writes these columns only, by SQL on the row (not the row whole), so another window's save cannot be undone |
| completion, reopening, delete | `supplyprocpending`, `supplyledger`, `supply` on hand (M-L) | the API runs the hooks (the first is served in `core/inventory.rs`); the Materials used panel stays direct |
| estimates, multi-visit, secondary fees | `claimproc`, `claim` | served |
| `resetCodeGroups` | `benefit` (M-F) | the API writes it |
| Edit Appointment, appointment moves, planned appointments, recalls made | the procedures' links, dates, providers and fees | M-D's operations do it. **Until M-D is on**, two small internal routes are needed: `syncAppointmentProcedures` (W11, W19, W20: links, then 3.5.6 with the user's fee answer), and the appointment delete's (`detachAppointmentProcedures`, W21) |
| Provider, clinic, definition merges and deletes | `ProvNum`, `ClinicNum`, billing types | `reassignProcedureReferences` (`Provider`, `BillingType`, `DeletedClinic`), like claims' `reassignClaimReferences`, called first |

M-B therefore needs, on the day it is switched on: M-D's paths and M-E's audit at least through the internal routes above. Recommended: switch M-B, M-D and M-E on in **one**
release, or write those routes; the inventory of M-D and M-E should confirm it.

## 9. Bugs found

Found by reading. "Fix" is what was proposed; the line in bold is what was decided and what the program does now (BUGS-PROCS, 2026-12-22,
[port note](../port-notes/BUGS-PROCS.md)). The line numbers are those before the fixes. "**Fixed in the API**, not in the program": the program keeps the fault until the area moves, and the
API is built and tested from that line (owner, 2026-12-22: "avoid fixing bugs twice, but they do need to be fixed in the end").

1. MULTI/ProcStatusChange.cs:228: the test is inverted: `if(code.In("D9986","D9987")) SetDateFirstVisit(...)` under a comment that says broken appointment codes must not. A first
   visit completed from the Chart's menu sets no first visit date; a broken appointment does. Fix: not those codes.
   **Fixed**: every code but those two, and by the date the procedure is completed on (its appointment's, else the entry date): the old line, before the date was set, would have
   used the date it was planned on.
2. Procedures.cs:2930 (`ShouldFeesChange`, prompt setting 2): asking whether fees would change calls `CreateOrUpdateOrthoProcLink`, which **writes**: the case's banding or debond
   date, and for a procedure being completed the link, the closed case and the payment plan link. In Edit Procedure the fee it sets goes to a copy, and the save then finds the
   link and never sets the case's fee. Fix: read only.
   **Fixed**: it reads the procedure's existing link only. A procedure being completed gets its link and the case's fee from the save, as before.
3. FormProcEdit.cs:2521 to 2612: the claim procedures' dates, the splits' and adjustments' providers and Canada's lab fees are saved before the tooth range check (2546), the
   signature failure (2560) and the auto code refusal (2610), each of which returns to the open window. Cancel then leaves them changed and the procedure not. Fix: one operation,
   checks first.
   **Fixed**: nothing is written before the last check that can leave the window open (3.5.6's fee question and the auto code included). Then, in this order: the claim procedures'
   dates, the splits' and adjustments' providers, Canada's lab fees, the first visit date, the orthodontic link, the procedure.
4. FormProcEdit.cs:1773, 1847, 1852: picking Complete, or Set Complete before its checks (1860), saves the patient's first visit date and, for an extraction, the tooth as
   missing. Cancel leaves both. Fix: with the save.
   **Fixed**: the first visit date is written by the save, when the status becomes C (not D9986, D9987). The missing tooth needs no write of its own: the save already marks it
   (`SetToothInitialForCompExtraction`).
5. An appointment deleted by someone else ends in a null reference: FormProcEdit.cs:1756, Procedures.cs:4958, ProcStatusChange.cs:237, FormProcEditAll.cs:223. Set Complete (1817)
   shows how it should be handled. Fix: treat as no appointment.
   **Fixed** in all four, and in `Procedures.Delete` (the description of an appointment that is gone): the procedure's `AptNum` becomes 0 and it is dated as one without an
   appointment. Edit All asks nothing for it.
6. Appointments.cs:5321 and 5322: when per visit procedures were added, `TryAddPerVisitProcCodesToAppt` has already completed everything; the second pass takes them all again and
   logs `Completed procedure <code> edited by setting appointment complete.` for each, though nobody edited them. Fix: one pass.
   **Fixed in the API**, not in the program: `completeAppointment` makes the per visit procedures and completes them in the one pass over the appointment's procedures. `Completed
   procedure <code> edited by setting appointment complete.` is logged only for a procedure that was complete before the operation began.
7. ControlAppt.cs:1075 and 1076: the procedures are read again because "The procedures were never updated", and then the old list is passed to the sales tax: the adjustment gets
   the planned procedure's clinic and date. Fix: the rows as stored.
   **Fixed**: the procedures as stored after the completion, those that are C and still on the appointment (`Procedures.AfterApptSetComplete`).
8. AutoCodes.cs:194 to 197: an accepted auto code on a **completed** procedure changes its code and fee with no audit line (only EO and EC get one). In Edit Procedure the later
   log compares with the old copy; from the Chart nothing is logged. Fix: `ProcCompleteEdit`, same text.
   **Fixed in the API**, not in the program: an accepted auto code on a procedure whose stored status is C logs `ProcCompleteEdit` with the text EO and EC have: `<old code> (C),
   [Teeth: <teeth>, ]Fee: <new fee, two decimals>, <old code's description>`. Not when the change is part of `saveProcedure`, whose own line names the change of code.
9. ControlTreat.cs:2208: the loop runs over `_listProceduresTP` but looks up the orthodontic link with `_listProcedures[i]`, another list: a procedure can be estimated with
   another's orthodontic case. Fix: `procedure.ProcNum`.
   **Fixed**: by the procedure's own `ProcNum`, here and in the Treatment Plan module's estimates (api-treatment-plans.md, 16).
10. MessageParser.cs:1816 to 1822 (HL7 `PR1`, tooth range codes): a primary tooth logs "not added" and the procedure is added all the same; the range is stored in `ToothNum` (one
    tooth) instead of `ToothRange`. Fix: return; store the range.
   **Fixed**: an invalid or primary tooth refuses the procedure, with the reason in the event log; the range is stored in `ToothRange`, and the `ProcComplCreate` line names it.
11. OrthoCases.cs:170: `A && B || (C)` without brackets: a linked procedure of **any** type that is TP and on an appointment sets the banding date. Links other than the banding
    are normally completed procedures, so it is rare. Fix: brackets.
   **Fixed**: brackets. Banding: when it is C, or TP on an appointment. Debond: always. Visit: never.
12. Procedures.cs:4380, FormProcEditAll.cs:479, ControlTreat.cs:2212: the orthodontic schedule is searched with `OrthoScheduleNum==orthoCaseNum`. Usually it is found again later
    by its link; where another schedule of the patient happens to have that number, that one is used. Fix: by the case's link.
   **Fixed** at every place it occurred (`Procedures.cs` twice, `Claims.cs`, `TreatmentPlanModules.cs` twice, `FormProcEditAll.cs`, `ControlTreat.cs`): by the case's
   `OrthoSchedule` link (`OrthoSchedules.GetForOrthoCase`).
13. FormProcGroup.cs:761 (Invalidate): unlike Delete, the links stay. The procedures then count as "in a group note": a later completion does not attach them
    (`GetProcNumsToAttach`), and arrival makes no note for the visit (`ArrivalGroupNotes`, "once per visit"). Fix: links of deleted group notes do not count, or go.
   **Fixed**: the links of a deleted note stay as a record and do not count (`ProcGroupItems.Refresh` leaves them out). So notes invalidated earlier are right too.
14. AppointmentL.cs:192 and 238 to 263: Cancel in the Broken Procedure window deletes the procedure, and the sales tax is still added to it. With non-refundable prepayments the
    rest moved to unearned is worked out from the **sum of all splits** for every split, so with several splits too much is moved. Fix: skip when deleted; the split's own rest.
   **Fixed**, the first half: no sales tax for a procedure deleted by Cancel. The transfer of the prepayments is fixed with the appointments (api-appointments.md).
15. Screens.cs:217 and 352 to 358: a procedure made **complete** by a screening is logged as `treatment planned during screening.` under `ProcEdit`; a planned sealant completed
    by one gets no estimate, default note, encounter or recall. Fix: `ProcComplCreate` with its text; the common completion.
   **Fixed**: `ProcComplCreate`, `<code> set complete during screening.`; a planned sealant also gets its estimate, the default notes in the visit's group note, the encounter, the
   appointments' descriptions and the sales tax. The recall was already brought up to date. Its date stays today, also when it is on an appointment.
16. DatabaseMaintenances.cs:9049 to 9055 (`ProcedurelogToothNums`): in Check mode it writes `dbmlog` rows saying the numbers were fixed. Fix: only in Fix.
   **Fixed**: no rows in Check mode.
17. Appointments.cs:3435 (`UpdateProcDescriptionForAppt`): a procedure on both a scheduled and a planned appointment refreshes only the scheduled one's description. Fix: both.
   **Fixed**: every appointment the procedure is on or was on, scheduled and planned.
18. OrthoCases.cs:239 to 241: the case is deleted first; when its schedule or schedule link is missing the next line fails with a null reference and the rest stays. Fix: null
    checks, case last.
   **Fixed**: schedule, links, then the case; a missing schedule or link is no obstacle.
19. FormApptEdit.cs:887 to 910: the emptied planned appointments are deleted **before** the procedure, which can then be refused: the procedure stays and its planned appointment
    is gone. Fix: after.
   **Fixed**: after the deletes, and only the planned appointments that then hold no procedure (`Appointments.DeletePlannedApptsLeftEmpty`).
20. ProcMultiVisits.cs:145 to 152 (`CreateGroup`): every unsent claim of the grouped procedures is set to `I` (in process) even when the group is not in process (all planned, or
    all complete), preauthorizations included; nothing sets it back until a procedure of the group changes. The service has it too (`crates/core/src/claims/create/multivisit.rs`,
    `grouped`). Fix: in both, only when in process and never a preauthorization.
   **Fixed** in the program: only a group in process, and never a preauthorization (`ClaimType` `PreAuth`). While the API serves claims the program no longer calls
   `updateMultiVisitClaims` (`Grouped`) for a group that is not in process. **The API must still** do both in `multivisit.rs`: change nothing for `Grouped` when the group has no TP
   or TPi procedure or no C one, and never a claim of type `PreAuth`.
21. Procedures.cs:2179 to 2194 (Canada): a delete removes the lab fees **before** it checks whether the procedure itself may go: a refused delete leaves the procedure without its
    labs. Fix: check first.
   **Fixed**: the procedure and every lab fee of it are checked before the first is deleted.
22. FormApptEdit.cs:897: when one of the selected procedures' planned appointments would be left empty, **all** of theirs were deleted, also those that still held other
   procedures.
   **Fixed** with 19.
23. MessageParser.cs:1782 (HL7 `PR1`, surface codes): an invalid tooth number logs "not added" and the procedure is added all the same.
   **Fixed**: it is not added.
24. FormApptEdit.cs:2715: an appointment completed in Edit Appointment has the fault of 7: the sales tax takes copies of the procedures made before the save.
   **Fixed** as 7.
25. FormMultiVisitGroup.cs (Ungroup): an unsent preauthorization of a procedure of the group is set to `W` or `I`, and to `H` (hold until primary received) beside a primary claim, so it is not sent.
   **Fixed** in the program (`ProcMultiVisits.UpdateClaimsAfterUngroup`): a claim of type `PreAuth` stays as it is, as `UpdateGroupForProc` has it. **The API must** do the same for `Ungrouped`.
26. FormProcEdit.cs: a procedure completed or entered as completed in Edit Procedure with an earlier date sets the patient's first visit to today.
   **Fixed:** the procedure's date. Entering procedures in the Chart still sets today when the patient has no first visit date, whatever their status: charting is a visit.
27. ControlTreat.cs (Update Fees): the discount plan's amounts are worked out before the new fees are set, so after a fee change they fit the old fee until Update Fees runs again or the plan's audit does.
   **Fixed:** all the fees first, then the amounts, in the plan's priority order, as the audit has it (api-treatment-plans.md, 14).
28. `HL7/MessageParser.cs:1904`: the estimate of a procedure imported by an HL7 PR1 segment is computed with empty lists of plans and subscribers, though the patient's were loaded. **Not a bug:** what is
    not in the lists is read from the database, and the estimate is right (`PatientSavesDbTests.Hl7_AnImportedProcedureOfAnInsuredPatient_HasItsEstimate`). The API: the normal estimates.
29. `HL7/MessageParser.cs:1851` (found by the API's builder): the check that a completed procedure is not dated in the future looked at the new row's status before it was set, so an HL7 message could complete a
    procedure on a day to come. **Fixed**: the message's status is checked. The API: 409 `future_date`.
30. FormProcEdit.cs (`checkNoBillIns_Click`): Do Not Bill to Ins is stored when it is clicked, and Cancel left it so: the procedure was not billed to insurance though the window was cancelled.
   **Fixed** (parity audit, 2026-12-23): Cancel puts back the procedure's mark, its estimates and their amounts, with an entry "(the window was cancelled)". The automation of the click has run by then. The API: the click goes with Save.
31. `F/FormProcEdit.cs:2684`: the Audit Trail's line of a changed procedure named one tooth of a range, the first one picked of the upper jaw, and none for a range of the lower jaw. **Fixed**: every tooth
    (`Procedures.GetTeethForLog`), as the API has it.
32. `F/FormRepeatChargeEdit.cs`: Manual, on a repeating charge whose code belongs to the patient's orthodontic case, left out the discount because the case has its own fees, and then did not link the procedure to the
    case. **Fixed**: linked, with the case's fee (`RepeatCharges.AddManualCharge`), as the API does.
33. `F/FormProcEdit.cs` (`FormProcEdit_FormClosing`): Cancel of a new procedure deletes the adjustments on it, also one that was there before and was put on it with Add Existing Adj. **Fixed**: that one is
    of no procedure again (`FormProcEdit.ExistingAdj.cs`). The API does the same with `cancelNewProcedure` (service `842ec40dd`), so that the program sends nothing beside it, and
    puts back the `ProcDate` it had since `527b3abb` ([MA-ROUTE-PROC](../port-notes/MA-ROUTE-PROC.md#parity), 31).
34. `F/FormProcCodes2.cs` (`ImportProcCodes`): a code of an imported file with a text longer than its column was imported with the text cut off by the database, without a word. **Fixed**: it is left out and listed with
    the others (`ProcedureCodes.GetTextsTooLongError`), as `applyProcedureCodeImport` refuses it.
35. `DI/DatabaseMaintenances.cs`, Notes White Space and Spec Char: changed signed procedure notes, whose signature was invalid then. **Fixed**: a `procnote` row with `Signature` or `Signature2` stays as it is and is named in the
    log ([BUGS-SIGNED-NOTES](../port-notes/BUGS-SIGNED-NOTES.md)). The API: the exact rule is in [tasks and commlogs](api-tasks-commlog.md#9-bugs-found), 48 and 49.
36. `M/ControlChart.cs:8506`: a procedure entered as complete in the Chart through its Edit Procedure window is in the Audit Trail twice, once by the window with the procedure's own tooth and once by the Chart with the teeth
    selected. **Fixed in the API**, not in the program: `createProcedures` writes one line.
37. `X12/EB271.cs` (`SetInsuranceHistoryDates`): an eligibility answer that moves an existing-other procedure to another date (Request in the insurance plan's window, and the insurance checks) changed the patient's insurance history without a line in the
    Audit Trail; the Insurance History window writes one for the same change. **Fixed** (`InsHistDates.LogDateChanged`): the same line, under Edit EO or EC Procedures, with the patient's number; a new date has a line in neither, nor in the API.
39. `DI/ClaimProcs.cs`, `ComputeBaseEst`, and `DI/Procedures.cs`, `SetCompleteInApptInList` (Canada): when a lab came up in the same run as its procedure, the procedure was computed once more, without the insurance history, and saved so: more than was
    left of the annual maximum, for example. Then the lab's old amounts were written over the new ones, and the lab counted twice toward the maximum for the procedures after it. **Fixed**: a lab whose procedure was computed before it in the run leaves it
    alone; any other computes it, with the caller's history; it keeps the amounts it got, and it counts once.
40. `DI/ClaimProcs.cs`, `CanadianLabBaseEstHelper`, and the lab's part of `ComputeBaseEst` (Canada): a computation that saves nothing (a plan looked at as of another day or one that is not active, the check of frequency limits) saved the estimates of the
    labs, and those of the procedure of a lab. **Fixed**: the labs' rows are changed in the caller's list, which saves them with the others or not (the Treatment Plan module as of today, the recalculation of a claim, Edit Multiple Procedures). The API does
    both so already.
41. `M/ControlChart.cs` (`CanadianLabFeeHelper`), `F/FormProcEdit.cs` (`FormProcEdit_FormClosing`): Canada: deleting a completed procedure that has a lab's procedure computes the estimates again only from Edit Procedure and the Chart, not from
    the appointment or the treatment plan. **Fixed by the move**: the API does it for every delete.
42. `F/FormProcEdit.cs`: a priority, prognosis or billing type that was hidden since showed as none, and every Save of the window took it away. **Fixed**: it is shown with "(hidden)" and stays until another is chosen
    ([HIDDEN-VALUES](../port-notes/HIDDEN-VALUES.md)). The API: nothing; `updateProcedure` gets the stored value again.
43. `ProcStatusChange.Change`: the status of a completed procedure of an appointment changed in the Chart took the appointment's day with its time, so the Audit Trail's line named the procedure's date as changed to the same date.
    **Fixed**: the day alone. The API: nothing; `changeProcedureStatuses` compares days.

## 10. Questions for the owner

**Answered (owner, 2026-12-22): as recommended**, all of them that were still open ([decision](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22)).

1. **Set Complete from the Chart and from the Appointments module become the same operation.** Today only the module updates the family's aging and refreshes the billing list,
   and only it asks for Edit Appointment. Recommended: the module's way for both.
2. **Signatures sealed by the API** (the plan's question 3). Group notes need it: their signature covers row numbers the API creates in the same save. Recommended: yes, with the
   program's own key and format, so old signatures stay valid; a signature pad driven by the 32-bit helper signs in a second step.
3. **Orthodontic cases have no permission and leave no audit line.** Recommended: keep as it is for the move, and add a line under Edit Completed Procedure's or the Account's
   permission afterwards, as a change of its own.
4. **A procedure begun in a window and then cancelled** leaves a deleted procedure in the audit view today, because it is written before its window opens. With the API it would
   never be written. Recommended: accept.
5. **The code imports from a file** (CDT, CDA, other codes, XML) are kept today; the later rule says a practice's reference data is not imported from files. Recommended: do not
   build an API operation for them; load codes as reviewed SQL and remove the four tools when the area is switched on, if the owner says so. Until then they stay direct.
   Only the imports: `clearTCodes` is no import and is built.
   **Asked again by itself, the owner chose "Keep them"** (2026-12-22): the four tools stay as they are, and `applyProcedureCodeImport` is built (3.11).

The bug fixes are not questions any more (owner, 2026-12-22): section 9 says for each what the program does now, or what the API must do.

## 11. Tests

**Keep, run against both paths**: `UnitTests/UnitTests/ProceduresTests.cs` (1457 to 1660 are Set Complete, 1795 `UpdateProcsInApptHelper`), `ProcMultiVisitTests`,
`DiscountPlanTests`, `AdjustmentsTests`, `PayPlanChargeTests`, `PayPlansTests`, `RepeatChargesTests`, `HL7Tests`; `tests/FB2Tests` (group note defaults, arrival, note editing,
dictated treatment, treatment plan deletes, button visits), `tests/GroupNoteTests` and `tests/M2NOTESTests` (signature keys byte for byte), `tests/BTPTests` (placements),
`tests/M2ESTTests` (Do Not Bill to Ins), `tests/InventoryTests/ProcedureMaterialsTests.cs`, `tests/BPROCTests`, `tests/BINSHTests`, `tests/ODOPTSTests`.

**Add** (the program's part is built: `ProceduresSaveTests` and `ProceduresListsTests` in `tests/OpenPmsApiTests`):
- Program, against the stand-in API: every path W1 to W41 sends exactly one write; `Procedures.Insert`, `Update` and `Delete` throw with the area on; the request holds only
  changed fields; each question round trip; a 412, a timeout and an unreachable API leave the window open with what was typed; Cancel sends nothing.
- Service, on a synthetic database: INS, UPD and DEL step by step against rows written by the program (one golden comparison of all tables per path); the 26 checks V1 to V26 and
  C1 to C9 with their words; `completeAppointment` with: none, some and all complete; provider mismatch by each reason; per visit codes; an extraction; a visit, the last planned
  visit, a banding and a debond; a discount, a discount plan at its annual maximum, a prepayment, a payment plan; default notes with and without a note to take them; a
  multi-visit seat with a waiting claim; two procedures sharing a frequency limit (the loop); future and before 1880 dates; the date limit and the global lock with a bypass code;
  a repeat with the same key; a stop injected after every write, then the repeat.
- Signatures: a note and a group note signed through the API are shown valid by the program, and the other way round, in a culture whose short date differs.
- Two workstations: the merge refusal, a stale ETag in a list, an appointment completed twice at once.
- The step by step review with this file's line numbers, path by path, before the area is listed.
