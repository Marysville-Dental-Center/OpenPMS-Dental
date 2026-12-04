# FB-2c-5: a second module on the right side of the main window

**Design:** [modules side by side (FB-2c)](../specs/fb2-modules-side-by-side.md), section 5.11 (round 2; owner, 2026-12-02: "Both", "Per left
module"), built on [FB-2c-1](FB-2c-1.md) and [FB-2c-2](FB-2c-2.md).
**How-to:** [see two modules at once](../how-to/see-two-modules-at-once.md). **Approved by the owner on 2026-12-04** (gallery G-FB2C-5 in
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv)), with the chooser as a row above the right module.

## What was built

- **The right side** (`OpenPmsDental/UI/ModuleSideHost.cs`): a panel docked right in the main window's module area and a splitter left of it,
  kept the module area's last children so they are docked before the module that fills the rest. The right module is moved in and out with
  `LayoutManagerForms.TransferTo`, so there is still one instance of each module.
- **The chooser.** "Beside *left module*:" with None (*module* alone), every module the user may open but the left one, and "Open *module*
  in its own window", and a close mark. It is a thin row above the right module, not in the module's toolbar row as the mock showed: the
  gallery audit found that at a right side about 960 pixels wide, the toolbar row has no free end, and the chooser covered Payment,
  Adjustment and New Claim.
- **The module bar.** Right-click a button: **Show on the right side** (or **Remove from the right side** for the module there). When the
  two do not fit, the item is off and the line under it says why: "Not enough room beside *module*: open it in its own window instead."
  The module on the right has the outline of 5.1 and a mark whose right half is filled. A click on it shows it on the left.
- **Per user and left module** (`FormOpenDentalModuleRight.cs`, `ModuleRightSideFile`): the choice is kept in `ModuleRightSide.txt` beside
  `ModuleWindows.txt`, one line `userNum,leftModule,rightModule` per user and left module, written and read invariantly; a bad line is skipped
  and logged by its number. The default is None. Each module switch, resize, maximise, sign-in and put-back shows the left module's own choice.
- **Widths** (`ModuleWindowRules.TryGetSideWidths`, `GetSideMinimumWidth96`): the left module keeps its natural width, or the splitter's
  place; the right module never gets less than its natural width. When both do not fit, the right side is not shown and the choice is kept
  for when they fit again. The natural widths at 96 dpi, from the gallery's audit: Appointments 900, Family 900 (narrower, the Recall grid's
  Notes column is cut), Account 960, Treatment Plan 995, Chart 1240, Imaging 700, Manage 915. Family and Account fit side by side on a
  1920-pixel screen at 100%; at 150% they need a screen of 2880 pixels.
- **One place at a time.** Choosing for the right side a module that is in its own window puts it back first; opening the right module in its
  own window takes it off the right side. The right module stays visible, so it follows the patient, the signals and `RefreshCurrentModule`
  like the left one, and `ModuleRefreshed` refreshes it after an edit in another module. Its notes are saved when it leaves the right side, and
  on log-off and closing (`ModuleWindows_PutBackAll`).

## Tests

- `tests/BSHELLTests/ModuleWindowsTests.cs`: the widths (natural, the splitter's place, the right module's minimum, the narrow case), the
  choices file (per user and left module, the default None, four kinds of bad line), and the wiring (a module switch releases and applies, the
  resize applies, the right module is not the main window's module, log-off puts it back, the menu item).
- `tests/UiRefreshTests/ModuleWindowsGallery.cs`: Family and Account on a 1920-pixel screen at 100% and a 2880-pixel one at 150%,
  Appointments and the Chart on a 2560-pixel screen at 100%, the narrow case at 150% with the module bar's menu, and the module bar with
  Account on the right side at 100% and 150%. The gallery's module area is a panel of its own size (a test window is clamped to the screen it
  runs on), and its scale is set after the modules are added, as the main window's is.
- Suites: BSHELLTests, M2SHELLTests, UiRefreshTests, WindowChecksTests, NoHqTests.

**Manual check still to do** ([check list](../develop/manual-checks-modules-side-by-side.md)) in the program: dragging the splitter, and maximising and restoring the main window with a module on the right.
