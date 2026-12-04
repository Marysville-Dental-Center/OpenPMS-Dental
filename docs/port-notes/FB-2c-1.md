# FB-2c-1: Family and Account in their own windows

**Design:** [modules side by side (FB-2c)](../specs/fb2-modules-side-by-side.md), sections 5.1 to 5.10 and slice FB-2c-1 of 7.2.
**How-to:** [see two modules at once](../how-to/see-two-modules-at-once.md). **Approved by the owner on 2026-12-04** (gallery G-FB2C-1 in
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv)).

## What was built

- **The module bar** (`UI/ModuleBar.cs`): a right-click on a button raises `ButtonMenuRequested`, and so does a Shift+click (owner,
  2026-12-02: "Right-click or Shift+click"); the selection does not change. `SetPlace` marks a module that is in its own window: the selected
  look's outline only, and a small window mark in the top right corner, both in the `Accent` token. `IsModuleVisible` tells whether a button
  is shown.
- **The window** (`Forms/FormModuleWindow.cs`): an ordinary `FormODBase` window, sizable, with minimise, maximise and close, in the taskbar
  and not owned by the main window. Its minimum is the module's natural width on the layout grid at the window's scale (Family 940 x 600,
  Account 990 x 600 at 96 dpi). Its close is turned into "put back"; it says when it is minimised or restored, when the user leaves it, and
  when it needs a layout.
- **Moving the one instance** (`LayoutManagerForms.TransferTo`): the module control and its children move with their 96-dpi records from the
  main window's layout manager to the window's and back, so the module lays out at the window's scale (a monitor at 150% included) and there
  is never a second instance.
- **The main window** (`FormOpenDentalModuleWindows.cs`, and in `FormOpenDental.cs`): the module bar's menu (Open in its own window, with
  the reason in its tooltip when it cannot; Show its window; Put back in the main window); a left click on a module in a window brings the
  window forward; the main window falls back to the module it showed before, else the first one the user may open. `AllNeutral`,
  `UnselectActive`, `OnResizeEnd` and `FormOpenDental_Deactivate` skip modules in windows; `SetModuleSelected` and `GotoModule_ModuleSelected`
  show the module's window instead (a claim from a report opens Account's window on it). The permission checks of the module bar's click are
  one method, `IsModuleAuthorized`, used by both. Log off and exit put every module back first; the module windows are not in
  `GetOpenForms`, so closing the other windows never asks them.
- **Keeping the modules current** (5.6): Family and Account raise `ModuleRefreshed` at the end of their refresh. After one refreshes itself
  (its own action), every other live module is refreshed once, after the current message; `ModuleRefreshGuard` keeps the main window's own
  refreshes and the refreshes it causes from being passed on, and nothing happens while only one module is live. A minimised window's module
  is hidden, so no refresh reaches it, and is refreshed when restored. After a patient change made without `RefreshCurrentModule` (a Go To),
  a window that shows another patient catches up; the windows' titles follow the patient ("Account - Alex Sampleton").
- **Notes** (5.7): Account's financial and urgent financial notes are saved when the user leaves its window, when it is minimised and before
  it closes.
- **The layout** (5.8): `ModuleWindows.txt` in the user's local application data, one line per user and module,
  `userNum,module,x,y,width,height,maximized,open`, written and read invariantly; a bad line is skipped and logged by its number, a position on
  no screen now is ignored, other users' lines are kept. At sign-in the windows that were open open again; the place is kept after the user
  closes a window, for the next time.
- **Crash report:** "Module window: Account opened / put back" (FB-1).

## Not in this slice

Treatment Plan, Appointments, Chart, Imaging and Manage came next ([port note FB-2c-2](FB-2c-2.md)); the CRM stays in the main window; the
main window's right side (5.11) is separate. The extra `open` field of the layout line is recorded in the design.

## Tests

- `tests/BSHELLTests/ModuleWindowsTests.cs`: the rules (refusals, fallback, first place, layout file round trip and bad lines, the refresh
  guard) and the wiring read from the source.
- `tests/UiRefreshTests/ModuleWindowsGallery.cs` (`OPMS_FB2C_GALLERY`; `OPMS_FB2C_GALLERY_BEFORE=1` for the bar as it was): the module bar
  with its menu and the look of a module in a window, and Family and Account moved into their window with `TransferTo` (asserting the
  module fills it) at the first size and at the minimum, at 100% and 150%, on the fictional practice of DocSampleData.
- `FormModuleWindow` is in `sweep-known.tsv`: it has no controls of its own.
- Suites: BSHELLTests, M2SHELLTests, UiRefreshTests, WindowChecksTests, NoHqTests.

**Manual check still to do** ([check list](../develop/manual-checks-modules-side-by-side.md)) on a computer with two monitors at different scales (7.4): change the patient from each place, add insurance in
Family and see Account change, type a financial note and click into Family, minimise and restore, log off and on, exit.
