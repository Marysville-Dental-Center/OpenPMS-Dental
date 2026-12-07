# Scheduling releases: the provider decides how a planned visit gets scheduled (SREL)

Status (2026-12-07): design, the owner's choices of 2026-12-07 included (section 7); packages SREL-1 and SREL-2, not built. The API's part
is specified (OpenPMS-Dental-API `16c5154`, `/scheduling/releases`, tag `SchedulingReleases`; `aec6844`, urgency and priority); the API's
implementation is built by its own repository. This document is the program's part, written under the rule that the program is designed as
a whole ([ui-organization.md](ui-organization.md) U12).

## 1. What and why

Patients can book online only the visit types the booking rule sets offer; treatment-planned work can only be requested, and a person calls
back. The provider knows what a visit needs (its length, the chair, the order after another visit, the date it should happen by). A
**scheduling release** lets the provider say, per planned appointment:

- **The patient may book it online, from these options** (`SelfSchedule`): time windows, operatories, earliest and latest date, an order after
  another visit. The patient books in the portal or from a link in the message. Options are not held: when every option is taken the release
  is **exhausted**, the provider gets one task, and staff see it in the Planned Appointment Tracker.
- **Staff schedule it, with these preferences** (`StaffSchedule`): an urgency, needs, a note to staff. The patient may tell the office times
  that suit them.

Self-booking waits until every procedure of the visit is on a signed treatment plan. A release closes by itself when the planned appointment
is scheduled by any route. Routine work can be released automatically by procedure code (the rule set's automatic rules). The API keeps the
releases and sends the messages; the program is where providers and staff make and follow them.

## 2. Where it goes (U1 to U12)

The release is an instruction about one planned appointment, so it is edited **inside the planned appointment's own window** (owner,
2026-12-07: "Inside the appointment window"), not in a window of its own.

| Part | Home | Other entries (each opens the same home) |
|---|---|---|
| Making and changing a release | **The appointment window of a planned appointment** (`FormApptEdit`, "Edit Planned Appointment"): a **Scheduling** group | Chart > Planned Appts: the new **Scheduling** column, and a right-click **Scheduling...** that opens the window at the group (U5). Treatment Plan > **Create Planned Appt**: a second choice, **Create Planned Appt and Release...**, opening the new planned appointment's window at the group |
| Following releases (staff) | **Lists > Planned Appointment Tracker**, a **Released** filter | - |
| A provider's defaults | **The provider's edit window** (Lists > Providers > Edit), an **Online scheduling releases** group (owner, 2026-12-07: "In the provider's window") | - |
| The practice's settings and automatic rules | **Setup > Appointments > Online Scheduling**, the rule set window's **Releases** tab | - |

Visibility (U8): every element is shown on a computer with an OpenPMS API address, and nowhere else; a planned appointment without one
shows its window as today. When the API does not serve releases (`/capabilities` lacks `createSchedulingRelease`), the group says so and is
read-only. A save without `AppointmentCreate` says which permission is missing.

## 3. The appointment window's Scheduling group

Shown only for a planned appointment. It takes the space a planned appointment leaves unused (the status row and the fields of a visit that
has a time), so the window keeps its size; the exact layout is fixed by the gallery at 100% and 150% (UI-12 grid rules).

- **How it gets scheduled:** *Not released* (today's behaviour) / *Patient books online* / *Staff schedule it*. A new release is pre-filled
  from the provider's preset (section 5).
- *Patient books online*: **Options**, a small grid (dates from and to, days, from and to), empty meaning "Any time in the provider's
  schedule"; **Operatories**; **Earliest** and **Latest** date; **After visit** (one of the patient's other planned or scheduled
  appointments) with at least and at most days; **Note to patient**; **Note to staff**; **Notify the patient now** (checked). A line
  under the options gives how many open times they offer in the next three weeks (`listSchedulingReleaseSlots`), refreshed when they change,
  so a provider sees at once when they are too tight. A line says when the plan is not signed yet, or the prior visit not scheduled.
- *Staff schedule it*: **Urgency** (Routine, Soon, ASAP, By date), the needs, **Note to staff**, **Notify the patient** (the rule set's
  default). **Urgency is the appointment's priority** (owner, 2026-12-07: "One concept"): the window's existing **ASAP** box follows it
  (Soon and ASAP tick it, Routine and By date clear it) and ticking ASAP sets the urgency to ASAP; the API sets the planned appointment's
  `Priority` the same way, so Open Dental's **ASAP List** shows the urgent ones.
- **State**, for a release already made: *Online until Jan 30*, *Waiting for signature*, *Waiting for prior visit*, *Options all taken*,
  *Staff - ASAP*, *Booked Jan 12*, *Auto: Fillings*. For an exhausted release, **New options** and **Hand to staff**
  (`withdrawSchedulingRelease` with `HandToStaff`); **Withdraw** for any open one.
- **Saving:** the window's OK saves the appointment as today, then creates or updates the release (`createSchedulingRelease`,
  `updateSchedulingRelease` with `If-Match`). A release the API refuses (`409`, `412`, `422`) shows the API's message and keeps the window open
  with what was typed; the appointment's own changes are saved already, and the message says so. Cancel changes nothing.
- The logic (the group's values to the request, the state line, the urgency and ASAP rule) is in business classes, testable without a
  window.

## 4. The Chart, Treatment Plan and the tracker

- **Chart > Planned Appts:** a **Scheduling** column after the existing ones, with the state line of section 3 (blank when not released),
  read with one `listSchedulingReleases` call for the patient when the tab fills. Double-clicking a row opens the appointment window as
  today; the right-click **Scheduling...** opens it at the group.
- **Treatment Plan:** **Create Planned Appt** keeps its click; its drop-down adds **Create Planned Appt and Release...**, which makes the
  planned appointment as today and opens its window at the Scheduling group.
- **Planned Appointment Tracker:** a **Released** filter (with an API address) listing the planned appointments with an open release:
  mode, state (exhausted first), urgency, latest date, the provider's preferences and the patient's preferred times. Scheduling a row works as
  today; the API closes the release when the appointment is scheduled.

## 5. The provider's preset and the practice's settings

- **The provider's edit window** gains an **Online scheduling releases** group: per booking rule set that covers the provider's clinics
  (one row without clinics), the default **operatories**, **windows** and **latest days**. Saved to that rule set's `Releases.Presets`
  entry for the provider (`updateSchedulingRule` with `If-Match`); the storage follows the API, the screen follows the provider (U9).
- **Setup > Appointments > Online Scheduling**, the rule set window's **Releases** tab: **Enabled**, default latest days, what Soon means,
  reopen on cancel, the notices, the expiry task, where the exhaustion task goes, and the **automatic rules** grid (name, codes and ranges,
  mode, latest days, longest visit). The rule set window is API-SET-3's ([api-practice-settings.md](api-practice-settings.md)); its
  Releases tab is built with it.
- The message templates are the workflow job's (`SchedulingReleaseNotice`), edited in Setup > Manage > Workflow with the other jobs.

## 6. Packages

1. **SREL-1:** the spec pin moved to a commit with releases, the API client's operations, the Scheduling group in the appointment window,
   the Chart column and right-click, Treatment Plan's second choice, the tracker's Released filter, the urgency and ASAP rule. Tests against
   the fake API (create, update with `If-Match`, `412`, `422`, a server without releases, the state lines, the urgency rule), a gallery at
   100% and 150%, a how-to with screenshots, a port note.
2. **SREL-2:** the provider's preset group, and the Releases tab with API-SET-3's rule set window.

## 7. What the owner has decided

From the Architecture design (Architecture `docs/treatment-self-scheduling.md`, 2026-12-07): options are not held; exhaustion tells the
provider (one task) and staff (the tracker); `AppointmentCreate` releases; a signed treatment plan before self-booking; automatic release by
procedure code in the first version. On the program's screens, 2026-12-07 ([owner-questions.md](../decisions/owner-questions.md)): the
release inside the appointment window; urgency and the appointment's priority one concept; the provider's preset in the provider's window.

## Not in SREL

The portal's pages (the website's own work), the API's implementation, the message wording (the office's templates), and scheduling itself
(the Appointments module and the tracker work as today).
