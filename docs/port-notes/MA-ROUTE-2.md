# Port note: MA-ROUTE-2, setup lists part 2 through the OpenPMS API

Design: [api-setup-lists-2.md](../specs/api-setup-lists-2.md), part of the [migration plan](../specs/api-migration.md); rows go through the [adapter](API-ROWS.md). A feature of the fork's own (no Open Dental code).
Specification: OpenPMS-Dental-API `940405e`. **The program is unchanged while the area is off:** `ApiArea.SetupLists` is not in `ApiRouting.AreasInThisBuild`, and every writer then writes the practice database as before.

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
| QuickBooks Online's refresh token | `ProgramPropertyRefreshTokenStore.TryReplace` | rotateProgramLinkSecret | the same |
| eRx Setup, a provider | `NewCropConfig.SetProviderEnabled` | setProviderErxEnabled | in the window only |
| The program's settings | `ForkSettings.Save` | updateProgramSettings | `ProgramSettings...` |
| Dictation's own three settings | `ForkSettings.UpdateValueIfUnchanged` | updateUserProgramSetting | `ProgramSettings...` |
| Six fixes of Database Maintenance | `ProgramSettingsSave.FixByCheck` | runProgramLinksMaintenanceCheck | `EnsuredRows...` |

A credential goes in the request's `Secrets`, as it was typed, only when it differs from the stored one; the API's answers never hold it. The billing credentials' second copy (`BillingChargesL.SendCredentialChanges`, PaySimple's own) is not sent
when routed: `saveProgramLink` stores both. The preferences of CareCredit, Transworld, eClinicalWorks, Mountainside and QuickBooks Online are written after the link was saved.

## What a person notices once it is on

- Cancel in Edit Auto Code, Mount, Prescription Template, Patient Field and HL7 Definition discards everything done in the window.
- A list is not renumbered while it is only read; a move numbers the whole list in one request.
- The Chart's NewCrop check adds no `providererx` row; a missing one counts as disabled.
- Two pick items are merged only when both are stored under the names shown.

## Not routed, and why

Section 7.1 of the design: the wiki (it goes, [wiki-removal.md](../specs/wiki-removal.md)), the predetermination catch-up's lease, the HL7 Windows service.

## Gaps in the specification or the service

- `getHL7Msg` was missing; served at b6429d1, and an HL7 message's note is routed (MA-ROUTE-3).
- `savePatFieldDef` does not say whether it renames the super family grid's columns (`displayfield`); the program does it in a second write.
- The Setup lines of the security log for program links are not said to be written by `saveProgramLink`; the program writes them.
- Which `ETag` the deletes of a record with inner rows take is not said; the program sends that of its `Whole` read.
- `updateProgramSettings` takes 4,000 characters for a value; `EhrValueSetRelease...` rows can hold 60,000 bytes.

## Tests

New: `SetupLists2Tests` (30), `ProgramLinkSaveTests` (12, against `FakeSetupWholesApi`; every credential in them is a made-up word, and the log is searched for each), `SetupListsDirectTests` (6, ODOPTSTests: the area off, on a scratch
database). The windows themselves were built and their source rules checked; none was driven against the stand-in.

Gate of 2026-12-22, a full build with analyzers and 28 suites: 6,672 tests, 6,514 passed, 156 skipped (galleries, devices), 2 failed. Both were ImagingTests that look for the exact text of a call in a window's source
(`Presets_NeedTheImageAdjustPresetsPermission_AndAreLogged`, `SlotWindow_ReadsTheGuideOnLoad_SavesItAfterTheSlot`); they now look for the new call and for what it ends in. Built again in full, ImagingTests then passed 200 of 200.
