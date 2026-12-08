# SREL-1: scheduling releases in the appointment window, the Chart, Treatment Plan and the tracker (built)

Design: [scheduling-releases.md](../specs/scheduling-releases.md), the program's side of the OpenPMS API's scheduling releases
(OpenPMS-Dental-API `16c5154`, `aec6844`, and `b72c4c7` for the preview of the options, added for this package), asked for by the
high-level design work on the owner's behalf (2026-12-07), with the owner's choices of 2026-12-07 (design, section 7). How-to:
[Release a planned appointment for scheduling](../how-to/release-a-planned-appointment.md). The API's implementation serves every release operation, the preview included, since
OpenPMS-Dental-API-Service `4b2bb39` (not yet deployed); the tests here run against the fake API.

## Done

- **The specification pin** moves to `b72c4c7`; `listSchedulingReleases`, `createSchedulingRelease`, `getSchedulingRelease`,
  `updateSchedulingRelease`, `withdrawSchedulingRelease`, `listSchedulingReleaseSlots` and `previewSchedulingReleaseSlots` are generated
  (`tools/api-client/operations.txt`).
- **The client** (`Api/Scheduling/SchedulingReleaseApiClient`): the patient's releases and those in one state page by page (at most 2000),
  get with its ETag, create and withdraw with an `Idempotency-Key`, update with `If-Match` (explicit nulls for the fields cleared), the
  preview; whether the API serves releases from `/capabilities`. `SchedulingReleaseSave.Run` turns the window's choice into the calls:
  nothing, create, update, hand to staff, withdraw, or withdraw and create for a change of mode.
- **The logic** (`Api/Scheduling/SchedulingReleaseLogic`, no window needed): the draft to the request and back, the checks with staff's
  wording, the state line, the tracker's line and order, the urgency and ASAP rule (design, section 3).
- **The appointment window** (`FormApptEdit.Scheduling.cs`, `UserControlSchedulingRelease`): a planned appointment's Comm Log becomes the
  first of two tabs, **Comm Log** and **Scheduling**, with an API address; the window keeps its size. The release is read in the
  background when the window opens; the options' preview is refreshed 0.6 s after a change; the release is checked before the appointment
  is saved and saved after it, under a progress window. A refused release says the appointment is saved and the release is not, and the
  window closes as saved (Cancel of a new planned appointment would delete it).
- **The Chart** (`ControlChart.SchedulingReleases.cs`): Planned Appts' **Scheduling** column, filled in the background with one call for
  the patient (only if the same patient is still shown), and a right-click **Scheduling...**, in a window beside the program or modal as
  double-click is.
- **Treatment Plan** (`ControlTreat.SchedulingReleases.cs`): **Plan + Release** under **Plan Appt** (Refresh moves up into the column's
  free row); `AppointmentL.CreatePlannedAppt` takes `isOpenAtScheduling`.
- **The Planned Appointment Tracker** (`FormTrackNext.SchedulingReleases.cs`): **Released** under Refresh; ticked, the open releases are read
  for the clinic, the list keeps those planned appointments (options all taken, waiting, open) and the Notes column becomes **Release**.
- [ui-organization.md](../specs/ui-organization.md) #40; the entry points (`entry-points.tsv`) and the element inventory.

## Tests

- `OpenPmsApiTests`: `SchedulingReleaseTests` (16) against `FakeApiServer` with `FakeSchedulingApi`: create then update with `If-Match`, a
  `412` when changed elsewhere, withdraw and hand to staff, a `422` for a release no longer open, the lists page by page, the preview, a
  server without releases, the save's six outcomes, the state lines, the checks, the urgency rule and the tracker's line and order.
- Gallery G-SREL-1: the appointment window (Comm Log tab, Patient books online, Staff schedule it), the Chart's Planned Appts tab,
  Treatment Plan and the tracker, before and after, with fictional rows (`OPMS_UI_SREL_GALLERY_STATE`, `SchedulingReleaseGallery`), at 100%
  and 150%, audited before the owner sees it (the options grid's title band and End column, the new controls' fonts at 150%, the Chart's
  Note column, the planning buttons kept together, the Released box's font). Redrawn at 101d0a89a and approved by the owner on 2026-12-08
  (12 pictures; `approved.tsv`, G-SREL-1).

## Not in this package

SREL-2: the provider's preset group in the provider's window, and the Releases tab with API-SET-3's rule set window (design, section 5).
Until then a provider's preset is kept only in the API's rule set; a new release's empty values take it there.
