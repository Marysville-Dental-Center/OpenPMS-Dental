# Port note: MA-ROUTE-INS, insurance setup and fees through the OpenPMS API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Design: [api-insurance-setup.md](../specs/api-insurance-setup.md), part of the [migration plan](../specs/api-migration.md); rows go through the [adapter](API-ROWS.md). A feature of the fork's own. Specification: OpenPMS-Dental-API `fe8ef7e`; service `842ec40dd`.
**When this was built, for 1.0, the program stayed as it was:** `ApiArea.InsuranceSetup` was not in `ApiRouting.AreasInThisBuild`, so every save below still ran the program's own code. It was switched on together with [patients](MA-ROUTE-PAT.md).

Routed, a save makes no direct write, signals nothing and writes no log line that the API writes; this computer reads its own lists again. What the program checks before a save it still checks first, by reading, so staff read its own refusals
(`InsuranceCalls.IsCheckedFirst`); the API checks the same again. Its refusal is shown in its words and the window stays open; nothing unsaved is shown as saved.
Windows still read the database. What a window saves is compared with what the API has at that moment: someone else's change of the same thing stops the save.
Edit Insurance Plan whose Save got no answer, or stopped part way, sends that same request with its key once more before any other check when Save is pressed again (`InsPlanEditCalls.SaveAgain`): the plan looks changed by then, by the
window itself. What was changed in the window in between is not in it, which is said. After such a Save staff read that it isn't known whether their changes are saved, and that Save again finishes it.
A plan that is changed for everybody on it (`InsPlanEditCalls.IsForMany`) can take minutes: it has the time limit of the changes of many records (`InsuranceCalls.TimeoutMany`) and runs beside the window's thread, under the
progress window. The same holds for a Save that is finished.
New insurance whose Save got no answer is taken back when the window is closed instead, as any new insurance that is cancelled; staff read first that it may have been stored.
**Left open:** when the second try is refused for another reason, for example a permission, its key is gone. If the first one had stopped after it made a plan of its own and before the subscription moved to it, that plan stays, on
nobody, and the next Save makes another.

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
- **Reads that wrote** never fail because the API is away: the repair of a subscription, the clean-up of old verifications and the automatic drop of a discount plan are logged and tried again at the next read.
- **A clearinghouse's password** goes with a save only when it was changed, and is never in a log, a message or an answer. The window shows it as before: it reads the database.
- **Questions of the program** go to the API as answers; one the API asks besides is shown in its words, and No saves nothing.
- The 21 tables and the 6 operations first written by hand are generated since MA-ROUTE-ROWS-2 (`tools/api-client/rows.txt`, `operations.txt`). Compared column by column and operation by operation the tables were the same.
  `InsuranceOperations.Tables` names them.

## Not routed, and why

| What | Why |
|---|---|
| Rows of `insbluebook` made from claims, `insbluebooklog`, `clearinghouse.LastBatchNumber` | the claims area's |
| Database Maintenance's `ClaimWithInvalidInsSub`, `InsPlanInvalidNum`, `InsSubNumMismatchPlanNum` | the claims area's checks: with claims served, the API fixes them; without, their fix stops at the first insurance row |
| 834 import while only one of patients and insurance setup is on | both `KeepDirect` blocks; switching them on together ends it |

## Mixed saves

What is written beside the API's part, always after it. None is live.

| Save | After it | If that fails |
|---|---|---|
| Add Family | the insurance, a request for each of the two | the family is there; the message names the insurance to add in the Family module |
| 834 import, one member | the patient, then the employer the file names, then the coverage | what was saved before stays and is found by the next import; the member stays in the file and is named in the result |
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

## Parity

Compared on 2026-12-23: the program's code against the service's (`c591d7e`), save by save, for rows, amounts, dates, log lines, permissions, questions, texts and order; the fixes of Database Maintenance were compared for their queries, log texts and
`dbmlog` rows. The rows to close by the API were read again on 2026-12-24 in the service's code at `842ec40dd`, which closes them all, and the whole area once more at `b716e25c` on 2026-12-25. Each difference has the verdict the [plan](../specs/api-migration.md) asks for: BUG with its
number in [section 9 of the design](../specs/api-insurance-setup.md#9-bugs-found), OWNER, or CLOSE. The area is not switched on while a row says CLOSE. With the area off nothing differs.

| # | Save | Difference, routed | Verdict |
|---|---|---|---|
| 17 | Clear; Check Insurance Plan Fees; the plan type tools; perio frequency | The right clinic, column and words in the logs | BUGS 11, 12, 13, 23 |
| 18 | A plan deleted or merged | Its substitutions and billing overrides go too | BUG 5 |
| 19 | Combine Insurance Plans | The API's lock instead of `InsPlanMergeInProgress`, which a killed program leaves behind | BUG 16 |
| 20 | Edit Electronic ID, a copied claim form, Reset, the sorted schedules, a carrier of the plan window | The other computers are told | BUG 20 |
| 21 | The Procedure Codes grid | A new fee's entry names the fee; entries only for the amounts saved, once for a fee typed twice, none for one changed back | BUGS 14, 45 |
| 22 | The fee tools, cancelled | The tool stops between two fees, each with its entries; as before it says nothing | BUG 44 |
| 23 | Move Subscribers, run again after it stopped | No second subscription on the plan | BUG 49 |
| 24 | The practice's coordination rule on every plan | The edit log names the rule | BUG 50 |
| 25 | A claim form's fields | Saved with the form: Cancel undoes them; a new form is made at Save | BUG 51 |
| 26 | Two fee tools on one schedule | The second is refused while the first runs | BUG 52 |
| 27 | Every save | Someone else's change since the window opened (a plan, a benefit, a fee, a carrier...) stops it. Of the fees typed in Procedure Codes, all are saved or none; refused ones stay on the screen, marked as unsaved | OWNER: ["Refuse with a message"](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29) |
| 28 | Every save | API away: nothing of the area is saved. What was only noticed while reading (a subscription without a plan, old verifications, the automatic drop) waits for the next read; the members left of an 834 file, and a Trojan file, for the next try | OWNER: ["Unavailable until back"](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29) |
| 29 | The two edit logs and the Audit Trail | A patient is named by number, which the Audit Trail shows as the name | OWNER: [question 2 of the design](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22) |
| 30 | Every line of the Audit Trail | No hash (`securityloghash`) | OWNER: ["Remove it for API"](../decisions/owner-questions.md#the-openpms-api-and-other-answers-2026-11-28) |
| 31 | Every line of the Audit Trail | The words are English on every computer | OWNER: ["Yes, English is fine"](../decisions/owner-questions.md#the-language-of-the-audit-trails-lines-2026-12-23) |
| 32 | Edit Fee, a new fee whose box is emptied, then Save | Nothing is stored and nothing entered; the program enters two lines for the fee of 0 it made before the window opened and deletes then (`FormFeeEdit.cs:54`) | BUG 59 |
| 34 | Edit Clearinghouse, Delete, with Legacy Open Dental claims on | Refused while a claim is being sent through it, or nobody has said whether it went | OWNER: [Legacy Open Dental claims](../specs/legacy-claims-sending.md) |
| 35 | Combine Insurance Plans, the edit log of the plan that goes | The number of its subscribers (`NumberSubscribers`) is 0. The program writes what the list of plans showed when it was filled, which is no value of the plan and can be old | BUG 66 |
| 36 | Database Maintenance: every percentage plan becomes a PPO percentage plan, or back | A line in the edit log of each plan changed, the old type and the new; the program writes none. More trace, nothing else changes | BUG 67 |
| 37 | Any save that makes, changes or merges carriers, plans, fee schedules, claim forms or employers: the plan window, new insurance, Trojan, 834, Hide Unused, the claim form of many plans, the fixes of Database Maintenance | The other computers read the list again (carriers, fee schedules, claim forms, employers), or the schedule after a repair that changes appointments, where the program left them with the old one until something else made them read it. Compared action by action on 2026-12-26: every signal that the program sends, the API sends too | FOLLOWS FROM 20: the same missing signals, elsewhere |
| 38 | The Canadian carrier list, a carrier of an unknown network | Its network stays as it is. The program gives it the network without an abbreviation, where the list of networks has one | BUG 68 |
| 39 | A claim form is saved, its fields | A field keeps its row and its number, and only what was typed is changed. The program deletes all fields and writes them again, where an old row's missing texts become empty ones | FOLLOWS FROM 25 |
| 40 | Filing Codes, Add, after a code was deleted | The new code goes last, at the highest place + 1. The program took the number of codes, the place of another code; it does the same as the API now | BUG 69 |
| 41 | Combine Plans, Combine Carriers, Merge Discount Plans, with one that somebody else has just combined or deleted | Refused before anything is changed, in the program's words, and the list is read again. The program stopped with an error, or left the carrier out without a word | BUG 70 |
| 42 | Two insurance categories at one place | The one with the lower number comes first. In the program the database decided; it does the same as the API now | BUG 71 |
| 43 | The plan window, a carrier typed for insurance that had none | The two entries of the Audit Trail name only what there is: no ` has split` without a name before it, and no `changed from '' to ''` for what stayed empty | BUG 72 |

Closed by the API and used since. 1 with `7c43fd0`: an entry of the Audit Trail names the computer and has the source None, or the 834 import's. The others with the service `842ec40dd`, read in its code:

- 2: the orthodontic fields, the next claim date and the repair of two coverages at one position are written alone: no line in the coverage's edit log, no estimates.
- 3: the entry of a deleted subscription or plan is on the window's patient (`PatNum`), on none from the list of plans.
- 4 and 12: a new fee of Edit Fee has the entry `Fee Updated`, and none when it is left at 0.
- 5: a carrier is stored as staff typed it. An application's own is formatted as before.
- 6: the automatic drop of a discount plan (`ForInsurance`) says so, and takes every discount plan of the patient, their notes kept.
- 7: a sheet's new plan asks for no permission.
- 8: after Blank Plan (`IsBlankPlan`) a new carrier takes nothing from the plan's old one.
- 9 and 11: merged plans are named in the order of the selection, combined carriers by name.
- 10: Copy leaves a fee alone that is there with the same amount and start date, without an entry.
- 13: dates and money have the computer's format (`LogFormat` of the session), else that of `en-US`.
- 14: an 834 member without a subscriber ID is imported, and matched within the family.
- 15: the fee tools ask Fee Schedule Edit alone, and take any fee schedule group.
- 16: `DatesNoZeros` covers the two edit logs and the verification history.

[Bugs 54 to 58](../specs/api-insurance-setup.md#9-bugs-found) are no difference either: at `842ec40dd` the API refuses a blank Trojan ID (54), looks for Trojan's plan before it makes a carrier (56), refuses an 834 payer without a name (57) and a carrier's name of spaces, in the
plan's save too (58); 55 is about the file, which the program reads.

The specification names the area's feature `InsuranceSetupArea` since `fe8ef7e`, as the program expects it, and says what `Plan.CarrierNum` beside `Carrier` means after Blank Plan, as the program sends it.

**Closed in the program.** Bugs 39 to 43, 47, 48, 53 and 61 of the design are fixed in the program too ([BUGS-INSURANCE](BUGS-INSURANCE.md), [BUGS-INSURANCE-2](BUGS-INSURANCE-2.md)), so both do the same. Edit Fee makes a new fee at Save instead of before the window opens; what is stored is the
same, since the program deletes it when the window closes without Save.

The allowed fees typed in a claim's payment are saved and logged with the payment by `receiveClaimPayment` and `receiveEraClaim`. `FeeL.SaveAllowedFeesFromClaimPayment`, for a payment the program saves itself, no longer sends them one by one as fees of Edit Fee
(the Audit Trail would have said so): with the area on it is refused, and nothing calls it then, since the area needs the API's claims.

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

In `OpenPmsApiTests`, against the stand-in, whose bodies are read by the generated request types: `InsuranceRouteTests` (15), `InsurancePlanToolsTests` (11), `InsuranceFeesTests` (14), `InsuranceSetupListsTests` (12) and
`InsuranceImportsTests` (10); the adjustment's edit log in `ClaimsLastGapsApiTests`. No database exists in that suite, so a routed writer that touches one fails; `ProgramsOwnChecks_ComeBeforeTheRequest` uses that to show that the program checks before it sends,
and the other tests leave those checks out. The windows were built and their source rules checked; none was driven against the stand-in, and neither were the loop of Update Write-offs over the clinics with its Pause (only a clinic's run), the 834 import's lines
for staff and the Trojan bridge's over its own: only the calls they make. The import's loop over an 834 file runs against the stand-in in `M2INSPLANTests` (`Import834EmployerDbTests`). The comparison above was made by reading; the program and the service were not run side by side on one database.

Gate of 2026-12-23 for the comparison and what it closed, a full build with analyzers: `OpenPmsApiTests` 2,075 passed, 24 skipped, 1 failed of 2,100; `ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is unchanged); `NoHqTests` 147;
`M2INSPLANTests` 82; `FeeTests` 53; `InsuranceTests` 50; `INSVERIFYTests` 38; `M2CARRIERTests` 104; `BCLAIMTests` 158, 1 skipped of 159; `BAUDITTests` 87. The one failure, `OperationsThatTakeNoSigner_AreNeverSentOne`, is not this area's: its list of the
operations that take a signer lacks `signTreatPlan`, which does since specification `831d0d4`; it is corrected with the treatment plans. The routing itself passed 55 suites the same day. Not run: `WindowChecksTests`, and `-Mode Full`.

Third round (specification `a71cb52`: whose window a delete was, Blank Plan, the automatic drop), gate of 2026-12-23, a full build with analyzers and seven suites, none failed: `OpenPmsApiTests` 2,196 passed, 24 skipped of 2,220; `ProjectFileTests` 171, 1
skipped of 172 (`DirectWriters.tsv` has one write of `fee` less: `Fees.DeleteFeesOnOrAfter` had no caller any more); `MiddleTierMockTests` 152; `NoHqTests` 147; `M2INSPLANTests` 91; `FeeTests` 58; `InsuranceTests` 50.

Fourth round (specification `fe8ef7e`: the allowed fees of a claim's payment, a batch number that is in use), gate of 2026-12-24, a full build with analyzers and seven suites: `OpenPmsApiTests` 2,268 passed, 24 skipped, 1 failed of 2,293; `ProjectFileTests` 171, 1
skipped; `MiddleTierMockTests` 152; `NoHqTests` 147; `M2INSPLANTests` 100; `FeeTests` 58; `InsuranceTests` 50. The one failure, `OperationsThatTakeNoSigner_AreNeverSentOne`, is not this area's: its list lacks `saveSheet`, which takes a signer since `fe8ef7e`.
