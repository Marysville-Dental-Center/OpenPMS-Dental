# Routine maintenance, round 2: step pictures, Yes/No results, corrective actions, work days (MAINT-2)

**Date.** 2026-12-04. **Status.** Approved by the owner on 2026-12-04 ([decision](../decisions/owner-questions.md)); built ([port note MAINT-2](../port-notes/MAINT-2.md)). It extends [routine maintenance](routine-maintenance.md)
(the "original design" below); everything there holds unless this document changes it.

**The request (owner, 2026-12-04):** "In the manage module, for maintenance, in the checklist, allow to include photos. Some maintenance
instructions are visual, such as a color gradient, and I want the checklist to show a picture of what we're looking for. Also, in the results
field, add a Yes/No option, and a Fill in Field for "Corrective actions" if some maintenance check fails. In the Repeats section, nothing should
ever fall on the weekend. The next due date should always be a weekday, specifically a work day, based on the work schedule."

**Answered as cards (2026-12-04):** a work day is a day someone is scheduled and not a practice holiday ("Schedule + holidays
(Recommended)"); a due date on another day moves to the work day before it ("Earlier work day (Recommended)"); Corrective actions is one box
per completion, required when a check fails ("One box, required (Recommended)"); one picture per checklist step ("One per step
(Recommended)").

## Contents

1. A picture on a checklist step
2. A Yes/No result
3. Corrective actions
4. Due dates on work days
5. Schema: one SQL step
6. Windows
7. Audit trail
8. The OpenPMS API
9. Tests and galleries
10. Questions for the owner

## 1. A picture on a checklist step

- **One picture per step, optional.** In item setup, a checklist step gets **Picture...** (choose a file) and **Remove picture**. The step
  grid shows a picture mark on a step that has one.
- **Where it is kept:** a copy in the images folder (A to Z folder), under `Maintenance\<MaintItemNum>\Steps\`, named
  `yyyyMMdd-HHmmss_<original name>`, through the program's FileAtoZ helpers, as result attachments are kept (original design, section 4). The
  step keeps the file name (`maintstep.ImageFileName`). When the office stores images in the database, a picture cannot be added, with the
  same message as an attachment.
- **The file is checked as untrusted input:** `.jpg`, `.jpeg`, `.png`, `.bmp` or `.gif` only, at most 20 MB, and it must open as a picture
  (decoded once before it is copied); anything else is refused as a whole, with the reason. The name is reduced to letters, digits, spaces,
  `-`, `_` and `.`, and the path is kept inside the item's folder.
- **Replacing or removing a picture** keeps the old file in the folder (nothing is deleted, as for attachments); the step no longer refers to it.
- **When recording or correcting a completion,** selecting a step that has a picture shows it in a picture pane beside the checklist, scaled
  to fit; a double-click (or **View Picture**) opens it full size in an ordinary window (minimise, maximise, close). A missing or unreadable
  file shows "Picture not found" in the pane, and recording still works.
- The completion does not copy the picture: it is the step's instruction, like the step's text in setup. The history shows the step as
  recorded (its text), as today.

## 2. A Yes/No result

- **A new result type, Yes/No** (`EnumMaintFieldType` 6 `YesNo`; 5 stays `ChecklistStep`). In the field's setup, **Failing answer**: No
  (the default), Yes, or None (neither answer fails; the field only records the answer).
- **Recording:** the value is chosen as Yes or No (as Pass/Fail is). The failing answer flags the value, so the completion is flagged, as a
  Fail or an out-of-range number. Stored as "1" (Yes) or "0" (No), culture-independent, as Pass/Fail.
- **Required:** a required Yes/No field must be answered; an optional one may be left blank (saved empty, not flagged).
- The history and its export show "Yes" or "No"; the audit trail writes "yes" or "no".

## 3. Corrective actions

- **One box per completion, under the results**, labelled **Corrective actions**. It appears as soon as any check fails (a Fail, a Yes/No
  failing answer, a number outside its limits) and **must be filled in to save**: "A check failed. Please describe the corrective actions."
  It hides again when no check fails, and an entry typed while it was shown is then not saved.
- An unticked checklist step is not a failed check (original design, section 4), so it does not ask for corrective actions.
- **Correcting a completion:** the box shows the recorded text and can be corrected; when the corrected completion is flagged, the box must
  not be empty. A correction that removes every failure clears the box's requirement; the text already recorded is kept unless the user
  empties it.
- **Kept in** `maintrecord.CorrectiveActions` (text). The history shows it at the end of the **Results** column ("...; Corrective actions:
  <text>"), so a printout or an export shows it, and as its own line in the detail grid under the results. It is not a column of its own:
  the history's columns already fill a printed landscape page, and Results keeps its width (MaintHistoryGrid).

## 4. Due dates on work days

### What a work day is

- **A work day** is a day on which at least one provider or employee schedule is open (`schedule` rows of `SchedType` Provider or Employee,
  `Status` Open) and which is not a practice holiday (a Practice schedule with `Status` Holiday and `ClinicNum` 0). With clinics, a holiday of
  one clinic only does not move maintenance, which belongs to the whole practice (original design, decision 5).
- **Past the last scheduled day:** schedules are usually entered only a few weeks or months ahead. After the last day that has any provider or
  employee schedule, a work day is a day whose weekday is in the **Work days** setting and that is not a practice holiday. The setting
  defaults to Monday to Friday and is edited in the Maintenance board's **Work Days...** window (Maintenance Setup permission); it is a
  row of the program's settings table (`forksetting` `MaintWorkWeekdays`, the weekday bits of `maintitem.Weekdays`), and at least one weekday
  must stay checked.
- The calendar is read once per board refresh, alert sync or setup window (`MaintWorkCalendar`, from the schedules of a range around today),
  so the schedule rules themselves stay pure date arithmetic and are tested without a database.

### How due dates move

- **Every N days, weeks, months or years, and N after the last completion:** the due date the original rules give is moved to the **last work
  day on or before it** (a Saturday becomes Friday; a Monday holiday becomes the Friday before). Occurrences are still counted from the anchor
  (or from the last completion), so moving one never shifts the next.
- **It never moves to a day already covered.** A completion covers its due date and the day it was done (original design, section 2). An
  occurrence whose work day falls on or before that day is closed, and the next one is due. Example: due Saturday the 12th, moved to Friday
  the 11th, done on the 11th: the next due date is the following occurrence, not the 11th again. For "N after the last completion", when no
  work day lies after the last completion and on or before the date, the due date is the **first work day after** it instead (one day after
  a Friday completion is Saturday; the work day before is the Friday it was done, so Monday is due).
- **Weekday schedules (Mon, Wed, Fri):** a checked day that is not a work day is skipped, not moved (moving it would make two due dates on one
  day). Saturday and Sunday stay offered in setup, but they are only due when the practice works that day.
- **The anchor**, the first due date, moves the same way. The setup window's "Next due" line shows the moved date, with "(moved from Sat
  12/12)" when it moved.
- **Search bounds:** a work day is looked for at most 31 days back and 366 days ahead; when the practice has none (every weekday unchecked is
  refused, so this is a schedule entered as closed for a month), the date the original rules give is used and the board's Schedule column says
  "no work day found".
- The status (overdue, due soon) and the alerts use the moved date. A completion's `DateDue` records the moved date it closed, so the history
  and lateness read as staff saw them.
- A schedule or holiday entered later moves the due dates it touches at the next refresh (due dates are worked out, not stored).

## 5. Schema: one SQL step

`db/migrations/2026120401_maintenance_round_2.sql` (a SQL step; 2026120402 to 2026120409 kept for this package), on the program's own tables
only:

- `maintstep`: `ImageFileName varchar(255) NOT NULL` after `Description`.
- `maintfield`: `FailingAnswer tinyint(4) NOT NULL` after `IsRequired` (`EnumMaintFailingAnswer`: 0 No, 1 Yes, 2 None; read only
  for Yes/No fields).
- `maintrecord`: `CorrectiveActions text NOT NULL` after `Note`, existing rows empty.
- No row is written: the Work days setting is not stored until it is changed (its default is Monday to Friday).

Each `ALTER TABLE` adds its column only when it is missing, so the step is safe to run on a database an earlier build changed. The
declarations in `MaintenanceTables` gain the columns, `db/init/new-database.sql` is regenerated, and `ForkTables.VerifyDatabase` checks them.
No Open Dental table changes.

## 6. Windows

- **Item setup (FormMaintItemEdit):** the checklist grid gets a Picture column (a mark) and **Picture...** / **Remove Picture** under it;
  the field window (FormMaintFieldEdit) offers Yes/No and, for it, **Failing answer**; the "Next due" line shows a moved date.
- **Recording and correcting (FormMaintRecordEdit):** the checklist grid narrows and a picture pane (about 240 x 165 at 100%) sits to its
  right with **View Picture** under it (a first click on another step shows its picture, a click on the shown step or on its Done box ticks
  it); Yes/No values are chosen like Pass/Fail; **Corrective actions** (a box as tall as the note) is shown under the note while a check
  fails. The window has one fixed layout (760 x 673 at 100%) with the box's place always kept, so it never changes size; on the layout
  grid, nothing cut at 100% or 150%.
- **Board (FormMaintBoard):** **Work Days...** (Maintenance Setup) opens a small window with the seven weekday boxes and the line "Due dates
  move to the last work day before them. A work day is a day someone is scheduled and not a holiday; after the last scheduled day, these
  weekdays."
- **History (FormMaintHistory):** the corrective actions at the end of Results and as a line of the detail grid (section 3); Yes/No values.
- Every place follows [ui-organization.md](ui-organization.md) (the maintenance windows are the program's own) and the layout grid; the
  galleries are in section 9.

## 7. Audit trail

- Setup (MaintenanceSetup): "Maintenance item edited: <name> (picture added to step <n>)", "(picture removed from step <n>)", "(picture
  replaced on step <n>)"; the field edits name the failing answer.
- Recording (MaintenanceRecord): unchanged, plus ", corrective actions recorded" when the box was filled.
- Correction: "corrective actions: '<old>' to '<new>'" among the changes, written as the note's change is.
- Work Days (MaintenanceSetup): "Maintenance work days changed: Mon, Tue, Wed, Thu, Fri to Mon, Tue, Wed, Thu, Fri, Sat".

## 8. The OpenPMS API

Maintenance is not yet an area routed to the OpenPMS API: the board and its windows read and write the database directly, as built in round 1.
These changes extend that feature where it is, so the maintenance tables keep one writer, and they move to the API with the maintenance area.
This is an exception to "new features take the API path" (2026-11-30), as for the Rx import (section 10, question 1).

Since then, maintenance, round 2 included, is the first area routed to the OpenPMS API ([maintenance-api.md](maintenance-api.md), port note
[MAINT-API-1](../port-notes/MAINT-API-1.md)): with the area turned on, the board and its windows read and write through the API.

## 9. Tests and galleries

- **Pure rules (no database):** the work-day move for each schedule type, the "never to a covered day" rule, Weekday schedules skipping
  non-work days, the setting past the last scheduled day, holidays, the 31 and 366-day bounds, month ends and February 29 with a move; Yes/No
  flags for each failing answer; corrective actions required exactly when a value is flagged, in recording and in correction; the picture
  file checks (types, size, a file that is not a picture, path characters).
- **Database:** the SQL step adds the three columns once and changes nothing on a second run; `ForkTables.VerifyDatabase`; the CRUD round
  trip of the new columns; `MaintWorkCalendar` from schedule rows (provider, employee, holiday, a clinic's holiday).
- **Galleries at 100% and 150%, before and after:** item setup with a step picture, the field window with Yes/No, the recording window with a
  picture shown, a failed Yes/No and Corrective actions, the history with the new column, and the Work Days window. Fictional data and a
  synthetic gradient picture: gallery G-MAINT2 (`tests/UiRefreshTests/Maint2Gallery.cs`).
- A how-to update: [routine maintenance how-to](../how-to/track-routine-maintenance.md) gets the three new tasks with screenshots.

## 10. Decisions taken (owner, 2026-12-04)

1. **The OpenPMS API exception (section 8):** "Direct, move later (Recommended)": built in the maintenance windows, moved with the area.
2. **Mocks:** "Build, then galleries (Recommended)": no mocks; the galleries of section 9 are shown for approval.
