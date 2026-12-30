# Port note: BUGS-PREFERENCES, the bugs of Setup, Preferences and of the other windows that save preferences

The bugs of [api-preferences.md](../specs/api-preferences.md), section 6, found when the preferences were listed for the OpenPMS API. Fixed in the program: 1 to 8, 10 to 13, 15 and 17 to 21, and of 16 the part that belongs
to the main window. Two are the API's, because only one operation for the whole window can hold them: 9 (one save) and the rest of 16 (a log line that names what changed); their exact rules are in section 6.1 there. 14 (three
settings that nothing reads) is not fixed here: the owner decided on 2026-12-24 that they are to work ([settings-made-to-work.md](../specs/settings-made-to-work.md)).

No schema change, no layout change. No setting has another meaning or another default.

## The rule for a save

A save writes what the user changed in this window, and nothing else. `PrefEdits` (`OpenPmsDentalBusiness/Logic/PrefEdits.cs`) holds what the window knew:

- each page has one method, `WritePrefs`, that gives `PrefEdits` every setting with the value its box shows (`IPrefsPage`). It runs twice: once after the fill, when `PrefEdits` only remembers the value shown and the value stored, and at Save, when it writes a setting whose box shows something else now;
- so a value that a box shows in another way than it is stored (a time with the date of the day it was saved, a blank for 0) is no change, and a page that is hidden or was never opened writes nothing;
- at Save the preferences are read again first. A setting that is no longer what it was when the window opened, and that the user changed as well, waits: after the last page one question names them all, as "page: setting", without values. Yes saves the
  user's, No keeps the other computer's. When both chose the same, nothing is asked;
- the reporting server (6 preferences), the read-only server (6), the replication delays (2, and whether they are on) and the time of the claim reports (2) are one setting each, so no save mixes one computer's server with another's password;
- a page used without the window writes what differs from the stored value, as before.

## Fixed

| Bug | What changed | Files | Test |
|---|---|---|---|
| 1 A setting shown on two pages sent no signal | Anything written is signalled | `FormPreferences.cs` | `ASettingOfTwoPages_ReachesTheOtherComputers` |
| 2 Save put old values back over another computer's changes | The rule above | `PrefEdits.cs`, `IPrefsPage.cs` (new), the 28 pages, `FormPreferences.cs` | `AnotherComputersChange_OfASettingNotTouchedHere_Stays`, `BothChangedIt_...` (2), `PrefEditsTests` |
| 3 The separate reporting server could not be turned off | All six preferences go blank, the certificate too; the list of settings shown twice no longer writes two of them back | `UserControlEnterpriseReports.cs`, `ReportingServerPrefs.cs` (new), `FormPreferences.cs` | `ReportingServer_TurnedOff_IsOff` |
| 4 A Middle Tier address: shown as Direct Connection, and every Save made all computers connect anew and wrote an empty log line | The page shows what is stored; saved, signalled and logged when it was changed; a password as "changed" | same | `ReportingServer_AMiddleTierAddress_...`, `ReportingServer_AnotherPassword_...`, `ReportingServer_ItsLogLines_NameWhatChanged` |
| 5 The phone number table was turned on after Cancel | The tick goes | `UserControlFamilyGeneral.cs`, `UserControlEnterpriseGeneral.cs` | `PhoneNumberTable_CancelLeavesItOff` |
| 6 Times counted as changed on another day | Compared by the time | `PrefEdits.cs`, the pages with a time, `FormPreferences.cs` | `NothingChanged_WritesNothing_AndTellsNobody`, `LeavingATimeBoxUnchanged_IsNoChange`; control `ATimeThatIsChanged_IsSaved` |
| 7 Save stopped with an error when the code of the broken appointment procedure was gone | The stored choice stays | `UserControlApptGeneral.cs` | `BrokenAppointmentProcedure_WhoseCodeIsGone_Stays` |
| 8 Sales tax and treatment plan discount took any number | 0 to 100; "NaN" is no number. A wrong one stored before does not stop a save that does not touch it | `UserControlAccountAdjustments.cs`, `UserControlTreatPlanGeneral.cs`, `PercentText.cs` (new) | `Percents_...` (3), `APercentStoredOutOfRange_DoesNotStopTheOtherSettings` |
| 10 Codes that do not exist: the question came after half of the page was saved | It comes first and says what Yes does | `UserControlTreatPlanFreqLimit.cs` | `UnknownProcedureCodes_NoSavesNothingOfThePage_YesTheRest` |
| 11 The Tasks list was not started anew | The old value is read before the window opens; the menu and an alert run the same code | `FormOpenDental.cs` | `MainWindow_ReadsTheTaskListSettingBeforeTheWindow_AndLogsOnlyASave` |
| 12 "Hide Due Now" lost its tick | Filled once, saved while it is shown | `UserControlAccountPayments.cs` | `HideDueNow_StaysTickedWhenASettingOfTwoPagesChanges` |
| 13 Every save changed the lists of the three appointment statuses | Only a changed one does; none adds no 0 | `UserControlApptAppearance.cs`, `ApptStatusTriggers.cs` (new) | `AnotherArrivedStatus_IsAddedToItsLists`, `NothingChanged_...`, `StatusLists_TakeAStatusOnce_AndNoZero` |
| 15 The time line's color opened on another color | Its own | `UserControlApptAppearance.cs` | `TimeLineColor_OpensOnItsOwnColor` |
| 16 (part) A log line after Cancel | Only after OK | `FormOpenDental.cs` | with 11 |
| 17 Moving subscribers turned a setting of the practice off and on again | It is not touched | `InsSubs.cs` | `MoveSubscribers_NeverWritesThePracticesSetting` |
| 18 Fifteen other windows told no other computer | Each does when it changed something | see section 6 | `ASavedPreference_ReachesTheOtherComputers` (15), `AppointmentPrinting_TheSameTimesOnAnotherDay_AreNoChange` |
| 19 A refused ADP company code was saved | It is not | `FormTimeCardSetup.cs` | `TimeCardSetup_ARefusedAdpCode_IsNotSaved` |
| 20 Allocations Setup was logged as "Auto Codes" | "Allocations Setup" | `FormAllocationsSetup.cs` | `AllocationsSetup_LogsItsOwnName` |
| 21 Billing charges overwrote two of the statements' defaults | They do not | `FormFinanceCharges.cs` | `BillingCharges_LeaveTheStatementsDefaults` |

The tests: `tests/ODOPTSTests/PreferencesWindowTests.cs` (the window itself, opened out of sight, changed and saved on a scratch database) and `PrefEditsTests.cs` (the rules by themselves; `TheWindow_RemembersEverySetting_WithItsName` goes through every setting of the
window), and `tests/M2INSPLANTests/InsuranceFixes2DbTests.cs` for 17. 11, 15, 16, 18, 20 and 21 are checked in the source: their windows need a message box or the main window.

## Why

- **17: no wish is passed on.** The setting is read for one thing only: whether a completed procedure of before today gets a new estimate. Moving subscribers computes the estimates of treatment planned procedures, so turning the setting off did nothing there; it could only stay off when the
  run failed. The test has the setting on and a completed procedure of last month: it gets no estimate, and nothing writes the setting.
- **13: the old status stays in the lists.** The lists say which appointments get no reminder. No window shows them, and nothing tells a status that was put there by an earlier choice from one that belongs there; appointments that still have the old status should not get reminders because the setting changed.
- **8: other percents.** These two are the only percent boxes of the window. The font size of appointments now refuses "NaN" as well.

## What an office should look at

The release note says it: sales tax and discount outside 0 to 100; "Allow estimates to be created for backdated completed procedures" after subscribers were moved; the reporting server where it was turned off before.

## Tests adapted

Tests that read the pages' source look for the new lines: `EditedPrefs.Update...` has the setting's name after its value. In BCLAIMTests, BSERVERTests, ImagingTests, M2APPTTests, M2CLAIMRCVTests, M2IMGTests, M2PAYWTests, M2RECURTests, ODOPTSTests and ToothChartImageTests.

`BenefitsForPlansAndPatPlans_ThoseOfTheListsGiven_OneListMayBeEmpty` (M2INSPLANTests) failed whenever a plan and a patient's plan had the same number, which the new test before it brought about; its made-up numbers can no longer meet.

## Tests run

- On the code before the fixes: 37 of the 48 new Preferences tests failed, and `MoveSubscribers_NeverWritesThePracticesSetting` with "the setting was written". The 11 that passed are the rules by themselves (8 of `PrefEditsTests`) and the
  controls `ATimeThatIsChanged_IsSaved`, `Percents_InRange_AreSaved` and `APercentStoredOutOfRange_DoesNotStopTheOtherSettings`.
- On the fixed code: a full build with analyzers, then AttributionTests 54, BACCTTests 50, BAPPTTests 61, BCLAIMTests 159 (1 skipped), BERATests 75, BPAYTests 187, BSERVERTests 57, BSHELLTests 91, BTIMETests 60, EhrTests 330 (2 skipped),
  FB2Tests 438 (2 skipped), ImagingTests 233, InsuranceTests 50, M2APPTTests 102, M2CLAIMRCVTests 54, M2IMGTests 25, M2INSPLANTests 101, M2MISCTests 101, M2PAYWTests 33, M2RECURTests 55, M2TERMTests 21, MiddleTierMockTests 152,
  NoHqTests 147, ODOPTSTests 267, OpenPmsApiTests 2297 (24 skipped), ProjectFileTests 172 (1 skipped), StatementTests 16 (1 skipped), ToothChartImageTests 276 (8 skipped), UiRefreshTests 599 (93 skipped), UnitTests 1725 (3 skipped): all
  passed; M2INSPLANTests 100 of 101 in that run (the test above), and all of them when it was run again.

## New texts

- "Another computer changed these settings while this window was open, and you changed them as well:" ... "Save your values over the other computer's? No keeps the other computer's."
- "Sales Tax percent must be from 0 to 100."; "Procedure discount percent must be from 0 to 100."
- "These lists have procedure codes that do not exist:" ... "Save everything but these lists? They stay as they were."
- Audit Trail: "MySQL Password changed"; "SSL CA certificate changed"; "Allocations Setup"

## Release notes

In [the next version's release notes](../release-notes/next.md), "Main window and Setup" and "Setup and the program itself".
