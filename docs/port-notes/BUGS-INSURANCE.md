# Port note: BUGS-INSURANCE, the bugs of insurance setup and fees

The list: section 9 of [insurance setup and fees onto the OpenPMS API](../specs/api-insurance-setup.md) (1 to 26, and 27 to 38 found on the way), and number 23 of
[setup lists part 1](../specs/api-setup-lists-1.md). Owner, 2026-12-22: bugs are fixed as they are found, and each one once: a minor one, only in saving code that the API's
operation replaces, is written into the design and fixed there. The program is Open Dental's code as it was, except where named.

## Fixed in the program

| Bug | What changed | Files | Test |
|---|---|---|---|
| 1, 2, 3, 4, 26, 28, 30, 31 | One class decides what Save of Edit Insurance Plan does to the plan, its benefits, substitution codes and billing overrides, in place of the window's regions 4 to 10: the plan shown changed for everyone, or a plan of this subscription's own. "Create new plan if needed" looks at the plan, its benefits and its substitution codes, and at the other subscriptions as they are when Save is pressed. The patient's own benefits are always saved. Substitution Codes hands its list back instead of writing it | `Logic/InsPlanEditSave.cs` (new), `FormInsPlan`, `FormInsPlanSubstitution`, `InsPlans.AreEqualValue`, `InsSubs.GetSubscriberCountForPlan`, `Benefits.IsChanged`, `SubstitutionLinks.InsertForNewPlan`, `InsPlanPreferences.CopyToNewPlan` | `InsPlanEditSaveDbTests`, `InsPlanSaveWindowTests` |
| 15 | A plan or a coverage without a verification row gets one | `InsVerifies.SetDateLastVerified`, `FormInsPlan` | `LastVerifiedDate_PlanWithoutARow_SavesEverything` |
| 21 | A carrier split keeps the old carrier's other fields, but `IsHidden`; none when both the name and the electronic ID are other ones | `Carriers.GetIdentical`, `GetForSplit`, `GetIdenticalNum` | `CarrierSplit_*` |
| 24, 33 | The carrier, the employer and the out-of-network schedule are made after the last question; the audit trail makes no employer | `FormInsPlan` | `CarrierEmployerAndFeeSchedule_AreMadeAfterTheLastQuestion` (reads the source: the questions are message boxes) |
| 25, 29, 32 | The appointments of everyone a subscription covers, at its delete, the plan's delete, and a move to another plan; Delete counts the other subscriptions when pressed | `InsSubs` and `InsPlans.DeleteAndUpdateAppts`, `Appointments.UpdateInsPlansForPats`, `FormInsPlan` | `DeletingA*`, `OnlyABenefitChanged_CreateNew_MovesTheSubscriptionAndItsAppointments` |
| 27 | Blank Plan compares with the benefits of the plan it blanks | `FormInsPlan` (the pick) | none: the choice is made in two windows |
| 16, 17, setup lists 23 | The merge is one method: the preference is cleared however it ends, what was merged is logged, the billing overrides the kept plan lacks move to it | `InsPlans.Merge`, `Logic/InsPlanMergeResult.cs` (new), `InsPlanPreferences.MoveToMergedPlan`, `Benefits.DeleteForPlan`, `FormInsPlans` | `Merge_*`, `BenefitsDeleteForPlan_APlanWithBenefits` |
| 13 (the rows) | Both tools that change plan types delete the blue book rows of plans that lose it | `InsPlans.ChangeInsPlanTypes`, `DatabaseMaintenances.UpdateInsurancePlanType` | `ChangingThePlanTypeInBulk_DeletesTheBlueBookRows` |
| 6 | The two callers name the days they pass | `FormInsVerificationList`, `InsVerifies` | `HoursForVerification_EachUsesItsOwnDays` (the callers from the source) |
| 8, 9, 10, 35, 36, 38 | 834: the filing code is kept, and made once; the plan the subscription is on is the one meant unless the file contradicts it; a drop logs the plan dropped; a relationship is logged from the old one | `EtransL`, `InsFilingCodes.GetOrInsertForEclaimCode` | `Import834_*` |
| 18, 34 | Sheet import writes the subscription and the employer after the last answer | `Logic/SheetImportInsurance.cs` (new), `FormSheetImport` | `SheetImport_*` |
| 14 | Procedure Codes leaves out only the fees that are in the database twice, names them, saves the rest, and logs only what was saved | `Fees.TakeOutDuplicates`, `Fees.GetDescript`, `FormProcCodes2` | `Db_TakeOutDuplicates_TheOtherTypedFeesAreSaved` |
| 19 | A deleted clearinghouse is no longer the eligibility default | `Clearinghouses.ClearDefaults`, `FormClearinghouseEdit` | `DeletedClearinghouse_IsNoDefaultAnyMore` |
| 22 | The automatic drop of a discount plan takes the discounts off the treatment planned procedures; its log says "insurance" | `DiscountPlanSubs.DropForInsurance`, `ControlFamily` | `DiscountPlanDroppedForInsurance_TakesTheDiscountsOff` |
| 37 | Print names the right search text | `FormFeesForIns` | none (one word on a printed heading) |

The estimates, claims and logs after the plan's save are the window's as before, `SynchPlanNumsForNewPlan` and with it the claims area's part included.

## Fixed in the API, not in the program

| Bug | What |
|---|---|
| 5, setup lists 23 at a delete | The substitution codes and billing overrides left behind by a deleted plan |
| 11 | Clear names the clinic cleared in its log |
| 12 | Check Insurance Plan Fees logs the column changed and its old value |
| 13 (the log) | The maintenance tool logs the plan types it changes |
| 14 (the `FKey`) | The log entry of a new fee names the fee |
| 20 | The five missing refresh signals |
| 23 | The discount plan log's `perio frequency limit` |

## Not a bug

None. Bug 7 was already fixed (f6ffbc0be); checked.

## Left

- 16: a program killed during a merge still leaves the preference set, as today, until someone merges at the same computer.
- Questions 5 and 6 of section 10: an 834 file that contradicts the patient's plan, and the note of a discount plan dropped automatically.

## Tests

New: 37 in `M2INSPLANTests` and one in `FeeTests`, on scratch databases with synthetic data. `FB2d2Tests.InsPlan_SaveChecksThePlanStamp` looks for the new save call, and for the plan's stamp kept a third
time, after the plan is saved.

**Proved to fail first.** With the fixes taken out of the code once, 21 of the 37 and the one in `FeeTests` failed, each for its own bug: 1, 2, 3, 4, 8, 9, 10, 13, 14, 16, 17, 18, 19, 21, 22, 25, 26, 30 and setup lists 23.
Bug 38 was found by its own test. Not proved so: 6 and 24 (read from the source), 15 (without the fix the window shows a message box, which no test can answer), 29 (its test fails first for bug 1), 28, 31
to 36. 27 and 37 have no test.

**The gate**: full build with analyzers, then 40 suites: 6,587 tests, 6,377 passed, 209 skipped, 1 failed: `ProjectFileTests`' `DirectWrites_AreExactlyThoseOfTheList_WhichOnlyGetsShorter`, whose list the lead
rewrites. It counts three more direct writes to `insplanpreference` (the copy to a new plan, and the move and delete at a merge), one to `insbluebook` (Database Maintenance), and one call for `fee`
that is a comparison (`FeeCrud.UpdateComparison`), not a write.

## Proposed lines for the release notes

- Edit Insurance Plan: "Create new plan if needed" now also gives the patient their own plan when only benefits or substitution codes were changed; the other subscribers' plan stays as it was.
- Edit Insurance Plan: picking a plan that one other person has no longer changes, or deletes, that person's plan.
- Edit Insurance Plan: "Blank Plan" after picking another plan no longer deletes that plan's benefits.
- Edit Insurance Plan: a patient's own benefits are saved together with a new plan, and a changed Rx BIN is saved.
- Edit Insurance Plan: a new plan keeps the substitution codes and the "bill to insurance" overrides of the plan it was made from.
- Edit Insurance Plan: Substitution Codes are saved with the plan, so Cancel leaves them as they were.
- Edit Insurance Plan: Cancel at a question no longer leaves a new carrier, employer or fee schedule behind.
- Edit Insurance Plan: changing a carrier's address, phone, name or ID keeps its tax ID, preauthorization codes, ERA settings and group on the new carrier.
- Edit Insurance Plan: the "last verified" date can be saved for a plan that has none yet.
- Appointments show the right insurance plan after a plan is changed, picked or deleted, for every family member on it.
- Combine insurance plans: "bill to insurance" overrides are kept, and a merge that fails no longer blocks the other computers.
- Changing plan types in bulk also removes the plans' Blue Book data, which other plans' estimates were using.
- The insurance verification list counts the hours available with the right number of days.
- Import Ins Plans 834: the filing code is kept, dropping a plan edited in the program works, and importing again no longer makes the same plan again.
- Importing insurance from a sheet: Cancel leaves nothing behind.
- Procedure Codes: one duplicate fee no longer costs you the other fees you typed.
- A deleted clearinghouse is no longer kept as the one for eligibility checks.
- When a patient gets insurance, the discount plan's discounts are taken off the treatment plan.
