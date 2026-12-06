# Port note: MAINT-2, routine maintenance round 2: step pictures, Yes/No results, corrective actions, work-day due dates

Package MAINT-2, built on `main`. Design: [routine-maintenance-2.md](../specs/routine-maintenance-2.md), approved by the owner on
2026-12-04. A feature of this program (not an Open Dental port), extending [routine maintenance](../specs/routine-maintenance.md). One SQL
step on the program's own tables; no Open Dental table changes; no new permission. Synthetic data only.

## What was built

- **Schema:** `db/migrations/2026120401_maintenance_round_2.sql` adds `maintstep.ImageFileName`, `maintfield.FailingAnswer` and
  `maintrecord.CorrectiveActions`, each only when missing; the declarations in `MaintenanceSteps.cs`, the CRUD classes and
  `db/init/new-database.sql` follow.
- **Step pictures:** `MaintAttachments` (step pictures region): the item's `Steps` folder in the images folder, a safe stored name
  (`<time>_<name>.<ext>`), JPEG, PNG, BMP or GIF up to 20 MB, checked to open as a picture when picked and again when shown. A name that is
  not safe gives no path. Item setup has **Picture...** and **Remove Picture** under the checklist and a Picture column; the files are
  written on Save. Recording shows the selected step's picture beside the checklist, **View Picture** opens it in the image viewer.
- **Yes/No results:** `EnumMaintFieldType.YesNo` (6), stored "1"/"0", with `EnumMaintFailingAnswer` (No, Yes, None) chosen in the field
  window; `MaintValues.IsFlagged` flags the failing answer; corrections flag against the current field (`MaintCorrections.GetFlag`).
- **Corrective actions:** `MaintValues.GetCorrectiveActionsError` and `GetCorrectiveActionsToSave`; `MaintRecords.Insert` refuses a
  flagged completion without them and keeps none without a failure; `MaintRecords.Correct` takes them (null keeps the stored text) and logs
  the change; the recording window shows the box while a check fails. The history shows them at the end of Results and in the detail grid.
- **Work days:** `MaintWorkCalendar` (pure): holidays are never work days; between the first and last scheduled day a day is a work day
  when someone is scheduled; outside, the Work days setting's weekdays. `MaintWorkDays` reads the open provider and employee schedules and
  the practice holidays (clinic 0) in one parameterized query, and keeps the setting (forksetting `MaintWorkWeekdays`, Monday to Friday
  until changed) under Maintenance Setup with its audit entry. `MaintSchedules.GetDueDate(item,records,calendar)` moves each schedule
  type's date (back at most 31 days; a Weekdays schedule skips a day that is not a work day; never onto a day already covered), and
  `GetMovedText` explains a move. The board, the alerts and the item window use it; **Work Days...** on the board edits the setting.
- **API path:** a recorded exception when built (owner, 2026-12-04, design section 8): round 2 extended maintenance where it was, in the
  database. Maintenance, with these additions, has since become the first area routed to the OpenPMS API
  ([MAINT-API-1](MAINT-API-1.md)), on every computer from the release that brings it ([MAINT-API-2](MAINT-API-2.md)).

## Found while building

`new MySqlParameter("@name",0)` (or any constant that is 0, such as `(int)SchedStatus.Open`) binds to the `(name, MySqlDbType)`
constructor and sends no value; `MaintWorkDays` sets `Value` by name. No other code in the program passes a constant 0 that way.

## Tests

- `tests/MaintenanceTests`: `Maint2Tests` (no database: the calendar, each schedule type's move, month ends and February 29, the bounds,
  the board and the alerts, Yes/No flags and setup, corrective actions in recording and correction, the audit texts, the picture checks
  and names) and `Maint2DbTests` (the SQL step on round-1 tables and again, a CRUD round trip, Insert and Correct with corrective actions,
  the calendar from schedule rows). The earlier tests follow the new rules (`AlertDbTests` with a calendar of every day). 140 tests pass.
- ForkMigrationTests, NoHqTests: pass. UiRefreshTests: the Work Days window on the grid list (`grid-windows/6.tsv`), the layout
  snapshot, the element inventory (`UI-13-inventory.tsv`), the item window's layout script (`tools/UiFit/hand/FormMaintItemEdit.py`).

## Gallery

G-MAINT2 (`tests/UiRefreshTests/Maint2Gallery.cs`, `OPMS_UI_MAINT2_GALLERY`): the board, item setup, the field window, recording and the
history drawn by FitGallery at 100% and 150%, before (the commit before) and after, and the Work Days window; then the states with a
fictional foil test and a synthetic gradient picture (`after\states-100`, `after\states-150`). **Approved by the owner on
2026-12-04** (gallery G-MAINT2 in `tests/WindowChecksTests/UiApproved/approved.tsv`).

## Docs

The how-to [Track routine maintenance](../how-to/track-routine-maintenance.md) with three new screenshots and the regenerated three; the
release notes.
