# Routine maintenance on the OpenPMS API (MAINT-API)

**Date.** 2026-12-04. **Status.** The owner answered its four questions on 2026-12-04 (section 10, [decision](../decisions/owner-questions.md)). MAINT-API-1 is built on the program's side and the API's implementation serves the area's 26 operations (2026-12-04); the owner approved the Areas window on 2026-12-05: [port note](../port-notes/MAINT-API-1.md). The same day the owner removed the switch and that window: maintenance goes through the API on every computer from the next release (MAINT-API-2, section 5 and 10; [port note](../port-notes/MAINT-API-2.md)). It moves [routine maintenance](routine-maintenance.md) and its
[round 2](routine-maintenance-2.md) onto the OpenPMS API, following [the program's API mode](openpms-api-mode.md) (the "API mode design"
below), whose rules hold unless this document says otherwise.

**The request (owner, 2026-12-04):** after MAINT-2 was built with the recorded exception "Direct, move later (Recommended)", the owner chose
"Maintenance to the API (Recommended)" as the next piece of work.

## Contents

1. What changes, and what does not
2. Today
3. What the API specification must add
4. The program's side: the Maintenance area
5. The first routed area: what API-0 left for it
6. Edits saved first elsewhere, the API down, the audit trail
7. Files, alerts and the work-day calendar
8. Tests, gallery and docs
9. Packages
10. The owner's answers (2026-12-04)

## 1. What changes, and what does not

- **For staff, the same windows:** the board, item setup, recording, correcting, the history and Work Days. From the release that routes
  maintenance, two things differ, as in every routed area (API mode design, section 4): an item or a completion saved first on another
  computer is refused with a message instead of overwritten, and maintenance waits while the API is down or on a computer without its
  address.
- **One writer per table.** `maintitem`, `maintstep`, `maintfield`, `maintrecord` and `maintrecordvalue` are written only by the API once the
  area is routed, and only by the program before. Nothing falls back to writing the database.
- **No switch** (owner, 2026-12-05, section 10, answer 5): the release that routes maintenance does so on every computer; it needs the API,
  which must serve every operation the area uses. MAINT-API-1 built an office-wide switch (**Setup > OpenPMS API > Areas**), which MAINT-API-2
  removed before any release carried it.
- **No direct mode at a practice** (owner, 2026-12-05: "Every computer, API required"): an office without the API cannot use maintenance.
  The direct methods stay only for the program's own tests (`ApiRouting.FuncIsRoutedOverride`); both share every rule (`MaintValues`, `MaintSchedules`,
  `MaintWorkCalendar`, `MaintCorrections`), which already have no database access.
- **Order.** The API mode design moves existing tables after the new features, patients and appointments first. Maintenance goes first
  instead: it is the owner's choice of 2026-12-04, and a good first area, because its tables are the program's own, no other program writes
  them, and it has no billing writes.

## 2. Today

The business methods that write the area's tables, all in `OpenPmsDentalBusiness/Data Interface/`:

| Method | Writes | Audit entry today |
|---|---|---|
| `MaintItems.Insert`, `Update`, `Delete` | `maintitem` (Delete: its steps and fields too; refused when a completion is recorded) | one entry per save, written by the item window through `MaintAudit` (item, steps, fields, pictures together) |
| `MaintSteps.Sync` | `maintstep`: the item's whole checklist (deletes, inserts, updates) | in the item's entry |
| `MaintFields.Sync` | `maintfield`: the item's whole field list | in the item's entry |
| `MaintRecords.Insert` | `maintrecord` and its `maintrecordvalue` rows | "Maintenance recorded: ..." (`MaintAudit.GetTextRecorded`) |
| `MaintRecords.Correct` | `maintrecord`, `maintrecordvalue` | "... corrected: <changes>" |
| `MaintWorkDays.SaveWeekdays` | `forksetting` row `MaintWorkWeekdays` | "Maintenance work days changed: ..." |

Their reads: `MaintItems.GetAll`, `GetOne`, `HasRecords`; `MaintSteps.GetForItem`; `MaintFields.GetForItem`; `MaintRecords.GetForItems`,
`GetForDateRange`, `GetOne`; `MaintRecordValues.GetForRecord`, `GetForRecords`; `MaintWorkDays.GetCalendar` (the `schedule` table) and
`GetWeekdays` (the settings cache). Outside the tables: step pictures and attachments are files in the images folder (`MaintAttachments`),
and `MaintAlerts.Sync` wrote the board's alerts to `alertitem` (since OS-ALERTS the API raises them: [port note](../port-notes/OS-ALERTS.md)).

## 3. What the API specification adds

The specification had an **Equipment Maintenance** part with 21 operations matching round 1: items, steps and fields (list, get, create,
update, delete), completions (list, get, create, `correctMaintRecord`) and their values (list, get), with the same permissions as the
program (`MaintenanceSetup` for setup, `MaintenanceRecord` to record, the recorder or `MaintenanceSetup` to correct; reads need only a
session). Round 2 and the two operations the program needs to keep its behaviour were added on 2026-12-04 (OpenPMS-Dental-API commit
69f9d67, closing its issue 1; owner: "write API spec into the API repo"), so the part has 26 operations, all at `x-since` 1.0 (the
specification is still a draft):

1. **Round 2's columns:** `MaintStep.ImageFileName`; `MaintField.FailingAnswer` (`EnumMaintFailingAnswer`: `No`, `Yes`, `None`);
   `EnumMaintFieldType.YesNo`; `MaintRecord.CorrectiveActions`, in `createMaintRecord`'s request and in `correctMaintRecord`'s (absent
   keeps the stored text). A step picture's file name is checked by the program's rule; the file stays in the file store.
2. **Round 2's rules, enforced by the API:** a Yes/No value is flagged when it is the field's failing answer; a completion with a flagged
   value needs corrective actions (`422`, code `corrective_actions_required`) and one without keeps none; the same on a correction against
   the item's current fields. The program checks first, so the user sees its message; the API's check is the one that counts.
3. **The item saved as a whole** (question 1): `createMaintItemSetup` (`POST /maintitems/Setup`) and `saveMaintItemSetup`
   (`POST /maintitems/{MaintItemNum}/Setup`, `If-Match` of the item), `MaintenanceSetup`: the item with its whole checklist and field list
   in one request, applied together or not at all, and one security log entry naming every change, as the item window writes it today.
   Without it, a save is up to dozens of calls, a failure in their middle leaves a half-saved item, and the audit trail gets one entry per
   call.
4. **The work days** (question 2): `getMaintWorkDays` (`GET /maintitems/WorkDays?DateFrom&DateTo`, any session, at most 1200 days): the
   days with an open provider or employee schedule, the practice holidays (clinic 0) and the Work days setting, from which the program
   builds its `MaintWorkCalendar` (question 3). The setting has its own `getMaintWorkDaySettings` and `updateMaintWorkDaySettings`
   (`MaintenanceSetup`, `If-Match`), which writes its audit entry and signals the workstations' settings caches. The API's `listSchedules`
   would not do: it needs `AppointmentsModule`, which a user who only records maintenance may not have, and it returns every schedule
   block.
5. **The audit texts:** the API's entries for these operations are the program's texts (`MaintAudit`, `MaintSetup`), quoted in each
   operation's description, so the trail reads the same in both modes.

The program's API mode needs all 26 listed in `GET /capabilities` to treat the area as served (section 5). The API's implementation has a
design of its own for building them, kept with the implementation.

## 4. The program's side: the Maintenance area

- **`ApiArea.Maintenance`**, the first value of the enum, with its adapter `OpenPmsDentalBusiness/Api/ApiMaintenance.cs`: one method per
  business method in section 2, same signature and result (API mode design, 3.2). Each routed business method gets the line after its
  Middle Tier check: `if(ApiRouting.IsRouted(ApiArea.Maintenance)) { return ApiMaintenance.<Method>(...); }`.
- **Operations** added to `tools/api-client/operations.txt` and the generated types regenerated at a pin with section 3: the 21 existing
  ones, `saveMaintItemSetup` and its create form, `getMaintWorkDays`, and the settings save.
- **Mapping** (`ApiMaintenance` and its tests): every column both ways; the API's `null` to the schema's sentinels (`0001-01-01`, `0`) and
  back; `DateDone`, `DateDue` and `DateAnchor` as dates with no time; `SecDateTEntry` and `DateTCorrected` from the API's offsets to the
  practice's local time; enum names to values, an unknown name refused with the reason in the log.
- **Item setup** saves through `saveMaintItemSetup`: `MaintItems.Insert`/`Update` and the two `Sync`s become one call in routed mode. The
  item window gets one business method for the save (`MaintItems.SaveSetup(item, itemOld, steps, fields, auditText)`), used in both modes
  (in direct mode the same writes as today, the entry last; the tables are MyISAM, so as today a failure part-way is not rolled back), so the
  window has one code path.
- **Reads** go to the API too (the area's reads move with its writes; a list read one page at a time where the API pages it):
  `GetAll` as `listMaintItems`, `GetForDateRange` as `listMaintRecords` with `DateFrom`/`DateTo`, `GetForRecords` as `listMaintRecordValues`
  per completion, and so on. `HasRecords` becomes a one-row `listMaintRecords`.
- **Unchanged:** the board's due dates and statuses, Yes/No flags, the work-day moves and the correction plan stay in the program's pure
  classes (question 3), fed by the API's data.

## 5. The first routed area: what API-0 left for it

API-0 built the plumbing with no area routed. Maintenance, the first area, completes what section 3.1 and 3.3 of the API mode design
describe but left to the first area:

- **Routed with its release, no switch** (MAINT-API-2; owner, 2026-12-05: "it's auto switched at next release. No need for extra
  configuration."): every area this build has is routed on every computer (`ApiRouting.IsRouted`). MAINT-API-1 built a setting per area
  (`ApiAreaRoutedMaintenance`), **Setup > OpenPMS API > Areas** to set it and a start-up check (exit code 144) for a build without an area
  turned on; MAINT-API-2 removed all three before any release carried them.
- **No API address on this computer:** the area is unavailable with "Open PMS uses the OpenPMS API for maintenance, and no OpenPMS API address
  is set on this computer. Ask the administrator to set it in the connection settings tool (OpenPMS API)." Never written directly.
- **Earlier releases kept out:** the release that routes an area carries a fork schema step (`ApiRouting.GetStepLevel`; maintenance:
  2026120510, which also removes the switch rows). A computer still on an earlier release finds that level unknown and stops at the version
  guard (it needs the newer release), so it never writes the area's tables while the others write them through the API. A test checks that
  each area's step is in this build.
- **Served, after sign-in:** the capabilities are read when the session opens; an area routed but not served (or the API not answering, or a
  specification of another major version) is unavailable with a message naming why, never written directly.
- **Fail fast after an outage:** after a call gets no answer, the area's calls fail at once instead of each waiting for the time-out, until
  the API answers again: a background check looks every 30 seconds, and any answer ends it ([performance-fixes.md](performance-fixes.md),
  2.1); the board says maintenance is unavailable and offers **Retry**.
- **The coverage test:** every method that writes one of the area's five tables (found by scanning the business library for their CRUD
  classes and SQL) has the routing line; a new writer without it fails the test.
- **The write guard:** the routed-mode tests (`MaintenanceApiTests`) run the program's own business methods with the area routed and no
  database at all, so a method that reaches a table instead of the API fails loudly.

## 6. Edits saved first elsewhere, the API down, the audit trail

- **Concurrency:** item setup reads the item alone (`getMaintItem`) when the window opens and keeps its `ETag`; the save sends `If-Match`.
  A correction reads the completion alone the same way. On `412`: "This maintenance item was changed on another computer. Close it and open
  it again to see the change." (or "This completion ..."). Recording a new completion needs no `ETag`; its `Idempotency-Key` makes a retry
  after a lost answer safe.
- **The API down:** "The OpenPMS API at <address> is not answering; maintenance cannot be used until it is back." when the board opens or
  refreshes, with **Retry** and **Cancel** (Cancel closes a board that has not opened yet, else keeps what it showed); the other maintenance
  windows say the same and stay as they were; nothing else in the program changes. (Built as a message rather than a line on the board,
  MAINT-API-1: a native message, no new board layout.)
- **The audit trail:** in routed mode the API writes the four entries of section 2 under the signed-in user, with the same texts; the
  program writes none of them (no entry twice). The program keeps writing what happens only on the workstation: none today.

## 7. Files, alerts and the work-day calendar

- **Step pictures and attachments stay files in the images folder,** written and read by the program as today; the API stores only their
  names (`ImageFileName`, an Attachment value's file name). This is the API mode design's rule for documents ("metadata; files stay in the
  file store"). Their checks (types, size, safe names, that a picture opens) stay in the program and are added to the API's for the name.
- **Alerts:** `MaintAlerts.Sync` kept writing the board's alerts to `alertitem`, which is not in the area (many features write it); it
  read items and completions through the API like the board. Alerts moved with their own area: since OS-ALERTS the API's
  MaintenanceReminders check raises them as workflow alerts ([port note](../port-notes/OS-ALERTS.md)).
- **The calendar:** `MaintWorkDays.GetCalendar` reads `getMaintWorkDays` (section 3, item 4); `SaveWeekdays` saves through its settings
  operation; the setting leaves the program's settings cache in routed mode.

## 8. Tests, gallery and docs

- **Fake API server** (`tests/OpenPmsApiTests/FakeApiServer.cs`, API-0's Kestrel server) with the maintenance operations
  (`FakeMaintenanceApi`), in memory, using the program's own rules and audit texts (`MaintSetup.GetPlan`, `MaintAudit`); the routed-mode
  tests (`MaintenanceApiTests`) run the business methods against it: setup create and save, recording, correction, delete, paging, the
  work days.
- **Mapping tests** for every field both ways; **the coverage test** and **the write guard** (section 5); `412`, `422`
  (`corrective_actions_required`), `409` (an item with completions deleted), the API down and the fail-fast window.
- **Visual changes:** the new Setup > OpenPMS API > Areas window: a gallery at 100% and 150% (removed by MAINT-API-2, with the window).
- **Docs:** a how-to section, "Maintenance with the OpenPMS API" in the [maintenance how-to](../how-to/track-routine-maintenance.md) and the
  API setup guide; the API mode design's section 8 gains this package; release notes.

## 9. Packages

| Package | What | Needs |
|---|---|---|
| (the API) | The specification's additions of section 3: done 2026-12-04 (OpenPMS-Dental-API 69f9d67, [issue 1](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API/issues/1)). The implementation's maintenance part, built from its own design by the implementation's session | the owner's answers below |
| MAINT-API-1 | The first-area machinery (section 5) with Setup > OpenPMS API > Areas, `ApiMaintenance` with its mapping, routing lines, `MaintItems.SaveSetup`, the fake API's maintenance operations, the tests, the docs | the specification's additions, at a pinned commit |
| MAINT-API-2 | No switch (section 5): every area of the build routed on every computer, the no-address message, step 2026120510, the Areas window, its setting and the start-up check removed | MAINT-API-1; the owner's answer 5 |

MAINT-API-1 can start on the program's half (section 5, `SaveSetup` in direct mode, the mapping against the specification's draft) while
the API's work is under way; the routing lines and the pin wait for the specification.

## 10. The owner's answers (2026-12-04)

1. **Item setup saved as a whole** (section 3, item 3): "One request (Recommended)": one new API operation for the item with its checklist
   and fields, all or nothing, one audit entry.
2. **Work days through the API** (section 3, item 4): "Maintenance operation (Recommended)": a maintenance work-days operation any
   signed-in user may read.
3. **Due dates** (section 4): "The program (Recommended)": the program keeps computing due dates, moves and statuses from the API's data.
4. **The specification's changes** (section 3): "API's own work (Recommended)": made in the API's own repository by its own work, while
   MAINT-API-1 builds the program's half. Superseded the same day: "write API spec into the API repo and add doc API service repo for new
   features": the specification was written from here, with a design in the implementation's repository, which its own session builds.
5. **The switch** (2026-12-05, [decision](../decisions/owner-questions.md)): "Don't need a flag to turn it on. Can you make it switch at the
   next release?"; which computers, "Every computer, API required"; the Areas window, "Remove it (Recommended)"; and for every later area,
   "this applies for future migrations too. When something is moved from db to API. it's auto switched at next release. No need for extra
   configuration." Built as MAINT-API-2 (section 5).
