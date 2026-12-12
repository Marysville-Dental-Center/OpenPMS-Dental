# DASH-THEME: every shown window in the program's look (built)

Design: [dash-theme.md](../specs/dash-theme.md), from the owner's reports of 2026-12-11 ("edit cell window style doesn't match the theme";
"are there more that didn't get to the new theme? fix all of them"). The plain windows' look it builds on: [UI-PLAIN.md](UI-PLAIN.md).

## The inventory

Every window the shipped program shows, by how it gets the look, with the evidence. "Pictures" are the DASH-THEME gallery's (before on
main, after with this package, 100% and 150%; `DashThemeGallery`, opt-in `OPMS_DASH_THEME_GALLERY`).

| Windows | Before | Now | Evidence |
|---|---|---|---|
| The program's windows (every `FormODBase`), their stock Windows Forms controls included | themed | themed, unchanged | `FormODBase` attaches the shared looks to every stock control (`UiInputFrame.AttachTree`, `UiLooks`; UI-12, UI-13); pictures of three windows whose designers make the most stock controls (Clinic Edit, Clearinghouse Edit, Lab Result Edit): text boxes, combo boxes, check and radio boxes, group boxes and buttons all in the look, the same before and after |
| The program's WPF windows and popups (`FrmODBase`, the combo picker, the month calendar, the floating image windows' popups, tooltips) | themed | themed, unchanged | the WPF theme's brushes (`UiLook`, `UiLookLists`, `UiLookImaging`) |
| `ToolTipOD`, `FormComboPicker` | themed | themed, unchanged | drawn by themselves in the UiTheme tokens |
| The graph library: Edit Cell, Edit Tab (the dashboard), the name prompt, Print Settings, Print Page | frame and controls themed (UI-PLAIN); charts, cell frames, preview grey not | themed | pictures `editcell`, `dashboard`, `nameprompt`, `printsettings`, `printimage`; the printed pages the same pixel for pixel |
| The plain programs shipped beside the program: ServiceManager (3 windows), the update copier, the database settings (2) | themed (UI-PLAIN, UI-PLAIN-2) | themed, unchanged | `PlainLookTests` (constructors and pictures) |
| CodeBase's progress windows and copy and paste message box, ODR's parameter window, the report viewer's dialogs | themed | themed; inside the program the title bar takes the office's Misc Colors | `PlainLookTests`, `ThemeCoverageTests` |
| The imaging device library's capture notice and acquisition status window | Windows' look | themed (`CaptureWindowLook`) | pictures `capturenotice`, `acquirestatus` |
| The 32-bit helper's Topaz signing window | Windows' look | themed (`UiPlainWindow.Attach`, the looks linked as source) | `Helper32TopazWindow_AttachesTheLook`; not drawn (the helper is an x86 program and needs a Topaz pad's control) |
| Inline windows: the camera session window, the camera setup window, the mobile sheet preview, Eligibility Response's print preview | Windows' look | themed (`UiPlainWindow.Attach` where each is made) | `ThemeCoverageTests`; not drawn (a camera, a sheet in the editor, a printed eligibility answer) |

### Left as they are, with why

| Window | Why |
|---|---|
| `FormSplash` | the start-up picture: a borderless image of the program's name, no controls |
| `FormSnap` | never shown (`FormODBase` returns before showing it) |
| `ModuleSwitchBlurOverlay` | a borderless overlay over a module while it switches: a picture |
| `FormFrame` | the WPF windows' frame, drawn by `FramePainter`, the painter `FormODBase` uses |
| The hidden owners in `ControlImages.ToolBarMountAcquire_Click` and `AcquireMulti` | minimized, off the taskbar: the owner of a TWAIN source's own dialog |
| `SheetPrinting.GetToothChartHelper`'s window | never shown: it renders the tooth chart into a picture |
| The designer print preview dialogs of `FormPerio`, `FormQuery`, `FormUserQuery` | no code opens them |
| Windows' own dialogs and message boxes | ui-refresh-plan.md section 1 |
| Programs not shipped (`tools/Build-Release.ps1` ships OpenPmsDental, ServiceManager, UpdateFileCopier, OpenPmsDentalDbSettings and the 32-bit helper): CentralManager, MySQLManager, DocumentationBuilder, the CRUD generator, the HL7 service's debug window, DatabaseIntegrityCheck, UnitTests, PluginExample | developer tools; those with windows already attach the plain look (UI-PLAIN) |

## Done

- `OpenPmsDentalGraph/Base/ChartLook.cs`: `ChartLook.Apply` (screen), `ApplyPrintLook` (printed copies), `SetTitleFont`/`GetTitleFont`;
  `ChartLookClassic` keeps the chart's own values. Applied in `GraphQuantityOverTime` and `GraphIncome`; `TitleFont` goes through it;
  `FormPrintSettings` and `FormPrintImage.ConvertToBmp` call `ApplyPrintLook` after their serializer copy.
- `GraphQuantityOverTimeFilter`: its own and its graph's border off. `DashboardPanelCtrl`: the grid lines in `Stroke`. `DashboardCellCtrl`:
  the drop cell `AccentSubtle`, the delete outline `Danger`, the background back to `Surface`. `Legend`: the hover `SubtleHover`.
- `CodeBase/UI/UiPlainWindow.cs`: a stock print preview's AppWorkspace grey to `SubtlePressed`.
- `CodeBase/UI/UiPlainFrame.cs`: `FuncGetWindowColors`/`GetWindowColors`; `FormODBase.GetWindowFrameColors`; set in
  `LayoutManagerForms.SetLooksScale` with `CaptureWindowLook.ActionAttach`.
- `ImagingDeviceManager/UI/CaptureWindowLook.cs`; the two windows call it; `AcquireStatusWindow` lays out below the band at Load and lays
  out the waiting-images line from the controller's state.
- `OpenPmsDentalHelper32`: the shared looks linked; `TopazSigningWindow` attaches them.
- Inline windows: `ControlImages` (camera session), `FormOpenDentalSetupEntries` (camera setup), `SheetEditMobileCtrl` (mobile preview),
  `FormEligibilityResponseDisplay` (print preview).
- Tests: `ThemeCoverageTests` (every window type and inline window; the helper's window; `ChartLook` on screen and on a printed copy).
  `UiRefreshTests` references the graph library for them. The window checks' scratch copy marks the backup reminder as run today
  (`ScratchDb`), so the monthly reminder no longer stops the in-process start once the dump is a month old.
- `tools/UiFit/element_inventory.py`: Chart, PrintPreviewDialog and PrintPreviewControl rows (UI-13-inventory.tsv regenerated);
  `colour-literals.tsv` regenerated (the cell's three colour literals gone).

## Choices made

- **Screen and print split** rather than one look for both: the printouts are pinned (UQ-5, `PrintGuardTests`), and a chart copied for
  printing is a different object, so the screen look never reaches paper.
- **Auto-fitting labels:** setting a label font turns the chart's auto fit off; `ChartLook` keeps it as it was, caps it at the body size and
  lets it wrap. Without that the printed copy moved by a pixel and a screen label was cut short ("May '...").
- **Hooks, not references:** the imaging device library and the report viewer must not reference CodeBase (the helper compiles the former
  as x86 source); a hook set once by the program keeps the layering.
- **The gallery at 150%** draws in a 96-dpi test process: the charts' point-sized fonts and the band are not scaled there, before or after;
  on a 150% monitor Windows scales them.
