# Port note: MA-ROUTE-PREFS, the practice's settings through the OpenPMS API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Design: [api-preferences.md](../specs/api-preferences.md) (sections 5 and 6.1; 5.5 says how the program does it), part of the [migration plan](../specs/api-migration.md). Specification: OpenPMS-Dental-API `1c86bf4`, `savePreferences` with
its table of keys, which is made from [api-preferences.tsv](../specs/api-preferences.tsv). The service serves it since `527b3abb`; its code was read against this note, not run.
**When this was built, for 1.0, the program stayed as it was:** `ApiArea.Preferences` was not in `ApiRouting.AreasInThisBuild`, so every window still wrote the `preference` table itself, with the same statements. Changed with the area off too: in a culture with a decimal comma, a number stored
with a point is read as that number (bug 22 of [section 6](../specs/api-preferences.md#6-bugs-found)).

Routed, a save makes no direct write of the preferences that are the API's, signals nothing and writes no log line but where the table of differences says so. A refusal is shown in the API's words, nothing is saved, and the window stays open.

## How a save goes

- **One way in.** `Prefs.Update...`, `PrefC.UpsertRaw` and the five classes with SQL of their own (`PerioMeasures`, `SalesTaxProcs`, `PayPlanGlobalLock`, `EraAutoSplit`, `ApptTimeBars`), and three fixes of Database Maintenance, ask `PreferenceSave.IsRouted` first
  (`OpenPmsDentalBusiness/Api/Preferences`). `PreferenceKeys` knows from the list, which is in the assembly, whether a preference is the API's.
- **One request for a window.** `PrefsL.TrySave` runs the window's own save and collects what it writes, the settings of `forksetting` with it, then sends it. Without a change nothing is sent. A signal or a reload in the middle of it waits until it is saved
  (`PreferenceSave.AfterSaved`, `DataValid.SetInvalid`).
- **Only what the user changed.** A window has a `PrefsShown`, the preferences as it showed them. A value the box still shows is not sent, whatever is stored by now; one that is sent goes with the value shown. The Preferences window knows it itself (`PrefEdits`).
- **Another computer.** `409 changed_elsewhere`: the preferences are read again, and the question of the Preferences window names them all, in the words of the list. Yes sends the user's with the stored values as `ValueOld`; No sends the rest.
- **No answer.** Save pressed again sends the same request with the same key. `PrefEdits.UndoSave` and `PrefsShown` count nothing as saved until the answer is there.
- **Refused.** The API's sentence is shown with what it says of each setting, for a missing permission as well: `ApiTransport` now keeps the `errors` of a `403`, which it had dropped.
- **A credential** goes in without its old value; its value comes back in no answer, and no log line has it.
- **Before anybody is signed in** (`KeepUntilSignIn`): the day of the monthly backup reminder. (Since 2027-01-01 not the switch of Open Dental's supplemental backups: the adoption and the new database turn it off.) This computer uses it at once; it is sent in the background once a user is
  signed in, as that user. The API away, the program starts and works, and sets them again at its next start. A refusal of these is a line in the program's log, never a message.
- **The domain's identifier** (`DomainObjectGuid`, `DomainGuid`): a domain sign-in finds it while none is stored. Whoever stores it decides which domain the practice trusts, so it takes SecurityAdmin, also while it is blank and **with the area off too**: this
  computer uses what it found, in memory and only with the login path it was found at, and stores it when a user with SecurityAdmin signs in; else it finds it again at the next start. A domain sign-in works on a computer where it is never stored.
- **Reading is unchanged:** from the database, into the cache. After every save this computer has what the answer says and reads the preferences again: what the API changed with them (the lists of a new trigger status) need not be in `Changed`.

## What goes where

| | Preferences | How |
|---|---|---|
| `savePreferences` | 703 | above |
| Another operation | 27 | their windows keep their own way until that area is routed: `useSimplePrinterSetup`, `replaceAppointmentTypes`, `saveInsBlueBookRules`, `saveProgramLink`, `runFinanceCharges`, `runLateCharges`, `saveAccountingSetup`, `setAccountingLockDate`, `createPayPeriods` |
| Stay with the program | 28 | written directly: `ReadOnlyServer...`, `ReportingServer...`, `Replication...`, `Archive...`, Central Manager's own, `UpdateInProgressOnComputerName` |
| The program or a job alone | 25 | as today |

`EveryPreferenceOfTheList_GoesTheRightWay` holds this against the list, and `EveryWriterInTheSource_IsInTheList_AndItsWindowShowsARefusal` finds a new writer that is not in it. `EachBox_IsStoredAsTheListSays` holds `Reversed` against the code: the value a ticked box stores, for the functions that store a setting as well. **Central Manager** writes its own database and the practices' over connections of its own
and is never routed (`PreferenceSave.IsOtherProgram`).

## Saves

The tests: **R** `tests/OpenPmsApiTests/PreferencesRouteTests.cs` (the requests, against the fake API), **W** `tests/ODOPTSTests/PreferencesRoutedWindowTests.cs` (the windows, on a scratch database that must stay as it was).

| Save | Window | Test |
|---|---|---|
| Setup, Preferences: 28 pages, the settings of two pages, four settings of the program's own | F/FormPreferences | W, R |
| 45 windows with a Save (or Save as Default) of preferences, one request each | F/ FormPractice, FormRecallSetup, FormShowFeatures, FormGlobalSecurity, FormSecurityLock, FormReportSetup, FormArManager, FormBillingOptions, FormBillingDefaults, FormEbillSetup, FormTaskPreferences, FormAllocationsSetup and others; `UserControlSetupWiz...`; `WpfControlsOD/Frms` | W, R |
| a click that saves by itself | the perio chart's numbers in red, the Account's completed plans, the default clearinghouses, Emergency Now, the time card's boxes, the spell checker's menu and others | R |
| a window that saves as it closes: refused, it asks whether to close without saving | F/ FormTimeCardSetup, FormScheduledProcesses, FormApptViews, FormClinics, FormPatFieldDefs, FormRequiredFields, FormSpellCheck, FormRpProcNotBilledIns | R |
| Database Maintenance: eight checks of a preference | DI/`DatabaseMaintenances`: refused, the check says so | |

## Mixed saves

Written directly in the same save; each is said to the user when the other part fails.

| Save | Written directly | If the other part fails |
|---|---|---|
| Preferences: the reporting and read-only server, the read delay; Report Setup: the reporting server | their preferences, after the request | refused: they are not written |
| Report Setup; Clearinghouse; A to Z folders (SFTP); Graphics; Dental School; a new recall type | the reports, the clearinghouse, the program link, this computer's row, the users' groups, the type with its triggers, before the request | they are saved; the window stays open and Save sends the settings again |
| Sheet defaults with a clinic chosen; Billing Defaults | the clinic's own rows (`clinicpref`): sheets before, messages after | sheets: the clinic's are saved |
| Finance and billing charges, late charges | the day of the run (`...LastRun`), and the charges themselves | the run is done; the settings are not remembered |
| Backup, insurance plan import, Itrans import, the deposit slip | the work itself | it goes on with what the window shows |

## Parity

Each is a **bug** the move fixes (its number in [section 6](../specs/api-preferences.md#6-bugs-found)), a **decision** of the owner, or **to close**, by the API (its number in the list below) or by the program.

| # | What | The program | Routed | Verdict |
|---|---|---|---|---|
| 1 | A page of Preferences refuses, or another part of a save | what was written before it stays | nothing is saved | bug 9 |
| 2 | Two computers change the same setting, in any window | the last save wins; a value this computer had not heard of is written over | the question of the Preferences window | bug 2 |
| 3 | A box nobody touched, in a window other than Preferences, when another computer changed the setting meanwhile | written back to the old value | stays the other computer's | bug 2 |
| 4 | The Audit Trail | a line of its own for some settings (`<words> changed from ... to ...`), "Preferences", "Allocations Setup", "Data Path", "Report settings have been changed." without the setting, and none for the most | one line for each permission, with every setting, its old and its new value | bugs 16, 20 |
| 5 | The global lock's line | under the permission `SecurityGlobal`, also for "Lock includes administrators" in Preferences, Enterprise - General (until this package under `SecurityAdmin`) | under `SecurityGlobal` | the same |
| 6 | The 3D tooth chart's line | under `GraphicsEdit` | under its permission, `GraphicsEdit` | the same; its words are the list's (bug 16) |
| 7 | "Do not include 'None' Appointment View..." | signals `Views` | the program goes on doing it, after the save | the same |
| 8 | Preferences, Main Window - Miscellaneous | tells every computer to read the list of computers again, and writes this computer's own row (`computerpref`) again, unchanged | does not | bug 24 |
| 9 | The API does not answer | (the database is there) | the save is refused, the window stays open; the program works with the settings as they are | decision ("Unavailable until back", [2026-11-29](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29)) |
| 10 | A number in a culture with a decimal comma | stored as typed ("5,50"), or with a point, which was then read as 0 | stored with a point and read as the number | bug 22 |
| 11 | The day of the backup reminder | `2026-12-24 00:00:00` | `2026-12-24` | the same: read alike |
| 12 | The domain's identifier, found by a domain sign-in while none is stored | in memory; stored when a user with SecurityAdmin signs in (until this package: at once, by nobody) | the same, in the background | the same |
| 13 | The backup reminder | at once, before the sign-in | after it, in the background | the same: this computer uses them at once |
| 14 | A new recall type refused for its settings | (cannot happen) | the type stays, and Save sends the settings again | the same outcome once saved |
| 15 | A record somebody hid or deleted while the window was open | saved | refused, in the API's words; one that is stored already stays | the same: no window offers a hidden one |
| 16 | An amount typed with a comma ("1,000") in Billing Options or Finance Charges | stored as typed until bug 23 | refused as no number | Closed: it is sent as a plain number |
| 17 | Strong passwords are no longer asked for, and every user's mark is taken off | the other computers hear of the setting alone, and keep the users' marks as they read them (`Userods.ResetStrongPasswordFlags`, `Data Interface/Userods.cs:1407`, called by `SecuritySettings.UpdateBool`, `Misc/SecuritySettings.cs:30`: neither signals) | they hear of the users too (signal `Security`) | bug 25 |
| 19 | Billing Defaults saved by a user with Billing and without Setup | saved: the window opens from Billing Options and asks for no other permission | refused as a whole, 403: `BillingShowTransSinceBalZero` needs Setup | CLOSED (API): Setup or Billing |
| 20 | The accounts of Electronic Billing saved by a user with Billing and without Setup | saved: the window opens from Billing and asks for no other permission | the settings are saved, then the accounts are refused, 403: `createEbill` and `updateEbill` need Setup | CLOSED (API): Setup or Billing |

Ten differences: seven bugs of the program (2, 9, 16 with 20, 22 to 25), one decision, and two closed by the API (19, 20). The rows marked "the same" end as before. Rows 8, 17, 19 and 20 were found by the [trial](API-TRIAL.md).

## To close by the API

**All of these are closed** (2026-12-29, the service's code read once more). The list stays for what each one asked and for the numbers in the table.

1. The capabilities name no feature for the area (nor at `527b3abb`): the program expects `PreferencesArea` on `/preferences`.
2. Row 19: `savePreferences` takes `BillingShowTransSinceBalZero` with Setup or with Billing. The list said Setup alone, from the page Enterprise - Account, and is corrected. The window's other ten settings were compared with the service's list
   (`1315ab14`): all need Billing, as the window does. They are `BillingDefaultsLastDays`, `BillingDefaultsIntermingle`, `BillingDefaultsSinglePatient`, `BillingDefaultsNote`, `BillingDefaultsInvoiceNote`, `BillingEmailSubject`,
   `BillingEmailBodyText`, `BillingEmailType`, `BillingEmailIncludeAutograph` and, in `forksetting`, `BillingStatementInserterBarcode`.
3. Row 20: `createEbill` and `updateEbill` take Setup or Billing.

Closed with the service `527b3abb`, read in its code:

- `savePreferences` is served (`pref_save.rs:187`): nothing is written before everything is checked, and every key at fault is named with its reason. Its table (`pref_table.rs`) was compared with [api-preferences.tsv](../specs/api-preferences.tsv) by a script, key by
  key: the 783 names, who writes each, its permission, type and allowed values are the same. One label differs, `TextOptOutSendNotification`, whose words changed here on 2026-12-24.
- The checks of values (`pref_keys.rs`, `pref_save.rs:546`, `:635`) are made from that list, which was made from what each window lets the user choose; codes that a window does not look up are not looked up either, and a value that is stored already is always taken.
- `Changed` has the keys that were sent and written (`pref_save.rs:254`). The program takes what it sent and reads the preferences again, so it needs no more.
- What a user without Setup or Security Admin saves by signing in or by a click: the domain's identifier needs Security Admin, the day of the backup reminder is open for today in a save of its own, supplemental backup can only be turned off. The program sends each by itself.

## Before the area is switched on

- With the setup lists, or after them: merging and hiding definitions moves preferences directly until those are the API's (`Defs`, `DefL.MoveTpUnearnedType`), and the settings of `forksetting` that a window saves by themselves go through `updateProgramSettings`.
  With insurance setup and the chart's records, or after them: deleting a clearinghouse and merging problems clear or move a preference in a request of its own.
- The list above; `DirectWriters.tsv`: the table `preference` keeps the writers of what stays with the program.
- **To try against the real service**; the tests' stand-in is not the service:
  1. Preferences saved with one setting of every page; the rows, the line and the signals compared with the program's own save.
  2. Two computers, the same setting; Yes and No.
  3. A sign-in with a domain account on a database without `DomainObjectGuid`, by a user without SecurityAdmin and then by one with it.
  4. The program started with the API stopped: it opens, the reminder comes, a setting is refused with the reason.
  5. Each of the other windows once, with every box changed.

## New texts

- "Nothing was saved. The program goes on with the settings as they are."; "It is not known whether the settings were saved. Save again to be sure."
- "The settings of this window were not saved. Close it without saving them?"

## Tests run

Gate of 2026-12-24, a full build with analyzers and 61 suites; three failed one test each (the list of the HL7 messages' areas, a number's text, the list of colours in the code), were corrected and run again after a second full build,
with `ODOPTSTests` and `ProjectFileTests`. In all 10,560 tests, 10,415 passed, 145 skipped, none failed: `OpenPmsApiTests` 2,362, 24 skipped of 2,386, `ODOPTSTests` 275, `UnitTests` 1,722, 3 skipped of 1,725, `ImagingCaptureTests` 1,032, 9 skipped of
1,041, `UiRefreshTests` 506, 93 skipped of 599, `EhrTests` 328, 2 skipped of 330, `ToothChartImageTests` 268, 8 skipped of 276, `ProjectFileTests` 171, 1 skipped of 172, `NoHqTests` 147, `FormatParityTests` 21. The windows were tried
against a stand-in for the answer on a scratch database (W), not against the real service, and not each of them.

**The domain's identifier, the global lock's line and `Reversed`**: a full build and 6 suites on 2026-12-24: 3,174 tests, 3,148 passed, 25 skipped, 1 failed: `DirectWrites_AreExactlyThoseOfTheList_WhichOnlyGetsShorter` (`ProjectFileTests`), for the
row `payplanperiodskipped` of `DirectWriters.tsv`, which this package does not write. `OpenPmsApiTests` 2,408, 24 skipped of 2,432, `ODOPTSTests` 277, `NoHqTests` 147, `BSHELLTests` 91, `SignatureTests` 55. The start of the program with a
domain account was tried up to the directory's answer, which is made up; Central Manager's sign-in was not tried.
