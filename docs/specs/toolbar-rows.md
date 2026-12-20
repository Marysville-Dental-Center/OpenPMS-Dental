# No button alone on a toolbar row (TOOLBAR-ROWS)

The owner, 2026-12-20: "Redo tool bars to avoid having a single button taking a whole row", for example "the refresh button taking a whole
row in CRM". A row of actions above a window's or a module's content that holds a single button costs the content a whole row for one
click. This design adds the rule to the layout rules, a sweep that finds such rows in every window, and the layout of each window it found.
Port note: [TOOLBAR-ROWS](../port-notes/TOOLBAR-ROWS.md).

## 1. The rule

**No toolbar row holds a single visible button.** A button that would stand alone on a row above content joins the nearest row where it
belongs (the tab strip, the last filter row, the row of the field it acts on, the description it belongs to), at that row's right end, and
the empty row is freed for the content below.

What is not a toolbar row, and stays as it is:

- **A window's bottom row** of dialog buttons (OK, Cancel, Close, Save): nothing is below it.
- **A column of buttons** beside a list (Add, Edit, Delete stacked at one edge): the buttons share a left or right edge, a button's height
  apart or less.
- **A button that ends a group or a step:** a button with no field, list or grid below it in its group (only labels or nothing), such as
  Calculate under a group's fields or Edit Template at the bottom of a group box. It closes what is above it; it does not head content.
- **A button beside other controls:** a check box, a field or a label on the same row makes it a row of its own kind, not a lone button.

The rule is item 1 of the layout rules ([UI-12](../port-notes/UI-12.md), section 1).

## 2. How the sweep finds it

One rule (`UiRefreshTests\ToolbarRows\ToolbarRowRule.cs`, finding `lone-toolbar-button`) on the rows of every layout container:

- A **container** is the window, a panel, a group box or a tab page; its items are its shown controls in the window's coordinates. A panel
  that holds a single shown button is that button (a strip wrapped around one button). A WPF `ToolBar` that shows one button is a button.
- A button is **lone** when no other item of its container overlaps its row (its top to its bottom, 1.5 px tolerance), there is content
  below it (a field, list, grid or other non-label control of the container below the button; for a container without a border, also a
  control of another container below the container and across from it, as a header grid above a list), and it is not in a column of
  buttons (another button below it at the same left or right edge, at most a button's height apart).
- **WinForms:** `FinalSweepTests.Sweep_EveryWindow_NoClassicLookLeft` adds the rule to every window it builds (the base constructor and
  `InitializeComponent`; a control's own Visible flag, since nothing is shown). Its findings go through `Data\sweep-known.tsv` like the
  sweep's others.
- **WPF:** `ToolbarRowsWpfSweepTests.Sweep_EveryWpfWindow_NoLoneToolbarButton` builds every `FrmODBase` window and every `Ctrl*` user control
  of WpfControlsOD, the program and ImagingCapture (about 170), lays it out at 1100 x 640 where it has no size, and checks the visual tree's
  panels. Its known rows are the `wpf:` rows of `sweep-known.tsv`. The 8 windows that cannot be built without a database are listed in the
  test with their reason.
- **At run time:** the bare sweep sees a window as built, with its first tab. The API galleries (`WpfGalleryKit.Audit`, the CRM gallery's
  audit, `WorkflowGalleryKit.Audit`) run the same rule on every state they draw (the CRM module with and without a banner, each tab, the
  contact window for each status), so a button that is alone only in one state fails there.
- **A self-test** (`Rule_FindsTheLoneButton_NotTheRowsColumnsOrDialogButtons`) checks the rule on rows made by hand: a lone button, a row of
  buttons, a column, a dialog's bottom row, a button that ends a group, a header row over a list in another container.

## 3. The CRM module

Before: **Refresh** alone at the top left, the banner (when there is one) beside it, the tabs under that row at y 40.

After:

- **Refresh** at the right end of the tab strip, on the headers' first row, one pixel inside the strip at the top and bottom (20 px tall at
  100%). The strip's header panel ends before it (its right margin is Refresh's width plus a gap), so the tab headers wrap before Refresh,
  as they wrap at the strip's edge, and never run under it.
- **The banner row** shows only while the banner says something (a source behind, the API down): the tabs start at y 8 without it and at
  y 40 with it, and Refresh follows the strip.
- **While the module says why the CRM is not there** (UI-ORG-1: not answering, not served, checking), the tabs are hidden and **Refresh**
  is under the message, centred, the message saying to click it.
- **The contact tabs:** **Open** was alone on the row between the filters and the list. It is on the last filter row, at its right end
  before **Add a number**, still the row directly above the list (owner, 2026-12-02; [crm.md](crm.md) 12.16); the filters end before the
  two buttons, and the list is a row taller.

## 4. The CRM contact window

- **Add to Open PMS...** (a contact without a chart) was alone on the chart row. It stands at the right end of the Assigned to / Follow up
  row, where that row's controls leave room for it (a gap of two paddings); in a window too narrow for that it keeps its own row. A linked
  chart keeps its row (the link and **Unlink**).
- **Save note** and **Put in inbox** stood on a row under the note box when the call bar was not shown. They stand beside the box at its
  right, as they do with the call bar, and the box is narrower by their width.

## 5. The other windows the sweep found

| Window | Before | After |
|---|---|---|
| eForm Defs (`FrmEFormDefs`) | **Setup** alone at the top left, the description under it | **Setup** at the right of the description's first line; the description at the top, the list 21 px higher |
| Setup Wizard, Printer and scanner (`UserControlSetupWizPrinter`) | **Set Default Scanner** alone at the top of Scanner Setup | on the **Show Select Scanner Window** row, at its right; the group's rows below move up a row (29 px); Further changes and Advanced stay |

## 6. Known, with why

Rows of `tests\UiRefreshTests\Data\sweep-known.tsv`:

| Window | Button | Why it stays |
|---|---|---|
| Security, the users' page (`UserControlSecurityUserGroup`) | Add User | a column beside the users list, not a row: Copy User stands under it where the program offers copying (set in Load, after the bare sweep) |
| `FrmTestCombos` | Get Values (two) | a developer's test window of the combo boxes that the program never opens |
| Select Patient (`FrmPatientSelect`) | Keyboard | the on-screen keyboard's button at the top right of the Search by group, beside the group's title and over the fields' column: not a toolbar; Open Dental's window, left as it is (owner, 2026-12-20: "Leave it") |

## 7. Not covered, and why

- **WinForms toolbars** (`ToolBarOD`) get their buttons in Load, after the bare sweep; a source search found one with a single button,
  Email Message Edit's **Send**, a drop-down sized to its button at the bottom right, beside the dialog's buttons, not a row above content.
- **A window's later tabs** are checked by the bare sweep only as built (the first tab shown); the galleries draw the tabs they have.
- **Six WPF windows that cannot be built without a database** (Fee Schedule Notes, the mount layout editor, Select Patient, Edit Referral,
  Select Referral, the controls' test window) are checked only where an earlier test of the run filled the caches they read (the whole
  suite; Select Patient's row above was found so); the CRM's contact and picture windows, also not buildable bare, are checked in
  the CRM gallery's states.

## 8. Tests and gallery

- The rule's self-test; the WinForms sweep; the WPF sweep; the CRM test
  `ToolbarRows_ModuleAtEveryWidth_RefreshOnTheTabStrip_ClearOfTheHeaders` (Refresh on the strip and clear of every header at widths 520 to
  1400, with and without the banner); the API galleries' audits.
- The layout snapshot of the Printer setup page is written again (`Data\layout-snapshot`); its grid rules pass.
- Gallery **G-TOOLBAR-ROWS**: before and after of every changed window and state, at 100% and 150%.
