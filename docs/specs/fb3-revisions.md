# FB-3: chart notes, the tooth chart, Family, Tx Plan deletion, visits on procedure buttons, submenu marks

Package **FB-3**, the staff's second round of requests after FB-2. **Date:** 2026-12-11. **Status:** approved and built (section 11; [port note FB-3](../port-notes/FB-3.md)).
The owner reviewed the mocks below as a gallery and approved them on 2026-12-11: "looks good, build it". The owner's words and the
answers given on the way are in [owner-questions.md](../decisions/owner-questions.md), "FB-3".

The requests (owner, 2026-12-11, quoted exactly):

1. "When clicking into the procedure note, i don't want the window to jump. I want the mouse click to be exactly in the note where it
   lands. I don't want that extra space after the note. The note should be the exact length of the words. Do not allow to write a note for
   1 procedure code. Only do group notes, because it get's messy clicking around. so even if it's anappointment for 1 procedure code, to add
   a note should be a group note. right now if i select a procedure code, it start a note, I don't want that. Also add back a double click to
   edit a tx planned code, right now can't double click a treatment planned code, it start a procedure note on double click."
2. "In patients family the section for recalls and insurance plans is too wide. In the recalls section the "notes" make it as shwide as the
   date. to see the full note just need to double click. this way the Family module is not too wide and another module can be seen on the
   left."
3. On the Chart: "Keep as it was before, but allow the tooth chart itselt to be resized with a cursor in the lower right corner of the
   tooth chart. If the tooth chart is large, then the procedure buttons area and the procedure notes are moved to the right to make room for
   the bigger tooth chart. if a user selects to open anohter module on the same screen, the tooth chart goes back to it's original size."
   Then: "the window #2 (with procedure buttons) should be the same width as the procedure notes below."
4. "Allow procedure codes to be deleted from treatment plan, without double clicking them. Select codes I want deleted, press delete
   button, a popup shows up "are you sure", "yes" for enter."
5. "When setting up procedure buttons, and adding procedure codes, include abbreviation of each code description next to the code. Also
   allow to preset Visits in this window to each code or groups of codes. When adding another group of codes with the same visit sequence,
   in the treatment plan, I don't want visits 1 to be grouped together. For example, if I treatment plan an implant with 4 visits. Then I
   treatment plan a crown with 2 visits. I don't want visit 1 of implant and visit 1 of crown to be grouped together. The second batch of
   codes should be sequence after the first. Implant codes have visit 1-4, then the crown starts at visit 5-6." And: "make sure the window
   is big enough to contain all information. no overlapping boxes and text, etc"
6. "When going to Setup (top bar), when the list udner set-up has a submenu, add a ">" to denote that there are sub menues"

This design changes [FB-2a](fb2-chart-notes-and-claims.md) (sections 3.2, 3.3 and 3.6: which notes are typed in the list, the
double-click, the strip under the note) and [FB-2c](fb2-modules-side-by-side.md) (section 5.11: the Family module's natural width).
Those documents say so where they are superseded.

## Mocks

Drawn at 100% from the program's own screenshots, with fictional data (how: [fb3-mocks/README.md](fb3-mocks/README.md)). Each "after"
picture is marked "MOCK: NOT BUILT", with numbered callouts explained in the band under it. All approved by the owner (2026-12-11).

**FB-3a. A click in a group note: no jump, no extra space.** The box is exactly the note's lines; the cursor lands where the mouse clicked.

![A click in a group note, today](fb3-mocks/fb3a-group-note-click-before.png)

![A click in a group note, mock: not built](fb3-mocks/fb3a-group-note-click-after.png)

**FB-3a. A procedure is never noted on its own.** A click only selects; a double-click opens Procedure Info; every note is a group note.

![A procedure clicked, today](fb3-mocks/fb3a-procedure-click-before.png)

![A procedure clicked, mock: not built](fb3-mocks/fb3a-procedure-click-after.png)

**FB-3b. The Chart as today, the tooth chart resizable.** Today; today's size with the resize corner; the tooth chart dragged larger.

![The Chart module, today](fb3-mocks/fb3b-chart-layout-before.png)

![The tooth chart with its resize corner, mock: not built](fb3-mocks/fb3b-chart-resize-after.png)

![The tooth chart dragged larger, mock: not built](fb3-mocks/fb3b-chart-resize-large-after.png)

**FB-3c. Family: Recall under Family Members, Insurance Plans as wide as its plans.**

![The Family module, today](fb3-mocks/fb3c-family-before.png)

![The Family module, mock: not built](fb3-mocks/fb3c-family-after.png)

**FB-3d. Tx Plan: delete the selected procedures.**

![Tx Plan, today](fb3-mocks/fb3d-tp-delete-before.png)

![Tx Plan with Delete, mock: not built](fb3-mocks/fb3d-tp-delete-after.png)

**FB-3e. Procedure buttons: abbreviations and visits; a button's visits follow the plan's last visit.**

![Edit Procedure Button, today](fb3-mocks/fb3e-button-visits-before.png)

![Edit Procedure Button with abbreviations and visits, mock: not built](fb3-mocks/fb3e-button-visits-after.png)

![Tx Plan after two buttons, today](fb3-mocks/fb3e-tp-visits-before.png)

![Tx Plan after two buttons with visits, mock: not built](fb3-mocks/fb3e-tp-visits-after.png)

**FB-3f. Setup menu: ">" marks an item with a submenu.**

![The Setup menu, today](fb3-mocks/fb3f-setup-menu-before.png)

![The Setup menu with ">" marks, mock: not built](fb3-mocks/fb3f-setup-menu-after.png)

## 1. In short

| Part | What changes | Where |
|---|---|---|
| FB-3a | Notes are typed only in group notes. A click in a group note puts the cursor where it lands and the list stays still; the box is exactly the note's lines, with no strip under it. A click on a procedure only selects it; a double-click opens Procedure Info, whose note is read-only. Group Note moves to the top of the right-click menu. The double-click setting goes. | Chart module, Procedure Info, Setup > Preferences |
| FB-3b | The Chart's layout as today; the tooth chart is resized by its lower right corner; what is right of it moves right, what is under it moves down. Remembered per user; back to today's size while a second module is beside Chart. | Chart module |
| FB-3c | Recall under Family Members, as wide; its Notes column takes the rest. Insurance Plans as wide as its plans. Family about 600 px wide, so a second module fits on the right. | Family module |
| FB-3d | Delete button and the Delete key in Tx Plan for the selected procedures of the active plan; "Delete n procedures from the treatment plan?" with Yes as the default. Chart's Delete asks Yes/No the same way. | Tx Plan, Chart |
| FB-3e | Edit Procedure Button lists each code with its abbreviation and a visit; Chart gives a button's codes the priorities of their visits, counted after the plan's last visit. | Edit Procedure Button, Chart |
| FB-3f | Every menu item that opens a submenu ends in a clear ">", in every menu. | All menus |

## 2. FB-3a: chart notes are group notes

### 2.1 Today (FB-2a as built)

A click on the note line of a procedure or a group note opens the note for typing in its row (FB-2a 3.2, 3.6); the cursor goes to the
end of the note and the list scrolls to keep the end in view, so a long note jumps. The box is measured one line taller than the note,
with a strip under it (Auto Note..., Edit Auto Note, Append..., the hint, "Unsaved"). A double-click on a procedure opens its note in the
row unless the setting "Double-click a procedure" in Setup > Preferences > Chart - General > Procedures, says Procedure Info.

### 2.2 Procedures

- **A click** on a procedure row, its cells or its note line, only selects it, as in Open Dental. Its note is shown read-only on the note
  line, as Open Dental draws it. Enter and F2 on a procedure do nothing new.
- **A double-click** on a procedure, of any status, opens **Procedure Info** (the window Open Dental opens), as the right-click
  **Edit Procedure...** does.
- **Procedure Info** does everything it did, except notes (owner: "everyhting it used to do, besides notes"): its note box is read-only, and
  Auto Note, Edit Auto Note, Append and the signature box with Change User are not shown. The code's default note is still filled in when a
  procedure is set complete, as Open Dental does, and a new procedure still gets its code's treatment-planned default note; the prompt for
  Auto Note prompts (`ProcPromptForAutoNote`) is not asked in Procedure Info, since its note cannot be typed. A new procedure opened by the
  Chart for missing teeth or surfaces is the same window, so the same holds.
- **The double-click setting** (FB-2a 3.3) is removed, with its row on the Chart - Procedures page: a procedure's double-click always opens
  Procedure Info. A value already stored is ignored.
- **Sign Note...** is unchanged: it signs the selected notes, a procedure's existing note included.

### 2.3 Group notes

- **Making one:** select one procedure or several (an appointment's procedures, or just one), right-click, **Group Note**. The item moves
  to the top of the menu, under Edit Procedure.... Since 25.1 a group note can be made for any procedures, one included; it opens in its
  row (FB-2a 3.6). *Changed by [FB-4a](fb4-revisions.md), 2.5: it opens the Group Note window. FB-4a, 2.1 to 2.4, also draws the note
  exactly as it is typed (no border), takes a click in its text without changing the selection, and lists its procedures above it.*
- **A click on its note line** opens it for typing with the cursor exactly where the mouse clicked (the character under the pointer, or
  the end of that line when the click is past its end). **The list does not move**: the row keeps its place on screen, and nothing scrolls
  to the end of the note. Later, while typing, the list scrolls only when the line being typed would leave the visible rows.
- **A double-click** on a group note opens it in its row the same way, at the click. Enter or F2 opens it with the cursor at the end.
- **The box is the note's lines:** as tall as the note's wrapped lines and no taller (no blank line, no strip under it); an empty note is
  one line. It grows by a line when the typing needs one, and the rows under it move down by that line.
- **What the strip held moves:** Auto Note..., Edit Auto Note (while the note has prompts) and Append... (a locked group note) are on the
  right-click menu of the group note row. "Ctrl+Enter saves, Esc reverts" is the row's tooltip. While a change is unsaved, the Signed
  column says **Unsaved**.
- **Saving is unchanged** (FB-2a 3.2): leaving the row, the patient or the module saves; so do closing and log off, asking a question first
  when one is needed. Clicking the tooth chart, the toolbar, Enter Treatment or Images keeps the draft unsaved. Ctrl+Enter saves; Esc drops
  the draft. (The owner asked "does it autosave when getting out of the group note?"; this is the answer given, 2026-12-11.)
- **Edit Procedure...** on a group note row still opens the Group Note window (date, provider, procedures, lock, second signature).

## 3. FB-3b: the tooth chart resizable

The Chart's layout is the one the office's chart layout (Setup > Chart > Layout, the sheet) gives today. The tooth chart gets a resize
corner.

- **The corner:** a small grip at the tooth chart's lower right corner, with the diagonal resize pointer. Dragging it resizes the tooth
  chart, keeping its proportions. A double-click on the grip puts it back to today's size.
- **What moves:** the parts right of the tooth chart (treatment entry with the procedure buttons, Progress Notes, the treatment plans grid
  in Show Treatment Plans) move right by as much as the chart grew, unchanged inside. The parts under it in its column (the date slider, the
  treatment notes, Patient Info) move down by as much as it grew and are as wide as it; a part fixed to the bottom of the module (Patient
  Info) keeps its bottom and gets shorter, and scrolls. As built: a part the layout fills down to the module's foot counts as fixed to the
  bottom whatever its anchor (Patient Info is anchored to the top and sized to the foot by the sheet); a docked part (the image tabs along
  the foot) and a part fixed to the bottom only stay where they are; the date slider follows its panel's width.
- **Limits:** never smaller than today's size; it grows until the rightmost part reaches the module's right edge, and while the part under it
  fixed to the bottom keeps at least 100 px (at 100%). It works the same at 150%: the size is kept as a ratio of the layout's own size.
- **Remembered per user,** in the local file beside the module window layouts (FB-2c 5.8), one line per user; not in the database.
- **A second module beside Chart** (FB-2c 5.11): while one is on the right, the tooth chart is today's size and the grip is hidden; when the
  right side closes, the user's size comes back. In Chart's own window (FB-2c), the size holds as far as the window's width allows.
- **Treatment entry** is as wide as Progress Notes under it (owner: "the window #2 (with procedure buttons) should be the same width as the
  procedure notes below"): the Or Single Click panel takes the added width. This holds at today's size too.

## 4. FB-3c: the Family module

- **Recall** moves under Family Members, as wide as it (same left and right edges), at its height today. Its columns are the office's
  display fields for the Recall grid (Setup > Display Fields), with their widths, and the **Notes** column takes the rest of the width (when
  the office has no Notes field, the last column does). One line per recall, as today; a double-click on a recall opens Edit Recall, where
  the whole note is.
- **Patient Information, the super family and clones pane, and Insurance Plans** start under Recall.
- **Insurance Plans** is as wide as its plans: the label column and 170 px for each plan (the Discount Plan grid likewise), not the window.
  Where the module is narrower than that (beside a second module), it scrolls sideways.
- **Family's natural width** becomes 600 px at 100% (FB-2c 5.11's `GetSideMinimumWidth96`, 900 today), so a second module fits on the
  right, as today ("Right, as today").
- The toolbar and the patient picture are unchanged.

## 5. FB-3d: deleting procedures from the treatment plan

- **Select** procedures in the Procedures grid: a click, Ctrl+click or Shift+click.
- **Delete:** a **Delete** button between Save TP and Refresh, or the Delete key in the grid. Only the **active** plan's procedures are
  deleted: a saved plan is a record and does not change. The button is always shown and enabled; with a saved plan shown, or no procedure
  selected, it says why in a message and deletes nothing (as built: a disabled button cannot show a tooltip in Windows Forms).
- **The question:** "Delete n procedures from the treatment plan?" (one procedure: "Delete D2740 Crown, ceramic from the treatment plan?"),
  **Yes** and **No**, Yes the default: Enter deletes, No keeps them (a Yes/No question has no Cancel, so Esc does not answer it).
- **The checks are Chart's Delete's** for treatment-planned procedures: the Procedure Delete permission at the procedure's entry date; not
  every procedure of a pre-authorization; no payment split on it; not part of an ortho case; an appointment type's required procedure, and,
  with "Appointments require procedures", an appointment's last procedure, are not deleted. A procedure refused is skipped, and a message
  afterwards says how many and why. Deleting is `Procedures.Delete`, which also removes its estimates and treatment plan links, with the
  security log entry Chart's Delete makes.
- **Chart's Delete** (the right-click item and the Delete key in Progress Notes) asks the same way: "Delete the n selected items?" with Yes
  and No, Yes the default.

## 6. FB-3e: visits on procedure buttons

### 6.1 Edit Procedure Button

- The codes list becomes a grid: **Code**, **Abbreviation** (the code's abbreviation in Procedure Codes) and **Visit**. Add, Delete and the
  up and down arrows work as today.
- **Visit** is typed in its cell (1 to 99, or blank), or set for the selected codes at once with **Visit of selected:** under the grid
  (blank, 1 to 20).
- **The window** is 85 px wider for the grid: Highlight Auto Codes keeps its width, and the image section and Save move right, so nothing
  overlaps or is cut, at 100% and 150%.
- **Group for multiple visits** is a different setting (procedures shown "In Process" until all are complete) and is unchanged.

### 6.2 The visits in the Chart

- **Visits are Tx Plan's priorities** (Setup > Definitions > Treat' Plan Priorities), in their list order: visit 1 is the first
  priority, visit 5 the fifth. Hidden priorities do not count.
- **A button's visits follow the plan's last visit:** when a button whose codes have visits is clicked with the entry status Treatment
  Plan, the program finds the patient's highest visit so far, the position of the highest priority among the patient's treatment-planned
  procedures (0 with none), and each code with visit v gets the priority at position last + v. Example: an implant (visits 1 to 4), then
  a crown (visits 1 and 2) gets 5 and 6. Completed procedures are not treatment-planned, so a visit done is not counted again.
- **A code with no visit** uses Chart's Priority box, as today. A button with no visits works exactly as today.
- **Too few priorities:** when the list is shorter than the visits needed, the program adds the missing ones at its end, named by their
  number ("7", "8"), as the Definitions window adds them, and logs it. A new priority is a
  definition: for somebody without the permission to change definitions the click says what is missing, and nothing is entered.
- Other entry statuses (Complete, Existing, Referred, Condition) ignore the visits; priority is a treatment plan's.
- **Tx Plan** shows the visits as it shows priorities: grouped and subtotalled by priority, in the list order.

### 6.3 Where the visits are kept

A new fork-only table, an annex of `procbuttonitem` (Open Dental's table is not changed):

```sql
CREATE TABLE `procbuttonitemvisit` (
  `ProcButtonItemVisitNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `ProcButtonItemNum` bigint(20) NOT NULL,
  `Visit` int(11) NOT NULL DEFAULT 0,
  PRIMARY KEY (`ProcButtonItemVisitNum`),
  UNIQUE KEY `ProcButtonItemNum` (`ProcButtonItemNum`)
)
```

One row per button code that has a visit. Edit Procedure Button's Save rewrites the button's items, as Open Dental's does, and writes a
row for each item with a visit; deleting a button's items (`ProcButtonItems.DeleteAllForButton`, a button deleted) deletes their rows.
Fork migration step 2026121101 (`db/migrations/2026121101_proc_button_visits.sql`) creates the table empty, so an adopted database changes
nothing else; `new-database.sql` is regenerated with it.

## 7. FB-3f: ">" on items with a submenu

- Every menu item that opens a submenu ends in a **">"** in the item's own font and colour (grey when disabled), at its right edge: in
  Setup (Appointments, Family / Insurance, Account, Chart, Imaging, Manage, Advanced Setup) and every other menu of the program: the main
  menu, the right-click menus and the toolbar drop-downs.
- **The program draws it itself,** in the theme's menu renderer (`UiToolStripRenderer`), for every drop-down menu item with a submenu, and
  not Windows Forms' arrow, so it always shows, at 100% and 150%. Drop-down arrows on toolbar buttons are unchanged.
- **Width:** the menus keep their width; the room for the mark is already reserved (MenuOD's `WIDTH_DROPDOWN_RIGHT_ARROW`).
- **Today:** the renderer draws a small chevron in the rectangle Windows Forms computes for the arrow. A test drawing shows it; on screen
  it is missed or not drawn. The build finds the cause (the drop-downs' fixed sizes against Windows Forms' own arrow layout are the first
  suspect) and records it in the port note.

## 8. The API rule

CLAUDE.md: "New areas take the API path; additions follow their area" (owner, 2026-11-30 and 2026-12-10). FB-3, its new table
`procbuttonitemvisit` included, is an addition to the Chart and Treatment Plan areas, which are on the database path, so it keeps the
direct path, for the reasons [FB-2a](fb2-chart-notes-and-claims.md) section 5 and [xray-display-rendering.md](xray-display-rendering.md)
section 5 give:

- **FB-3a, FB-3c, FB-3d and FB-3f change Open Dental windows on Open Dental's own data.** Notes are `procedure` and `procnote` rows written
  by the same business methods as before; deleting is `Procedures.Delete`, as Chart's Delete and Procedure Info do. They add no data.
- **FB-3b keeps a per-user layout** in a local file, as FB-2c's module layouts do; nothing goes to the database.
- **FB-3e's table is an annex of the procedure buttons** (`procbutton`, `procbuttonitem`), Open Dental's Setup data, which the program
  writes directly. One writer per table ([openpms-api-mode.md](openpms-api-mode.md), section 1): one Save writes a button's items and
  their visits, so the two go together; writing the visits through the API while the items are written directly would split one save
  between two writers. The table moves with the procedure buttons when that area is routed to the API. The priorities added for visits
  are `definition` rows written by `Defs.Insert`, as the Definitions window writes them.

## 9. Where it lives

Following [ui-organization.md](ui-organization.md), section 6.1 and U12 (one program, designed as a whole: each change is in the window
already doing the job, no new window):

- **Daily part:** group notes in Progress Notes and the right-click items (U3); the tooth chart's corner (U3); Family's grids (U3);
  Tx Plan's Delete button beside Save TP (U3, an action on the selected rows); the ">" marks (all menus).
- **Setup part:** Visit in Edit Procedure Button (U2, the procedure buttons' own setup). The double-click setting leaves Setup >
  Preferences.
- **Attention count, shortcut, new module:** none (U4, U5, U6); the Delete key is the grid's ordinary key.
- **Names** (U7): "Group Note", "Auto Note...", "Edit Auto Note", "Append...", "Unsaved", "Delete", "Visit", "Visit of selected:".
- **Visibility** (U8): Delete is always shown; when it cannot act it says why in a message.
- **Open Dental's elements** (U11): the double-click, Procedure Info's note, Family's layout, the button window's codes list and the menu
  arrow change because staff asked, with this design approved (CLAUDE.md, UI, 2026-12-02).

## 10. Windows, galleries and tests

| Window | Gallery states (100% and 150%) |
|---|---|
| Chart module (`ControlChart`) | A group note opened by a click in its middle (the list not moved, the box exactly its lines); Unsaved in the Signed column; the right-click menu on a procedure and on a group note; the tooth chart at today's size with its grip, dragged larger, at its largest; Chart with a module beside it |
| Procedure Info (`FormProcEdit`) | A treatment-planned and a completed procedure: the note read-only |
| Family module (`ControlFamily`) | One plan, two plans, a discount plan; Family with Account beside it |
| Tx Plan module (`ControlTreat`) | Two procedures selected, with Delete beside Save TP |
| Edit Procedure Button (`FormProcButtonEdit`) | Codes with abbreviations and visits; Visit of selected |
| Setup > Preferences > Chart - General > Procedures | Without the double-click setting |
| Menus | Setup with its submenus; a right-click menu with a submenu |

Every window stays on the layout grid ([port note UI-12](../port-notes/UI-12.md); `GridRulesTests`, `FinalSweepTests`): nothing cut at 100%
or 150%; fonts and colours from `UiTheme`. The galleries are audited and fixed before the owner sees them, then published as an artifact;
approvals go to [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).

Logic is kept out of the windows, in `#nullable enable` files, and tested without a window where it can be (in **FB2Tests**, the FB-2 test
assembly, `[assembly: DoNotParallelize]` for its scratch database; no new assembly):

- **`ToothChartResize`** (`OpenPmsDental`): from the layout's rectangles, the tooth chart's and the module's, and the user's ratio, the new
  rectangles; the limits; the per-user file's reading and writing (bad lines skipped).
- **The note box** (`ControlChart.NoteInRow`): its height from the note's lines and the character under a click are measured by the box
  itself (the rich text box's character positions), so they are drawn in the gallery rather than tested without a window.
- **`FamilyLayout`** (`OpenPmsDental`): the Insurance Plans width for n plans; the Recall columns with Notes taking the rest.
- **`TreatPlanProcDelete`** (`OpenPmsDentalBusiness`): which selected procedures may be deleted and why (each check of section 5), the
  deletion and its log entries; tested on a scratch database.
- **`ProcButtonVisits`** (`OpenPmsDentalBusiness`): reading and writing the visits with a button's items; the priorities for a click
  (the last visit, last + v, the priorities to add); tested on a scratch database and in pure tests.
- The menu mark: a drop-down with a submenu item drawn to a bitmap shows the ">" at the right edge (`UiRefreshTests`).
- The existing suites that cover these: `FB2Tests`, `GroupNoteTests`, `BPROCTests`, `UiRefreshTests`, `WindowChecksTests`; `-Mode Full`
  at the gate, as for any UI change.

## 11. Steps

Each step builds, runs its targeted suites and is committed and pushed.

1. **FB-3f** the ">" marks.
2. **FB-3d** Delete in Tx Plan and Chart's question.
3. **FB-3a** group notes: the click, the box, the menu, Procedure Info's read-only note, the setting removed.
4. **FB-3b** the tooth chart's corner and treatment entry's width.
5. **FB-3c** the Family layout and its natural width.
6. **FB-3e** the table and its step, Edit Procedure Button, the Chart's priorities.
7. **Galleries** at 100% and 150%, audited, published as an artifact for the owner.
8. **Docs:** a port note; the how-to [type notes in Progress Notes](../how-to/type-notes-in-progress-notes.md) updated for group notes,
   and how-tos with screenshots for resizing the tooth chart, deleting from the treatment plan and visits on procedure buttons; the
   release notes.

## 12. Calls made in the design

Shown to the owner with the mocks and approved with them (2026-12-11); each can be changed:

- Visits are Tx Plan priorities, in list order; too few priorities, and the program adds the missing numbers.
- The double-click setting is removed.
- Default procedure notes are kept on completion; the Auto Note prompt in Procedure Info goes away.
- The tooth chart: never smaller than today, grows until the right side reaches the module's edge, remembered per user.
- Delete only from the active plan; Chart's Delete asks the same Yes/No question.
- A button's visits are counted after the highest visit among the patient's treatment-planned procedures; a code with no visit uses Chart's
  Priority box.
- Leaving a group note saves it as before (another row, patient or module, close, log off); a click on the tooth chart, the toolbar, Enter
  Treatment or Images keeps the draft unsaved. Saving on every click outside the note was offered and not asked for.
