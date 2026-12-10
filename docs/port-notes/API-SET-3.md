# API-SET-3: online scheduling booking rule sets

Package API-SET-3 of [api-practice-settings.md](../specs/api-practice-settings.md) (section 7): **Setup > Appointments > Online
Scheduling**, the booking rule sets the OpenPMS API keeps (sections 2.3, 4 and 5). This note says what is done and what is left.

## Part 0: the client

The specification stays pinned at OpenPMS-Dental-API `e0a021f`. `tools/api-client/operations.txt` gained `listSchedulingRules`,
`createSchedulingRule`, `getSchedulingRule`, `updateSchedulingRule` and `deleteSchedulingRule`; the generated client only gained their
operations, the nullable fields of the create and update bodies, and the `Scheduling*` models (`generate_api_client.py --check` passes).

## What is built

**Logic** (`OpenPmsDentalBusiness/Api/Scheduling/SchedulingRuleLogic.cs`, no window and no database):

- `SchedulingRuleDraft` is the edit window's rows, tab by tab; `NewDraft`, `FromRule` (a part the rule set leaves out shows the
  specification's defaults) and `ToCreate` / `ToUpdate`.
- **What is sent.** A create sends every field the window edits and leaves out `Links`, `Releases` and `Requests.MaxPreferredTimes`, so
  the API applies its defaults (21 days, 3 days after, 3 preferred times). An update compares the rows with the rule set as read, field by
  field (`FieldsEdited`: every field of `SchedulingRuleUpdate` but `Links` and `Releases`), and sends only the fields changed; a list or a
  part (`Cancellation`, `Requests`, `StaffTasks` and the others) is sent whole, its cleared members as JSON `null`; `Requests` carries
  the rule set's own `MaxPreferredTimes` back. Nothing changed sends nothing. `Links` and `Releases` are never sent. (Since
  [SREL-2](SREL-2.md) the window has a Releases tab: `Releases` is sent whole on a create, and on an update when the tab changed.)
- **Times.** Durations are typed `h:mm` (`0:30`, `24:00`, up to `999:59`) and sent as the specification's `HH:MM:SS`; times of day are
  `HH:MM` (`8:00` is read as `08:00`; close up to `24:00`); breaks are `12:00-13:00`, separated by commas, semicolons or lines.
- `Check` names each problem and the tab it is on before anything is sent: the name; the operatories, visit types and open days of an
  enabled rule set (a rule set turned off may be saved unfinished); "these" lists left empty; a visit type without its appointment type,
  offered twice, without who may book it; open, close, latest start and breaks in order and inside the day; the slot step, least notice,
  days ahead (1 to 730), future appointments (1 to 999 or blank), packing's gaps; the late window and the late fee code (a code this
  database has); the request length, recall hold (0 to 365), reasons and waitlist days.
- `GetMissingPermission` (Patient Services Setup, checked first); `GetSaveProblem` (a `409` as the API's message; a `422` each field by
  the window's tab and label, such as "Visit types, row 2" or "Cancellation, late fee code").
- The grid's texts: `GetAudiencesText`, `GetOpenDaysText` ("Mon-Fri", "Mon, Tue, Thu, Sat"), `GetClinicText`, `GetVisitTypeText`.

**Client** (`SchedulingRulesClient.cs`): shown when the capabilities list the five operations; a scheduling part turned off, a server
without them, or one not answering says so in staff words in place of the list. The list is read page by page (100 a page, at most 1000)
and shown by name. The list has no `ETag`, so Edit and Delete read the rule set again (`getSchedulingRule`); a rule set whose
`DateTStamp` differs from the list's is refused as changed elsewhere. `PUT` and `DELETE` send `If-Match`; a `412` reads the list again and
says so; a create sends an idempotency key.

**Windows** (`WpfControlsOD/Frms`):

- **Online Scheduling** (`FrmSchedulingRules`): an ordinary window (minimise, maximise, close); the grid (name, enabled, clinic with
  clinics, who may book, open days), Add, Edit (or a double-click), Delete (asked first), Reload, Close.
- **Edit Rule Set** (`FrmSchedulingRuleEdit`): the design's eight tabs, General, Visit types, Hours, Booking, Statuses, Cancellation,
  Requests and waitlist, Staff tasks, mapping every field of `SchedulingRule` but `Links`, `Releases` and `Requests.MaxPreferredTimes`.
  Records come from the practice's lists (`SchedulingRuleChoices.ForThisDatabase`, through `ApiSettingReferences`); hidden ones are
  offered only when the rule set names them, marked "(hidden)"; a record this computer does not have is kept by its number. Without clinics
  the clinic row is not shown and the rule set's clinic is kept. Visit types and request reasons are a list with the selected row's
  details beside it. The save runs on a background thread; a `409` or `422` keeps the window open with what was typed.
- **Menu**: Setup > Appointments > **Online Scheduling**, after Appointment Types, shown whenever the computer has an OpenPMS API address
  (U8; `RefreshMenuFrontDesk` sets it again at each sign-in). Opening needs Setup and writes a Setup security log entry, as Appointment
  Types does. [ui-organization.md](../specs/ui-organization.md) #44; `entry-points.tsv` `online-scheduling`.

## Decided here (for the owner's review)

- **StaffTasks.BookedFromRelease is on the Staff tasks tab**, with its own task list there: the Releases tab of
  [scheduling-releases.md](../specs/scheduling-releases.md) (section 5, SREL-2's) lists the release settings, not this event.
- **The constants on create are left out**, not sent with their defaults, so the API's defaults are the only ones.
- **An update sends a changed part whole**, its cleared members as `null`, so the save means the same whether the API merges a part or
  replaces it.
- **A new rule set** starts enabled, for all four kinds of booker, Monday to Friday 08:00 to 17:00, every 0:30, 1:00 notice, 90 days
  ahead (the specification's examples and defaults); its operatories and visit types are to be chosen.
- **A rule set turned off may be saved unfinished** (no operatories, visit types or open days); an enabled one needs them.
- **An empty task list is allowed**: no task is filed (the specification's meaning of `null`); the tab says so.
- **The late fee code** is typed, with **...** opening the program's procedure codes to pick it, and its description beside it.
- **The list is sorted by name**; the list window can be resized, the edit window cannot.

## Tests

`OpenPmsApiTests` (fake API: `FakeSchedulingRulesApi`, served at `/scheduling/rules` when a test gives `FakeApiServer.SchedulingRules`):

- `SchedulingRulesTests` (26): the list by name and page by page; not served and turned off; a create's JSON with every tab, no `Links`,
  `Releases` or `MaxPreferredTimes`, and its read-back; an update with `If-Match` and only the fields changed; lists and parts sent
  whole, never `Links` or `Releases`, `MaxPreferredTimes` carried back; cleared values as `null`; `412`; `422` by the window's labels,
  `409`, `403`; delete with `If-Match`; each tab's JSON both ways; the specification's defaults for parts left out, and a value this build
  does not know kept; every check on its tab; the new draft; the times; the grid's texts; the permission; the field labels; the menu entry
  only with an API address; every update field but `Links` and `Releases` edited.
- `SchedulingRulesWindowGallery` (4, and 2 opt-in): the list's columns and texts with and without clinics and its reason when not
  served; the edit window's eight tabs, its rows reading back as the rule set (OK sends nothing) for each gallery rule set, a hidden record
  marked, no clinic row without clinics, a new rule set's defaults; visit types and reasons added, kept when another row is selected, and
  removed; the layout audit of every state (no problems).

`UiRefreshTests`: `UiEntryPointTests` (the new row) and `MenuBarGallery.Gallery_SetupAppointments_OnlineScheduling` (opt-in picture).

## The pictures

`OPMS_APISET3_GALLERY` draws the list (`rules-list`, `rules-list-noclinics`, `rules-notserved`, `rules-notanswering`), Edit Rule Set
(`rule-new`, `rule-general`, `rule-general-noclinics`, `rule-visittypes`, `rule-visittypes-second`, `rule-hours`, `rule-booking`,
`rule-statuses`, `rule-cancellation`, `rule-requests`, `rule-stafftasks`) and Setup > Appointments (`menu-setup-appointments`), at 100% and
150%, 32 pictures, drawn on a connected desktop on 2026-12-09 for gallery G-API-SET-3; the how-to's six screenshots are in
(`OPMS_UI_DOC_SCREENSHOTS`: the list, General, Visit types, Hours, Cancellation; the menu). The audit before the owner's review found one
fault, fixed:

- **The right-hand column of Visit types and of Requests and waitlist was cut at both scales**: the visit type's and the reason's boxes
  ended exactly at the edge of their ui:Panel, whose content lies inside a 1-pixel border, so their right borders (and the bottom of the
  Operatories and Providers groups) were cut off. The controls now end inside their column with a margin. The layout audit had missed it:
  it checked each control against the window only. `WpfGalleryKit.Audit` now also fails a control that runs past any element it is drawn
  in (but a scroll viewer's content), for every gallery that uses it; the other galleries pass it.

The owner approved gallery G-API-SET-3 on 2026-12-09 (`approved.tsv`, after at be9258daf). SREL-2 redrew the rule set pictures with the
Releases tab in the tab strip; those are approved with G-SREL-2.

**How-to:** [set up online scheduling](../how-to/set-up-online-scheduling.md).
