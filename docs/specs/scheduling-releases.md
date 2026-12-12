# Scheduling releases: the provider decides how a planned visit gets scheduled (SREL)

Status (2026-12-09): SREL-1 built ([port note](../port-notes/SREL-1.md); how-to
[release-a-planned-appointment.md](../how-to/release-a-planned-appointment.md)); SREL-2 built ([port note](../port-notes/SREL-2.md); how-tos
[a provider's defaults](../how-to/release-a-planned-appointment.md#set-a-providers-defaults) and
[set-up-online-scheduling.md](../how-to/set-up-online-scheduling.md)); SREL-3 built ([port note](../port-notes/SREL-3.md)): the owner's answers of
2026-12-09 to SREL-2's questions, one set of defaults per provider (section 5), a release by hand taking the provider's latest date and "any
time" for one release (section 3). The owner's choices are in section 7. The API's part
is specified (OpenPMS-Dental-API `16c5154`, `/scheduling/releases`, tag `SchedulingReleases`; `aec6844`, urgency and priority; `b72c4c7`, the
preview of the options; `a42e536`, `AnyTime`, the capabilities' `Features` and the latest date by hand); the API's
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
| Making and changing a release | **The appointment window of a planned appointment** (`FormApptEdit`, "Edit Planned Appointment"): a **Scheduling** tab beside the Comm Log | Chart > Planned Appts: the new **Scheduling** column, and a right-click **Scheduling...** that opens the window at the tab (U5). Treatment Plan: **Plan + Release** under **Plan Appt**, opening the new planned appointment's window at the tab |
| Following releases (staff) | **Lists > Planned Appointment Tracker**, a **Released** filter | - |
| A provider's defaults | **The provider's edit window** (Lists > Providers > Edit), an **Online scheduling releases** group (owner, 2026-12-07: "In the provider's window") | - |
| The practice's settings and automatic rules | **Setup > Appointments > Online Scheduling**, the rule set window's **Releases** tab | - |

Visibility (U8): every element is shown on a computer with an OpenPMS API address, and nowhere else; a planned appointment without one
shows its window as today. When the API does not serve releases (`/capabilities` lacks `createSchedulingRelease`), the group says so and is
read-only. A save without `AppointmentCreate` says which permission is missing.

## 3. The appointment window's Scheduling group

Shown only for a planned appointment, as a **Scheduling** tab beside the **Comm Log** in the Comm Log's place: the Comm Log becomes the
first tab, its **Show Automated Comm** box at the tab row's right end, so the window keeps its size and the release sits with the patient's
other contact about the visit; the layout is fixed by the gallery at 100% and 150% (UI-12 grid rules). Opened from the Chart's
**Scheduling...** or Treatment Plan's **Plan + Release**, the window opens at the Scheduling tab.

- **How it gets scheduled:** *Not released* (today's behaviour) / *Patient books online* / *Patient books online, any time* / *Staff
  schedule it*. A release takes from the provider's defaults (section 5) what it is made without: the options and operatories left empty,
  and the latest date left blank (owner, 2026-12-09: a release by hand takes the provider's latest date, as an automatic one does; the API's
  rule, OpenPMS-Dental-API `a42e536`); once saved, the tab shows what the release got.
- *Patient books online*: **Options**, a small grid (dates from and to, days, from and to) with **Add** and **Remove**, empty meaning
  the provider's defaults; **Operatories**; **Earliest** and **Latest** date; **After visit** (one of the patient's other planned or scheduled
  appointments) with at least and at most days; **Note to patient**; **Note to staff**; **Notify the patient now** (checked). A line
  under the options gives how many open times they offer in the next three weeks (`previewSchedulingReleaseSlots`, OpenPMS-Dental-API
  `b72c4c7`, which takes the options as typed, before saving and before the plan is signed), refreshed when they change,
  so a provider sees at once when they are too tight. A line says when the plan is not signed yet, or the prior visit not scheduled.
- *Patient books online, any time* (owner, 2026-12-09: "Add 'Any time'"): the same, but the release offers any time in the provider's
  schedule, in any operatory the provider is scheduled in, setting the provider's defaults aside for this one release (the API's
  `AnyTime`). The options grid, its Add and Remove and the operatories are cleared and greyed; the dates, the order after another visit,
  the notes and the preview work as for *Patient books online*. A choice in the list rather than a box of its own: the tab has no free row,
  and the choice is one of how the visit gets scheduled. Changing between the two online choices updates the release (`AnyTime` on or off;
  back from any time, options and operatories left empty take the provider's defaults); it is not a change of mode. **Offered only when
  the API serves it:** `/capabilities` lists the feature `AnyTime` for `/scheduling/releases` (`Features`, OpenPMS-Dental-API `a42e536`);
  otherwise the choice is not in the list, and nothing else changes. A release the API answers with `AnyTime` shows the choice.
- *Staff schedule it*: **Urgency** (Routine, Soon, ASAP, By date), the needs, **Note to staff**, **Notify the patient** (the rule set's
  default). **Urgency is the appointment's priority** (owner, 2026-12-07: "One concept"): the window's existing **ASAP** box follows it
  (Soon and ASAP tick it, Routine and By date clear it) and ticking ASAP sets the urgency to ASAP; the API sets the planned appointment's
  `Priority` the same way, so Open Dental's **ASAP List** shows the urgent ones. The appointment's priority is the one record of ASAP (the
  consistency audit of 2026-12-11, finding F3): a staff release starts from it (an ASAP appointment's release starts ASAP, not Routine), a
  staff release read when the window opens follows it (an ASAP set or cleared elsewhere is sent with the next save), and the ASAP List's
  **Remove** lowers an open staff release of a planned appointment from Soon or ASAP to Routine (`SchedulingReleaseAsapRemoval`; a refusal is
  shown and the priority stays changed). The API writes `Priority` only from the urgency the program sends.
- **State**, for a release already made: *Online until Jan 30*, *Waiting for a saved plan* (no open or chosen treatment option holds its procedures;
  [declined treatment plans](declined-treatment-plans.md)), *Waiting for signature*, *Waiting for prior visit*, *Options all taken*,
  *Staff - ASAP*, *Booked Jan 12*, *Auto: Fillings*. For an exhausted release, new options are typed into the grid (saving updates the
  release, which opens again) or **Hand to staff** (`withdrawSchedulingRelease` with `HandToStaff`); **Withdraw** for any open one. Both
  apply when the window is saved, as everything else in it does (the state line says *Withdrawn when the appointment is saved*), so Cancel
  undoes them. Changing *Patient books online* to *Staff schedule it* hands the release to staff; any other change of mode withdraws the
  release and makes the new one.
- **Saving:** the window's OK first checks what was typed (dates, times, lengths of the notes; a message names the field and the window
  stays open), saves the appointment as today, then creates or updates the release (`createSchedulingRelease`, `updateSchedulingRelease`
  with `If-Match`, each with an `Idempotency-Key`). A release the API refuses (`409`, `412`, `422`) or cannot be reached shows the API's
  message and says that the appointment is saved and the release is not; the window then closes as saved (for a new planned appointment
  Cancel would delete it); opening the planned appointment again tries once more. Cancel changes nothing.
- The logic (the group's values to the request, the state line, the urgency and ASAP rule) is in business classes, testable without a
  window.

## 4. The Chart, Treatment Plan and the tracker

- **Chart > Planned Appts:** a **Scheduling** column after the existing ones (the Note column takes the width that is left), with the state
  line of section 3 (blank when not released), read in the background with one `listSchedulingReleases` call for the patient when the tab
  fills, so the tab shows at once. Double-clicking a row opens the appointment window as today; the right-click **Scheduling...** opens it at
  the Scheduling tab.
- **Treatment Plan:** **Plan Appt** keeps its click; **Plan + Release** under it makes the planned appointment as Plan Appt does and opens
  its window at the Scheduling tab. With the button the column's buttons close up (Refresh moves into the free row above), so the two
  planning buttons sit together. A button rather than a drop-down on Plan Appt: the choice stays in sight, as the column's other choices are.
- **Planned Appointment Tracker:** a **Released** box under **Refresh** (with an API address) keeps the planned appointments with an open
  release, options all taken first, then waiting, then open (the chosen order within each), and the **Notes** column becomes **Release**: the
  state line (mode, state, urgency), a staff release's needs (parts of day, an assistant, with the next hygiene visit, the latest date) and
  the note to staff. Scheduling a row works as today; the API closes the release when the appointment is scheduled.

## 5. The provider's preset and the practice's settings

- **The provider's edit window** gains an **Online scheduling releases** group: **one set** of defaults for the provider (owner,
  2026-12-09: "One set, copied"), the default **operatories**, **times** and **latest days**, and under it the booking rule sets that
  cover the provider's clinics, each with the defaults it holds now and whether they are the set's. Save writes the set into every one of
  them, each its `Releases.Presets` entry for the provider (`updateSchedulingRule` with its own `If-Match`, the whole `Releases` part, the
  other providers' entries kept); the storage follows the API, the screen follows the provider (U9). So a release takes the same defaults
  whichever rule set serves it. No new operation: the API keeps an entry per rule set.
  - **Operatories a rule set does not offer:** each rule set gets those of the chosen operatories it offers (its own operatories, else
    those of its clinic, every one for a rule set of all clinics), so a clinic's rule set never names another clinic's chair; one that
    offers none of them gets none, and the API takes the operatories the provider is scheduled in. The list offers every operatory a
    covering rule set offers. (The API refuses only an operatory that does not exist or is hidden, 422.)
  - **Rule sets holding different defaults** (made before, or elsewhere): the set shows the operatories of all of them and the times and
    latest days of the first one that has defaults (by name), a line says which rule sets hold different ones, and the list marks them
    *Different*. Nothing is written until staff change the set: Save then writes it into every rule set. Opening and saving a provider
    without touching the tab writes nothing, so it needs no setup permission.
  - **A save that is refused in some rule sets** (412, 409, 422, 403, the API not answering): the others keep what was written, the
    window stays open, the provider is not saved, the list marks the ones *Not saved* and a message says which and why. A 412 reads that
    rule set again (the set typed is kept). The next Save sends only what still differs, so it tries those again.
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
3. **SREL-3:** the owner's answers of 2026-12-09: the provider's defaults as one set written into every covering rule set, the latest
   date a release by hand takes (texts and how-tos), and *Patient books online, any time*; the spec pin moved to `a42e536` (`AnyTime`,
   `Features`). Tests against the fake API, a gallery at 100% and 150%, the how-tos' screenshots, a port note.

## 7. What the owner has decided

From the Architecture design (Architecture `docs/treatment-self-scheduling.md`, 2026-12-07): options are not held; exhaustion tells the
provider (one task) and staff (the tracker); `AppointmentCreate` releases; a signed treatment plan before self-booking; automatic release by
procedure code in the first version. On the program's screens, 2026-12-07 ([owner-questions.md](../decisions/owner-questions.md)): the
release inside the appointment window; urgency and the appointment's priority one concept; the provider's preset in the provider's window.
On SREL-2's questions, 2026-12-09: one set of defaults per provider, copied into every rule set that covers the provider; a release made by
hand takes the provider's latest date; "any time" for one release.

## Not in SREL

The portal's pages (the website's own work), the API's implementation, the message wording (the office's templates), and scheduling itself
(the Appointments module and the tracker work as today).
