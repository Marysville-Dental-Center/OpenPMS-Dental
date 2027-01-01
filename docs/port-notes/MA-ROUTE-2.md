# Port note: MA-ROUTE-2, setup lists part 2 through the OpenPMS API

Design: [api-setup-lists-2.md](../specs/api-setup-lists-2.md), part of the [migration plan](../specs/api-migration.md); rows go through the [adapter](API-ROWS.md). A feature of the fork's own (no Open Dental code).
Specification: OpenPMS-Dental-API `940405e`. **When this was built, for 1.0, the program stayed as it was:** `ApiArea.SetupLists` was not in `ApiRouting.AreasInThisBuild`, and every writer wrote the practice database as before.

Routed, a save makes no direct write, signals nothing and writes no log line that the API writes; this computer reads its own cache again. A refusal is shown in the API's words and the window stays open.

## Plain rows

`Insert`, `Update` and `Delete` of the class, through `ApiRows`; an update gives the row as it was loaded. Tests: `SetupLists2Tests`.

| Table | Class | Its place in the list |
|---|---|---|
| `procapptcolor` | `ProcApptColors` | |
| `questiondef` | `QuestionDefs` | reorderQuestionDefs |
| `sigelementdef` | `SigElementDefs` | reorderSigElementDefs |
| `sigbutdef` | `SigButDefs` | reorderSigButDefs |
| `procbuttonquick` | `ProcButtonQuicks` | |
| `imageadjustpreset` | `ImageAdjustPresets` | |
| `imagingdevice` | `ImagingDevices` | `Move`, reorderImagingDevices |
| `userquery` | `UserQueries` | |
| `apptfielddef` | `ApptFieldDefs` | `Move`, reorderApptFieldDefs |
| `scheduledprocess` | `ScheduledProcesses` (`ApiScheduledProcesses`) | |

## Records saved whole

| Record | Class | Operations | Tables |
|---|---|---|---|
| Auto code | `AutoCodeEdit` | getAutoCodeWhole, saveAutoCode, deleteAutoCode; resetAutoCodes | `autocode`, `autocodeitem`, `autocodecond` |
| Procedure button | `ProcButtonEdit`, `ProcButtons.Move` | getProcButtonWhole, saveProcButton, deleteProcButton, reorderProcButtons; resetProcButtons | `procbutton`, `procbuttonitem`, `procbuttonitemvisit` |
| Mount layout | `MountDefEdit`, `MountDefs.Move` | getMountDefWhole, saveMountDef, deleteMountDef, reorderMountDefs | `mountdef`, `mountitemdef`, `mountitemdefguide` |
| Prescription template | `RxDefEdit` | getRxDefWhole, saveRxDef, deleteRxDef, mergeRxDefs | `rxdef`, `rxalert` |
| Patient field | `PatFieldDefEdit`, `PatFieldDefs.Move` | getPatFieldDefWhole, savePatFieldDef, deletePatFieldDef, mergePatFieldPickItems, reorderPatFieldDefs | `patfielddef`, `patfieldpickitem` |
| HL7 definition | `HL7DefEdit`, `HL7Defs.InsertDeep` | getHL7DefWhole, saveHL7Def, deleteHL7Def | `hl7def`, `hl7defmessage`, `hl7defsegment`, `hl7deffield` |
| Capture settings | `ImagingDeviceSettingsSave` | saveImagingDeviceSettings | `imagingdevicesetting` |

Tests: `SetupLists2Tests.Wholes`; what the same classes write while the area is off: `SetupListsDirectTests`.

## Program links, eRx providers and settings

| Save | Method | Operation | Test (`ProgramLinkSaveTests`) |
|---|---|---|---|
| Any setup window's Save | `SetupListsL.TrySaveProgramLink`, `ProgramLinkSave.Run` | getProgramWhole, saveProgramLink | `AWindowsWrites_AreOneRequest...`, `TheSameValues...`, `AClinicWithoutRows...`, `Refused...`, `ChangedElsewhere...` |
| A property alone, a path override, a stored token | `ProgramProperties.Update`, `SetProperty`, `InsertOrUpdateLocalOverridePath`, `VendorCredentials` | saveProgramLink | `OneWriteAlone...`, `XChargesPassword...` |
| A link of the practice's own | `Programs.Insert`, `Delete` | saveProgramLink, deleteProgram | `ALinkOfThePracticesOwn...` |
| Rows a link needs | `Programs.InsertIfMissing`, `ProgramLinkSave.Ensure` | ensureProgramLinks | `EnsuredRows...`, `Ensure_WhenTheApiCannotBeUsed...` |
| Hide Button for Clinics | `ProgramLinkSave.SaveHiddenClinics` | setProgramLinkHiddenClinics | `EnsuredRows...` |
| Clinics, on closing | `ProgramProperties.InsertForClinic` | copyProgramPropertiesToClinics | the same |
| QuickBooks Online's refresh token | `ProgramPropertyRefreshTokenStore.TryReplace` | rotateProgramLinkSecret, with its expiry | the same |
| eRx Setup, a provider | `NewCropConfig.SetProviderEnabled` | setProviderErxEnabled | in the window only |
| The program's settings | `ForkSettings.Save` | updateProgramSettings | `ProgramSettings...` |
| Dictation's own three settings | `ForkSettings.UpdateValueIfUnchanged` | updateUserProgramSetting | `ProgramSettings...` |
| Six fixes of Database Maintenance | `ProgramSettingsSave.FixByCheck` | runProgramLinksMaintenanceCheck | `EnsuredRows...` |

A credential goes in the request's `Secrets`, as it was typed, only when it differs from the stored one; the API's answers never hold it. The billing credentials' second copy (`BillingChargesL.SendCredentialChanges`, PaySimple's own) is not sent
when routed: `saveProgramLink` stores both. The preferences that five of these windows save go in the same request (`Preferences`,
service `842ec40dd`), so that nothing is half saved; only those that differ from the program's cache are sent:

| Window | Preferences |
|---|---|
| CareCredit | `CareCreditBatchProcessDateTime`, `CareCreditBatchPullbackDateTime` |
| Transworld | `TransworldServiceTimeDue`, `TransworldServiceSendFrequency`, `TransworldPaidInFullBillingType`; the API sets `TransworldDateTimeLastUpdated` back itself |
| eClinicalWorks (Setup and Security Admin) | `HL7FolderOut`, `HL7FolderIn` |
| Mountainside | `HL7FolderOut` |
| QuickBooks Online | `AccountingSoftware`, after a Yes to its question, which is asked before the save then and not after it |

`ProgramLinkSave.SavePreferences` puts them in the save being collected, where `/programs` lists the feature `LinkPreferences` (`ProgramLinkPrefs`). Without the feature, or with the area off, it says no and the window writes them after the link was saved, as before.
A refused save has stored neither. Tests: `ProgramLinkPrefsTests`.

Read once more in the service at `527b3abb` (`setup_program_prefs.rs`, `setup_programs.rs:492`): each window's preferences, their form and its refusals are the program's; eClinicalWorks needs Setup and Security Admin now, as its window does.
QuickBooks Online's link is saved with Accounting Edit alone from the Accounting window; `AccountingSoftware`, and turning the link on or off, need Setup too.

## Parity

Part 2 is in the area's one table, in [MA-ROUTE-1](MA-ROUTE-1.md#parity). The API renames the super family grid's columns with a patient field, writes the Setup lines of program links and takes the `ETag` of a record's
`Whole` read for its delete, which the specification did not say when this was built.

## Not routed, and why

Section 7.1 of the design: the wiki (it goes, [wiki-removal.md](../specs/wiki-removal.md)), the HL7 Windows service, which stops ([HL7-GUARD](HL7-GUARD.md)).

## Tests

New: `SetupLists2Tests` (30), `ProgramLinkSaveTests` (12, against `FakeSetupWholesApi`; every credential in them is a made-up word, and the log is searched for each), `SetupListsDirectTests` (6, ODOPTSTests: the area off, on a scratch
database). The windows themselves were built and their source rules checked; none was driven against the stand-in.

Gate of 2026-12-22, a full build with analyzers and 28 suites: 6,672 tests, 6,514 passed, 156 skipped (galleries, devices), 2 failed. Both were ImagingTests that look for the exact text of a call in a window's source
(`Presets_NeedTheImageAdjustPresetsPermission_AndAreLogged`, `SlotWindow_ReadsTheGuideOnLoad_SavesItAfterTheSlot`); they now look for the new call and for what it ends in. Built again in full, ImagingTests then passed 200 of 200.

The preferences with the link (2026-12-24): `ProgramLinkPrefsTests` (5). Mountainside's and eClinicalWorks' own Save run against the stand-in, without a database; CareCredit's, Transworld's and QuickBooks Online's are read from the source. With the
preferences written beside the link again three failed. Gate: a full build with analyzers and 17 suites, 5,535 tests, 5,417 passed, 118 skipped, none failed: `OpenPmsApiTests` 2,494, 24 skipped of 2,518; `ProjectFileTests` 171, 1 skipped of 172.
