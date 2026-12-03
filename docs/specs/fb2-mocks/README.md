# FB-2 mocks for staff review

Pictures of the three FB-2 designs, made for staff to review before anything is built (owner, 2026-12-02: "Don't start implementing.
commit and push the design with mocks. I'll have staff review first."). **None of this is built.** Each "after" picture is marked
"MOCK: NOT BUILT"; each "before" picture, "TODAY (before)", shows the program as it is. Numbered callouts point at each change and are
explained in the band under the picture.

The designs: [chart notes and claim payments (FB-2a)](../fb2-chart-notes-and-claims.md#mocks), [blockouts and mounts
(FB-2b)](../fb2-blockouts-and-mounts.md#mocks), [modules side by side (FB-2c)](../fb2-modules-side-by-side.md#mocks), [windows beside the
program (FB-2d)](../fb2d-windows-beside-the-program.md).

| Design | Mock | Files | State (2026-12-02) | What it shows |
|---|---|---|---|---|
| FB-2a | Chart notes typed in a pane under Progress Notes (round 1) | `fb2a-chart-note-pane-before.png`, `fb2a-chart-note-pane-after.png` | Replaced: staff found the pane too small | The selected procedure's note and the Auto Note buttons in a pane under the grid. |
| FB-2a | Chart notes typed in the Progress Notes list (round 2) | `fb2a-chart-note-inline-after.png` (today: `fb2a-chart-note-pane-before.png`) | Approved | The note typed in its own row of the list (titled by the chart view, "Default View"); the row grows to fit; Auto Note in the row; Not signed until the doctor signs. |
| FB-2a | Progress notes right-click menu | `fb2a-progress-note-menu-before.png`, `fb2a-progress-note-menu-after.png` | Approved | Edit Procedure..., Auto Note... and Add Procedure... added above Open Dental's items; Delete stays the way to remove. |
| FB-2a | Sign Note... on the menu (round 2) | `fb2a-progress-note-menu-sign-after.png` | Approved | The approved menu with Sign Note... for the doctor. |
| FB-2a | The Sign Note window (round 2) | `fb2a-sign-note-window-after.png` | Approved | One signature, the doctor's; the notes to sign, with the reason for any refused; mouse or signature pad. |
| FB-2a | Claim payments typed into Edit Claim | `fb2a-edit-claim-columns-before.png`, `fb2a-edit-claim-columns-after.png` | Approved | Deduct, Allowed, Ins Pay, Write-off, Pay Tracking and Remarks typed in the procedure grid; staged rows, live totals and Save Payment. |
| FB-2a | Edit Claim in its own window | `fb2a-edit-claim-window-before.png`, `fb2a-edit-claim-window-after.png` | Approved | Opened from the Account module (and three reports), Edit Claim is an ordinary window beside the main window instead of a modal one. |
| FB-2a | Group notes typed in their row (round 3) | `fb2a-group-note-in-row-after.png`, `fb2a-group-note-in-row-long-after.png` (today: `fb2a-group-note-in-row-before.png`) | Not approved yet (2026-12-03) | A group note open for typing in its own row, as a procedure's note; drawn by FB2aScreenshots with `OPMS_FB2A_MOCKS=1` on the program as built, the box moved onto the group note's row. |
| FB-2b | A blockout dragged on the schedule | `fb2b-blockout-drag-before.png`, `fb2b-blockout-drag-after.png` | Approved | A half-transparent copy follows the pointer, snapped to the increment, with the new time shown; the original stays outlined until the drop. |
| FB-2b | "Move blockout?" on the drop | `fb2b-blockout-move-prompt-after.png` | Dropped: no question, the drop moves it | The question that was proposed on the drop. |
| FB-2b | Double-click zones on a blockout | `fb2b-blockout-double-click-before.png`, `fb2b-blockout-double-click-after.png` | Approved | The top band edits (Edit Blockout); lower in an ordinary blockout a double-click still books; a blocking blockout edits anywhere. |
| FB-2b | Images out of a mount | `fb2b-mount-single-image-before.png`, `fb2b-mount-single-image-after.png` | Approved | Save as Single Image on a mount slot's right-click, Split into Single Images on a mount; nothing is copied or deleted. |
| FB-2b | Several images selected, Group into Mount... | `fb2b-group-into-mount-before.png`, `fb2b-group-into-mount-after.png` | Approved | Ctrl+click and Shift+click select several images in the image list; Group into Mount... on its right-click. |
| FB-2b | The Group into Mount window | `fb2b-group-into-mount-window-after.png` | Approved | Layout (a simple grid or a mount layout), order, preview, category, description and date; an ordinary standalone window. |
| FB-2c | Open a module in its own window | `fb2c-module-bar-menu-before.png`, `fb2c-module-bar-menu-after.png` | Approved | The module bar's right-click: Open in its own window, with Shift+Click shown beside it. |
| FB-2c | A module that is in its own window | `fb2c-module-bar-in-window-after.png` | Approved | The button's outline look and window mark; its right-click offers Show its window and Put back in the main window. |
| FB-2c | Family and Account side by side | `fb2c-family-and-account-before.png`, `fb2c-family-and-account-after.png` | Approved | Family in the main window, Account in its own window on the second monitor, both on the same fictional patient. |
| FB-2c | A second module on the right side (round 2) | `fb2c-right-side-after.png` | Approved | On a wide screen, Family on the left and Account on the right of the main window; "Beside Family:" chooses the right side's module, remembered per left module. |

| FB-2d | Perio Chart full screen, larger text | `fb2d-perio-chart-before.png`, `fb2d-perio-chart-full-screen-after.png` | Approved | Wireframes: today's 1239 x 747 window with its fixed chart; the window maximised with the chart filling it: squares about twice as wide, the numbers about 13 point; the side panels unchanged. |

Round 2's pictures were drawn the same way, from the round 1 pictures and the program's screenshots, with Pillow 13. FB-2d (windows
beside the program) has one mock, the Perio Chart full screen: wireframes, as the window cannot be drawn off screen without running the
program. The approved Edit Claim mock shows how a window beside the program looks.

## How they were made

Pictures only; no program code was written or changed for them. All are at the program's 100% size, in its colour tokens
(`UiTheme`) and Segoe UI 9 pt, with fictional data only (the fictional Sampleton family of the [screenshots](../../screenshots/README.md),
fictional providers, an example carrier, 555-01xx phone numbers).

- **From the program's own pictures.** The "before" pictures start from the program's real windows: the Family, Account and
  Appointments module pictures of DocScreenshots (`docs/screenshots/`), and windows the program drew off screen with the UI gallery
  FitGallery (`OPMS_UI_FIT_GALLERY`, `OPMS_UI_FIT_GALLERY_WINDOWS`, `OPMS_UI_FIT_GALLERY_FONT=program`, no database): Edit Claim
  (`FormClaimEdit`), the Chart module (`ControlChart`) and Edit Blockout (`FormScheduleBlockEdit`). The Chart module's tooth chart is
  the approved synthetic tooth chart picture of the tooth chart tests (`restored-adult`, 410 x 307).
- **Filled and edited with a short Pillow script.** The gallery draws windows without data, so the script wrote fictional values into
  their boxes and drew the grids' rows in the grid's own look; then it drew each change (the note pane, the editable cells, the menus, the
  blockouts and the ghost, the module bar's look, the windows' frames and the desktop) in the theme's colours and font, and added the
  callouts and the caption band. Menus copy the look of the program's context menus; message boxes and window frames copy its title
  bar.
- **Imaging module: a wireframe.** The Imaging module's image list and image display are WPF and draw black off screen, so the two
  Imaging pictures and the Group into Mount window (new, not built) are wireframes in the theme's colours, with the module bar and
  toolbars as the program lays them out and synthetic X-rays drawn by the script (no patient images).
- **Not shown:** the unmounted bar's Single Image button (it shows only after an Unmount; the caption names it), the Setup >
  Preferences setting for the double-click (FB-2a), week view and multi-operatory drags (FB-2b), the 150% pictures (they come with the
  galleries of the build, as each design's section on galleries says).

The palette PNGs are optimised (256 colours, no dithering), each well under 300 KB.
