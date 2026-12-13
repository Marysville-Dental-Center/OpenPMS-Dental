# OS-ALERTS: the alerts the OpenPMS API raises (program part, built)

The design: [od-service-jobs-api.md](../specs/od-service-jobs-api.md), section 3 ("Alerts the API raises") and section 9 (build plan);
the owner's answers: [owner-questions.md](../decisions/owner-questions.md) (2026-12-12: "Yes, API raises them (Recommended)"; one shared
alert per assigned group; inventory alerts from a job every 5 minutes; inventory alerts to the holders of Inventory Adjust only). The
specification (OpenPMS-Dental-API) has the API's part: the workflow alerts' recipients (`RecipientUserNum`, `RecipientUserGroupNum`,
feature `AlertRecipients`; `RecipientPermission`, feature `PermissionRecipients`), `listWorkflowAlerts`' `ForCaller`, the kinds
`Reminder` and `Stock` (`resolveWorkflowAlert` answers `409 resolves_itself` for them) and the practice's alert checks
(`MaintenanceReminders`, `InventoryAlerts`, `ClockCheck`, `RadiologyOrders`, `DatabaseConnections`). The OpenPMS API service builds them.

## Done

- **The specification pin** is at `ac7d8a4` or later (`tools/api-client/spec-pin.txt`; OS-EMAIL's `4a16456` contains it); the
  generated client (`ApiModels.g.cs`) has the three recipient fields of `WorkflowAlert`.
- **Maintenance reminders:** the main window's reminders thread is gone (`FormOpenDentalThreads`), and with it `MaintAlerts.Sync`, its
  wanted set, sync plan and recipients; the board no longer syncs after a save or a completion. `MaintAlerts` keeps `GetToday` and
  `GetDueDates`, which the board and its windows use.
- **Inventory alerts:** `InventoryTracking`'s alert region is gone (the refresh after each stock movement, the full refresh at most every
  10 minutes from the alert check, the delete when tracking is turned off), and so are Inventory setup's refresh and delete and Edit
  Supply's refresh. Turning tracking on no longer links the two alert types to the "All" alert category; it still grants Inventory Adjust
  the first time. The expiry lead days (`InventoryExpiryAlertDays`) stay a program setting, which the API's check reads.
- **The clock check:** the time check's thread is gone, with `TimeSyncCheck`'s `ShouldStart`, `Decide`, `Next`, `HasRecentAlert`,
  `Apply`, `RaiseAlertIfNoneRecent` and their state and step classes. The setting (`TimeSyncMode`, Off or Warn), the manual window's
  measure and set button and `NTPv4` stay. Time Synch's check box says "Check the database server's clock" (no longer "every 4 hours"), and the note under it that the
  OpenPMS API checks every 4 hours and never sets a clock.
- **Radiology orders:** the Chart preferences' check box says "OpenPMS API alerts for scheduled non-CPOE radiology procedures" (it named
  Open Dental's service), and its help text says the API raises them.
- **The alert types** 127, 126, 119 and 118 are no longer raised; a comment in `AlertItem.cs` says so. They stay defined: rows a database
  holds still read, and a fork value is never reused. Each pass of the API's checks deletes the program's rows of these types with their
  read marks.
- **Recipients in the one alert list** (`AlertList`, `AlertRecipientCaller`): the Alerts window shows the workflow alerts with no recipient,
  those for the user, for a user group of theirs and for a permission they hold (the program's own permission check; a permission name
  this build lacks is held by nobody). `ApiWorkflow` sends `ForCaller=true` on the list and the count when the API lists
  `AlertRecipients`, so the menu's count is the user's too. A recipient may acknowledge their alert without Workflow Setup; the note under
  Acknowledge says "(for all it is for)" on a group's or a permission's alert, and the detail says whom the alert is for.
- **Resolve:** never offered on a `Reminder` or `Stock` alert; when the API refuses one (`409 resolves_itself`) the window says it goes
  away by itself.
- **Open:** `/maintitems/{n}` opens the maintenance board on the item (Show hidden ticked for a hidden one), `/supplies/{n}` Supply Inventory
  with its Supplies list on the supply, and `/providers/{n}` the user's Radiology Order List (an open one is refreshed and brought to the
  front, as the program's alert did).

## The release rule

The area switches with its release, with no fallback (CLAUDE.md, "An area moved to the API switches with its release"). The program does
not raise these alerts itself when the API does not list a check: as the insurance check's Scheduled Processes options
([INSCHECK-TIME](INSCHECK-TIME.md)), a feature that is not listed only changes what the program shows; nothing runs in its place. Without
`AlertRecipients` the program asks for every alert, as before, and shows the ones with no recipient.

## Kept, not removed

- The `FormODThreadNames` values `TimeSync` and `MaintenanceReminders` are kept, marked obsolete ("Kept so the later values keep their
  numbers"), as `EhrCodeList` was; nothing uses them.
- `InventoryTracking.KEY_EXPIRY_ALERT_DAYS`, `GetExpiryAlertDays` and the Inventory setup's lead-days box.

## Tests

- Ported to the OpenPMS API service with the code they tested, and removed here: `tests/MaintenanceTests/AlertPlanTests.cs`,
  `tests/MaintenanceTests/AlertDbTests.cs`, `tests/InventoryTests/AlertTests.cs`, and `TimeSyncTests`' `ShouldStart_*`, `Decide_*`,
  `Next_*`, `Alerts_*` and `Thread_*` tests.
- New: `tests/OpenPmsApiTests/AlertRecipientTests.cs` (who sees an alert, who may acknowledge it, the shared note, no Resolve on
  Reminder and Stock, the API's 409 said, the three new Open targets, `ForCaller` only with `AlertRecipients`), on the stand-in API
  (`FakeWorkflowApi`: `ForCaller` and `resolves_itself`; `WorkflowHarness.WithAlertFeatures`).
- Changed: `AlertListTests` (the refusal's new arguments), `EnumAndWiringTests` (no reminders thread or sync; Open on an item opens the
  board), `MigrationTests` (turning tracking on writes no alert links), `TimeSyncTests` (no thread and no clock alert in the program; the
  check box's new text).

## Gallery

Time Synch and Chart preferences (their texts), and the Alerts window with a maintenance reminder for a group, at 100% and 150%.

G-OS-ALERTS, approved by the owner (2026-12-12, "Approve"; the after pictures are rows of
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv)).
