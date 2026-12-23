# Port note: MA-ROUTE-INS, insurance setup and fees through the OpenPMS API, switched off

Design: [api-insurance-setup.md](../specs/api-insurance-setup.md), part of the [migration plan](../specs/api-migration.md); rows go through the [adapter](API-ROWS.md). A feature of the fork's own. Specification: OpenPMS-Dental-API `831d0d4`; service `c591d7e`.
**The program is unchanged:** `ApiArea.InsuranceSetup` is not in `ApiRouting.AreasInThisBuild`, so every save below still runs the program's own code. It is switched on together with [patients](MA-ROUTE-PAT.md).

Routed, a save makes no direct write, signals nothing and writes no log line that the API writes; this computer reads its own lists again. What the program checks before a save it still checks first, by reading, so staff read its own refusals
(`InsuranceCalls.CheckFirst`); the API checks the same again. Its refusal is shown in its words and the window stays open; nothing unsaved is shown as saved.
Windows still read the database. What a window saves is compared with what the API has at that moment: someone else's change of the same thing stops the save.

## Tables and saves

The code is in `OpenPmsDentalBusiness/Api/InsuranceSetup` and, for the windows, `InsuranceL`, `FormInsPlan.Routed.cs`, `FormFeeSchedTools.Routed.cs`, `ControlFamily.Routed.cs` and `EtransL.Import834.cs`. The tests are in `tests/OpenPmsApiTests`:
**R** `InsuranceRouteTests`, **T** `InsurancePlanToolsTests`, **F** `InsuranceFeesTests`, **L** `InsuranceSetupListsTests`, **I** `InsuranceImportsTests`.

| Table or save | Method routed | Operation | Test |
|---|---|---|---|
| Edit Insurance Plan, Save: `insplan`, `inssub`, `patplan`, `benefit`, `substitutionlink`, `carrier`, `employer`, `insverify`, `insbluebook`, their edit logs, estimates, appointments and `patient.HasIns` | `FormInsPlan` by `InsPlanEditCalls.Save` | `getInsPlanEdit`, `saveInsPlanEdit` | R |
| Add Insurance; Cancel of new insurance | `ControlFamily`, `FormInsPlan` | `addPatientInsurance`, `cancelNewInsPlanEdit` | R |
| Drop; the orthodontic fields; two coverages at one position | `PatPlans.Delete`, `PatPlans.Update` | `deletePatPlan`, `updatePatPlan` | T |
| Delete of a subscription or plan | `InsSubs.DeleteAndUpdateAppts`, `InsPlans.DeleteAndUpdateAppts` | `deleteInsSub`, `deleteInsPlan` | T |
| A subscription whose plan is gone, found while reading | `InsSubs.ValidatePlanNum` | `repairInsSubPlan` | T |
| Super family insurance; a clone's coverage while only this area is on (`createPatientClone` and `syncPatientClones` copy it since `c4193ac`) | `ControlFamily`, `Patients.SynchClonePatPlans` | `addSuperFamilyInsurance`, `copyCoverageToClone` | T |
| Sheet import; Add Family's insurance | `FormSheetImport`, `FrmPatientAddAll` by `CoverageCalls.Cover` | `coverPatients` | T |
| Combine Insurance Plans; Move Subscribers; Hide Unused | `InsPlans.Merge`, `InsSubs.MoveSubscribers`, `InsPlans.UnusedHideAll` | `mergeInsPlans`, `moveInsPlanSubscribers`, `getInsPlanMoveRun`, `hideUnusedInsPlans` | T |
| Check Insurance Plan Fees: schedule and plan type; the practice's defaults on every plan; Database Maintenance's plan types | `InsPlans.ChangeFeeScheds`, `ChangeInsPlanTypes`, `SetAllPlansToShowUCR`, `UpdateCobRuleForAll`, `InsSubs.SetAllSubsAssignBen`, `DatabaseMaintenances.UpdateInsurancePlanType` | `changeInsPlansFeeSched`, `changeInsPlansPlanType`, `setAllInsPlans`, `setAllInsSubsAssignBen` | T |
| `carrier` | `Carriers.Insert`, `Update`, `Delete`, `GetIdentical`, `Combine` | `createCarrier`, `updateCarrier`, `deleteCarrier`, `findOrCreateCarrier`, `combineCarriers` | T |
| `fee`, one by one; the Procedure Codes grid | `Fees.Insert`, `Update`, `Delete`; `Fees.SynchList` | `createFee`, `updateFee`, `deleteFee`; `saveFees` | F |
| Edit Claim Procedure's two lines when it opens Edit Fee | `FormClaimProc` by `FeeCalls.LogWindowOpened` | `logFeeWindowOpened` | F |
| `feesched`, `feeschednote`, the order, Clean Up, Hide Unused, the missing out of network schedules | `FeeScheds` and `FeeSchedNotes` writers, `InsPlans.GenerateAllowedFeeSchedules` | create, update and delete of each, `reorderFeeScheds`, `cleanUpFeeScheds`, `hideUnusedFeeScheds`, `generateAllowedFeeScheds` | F |
| `feeschedgroup` with its clinics' fees | `FormFeeSchedGroupEdit` by `FeeCalls.SaveGroup`, `FeeSchedGroups.Delete` | `saveFeeSchedGroup`, `deleteFeeSchedGroup` | F |
| The seven fee tools, and copying a code's fees | `FormFeeSchedTools`, `FormProcCodeEdit` by `FeeTools` | `startFeeToolRun`, `getFeeToolRun`, `cancelFeeToolRun` | F |
| Edit Insurance Adjustment's lines in the coverage's edit log, with the adjustment (the claims area's save) | `FormInsAdj` by `ClaimsLeftoversRouted` | `InsEditLog` of `createInsuranceAdjustment`, `updateClaimProc`, `deleteClaimProc` | `ClaimsLastGapsApiTests` |
| `discountplan`; Combine | `DiscountPlans.Insert`, `Update`, `MergeTwoPlans` | `createDiscountPlan`, `updateDiscountPlan`, `mergeDiscountPlans` | L |
| A patient's discount plan: Save, Drop, the automatic drop | `FormDiscountPlanSubEdit`, `ControlFamily`, `DiscountPlanSubs.DropForInsurance` | `saveDiscountPlanSub`, `dropDiscountPlanSub` | L |
| `insverify`, `insverifyhist` | `FormInsVerificationList` by `VerifyCalls`, `InsVerifies.CleanupInsVerifyRows` | `assignInsVerifies`, `verifyInsVerify`, `clearExpiredInsVerifies` | L |
| `insbluebookrule` with the blue book's settings | `FormInsBlueBookRules` | `saveInsBlueBookRules` | L |
| `covcat`, `covspan` | their writers, `MoveUp`, `MoveDown`; Reset | create, update and delete, `reorderCovCats`, `resetCovCats` | L |
| `insfilingcode`, `insfilingcodesubtype` | their writers | create, update and delete, `reorderInsFilingCodes` | L |
| `electid` | its writers, `UpsertFromDentalXChange`, `UpsertFromEDS`, `OpenPmsApiPayerList.SaveMedicaid` | create and update, `upsertElectIDs`, `markElectIDsMedicaid` | L |
| `claimform`, `claimformitem` | `ClaimForms.Insert`, `Update`, `Delete`, `Reassign` | `getClaimFormWhole`, `saveClaimForm`, `deleteClaimForm`, `reassignClaimForm` | L |
| `clearinghouse`, the practice's row with the clinics' | `FormClearinghouseEdit`, `Clearinghouses.Delete` | `getClearinghouseEdit`, `saveClearinghouse`, `deleteClearinghouse` | L |
| `inspending`; Convert | `InsPendings.Insert`, `Update`, `Delete`, `Convert` | create, update and delete, `convertInsPending` | I |
| 834 import, a member at a time | `EtransL.ImportInsurancePlansUsingPatientLimited` | `updatePatient` or `createPatient`, `importInsPlanMember` | I |
| Trojan's plan files | `Trojan.ProcessTrojanPlan`, `ProcessDeletedPlans` | `applyTrojanPlan`, `dropTrojanPlan` | I |
| The Canadian carrier list | `ItransNCpl.UpdateCarriersFromJsonList` | `importCanadianCarriers` | I |
| Database Maintenance, the Fix of 14 checks and of the invalid dates in this area's tables | `DatabaseMaintenances` by `InsuranceMaintenance` | `runInsuranceMaintenanceCheck` | I |

- **Writers without a routed save** throw when they are called while the area is on (`InsuranceCalls.CheckDirect`): `InsPlans.Insert` and `Update`, `InsSubs.Insert` and `Update`, `PatPlans.Insert`, every `Benefits` writer, `Patients.SetHasIns`
  and the parts of the tools among them. A save that was missed fails instead of being split.
- **Reads that wrote** never fail because the API is away: the repair of a subscription, the clean-up of old verifications, the numbering of the filing codes and the automatic drop of a discount plan are logged and tried again at the next read.
- **A clearinghouse's password** goes with a save only when it was changed, and is never in a log, a message or an answer. The window shows it as before: it reads the database.
- **Questions of the program** go to the API as answers; one the API asks besides is shown in its words, and No saves nothing.
- The 21 tables and the 6 operations first written by hand are generated since MA-ROUTE-ROWS-2 (`tools/api-client/rows.txt`, `operations.txt`). Compared column by column and operation by operation the tables were the same.
  `InsuranceOperations.Tables` names them.

## Not routed, and why

| What | Why |
|---|---|
| Rows of `insbluebook` made from claims, `insbluebooklog`, `clearinghouse.LastBatchNumber` | the claims area's |
| Database Maintenance's `ClaimWithInvalidInsSub`, `InsPlanInvalidNum`, `InsSubNumMismatchPlanNum` | the claims area's checks: with claims served, the API fixes them; without, their fix stops at the first insurance row |
| Database Maintenance's `TablesWithClinicNumNegative` | one check over the tables of many areas; its fix of this area's rows stays the program's until the rest of Database Maintenance moves |
| 834 import while only one of patients and insurance setup is on | both `KeepDirect` blocks; switching them on together ends it |

## Mixed saves

What is written beside the API's part, always after it. None is live.

| Save | After it | If that fails |
|---|---|---|
| Add Family | the insurance, a request for each of the two | the family is there; the message names the insurance to add in the Family module |
| 834 import, one member | the patient, then the coverage | the patient is saved; the member stays in the file and is named in the result |
| Clearinghouse | the window's other settings (preferences) | the clearinghouse is saved |
| Clearinghouse payer | its Medicaid mark | the payer is saved, the mark is not, and the refusal is shown |
| The automatic orthodontic claim, with claims not served | the next claim date | the claim is made; the refusal is shown |

The billing type that a new primary plan gives the patient is saved and logged by `saveInsPlanEdit` since `c4193ac`; the window starts its automation, and saves nothing.

**Nothing is sent twice.** The treatment plans' type after a discount plan is added, dropped or replaced is changed by the discount plan's own operation: the Family module left its second change out. The commlog with a dropped discount plan's note
is the operation's too, with the note as typed. The adjustment's lines are asked for only while this area is on; otherwise the program writes them.

## Legacy Open Dental claims

The operations change claims and estimates with the plan (`claim` and `claimproc`: which plan they name, what is estimated) whatever [the setting](../specs/legacy-claims-sending.md) says: it decides who sends claims, not who computes them. The service offers no
area that writes `claimproc` to a program that still computes claims itself, so insurance setup cannot be switched on before the program's claims, apart from sending, are the API's. Until then nothing here runs. A routed save makes the program
recompute nothing: `Procedures.ComputeEstimates` and the claims' new references are left out of every routed branch. A fee saved from a claim payment goes to `createFee` or `updateFee` like any other.

## Every difference, with its verdict

Compared on 2026-12-23: the program's code against the service's (`c591d7e`), save by save, for rows, amounts, dates, log lines, permissions, questions, texts and order; the fixes of Database Maintenance were compared for their queries, log texts and
`dbmlog` rows. What is not in this table was found the same. The verdicts are those of [the plan's checks](../specs/api-migration.md#8-checks): **Bug** with its number in [section 9 of the design](../specs/api-insurance-setup.md#9-bugs-found), **Decision** of the
owner, or **To close**. The area is not switched on while a row says To close.

### To close

| # | Save | The program | Routed | By |
|---|---|---|---|---|
| 1 | Every log entry of the area (and of every area the API writes) | `CompName` is the computer; `LogSource` is None, or the 834 import's | `CompName` is the API client's name, the same on every computer; `LogSource` is API | API |
| 2 | The orthodontic fields, the next claim date, the repair of two coverages at one position (`updatePatPlan`) | writes the row alone | also lines in the coverage's edit log, and works the estimates out again | API |
| 3 | Delete of a subscription or plan (`deleteInsSub`, `deleteInsPlan`) | the log entry is on the window's patient, on none from the list of plans | on the first patient covered, or the subscriber | API |
| 4 | Edit Fee, a new fee (`createFee`) | the second entry says `Fee Updated`; a new fee left at 0 is stored without an entry | `Fee Inserted`; two entries for the 0 | API |
| 5 | A new or changed carrier (`createCarrier`, `updateCarrier`, a new one of `saveInsPlanEdit`) | stored as typed | the name is trimmed, the phone gets its format, a two letter state its capitals | API |
| 6 | The automatic drop of a discount plan (`dropDiscountPlanSub`) | `...was automatically dropped due to patient having an insurance plan.`; every discount plan of the patient goes | `The discount plan ... was dropped.`; the one named goes | API |
| 7 | Sheet import with a new plan (`coverPatients`) | asks no permission of its own | asks Insurance Plan Edit | API |
| 8 | Blank Plan, then a carrier typed that shares the name or the electronic ID with the plan's old one (`saveInsPlanEdit`) | the new carrier takes nothing from another | takes the old carrier's other fields | API |
| 9 | Combine plans, Combine Carriers | the log entries come in the order of the selection | by number | API |

### Bugs of the program that the move fixes

| Save | Routed | Bug |
|---|---|---|
| Clear; Check Insurance Plan Fees; the plan type tools; perio frequency | the right clinic, column and words in the logs | 11, 12, 13, 23 |
| A plan deleted or merged | its substitutions and billing overrides go too | 5 |
| Combine Insurance Plans | the API's lock instead of `InsPlanMergeInProgress`, which a killed program leaves behind | 16 |
| Edit Electronic ID, a copied claim form, Reset, the sorted schedules, a carrier of the plan window | the other computers are told | 20 |
| The Procedure Codes grid | a new fee's entry names the fee (14); entries only for the amounts saved, once for a fee typed twice, none for one changed back (45) | 14, 45 |
| Copy fees | what is there is changed, not deleted first and written again: a stopped copy leaves no empty schedule, and a fee keeps its number | 43 |
| The fee tools, cancelled | the tool stops between two fees, each with its entries; as before it says nothing | 44 |
| Edit Fee, a new fee | made at OK; no fee of 0 stays when the window is closed or may not open | 46 |
| Global Update Fees | a procedure completed while the tool runs keeps its fee; the fees follow the right benefits and clinics | 41, 42, 47 |
| Sheet import, Add Family, converted pending insurance, super family | the appointments of the patients covered get their plans | 48 |
| Move Subscribers, run again after it stopped | no second subscription on the plan | 49 |
| The practice's coordination rule on every plan | the edit log names the rule | 50 |
| A claim form's fields | saved with the form: Cancel undoes them; a new form is made at Save | 51 |
| Two fee tools on one schedule | the second is refused while the first runs | 52 |
| Trojan's dropped plans | the plan's Trojan ID is cleared last, so a drop that stopped is found at the next try | 53 |
| Benefits twice in a plan, fees twice (Database Maintenance) | only true duplicates go | 39, 40 |

### Decisions of the owner

| Difference | Decision |
|---|---|
| Something changed by someone else since the window opened (a plan, a benefit, a fee, a carrier...) stops the save; the program overwrote it. Of the fees typed in Procedure Codes, all are saved or none; refused ones stay on the screen, marked as unsaved | ["Refuse with a message"](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29) |
| Without the API nothing of the area is saved. What was only noticed while reading (a subscription without a plan, old verifications, the automatic drop) waits for the next read; the members left of an 834 file, and a Trojan file, for the next try | ["Unavailable until back"](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29) |
| The logs name patients by their number, which the audit trail shows as the name | [The API inventories' questions](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22), question 2 of the design |
| The note of a discount plan dropped automatically is kept as a commlog; Insurance Plan Edit for hiding unused plans and for the 834 import; an 834 file that contradicts the plan is reported | the same, built in the program too ([RULES-B](RULES-B.md)) |
| No hash of the entry (`securityloghash`) | ["Remove it for API"](../decisions/owner-questions.md#the-openpms-api-and-other-answers-2026-11-28) |

### Closed in the program

Differences found by this comparison and removed: the program's own refusals before a request (carriers, fees, plans, subscriptions, moved subscribers, pending insurance, code ranges, a new plan that is not deleted at Cancel); one pair of log entries for a fee typed
with a fee schedule group; Global Update Fees and Update Write-offs clinic by clinic in their own window, with Pause, the progress texts and the clinic to go on from; no message for a cancelled tool, no progress window for Clear; the names in the notes of a converted
pending insurance; a fee file of more than 20,000 lines (several runs).

## Before it is switched on, on the real service

1. The feature is offered to the program, and not to one that computes claims itself.
2. Edit Insurance Plan: a shared plan for all and for this patient; a picked plan; a new carrier after picking another plan; only benefits changed; a benefit changed on two computers.
3. Add, then Cancel; Drop; Delete of a plan on a claim (the program's words) and of a free one; super family insurance: one `Insurance Plan added` line for a family of several.
4. An insurance adjustment added, changed and deleted: one set of lines in the coverage's edit log.
5. Edit Fee from a claim procedure: the two lines, and no fee of 0 when it is cancelled.
6. Procedure Codes on two computers, with and without a fee schedule group; every fee tool, one cancelled; Global Update Fees and Update Write-offs for all clinics, paused, closed and resumed.
7. Combine and move plans with claims, payment plans and appointments; combine carriers.
8. The verification list with the days typed; Verify; an old verification cleared.
9. A discount plan dropped with a note typed: one commlog, and the treatment plans' type changed.
10. A clearinghouse saved with its password untouched, then with a new one; a claim batch after it.
11. An 834 file, Trojan's files, a pending insurance and each fix of Database Maintenance on a scratch copy.

## Tests

In `OpenPmsApiTests`, against the stand-in, whose bodies are read by the generated request types: `InsuranceRouteTests` (14), `InsurancePlanToolsTests` (10), `InsuranceFeesTests` (14), `InsuranceSetupListsTests` (12) and
`InsuranceImportsTests` (10); the adjustment's edit log in `ClaimsLastGapsApiTests`. No database exists in that suite, so a routed writer that touches one fails; `ProgramsOwnChecks_ComeBeforeTheRequest` uses that to show that the program checks before it sends,
and the other tests leave those checks out. The windows were built and their source rules checked; none was driven against the stand-in, and neither were the loop of Update Write-offs over the clinics with its Pause (only a clinic's run), the 834 import's loop
over a file (its counts and lines for staff) and the Trojan bridge's over its own: only the calls they make. The comparison above was made by reading; the program and the service were not run side by side on one database.

Gate of 2026-12-23 for the comparison and what it closed, a full build with analyzers: `OpenPmsApiTests` 2,075 passed, 24 skipped, 1 failed of 2,100; `ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is unchanged); `NoHqTests` 147;
`M2INSPLANTests` 82; `FeeTests` 53; `InsuranceTests` 50; `INSVERIFYTests` 38; `M2CARRIERTests` 104; `BCLAIMTests` 158, 1 skipped of 159; `BAUDITTests` 87. The one failure, `OperationsThatTakeNoSigner_AreNeverSentOne`, is not this area's: its list of the
operations that take a signer lacks `signTreatPlan`, which does since specification `831d0d4`; it is corrected with the treatment plans. The routing itself passed 55 suites the same day. Not run: `WindowChecksTests`, and `-Mode Full`.
