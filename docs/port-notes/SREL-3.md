# SREL-3: one set of defaults per provider, the provider's latest date by hand, and "any time" (built)

Design: [scheduling-releases.md](../specs/scheduling-releases.md), sections 3, 5 and 7; the owner's three answers of 2026-12-09 to SREL-2's
questions ([owner-questions.md](../decisions/owner-questions.md), "Scheduling releases in the program"; [SREL-2](SREL-2.md)). The API's
part: OpenPMS-Dental-API `a42e536` (a release's `AnyTime` in create, update and read; the capabilities' `Features`, `AnyTime` listed for
`/scheduling/releases`; the latest date by hand described); its build is designed in OpenPMS-Dental-API-Service `8516091`
(`docs/scheduling-releases.md`, "SREL-3") for the API's own session. How-tos:
[Release a planned appointment](../how-to/release-a-planned-appointment.md) and [Set up online scheduling](../how-to/set-up-online-scheduling.md).

## Done

- **The generated client** moves to the specification at `a42e536` (`tools/api-client/spec-pin.txt`); `ApiModels.g.cs` only gains
  `AnyTime` on `SchedulingRelease`, `SchedulingReleaseCreate` and `SchedulingReleaseUpdate`, and `Features` on the capabilities'
  resources. No new operation.
- **One set per provider (answer 1).** The provider window's **Online Scheduling** tab edits one set (operatories, times, latest date) on
  top; below it the rule sets that cover the provider, each with the defaults it holds now and **Same**, **Different** or **Not saved**;
  a line between says where Save writes the set, which rule sets differ, or which were not saved. **Save** writes the set into every rule
  set that does not hold it yet, each with its own `If-Match` (`SchedulingRulesClient.SavePresets`; the logic in
  `SchedulingReleaseRulesLogic`, region "One set per provider").
- **A release by hand takes the provider's latest date (answer 2).** The API's implementation already does it (the service's design says
  so and adds a test); the specification's description says it; the program's texts (the provider tab's intro, the how-tos) say a
  release made without a latest date takes the provider's days, else the rule set's, by hand or by an automatic rule. A release by hand
  still sends no `DateLatest` when **Latest** is left empty.
- **"Any time" for one release (answer 3).** The Scheduling tab of a planned appointment's window has the choice **Patient books online,
  any time**: the options grid, **Add**, **Remove** and **Operatories** are cleared and greyed; the release is sent with `AnyTime` true and
  no operatories or windows; it is read back as that choice. Moving between the two online choices updates the same release (`AnyTime`
  false, with the options typed, else the provider's defaults), never a new one.

## Choices made here

- **What the tab shows when the rule sets differ:** the operatories every rule set's entry names, and the times and latest date of the
  first rule set (by name) that has defaults; the line names the rule sets that differ and whose times are shown, and the list marks them
  **Different**. Nothing is written until staff change the set: opening and saving a provider writes nothing, so rule sets that differ
  stay as they are until someone decides.
- **Operatories a rule set does not offer:** each rule set gets the chosen operatories it offers (its own, else its clinic's, every
  operatory for a rule set of all clinics; plus those its entry already names). The list offers every operatory a covering rule set
  offers. A rule set left with none takes the API's rule (the provider's scheduled operatories).
- **Partial failure:** a refusal in one rule set does not stop the others. The rule sets saved keep the set; the window stays open and the
  provider is not saved; the list marks each rule set not saved, and the message gives each one's reason (a 412 reads that rule set again
  and keeps the set typed). **Save** again sends only the rule sets that still differ. The API not answering marks that rule set and the
  ones after it.
- **Any time is offered only when served:** the choice is listed only when the capabilities list the feature `AnyTime` for
  `/scheduling/releases` (`ApiRouting.IsFeatureServed`; a server older than `a42e536` lists no features), or when the release read has
  `AnyTime`. A save with any time to a server without it is refused before anything is sent. Without it the tab is as SREL-2 left it.
- **Any time is a choice in the list,** not a box: the options grid has no free row for it, and the list already says how the visit gets
  scheduled. Its **Earliest**, **Latest**, **After visit** and notes stay.
- **The capabilities' `Features`** is a new, general list of named additions per resource, so a later addition can be detected the same
  way (the specification's decision of 2026-12-09).

## Owner questions

None open. Two things the owner may want to know:

1. The API's service has built `AnyTime` (OpenPMS-Dental-API-Service `8ac7f5d`); until a server with it is deployed, the server lists no
   `AnyTime` feature, so the choice does not show. The provider's one set works with the API as it is.
2. Rule sets that already hold different defaults for a provider stay as they are until someone changes the set in the provider's window.

## Tests

- `OpenPmsApiTests`: `SchedulingReleaseRulesTests` (19) against `FakeApiServer` with `FakeSchedulingRulesApi`: the one set written into
  every covering rule set with its own `If-Match` (the other providers' entries kept, the entry added, replaced and taken out, nothing sent
  when unchanged); rule sets that differ read as one set (the line, the status, the latest-date words); each rule set the operatories it
  offers; a partial failure (409 and 412 among three rule sets, the third saved) and Save again sending only the two not saved; 422 and
  403 per rule set with the others saved. `SchedulingReleaseTests` (19), with `FakeSchedulingApi` now serving `AnyTime` and the
  capabilities' feature: `AnyTime` to the request, the update (on, off) and the draft; sent, read back and turned off through the client;
  not listed: not offered and never sent; a part turned off.
- Gallery G-SREL-3: the provider's window at its Online Scheduling tab (every rule set holding the set, rule sets that differ, a set
  typed, one rule set not saved, without clinics, not served, a new provider) and a planned appointment's Scheduling tab (online with
  options, online any time, staff), before and after, at 100% and 150% (FitGallery with `OPMS_UI_SREL2_GALLERY_STATE`,
  `ReleaseDefaultsGallery`, and `OPMS_UI_SREL_GALLERY_STATE`, `SchedulingReleaseGallery`). Approved by the owner on 2026-12-10
  (`approved.tsv`, after at b816a96bd).

## Follow-up: ASAP is the appointment's (2026-12-11)

The consistency audit's finding F3: a staff release's urgency and the planned appointment's ASAP priority drifted apart (a new staff release
started at Routine and cleared an ASAP appointment's box; the ASAP List's Remove left the release ASAP). Now the window's ASAP box, the
appointment's priority, is the record: `UserControlSchedulingRelease.FuncIsAsapBox` (set by `FormApptEdit`) makes a new staff release start
from it and a staff release read at opening follow it; `FormASAP`'s Remove lowers an open staff release of a planned appointment to Routine
(`SchedulingReleaseAsapRemoval`, business). The API confirmed it writes the planned appointment's `Priority` only from the urgency sent. No
window change (the gallery, without the box, draws as before). Tests: `SchedulingReleaseTests` (21; the removal against
`FakeSchedulingApi`, the box rule).
