# FB-2c-2 to FB-2c-4: every module in its own window

**Design:** [modules side by side (FB-2c)](../specs/fb2-modules-side-by-side.md), slices FB-2c-2 (Treatment Plan, Appointments), FB-2c-3
(Chart) and FB-2c-4 (Imaging, Manage) of 7.2, built together on [FB-2c-1](FB-2c-1.md).
**How-to:** [see two modules at once](../how-to/see-two-modules-at-once.md). **Approved by the owner on 2026-12-04** (gallery G-FB2C-2 in
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv)).

## What was built

- **The modules offered** (`ModuleWindowRules.ListModulesOffered`): Appointments, Family, Account, Treatment Plan, Chart, Imaging and Manage.
  The CRM stays in the main window: its web view is not moved between windows. Each module's window title ("Treatment Plan - Alex
  Sampleton") and its minimum at 96 dpi (`GetMinimumSize96`, from the gallery's audit: Appointments 1000 x 800, Treatment Plan 1000 x 780,
  Chart 1240 x 700, Imaging 900 x 600, Manage 1120 x 600) are in the rules.
- **The main window** skips every module in its own window: `AllNeutral` hides only modules of the main window (`ModuleWindows_HideInMain`),
  and `UnselectActive`, `OnResizeEnd` and the function keys act only on the module shown there (`ModuleWindows_IsShownInMain`).
  `FormOpenDental_Deactivate` saves the Chart treatment note, the Account notes and the treatment plan note only for modules in the main window;
  a module window saves its own (`ModuleWindows_SaveNotes`, on leaving, minimising and closing).
- **Go To** a module in its own window: a claim opens Account's window on it, an appointment or the pinboard Appointments' window
  (`ModuleSelectedGoToAppt`, `ModuleSelectedWithPinboard`), a document Imaging's window (`ModuleSelected(patNum,docNum)`).
- **Keeping current** (5.6): Treatment Plan, Chart and Appointments raise `ModuleRefreshed` too. Imaging and Manage do not: they change no data
  another module shows; they still follow the patient and `RefreshCurrentModule`.
- **Keys:** the module window passes the function keys to Appointments and Chart, and Imaging's capture key, as the main window does.
- **Chart:** `ChartLetterL.WatchProgramClosing` gets the main window before the Chart first moves (only the first window counts), and every
  module runs its one-time start while it is still in the main window.
- **Imaging:** its floating image windows close on a patient change and the mount acquire lock disables every window, as before; the module
  window is one of them.

## Tests

- `tests/BSHELLTests/ModuleWindowsTests.cs`: every module but the CRM is offered; `AllNeutral` hides only modules of the main window and the
  other methods test `ModuleWindows_IsShownInMain`; Deactivate and the window save the three notes; the Go To cases; `ModuleRefreshed` in five
  modules.
- `tests/UiRefreshTests/ModuleWindowsGallery.cs`: Appointments, Treatment Plan, Chart and Manage in their window at their minimum, at 100% and
  150%. Imaging is not pictured: its WPF image area is drawn only on screen.
- Suites: BSHELLTests, M2SHELLTests, UiRefreshTests, WindowChecksTests, NoHqTests.

**Manual check still to do** ([check list](../develop/manual-checks-modules-side-by-side.md)) with two monitors: the Appointments pinboard dragged to the main window, the Chart's tooth chart after a move
to a 150% monitor, Imaging's camera session from its window.
