# Port note: MA-ROUTE-INS, insurance setup and fees through the OpenPMS API, switched off

Design: [api-insurance-setup.md](../specs/api-insurance-setup.md), part of the [migration plan](../specs/api-migration.md); rows go through the [adapter](API-ROWS.md). A feature of the fork's own. Specification: OpenPMS-Dental-API `682c7be`.
**The program is unchanged:** `ApiArea.InsuranceSetup` is not in `ApiRouting.AreasInThisBuild`, so every save below still runs the program's own code. It is switched on together with [patients](MA-ROUTE-PAT.md).

Routed, a save makes no direct write, signals nothing and writes no log line that the API writes; this computer reads its own lists again. A refusal is shown in the API's words and the window stays open; nothing unsaved is shown as saved.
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
| Super family insurance; a clone's coverage | `ControlFamily`, `Patients.SynchClonePatPlans` | `addSuperFamilyInsurance`, `copyCoverageToClone` | T |
| Sheet import; Add Family's insurance | `FormSheetImport`, `FrmPatientAddAll` by `CoverageCalls.Cover` | `coverPatients` | T |
| Combine Insurance Plans; Move Subscribers; Hide Unused | `InsPlans.Merge`, `InsSubs.MoveSubscribers`, `InsPlans.UnusedHideAll` | `mergeInsPlans`, `moveInsPlanSubscribers`, `getInsPlanMoveRun`, `hideUnusedInsPlans` | T |
| Check Insurance Plan Fees: schedule and plan type; the practice's defaults on every plan; Database Maintenance's plan types | `InsPlans.ChangeFeeScheds`, `ChangeInsPlanTypes`, `SetAllPlansToShowUCR`, `UpdateCobRuleForAll`, `InsSubs.SetAllSubsAssignBen`, `DatabaseMaintenances.UpdateInsurancePlanType` | `changeInsPlansFeeSched`, `changeInsPlansPlanType`, `setAllInsPlans`, `setAllInsSubsAssignBen` | T |
| `carrier` | `Carriers.Insert`, `Update`, `Delete`, `GetIdentical`, `Combine` | `createCarrier`, `updateCarrier`, `deleteCarrier`, `findOrCreateCarrier`, `combineCarriers` | T |
| `fee`, one by one; the Procedure Codes grid | `Fees.Insert`, `Update`, `Delete`; `Fees.SynchList` | `createFee`, `updateFee`, `deleteFee`; `saveFees` | F |
| `feesched`, `feeschednote`, the order, Clean Up, Hide Unused, the missing out of network schedules | `FeeScheds` and `FeeSchedNotes` writers, `InsPlans.GenerateAllowedFeeSchedules` | create, update and delete of each, `reorderFeeScheds`, `cleanUpFeeScheds`, `hideUnusedFeeScheds`, `generateAllowedFeeScheds` | F |
| `feeschedgroup` with its clinics' fees | `FormFeeSchedGroupEdit` by `FeeCalls.SaveGroup`, `FeeSchedGroups.Delete` | `saveFeeSchedGroup`, `deleteFeeSchedGroup` | F |
| The seven fee tools, and copying a code's fees | `FormFeeSchedTools`, `FormProcCodeEdit` by `FeeTools` | `startFeeToolRun`, `getFeeToolRun`, `cancelFeeToolRun` | F |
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
- `InsuranceTables` describes 21 tables as the generator does from the specification; they belong in `tools/api-client/rows.txt`.

## Not routed, and why

| What | Why |
|---|---|
| Edit Insurance Adjustment's lines in the coverage's edit log (`inseditpatlog`, `Adjustment`) | the claims area's operations that save the adjustment do not write them (gap 1) |
| The line `Manually launched Edit Fee window...` of Edit Claim Procedure | no operation (gap 2) |
| Rows of `insbluebook` made from claims, `insbluebooklog`, `clearinghouse.LastBatchNumber` | the claims area's |
| Database Maintenance's `ClaimWithInvalidInsSub`, `InsPlanInvalidNum`, `InsSubNumMismatchPlanNum` | the claims area's checks: with claims served, the API fixes them; without, their fix stops at the first insurance row |
| 834 import while only one of patients and insurance setup is on | both `KeepDirect` blocks; switching them on together ends it |

## Mixed saves

What is written beside the API's part, always after it. None is live.

| Save | After it | If that fails |
|---|---|---|
| Edit Insurance Plan, new primary coverage of a plan with a billing type | the patient's billing type and its automation (`updatePatient`) | the insurance is saved, the billing type is as it was, and the error is shown |
| Add Family | the insurance, a request for each of the two | the family is there; the message names the insurance to add in the Family module |
| 834 import, one member | the patient, then the coverage | the patient is saved; the member stays in the file and is named in the result |
| Drop of a discount plan with a note typed and not yet saved | the commlog with that note | the plan is dropped, the note is not kept |
| Clearinghouse | the window's other settings (preferences) | the clearinghouse is saved |
| Clearinghouse payer | its Medicaid mark | the payer is saved, the mark is not, and the refusal is shown |
| The automatic orthodontic claim, with claims not served | the next claim date | the claim is made; the refusal is shown |

## Legacy Open Dental claims

The operations change claims and estimates with the plan (`claim` and `claimproc`: which plan they name, what is estimated) whatever [the setting](../specs/legacy-claims-sending.md) says: it decides who sends claims, not who computes them. The service offers no
area that writes `claimproc` to a program that still computes claims itself, so insurance setup cannot be switched on before the program's claims, apart from sending, are the API's. Until then nothing here runs. A routed save makes the program
recompute nothing: `Procedures.ComputeEstimates` and the claims' new references are left out of every routed branch. A fee saved from a claim payment goes to `createFee` or `updateFee` like any other.

## What a person notices once it is on

- A plan, benefit, substitution code or coverage changed by someone else while Edit Insurance Plan is open stops its Save; the program overwrote it.
- Edit Fee makes a new fee at OK, not before the window opens. Fees typed in Procedure Codes that are refused stay on the screen, marked as unsaved; they are saved all together or not at all.
- A fee tool stops between two fees when it is cancelled, and says how many it had written. A Global Update Fees that was stopped can be continued. Two tools on one schedule do not run at once.
- A merge is refused while another computer merges, without the program's `InsPlanMergeInProgress`.
- A claim form's fields are saved with the form, so Cancel undoes them; a new form is made at Save.
- An 834 file whose import is refused for a member names the member and keeps them in the file. When the API stops answering, the rest of the file stays for the next try.
- A Trojan file is read again at the next start when a plan of it was refused.

## Gaps in the specification or the service

1. `createInsuranceAdjustment`, `updateClaimProc` and `deleteClaimProc` of an insurance adjustment write no `inseditpatlog` row (`LogType` 2; `InsPayAmt`, `ProcDate`, `DedApplied`).
2. No operation writes Edit Claim Procedure's line `Manually launched Edit Fee window for procedure...` (ProcFeeEdit).
3. `saveInsPlanEdit` copies a new carrier's other fields from the carrier the plan had; the program from the one shown, which can be a picked one whose address was then edited.
4. `addSuperFamilyInsurance`, then `saveInsPlanEdit` with `IsNewPatPlan` for a member who needs an ID, writes `PatPlanCreate` for each such member; the program writes one line for the family.
5. (No gap: `createFee`, `updateFee` and `deleteFee` ask what the fee window asks, `FeeL.CanEditFee`.)
6. `verifyInsVerify` counts the hours available from the practice's settings; the program from the days typed in the verification list.
7. `dropDiscountPlanSub` keeps the note that is stored, not one typed in the window and not yet saved.
8. (No gap: the plan window switches a new carrier's fields off without CarrierEdit and CarrierCreate, as the operations ask.)
9. `importInsPlanMember` can make a filing code (`MedicarePart`), which `createInsFilingCode` allows only with Setup: say in the specification that the import does not ask it.
10. `runInsuranceMaintenanceCheck` has no check for negative clinic numbers in this area's tables (`TablesWithClinicNumNegative`).
11. The area's feature (`InsuranceSetupArea` on `/insplans`) is this program's name for it; the specification has none yet.
12. The generated client lacks `addSuperFamilyInsurance`, `copyCoverageToClone`, `markElectIDsMedicaid`, `getInsPlanMoveRun`, `getClaimFormWhole` and `getClearinghouseEdit` (written by hand in `InsuranceOperations`), and the area's row descriptions.

## Tests

New, in `OpenPmsApiTests`, against the stand-in, whose bodies are read by the generated request types: `InsuranceRouteTests` (12), `InsurancePlanToolsTests` (10), `InsuranceFeesTests` (10), `InsuranceSetupListsTests` (12) and
`InsuranceImportsTests` (8). No database exists in that suite, so a routed writer that touches one fails. The windows were built and their source rules checked; none was driven against the stand-in, and neither were the 834 import's loop over a
file (its counts and lines for staff) and the Trojan bridge's over its own: only the calls they make.

Gate of 2026-12-23, a full build with analyzers and 55 suites: 7,207 tests, 7,036 passed, 171 skipped (galleries, devices), none failed. Among them: `OpenPmsApiTests` 1,932 passed, 24 skipped of 1,956; `ProjectFileTests` 171, 1 skipped of
172 (`DirectWriters.tsv` is unchanged); `NoHqTests` 147; `FormatParityTests` 21; `UiRefreshTests` 476, 119 skipped of 595; `M2INSPLANTests` 82; `M2CARRIERTests` 104; `M2CLAIMFORMTests` 41; `INSVERIFYTests` 38; `FeeTests` 53;
`BAUDITTests` 86; `MiddleTierMockTests` 152. Not run: `WindowChecksTests`, and `-Mode Full`.
