# Insurance setup and fees onto the OpenPMS API (API-MIGRATE, track M-F)

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Status: in version 1.0. As of 2026-12-23: `ApiArea.InsuranceSetup` is routed in every save of section 4 ([port note MA-ROUTE-INS](../port-notes/MA-ROUTE-INS.md), with every difference from the program and its verdict: the API closed its fifteen, and none is left). It was switched on together with [patients](api-patients.md). The bugs of section 9 are fixed in the program or in the API, as each entry says; the questions of section 10 are answered.

Inventory and design, 2026-12-22, read from the program's source; section 7 says what was built. Part of [the plan](api-migration.md). Short names: **BIZ**
`OpenPmsDentalBusiness/Data Interface`, **FRM** `OpenPmsDental/Forms`, **FRW** `WpfControlsOD/Frms`, **MOD** `OpenPmsDental/Main Modules`. `plan #81` in a log text is the
program's stored reference (`RecordReferenceText.Of(RecordKind.InsPlan,81)`), never a name. "Service" is OpenPMS-Dental-API-Service, "specification" is OpenPMS-Dental-API.

## 1. Summary

- 29 tables, all in use. One has no live writer (`canadiannetwork`), one is the claims area's (`insbluebooklog`). About 150 writer methods in 30 classes, 24 of them with no
  caller (3.14); about a dozen places outside those classes also write the tables with SQL or build their rows (7.4).
- 26 saves become one operation each (section 4). Of 124 operations specified for these tables the service serves 19 (14 reads, 4 creates, the coverage summary).
- **Hard:** (1) Edit Insurance Plan's OK: eight cases, a shared plan "for all" against "create new", with estimates, claims, appointments, verification and four logs; (2) the fee
  tools, one row and two log entries per fee, thousands at a time, with progress and cancel; (3) merges and moves that reach claims, payment plans, appointments and the blue
  book.
- **The specification checks permissions that cannot be granted one by one** (5.1): `InsPlanCreate`, `InsPlanCreateSub`, `InsPlanEditSub`, `InsPlanAddPat`, `InsPlanDropPat`,
  `PatPlanCreate`, `DiscountPlanAdd`, `DiscountPlanEdit`, `DiscountPlanAddDrop` are audit entries; a group has them only after Set All. Correct this first.
- **Build order:** plain lists (section 6); carriers; fee schedules and fees by row; the plan save with add, cancel, drop, delete; merges, combines, moves; imports; fee tools as
  runs; discount plans; verification; maintenance checks.
- The service already has most of the hard code: `plan_sync` (copy a plan, move a subscription), `insplans::compute_estimates_for`, `claims::refs`, `insverify`, `allowed_fees`.
  Extend these; write no second rule.

## 2. Tables

| Table | State | Note |
|---|---|---|
| `insplan`, `inssub`, `patplan`, `benefit`, `substitutionlink` | kept | the plan save; Merge Patients (already the API's) also moves `inssub` and `patplan` |
| `carrier` | kept | |
| `canadiannetwork` | kept, read only | `CanadianNetworks.Insert`, `Update` (BIZ/CanadianNetworks.cs:66, 75) have no caller: no write operation, as the specification says |
| `inseditlog`, `inseditpatlog` | kept | written with every change of the rows they describe, never by a client |
| `insverify`, `insverifyhist` | kept | the service's insurance check already writes them (8.2) |
| `fee`, `feesched`, `feeschedgroup`, `feeschednote` | kept | the service already writes `fee` when claims save allowed fees |
| `discountplan`, `discountplansub` | kept | |
| `covcat`, `covspan`, `insfilingcode`, `insfilingcodesubtype`, `electid` | kept | setup lists |
| `claimform`, `claimformitem` | kept | a form and its items are saved together |
| `clearinghouse` | kept | `LastBatchNumber` is already the claims area's |
| `insbluebook` | kept, two parts | rows made from claims (`SynchForClaimNums`, `DeleteByClaimNums`) are the claims area's; changes with a plan or carrier are this area's |
| `insbluebookrule` | kept | |
| `insbluebooklog` | elsewhere: claims | written only by an estimate (`Procedures.cs:4115`, `ClaimL.cs:814`, `FormClaimProc.cs:1379`); the service has it (`estimates.rs`) |
| `inspending` | kept | also deleted when a new patient is cancelled (`Patients.cs:1779`), M-C |

Needed here but on another track's list: **`insplanpreference`** (M-A): a plan's "do not usually bill" overrides (FRM/FormInsPlansOverrides.cs:164, 182), which the service's plan
copy also copies. Take it into this area: one plan, one owner.

Preferences that move with this area: `DefaultClaimForm`, `InsurancePlansShared`, `InsDefaultPPOpercent`, `InsDefaultShowUCRonClaims`, `InsDefaultAssignBen`, `InsDefaultCobRule`,
`AllowedFeeSchedsAutomate`, `InsBlueBook*`, `InsVerify*`, `InsBatchVerify*`, `ShowFeeSchedGroups`, `ClearinghouseDefaultDent`, `ClearinghouseDefaultMed`,
`ClearinghouseDefaultEligibility`, `ClaimReport*`, `SaveDXC*`, `SaveEDSAttachments`, `ItransImportFields`, `DiscountPlan*Codes`, `PerVisit*ProcCode`,
`SubscriberAllowChangeAlways`, `PatInitBillingTypeFromPriInsPlan`, `GlobalUpdateWriteOffLastClinicCompleted`, and `InsPlanMergeInProgress` (replaced by the API's lock).

## 3. Writers

### 3.1 The two edit logs: exact rows

**`inseditlog`** (`InsEditLogs.MakeLogEntry<T>`, BIZ/InsEditLogs.cs:151-257). `LogType`: 0 InsPlan, 1 Carrier, 2 Benefit, 3 Employer. The time stamp is the database's.

| Case | Rows |
|---|---|
| New row (old is null) | one: `FieldName` the key's column (`PlanNum`, `CarrierNum`, `BenefitNum`, `EmployerNum`), `OldValue` `NEW`, `NewValue` the key |
| Changed | one per changed column, in the class's field order; values are .NET's `ToString()` of the field: enums by name, `True`/`False`, doubles in general form |
| Deleted (new is null) | one per column, all of them; `OldValue` the value, `NewValue` `DELETED` |

- Skipped: columns of the special types DateEntry, DateTEntry, ExcludeFromUpdate, TimeStamp (`SecUserNumEntry`, `SecDateEntry`, `SecDateTEntry`, `SecDateTEdit`).
  `InsPlan.NumberSubscribers`, which is not a column, **is** included: a deleted plan writes a row for it (its value 0, or the merge window's count).
- `FKey` the row's key; `ParentKey` the benefit's `PlanNum`, else 0; `UserNum` the acting user.
- `Description`: plan `GroupNum + " - " + GroupName`; carrier `CarrierNum + " - " + CarrierName`; employer its name; benefit `Benefits.GetCategoryString` (Benefits.cs:2052): the
  code group's name (marked hidden when retired or not shown for that kind of limitation), else the coverage category's description, else `ProcCode-AbbrDesc`. Of the current row,
  or of the old one when deleted.
- A value over 255 characters goes to `OldValueBig` or `NewValueBig` and the short column is left empty, cut to 65,535 bytes (`InsEditLogBigValues.MoveLongValues`).
- **A plan inserted while its object still has another plan's key** (the "create new plan" save) logs as a change, not `NEW`: one row `PlanNum`, old key to new key
  (InsPlans.cs:28-40). A carrier made by `GetIdentical` with an old carrier logs a row per column that differs from it, `CarrierNum` included (Carriers.cs:252-261).
- One patient's own benefit (`PlanNum` 0) is not logged when inserted (Benefits.cs:90) but **is** when updated or deleted by the list save (80, 106), `ParentKey` 0.
- Written without the helper, one row each: `CarrierNum` (combine), `EmployerNum` (combine employers), `FeeSchedNum`, `PlanType`, `AllowedFeeSched`, `IsHidden`, `ClaimsUseUCR`,
  `CobRule` (3.3).
- `DeletePreInsertedLogsForPlanNum` (297-308) deletes the plan's rows (`LogType` 0, `FKey`) and its benefits' (`LogType` 2, `ParentKey`) when a new plan is discarded by a cancel
  or a pick from the list.

**`inseditpatlog`** (`InsEditPatLogs.CreateLogs`, BIZ/InsEditPatLogs.cs:89-204). `LogType`: 0 PatPlan, 1 Subscriber, 2 Adjustment. Only these columns (207-239):

| Type | Columns |
|---|---|
| PatPlan | `Relationship`, `PatID`, `Ordinal`, `IsPending`, `OrthoAutoFeeBilledOverride`, `OrthoAutoNextClaimDate` |
| Subscriber | `Subscriber`, `SubscriberID`, `DateEffective`, `DateTerm`, `ReleaseInfo`, `AssignBen`, `SubscNote`; **not** `PlanNum` |
| Adjustment | `InsPayAmt`, `ProcDate`, `DedApplied`; `ParentKey` the claim procedure's `InsSubNum`, `Description` `Insurance Benefit` |

- `NEW` and `DELETED` as above; `Description` is empty except for an adjustment. A changed `Subscriber` is written `PatNum - First Last` on both sides (151-156): a patient's name
  in a log (question 2).
- `OrthoAutoFeeBilledOverride` to or from -1 first writes a row `OrthoAutoFeeUseDefaultFee` (`True` to `False`, or the reverse), then the fee with -1 replaced by the plan's
  `OrthoAutoFeeBilled`; no fee row when the two are equal (159-189).

### 3.2 Estimates: what "recompute" means

`InsPlans.ComputeEstimatesForPatNums(list, hasCompletedProcs=false, doSkipCanadaLabFees=true)` (InsPlans.cs:1229): for each patient once, every procedure not deleted, and not
complete unless `hasCompletedProcs` (then the rows of a complete procedure that are on a claim are left out, and the procedure too when it has no others);
`Procedures.ComputeEstimatesForAll`; then **`Patients.SetHasIns`**. With the claims area served the estimates are `recomputeClaimEstimates`. The service has the same function,
`insplans::compute_estimates_for`.

| Caller | Patients | Completed too |
|---|---|---|
| `ComputeEstimatesForSubscriber` (the plan window's OK) | everyone with a patient plan on **any** subscription of the subscriber | no |
| `ComputeEstimatesForApptsOnPlan(plan, today, done)` (same OK, InsPlanEdit only) | covered by the plan, with a `Scheduled` appointment from today on, less those done | no |
| `PatPlans.Delete` (every drop, subscriber delete, plan delete) | the patient | **yes**, and Canadian lab fees not skipped |
| `ComputeEstimatesForTrojanPlan` | covered by the plan | no |
| `InsSubs.MoveSubscribers` | each patient moved: `TP` and `TPi` procedures only, whatever `ClaimProcsAllowedToBackdate` says; no `SetHasIns` | no |
| `InsPendings.RecomputeForPatient`, sheet import, super family, clone sync | the patient, every procedure, then `HasIns` | yes |
| 834 import adding or changing coverage, bulk plan changes, merges, Combine Carriers, every fee tool but Update Write-offs, Substitution Codes | none; the estimates stay as they were | |

### 3.3 Plans: `insplan` (BIZ/InsPlans.cs)

**`Insert`** (20): sets `SecUserNumEntry`; the row; the edit log; `InsVerifies.Upsert(PlanNum, InsuranceBenefit)`. No security log. **`Update`** (46): the changed columns, the
edit log.

**`Delete(plan, canDeleteInsSub=true, doInsertInsEditLogs=true)`** (1288). Checks in order, each refusing with exactly:

| Check | Message |
|---|---|
| `claim.PlanNum` | `Not allowed to delete a plan with existing claims.` |
| `claimproc.PlanNum`, `Status` not Estimate | `Not allowed to delete a plan attached to procedures.` |
| `appointment.InsPlan1` or `InsPlan2`, status Complete, Broken, PtNote or PtNoteCompleted | `Not allowed to delete a plan attached to appointments.` |
| `payplan.PlanNum` | `Not allowed to delete a plan attached to payment plans.` |
| more than one `inssub.PlanNum` | `Not allowed to delete a plan with more than one subscriber.` |

Then: the one subscriber deleted when allowed (`InsSubs.Delete`; its refusals come through, 3.4); the plan's `benefit` rows deleted and logged; `securitylog.FKey` set to 0 where
it is the plan and `PermType` is 65; the plan deleted and logged; its `insverify` benefit row deleted. `claim.PlanNum2` is not checked. Substitution links and preferences stay
behind (bug 5, for the API). The window deletes through `DeleteAndUpdateAppts`, which finds the patients covered first (bug 25).

**Bulk changes.** None has a date or lock limit, signals, or recomputes estimates.

| Method (line) | Called by | Permission | Rows | Logs |
|---|---|---|---|---|
| `ChangeFeeScheds` (814) | Check Insurance Plan Fees, Change (FRM/FormFeesForIns.cs:361) | InsPlanEdit; a question with the number of plans and the new fee schedule | `FeeSched`, `AllowedFeeSched`, `CopayFeeSched` or `ManualFeeSchedNum` by type; `IsBlueBookEnabled` when asked; the plans' blue book rows deleted when turned off | edit log per plan, `FeeSchedNum` (bug 12) |
| `ChangeInsPlanTypes` (868) | same window, Change Plan Type (318) | InsPlanEdit; a question with the number of plans and the new type | `PlanType`, `IsBlueBookEnabled` (on only for category percentage with the Blue Book on). To `f` or `c` from another type: first the plan's benefits with `Percent` over 0 are deleted, each logged | edit log per plan, `PlanType` |
| `GenerateAllowedFeeSchedules` (896) | Insurance Blue Book, Save with Legacy Blue Book | Setup | per carrier name with a visible category percentage plan without `AllowedFeeSched`: find or make a global out-of-network schedule of that exact name, set it on those plans | edit log `AllowedFeeSched`, `0` to the number |
| `UnusedHideAll` (977) | Insurance Plans, Hide Unused (FRM/FormInsPlans.cs:304) | InsPlanEdit | `IsHidden=1` where no `inssub` | edit log `IsHidden`, `0` to `1` |
| `SetAllPlansToShowUCR` (1420) | preferences, Family: the checkbox, then Yes | Setup | `ClaimsUseUCR=1`, every plan | edit log, `0` to `1`, those changed |
| `UpdateCobRuleForAll` (1473) | same place, COB rule, then Yes | Setup | `CobRule`, every plan | edit log, the old by name, the new as a **number** |
| `ClaimForms.Reassign` (ClaimForms.cs:239) | Claim Forms, Reassign | Setup | `ClaimFormNum` | none |
| `DatabaseMaintenances.UpdateInsurancePlanType` (12314) | Database Maintenance, two items, a question | SecurityAdmin | `PlanType` `''` to `p`, or back, every plan | none |

Refusals the Change buttons show first (they stay in the program, and the API repeats those about data): `No rows selected to change.`, `Must choose a new Insurance Plan Type.`,
`Cannot change FixedBenefit fee schedules for plans that aren't Fixed Benefit PPO Plans.`, `Cannot assign CoPay fee schedules to Fixed Benefit PPO plans.`,
`Cannot change Manual Blue Book fee schedules while the Blue Book feature is turned off.`, `The selected plans already have this fee schedule.`, `The selected plans already have this
plan type.`

`ChangeReferences` (1356) is the merge (S8). `ResetAppointmentInsplanNum` (1532) is part of the repair (3.4). From other classes: `Employers.Combine` (Employers.cs:300:
`EmployerNum`, edit log), `Defs.MergeBillingTypeDefNums` (Defs.cs:614: `BillingType`, no log), `TrojanQueries.UpdatePlan` (S15), `FeeScheds.CleanupAllowedScheds`
(FeeScheds.cs:643: `AllowedFeeSched=0` on hidden plans, no log).

### 3.4 Subscribers: `inssub` (BIZ/InsSubs.cs)

| Method (line) | What |
|---|---|
| `Insert` (188) | `SecUserNumEntry`, the row, patient log Subscriber `NEW`. No check |
| `Update` (201) | the whole row; the caller logs |
| `ChangePlanNum` (210) | `PlanNum` of every subscription of a plan; no log (merge) |
| `SetAllSubsAssignBen` (383) | every row that differs; preferences, Family; also needs InsPlanChangeAssign; security log InsPlanChangeAssign `The following count of plan(s) had their assignment of benefits updated in the Family tab in Module Preferences: N` |
| `SynchPlanNumsForNewPlan` (394) | `insbluebook.PlanNum` of the subscription's claims; `claim`, `claimproc`, `etrans` (`reassignClaimReferences` `SubscriberPlan`); `payplan.PlanNum`; each only where it differs |
| `MoveSubscribers` (439) | S9 |
| `Delete` (221); `AssignBlankPlanToInsSub` (539), `ValidatePlanNum` (562) | below |

**`Delete`**: `ValidateNoKeys` strict (266), every message prefixed `Not allowed to delete: `, in order: `claim.InsSubNum` or `InsSubNum2`:
`Subscriber has existing claims and so the subscriber cannot be deleted.`; `claimproc` not Estimate:
`Subscriber has existing claim procedures and so the subscriber cannot be deleted.`; `etrans.InsSubNum`:
`Subscriber has existing etrans entry and so the subscriber cannot be deleted.`; `payplan.InsSubNum`:
`Subscriber has existing insurance linked payment plans and so the subscriber cannot be deleted.` Then the claim procedures (first, with the claims area served), every patient
plan on it through `PatPlans.Delete`, the row. The deleted subscriber gets no edit log. Changing the subscriber in the plan window uses the same checks without the claim
procedures one (S2).

**The repair runs while reading**: `PatPlans.IsPatPlanListValid` and `InsSubs.ValidatePlanNumForList` are called by the Family, Account and Treatment Plan modules, Edit
Appointment, Edit Procedure, Insurance Remaining, Plans for Family, the subscriber picker, sheets and eForms (15 places). A subscriber whose plan is gone: the missing number is
cleared from its appointments, the subscriber deleted, security log InsPlanEditSub on the subscriber `Deleted inssub with invalid insplan attached.`; when that is refused, a plan
of the carrier `UNKNOWN CARRIER` (plan and carrier found or made) is attached and logged `Inssub with invalid insplan found, attached blank insplan.` A claims failure stops it
silently until the next read.

### 3.5 Patient plans: `patplan` (BIZ/PatPlans.cs)

| Method (line) | What |
|---|---|
| `Insert` (53) | the row at the `Ordinal` given; `InsVerifies.Upsert(PatPlanNum, PatientEnrollment)`; patient log PatPlan `NEW` |
| `Update` (31, 40) | the row; the caller logs, or nobody does (`FormOrthoAutoClaims.cs:200`, `Procedures.cs:4609`, `ControlAccount.cs:718`, `ControlFamily.cs:3386`, clone sync) |
| `SetOrdinal` (219) | the new position clamped to 1..count; the others renumbered around it in their order, a changed one logged; the moved one is not logged here |
| `Delete` (399) | below |
| `DeleteNonContiguous` (469) | the patient plan, its benefits, its verification; ordinals and estimates left to the caller (clone sync, sheet import) |
| `IncrementOrthoNextClaimDates` (212) | `OrthoAutoNextClaimDate`. With claims served, `createClaimsFromProcedures` `OrthoAuto` already writes it in the service (`ortho_auto.rs:218`) and the program writes it again: the program's write goes |

**`Delete`**: `RemoveAssignedUser` (the plan's benefit verification loses its user and assignment date when its user is this coverage's); the row; its own `benefit` rows, **not
logged**; its verification row; the coverages that stay numbered 1, 2, 3 in their order, each that moves logged (bug 63); estimates with completed procedures (3.2). It does not log the drop itself: the caller does.

### 3.6 Benefits and substitution links

- `Benefits.UpdateList(old, new)` (Benefits.cs:1858) is the only list save, from the plan window alone. Old rows missing from the new list are deleted (each logged), rows whose
  content differs are updated (`PlanNum`, `PatPlanNum`, `CovCatNum`, `BenefitType`, `Percent`, `MonetaryAmt`, `TimePeriod`, `QuantityQualifier`, `Quantity`, `CodeNum`,
  `CoverageLevel`, `CodeGroupNum`, `TreatArea`, `ToothRange`), then rows with `BenefitNum` 0 are inserted. The list holds the plan's rows and this patient's own together. It
  checks no permission: Edit Benefits' Save (FRM/FormInsBenefits.cs:67) and Edit Benefit (FormBenefitEdit.cs:30) check InsPlanEdit.
- `DeleteForPlan` (1966): merge only (bug 17, fixed). `CodeGroupResets.Reset` (CodeGroupResets.cs:218) moves `CodeGroupNum` to the new groups, no edit log: part of M-B's save.
- `SubstitutionLinks.Sync` (62): the plan window's Save replaces the plan's links with the ones edited in Substitution Codes (FormInsPlanSubstitution.cs), which only
  hands them back (bug 28); no log, signal or estimates. Refusal, in Substitution Codes, spelled so: `You have made a duplicate substitutution code and need to fix this before
  continuing.` `InsertForNewPlan`: copies them to a plan of its own (S2).
- **Defaults for a new plan**, the same code three times (ControlFamily.cs:2897, FormSheetImport.cs:3018, InsPendings.cs:437): a coinsurance row for each visible category whose
  `DefaultPercent` is not -1 (calendar year), and a 0 deductible (individual, calendar year, `Percent` -1) for the Diagnostic and the Routine Preventive category when they exist.
  Add Many Patients differs: `MonetaryAmt` -1 and `CoverageLevel` None on the coinsurance rows (FRW/FrmPatientAddAll.xaml.cs:3029).

### 3.7 Carriers (BIZ/Carriers.cs)

| Method (line) | Called by | Permission | Log and signal |
|---|---|---|---|
| `Insert` (234) | Edit Carrier's Save | CarrierCreate (read only without it) | edit log `NEW`; CarrierCreate twice: `Carrier X manually created.` and the value lines; Carriers |
| `Update` (199) | Edit Carrier's Save | CarrierEdit | edit log; when the name changed InsPlanChangeCarrierName `Carrier name changed in Edit Carrier window from A to B`; CarrierEdit with the lines changed; Carriers |
| `Delete` (267) | Edit Carrier's Delete | CarrierEdit | edit log; **no security log**; Carriers by the list window |
| `GetIdentical` (409) | the plan window's OK, Request Benefits, Label; Trojan | S2 | edit log; CarrierCreate `A has split`, `New carrier B:` and lines, only with an old carrier; **no signal** |
| `GetByNameAndPhone` (639) | Add Many, the repair, maintenance | none | edit log `NEW`; signal only for maintenance |
| `Combine` (497), `CombineCodes` (CarrierPreAuths.cs:366) | S10 | InsCarrierCombine | S10 |

- The window's checks: `Carrier Name cannot be blank.`; the tax ID `The tax ID is nine digits (00-0000000).`, an unchanged old value kept; preauthorization codes by
  `CarrierPreAuths.Check`, unknown codes only asked about. **State and ZIP are not checked.**
- Canada only (culture ends in `CA`), a CDAnet carrier, in `Insert` and `Update`: `Carrier Identification Number required.`,
  `Carrier Identification Number must be exactly 6 numbers.`; on update `Not allowed to change Carrier Identification Number because it's in use in the claim history.` (`ElectID`
  was set, differs, and `etrans.CarrierNum` or `CarrierNum2` uses the carrier). `GetIdentical` never makes a carrier there: `Carrier not found.`
- `Delete` refuses on `insplan.CarrierNum`: `Not allowed to delete carrier because it is in use.  Subscribers using this carrier include ` then `Last, First` of each, joined by
  `; `; on `etrans`: `Not allowed to delete carrier because it is in use in the etrans table.  Dates of claim sent history include ` then the dates. The API carries the
  subscribers as record references.
- Value lines, each ended by `\r\n`: new `phone initialized with value 'x'`; changed `Carrier phone changed from 'a' to 'b'`. In order: name (new: a first line `Carrier X:`),
  phone, address, address2, city, state, zip, electID, tax ID, send electronically, send paid by other insurance, ERA automation, consolidate ortho ins payments, carrier group
  (its number), is hidden, is trusted, is CDA, text back color, import benefit coinsurance inverted, preauth codes (FormCarrierEdit.cs:165-203). The plan window's version starts
  `Carrier changes:` and leaves out tax ID and preauth codes (FormInsPlan.cs:738).
- **`GetIdentical`** matches `CarrierName`, `Address`, `Address2`, `City`, `State` (LIKE), `Zip`, `ElectID`, `NoSendElect` and the phone's digits, the old carrier first. A new
  one takes every other field from the old carrier (`GetForSplit`; bug 21), unless both the name and the electronic ID changed: that is another payer. It is never hidden.
- Also: `Patients.ReformatAllPhoneNumbers` (Patients.cs:3389: `Phone`, no log; its window signals), the hourly Canadian list (S16), maintenance (3.13).

### 3.8 Fees and fee schedules

**`fee`** (BIZ/Fees.cs). No signal: fees are not cached between computers. Two rows with the same schedule, code, clinic, provider and start date are refused:
`A fee with the same fee schedule, procedure code, clinic, provider and effective date already exists. (fee schedule S, code C, clinic A, provider P, 2027-01-01)`;
`no start date` for a fee always in effect. The database has no unique key. Deleting a fee sets `securitylog.FKey` to 0 for `PermType` 154, except in `DeleteFees`.

**Fee schedule groups** (`ShowFeeSchedGroups` on). Writing a fee for a clinic of a group writes the same amount and start date for the group's other clinics first
(`UpsertGroupFees`: insert the missing, update the different, no log); deleting one deletes theirs (`DeleteGroupFees`). The group is the schedule's first that holds the clinic
and another one.

**Who may** (`FeeL.CanEditFee`, OpenPmsDental/Logic/FeeL.cs:98): `FeeSchedEdit`; also `ProviderFeeEdit` for a fee with a provider; a user restricted to clinics only for the
current clinic, or clinic 0 of a **global** schedule, else `User is clinic restricted and S is not global.`

| Writer | Where | Logs, per fee |
|---|---|---|
| `SynchList` (653) | the Procedure Codes grid (FRM/FormProcCodes2.cs:389). Typed fees are kept and saved together on a change of schedule, on close and before every tool: insert, update and delete by comparing the list read with the list edited | ProcFeeEdit, FKey the code: `Procedure: C, Fee: $n, Fee Schedule: S[, effective d]. Manual edit in grid from Procedure Codes list.`; LogFeeEdit, FKey the fee: `Fee changed` |
| `Insert`, then `Update` or `Delete` | Edit Fee, from Edit Procedure Code, More Fees and Edit Claim Procedure: a 0 fee is inserted **before** the window, deleted on Cancel; blank deletes | `Procedure: C, Fee: $n, Fee Schedule: S. Manual edit in Edit Fee window.`; `Fee Updated`. Edit Claim Procedure logs first `Procedure: C, Fee: $n, Fee Schedule: S. Manually launched Edit Fee window via Edit Claim Procedure window.` and `Fee Inserted` |
| `SaveAllowedFeesFromClaimPayment` (FeeL.cs:122) | claims; the service has it (`allowed_fees.rs`), in `receiveClaimPayment` and `receiveEraClaim`: there is no operation for these fees alone | as built |
| `FeeL.ImportFees` (FeeL.cs:11) | the Setup Wizard's import only; no effective dates | ImportFees' texts, with `, , New Fee:` |
| the fee tools | S17 | S17 |
| `DeleteMany` | `ProcedureCodes.TcodesClear` (ProcedureCodes.cs:835; M-B), maintenance | none; `dbmlog` |

Blank in the grid deletes the row; for a clinic or provider whose fee came from another level (the schedule's default, the clinic's for all providers) it inserts a row of -1 ("no fee here"), as the default is never deleted
from a clinic's view. With "Fees as of" on another day than today, the typed fee goes to the row that starts that day, and clearing a fee that began earlier adds a row of -1 that starts that day. One clinic of a group:
`Fee Schedule: S for Clinic: A is part of Fee Schedule Group: G. The fees must be edited at the group level.`

**`feesched`** (BIZ/FeeScheds.cs), permission `FeeSchedEdit`, signal FeeScheds when the list closes:

| Writer | Rule |
|---|---|
| Edit Fee Schedule's Save (FRW/FrmFeeSchedEdit.xaml.cs:154) | `Description cannot be blank.`; `Not allowed to make Fee Schedule global, a Fee Schedule Group exists for this Fee Schedule.`; `Manual Blue Book fee schedules can only be created when the Blue Book feature is on.` Hiding is refused for the schedule of a visible provider (`Cannot hide. Fee schedule is currently in use by the following providers:` and their abbreviations) or a patient not deleted (`Cannot hide. Fee schedule currently in use by the following non-deleted patients:`), only asked about for plans. The type cannot change |
| its log, FeeSchedEdit, FKey the schedule | `NEW Fee Schedule: "S", Num:N, Type:T, Global:True, Hidden:False`; or `EDIT Fee Schedule: "S"` + ` to "S2"`, `, Global:True`, `, Hidden:True` for what changed |
| Up, Down (222, 242) | two `Update`s that swap `ItemOrder` with the neighbour **shown** |
| `RepositionFeeSched` (224), `SortFeeSched` (244) | move one row to a place; or renumber all by type then description. No log |
| `CorrectFeeSchedOrder` (260) | when the list **opens** and the numbers have a gap |
| `CleanupAllowedScheds` (637) | SecurityAdmin. `AllowedFeeSched` cleared on hidden plans; out-of-network schedules no plan names deleted; then the fees of every schedule that is gone, and the notes. No log |
| `HideUnusedScheds` (663) | hides those no plan (four columns), provider, discount plan or patient names. The program makes a database backup first. No log |
| `Insert` alone | the plan window with Legacy Blue Book (FormInsPlan.cs:2853), `GenerateAllowedFeeSchedules`. No log |

**`feeschedgroup`**: S18. **`feeschednote`** (FeeSchedNotes.cs:40-69; FRW/FrmFeeSchedNoteEdit.xaml.cs): `FeeSchedEdit`; `Please enter a date.`, `Please enter a note.`; clinics
the user cannot see are kept in `ClinicNums`; log FeeSchedEdit, FKey the schedule: `Fee schedule note added for S (note date 2026-12-22)`, or `edited`, `deleted`.

### 3.9 Coverage categories, filing codes, payer IDs, blue book rules

Permission Setup, checked where the window opens; the only log is the menu's (`Insurance Categories`, `Insurance Filing Codes`, `Payer IDs`, `Insurance Blue Book`), on every
close.

| Table | Writers | Rules | Signal |
|---|---|---|---|
| `covcat` | Edit Insurance Category Save; Up, Down (two rows, numbered by their place in the list); Reset | percent 0 to 100, blank is -1; no name check; **never deleted** (`CovCats.Delete` has no caller) | InsCats on close, not after Reset alone (bug 20) |
| `covspan` | Edit Span Save, Delete; Reset | `Codes not allowed to be blank.`; `From Code must be less than To Code.  Remember that the comparison is alphabetical, not numeric.  For instance, 100 would come before 2, but after 02.` (equal codes are allowed) | InsCats |
| `insfilingcode` | Save; Up, Down, which number the list (until 2026-12-23 opening it did); `GetOrInsertForEclaimCode` (834 reader: `MedicarePartA` `MA`, `MedicarePartB` `MB`) | delete refused on `insplan.FilingCode`: `Already in use by insplans.`; then its subtypes deleted | InsFilingCodes on close |
| `insfilingcodesubtype` | add, edit, delete, at once from the code's window (a new code is saved first) | `Please enter a description.`; delete refused on `insplan.FilingCodeSubtype`: `Already in use by insplans.` | same |
| `electid` | Edit Electronic ID Save; `UpsertFromDentalXChange`, `UpsertFromEDS` (payer lists read from a clearinghouse); `OpenPmsApiPayerList.SaveMedicaid` (Edit Payer) | `Payer ID cannot be blank.`, `Carrier name cannot be blank.`; EDS rows with ID `NULL` skipped; never deleted | ElectIDs from the lists and Medicaid; none from the edit window (bug 20) |
| `insbluebookrule` | S24 | the fixed rows only; never added or deleted | none (read each time) |

**Reset** (FRM/FormInsCatsSetup.cs:226) is refused while a visible category is missing or doubled for one of the 14 electronic categories:
`The following errors must be fixed manually:`, a line each `Duplicate category: X` or `Missing category: X`,
`Remember that any changes you make affect all current patients who are using those categories.` Then `CovCats.SetSpansToDefault` (every span of each category deleted, the
default ranges inserted: United States CovCats.cs:341-454; Canada 456-475, two named categories made when missing) and `SetOrdersToDefault` (273-329). `SaveMedicaid` needs
CarrierEdit and logs it: `Clearinghouse payer #N: payer IDs A, B marked Medicaid.` (or `no longer marked Medicaid.`).

### 3.10 Claim forms (permission Setup; signal ClaimForms on close)

`ClaimForms.Update` (136) deletes every item, inserts them again, then saves the form. `Insert` (87) with items: Copy of an internal form (a resource of the program), Duplicate,
Import from an XML file; Add inserts an empty form first and deletes it on Cancel. `Delete` (151) refuses when `insplan.ClaimFormNum` or `provider.ClaimFormNum` uses it:
`Claim form is already in use.`, or `Claim form is already in use. It is the default claim form of these providers: A, B`. `You must enter a description first.` An item added or
edited in its own window is written **at once** (FormClaimFormItemEdit.cs:376-378), so a cancelled form keeps the item edits. Set Default writes the preference. No log but the
menu's.

### 3.11 Clearinghouses and their credentials (permission Setup)

- **Save** (FRM/FormClearinghouseEdit.cs:737): the practice's row (`Insert`, then its own number in `HqClearinghouseNum`; or `Update`), then the clinics' rows as a list
  (`Crud.Sync`). A clinic row holds only what differs: a value equal to the practice's is saved blank; all rows of one clinic get the same values. Security log Setup for each
  change of XConnect: `XConnect enabled for clearinghouse D, clinic A` (`disabled`; `Headquarters` for the practice's row). Then the checkboxes' preferences and
  `DxcPartnerIdentity.Save` (a setting of the program). Signal ClearHouses when the list closes.
- Checks, in order, lines 483-609 (`Description cannot be blank.`, the ISA and GS rules, `Sender TIN is required.`, `Sender Name is required.`,
  `Sender telephone must be 10 digits with no punctuation.`). The folder checks are the workstation's and stay in the window.
- **Delete** (BIZ/Clearinghouses.cs:298): the row and its clinics' rows, no in-use check; the dental and medical default preferences set to 0 when they named it (not the
  eligibility one since bug 19: `ClearDefaults`).
- **`LastBatchNumber`** (109): +1; after 999 comes 1 (Canadian format: after 999999). With claims served only the API advances it, and an edit must never write it.
- **Credentials.** `LoginID`, `LocationID` and `Password` are columns. The password is stored as `osd1$...` (`Secrets.ConcealClearinghouse`), whose key is fixed **in the source**
  (CodeBase/Crypto/SecretBox.cs): obscurity, already on the roadmap's list. The program opens it into its cache; a value it cannot open reads as blank. For the API: `Password` is
  **write only** (absent keeps it, `""` clears it, a value replaces it); no answer, event, log or error carries it; answers have `HasPassword`. `LoginID` is answered only to a
  caller with Setup. While Legacy Open Dental claims is on, the workstations send through the old connections and must read the column, so the API stores the program's format
  then; with claims served nothing uses these credentials (the API's connection has none).

### 3.12 Verification (`insverify`, `insverifyhist`)

- One row per plan (`VerifyType` 1, `FKey` the plan) and per coverage (2, the patient plan), made with them. `Upsert` on an existing row **blanks** it (InsVerifies.cs:163-168).
  The row used is the latest `DateLastVerified`, then the highest number (130).
- **Assign** (user, note, `DateLastAssigned` now), **Set Status** (`DefNum`; the note when the dialog's OK; `DateLastAssigned` now), **Assign to User** (keeps the note): one
  `Update` per row, both rows of a combined line (FRM/FormInsVerificationList.cs:722-1073).
- **Verify** (512): hours worked out (`SetTimeAvailableForVerify`; bug 6, fixed), `DateLastVerified` today, then `InsVerifyHists.InsertFromInsVerify` (InsVerifyHists.cs:50): with
  `InsVerifyFutureDateBenefitYear` (type 1) or `InsVerifyFutureDatePatEnrollmentYear` (type 2) and an appointment, the date is the appointment's; a history row with the values
  **as assigned** and `VerifyUserNum` the acting user; then user, status, note and assignment date blanked.
- **On opening the list** (86; `CleanupInsVerifyRows` 523): assignments over 30 whole days old, without a scheduled or complete appointment in the window's days, are blanked. No
  log.
- Permission `InsuranceVerification`. No security log and no signal anywhere.
- `TryBatchPatInsVerify` (610) has no caller but tests: the API's insurance check replaced it, and with it `ValidatePlanDates`, `InsVerifySetStatus`, `InsVerifyOnVerify`,
  `CreateInsuranceAdjustmentIfNeeded`.

**An adjustment from the payer's answer** (`CreateInsuranceAdjustmentIfNeeded`; not built in the API yet). The program's method must not be copied: bug 74. The rule for the API:

- **Adjustment = what the insurance box shows as left, less what the payer says is left.** The box's figure is the maximum less what is already counted: payments received, adjustments and what is pending on claims. So for one
  maximum: (maximum - payer's remaining) - what is already counted. The deductible goes the same way, by the box's deductible that is left.
- Nothing is made when the result is zero or less. The payer then has more left than the program: a claim it has not worked on yet, or an amount entered here in error. The check says so, and nobody's figures change.
- No figure is made up: without a maximum (or deductible) in the plan, or without the payer's remaining amount for the person's general maximum (or deductible), nothing is made.
- **With several maximums, the one that the box shows, with the patient's history.** One without a category also counts orthodontics that has no limit of its own; one on General does not. So the lower amount need not be the one with less left.
  An adjustment has no code and comes off both.
- A limit of its own that is separate from the yearly maximum ([yearly-maximum-mark.md](yearly-maximum-mark.md)) is not in what is counted.

| Maximum | Counted already | Payer's remaining | Adjustment | The program's method |
|---|---|---|---|---|
| $1,500 | nothing | $1,100 | $400 | $400 |
| the same, checked again | that adjustment, $400 | $1,100 | none | $400 once more |
| $1,500 | $400 paid | $1,100 | none | $400 |
| $1,500 | $250 paid | $1,100 | $150 | $400 |
| $1,500 | $300 pending on a claim | $1,200 | none (the payer has worked on the claim) | $300 |
| $1,500 | $300 pending on a claim | $1,500 | none (the payer has not) | none |
| $1,500 | $400 paid | $1,300 | none; the check says that the figures differ | $200 |
| $1,500 without a category, $1,000 on General | $700 paid for orthodontics: $800 and $1,000 left, the box shows $800 | $800 | none | $200 |
| the same | the same | $500 | $300 | $500 |
| $1,000, and $800 for implants marked as separate | $600 paid for an implant | $1,000 | none | none |
| Deductible $50 | $20 applied | $30 | none | $20 |

### 3.13 Discount plans, pending insurance, maintenance

- `discountplan`: S21, S22. `discountplansub`: S19, S20, S22. No signal.
- `inspending`: `Insert` from an eForm (`EFormImport.cs:731` automatic, `FormSheetImport.cs:3792`), skipped when the same is on file, security log EFormImport
  `Pending insurance created from eForm #N (D): ...`; `Update` (InsPlanEdit; log InsPlanEdit `Pending insurance 'C' edited.`); `Delete` (InsPlanEdit;
  `Pending insurance 'C' (subscriber ID X) deleted.`); `Convert` (S13); `DeleteForPatient`. Every save normalizes and validates (InsPendings.cs:97-127): `A patient is required.`,
  `A subscriber is required.`, `The subscriber ID is blank.`, `The patient is the subscriber, so the relationship must be Self.`,
  `The relationship is Self, so the subscriber must be the patient.`; gone: `This pending insurance was already converted or deleted by another user.`
- **Database Maintenance** (BIZ/DatabaseMaintenances*.cs), Fix, each with its `dbmlog` rows: `BenefitsWithExactDuplicatesForInsPlan` (1573), `CanadaCarriersCdaMissingInfo`
  (1924), `DiscountPlanSubWithInvalidDiscountPlanNum` (4208), `FeeDeleteDuplicates` (4698), `FeeDeleteForInvalidProc` (4742), `FeeScheduleHiddenWithPatient` (4861),
  `InsPlanInvalidCarrier` (5094), `InsPlanNoClaimForm` (5558), `PatPlanDeleteWithInvalidInsSubNum` (6967), `PatPlanDeleteWithInvalidPatNum` (7003), `PatPlanOrdinalZeroToOne`
  (7082), `PatPlanOrdinalTwoToOne` (7121), `InsVerifyRedundantEntries`, `InsPendingWithInvalidPatient`; and `DatesNoZeros` and `TablesWithClinicNumNegative` over every table.
  `ClaimWithInvalidInsSub`, `InsPlanInvalidNum` and `InsSubNumMismatchPlanNum` are already `runClaimsMaintenanceCheck`'s, writes to this area's tables included.

### 3.14 Writers with no caller (leave unreachable or remove; never moved)

`CanadianNetworks.Insert`, `Update`; `CovCats.Delete`; `ClaimFormItems.Delete`; `SubstitutionLinks.Insert`, `Update`, `Delete`; `InsBlueBooks.Insert`, `Update`, `Delete`;
`InsBlueBookLogs.Update`, `Delete`; `InsBlueBookRules.Insert`, `Delete`; `FeeScheds.Sync`; `Fees.DeleteNonHQFeesForSched`; `FeeSchedNotes.DeleteForFeeSched`;
`InsVerifyHists.Delete`; `ClaimForms.InsertInternalIfMissing` (tests only); the batch verification of 3.12. `Fees.ImportTrojan` is named only in comments.

## 4. Saves

Each is one operation (names in section 5). "Then" is the program's order; the API makes every check first, holds a lock named by the plan, carrier or patient, and is safe to
repeat.

### S1. Add Insurance (MOD/ControlFamily.cs:2838) → `addPatientInsurance`

Refused with a discount plan: `Cannot add insurance if patient has a discount plan.` No permission is checked. The rows are written **before** the plan window opens, because its
child windows (adjustments, history, benefits, substitution codes) need their numbers; Cancel takes them back (S3). Keep it so.

1. New plan only: `insplan` with the subscriber's `EmployerNum`, `PlanType` `""`, everything else empty (`CarrierNum` 0); its edit log and verification; `inssub` (`SubscriberID`
   the subscriber's `MedicaidID`, `ReleaseInfo` true, `AssignBen` from `InsDefaultAssignBen`); the default benefits (3.6), each logged.
2. `patplan` at the end of the order, `Relationship` Self; verification; patient log.
3. The window opens with `IsNewPlan` and `IsNewPatPlan` and fills the practice's defaults, which are saved only with OK: `PlanType` `p` with `InsDefaultPPOpercent`, `CobRule` from
   `InsDefaultCobRule`, `ClaimsUseUCR` with `InsDefaultShowUCRonClaims` (category percentage only), the claim form `DefaultClaimForm`. Any plan without a claim form, new or not, is shown
   with the default one and so saved with it.
4. After OK: security log PatPlanCreate on the patient `Inserted new PatPlan for patient: plan #81`; `TreatPlans.UpdateTreatmentPlanType` (M-E). Both go into S2 when
   `IsNewPatPlan`.

### S2. Edit Insurance Plan, OK (FRM/FormInsPlan.cs:3048) → `saveInsPlanEdit`

**Who sends what.** The window saves with no permission at all: the coverage and the subscriber always. The API checks by what is sent: a part sent without its permission is
`403`; the program leaves out what its user may not change.

| Part | Permission | Today |
|---|---|---|
| plan fields, benefits, carrier, employer, "for all" or "create new" | InsPlanEdit | the plan regions are skipped without it; a **new** plan's pick from the list still works (region 5a) |
| carrier fields | also CarrierEdit and CarrierCreate | the boxes are disabled (427, 626) |
| ortho fields of the plan | also InsPlanOrthoEdit | the tab is disabled (467) |
| another subscriber | InsPlanChangeSubsc | 1309; then `ValidateNoKeys` not strict, refused `Not allowed to change.` + its words, or only warned with `SubscriberAllowChangeAlways` |
| `AssignBen` | InsPlanChangeAssign | 3114 |
| the two "last verified" dates | InsuranceVerification | read only (252) |
| another plan picked for existing coverage | InsPlanPickListExisting | 967 |

**Checks against a change made elsewhere**, in order (3051-3069, 2494-2616). All become one `If-Match` on `getInsPlanEdit`'s ETag plus the questions marked Q:

1. The patient plan is gone: `This plan was removed by another user and no longer exists.`
2. The plan to update is gone: `The selected insurance plan was removed by another user and no longer exists.  Open insurance plan again to edit.`
3. The subscriber's plan is gone: `The subscriber's insurance plan was merged by another user and no longer exists.  Open insurance plan again to edit.`
4. The plan's `SecDateTEdit` moved since the window opened or the plan was picked (OpenPmsDental/Logic/InsPlanEditCheck.cs):
   `This insurance plan was changed in another window or on another computer after this window opened, so it was not saved. Close this window and open the
   plan again to see the changes, then make your edits again.` The stamp is the plan's row only: a change of its **benefits**, subscriber or coverage is not seen and is
   overwritten. The ETag must cover the plan, its benefit rows, the subscription and the patient plan; it answers `412` in these words.
5. Employer and carrier changed or combined meanwhile (Q with InsPlanEdit, a refusal without): the seven texts at 2508-2608. When neither was touched, the database's value is
   kept, silently (1885-1913, 2719-2738).

**Validation** (2634-2914), in order: `Please fix data entry errors first.`; Canada's plan flag rules (2643-2666); `Subscriber ID not allowed to be blank.`;
`Carrier not allowed to be blank.`; `Relationship to Subscriber is not allowed to be blank.`; the two copay amounts; hidden schedules (Q:
`The selected Fee Schedule has been hidden. Are you sure you want to continue?` and its three likes);
`Fixed Benefit insurance plans require a Fixed Benefit Amounts fee schedule to be selected.`;
`PPO Fixed Benefits Fee Schedules can only be assigned to PPO Fixed Benefits plan types. Please make a valid selection from ` + the label. **Other questions:** the blue book data
of the plan will be deleted (3071; when the Blue Book is on and the plan stops being category percentage or stops using it; not for a new plan that was not picked); the carrier's
**name** changed and the plan has received claims (2927:
`There are N received claims for this insurance plan that will have the carrier changed.  You should NOT do this if the patient is changing insurance.  Use
the Drop button instead.  Continue?`, counting the plan's claims for "all" and from the list, else this subscription's). The API asks them as `409` `question` with `Answers`, as
claims does.

**Found or made while validating:** the employer by name (`Employers.GetEmployerNum`, M-C); the carrier (`GetIdentical`); with Legacy Blue Book, a new category percentage plan's
out-of-network schedule of the carrier's name (2841-2857). The program makes them after the last question
(bug 24, fixed): the carrier first, then the employer, then the schedule. The API does the same.

**The writes, in order:**

1. `AssignBen` changed: InsPlanChangeAssign on the **new** subscriber `Assignment of Benefits (pay dentist) changed from checked to unchecked for plan C` (3119).
2. The patient plan (3136): `SetOrdinal` when the position was changed, else the database's position kept; `IsPending`, `Relationship`, `PatID`; the "last verified" date, when
   changed, as a Verify with that date (3.12); patient log unless new.
3. The plan, by region (table below), the picked plan's insurance history moved first when History was used (`UpdatePlanNumForInsHist`, `reassignClaimReferences` `InsHistPlan`).
4. With the plan, in the same step: the benefits, `UpdateList(old, new)`, the substitution codes when edited, and for a plan of its own copies of the links and the
   billing overrides (`insplanpreference`); a discarded new plan's edit logs are deleted.
5. The benefits' "last verified" date, when changed, on the plan now used; a plan without a verification row gets one (bug 15).
6. The subscription (3463-3478): `inssub`; another subscriber: InsPlanChangeSubsc on the patient `Subscriber changed from patient #A to patient #B`; `SynchPlanNumsForNewPlan`
   **always**, changed or not; estimates for the subscriber's patients; patient log.
7. The carrier's number changed (3491): when its name did, InsPlanChangeCarrierName (FKey the plan) `Carrier name changed in Edit Insurance Plan window from A to B` (`blank` when
   empty); always CarrierEdit with the lines of 3.7.
8. `FeeSched` changed from one not 0: InsPlanEdit `The fee schedule associated with plan #81 for the carrier C was changed from S1 to S2`; any column changed: InsPlanEdit
   `Plan #81 for the carrier C has changed.` (FKey the plan, previous date the plan's stamp).
9. The blue book (3533): category percentage with `IsBlueBookEnabled`: `GroupNum` and `CarrierNum` of the plan's rows; else they are deleted.
10. With InsPlanEdit: estimates for the plan's other patients with an appointment from today on; a failure is only shown:
    `The insurance plan was saved, but the estimates of the appointments of other patients on this plan could not be updated.`
11. On close (3582): `Appointments.UpdateInsPlansForPat` when the position, carrier, plan's `IsMedical` or coverage changed or anything is new, and for everyone the subscription covers when it moved to another plan (bug 29); new primary coverage with a
    `BillingType` on the plan, PatientBillingEdit and `PatInitBillingTypeFromPriInsPlan`: the patient's billing type, its log and the automation trigger (M-C, M-A).
12. In the Family module (389, 3374): a coverage left with the same position as another is moved to the first free one. `SetOrdinal` never leaves one: part of step 2.

**The plan's regions**, as fixed (bugs 1 to 4, 26 to 28, 30 and 31): `InsPlanEditSave` (OpenPmsDentalBusiness/Logic/InsPlanEditSave.cs) decides and writes; `GetWrite` is the table below.
"Picked" is a plan chosen with Pick From List, so it is not the plan the window opened on. "Changed" is a column of the plan that differs (`InsPlans.AreEqualValue`, 44 columns),
**or** a benefit of the plan (`PatPlanNum` 0) or a substitution code added, changed or removed. The patient's own benefits do not count. "Others" are the subscriptions on the plan shown
besides the one edited, counted when Save is pressed.

| New plan | Picked | Changed | For all / create new | Others | Written |
|---|---|---|---|---|---|
| (from the list, no subscriber) | | yes | | | the plan updated, for everyone on it |
| yes | no | yes | | | the new plan updated |
| yes | yes | no, or yes with for all | either | any | the empty new plan deleted first (`InsPlans.Delete`, no subscriber, no logs), its edit logs too; the **picked** plan updated when changed; the subscription to it |
| yes | yes | yes | create new | any | the empty new plan takes the picked plan's values as changed; copies of its benefits, substitution links and billing overrides; the default benefits deleted; the picked plan stays |
| no | yes or no | no | either | any | none; the subscription to the plan shown |
| no | yes or no | yes | for all | any | the plan shown updated, for everyone on it |
| no | yes or no | yes | create new | 0 | the plan shown updated |
| no | yes or no | yes | create new | 1 or more | a **new plan** inserted for this subscription, with copies of the benefits, substitution links and billing overrides of the plan **shown**; that plan and the others keep theirs |

In every row changes of the patient's own benefits are saved too. Without InsPlanEdit only the pick is saved. "Blank Plan" empties the plan the window opened on: its benefits are deleted, never those of a
plan picked before it (bug 27).

- `InsPlans.Delete` refused for the empty new plan: its message, then InsPlanEdit `FormInsPlan region 5 delete validation failed.  Plan was not deleted.` (`6` when the plan was changed, `5a`
  without InsPlanEdit), and the window closes with the patient plan saved and nothing of the plans written. The API refuses before any write.
- The radio "Create new plan if needed" is the default unless `InsurancePlansShared`. The count shown is the plan's subscriptions but this one.
- **What the service must reuse:** the insert of a plan of its own is `plan_sync::split` with other changes; steps 6, 9, 10 are `sync_plan_nums`, `blue_book`, `compute_estimates_for`. One
  function for the window and for the payer's answer.
- **Failure half way.** Today the plan's part shows `Error Code 4.  Please contact support` with the rest unsaved, the later parts their own number; Save can be pressed again. The API records the step reached, as `api_plan_split` does, and a
  repeat with the same Idempotency-Key goes on from it.

Answer: the plan, subscription and patient plan as saved with a new ETag, `BenefitNum`s, the carrier, `PatNumsRecomputed`, and warnings (step 10).

### S3. Cancel of new insurance (3612-3637) → `cancelNewInsPlanEdit`

New plan: `InsSubs.Delete` (its checks), `InsPlans.Delete` without logs, `DeletePreInsertedLogsForPlanNum`, the adjustments. Refused: the message, and InsPlanEdit
`FormInsPlan_Closing delete validation failed.  Plan was not deleted.`, everything kept. New coverage: `PatPlans.Delete`. An abandoned window (a crash) leaves an empty plan
today; the API may clear a new edit never saved after a day: not today's behaviour, so not built without the owner.

### S4. Drop (1679) → `deletePatPlan`

Refused with a claim of the patient for the plan dated today: `Please delete all of today's claims for this patient before dropping this plan.` A plan without a carrier only
asks. **No permission is checked.** Then `PatPlans.Delete` (3.5); InsPlanEdit on the patient, FKey the plan, `The insurance plan for the carrier C (plan #81) was dropped.`;
patient log `DELETED`; the appointments' plans. The offers after a payer's answer (add a popup) stay in the window.

### S5. Delete in Edit Insurance Plan (1606) → `deleteInsSub`, `deleteInsPlan` (InsPlanEdit; `If-Match`)

Other subscriptions on the plan: this one deleted (`InsSubs.Delete`), InsPlanEdit `The subscriber N with the Subscriber ID X (plan #81) was deleted.` (N is the name: question 2).
From the list with subscribers: `Subscribers must be removed individually before deleting plan.` The only one, or none: `InsPlans.Delete`,
`The insurance plan for the carrier C (plan #81) was deleted.` Both: every patient of the subscription gets `UpdateInsPlansForPat`; the patients are
read before the delete (bug 25). The other subscriptions are counted when Delete is pressed (bug 32).

### S6. Substitution Codes → part of `saveInsPlanEdit`

The window hands the edited list back and the plan window saves it with the plan (bug 28), so Cancel there leaves the codes, and with "create new" they go to the new plan. `saveInsPlanEdit`
takes the list; `replaceInsPlanSubstitutionLinks` (the plan's links as a list with `If-Match`; the duplicate refusal of 3.6; InsPlanEdit) is for other clients. The answer to its question (exclude all) only sets
the plan window's checkbox.

### S7. Edit Carrier → `createCarrier`, `updateCarrier`, `deleteCarrier` with 3.7's logs, checks and signal.

### S8. Combine plans (FRM/FormInsPlans.cs:188) → `mergeInsPlans` (`IntoPlanNum`, `PlanNums`; InsPlanMerge)

Before: another computer's merge is refused `Merging is already in progress from workstation X. Please wait for them to complete and try again.` (the preference; the API's lock
replaces it, bug 16); at least two; the differences between the plans shown; the blue book question
(`Plans that have 'Use Blue Book' checked and a PlanType of Category Percentage that are merged into a plan ...`, when the Blue Book is on and the kept plan is not eligible). For
each plan but the kept one:

1. `appointment.InsPlan1`, `InsPlan2`; the plan's benefits deleted, each logged; `insbluebook` to the kept plan with its carrier and group when it is eligible, else deleted;
   `inssub.PlanNum`; `payplan.PlanNum`; `insplanpreference`: the overrides the kept plan has none of its own for move to it,
   the others are deleted; then the claims area's `Plan` reassignment.
2. `InsPlans.Delete` without its subscriber (its checks can refuse only on what changed meanwhile: the message is collected, InsPlanEdit
   `InsPlan Combine delete validation failed. Plan was not deleted.`).

An unexpected failure stops it: the plans merged until then stay merged and are logged, the preference is cleared (bug 16), and the window says to combine the rest again. The code is
`InsPlans.Merge`. Then InsPlanMerge, once: `Merged plan #5, plan #9 into plan #81`. No estimates ("Eliminated in 5.0 for speed"), no signal. The API makes the checks for every plan before the
first write.

### S9. Move Subscribers (FRM/FormSubscriberMove .cs:68) → `moveInsPlanSubscribers` (InsPlanChangeSubsc)

`Please pick a valid plan to move subscribers from.`, `... to.`, `Can not move a plan into itself.` Refused as a whole when a patient plan of a **subscriber's own** list has a
claim on the plan dated today:
`Before changing the subscribers on the insurance plan being moved from, please delete all of today's claims related to the insurance plan being moved from
for the following patients:` with `#PatNum name` lines. For every subscription of the plan: a **new** `inssub` on the other plan (its dates, `BenefitNotes`, `SubscNote` blank),
the old one kept; its patient plans pointed at the new one, their own benefits deleted (no logs); estimates (3.2). A subscription covering nobody is copied too but not counted.
The old plan is hidden (edit log). InsPlanChangeSubsc `Subscribers moved from plan #5 to plan #81`. Minutes long: run it as S17's runs do.

### S10. Combine Carriers (FRM/FormCarriers.cs:344) → `combineCarriers` (`IntoCarrierNum`, `CarrierNums`; InsCarrierCombine)

The mismatch warning stays in the window. Then (Carriers.cs:497): `insplan.CarrierNum`; `insbluebook.CarrierNum`; `etrans` (claims area, a carrier it refuses is kept); the plans'
edit logs (`CarrierNum`, old to new); the kept carrier gets the union of `PreAuthCodes` (edit log); `automationcondition.CompareString` of Carriers Match conditions (M-A); the
carriers deleted, each logged. InsCarrierCombine `The following carriers were combined into 'K': 'A', 'B'`. Signals Carriers and Automation. The clearinghouse payers that name a
combined carrier are the API's own data: the operation moves them too.

### S11. Super family insurance (MOD/ControlFamily.cs:1870), S12. Sheet import and Add Many Patients → `coverPatients`

One operation covering patients on a plan and subscription, found or made: `Carrier` (number, or name and phone), `Plan` (number, or group, employer, type, with the default
benefits), `Subscriber`, `SubscriberID`, and per patient `Relationship`, `Ordinal`, `ReplacesPatPlanNum`.

- **S11**, per family member not yet covered: a subscription of their own (`SubscriberID` the `MedicaidID`, `ReleaseInfo` and `AssignBen` as the super family guarantor's), a
  patient plan at the end, estimates, `HasIns`, appointments. One log, PatPlanCreate on the guarantor
  `Inserted new PatPlans for each family member of the super family guarantor.` A member without a `MedicaidID` opens the plan window (S2) instead.
- **S12 sheet** (FRM/FormSheetImport.cs:2839): a picked plan's subscription reused or made; the questions (carrier, employer, subscriber, ID, group) before the call, so nothing
  is written on Cancel (bug 18); a new plan with `InsDefaultPPOpercent`, the row's carrier, group and employer, default benefits; the old coverage at that position removed
  (`DeleteNonContiguous`); the new one there; estimates, `HasIns`. No security log of its own.
- **S12 Add Many** (FRW/FrmPatientAddAll.xaml.cs:3008-3263): two plans at most, with `InsDefaultShowUCRonClaims` and `InsDefaultCobRule`; its own default benefits (3.6); up to
  five patients; the positions its rules choose; `HasIns`; PatPlanCreate on the guarantor `Multiple PatPlans created when adding multiple patients.` The rest of that save is
  M-C's: one operation there, which calls this one's function.

### S13. Convert pending insurance (InsPendings.cs:294) → `convertInsPending` (specified)

As specified, with: permissions as bug 7's fix; `CarrierCreate` log `Carrier 'C' created from pending insurance.`; InsPlanCreate, FKey the plan,
`Insurance plan for carrier 'C', group G created from pending insurance.` and `Subscription to 'C' with subscriber ID X created from pending insurance.`; PatPlanCreate
`Insurance 'C' added from pending insurance.`; InsPlanEdit `Pending insurance 'C' converted to insurance.` for each entry; an entry whose patient already has the subscription
only loses its row, with the note `N: already had this insurance; pending row removed.`; signal Carriers. Refusals in order: `Validate`'s; gone;
`A carrier name is required to create a carrier.`; `The selected carrier no longer exists.`; `The selected plan no longer exists.`;
`The selected plan belongs to a different carrier.`

### S14. X12 834 import (OpenPmsDental/Logic/EtransL.cs:535-927) → `importInsPlanMember`, one call per member and coverage

For each member: the patient, then the employer the file names (`createEmployer`, unless one of its name, phone and address is there), then the coverage. A refusal at one of them names the member in the result and leaves them in
the file; the import goes on with the next member, or stops when the service does not answer (bug 73).

The program reads the file, matches the patient and shows the preview; importing needs InsPlanEdit, asked in both windows before anything is written. (Which plan is meant: bugs 8, 35, 36 and 38.) Per coverage: the carrier by name and tax ID, or made (CarrierCreate
`Carrier 'C' created from Import Ins Plans 834.`); the subscription by ID and carrier name in the family, one that covers the patient first, and
of those one whose plan does not contradict the file; the plan the subscription is on; without a subscription a plan whose compared columns equal the imported ones, else one that only lacks the filing code or
employer, else a new one (all other columns empty, the default claim form); the patient plan.

**A contradiction** is another group number, filing code or employer than the plan the subscription is on (RULES-B, B8). What the file leaves out contradicts nothing, nor does a filing code or employer the plan does not
have yet, nor another employer row of the same name; a plan without a group number differs from a file with one. Then nothing of this coverage is written: no plan, no subscription, no patient plan, no log line, also
with maintenance code 002, and "drop existing" leaves it alone. The import goes on, and its result lists it for staff: `Last, First, Carrier: group number G1 (in the file G2)`, with `filing code` and `employer` the same
way. The names are for the screen only. The API answers the differences by column, and the program writes the line.

Without one: maintenance code 002 drops the coverage, and "drop existing" the patient's coverages not in the file. Changed plan:
edit log and `UpdateByInsPlan`; changed subscription: `DateEffective`, `DateTerm`, `ReleaseInfo` only, no patient log. Logs, source `InsPlanImport834`, FKey the plan:
InsPlanCreate, InsPlanEdit, InsPlanCreateSub, InsPlanEditSub, InsPlanAddPat, InsPlanDropPat, in the words of lines 744-924. Only a drop recomputes estimates.

### S15. Trojan (WpfControlsOD/Bridges/Trojan.cs:90, at start-up when the link is on) → `applyTrojanPlan`, `dropTrojanPlan`

The program reads the two files beside the Trojan program and asks its questions. **Update** per plan: the carrier found or made with nine fields (`GetIdentical`, no old one),
employer, `insplan` (`EmployerNum`, `GroupName`, `GroupNum`, `CarrierNum`, by SQL, **no edit log**), blue book rows, `BenefitNotes` of **every** subscription of the plan; with
"update benefits", the plan's rows deleted (not logged) and the file's inserted (logged), then estimates for its patients; `PlanNote` when chosen (edit log). **Drop** (`F` in the
deleted list): `PlanNote` gets a first line `PLAN DROPPED BY TROJAN`, `TrojanID` cleared, every patient plan dropped without a log. No permission, no security log. The file is
deleted only after every call succeeded.

### S16. Canadian carrier list (OpenPmsDentalBusiness/Misc/ItransNCpl.cs:134) → `importCanadianCarriers`

Hourly at a computer whose default clearinghouse is ITRANS 2.0, and by hand from Carriers (CarrierCreate, [2026-12-26](../decisions/owner-questions.md#six-permissions-add-user-and-the-unearned-list-2026-12-26)). The program (which alone can reach the vendor's program) sends the list; the API
inserts and updates as lines 137-258 (automatic: `UserNum` 0). Log CarrierCreate `Carrier X imported automatically.` Signal by hand only today: always. What a carrier of the list lacks stays as it is stored, or empty for a new one (bug 65).

### S17. The fee tools (FRM/FormFeeSchedTools.cs) → `startFeeToolRun`, `getFeeToolRun`, `cancelFeeToolRun`

Permission `FeeSchedEdit`, plus `FeeL.CanEditFee`'s rules for the clinic and provider chosen (the program checks only `FeeSchedEdit` in this window). A group is chosen as a
group; one clinic of a group is refused: `Selected clinic is a member of Fee Schedule Group: G and must be cleared at the group level.` (`increased`, `imported`; Copy:
`Clinic: A is a member of Fee Schedule Group: G for the selected Fee Schedule and must be copied at the Fee Schedule Group level.`).

| Kind | What it writes, in order | Logs |
|---|---|---|
| `Clear` (226) | every row of the schedule, clinic(s) and provider, past and future; no group copy, no `FKey` clearing | one ProcFeeEdit, a line per clinic `Procedures for Fee Schedule S at clinic A were all cleared.` (`at Headquarters`; bug 11) |
| `Copy` (284, FeeScheds.cs:93) | rows of the destination that start on or after the date deleted (all, with no date); then for each clinic and each fee **in effect today** in the source: the destination's row at that date updated, else inserted, with the group's others | FeeSchedEdit per fee and clinic: `Fee Schedule "S" copied to Fee Schedule "T", To Clinic "A", Proc Code "D0120", Fee "45"[, effective d], Replacing Previous Fee "40"`; an empty source: `Fee Schedule "S" copied to Fee Schedule "T".` + `  Note: Fee Schedule "S" was empty and has overwritten Fee Schedule "T".` Refused: `Fee Schedules are not allowed to be copied into themselves. Please choose another fee schedule to copy.` and the group's version |
| `Increase` (393, Fees.cs:1085) | the fees in effect on the base date (default today), amounts 0 and -1 left out, times 1 + percent/100, rounded to 0 places (half away from zero) or 1 or 2 (half to even). No new date: rows in effect today changed in place, the others written as rows dated today; a date: the row at that date updated or inserted | per fee: ProcFeeEdit `Procedure: C, Fee: $n, Fee Schedule: S[, effective d], at clinic: A, for provider: P. Fee increased by 5.00% using the increase button in the Fee Tools window.`; LogFeeEdit `Fee Updated`. `Percent must be between -99 and 99.` |
| `Import` (651, Fees.cs:999) | the client sends the lines (code, amount, start date); first of a repeated code and date wins, unknown codes skipped, a blank amount deletes that date's row | per fee: `Procedure: C, Old Fee: $m, New Fee: $n, Fee Schedule: S[, effective d]. Fee changed using the Import button in the Fee Tools window.` (`Fee deleted using ...`); LogFeeEdit `Fee changed`, `Fee deleted` |
| `CopyCode` (1009, Fees.CopyToCode.cs:36) | in each schedule where the first code has fees (or one schedule), the second code gets exactly its rows: extra rows deleted first, then inserted or updated; no group copy | per row, texts at lines 77-111; a user restricted to clinics: `Copy Code changes the fees of every clinic. It needs a user who is not restricted to clinics.` |
| `UpdateFees` (723, `Procedures.GlobalUpdateFees`) | `procedurelog.ProcFee` of treatment planned procedures, by clinic: M-B's table, no estimates | none |
| `UpdateWriteoffs` (801, FeeScheds.cs:279) | per clinic, per patient with treatment planned procedures: `DiscountPlanAmt` (M-B), then `recomputeClaimEstimates`; with all clinics, the last one finished kept in `GlobalUpdateWriteOffLastClinicCompleted`, and the next run offers to go on from it | none |

- **Progress and cancel.** Today: a progress window, and a cancel that stops **between two SQL statements** (`ODCancellation`): Copy leaves the destination deleted and partly
  filled, Import can leave a fee without its log entries; only Increase keeps a fee and its logs together. The run answers `State` (`Running`, `Done`, `Cancelled`, `Failed`,
  `Interrupted`), `Done`, `Total`, `Message` and the counts; the window polls it every second. A cancel takes effect between two fees, each fee with its logs and group rows; what
  was written stays, and `Cancelled` says how many. Recorded difference.
- **Copy** reads the source first and writes the new rows before it deletes the ones that are left, so a stop never leaves the schedule empty. Same end state. One run at a time
  per fee schedule: `409`, naming the run. A run stopped by a restart is `Interrupted`, not resumed: staff run the tool again, which gives the same end state for all kinds but
  Increase, whose window must say how many fees were already increased.
- Finish messages: Copy Code's counts (1058-1066) from the run's answer, `Done.` for the rest.

### S18. Fee Schedule Group (FRM/FormFeeSchedGroupEdit.cs:218) → `saveFeeSchedGroup`

Users without clinic restrictions only. `Please enter a description.`, `Please select a fee schedule.`,
`The following clinic(s) already exist in a fee schedule group for the selected fee schedule:` with a line each,
`This group contains no clinics.  Clinics are required to make Fee Schedule Groups.` A new group, an empty one, or another schedule: `CopyFeeSchedule` (S17's Copy, always in
effect, provider 0) from the chosen clinic to the others, or from the default fees to all; an existing group: from its first clinic to the clinics added; removed ones keep
theirs. Then the group's row (today by the list window, after the copy). The copy's logs are S17's. Small enough to run in the call; over 20,000 fees the answer is a run.

### S19. Discount plan of a patient, Save (FRM/FormDiscountPlanSubEdit.cs:105) → `saveDiscountPlanSub`

`Cannot add discount plan when patient has insurance.` (`_listPatPlans`), `Invald plan. Please select another plan.` (sic). The row updated when the patient has one, else
inserted; DiscountPlanAddDrop on the patient `The discount plan changed to D.` or `The discount plan D was added.`; `UpdateAssociatedDiscountPlanAmts` (DiscountPlanSubs.cs:108:
`procedurelog.DiscountPlanAmt` of the patient's treatment planned procedures, M-B); the plan's note when changed (InsPlanEdit), DiscountPlanEdit
`Discount plan: D plan note changed from "a" to "b"`. Then `UpdateTreatmentPlanType` (M-E). No permission for the rest.
The operation takes no version, so the program reads the stored one just before the save and compares it with what the window read: the plan, its two dates and the patient's note each by itself. What only
somebody else changed goes as it is stored now; what both changed is refused with a message, and so is the plan's own note when somebody else changed it. A new one is refused when
the patient has a discount plan by then: the operation would change that one. A save without an answer is sent again as it was first.

### S20. Drop a discount plan → `dropDiscountPlanSub`

From the window (79), the Family module's menu (ControlFamily.cs:430: `The discount plan D was dropped.`) and **automatically** when the module shows a patient with both (3187:
every discount subscription deleted, `The discount plan D was automatically dropped due to patient having an insurance plan.`, and a message; `DropForInsurance`). The amounts set to 0 first
(in the automatic case too since bug 22); the subscriber's note, when not blank, kept as a commlog (`Subscriber note from dropped discount plan, saved copy: ` + note, the type for miscellaneous entries, M-I): asked
when dropped by hand, always in the automatic case (RULES-B, B10), from the row as it is then, so two computers do not keep it twice. The automatic drop
becomes the last step of the operations that add coverage, not a write while reading.

### S21. Edit Discount Plan (FRM/FormDiscountPlanEdit.cs:174) → `createDiscountPlan`, `updateDiscountPlan`

InsPlanEdit. `Please enter a description.`, `Please select a fee schedule.`, `Please select an adjustment type.` + CR LF +
`You may need to create discount plan adjustment types within definition setup.` Blank limits and maximum are stored as -1. Logs DiscountPlanAdd or DiscountPlanEdit with a line
per field (130-172, bug 23).

### S22. Merge discount plans (FormDiscountPlanMerge.cs:54) → `mergeDiscountPlans` (InsPlanEdit)

`You must select two different Discount Plans to merge.` Subscriptions moved, the plan deleted, DiscountPlanMerge `A merged into B`. The patients' amounts are not worked out
again (as today).

### S23. Clearinghouse → `saveClearinghouse`, `deleteClearinghouse` (3.11): the practice's row and the clinics' rows in one call.

### S24. Insurance Blue Book, Save (FRM/FormInsBlueBookRules.cs:214) → `saveInsBlueBookRules`

`Please enter a Standard Provider Fee Percent between 0 and 100.` In order: with Legacy Blue Book, `GenerateAllowedFeeSchedules` after its question (signal FeeScheds); the five
preferences (signal Prefs); each rule's `ItemOrder` (its row number), `LimitValue`, `LimitType`.

### S25. Claim form → `saveClaimForm` (create or replace, items included, `If-Match`), `deleteClaimForm`, `reassignClaimForm` (3.10). The items' own windows keep their edits in memory until the form's OK (recorded difference).

### S26. Verification list → `assignInsVerifies` (rows, user, status, note), `verifyInsVerify` for each row or both, `clearExpiredInsVerifies` (3.12); Insurance Categories' Reset → `resetCovCats`.

## 5. Operations needed

### 5.1 Where the specification is wrong today (the program is right)

| Operation | Specified | The program |
|---|---|---|
| permission of `createInsPlan`, `createInsSub`, `createPatPlan`, `updateInsSub`, `deletePatPlan`, `createDiscountPlan`, `updateDiscountPlan`, the discount subscriptions, `convertInsPending` | InsPlanCreate, InsPlanCreateSub, PatPlanCreate or InsPlanAddPat, InsPlanEditSub, InsPlanDropPat, DiscountPlanAdd, DiscountPlanEdit, DiscountPlanAddDrop | these types are for the audit trail: the security window shows no node for them (UserControlSecurityTree.cs:341-355, 582-584), and only its Set All (726-750), which grants every type at once, gives them to a group. A group set up one permission at a time is refused. Use: InsPlanEdit for plans, discount plans and conversion (with CarrierCreate for a carrier); **none** to add, change or drop coverage, a subscription or a discount subscription |
| `deleteInsPlan` | 409 while a subscriber refers to it | deletes the only subscriber with it; also refused by appointments and claim procedures |
| `deleteInsSub` | 409 while any patient is covered | drops every coverage on it; refused by claims, claim procedures, `etrans`, payment plans |
| `updateInsSub` | `PlanNum` cannot change; InsPlanEditSub | changes through the plan save; another subscriber needs InsPlanChangeSubsc and is allowed with claim procedures alone |
| `createCarrier` (served) | State two letters, ZIP a postal code | neither is checked; the second CarrierCreate entry (value lines) is missing; the tax ID and preauthorization rules are missing |
| `createInsPlan` (served) | needs a carrier; fills defaults | the program's Add makes a plan without one; the defaults are the window's |
| `createPatPlan` (served) | log text `Inserted new PatPlan for patient. InsPlanNum: 81`; other coverages moved without a patient log | `Inserted new PatPlan for patient: plan #81`; each moved coverage logged; estimates recomputed; the treatment plans' type |
| `updateInsPlan`, `updatePatPlan`, `deletePatPlan`, `createBenefit`... | estimates are recomputed by the client later | the save recomputes them (3.2) |
| `deleteClearinghouse` | 409 while a default or a carrier uses it | no check; clears the defaults |
| `updateClearinghouse` | sign-in names, `CommBridge`, `ClientProgram`, `EnableXConnect`, `ModemPort` left out | the window saves them: add them, `Password` write only (3.11) |
| `updateFeeSchedGroup`, `createFeeSchedGroup` | fees of the first clinic | the chosen clinic's or the default fees (S18) |
| `deleteInsFilingCode` | 409 while a plan **or claim** uses it | plans only |
| `createDiscountPlanSub` | `DateEffective` null is the start of the year | a blank date is stored as no date |
| `updateFee` | `Amount` and `DateEffective` | `Amount` only; groups' other clinics follow |
| `createCarrier`, `updateCarrier` name | `updateCarrier` needs InsPlanChangeCarrierName for a new name | CarrierEdit alone; the other type is only the log's |
| `updateInsVerify` | every change kept in history | only a Verify writes history |
| `listClaimForms`, `getClaimForm` | layouts set up in the client | add the writes of S25 |

### 5.2 Specified, to serve

List and get for all the tables (the windows' own reads stay until section 7 of the plan). Writes to serve as in section 6: `updateCarrier`, `deleteCarrier`, `deleteInsPlan`,
`deleteInsSub`, `updatePatPlan` (the ortho window: `OrthoAutoFeeBilledOverride`, `OrthoAutoNextClaimDate`), `deletePatPlan`, `convertInsPending` and the pending row's create,
update, delete; the coverage category, span, filing code, subtype, payer ID, fee schedule note and fee schedule rows; `createFee`, `updateFee`, `deleteFee` (Edit Fee);
`deleteFeeSchedGroup`; `createDiscountPlan`, `updateDiscountPlan`; `deleteClearinghouse`; `verifyInsVerify` (add `AptNum` and the hours, `DateLastVerified` for the plan window).
Not used by the program, for other clients only: `createBenefit`, `updateBenefit`, `deleteBenefit`, the substitution link rows, claim form item rows, `createInsBlueBookRule`,
`deleteInsBlueBookRule`. They must end in the same recompute.

### 5.3 Missing (45)

| Operation | Path | Permission | Request, checks, answer |
|---|---|---|---|
| `getInsPlanEdit` | `GET /insplans/{PlanNum}/Edit` | none (FamilyModule, ClaimView, TPModule to read) | `PatPlanNum`, `InsSubNum`; plan, subscription, coverage, benefits, verification dates, other subscriptions' count; ETag over all of them |
| `addPatientInsurance` | `POST /patplans/AddInsurance` | none | S1; `PatNum`, `Subscriber`, `InsSubNum` or a new plan |
| `saveInsPlanEdit` | `POST /insplans/{PlanNum}/SaveEdit` | by part, S2 | `OpenedPlanNum`, `ApplyTo` (`AllSubscribers`, `CreateNew`), `Plan`, `Carrier`, `EmployerName`, `InsSub`, `PatPlan`, `Benefits` (whole list), the two dates, `IsNewPlan`, `IsNewPatPlan`, `IsInsHistAdded`, `Answers`; If-Match |
| `cancelNewInsPlanEdit` | `POST /insplans/{PlanNum}/CancelNew` | none | S3 |
| `replaceInsPlanSubstitutionLinks` | `PUT /insplans/{PlanNum}/SubstitutionLinks` | InsPlanEdit | S6; If-Match |
| `setInsPlanPreferences` | `POST /insplans/Preferences` | ProcCodeEdit (checked where Edit Procedure Code opens) | code, plans, override or none |
| `mergeInsPlans` | `POST /insplans/{PlanNum}/Merge` | InsPlanMerge | S8; answers rows moved and plans refused |
| `moveInsPlanSubscribers` | `POST /insplans/{PlanNum}/MoveSubscribers` | InsPlanChangeSubsc | S9; a run |
| `combineCarriers` | `POST /carriers/{CarrierNum}/Combine` | InsCarrierCombine | S10 |
| `findOrCreateCarrier` | `POST /carriers/FindOrCreate` | CarrierEdit | `GetIdentical`, for Label and Request Benefits; `Create` false only looks |
| `coverPatients` | `POST /patplans/Cover` | none (InsPlanEdit for a new plan, CarrierCreate for a carrier) | S11, S12 |
| `importInsPlanMember` | `POST /insplans/ImportMember` | InsPlanEdit | S14 |
| `applyTrojanPlan`, `dropTrojanPlan` | `POST /insplans/Trojan...` | none today | S15 |
| `importCanadianCarriers` | `POST /carriers/ImportCanadian` | CarrierCreate by hand; none for the hourly update | S16 |
| `repairInsSubPlan` | `POST /inssubs/{InsSubNum}/RepairPlan` | none | 3.4; answers `Valid`, `Deleted`, `BlankPlan` |
| `changeInsPlansFeeSched`, `changeInsPlansPlanType` | `POST /insplans/Change...` | InsPlanEdit | 3.3; plan numbers (all checked first), the new value, blue book on or off |
| `setAllInsPlans` | `POST /insplans/SetAll` | Setup | one of `ClaimsUseUCR`, `CobRule`, `PlanType` |
| `setAllInsSubsAssignBen` | `POST /inssubs/SetAllAssignBen` | InsPlanChangeAssign | 3.4 |
| `hideUnusedInsPlans` | `POST /insplans/HideUnused` | InsPlanEdit | count |
| `generateAllowedFeeScheds` | `POST /feescheds/GenerateAllowed` | Setup | 3.3; also inside S24 |
| `reorderFeeScheds` | `POST /feescheds/Reorder` | FeeSchedEdit | the whole order with If-Match; replaces Up, Down, move, sort and the correction on opening |
| `cleanUpFeeScheds`, `hideUnusedFeeScheds` | `POST /feescheds/...` | SecurityAdmin; FeeSchedEdit | 3.8; the count. The backup before hiding stays the program's |
| `saveFees` | `POST /fees/Save` | FeeSchedEdit, ProviderFeeEdit | the grid: rows added, changed (with their stamp), deleted; duplicates refused as a whole; group rows; two logs each; one call per batch of at most 5,000 |
| `startFeeToolRun`, `getFeeToolRun`, `cancelFeeToolRun` | `/fees/ToolRuns` | FeeSchedEdit | S17 |
| `saveFeeSchedGroup` | `PUT /feeschedgroups/{Num}/Save` | FeeSchedEdit | S18 |
| `reorderCovCats`, `resetCovCats`, `reorderInsFilingCodes` | `POST .../Reorder`, `/covcats/Reset` | Setup | 3.9 |
| `upsertElectIDs` | `POST /electids/Upsert` | none (lists), CarrierEdit (Medicaid) | the connection and its rows, or the payer's Medicaid mark |
| `saveClaimForm`, `deleteClaimForm`, `reassignClaimForm` | `/claimforms` | Setup | S25 |
| `saveClearinghouse` | `PUT /clearinghouses/{Num}/Save` | Setup | S23 |
| `saveInsBlueBookRules` | `PUT /insbluebookrules` | Setup | S24 |
| `assignInsVerifies`, `clearExpiredInsVerifies` | `POST /insverifies/...` | InsuranceVerification | S26 |
| `saveDiscountPlanSub`, `dropDiscountPlanSub` | `/discountplansubs` | none (InsPlanEdit for the note) | S19, S20 |
| `mergeDiscountPlans` | `POST /discountplans/{Num}/Merge` | InsPlanEdit | S22 |
| `runInsuranceMaintenanceCheck` | `POST /insplans/MaintenanceCheck` | as `runClaimsMaintenanceCheck` | the 14 checks of 3.13, `Fix`; `DatesNoZeros` and the clinic check for this area's tables |

Events: `created`, `updated`, `deleted` of each table; a bulk change or a run emits one `<noun>.updated` without a number, "read the list again", never thousands. No event
carries a name, a member ID or a credential.

## 6. Generic or by hand

Generic (one layer, these parameters; every one with If-Match on update and delete, the menu's Setup log left to the program):

| Table | Create, update, delete | Required | In-use check on delete | Security log | Signal | List |
|---|---|---|---|---|---|---|
| `covcat` | Setup; no delete | none (`DefaultPercent` -1 to 100) | | none | InsCats | `CovOrder`, replaced whole |
| `covspan` | Setup | both codes, From not after To (ordinary text compare) | none | none | InsCats | |
| `insfilingcode` | Setup | none | `insplan.FilingCode`; deletes subtypes | none | InsFilingCodes | `ItemOrder`, replaced whole |
| `insfilingcodesubtype` | Setup | `Descript` | `insplan.FilingCodeSubtype` | none | InsFilingCodes | |
| `electid` | Setup; no delete | `PayorID`, `CarrierName` | | none | ElectIDs | |
| `feeschednote` | FeeSchedEdit | `DateEntry`, `Note` | none | FeeSchedEdit, 3.8 | none | |
| `insplanpreference` | ProcCodeEdit | plan, code | none | none | none | by code |
| `inspending` (row) | create none; InsPlanEdit | 3.13's checks | none | 3.13 | none | |
| `discountplan` | InsPlanEdit; no delete | description, schedule, adjustment type | | field lines (S21) | none | |
| reads only: `canadiannetwork`, `insbluebook`, `insbluebooklog`, `inseditlog`, `inseditpatlog`, `insverifyhist` | | | | | | |

`feesched` is generic with a hook (the hide checks, the type, the group rule, its log line). `carrier` is generic with a hook (Canada, codes, two logs, delete's words).

By hand: `insplan`, `inssub`, `patplan`, `benefit`, `substitutionlink`, `insverify`, `fee`, `feeschedgroup`, `discountplansub`, `clearinghouse`, `claimform` with its items,
`insbluebookrule`. One shared helper must exist first: the edit log writer of 3.1, by table, from the row before and after. The service has it twice for two tables
(`plan_sync.rs`, `payer_history.rs`) and once for new rows (`routes/core/insurance.rs`): make one.

## 7. Program side

### 7.1 Where the routing goes

Built in `OpenPmsDentalBusiness/Api/InsuranceSetup` and called at the top of the business methods (`InsuranceCalls.IsRouted`): plain rows by the adapter (`Generated/ApiRowTables.g.cs`), each save with rules by a call of its own
(`InsPlanEditCalls`, `CoverageCalls`, `CarrierCalls`, `PlanTools`, `FeeCalls`, `FeeTools`, `SetupCalls.cs`, `ImportCalls`). As with claims, a business method keeps its signature and its own code stays for the tests.

- **In the business method:** `Carriers.Insert`, `Update`, `Delete`, `Combine`, `GetIdentical`; `InsPlans.Delete`, `ChangeFeeScheds`, `ChangeInsPlanTypes`,
  `GenerateAllowedFeeSchedules`, `UnusedHideAll`, `SetAllPlansToShowUCR`, `UpdateCobRuleForAll`; `InsSubs.Delete`, `SetAllSubsAssignBen`, `MoveSubscribers`, `ValidatePlanNum`;
  `PatPlans.Delete`; `SubstitutionLinks.Sync`; `Fees.SynchList`, `Insert`, `Update`, `Delete`, `ImportFees`, `SaveIncrease`, `CopyFeesToCode`; every `FeeScheds`, `FeeSchedNotes`,
  `CovCats`, `CovSpans`, `InsFilingCodes`, `InsFilingCodeSubtypes`, `ElectIDs`, `ClaimForms`, `DiscountPlans`, `InsPendings`, `InsBlueBookRules` writer.
- **The logs move with the write:** each window that writes its own security or edit log after the call (Edit Carrier, Edit Fee, Edit Fee Schedule, the fee tools, Discount Plans,
  Combine, Merge, Move, Drop, Delete, Edit Insurance Adjustment) stops when the area is on.
- **`InsPlans.Insert`, `Update`, `InsSubs.Insert`, `Update`, `PatPlans.Insert`, `Update`, `Benefits.Insert`, `UpdateList` are not routed one by one**: they refuse with the area
  on, so that a save that was missed fails a test instead of being split.

### 7.2 Windows that must change

| Window | Change |
|---|---|
| Edit Insurance Plan | `butSave_Click` collects and makes one call; `InsPlanEditSave` stays as the direct path. The window still loads from the database: at Save `getInsPlanEdit` is read and compared, part by part, with what was loaded, so that its ETag is new and a child window's own save (adjustments, history) is no conflict |
| Family module | Add Insurance, super family, the two drops, the position repair; the automatic discount drop leaves `RefreshModuleData` |
| Import from sheets, Add Many Patients | the questions first, then `coverPatients` |
| Insurance Plans, Carriers, Move Subscribers | one call, no loop in the window, no preference as a lock |
| Fee Tools | the seven runs with a polling progress window |
| Procedure Codes | the grid's list saved with `saveFees`; its two logs per fee come from the API; a refused save keeps the typed fees on the screen (today they are lost). Two people change one fee: without the API the last save wins, and nobody is told; through the API the second save is refused, "Fees were changed by someone else". The API tells the two apart by the time of the fee's last change, `SecDateTEdit`, which each save moves on by at least one second, so two saves within one second are told apart too |
| Edit Fee | a new fee is created on OK, not before the window opens |
| Fee Schedule Groups, Claim Forms, Clearinghouse | the row with its list in one call |
| Orthodontic insurance window (`FormOrthoPat`) | from the Account module: `updatePatPlan`; from the plan window it only fills the coverage, as today |
| Insurance Verification List | the clean-up through its operation; Assign, Status and Verify for all the selected rows in one call |

### 7.3 Caches and signals

Caches read again on: Carriers (8), InsCats, InsFilingCodes, FeeScheds, ClaimForms, ClearHouses, ElectIDs, Prefs, Automation (S10). Each follows the API's event of its table;
until every area has moved the API also writes the signal, **including** where the program forgets it (bug 20). `fee`, `insplan`, `inssub`, `patplan`, `benefit`, `discountplan`,
`feeschedgroup`, `insbluebookrule` are not cached between computers; an open Edit Insurance Plan learns of a change only at its save.

### 7.4 Writes on a timer, at start-up or while reading; SQL and rows outside the classes

- At start-up: Trojan (MOD/FormOpenDental.cs:758). Hourly: the Canadian list (MOD/FormOpenDentalThreads.cs:160). While reading: the subscriber repair (15 places), the discount
  plan's automatic drop, the fee schedule renumbering, the verification clean-up. With the API away these reads must not fail: the repair and the clean-up are
  skipped and logged.
- SQL or rows outside the tables' classes: `Employers.cs:300`, `Defs.cs:614`, `Patients.cs:3389`, `CodeGroupResets.cs:218`, `ProcedureCodes.cs:835`, `DatabaseMaintenances*.cs`,
  `OpenPmsDentalBusiness/Misc/TrojanQueries.cs:105-128`, `WpfControlsOD/Bridges/Trojan.cs`, `OpenPmsDental/Logic/EtransL.cs`, `ControlFamily.cs`, `FormSheetImport.cs`,
  `FrmPatientAddAll.xaml.cs`; and `Patients.SynchClonePatPlans` (Patients.cs:1085-1210).
- The rough count (tables-F) counts a message text in `ControlTreat.cs` as a writer of `fee`: it is not one. It misses the rows built in `ControlFamily.cs`, `FormSheetImport.cs`,
  `FrmPatientAddAll.xaml.cs`, `Trojan.cs`, `ItransNCpl.cs`, `OpenPmsApiPayerList.cs` and `InsPendings.cs`, which call the classes.

## 8. Ties to other areas

### 8.1 Saves that also write another area's tables

| Table (area) | Where | Until it has moved |
|---|---|---|
| `claim`, `claimproc`, `etrans` (claims, already the API's) | S2, S3, S4, S5, S8, S9, S10 | in the same call: the API uses `claims::refs` and `recompute` itself, and the program's separate calls to `reassignClaimReferences` end. The same whatever Legacy Open Dental claims says: it decides only who sends ([legacy-claims-sending.md](legacy-claims-sending.md)) |
| `appointment.InsPlan1`, `InsPlan2` (M-D) | S2, S4, S5, S8, repair, S11 | the API writes them now (`insurance::update_appointment_plans`), with the Appointment signal |
| `patient.HasIns`, `BillingType`; `employer` (M-C, wave 1) | S1, S2, 3.2 | `HasIns` is the API's now; the billing type and its log are the save's too (`c4193ac`), and the program only starts the automation; the employer by `findOrCreateEmployer` of M-C |
| `procedurelog.DiscountPlanAmt`, `ProcFee` (M-B, wave 1) | S17, S19, S20 | M-B is a prerequisite of the discount and write-off operations |
| `payplan.PlanNum` (M-J, wave 4) | S2, S8 | the API writes this column now, as `plan_sync` does |
| `treatplan` type (M-E) | S1, S19, S20 | the API, in the same call |
| `commlog` (M-I) | S20 | the API, in the same call, with the note as typed (`SubNote`) |
| `popup` (M-C) | S4 | the program after the call |
| `automationcondition` (M-A) | S10 | the API, in the same call |
| clone sync (M-C) | `Patients.SynchClonePatPlans`: coverage copied, dropped, changed to match the original | M-C's operation, calling this area's functions; until then `coverPatients` and `deletePatPlan` with `Context` `CloneSync`, estimates once at the end |
| code groups (M-B), T codes (M-B), billing type merge (M-A), employers combined (M-C), phone reformat (M-C) | write one column of this area's tables | those operations write it through this area's function (edit log included), in the same call |

### 8.2 What the service already writes here: one rule each

| Writer | Tables | Rule to keep |
|---|---|---|
| `plan_sync::set_general` (payer's deductibles and maximums) | `benefit`, `insplan.PlanNote`, logs | the list save's rule, a row changed only as read. It does **not** always change `insplan`, so an open plan window misses it today; `getInsPlanEdit`'s ETag closes that |
| `plan_sync::split` | `insplan`, `benefit`, `substitutionlink`, `insplanpreference`, `inssub`, `insverify`, blue book, `payplan` | becomes the function of S2's insert of a plan of its own |
| `payer_history::write_limits` | `benefit`, `insplan.PlanNote`, logs | same edit log helper |
| `insplans::set_cob_rule` | `insplan` | changes a shared plan or splits, as its settings say; the edit log writes the new rule by **name**, the program's bulk change by number: name for both |
| insurance check: `insverify::verified`, `problem`, `set_plan_dates` | `insverify`, `insverifyhist`, `inssub` | one Verify and one Set Status function, the hours as the service has them (bug 6). `set_plan_dates` writes no patient log, as the program's batch did not; use the helper from now on |
| claims: `allowed_fees` | `fee` | use one insert and one group function (it has its own copies), with the duplicate check |
| claims maintenance | `insplan`, `inssub`, `patplan`, `benefit`, `insverify` | stays; shares the insert functions |
| patient registration (`routes/patient/register.rs`) | plan, subscription, pending coverage; a placeholder carrier | uses `createInsPlan`, `createInsSub`, `createPatPlan` internally: keeps working when their permissions change, and must recompute estimates like the others |
| Merge Patients | `inssub`, `patplan`, `inspending`, `discountplansub`, patient log | unchanged |

## 9. Bugs found

Each bug is fixed once (owner, 2026-12-22): in the program now, **Fixed**, where it lost or misdirected data or money, stopped staff, or is in code that stays (windows, imports, printing,
computed values); **Fixed in the API**, not in the program, where it is minor and only in saving code that the API's operation replaces: that line is what the API builds and
tests. Line numbers are those of the code before the fixes. The program's part is in [the port note](../port-notes/BUGS-INSURANCE.md).

1. **"Create new plan if needed" with only benefits changed changes the shared plan for everyone.** `AreEqualValue` compares no benefit, so region 7 runs
   (FormInsPlan.cs:3291-3312) and `UpdateList` writes the shared plan's rows (3457). Question 1.
    **Fixed**: this subscription gets a plan of its own, with the changed benefits, and the shared plan and its benefits stay (S2's table). Substitution codes count as well as benefits; the patient's own benefits do not.
2. **A picked plan with exactly one other subscription counts as "the only subscriber".** `GetSubscriberCountForPlan` takes one off although this subscription is not on that plan
   (InsSubs.cs:345, FormInsPlan.cs:676-679), so "create new" changes the other person's plan (3338). F
    **Fixed**: the count leaves out this subscription by its number, and Save counts again.
3. `AreEqualValue` leaves out `RxBIN`, `CanadianDiagnosticCode`, `CanadianInstitutionCode` and `SopCode` (InsPlans.cs:173-213): a change of only the first three, which the window
   edits (2713, 2887; `RxBIN` only with the EHR feature on), is not saved, but is logged as changed (3520). F
    **Fixed**, `SopCode` too; an empty code equals none. The 834 import leaves these four out of its comparison, as before.
4. The new plan of region 9 gets the substitution links of the plan the patient had, not of the picked one (3358); region 6's "create new" copies none (3264-3276). F
    **Fixed**: both take the links, and the billing overrides (30), of the plan shown.
5. A deleted or merged plan's `substitutionlink` and `insplanpreference` rows stay (InsPlans.cs:1333-1352, 1356-1417). F: delete them.
    **Fixed in the API**, not in the program: `deleteInsPlan`, the delete of the empty new plan and `mergeInsPlans` delete the deleted plan's `substitutionlink` and `insplanpreference` rows before the plan itself (nothing rolls back; a merge moves the overrides first: bug 23 of [setup lists part 1](api-setup-lists-1.md), fixed in the program, S8). No log.
6. The hours available for verification use the two day settings swapped: `SetTimeAvailableForVerify` takes benefit days then enrollment days (InsVerifies.cs:19), its callers
   pass enrollment then benefit (783; FormInsVerificationList.cs:549, 555). The service has it right. F
    **Fixed**: both callers name the days they pass.
7. **Pending insurance can be converted only by a group made with Set All**: the window needs PatPlanCreate, and InsPlanCreate for a new plan (InsPendings.cs:273-287,
   FrmInsPendingReview.xaml.cs:311), which the security window cannot grant one by one. F: InsPlanEdit, with CarrierCreate for a new carrier.
    **Fixed** before this list was worked through (f6ffbc0be): InsPlanEdit, with CarrierCreate for a new carrier (`InsPendings.GetPermissionsForConvert`).
8. 834 import: a new plan's `FilingCode` is set, then overwritten with 0 (EtransL.cs:811, 831). F
    **Fixed**: the plan keeps the filing code. A plan imported before, without one, is still found and gets it.
9. 834 import: a drop whose plan matches no plan exactly drops the coverage, then fails on the null plan while writing the log (EtransL.cs:657, 743-747). F
    **Fixed**: the log names the plan of the subscription dropped, also when another plan matches the file.
10. 834 import: the relationship change is logged from the new value to the new value (896-898). F
    **Fixed**.
11. Clear logs the clinic the user is working in, not the one cleared (FormFeeSchedTools.cs:270-274). F
    **Fixed in the API**, not in the program: `startFeeToolRun` `Clear` writes, for each clinic cleared, `Procedures for Fee Schedule S at clinic A were all cleared.` with A the abbreviation of **that** clinic (`at Headquarters` for clinic 0; neither part with clinics off), not the clinic the user is working in.
12. Check Insurance Plan Fees logs field `FeeSchedNum`, which no column has, with the old `FeeSched` whatever the type (InsPlans.cs:855-862). F: the column changed and its old
    value.
    **Fixed in the API**, not in the program: `ChangeFeeScheds`' edit log has `FieldName` the column written (`FeeSched`, `AllowedFeeSched`, `CopayFeeSched` or `ManualFeeSchedNum`), `OldValue` that column's old value and `NewValue` the new one, one entry per plan whose value changed, and a second one, `IsBlueBookEnabled` (`0`, `1`), when that changes too.
13. Changing plan types in bulk to one not eligible leaves the plans' blue book rows (InsPlans.cs:868), which Edit Insurance Plan deletes; the maintenance tool also logs nothing
    (DatabaseMaintenances.cs:12314). F for the rows.
    **Fixed** for the rows, which other plans' estimates of the same carrier and carrier group read: both tools delete them when the plan stops being category percentage or stops using the Blue Book. The maintenance tool's missing edit log: **Fixed in the API**, not in the program: one entry per plan changed, `PlanType`, old and new value.
14. Procedure Codes: when the fees cannot be saved, the security log entries of the unsaved fees are written anyway and the typed fees are lost (FormProcCodes2.cs:393-404,
    453-455); a new fee's LogFeeEdit entry has `FKey` 0 (1014). F
    **Fixed**: only the fees that are in the database twice are left out, and the message names each with its amount; every other typed fee is saved, and no log entry is written for a fee that was not. The `FKey`: **Fixed in the API**, not in the program: the LogFeeEdit entry of an inserted fee has the new fee's `FeeNum`.
15. A plan without a verification row: a changed "last verified" date stops the save at `Error Code 11` with the plan saved and the benefits and subscriber not (3452-3453; the
    patient plan's twin checks for null). F
    **Fixed**: a plan, or a coverage, without a verification row gets one with the date; before, the coverage's date was dropped silently.
16. An unexpected failure during a merge leaves `InsPlanMergeInProgress` set, so every other computer is refused until someone goes on from the same one
    (FormInsPlans.cs:239-268). F by the lock.
    **Fixed**: the preference is cleared however the merge ends; what was merged is logged, and the window says to combine the rest again. A program that is killed during a merge still leaves it, until someone merges at the same computer: the API's lock ends that.
17. `Benefits.DeleteForPlan` loops on `0<Count` (Benefits.cs:1976) and would fail on any plan with benefits; hidden because the merge deletes them just before.
    **Fixed**.
18. Sheet import writes the subscription before its questions: Cancel leaves it, No adds a second (FormSheetImport.cs:2922-2930, 2943, 3010). F
    **Fixed**: the subscription is written after the last answer, once; the employer too (34).
19. Deleting the clearinghouse that is the eligibility default leaves `ClearinghouseDefaultEligibility` pointing at it (FormClearinghouseEdit.cs:725-732). F
    **Fixed**: until then every benefits request answered that no clearinghouse is the default, and choosing another dental default did not help.
20. No refresh signal after: editing an Electronic ID (FormElectIDEdit.cs:95), copying an internal claim form (FormClaimForms.cs:102), resetting the categories
    (FormInsCatsSetup.cs:235), sorting fee schedules (FormFeeScheds.cs:274), a carrier made by the plan window (FormInsPlan.cs:2763). F
    **Fixed in the API**, not in the program: the operation writes the signal with the change: ElectID for an Electronic ID, ClaimForms for the copied form, InsCats for the reset, FeeScheds for the sort, and Carriers when `saveInsPlanEdit` makes a carrier. No signal when nothing changed.
21. A carrier "split" by editing its name, address, phone or ID in the plan window keeps only nine fields: tax ID, preauthorization codes, ERA automation, group and the rest are
    lost on the new carrier (FormInsPlan.cs:2618-2630, 2740). F: copy the old carrier's other fields.
    **Fixed**: every field but `IsHidden`, which is off because a plan uses the carrier now. When both the name and the electronic ID are other ones the carrier is another payer and takes nothing.
22. The automatic drop of a discount plan leaves the discount amounts on the treatment planned procedures (ControlFamily.cs:3188; the other two drops clear them). F
    **Fixed**.
23. The discount plan log says `perio frequency limit,isNew` (FormDiscountPlanEdit.cs:155). F
    **Fixed in the API**, not in the program: the line reads `Discount plan perio frequency limit changed from 'a' to 'b'`, or `perio frequency limit initialized with value 'a'` for a new plan.
24. Edit Insurance Plan makes the employer, carrier and fee schedule before its last question (3090-3099): answering Cancel leaves them. F by S2's order.
    **Fixed**: the carrier, the employer and the schedule are made after the last question, and InsPlanChangeAssign is checked before them.
25. After deleting a subscription, the appointments of the **other** patients it covered keep the deleted plan: they are looked up after the delete, when no coverage row is left
    (3604-3608). F
    **Fixed**, for the delete of a plan too.
26. When "create new" inserts a plan (regions 9 and 10), the old benefit list is emptied so that the shared plan keeps its rows (3349, 3384); `UpdateList` then only inserts rows without a number, so a change or
    delete of one of this **patient's own** benefits (`PlanNum` 0) in the same save is silently dropped. F
    **Fixed**: they are saved whichever plan is written.

Found while fixing these:

27. **"Blank Plan" after picking another plan deleted that plan's benefits, for everyone on it**, and left the ones of the plan blanked: the list to compare with was still the picked plan's
    (FormInsPlan.cs:1003).
    **Fixed**: the list is always what the database has for the plan shown.
28. **Substitution Codes wrote to the shared plan at once**, also with "create new" chosen, and Cancel in the plan window did not take it back (FormInsPlanSubstitution.cs:296).
    **Fixed**: saved with the plan, by S2's table.
29. **A subscription that moves to another plan, picked or new, left its patients' appointments on the old plan** (3583 looks only at the coverage, the position and the carrier).
    **Fixed**: the appointments of everyone the subscription covers get the plan.
30. **A plan of its own lost the billing overrides** (`insplanpreference`: bill, or do not bill, a code to insurance) of the plan it was made from.
    **Fixed**: copied, as the service does.
31. **New insurance with a picked plan: changed benefits were dropped or misplaced.** With "for all", changes and deletes of the picked plan's benefits were lost (the old list was emptied); with "create new" and only
    benefits changed, new rows went to the picked plan.
    **Fixed**, by S2's table.
32. **Delete could delete another person's subscription.** With bug 2's count, Delete on a picked plan with one other subscriber deleted that plan with its only subscription; the count was also the one of when the
    window opened.
    **Fixed**: counted when Delete is pressed.
33. **Opening the plan's audit trail made an employer** of the name typed (3009).
    **Fixed**: it looks the name up only.
34. **Sheet import made the employer before its questions**, so Cancel, or keeping the picked plan's employer, left it.
    **Fixed**: made only with a new plan. An employer that does not exist yet still counts as a difference to ask about.
35. **834 import with "create employers" never found its own plan again**: the comparison had no employer, the plan had one, so every import made another plan.
    **Fixed**.
36. **834 import made another plan, that nobody was on, at every import of a patient whose plan was edited in the program** (a fee schedule, a note): no plan equalled the file's.
    **Fixed**: the plan the subscription is on is the one meant when its group number, filing code and employer do not contradict the file. A contradiction: no plan is made and staff are told
    ([RULES-B](../port-notes/RULES-B.md), B8; question 5).
37. Check Insurance Plan Fees, Print: "Carrier Not Like" shows the text of "Carrier Like" (FormFeesForIns.cs:291).
    **Fixed**.
38. **834 import made a filing code for every Medicare member** when the practice had none for Medicare: the new one was not put in the program's cache (InsFilingCodes.cs:96), so each member's plan got another code
    and so was another plan.
    **Fixed**: the cache and the other computers get it at once.
39. **Database Maintenance deletes benefits that are not duplicates** (`BenefitsWithExactDuplicatesForInsPlan`, DatabaseMaintenances.cs:1495; found by the API's builder): `ToothRange` was not compared, so of two
    limits of a plan that differ only in their teeth, Fix deleted one.
    **Fixed**: every column is compared, `ToothRange` too (null and blank are equal, "1,2" and "2,1" are not); the lowest `BenefitNum` stays. The API: the same.
40. **Database Maintenance deletes every fee of a duplicate** (`FeeDeleteDuplicates`, DatabaseMaintenances.cs:4652; found by the API's builder): with fee schedule groups on, `Fees.DeleteMany` also deleted the fees of the
    group's clinics for the same schedule, code, provider and date, and with them the one that was to stay.
    **Fixed**: only the duplicates themselves are deleted (`doCheckFeeSchedGroups` false). The API: the same.
41. **Global Update Fees reads the wrong benefits** (`Benefits.GetAllForPlanNumsAndPatPlanNums`, Benefits.cs:2508; found by the API's builder): the plans' numbers were looked up as patient plans' and the other way
    round. A plan's own exclusions were not seen, so an excluded procedure kept the plan's fee where the UCR fee is the rule, and an unrelated plan's exclusion could give a covered one the UCR fee. With only one of the
    lists filled the query failed. **Fixed**. The API: the right benefits.
42. **Global Update Fees leaves out a clinic with inactive planned procedures only** (Procedures.cs:3010): the batches were counted from `TP`, though they read `TPi` too. **Fixed**. The API: the same.

Found while comparing the program with the API for parity ([port note](../port-notes/MA-ROUTE-INS.md#parity)). All are **fixed in the API**, or by saving through it. Those that lose or falsify data (43, 47, 48, and 53 with them) are fixed in the program too ([port note](../port-notes/BUGS-INSURANCE-2.md)); it keeps the others until the area is switched on:

43. **Copying a fee schedule deletes the target's fees first**: a copy that stops leaves it empty, and a fee that stays the same gets a new number, which its log entries do not have. The API changes and adds, then deletes what has no counterpart.
    **Fixed** in the program too: every copied fee is written with its log entry before anything is deleted. A fee that is there already, with the same amount and start date, keeps its number and has no entry.
44. A fee tool that is cancelled can stop between a fee and its log entries. The API stops between two fees.
45. Procedure Codes logs each amount typed: a fee typed twice has two pairs of entries, the first for an amount never saved, and one changed back has entries though nothing was. The API logs what is saved.
46. Not a bug (looked at again on 2026-12-23): Edit Fee stores a fee of 0 before the window opens, but the window deletes it however it closes without Save, also when it may not open. The routed window makes the fee at Save.
47. Global Update Fees writes the fee of a procedure that was completed after the tool read it, so the ledger changes. The API writes planned procedures only.
    **Fixed** in the program too: the status is a condition of the write, and only what was written is counted. Update Write-offs, which read every procedure and estimate of a clinic before the first patient, reads each patient's again when their
    turn comes, and leaves out what is not treatment planned any more; the discount plan amounts have the condition too.
48. Appointments keep their old plans, or none, after a patient's coverage is changed by a sheet import, a converted pending insurance, an 834 import (added or dropped), the sync of a clone, Move Subscribers or Trojan's dropped plans, until something
    else updates them. (Not after the super family's insurance, which did it already, nor Add Family, whose patients are new.) The API updates them with the coverage.
    **Fixed** in the program too.
49. Move Subscribers, run again after it stopped, adds a second subscription for a subscriber already moved. The API uses the one that is there.
    Version 1.0.0 of the API also took one that was there for years and had ended. The program asks for a move only where the API lists the feature `NewSubscriptions` on `/insplans/{PlanNum}/MoveSubscribers`.
50. The coordination rule set on every plan is logged by its number. The API writes the name (8.2).
51. A claim form's fields are saved while the form is open, so Cancel does not undo them (S25).
52. Two fee tools can run on one schedule at once and undo each other's work. The API refuses the second.
53. A Trojan plan that was dropped loses its Trojan ID before its coverage is dropped: when that stops, no later file finds it again. The API clears the ID last.
    **Fixed** in the program too.

Found when the difference table was gone through again. All are **fixed** in the program ([port note](../port-notes/BUGS-INSURANCE-3.md)); what the API does of it is said with each:

54. **A line without a Trojan ID took patients off their insurance** (Trojan.cs, `ProcessDeletedPlans`; `InsPlans.GetByTrojanID`): a blank ID was taken for every plan that has none, so a line of status F with an empty ID dropped the coverage of all their
    patients when the program started, and in `ALLPLANS.TXT` such a plan overwrote the first plan without an ID. **Fixed**: a blank ID finds no plan, is not sent, and the line is skipped and counted. `dropTrojanPlan` and `applyTrojanPlan` refuse one already.
55. **Trojan's list of deleted plans was trusted**: a blank or short line, or a field without quotes, stopped the start-up check, and the IDs went into the reports' query as they were. **Fixed**: read line by line, the IDs as parameters, the size bounded.
56. Every plan in `ALLPLANS.TXT` that is not in use here made a carrier. **Fixed**: the plan is looked for first. `applyTrojanPlan` makes none without a plan.
57. **834 import made a carrier without a name** for a payer without one, and the next such payer's patients got its plans. **Fixed**: the payer is refused, named by its tax ID, and its members stay in the file.
58. A carrier could be named with only spaces, in Edit Carrier and in the plan window. **Fixed**.

Found when the rows were compared with the service `842ec40dd`:

59. Edit Fee, a new fee whose box is emptied, then Save: two lines for a fee of 0 that never was, made before the window opened and deleted then (`FormFeeEdit.cs:54`). **Fixed in the API's path**, not in the direct one: nothing is
    stored and nothing entered.

Found afterwards, about money ([port note](../port-notes/BUGS-INSURANCE-4.md)):

60. **History of electronic benefits: another family member's benefits were imported for this patient** (`FormBenefitElectHistory.cs`, `FormEtrans270Edit.cs`, Import). The list has the answers about every member on the plan, and the individual benefits
    of a dependent's answer became overrides of the patient whose window was open, so estimates used another member's deductible or maximum. **Fixed** (`BenefitImport.SetOwners`): of another member's answer only the family's benefits are imported, and a
    message says whose plan to open for the rest. The program picks the benefits; the API stores what the window saves, so there is nothing to change there.
61. **Setup Wizard, a fee file** (`FeeL.ImportFees`): the Audit Trail's line of each fee had a comma with nothing before it ("Procedure: D0120, , New Fee: ..."). **Fixed**: the words of the Fee Tools' import, which the API writes too.

Found by the trial on old rows ([port note](../port-notes/BUGS-INSURANCE-5.md)):

62. **Coverage of a patient who is gone** (`InsSubs.RefreshForFam`, `InsPlans.ComputeEstimatesForPatNums`): a database error stopped saving, verifying or dropping coverage of every plan that such a row is on, after part of it was stored, and
    Move Subscribers halfway. **Fixed**: that patient has no estimates to work out, and the others' are. The API does the same.
63. **Dropping coverage when positions are not 1, 2, 3** (`PatPlans.Delete`): the later ones went down by one, so a position that was there twice, or 0, became 0 or stopped the drop halfway. **Fixed**: those that stay are numbered 1, 2, 3 in
    their order. The API still takes one off each later one (at least 0), so 1, 1, 2 without the first becomes 0, 1: to be fixed there.
64. **A patient's discount plan, or its adjustment type, that is gone** (`ControlFamily.FillInsData`, `FormDiscountPlanSubEdit`): the Family module did not open for the patient. **Fixed**: it says "Discount plan not found" or "Adjustment type
    not found" and shows the rest, and the plan can be dropped. Nothing to change in the API, which drops it too.
65. **The Canadian carrier list, a carrier without an address, versions or a name** (`ItransNCpl.UpdateCarriersFromJsonList`): the import stopped there, with the carriers before it changed and those after it not. **Fixed**: what the
    file lacks stays as it is stored, or empty for a new carrier, and the rest goes on; one without an electronic ID is passed over, and one without a name is not added. The API refuses the whole list for a carrier without
    a name, an electronic ID or a version, so the program leaves such a carrier out and its row is not brought up to date: to be changed there, with `Versions` and `CarrierName` that may be empty.
66. **Two plans combined**: the edit log of the plan that goes says how many subscribers it had (`NumberSubscribers`), but the number is only what the list of plans showed when it was filled, no value of the plan: a plan deleted in its own window
    writes 0, and a list opened before somebody else moved a subscriber writes an old count. **Fixed in the API**, not in the program: always 0. Who was moved is in the subscriptions' own entries.
67. **Every plan's type changed by Database Maintenance** (`DatabaseMaintenances.UpdateInsurancePlanType`: percentage to PPO percentage, or back): nothing in the plans' edit logs, where the other tool for the same change writes a line for each plan.
    **Fixed in the API**: `setAllInsPlans` writes `PlanType`, the old and the new, for each plan that it changes. More trace; what is stored in the plans is the same.
68. **A Canadian carrier whose network the program does not know** (`ItransNCpl.TrySetCanadianNetworkNum`): the carrier's network is to stay as it is, as the code says, but the program looks for the network with an empty abbreviation, so
    where the list of networks has such a row, the carrier gets that one. **Fixed in the API**, which leaves the network alone.
69. **A new filing code took the number of codes as its place** (`F/FormInsFilingCodes.cs`, Add): after a deletion it had the place of another, until Up or Down numbered the list. **Fixed**: the highest place + 1. For the
    API: the same for a code that is sent without a place, where it counts the codes.
70. **Plans or carriers combined that somebody else has just combined or deleted** (`F/FormInsPlans.cs` Combine, `F/FormCarriers.cs` Combine, `F/FormDiscountPlanMerge.cs`): a plan that was gone stopped Combine Plans with an error of the
    program, and a carrier that was gone was left out without a word. Through the API, whose check comes before its first write, staff read only "Not found", or a number. **Fixed**: "Somebody else has just combined or deleted one of these
    plans. Nothing was changed. Choose them from the list again.", and the list is read again. Nothing to change in the API.
71. **Insurance categories at one place** (`CovCats`): the list was sorted by `CovOrder` alone, so for two at one place the database's order decided, and a new plan's benefits go to the first category of a kind. Up and Down can leave two at
    one place in a list that had some. **Fixed**: by `CovOrder`, then `CovCatNum`, as the API sorts them.
72. **A carrier typed for insurance that had none** (`F/FormInsPlan.cs` `GetSecurityLogMessage`, `Carriers.GetSecurityLogMessage`): the Audit Trail's entry began with ` has split`, without a name before it, and the entry of the change had
    a line `changed from '' to ''` for each field that stayed empty (an empty text beside none). **Fixed in the API**, which enters `New carrier X:` with its values, and only the fields that changed.
73. **834 import left an employer behind for a member who was not imported** (`OpenPmsDental/Logic/EtransL.cs`): it was made before the member's patient was looked for, so also for one who is skipped or whose patient is refused.
    Through the API a service that stopped at that moment broke the import off, without a word about who was not imported. **Fixed**: the employer, which only the member's plan uses, is made once the patient is saved. When only the
    coverage is refused then, patient and employer stay, and the next import of the file finds both.
74. **An adjustment from the payer's answer takes off again what is counted already** (`InsVerifies.CreateInsuranceAdjustmentIfNeeded`): it is the maximum less the payer's remaining amount, whatever was paid or adjusted before, and one more
    with every check. With a maximum without a category beside one on General it takes the lower one, without the patient's history. Only tests call it. **To be fixed in the API**, when it makes these adjustments: the rule and its cases are
    in section 3.12.
75. **Allowed fees saved with an insurance payment** (`FeeL.SaveAllowedFeesFromClaimPayment`): every row with an allowed amount other than -1 was saved to the plan's allowed fee schedule, also the 0.00 of a transfer (a total payment spread over the
    procedures) and the negative amounts of an ERA that takes a payment back. **Fixed**: a row of a procedure, no transfer, with an amount of 0.00 or more (`ClaimPayEntry.IsAllowedFeeToSave`), and the question is asked only when there is such a row.
    **To be fixed in the API**: the same in `receiveClaimPayment` and `receiveEraClaim`. The 0.00 of a denied procedure is saved as before.
    A procedure of the claim for which the ERA has no line began in the ERA payment window with 0.00, which was saved too. **Fixed**: it begins blank (-1, `Etranss.TryImportEraClaimData`), and an amount of -1 is not added to the claim's
    allowed amounts when they are compared with the ERA's (`Hx835_Claim.IsProcessed`). **To be fixed in the API**: the same in `previewEraClaim` and in what counts as entered.
76. **Another amount typed into the row of a supplemental transfer** in the ERA payment window (`Etranss.ReceiveEraPayment`): the claim's totals were added up first and the transfers removed after, so the claim's paid amount, write-off and deductible
    kept the difference (6.00 typed over 5.00: 1.00 more than its rows). **Fixed**: the totals are those of the rows that stay. Edit Claim's payments remove the transfers first and add up what is left. **To be fixed in the API**: the same in
    `receiveEraClaim`.

## 10. Questions for the owner

**Answered (owner, 2026-12-22): as recommended**, all of them that were still open ([decision](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22)).

1. **"Create new plan if needed" with only the benefits changed** on a plan others share (bug 1): should it give this patient's coverage its own copy, as the button says?
   **Answered yes** (2026-12-22): the owner was shown exactly this case in the list of bugs to fix. Built in the program, S2.
2. **Names in the two logs**: the coverage log stores the old and new subscriber's names, and the deleted subscriber's name is in the security log. Recommended: store the
   patient's number and name it when read, as the rest of the audit trail does since NAMES-2.
3. **The typed passwords** of Check Insurance Plan Fees and the plan type tool are fixed words in the source. Recommended: a plain confirmation; the permission (Insurance Plan
   Edit; Setup for the tool) is what protects.
   **Built** ([RULES-B](../port-notes/RULES-B.md), B9): a question with the number of plans and the new value. The tool is the two plan type items of Database Maintenance, which only a user with Security Admin sees: that stays their permission.
4. **Who may** drop a patient's coverage, hide unused plans or import an 834 file: today anyone. Recommended: keep dropping coverage open, as the Family module's
   daily work, and ask Insurance Plan Edit for the other two. **Built** ([RULES-B](../port-notes/RULES-B.md), B2).
5. **An 834 file with another group number, filing code or employer than the patient's plan** (bug 36): today the import finds or makes a plan with the file's values but leaves the patient on the old one, so
   the change never reaches the patient and the plan made has nobody on it. Should the patient move to it (its benefits are then empty), or should the import say so for staff to decide?
   Recommended: say so, and make no plan. **Built** ([RULES-B](../port-notes/RULES-B.md), B8; S14).
6. **The note of a discount plan that is dropped automatically** because the patient got insurance (S20) is lost; dropping it by hand offers to keep it as a commlog. Recommended: always keep a note that is not
   blank as a commlog. **Built** ([RULES-B](../port-notes/RULES-B.md), B10; S20).

Decided here: estimates stay as they are after bulk plan changes, merges and fee changes (as today; Update Write-offs is the tool for it); no lock date is added; the program's
extra `SopCode` stays unedited; credentials as in 3.11.

## 11. Tests

- Keep: `INSVERIFYTests`, the eForm pending insurance tests, `M2CLAIMFORMTests`, the fee, fee schedule, coverage category, benefit and carrier unit tests, `OpenPmsApiTests`
  (claims' references), run against both paths where they can.
- S2: one test per region and radio, on a plan with 0, 1 and 2 other subscriptions, picked and not, with and without InsPlanEdit; the rows of every table and the exact log rows
  compared between the program's code and the API on two copies of one synthetic database.
- S2 against a change made meanwhile: the plan, a benefit, the subscription, the coverage, the carrier combined, the employer combined; and a repeat after a stop at each step.
- The edit log helper: new, changed and deleted rows of each table against `MakeLogEntry`, field by field, with a value over 255 characters.
- Permissions: each part of S2 with only the permissions a group can really be given; no operation asks for a type the security window has no node for (a check over the catalog).
- Fees: a run of each tool on 20,000 fees with groups and dates; cancel at a random fee: no fee without its logs, none lost by Copy; two runs on one schedule refused; rounding of
  Increase (0, 1, 2 places, halves).
- Merges: every column that names a plan, carrier or subscription, found by scanning the schema, holds the kept one afterwards or is listed as left on purpose.
- Credentials: no answer, event, log or error of any clearinghouse operation contains the stored or the typed password.
- F0-1's list: with the area on, any direct write of the 29 tables (and `insplanpreference`) fails.
