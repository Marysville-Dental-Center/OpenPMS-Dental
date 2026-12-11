# Modules side by side (package FB-2c)

**What this is.** A module (Family, Account, Treatment Plan and the others) can be taken out of the main window into its own ordinary
window, so two modules are on screen at once: Family in the main window and Account beside it, on the same monitor or on a second one.
The window always shows the program's current patient, and changes with it.

**Date.** 2026-12-02. **Status.** The owner answered section 9 on 2026-12-02. Every module but the CRM opens in its own window: slice FB-2c-1
([port note FB-2c-1](../port-notes/FB-2c-1.md)) and slices FB-2c-2 to FB-2c-4 ([port note FB-2c-2](../port-notes/FB-2c-2.md)). The CRM stays in
the main window (its web view is not moved). The right side of the main window (5.11) is built ([port note FB-2c-5](../port-notes/FB-2c-5.md)):
its chooser is a row above the right module rather than in its toolbar row (the gallery audit: at that width the toolbar row has no free end).

**Round 2 (staff's look at the mocks, 2026-12-02).** Staff: "Right now, Open PMS window is not wide enough, most modules are only taking up
half screen on the left, while the right side is empty space. I want the right side of the screen to show any of the other modules. Make
it customizable." The owner chose **both** (as cards): the main window's right side shows a second module (section 5.11, mock 4), chosen
per left module and remembered per user ("Per left module (Recommended)"), and a module can still open in its own window for a second
monitor (sections 5.1 to 5.10).

**The request.** Staff asked, 2026-12-02 (quoted exactly): "The modules on the left side (account, family, tx plan, etc) allow them to be
opened at the same time. I want to be able to see both Family and Account at the same time, etc. Without having to click back and forth."

**The owner, 2026-12-02** ([owner-questions.md](../decisions/owner-questions.md), "Staff requests may replace Open Dental's behaviour"):
"Obey what staff wants. change my earlier rule. You can replace OD"; "Design now, build after". This is one of the five requests of package
FB-2. [CLAUDE.md](../../CLAUDE.md) states the rule: Open Dental's own modules and windows stay as they are unless staff ask for a change,
and a staff request may replace Open Dental's behaviour, with a design and approval. This document is that design.

**Related.** [Visuals in their own windows](visuals-in-own-windows.md) (the camera session, the X-ray preview and the graphical perio chart
in ordinary windows: the pattern this design reuses), [where UI elements go](ui-organization.md) (sections 2.2 and 2.6; its section 1 and
U11 still say Open Dental's modules are never changed, see section 8), the layout grid ([port note UI-12](../port-notes/UI-12.md)).

## Mocks

Pictures for staff to review before anything is built (owner, 2026-12-02: "Don't start implementing. commit and push the design with
mocks. I'll have staff review first."). Each shows the program at 100%, today's window first where there is one, then the change with
numbered callouts explained under the picture. Fictional data only. How they were made: [fb2-mocks/README.md](fb2-mocks/README.md).

**Mock 1. Open a module in its own window.** Approved by the owner (2026-12-02). The module bar's right-click: Open in its own window, with Shift+Click shown beside it.

Today:

![Open a module in its own window, today](fb2-mocks/fb2c-module-bar-menu-before.png)

Mock: not built:

![Open a module in its own window, mock: not built](fb2-mocks/fb2c-module-bar-menu-after.png)

**Mock 2. A module that is in its own window.** Approved by the owner (2026-12-02). The button's outline look and window mark; its right-click offers Show its window and Put back in the main window.

![A module that is in its own window, mock: not built](fb2-mocks/fb2c-module-bar-in-window-after.png)

**Mock 3. Family and Account side by side.** Approved by the owner (2026-12-02). Family in the main window, Account in its own window on the second monitor, both on the same fictional patient.

Today:

![Family and Account side by side, today](fb2-mocks/fb2c-family-and-account-before.png)

Mock: not built:

![Family and Account side by side, mock: not built](fb2-mocks/fb2c-family-and-account-after.png)

**Mock 4. A second module on the right side of the main window (round 2).** Approved by the owner (2026-12-02). On a wide screen, Family at its natural
width on the left and Account on the right, with "Beside Family:" choosing the right side's module.

![A second module on the right side of the main window, mock: not built](fb2-mocks/fb2c-right-side-after.png)

## 1. Summary

- **Recommended: option A**, a module in its own standalone window, opened from a new right-click menu on the module bar ("Open in its own
  window"). The window has minimise, maximise and close, is in the taskbar, and can go to any monitor or be snapped beside the main window.
- **The module is moved, not copied.** The main window has one instance of each module control; opening a module in its own window moves
  that instance into the window (as the camera session moves into its window today), and closing the window puts it back. There is never a
  second Account module in memory, so nothing is edited twice and every refresh that reaches the module today still reaches it.
- **One patient.** The window always shows the main window's current patient. Selecting a patient anywhere (the main window, a family
  member in Family or Account, an appointment) changes every open module. No pinning of another patient in the first slices.
- **First slice: Family and Account** (the request's example), then Treatment Plan and Appointments, then Chart, then Imaging, Manage and
  the CRM.
- **No new data and no schema change.** The modules keep reading and writing Open Dental's data as they do today; only the window that
  holds them changes. The window positions are remembered on the computer, per user, in a local file.

## 2. How modules work today

Read from `OpenPmsDental/Main Modules/FormOpenDental.cs`, `FormOpenDental.Designer.cs`, `OpenPmsDental/UI/ModuleBar.cs`,
`OpenPmsDentalBusiness/UI/GlobalFormOpenDental.cs` and the module controls in `OpenPmsDental/Main Modules/` at commit `8ae1f2190`.
Line numbers are of that commit.

### 2.1 The module bar and the module area

- **`ModuleBar`** (`UI/ModuleBar.cs`) is a custom-drawn control docked left. It holds eight `ModuleBarButton`s (Appts, Family, Account,
  Tx Plan, Chart, Imaging, Manage, and CRM, hidden until the CRM is served) and exactly one `SelectedIndex`/`SelectedModule`. It raises
  `ButtonClicked` on a left click (with `Cancel`, which restores the previous selection) and `SlotsChanged` when a button takes or gives up
  its slot. It has **no right-click menu** and no notion of a second selected module. `SetVisible` hides modules for Show Features and the
  HL7 and eCW modes (`FormOpenDental.cs` 1650-1689).
- **The module area.** The constructor (`FormOpenDental.cs` 196-237) creates one control per module, each `Visible=false` and
  `Dock=Fill`, all in `splitContainer.Panel1`, through the main window's `LayoutManager.Add` (`controlImages` later, with `AddUnscaled`,
  617). `splitContainer.Panel2` holds the Patient Dashboard (`UserControlDashboard`). The task list (`userControlTasks1`, with
  `panelSplitter`) docks below or to the right.
- **Switching.** `moduleBar_ButtonClicked` (3818) checks the module's permission (`AppointmentsModule`, `FamilyModule`, `AccountModule`,
  `TPModule`, `ChartModule`, `ImagingModule`, `ManageModule`, `CommContacts`), then `UnselectActive()` (calls `ModuleUnselected` on every
  visible module, 4010), `AllNeutral()` (sets every module `Visible=false`, 3994) and `SetModuleSelected(true)` (3899), which makes the
  chosen control visible, calls its `InitializeOnStartup()` once and its `ModuleSelected(PatNumCur)`. Only one module is visible at a time;
  the code tells which module is "current" by its `Visible` property.
- **Going to a module from elsewhere.** `GlobalFormOpenDental.GoToModule` / `EventModuleSelected` end in `GotoModule_ModuleSelected`
  (3774), which can also select a patient and open Account on a claim, Appointments on an appointment or the pinboard, or Imaging on a
  document.

### 2.2 The one current patient

- **`FormOpenDental.PatNumCur`** (262) is a `static` property: the one patient of the program. Its setter notes the change for a crash
  report (FB-1), writes the Patient Selected audit entry when the office turned it on, and fires `ODEvent` `Patient`.
- **Selecting a patient.** The main toolbar's Select Patient (`toolButPatient_Click`, 948, with `TrySetPatient`), the patient drop-down
  (`menuPatient_Click`) and, from the modules, **`GlobalFormOpenDental.PatientSelected`** (a static event the main window subscribes to,
  `Contr_PatientSelected`, 2220). The modules call it often: Family 10 times, Account 11, Appointments 17, Chart 5 (choosing a family member,
  after editing the patient, after a deleted or archived patient is found). Each call sets `PatNumCur`, optionally refreshes the current
  module, refreshes the task list's patient tickets and calls `FillPatientButton` (2142).
- **`FillPatientButton`** sets the main window's title (`PatientL.GetMainTitle`, with the patient's name), the recent-patient menu, runs the
  `PatientOpen` automation, enables the main toolbar's patient buttons (`UpdateToolbarButtons`, 1880: Commlog, E-mail, Letter, Forms, Label,
  Popups need a patient), closes the Imaging module's floating image windows (`controlImages.CloseFloaters()`), and shows the patient's
  popups (`FormPopupDisplay`, modal) once per new patient.
- **`RefreshCurrentModule`** (4035) passes `PatNumCur` to **every module whose `Visible` is true** (in practice one): `ModuleSelected` for
  Family, Account, Treatment Plan, Chart, Imaging and Manage; `RefreshModuleDataPatient` for Appointments. `GlobalFormOpenDental.
  RefreshCurrentModule` raises it from anywhere. The main toolbar's actions call it after they change something (for example a new commlog,
  `toolButCommlog_Click`, 2361).

### 2.3 Each module's lifecycle and its state

| Module | `ModuleSelected` | Data / screen | Toolbar | State it keeps |
|---|---|---|---|---|
| `ControlFamily` | `(patNum)` 635 | `RefreshModuleData` 3132 (`FamilyModules.GetLoadData`, which writes the module-visited security log entry when the patient changed) / `RefreshModuleScreen` 3172 | `LayoutToolBar` 570, its own `toolBarMain` | Instance fields: `_patient`, `_family`, plans, subscribers, benefits, recalls, super family, `_patNumLast`; the main window sets `CrmCommunicationAvailable`, `ActionOpenCrmCommunication`, `FuncIsWorkflowHistoryShown`, `ActionWorkflowHistory` |
| `ControlAccount` | `(patNum)` 2346; `(patNum, claimNum)` 2426 | `RefreshModuleData` 2688 / `RefreshModuleScreen` 2747; `LayoutPanelsAndRefreshMainGrids` on resize | `LayoutToolBar` 2301, `ToolBarMain` | Instance fields: `_dataSetMain`, `_patient`, `_family`, the financial and urgent financial notes being edited (`IsFinNoteChanged`, `IsUrgFinNoteChanged`), the Service Date View window |
| `ControlTreat` | `(patNum, hasDefaultDate)` 201 | 239 / 287 | 176 | `PatientCur`, plans, the treatment plan note (`HasNoteChanged`) |
| `ControlChart` | `(patNum, ...)` 4737-4787, `ModuleSelectedErx` | `RefreshModuleData` 7325 / `RefreshModuleScreen` 4811 | 4605 | The shared patient data object `Pd` (set by the main window), the treatment note (`IsTreatmentNoteChanged`), eRx, the tooth chart; `ChartLetterL.WatchProgramClosing(FindForm())` counts only the first window |
| `ControlImages` | `(patNum, docNum)` 526 | 3788 / 3813 | `LayoutToolBars` 282 | Floating image windows, the camera and capture sessions, `LockODForMountAcquire`; added with `AddUnscaled` |
| `ControlManage` | `(patNum)` 702 | 811 / 834 | designer buttons | Office-wide, little patient state |
| `ControlAppt` | `(DateTime)`, `(patNum, ...)` 2777-2851 | `RefreshModuleDataPatient` 3107, `RefreshModuleDataPeriod` 3121 | 2746 | The date, views, operatories, pinboard, waiting room |

- **No module keeps static mutable state.** Every field above is an instance field; what is shared is outside the modules: `PatNumCur`,
  `GlobalFormOpenDental`'s static events, `ODEvent`, the caches.
- **The modules do not need the main window as their parent.** They open child windows with `FindForm()` (`ShowNonModal(FindForm(), ...)`,
  `Show(FindForm())`), which works in any window, and talk to the main window only through `GlobalFormOpenDental`. The camera session
  already moves between the Imaging module and its own window (`ControlImages.controlCameraSession_EventFullScreenToggle`, 3050, and
  `ExitCameraFullScreen`, 3087).
- **Self-refresh.** After their own actions the modules refresh themselves by calling their `ModuleSelected` or `RefreshModuleData` (Account
  77 times, Chart 60, Appointments 42, Family 38, Treatment Plan 21). They do not refresh other modules; switching modules refreshes the newly
  shown one. At the end of `ModuleSelected`, Family, Account, Treatment Plan, Chart and Appointments fire `ODEvent` `ModuleSelected` with
  their loaded data, which the Patient Dashboard listens to.

### 2.4 Signals and saving

- **`ProcessSignalODs`** (3507) handles other workstations' changes: Appointments refreshes its period when `controlAppt.Visible`;
  Treatment Plan and Account refresh on a `TPModule` or `AccModule` signal for their patient **when visible**; everything else goes through
  `RefreshLocalDataPostCleanup` (cache refresh, toolbars laid out again for `ToolButsAndMounts`, 1693-1709).
- **Notes saved on leaving.** Account saves its financial notes in `ModuleUnselected` and in the text boxes' `Leave`; Chart and Treatment
  Plan save their notes likewise. Because `Leave` does not fire when the user moves to another window, `FormOpenDental_Deactivate` (7091)
  saves the Chart treatment note, the Account notes and the treatment plan note.
- **Layout.** `OnResizeEnd` (870) lays out the visible module (`controlAccount.LayoutPanelsAndRefreshMainGrids()`,
  `controlChart.LayoutControls()`, ...). DPI changes go through `LayoutManagerForms` of the main window, which tracks every module control
  at 96 dpi and supports removing a control and adding it again (`LayoutManagerForms.Add`, `Remove`).

### 2.5 What two live modules need

1. **A second place to show a module**, a window or a pane, with its own layout and DPI.
2. **Two modules "current" at once.** `AllNeutral` and `UnselectActive` must leave the module in its own window alone; `SetModuleSelected`
   and `GotoModule_ModuleSelected` must know a module is elsewhere.
3. **Both refreshed on a patient change.** `RefreshCurrentModule` already refreshes every visible module, so a module that stays the same
   instance and stays visible in its own window follows the patient with no change there.
4. **One refreshed after the other changes data** (a new insurance plan in Family changes Account's estimates). Today no module refreshes
   another; this is new (section 5.6).
5. **Notes saved when focus leaves the window** that holds the module, as the main window's `Deactivate` does.
6. **Two instances of a module control** would need all of the main window's wiring for each (CRM, workflow, `Pd`, image click), would
   double the memory of that module (Account's data set, Chart's tooth chart and grids) and would let one record be open twice; signals and
   `RefreshCurrentModule` refer to the single fields (`controlAccount`), so a second instance would miss them. Moving the one instance avoids
   all of this.

**Cost of a second live module.** No extra memory with one instance per module. Each patient change refreshes one more module: one more
`GetLoadData` (Family: the family, plans, benefits, recalls and fields; Account: the account data set, the largest of the patient modules). Slice 1 measures both with the
existing `Logger` timings (`LogPath.AccountModule`) before and after, and a minimised module window is not refreshed until it is restored
(section 5.6).

## 3. What Open Dental offers

Checked on 2026-12-02 in the public manual (opendental.com/manual) and in this repository's parity lists for 24.4 to 26.2
([features-24.4](features-24.4.md) to [features-26.2](features-26.2.md)):

- **Two instances.** The manual's Modules page, under "Two Modules Open at Same Time": "Sometimes you may want two modules open at the same
  time. For example, you may want to view the appointment schedule while managing accounts. Or perhaps you want to compare two different
  patients side by side. In these scenarios, simply open two instances of Open Dental." The command-line page adds that a launch with
  arguments starts a new instance and that `Module=Account` opens a module at start. Each instance signs in on its own, selects its own
  patient and holds the whole program in memory. This program allows the same (it has no single-instance check), so it works today.
- **Patient Dashboard.** A customizable, sheet-based view of basic patient information on the right side of the main window, enabled per
  user (Tools > Patient Dashboards). The program has it (`UserControlDashboard`, `splitContainer.Panel2`). It is a summary of chosen fields,
  not a module: no toolbar, no editing of the account or the family.
- **No module in its own window, no split view, no combined Family and Account view** in any release through 26.2: the parity lists and
  the manual pages for the Family, Account and Modules list nothing of the kind.

So the request is not parity: it replaces Open Dental's behaviour (one module at a time in one window) at staff's request, under the owner's
rule of 2026-12-02.

## 4. Options

| | Option | How | Cost | Risk |
|---|---|---|---|---|
| **A** | **A module in its own window** (recommended) | Right-click a module button > "Open in its own window": the module control moves from the main window into an ordinary window; closing the window puts it back. It follows the current patient. | Medium: one new window class, the module bar's menu and marker, the moves in `FormOpenDental` (about ten methods), one event per module; per module, its layout on resize and its notes on deactivate. Done module by module. | Moving a control between two windows' layout managers and DPIs; cross-module refresh after an edit (5.6). No double edits (one instance). |
| B | Split view in the main window | Two modules side by side in `splitContainer.Panel1` with a splitter, the pair chosen per user | High: every module was laid out for the full width of the main window; at half width (a 1920-pixel monitor at 150% leaves about 600 pixels each beside the module bar) Account's grids, Family's insurance columns and the Chart are cut, which the layout grid forbids ("nothing is cut at 100% or 150%"), so each module needs a narrow layout. Two modules' toolbars in one window. | Cut columns and a crowded window on one monitor; cannot use a second monitor; a special mode, against "Native UI". |
| C | A combined Family and Account view | A new window (or module) with the family, insurance and account grids together | High for one pair: a third copy of grids that exist in two modules, kept in step with both | Only the pair it was built for, while staff asked for "etc."; a new UI to learn; duplicated logic. |
| D | Two instances (Open Dental's advice) | Start the program twice | None | Two sign-ins, the whole program twice in memory, and the patient chosen separately in each: the clicking back and forth staff want to stop. Stays possible for comparing two patients. |

**Recommendation: A.** It is what staff asked for, for any pair of modules ("etc."), and keeps each module exactly as staff know it,
toolbar and right-click menus included. It follows the program's rule for visuals (an ordinary standalone window: Windows' own snapping,
Win+Left/Right, maximise and second monitors give side by side on one monitor or two, with no special mode). Moving the one instance keeps
memory flat, keeps signals and `RefreshCurrentModule` working unchanged, and rules out two copies of one record being edited. B costs a
narrow layout for every module and still breaks the layout grid; C answers one pair only.

## 5. The design (option A)

### 5.1 Opening a module beside another

- **The module bar gets a right-click menu** on each module button, with one item that changes with the module's place:
  - **Open in its own window** while the module is in the main window;
  - **Show its window** and **Put back in the main window** while it is in its own window.
- **A left click on a module that is in its own window** brings that window forward (restores it when minimised) instead of switching the
  main window; the main window keeps the module it shows. The button shows the module is elsewhere: the button is drawn with the selected
  look's outline only (not filled) and a small window mark in its corner, both from `UiTheme` tokens. Question 3.
- **Shift+click** on a module bar button also opens it in its own window, from slice 1, beside the right-click menu item (owner,
  2026-12-02, question 2: "Right-click or Shift+click"); the menu item shows Shift+Click as its hint.
- **When the module shown in the main window is opened in its own window**, the main window switches to the module it showed before; when
  there was none, to the first module the user may open (`Security.GetModule`). The main window always keeps one module: the item is
  disabled, with the reason in its tooltip, when no other module the user may open is left in the main window.
- **The window opens** on another monitor, maximised, when the computer has more than one; with one monitor, in the right half of the main
  window's monitor (the main window is not moved; Win+Left snaps it beside). After the first time, where the user last had it (5.8).
- **Permissions.** Opening a module in its window checks the same permission as clicking its button (the `moduleBar_ButtonClicked` checks,
  moved into one method both call). A missing permission says which permission is needed (`Security.IsAuthorized`), as today.
- **Which modules.** All of them in the end, slice by slice (section 7): Family and Account first. Not offered while the module is hidden
  (Show Features, HL7) or in eCW tight or full mode (Family is `ControlFamilyEcw` there).
- **How many.** One window per module (there is one instance). Several modules may be in windows at once (Family and Account beside a main
  window on Appointments, for instance).

### 5.2 The window

- A new `FormModuleWindow : FormODBase` holding one module control, `Dock=Fill`. Ordinary and standalone: not modal, sizable, minimise,
  maximise, close, **in the taskbar and not owned** by the main window (an owned window always stays above its owner, which would cover the
  main window when the two overlap on one monitor). It closes when the main window closes.
- **Title:** the module's name and the patient, as the main window's title shows the patient (`PatientL.GetMainTitle`): "Account - Jane
  Doe". With no patient selected, the module's name only. The title is updated with every patient change.
- **Minimum size:** the module's own minimum on the layout grid at the window's DPI, so nothing is cut at 100% or 150%; the window cannot be
  made smaller than that.
- **The module's own toolbar and right-click menus come with it** (they are inside the module control). The main toolbar (Select Patient,
  Commlog, E-mail, Text, Letter, Forms, Tasks, Label, Popups), the menu bar, the task list and the Patient Dashboard stay in the main window
  only: they act on the one current patient, which both windows show. The window's title tells whose record it is.
- **Keyboard:** the module's keys work in its window; the main window's menu shortcuts work in the main window.

### 5.3 Moving the control

- **Out:** `UnselectActive` for that module if it was shown in the main window; `LayoutManager.Remove(control)` of the main window;
  `controlX.Visible=true` inside the new window, added through the window's `LayoutManager.Add` at the window's DPI; then
  `InitializeOnStartup()` and `ModuleSelected(PatNumCur)`, as `SetModuleSelected` does.
- **Back** (the window's close button, Alt+F4, "Put back in the main window", log off, program exit): the notes are saved (5.7),
  `ModuleUnselected()`, the control is removed from the window's layout manager and added again to `splitContainer.Panel1` with
  `Visible=false`; the main window's module does not change. As the camera window does, the close is turned into "put back" and the window
  is then closed and disposed.
- **`FormOpenDental` learns which modules are in windows** through one small class, `ModuleWindows` (in a new partial file
  `FormOpenDentalModuleWindows.cs`, like `FormOpenDentalCrm.cs`): which module is where, open, show, put back, and the remembered layout.
  The logic that decides (may this module be opened, which module the main window falls back to, where the window opens, parsing the
  layout file) is in a class with no window, testable without a database.
- **Changed in `FormOpenDental`:** `AllNeutral` and `UnselectActive` skip modules in windows; `SetModuleSelected` and
  `GotoModule_ModuleSelected` show the module's window instead of switching the main window when the module is in a window (so "go to the
  claim in Account" from a report opens Account's window on that claim); `OnResizeEnd` and `LayoutControls` lay out only the modules in the
  main window; `FormOpenDental_Deactivate` saves only what is in the main window; `LogOffNow` puts every module back first.
- **Unchanged:** `RefreshCurrentModule`, `ProcessSignalODs` and `RefreshLocalDataPostCleanup` keep testing `Visible`: a module in its own
  window is visible, so it follows the patient, the clinic, the signals and the toolbar refreshes exactly as when it is shown in the main
  window.

### 5.4 Which patient each window shows

- **Always the main window's current patient**, `PatNumCur`. A patient chosen anywhere (Select Patient, the recent-patient menu, a family
  member in Family or Account, an appointment in Appointments, a task) goes through `PatNumCur` and `RefreshCurrentModule`, so every open
  module changes with it.
- **No pin** in this package (question 6). The modules choose the program's patient through the static `GlobalFormOpenDental.
  PatientSelected` from dozens of places; a pinned window would either change the whole program's patient when a family member is clicked
  in it, or need every one of those calls routed per window. And with two patients on screen, the main toolbar's Commlog, Letter or Popups
  would act on a patient other than the one in the window the user just looked at. To compare two patients, two instances still work
  (section 3).

### 5.5 What happens on a patient change

1. `PatNumCur` changes (audit entry, crash-report note, as today).
2. `RefreshCurrentModule` refreshes the main window's module and every module in a window that is not minimised (5.6).
3. `FillPatientButton`: the main window's title, the toolbar, the automation, the popups once (from the main window, as today); and the
   module windows' titles.
4. A deleted or archived patient found by the first module's refresh resets the patient to none through `PatientSelected(new Patient())`;
   `RefreshCurrentModule` reads `PatNumCur` for each module, so the next module refreshes with no patient and the message shows once.
5. Each module writes its own module-visited security log entry, as it does when visited today (`_patNumLast`): two modules on screen are
   two modules seen.

### 5.6 Keeping the two modules current

- **Patient change, clinic change, signals:** unchanged (5.3), since a module in a window stays visible.
- **After a change in one module** (insurance added in Family, a payment in Account, a procedure set complete in Chart): each module
  control gets a public event `ModuleRefreshed`, raised at the end of its `ModuleSelected` (a new member of the module class in the
  `OpenPmsDental` project, not in CodeBase or the business layer, so no wide rebuild). `ModuleWindows` listens: when one module refreshes
  itself outside `RefreshCurrentModule` (its own action), every other live module on the same patient is refreshed once, after the current
  message (`BeginInvoke`), with a guard so the refresh it causes is not passed on again. Nothing is refreshed when only one module is live,
  so the program with no module windows behaves as today.
- **Main toolbar actions** (Commlog, Letter, Forms) already call `RefreshCurrentModule`, which reaches the windows.
- **A minimised module window** is marked stale instead of refreshed, and refreshes when restored, so a forgotten window costs nothing.
- **Other workstations** change data through signals, as today: `AccModule` and `TPModule` refresh Account and Treatment Plan when their
  patient changed; Family and Chart have no patient signal of their own in `ProcessSignalODs` today, in either place, and that stays (Open Dental's behaviour).

### 5.7 Notes and edits

- **Notes saved on leaving the window.** `FormModuleWindow` saves its module's notes on `Deactivate` and before it closes, with the same
  checks as `FormOpenDental_Deactivate`: Account's financial and urgent financial notes (`canUpdateFinNote`, `UpdateFinNote`, ...), Chart's
  treatment note, the treatment plan note. The main window's `Deactivate` keeps doing it for the modules in it.
- **No double edits:** one instance per module, and the edit windows the modules open (`FormPatientEdit`, payment, claim) are modal as today.
  A modal edit window opened from the Account window blocks the Family window too, as it blocks the main window today.

### 5.8 Remembering the layout

- **Per user, per computer**, the program remembers which modules were in windows and each window's bounds and state (normal or maximised),
  and opens them again at the user's next sign-in on that computer. Window positions belong to the computer's monitors, so they are kept on
  the computer, as the Waiting Room window's bounds are (`WaitingRoomWindowBounds`, `OpenPmsDental/Forms/FormWaitingRoom.cs`): a text file
  in the user's local application data (`ModuleWindows.txt`), one line per Open PMS user and module: user number, module name, x, y, width,
  height, maximised, and whether it was open (FB-2c-1: so a closed window still opens where it was the next time), written and parsed
  invariantly. No patient data, nothing in the database.
- A saved position that is on no screen now is ignored (the window opens as in 5.1); a module the user may no longer open is skipped; a bad
  line is ignored with a line in the log.
- No setting is needed: this is the user's arrangement, not a value that shapes how the practice runs.

### 5.9 Monitors and DPI

- The window is an ordinary per-monitor window (PerMonitorV2, `FormODBase`), so moving it to a monitor with another scale rescales it and
  its module through the window's `LayoutManagerForms`, as any window. The move between the main window and the module window passes the
  control from one layout manager to the other at the target's scale; slice 1 tests main window and module window on monitors at 100% and
  150%.
- Snapping (Win+Left/Right), maximise and the taskbar work as for any window.

### 5.10 Closing and signing off

- Closing the module window puts the module back in the main window (5.3).
- **Log off** puts every module back and closes the windows before `UnselectActive`; the layout is kept for the user's next sign-in.
- **Program exit** saves the notes, saves the layout, puts the modules back and closes the windows before the main window's own closing.
- **A module hidden while in its window** (Show Features or HL7 changed through a signal) is put back and its window closed.
- The crash report notes "Module window: Account opened / put back" (FB-1).

### 5.11 The right side of the main window (round 2)

FB-3c ([fb3-revisions.md](fb3-revisions.md), section 4, 2026-12-11) narrows the Family module: Recall under Family Members and Insurance
Plans as wide as its plans, so Family's natural width is 600 px at 100% instead of 900.

Section 4 set option B (a split main window) aside because modules cut at half width. Staff's round 2 answers that: most modules lay
out at a fixed natural width (the Account module uses about 990 of 1440 pixels at 100%, Family's insurance column is fixed), so on a wide
screen the right part of the main window is empty, and a second module fits there without cutting the first. The owner chose this
together with option A.

- **The right side.** The module area (`splitContainer.Panel1`) gets a second place for a module, right of the shown one, with a splitter
  between them. The Patient Dashboard and the task list keep their places at the window's edge.
- **Choosing it.** A drop-down at the right end of the right module's toolbar row, "Beside *left module*:", lists None and every module
  the user may open except the one on the left, and "Open *module* in its own window". The module bar's right-click menu gets **Show on
  the right side** beside Open in its own window.
- **Customizable** (owner, 2026-12-02: "Per left module"): the choice is remembered per user for each left module (Family > Account,
  Chart > Imaging, Appts > None, ...). Clicking a module on the module bar shows it on the left and its own remembered choice on the right.
  The default for every module is None, so nothing changes until a user chooses. Kept with the window layout of 5.8 (the local file, one
  line per user and left module), not in the database.
- **Width.** The left module keeps its natural width (its minimum on the layout grid, or wider if the user moves the splitter); the right
  one takes the rest. When the window is too narrow for both minimums (a small screen, or 150% on a 1920-pixel monitor), the right side
  is not shown: the drop-down says "Not enough room beside *module*" and offers its own window instead. Nothing is ever cut.
- **The module bar** marks the module on the right with the outline look of 5.1 and a small right-half mark. A click on it shows it on
  the left, as any click does.
- **One instance.** A module is in one place at a time: the left, the right or its own window. Choosing a module that is in its own window
  for the right side puts it back first. All of 5.3 to 5.7 hold for the right side as for a window: it stays visible, so it follows the
  patient, the signals and `RefreshCurrentModule`; `ModuleRefreshed` keeps the two current after an edit; its notes are saved on leaving
  it (the main window's `Deactivate` and the module's `Leave`).
- **Galleries:** the main window with Family and Account, with Chart and Imaging, at 1920 pixels at 100%; at 150% the narrow case with
  its message.

## 6. New feature or Open Dental's own windows

This is **a change to Open Dental's own windows on Open Dental's own data**, made at staff request under the owner's rule of 2026-12-02,
not a new feature in the sense of CLAUDE.md's "New features take the API path". The modules keep their reads and writes exactly as they are
(the module controls and their business classes, unchanged); the package changes only where a module is shown. It adds no data, no table,
no column and no endpoint: the only thing stored is the window layout, which is this computer's arrangement, kept locally like the Waiting
Room's bounds. When a module itself later moves to the OpenPMS API, it moves with its window; nothing here stands in the way.

## 7. Package FB-2c

### 7.1 Windows changed

- **The main window:** the module bar (right-click menu, the "in its own window" look), the module area (falls back to another module).
- **New: `FormModuleWindow`** with each module in turn.
- **Not changed:** the modules' own layouts, toolbars and right-click menus; the main toolbar; the edit windows.

### 7.2 Slices

| Slice | Modules | What else |
|---|---|---|
| **FB-2c-1** | **Family and Account** | `ModuleWindows`, `FormModuleWindow`, the module bar's menu and look, the moves in `FormOpenDental`, `ModuleRefreshed` on both, Account's notes on deactivate, the layout file, the how-to guide, the gallery |
| FB-2c-2 | Treatment Plan, Appointments | Its note on deactivate; Appointments' waiting room, pinboard drag and `RefreshPeriod` in a window (the manual's "the appointment schedule while managing accounts") |
| FB-2c-3 | Chart | `Pd`, eRx (`ModuleSelectedErx`), the treatment note, the tooth chart's drawing surface moved between windows, `ChartLetterL.WatchProgramClosing` (only the first window counts: it must be the main window) |
| FB-2c-5 | The right side of the main window (5.11) | `ModuleSideHost`, the chooser, Show on the right side, the right-half mark, `ModuleRightSide.txt` |
| FB-2c-4 | Imaging, Manage, CRM | Imaging's floating windows (closed on patient change today), the camera and capture sessions and `LockODForMountAcquire` (disables every non-modal window, so the module window too), `AddUnscaled`; the CRM's host |

Each slice: a port note in [port-notes](../port-notes/), its tests, a full build and the main suites; `-Mode Full` for slice 1 (it changes
the main window and the layout) and before release.

### 7.3 Galleries

At 100% and 150%, before and after, audited and fixed before the owner sees them, approvals in `approved.tsv`:

- the main window with the module bar's right-click menu open; with Family in its own window (the button's look); the main window when its
  module was moved out;
- `FormModuleWindow` with Family and with Account, at the default size and at its minimum size, with a synthetic family (fictional
  patients, 555-01xx phones);
- each later slice's modules in their window.

### 7.4 Tests

- **Logic, no window or database** (`[assembly: Parallelize]`): which modules may be opened (permission, hidden, eCW), the main window's
  fallback module, the first placement (one monitor, two monitors), the layout file (round trip, invariant numbers, off-screen and bad
  lines ignored, other users' lines kept), the refresh guard (one refresh per other live module, none when only one is live, none passed on).
- **Wiring, from the source** (as `CameraSessionWiringTests`): the window is sizable, has minimise, maximise and close, is in the taskbar
  and not owned; `AllNeutral`, `UnselectActive`, `OnResizeEnd` and `FormOpenDental_Deactivate` skip modules in windows; the window saves
  Account's notes on `Deactivate` and on closing; log off puts the modules back.
- **The layout grid and brand checks:** `GridRulesTests`, `FinalSweepTests` and `GridColumnFit` for `FormModuleWindow` with each module at
  its minimum size; `BrandTests` for the new texts; `element_inventory.py --check` and `colour_literals.py --check` for the module bar's look.
- **The shell suites** (`BSHELLTests`, `M2SHELLTests`) for the module switching that changed, and the Family and Account suites.
- **Manual, on a computer with two monitors at different scales:** open Family and Account, change the patient from each place (Select
  Patient, a family member in each module, an appointment), add insurance in Family and see Account's estimates change, type a financial
  note and click into the Family window (the note is saved), minimise and restore, log off and on (the windows come back), exit.

### 7.5 Risks

| Risk | How the design handles it |
|---|---|
| A window shows old data after a change in the other module | `ModuleRefreshed` refreshes the other live modules on the same patient (5.6); a minimised window refreshes when restored. A module that is not signal-refreshed today (Family, Chart) still shows another workstation's change only after the next refresh, as today. |
| An edit made twice | One instance per module; edit windows modal as today. |
| A note lost when the user clicks into the other window | Saved on the window's `Deactivate` and closing (5.7). |
| A patient's record on a monitor others can see | The staff member's choice of monitor, as with the main window; the title shows the patient as the main window does. |
| Slower patient changes | One more module refresh per open window, measured in slice 1; none for minimised windows. |
| A module that depends on its host window | `FindForm()` follows the module; the few that assume the main window (Chart's letters, Imaging's lock) are handled in their slices. |
| A layout or DPI fault after the move | The move re-registers the control in the target's layout manager; galleries at 100% and 150% and the mixed-DPI manual check. |
| Plug-ins' hooks | Unchanged: the module methods and their `Plugins.HookAddCode` calls are the same. |

## 8. Documents the package updates

- A how-to guide, "See two modules at once", in [how-to](../how-to/README.md) with screenshots (synthetic data), linked from its index.
- [ui-organization.md](ui-organization.md): the module bar's right-click menu is a staff-requested change to an Open Dental element under
  the owner's rule of 2026-12-02 (its section 1 and U11 still say such elements never change); the package records it there with the
  owner's approval of this design.
- [docs/README.md](../README.md) (this document), the port notes, the project site if it lists the program's features.

## 9. Questions for the owner

**Round 2 (owner, 2026-12-02, as cards):** the right side of the main window as well as the own window ("Both"); the right side's module
chosen per left module and remembered per user ("Per left module (Recommended)"). Section 5.11. Approved: "Open a module in its own
window - approved" (mock 1), "A module that is in its own window approved" (mock 2), "Family and Account side by side approved"
(mock 3); round 2's mock 4: "all approve".

**Answered (owner, 2026-12-02, as cards):** option A, a module in its own window ("Own window (Recommended)"); opened by right-click on
the module bar or Shift+click ("Right-click or Shift+click"); the windows reopen where they were at the next sign-in ("Yes, same place
(Recommended)"); a module window always shows the current patient ("Always current patient (Recommended)"). The other questions were not
asked and take their recommendations (3, 4, 7, 8).

The questions as asked:

1. **Which option?** A (a module in its own window), B (split view), C (combined Family and Account) or D (two instances, as today).
   *Recommended: A*, for any pair of modules, without changing the modules, on one monitor or two (section 4).
2. **How is a module opened in its own window?** The module bar's right-click menu; or also Shift+click; or also a button on each module's
   toolbar. *Recommended: the right-click menu only* (one entry, U5 of [ui-organization.md](ui-organization.md); a toolbar button in seven
   toolbars would change them all).
3. **A left click on a module that is in its own window:** brings its window forward, or switches the main window to it too (which would
   need a second instance). *Recommended: bring its window forward* (one instance, no double edits).
4. **Which modules, in which order?** *Recommended: all, in the slices of 7.2: Family and Account first*, then Treatment Plan and
   Appointments, then Chart, then Imaging, Manage and the CRM.
5. **Reopen the windows at the next sign-in**, per user and computer? *Recommended: yes*, from a local file, nothing in the database
   (5.8).
6. **Pin a window to a patient** (to compare two patients)? *Recommended: no*; every module window follows the one current patient, and two
   instances remain for comparing patients (5.4).
7. **A minimised module window:** refreshed on every patient change, or when restored? *Recommended: when restored* (5.6).
8. **Where the window first opens:** on another monitor, maximised, when there is one; else the right half of the main window's monitor?
   *Recommended: yes* (5.1).
