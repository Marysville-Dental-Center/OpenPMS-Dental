# RISKY-STEPS: risky steps ask for Security Admin and a clear warning

Owner, 2026-12-24: "Security Admin + warning". A step that changes the whole practice, or that cannot be undone, needs the permission **Security Admin**, asked when it is clicked, in the program's usual words. Then a warning says
what the step does and asks Yes or No; No is the default. Each step that is done has a line in the Audit Trail under Security Admin.

`OpenPmsDental/Logic/RiskyStepL.cs`: `Confirm` (the permission and the warning), `ConfirmWarning` (the warning alone, for a window that opens with Security Admin only), `Log`.

| Step | Where | Logged |
|---|---|---|
| Turn clinics on or off | Setup > Advanced Setup > Show Features, and the Setup Wizard | Clinics on or off, when it is saved |
| Allow insurance estimates for completed procedures with an earlier date | Preferences, Chart - Procedures | the setting, when it is saved, turned on or off |
| Allow adding patients in the program beside an HL7 interface | HL7 Definition, Show Demographics | when the definition is saved |
| Store images in the database | Data Paths | where images are stored, when it is saved |
| Turn off the monthly backup reminder | Global Security Settings: the window needs Security Admin, so only the warning | as before |
| Remove special characters (Spec Char) | Database Maintenance > Tools | when it is done |
| Drop redundant indexes | Database Maintenance > Tools | the indexes, when they are dropped |
| Run fixes that are not safe with replication | Database Maintenance, both windows; once while the window is open | when they are allowed |

The kiosk's password (`FormTerminal`), which the practice sets itself, stays.

Tests: `BPROCTests`, `RiskyStepDbTests`: each step without the permission, after No and after Yes; `EveryRiskyStep_AsksForThePermissionAndAnAnswer` holds the source to it.

Gate (2026-12-24): full build, and passed: `BPROCTests` 237, `EhrTests` 328, 2 skipped of 330, `BDBMTests` 40, `P262ToolsTests` 40, `RegistryTests` 53, `ODOPTSTests` 267, `InventoryTests` 87, `ImagingCaptureTests` 1,032, 9 skipped of 1,041,
`OpenPmsApiTests` 2,348, 24 skipped of 2,372, `MiddleTierMockTests` 152, `NoHqTests` 147, `ProjectFileTests` 171, 1 skipped of 172, `UnitTests` 1,722, 3 skipped of 1,725, `UiRefreshTests` 506, 93 opt-in or skipped of 599.
