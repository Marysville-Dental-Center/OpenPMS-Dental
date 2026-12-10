# SREL-2: the providers' defaults and the rule set's Releases tab (built)

Since SREL-3 ([port note](SREL-3.md), owner 2026-12-09): the provider's tab edits one set of defaults and Save writes it into every
covering rule set (not one row per rule set, as below); a release made by hand takes the provider's latest date; a release may be "any
time" in the provider's schedule.

Design: [scheduling-releases.md](../specs/scheduling-releases.md), sections 2 and 5, the program's side of the OpenPMS API's
`SchedulingRule.Releases` (OpenPMS-Dental-API `16c5154`, already in the generated client: `getSchedulingRule`, `updateSchedulingRule`,
`SchedulingReleaseRules`, `SchedulingReleasePreset`, `SchedulingReleaseAutoRule`). The rule set window is API-SET-3's
([port note](API-SET-3.md)). How-tos: [Release a planned appointment](../how-to/release-a-planned-appointment.md#set-a-providers-defaults)
and [Set up online scheduling](../how-to/set-up-online-scheduling.md). No new operation and no change to the generated client; the tests run
against the fake API.

## Done

- **The logic** (`Api/Scheduling/SchedulingReleaseRulesLogic`, no window needed): the Releases part to the tab's rows and back (a part left
  out shows the specification's defaults: off, 45 days, Soon 14 days, every message and task on); the checks in staff's words; the days
  (`Mo We Fr`, `Mo-Fr`, none for every day), the times (`Mo-Fr 08:00-12:00`, one per line or separated by `;`, end may be `24:00`) and the
  codes (`D1110, D2140-D2394`: a single code must be one of the practice's, a range's ends need not be); which rule sets cover a provider;
  the provider's entry in `Releases.Presets`; the texts of the grids; the permission.
- **The rule set window's Releases tab** (`FrmSchedulingRuleEdit`, after Staff tasks): releases on or off, how long a release stays open,
  what Soon means, the task list for "options all taken" (a provider with no user of their own), the four messages and tasks, and the
  **Automatic releases**: a list (name, on, how scheduled) with Add and Remove, the selected rule's name, on, codes, whether the patient
  books online or staff schedule it, the latest date, the longest visit, and either the provider's defaults or its own times (online) or
  the urgency and staff's needs (staff). `SchedulingRuleLogic` takes the tab into its draft, checks it (the tab with the problem is shown),
  and sends `Releases` whole on a create, and on an update only when it changed, with `ExhaustedTaskListNum` written as null when cleared
  and the automatic rules replaced whole. The providers' defaults go back as read.
- **The provider's window** (`FormProvEdit.ReleaseDefaults.cs`, `UserControlReleaseDefaults`): with an OpenPMS API address an **Online
  Scheduling** tab after Open Dental's tabs, holding the design's group **Online scheduling releases**. The rule sets covering the provider
  are read in the background when the window opens (`SchedulingRulesClient.ReadPresets`: the capabilities, the list, each rule set read
  again for its ETag); a grid lists them (rule set, clinic with clinics, operatories, times, latest date), and the selected one's defaults
  are edited below it (operatories from the rule set's own, else its clinic's; times one per line; latest date in days, blank for the rule
  set's). The window's **Save** sends the defaults that changed, rule set by rule set (`SavePresets`: the whole `Releases` part with the
  provider's entry replaced, added at the end, or taken out when nothing is set; the other providers' kept; `If-Match`), before anything
  of the provider is saved. A 412 reads that rule set again and the tab shows what is saved there; a 409, 422 or 403 keeps what was typed;
  either way the window stays open and the provider is not saved. Patient Services Setup is checked first, only when a default changed;
  the provider's own save is unchanged.
- **SREL-1's releases** already send no operatories and no times when they are left empty, so the API fills them from the provider's
  defaults; the tab shows what the release got once saved. The how-to said an empty options grid means any time in the provider's
  schedule; it now says the provider's defaults come first.
- [ui-organization.md](../specs/ui-organization.md) #46; the entry points (`entry-points.tsv`), the element inventory and the layout data.

## Choices made here

- **Which rule set a provider's defaults belong to:** the design asks for one row per rule set that covers the provider's clinics. The
  program lists every rule set that covers the provider: without clinics all of them, with clinics those for one of the provider's clinics
  and those for all clinics (a provider of every clinic sees every rule set), enabled or not ("(off)"), by name. Each row is saved to its
  own rule set; nothing is copied from one rule set to another.
- **Saved with the window's Save, first:** the defaults are sent before the provider is written, so a refusal leaves both as they were and
  the window open (the provider's other values stay typed).
- **A new provider** has no number until it is saved: the tab says to save it first and open it again.
- **A deleted provider's window** shows no tab (the window is read only).
- **Times typed as text** (`Mo-Th 08:00-12:00`, one per line), the form staff already see in the release's preview line, rather than a grid
  of rows; an automatic rule's own times on one line, separated by `;`.
- **The automatic rules' times** are checked and sent only when the rule does not use the provider's defaults.

## Owner questions

Answered on 2026-12-09 ([owner-questions.md](../decisions/owner-questions.md), "Scheduling releases in the program"): 1. one set of
defaults per provider, written into every covering rule set; 2. yes, a release by hand takes the provider's latest date; 3. add "Any
time" for one release. Package SREL-3 builds them; the questions as they were asked:

1. **Which rule set's defaults a release takes** when more than one rule set covers the provider's clinic (one per audience, or one for
   the clinic and one for all clinics): the API's implementation does not say yet. Should the program offer one set of defaults per
   provider and write it to every rule set that covers the provider, instead of one row per rule set?
2. **A release by hand and the provider's latest date:** `createSchedulingRelease` takes the latest date from the rule set's
   `DefaultLatestDays`; the provider's `LatestDays` is used by automatic releases. Should a release made by hand take the provider's too?
3. **"Any time" for one release** while the provider has defaults: an empty options grid now means the provider's defaults (the API's
   rule); there is no way to ask for any time in the provider's schedule for one release. Is that wanted?

## Tests

- `OpenPmsApiTests`: `SchedulingReleaseRulesTests` (17) against `FakeApiServer` with `FakeSchedulingRulesApi` (now refusing defaults that
  name an operatory it does not have, 422): the Releases part both ways and its defaults, a create sending it whole, an update sending it
  only when changed (whole, a cleared task list as null, the automatic rules replaced whole, the providers' defaults as read), the tab's
  checks, the days, times and codes, which rule sets cover a provider, the defaults read with ETags, saved for the rule sets changed only
  (the other providers' kept, `If-Match`, the entry added, replaced and taken out), 412 read again, 422, 409 and 403 keeping what was typed,
  not served, the permission and the tab only with an API address. `SchedulingRulesTests`: the create's JSON now carries `Releases`; an
  update without a change to the tab still sends no `Releases`. `SchedulingRulesWindowGallery`: the Releases tab's states in the layout
  audit, and the automatic rules' Add, select and Remove in the window.
- Gallery G-SREL-2: the rule set window's Releases tab (a rule the patient books with the provider's defaults, one staff schedule, one
  with its own times, a new rule set's tab) and the provider's window (the new tab beside General, two rule sets with clinics, one without,
  not served, a new provider, no API address), before and after, at 100% and 150% (`OPMS_APISET3_GALLERY`; FitGallery with
  `OPMS_UI_SREL2_GALLERY_STATE`, `ReleaseDefaultsGallery`), audited before the owner sees it (the automatic rule's panel 2 px wider than its
  group, the empty list's collapsing column). FitGallery draws the provider window's grids and lists at their 100% font in its 150%
  pictures, before and after alike. Approved by the owner on 2026-12-09 (`approved.tsv`, after at 009d72e63).
