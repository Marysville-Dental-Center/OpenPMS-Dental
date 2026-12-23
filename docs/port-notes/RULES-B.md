# Port note: RULES-B, the owner's answers for treatment plans, insurance and setup

Design: [the inventories' answers, built](../specs/inventory-answers.md), section 2 (B1 to B11); the decision: [owner-questions.md](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22).
The area documents say what the program does now: [treatment plans](../specs/api-treatment-plans.md), [insurance setup](../specs/api-insurance-setup.md), [setup lists part 1](../specs/api-setup-lists-1.md) and
[part 2](../specs/api-setup-lists-2.md). No window's layout changed. The code is Open Dental's as it was, except where named.

## What changed

| Rule | What the program does now | Files | Tests |
|---|---|---|---|
| B1 | Scheduled Processes: without Setup the list and a row open to look at only: Add, Save, Delete and the five insurance check boxes are off, and closing the list writes nothing. The edit window's buttons ask again when pressed | `FormScheduledProcesses`, `FormScheduledProcessesEdit` | `ScheduledProcess_WithoutSetup_IsOnlyShown`, `ScheduledProcess_WithSetup_IsAddedAndChanged`, `ScheduledProcessesList_WithoutSetup_WritesNoBoxOnClosing` |
| B2 | Hide Unused and the 834 import ask for Insurance Plan Edit first. The import asks in both of its windows: they are not modal, so another user may have signed in between | `FormInsPlans`, `FormEtrans834Import`, `FormEtrans834Preview` | `HideUnused_NeedsInsPlanEdit`, `Import834_NeedsInsPlanEdit_InBothWindows` |
| B3 | X-Charge's Auth Key is read only without Manage High Security Program Properties, also while its row is not marked yet; Save marks the key of every clinic, and a change is logged without the key. The box shows dots. The user name and password stay as they were | `FormXchargeSetup`, `ProgramProperties.TryEncryptXChargeAuthKeys` | `XChargeAuthKey_IsHighSecurity_AlsoBeforeItsRowIsMarked`, `XChargePassword_StaysOpen_WhenOnlyTheAuthKeyIsHighSecurity` |
| B4 | XDR setup: a user restricted to clinics sees only theirs. Save writes only the location IDs changed in the window | `FormXDRSetup` | `XdrSetup_RestrictedUser_ChangesOnlyTheirClinic` |
| B5 | A saved plan signed by the patient or the practice is locked: edit window, rows, priorities, note. Clear Signature shows for both | `TreatPlanSigning.IsSigned`, `FormTreatPlanEdit`, `ControlTreat`, `TreatPlans.UpdateNote` | `EditSavedPlan_SignedByEither_IsLocked_AndDeletedOnlyAfterClearing`, `UpdateNote_NeverChangesASignedPlan_AndWritesTheNoteAlone` |
| B6 | The note box of a saved plan is read only without Treatment Plan Edit at the plan's date; a changed note is logged "Edit TP: " and the date | `TreatPlanSigning.IsNoteLocked`, `TreatPlans.UpdateNote`, `ControlTreat` | `UpdateNote_OfASavedPlan_NeedsTreatPlanEdit_AndIsLogged` |
| B7 | A signed plan is not deleted, nor any of its rows: "Clear the signature first." After Clear Signature the plan is saved first, so two lines stand in the Audit Trail | `TreatPlans.DeleteSaved`, `FormTreatPlanEdit` | `DeleteSaved_ASignedPlan_IsRefused`, `EditSavedPlan_SignedByEither_IsLocked_AndDeletedOnlyAfterClearing` |
| B8 | An 834 file with another group number, filing code or employer than the patient's plan changes nothing of that coverage, and the result lists the patient, the carrier and both values | `EtransL`, `FormEtrans834Preview` | `Import834_AnotherGroupNumber_*`, `_AnotherFilingCode_*`, `_AnotherEmployer_*`, `_WithoutAGroupNumber_*`, `_OldSubscriptionWithTheSameId_*` |
| B9 | Check Insurance Plan Fees asks with the number of plans and the new fee schedule or plan type; Database Maintenance's two plan type items ask their warning. No password | `FormFeesForIns`, `FormDatabaseMaintenance` | `CheckInsurancePlanFees_AsksWhatWillHappen_AndNoPassword`, `PlanTypeTools_NeedSecurityAdmin_AndAskWhatWillHappen` |
| B10 | The note of a discount plan dropped because the patient got insurance is kept as a commlog, as it is at that moment, once | `DiscountPlanSubs.DropForInsurance` | `DiscountPlanDroppedForInsurance_KeepsItsNoteAsACommlog` |
| B11 | An unused definition of Auto Deposit Account, Task Categories and Operatory Types is deleted; one in use is refused | `Defs.Delete` | `UnusedDefinition_IsDeleted_AndOneInUseIsRefused` |

The setup tests are in `tests/ODOPTSTests/RulesBSetupTests.cs`, the insurance tests in `tests/M2INSPLANTests/RulesBInsuranceTests.cs`, the plans' in `tests/BTPTests/PlanBugsDbTests.cs` and
`tests/BPROCTests/TreatPlanWindowDbTests.cs`. `tests/Shared/TestUser.cs` signs in a user with exactly the permissions a test names.

**No test shows a message box.** `tests/Shared/BoxlessWindow.cs` drives a window with `ODBuild.IsUnitTest` on, where a box throws instead of waiting for a click; what a box says is tested on the method that makes
the text. That guard was only in `MessageBox`: `MsgBox` went past it and showed a real box, so it is now in `UiMessageBox` too, which every box of the program goes through. Outside tests nothing changes.

## Where the code differed from the design, and what was decided on the way

- **B1:** the list window also writes five preferences of the insurance check when it closes. They are part of what a process does, so they need Setup too.
- **B5:** what goes by the patient's signature still does: the "Signed" column, the signed PDF on Print and E-mail, and Sign TP's refusal to sign a plan again. Else the patient could not sign after the practice.
- **B7:** the module deletes no saved plan; only the edit window does.
- **B8:** the rule holds too when the file ends the coverage (maintenance code 002): a file about another group does not take the patient off theirs. What a file leaves out differs from nothing, and a file
  without a group number no longer empties the plan's. A plan without a group number differs from a file with one. Two employer rows of the same name are the same employer: "create employers" makes a row of its own
  when the phone or address differs, and every patient of the plan would have been listed. When a family has two subscriptions with the file's ID and carrier, the one that covers the patient is meant, and of
  those one that fits the file: after staff give the patient a new subscription for the new group, the old one is not reported for ever. The file is archived as before, so it does not come up again.
- **B9:** "the plan type tool" is the pair of Database Maintenance items; they show only for Security Admin, which is now also asked when one is run. The other fixed passwords of Database Maintenance stay on the
  roadmap's list.

## Bugs found and fixed on the way

- XDR setup opened on a clinic without a location ID showed it empty, and Save stored that; it shows the Headquarters value, as choosing the clinic in the list does.
- XDR setup's Save put back location IDs that someone else had changed since the window opened.
- X-Charge setup showed the Auth Key in plain text, and logged an empty password as altered.

## Proved to fail first

With the rules taken out of the code once (compiled in, their conditions off), 18 of the 22 new or changed tests failed: at least one for every rule but Check Insurance Plan Fees of B9. The other four:
`CheckInsurancePlanFees_AsksWhatWillHappen_AndNoPassword` (the old code waits for a typed password), `ScheduledProcess_WithSetup_IsAddedAndChanged` (what stays allowed), and
`Import834_WithoutAGroupNumber_*` and `Import834_OldSubscriptionWithTheSameId_*`, whose code was not taken out.

## The gate

Full build with analyzers, then 33 suites (2026-12-22): 6474 tests, 6314 passed, 160 skipped, 0 failed.

## Proposed lines for the release notes

- Scheduled Processes: adding, changing and deleting a time needs the Setup permission; everyone can still look.
- Insurance Plans, Hide Unused, and Import Ins Plans 834 need the Insurance Plan Edit permission.
- Import Ins Plans 834: when the file has another group number, filing code or employer than the patient's plan, nothing is changed, and the result lists the patients and what differs.
- X-Charge setup: changing the Auth Key needs Manage High Security Program Properties, and the key no longer shows.
- XDR setup: a user restricted to clinics no longer sees Headquarters.
- Treatment plans: a saved plan signed by the practice alone is locked, as one the patient signed, and Clear Signature shows for it.
- Treatment plans: changing the note of a saved plan needs the Treatment Plan Edit permission, and is in the Audit Trail.
- Treatment plans: a signed plan can be deleted only after its signature is cleared.
- Check Insurance Plan Fees and Database Maintenance's plan type tools no longer ask for a password; they say how many plans will change, or which.
- When a patient gets insurance and the discount plan is dropped, its subscriber note is kept as a commlog.
- Definitions: unused Auto Deposit Accounts, Task Categories and Operatory Types can be deleted.
