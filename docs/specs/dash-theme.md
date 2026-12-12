# Every shown window in the program's look (DASH-THEME)

A design added to the UI refresh ([ui-refresh-plan.md](ui-refresh-plan.md)) after two reports of 2026-12-11. The owner first said "edit
cell window style doesn't match the theme" (Reports > Graphic Reports, a cell's Edit Cell window), then asked about the rest of the
program: "are there more that didn't get to the new theme? fix all of them". Built: [port note DASH-THEME](../port-notes/DASH-THEME.md),
which lists every window and how it gets the look.

## 1. What was not in the look

The graph library's windows (Graphic Reports' Edit Cell, Edit Tab, the name prompt, the two print windows) were plain windows already:
UI-PLAIN and UI-PLAIN-2 gave them the window background token, the program's controls and title bar (`UiPlainWindow.Attach`). What did
not match was inside them:

- **The charts.** UI-PLAIN left the charts as content. The chart library drew them with the designer's own look: Microsoft Sans Serif and
  bold Trebuchet MS titles and labels, a 2 px silver border, a black plot frame, dark grey grid lines. That was most of each window.
- **The cells' frames.** Each dashboard cell had three lines around its chart: the table's grid line, the cell's border and the graph's
  border (both drawn by the shared look as one 1 px line each, side by side: a heavy grey double line).
- **The print windows' preview** kept Windows' AppWorkspace grey around the page; the program's own preview has the SubtlePressed token.
- **Small things:** the legend's hover was LightCoral, a dragged graph's drop cell red, the delete outline red.

A search of the rest of the shipped program (section 3) found a few windows made with no look at all: the imaging device library's capture
notice and acquisition status window, the 32-bit helper's Topaz signing window, and four windows the program makes inline with
`new Form()` (the camera session window, the camera setup window, the mobile sheet preview, Eligibility Response's print preview).

## 2. The fix: one mechanism per kind, no window edited by hand for its look

- **Charts: `ChartLook`** (`OpenPmsDentalGraph/Base/ChartLook.cs`), applied once in each graph's constructor. On screen the chart takes the
  tokens: the title in `FontTitle` and `Text`, the axis labels in `FontBody` and `TextSecondary`, axis lines and ticks `StrokeStrong`, grid
  lines `Gridline`, the plot frame `Stroke`, the chart and plot area `SurfaceRaised`, and no border of its own (the window or the grid
  frames it). Labels that fit themselves keep doing so, at most at the body size, and break onto two lines before the chart would cut one
  short. The series' colours are the data's and stay.
- **Printouts stay as they were** (UQ-5 of the UI refresh plan). The print windows copy a chart through its serializer; `ChartLook` keeps
  what it changed (`ChartLookClassic`, on the chart's `Tag`) and `ApplyPrintLook` writes it back on the copy. A title font the code sets
  later (the dashboard's `TitleFont`) goes to the printed copy; the screen keeps the token. The printed page is pixel for pixel the same
  (`PrintGuardTests` and the gallery's print pages).
- **The cells:** the cell's and the graph's two borders are taken off in the graph cell (`GraphQuantityOverTimeFilter`); the dashboard's
  table draws its grid lines again in the `Stroke` token (`DashboardPanelCtrl`). Edit Cell frames its one graph with the window.
- **A stock print preview** with Windows' AppWorkspace grey gets `SubtlePressed` from `UiPlainWindow` (the one shared look of plain
  windows), as `ODPrintPreviewControl` has.
- **The plain windows inside the program take the office's title bar colours:** `UiPlainFrame.FuncGetWindowColors`, set once by the
  program (`LayoutManagerForms.SetLooksScale`) to `FormODBase.GetWindowFrameColors`, so a dashboard window, a progress window or the copy
  and paste message box has the same title bar as every other window when the office changed its Misc Colors. The plain programs
  (ServiceManager, the update copier, the database settings) keep the stock colours: they have no office colours.
- **The imaging device library's windows:** the library references none of the program's projects (the 32-bit helper compiles it from its
  source), so the program gives it the look as it does the report viewer (`RdlViewer.ActionAttachLook`): `CaptureWindowLook.ActionAttach`,
  set once at start-up to `UiPlainWindow.Attach`. Unset (in the helper, in the library's tests) the windows keep Windows' look. The status
  window lays itself out again at Load, below the title band.
- **The Topaz signing window** (the 32-bit helper, its own process) calls `UiPlainWindow.Attach`; the helper links the shared looks as
  source files, as the update copier does (it references no project of this repository).
- **Inline windows** call `UiPlainWindow.Attach` where they are made.

Two hooks set once at start-up are static (`FuncGetWindowColors`, `CaptureWindowLook.ActionAttach`), as the hooks beside them already are
(`UiLooks.FuncGetScaleWindow`, `RdlViewer.ActionAttachLook`): a library that cannot reference the program learns the program's look this
way; nothing else changes them.

## 3. Which windows, and the guard

Every window type in the program's assemblies (OpenPmsDental, CodeBase, WpfControlsOD, OpenPmsDentalGraph, RdlViewer, ImagingDeviceManager)
is a `FormODBase`, or a plain window whose constructor (or a base class's) attaches the look, or one of a short list with the reason
(the splash picture, the never-shown snap preview, the module switch overlay, the WPF frame and two self-drawn popups, drawn in the tokens
already). A method that makes a window inline attaches the look in the same method, or is listed (three hidden or never-shown windows).
`ThemeCoverageTests.ShownWindows_HaveTheProgramsLook` checks it from the compiled code; a new window without the look fails there.
`PlainLookTests` checks the plain programs and the report designer the same way and draws them. The helper's window is checked from its
source (`Helper32TopazWindow_AttachesTheLook`).

The programs that are not shipped (`tools/Build-Release.ps1`: CentralManager, MySQLManager, DocumentationBuilder, the CRUD generator, the
HL7 service's debug window, DatabaseIntegrityCheck, UnitTests, PluginExample) are developer tools; the ones with windows already call
`UiPlainWindow.Attach` (UI-PLAIN), and they are left as they are.

Open Dental's windows only take the program's look: no layout, size or behaviour changes, no designer file changed. One behaviour fix rides
along: the acquisition status window laid out its "images waiting" line only once the window was visible, so on its first showing the line
sat at the top left over the message; it now lays it out from the controller's state.

## 4. Not changed

- **The program's zoom** (Setup > Zoom) is not applied to the plain windows, as before: they draw at the monitor's dpi, like the plain
  programs. Their fonts and layout come from their designers; zooming them is a layout change, not a look.
- **Windows' own dialogs** (open, save, print, colour, font, folder) and message boxes keep Windows' look (ui-refresh-plan.md section 1).
- **Chart content:** the series' colours, the red zero line and the legend's keys are data.
- **The red zero line** (an annotation clipped to the plot area) is drawn at some chart sizes and not at others, in the chart's own look as
  in the new one: where the axis's zero falls on the plot's bottom edge decides it (in a test of 86 heights it was missing at 48 before and
  at 43 with the new look). It is left as Open Dental has it.
