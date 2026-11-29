# Port note: CRM-1 (the CRM module: contacts, the timeline and the inbox)

Why: package CRM-1 (API-3 in [the API mode's packages](../specs/openpms-api-mode.md), section 8) of [the CRM](../specs/crm.md), on API-0's
connection. Design: [crm.md](../specs/crm.md), section 11; reviewed once by a read-only reviewer (17 findings, applied before the code: section
11.9).

> **Status (2026-11-29): partial.** The communication client, the CRM's logic and their tests are built. The windows, the module in the
> main window, the toolbar's Inbox, the Family and Chart modules' Communication button, Setup > CRM, playback through NAudio, the gallery
> and the how-to guide are not built yet (see "Not done here").

## What it does

- **Generated types at the same pin.** The 27 communication operations CRM-1 uses are in `tools/api-client/operations.txt`, and
  `OpenPmsDentalBusiness/Api/Generated/ApiModels.g.cs` is regenerated at API-0's pin (commit `48f76936`, unchanged). The generator learns two
  shapes `comm.yaml` uses: `oneOf: [X, {type: 'null'}]` is X that may be null, and `allOf: [X]` around an enum is X (both came out as
  `JsonElement` or empty classes). API-0's types are unchanged; only the operation table's `All` line grew.
- **The transport** (API-0's `ApiTransport`) gains `SendForMedia` for operations that answer with audio: a `GET`, the media type checked
  against the caller's list, at most 16 MB, a `206` refused, failures as problem details like every other call; `ApiSession.SendForMedia`
  refreshes once on a `401`. A `403`'s text now names the permissions by their display names (`GroupPermissions.GetDesc`), for every
  package. `ApiPreconditionFailedException` takes what changed ("contact", "note").
- **`CommClient`** (`OpenPmsDentalBusiness/Api/Comm/`): one synchronous method per operation. An update sends the `ETag` of what the window
  shows (`CommVersioned<T>`), never a newer one from the shared store; nothing is sent without one. It is bound to the user it serves and
  refuses a call after a log off or user switch, before anything is sent. A contact's `404` is worded as merged, a recording's as gone from
  the phone system; `duplicates_changed`, `changed_since_read` and another user's note have the CRM's own messages.
- **Clearing a field:** `CommContactUpdate` gets a hand-written partial declaration with a converter that writes exactly the fields set and
  those cleared (as `null`); the generated file is not edited.
- **Logic out of the windows:** `CrmAvailability.Decide` and `CrmSession` (presence fixed at sign-in, an `Ended` state, writes disabled while
  the API is not answering); `CrmPermissions`; `CrmRefreshSetting` (`ForkCrmRefreshSeconds`, 60 s, 15 to 3600, and `ForkCrmPollActiveMinutes`,
  10, 1 to 120: no poll while the user is idle); `CrmRefreshState` (the badge, failures logged once); `CommFormat` (numbers, stages, reasons,
  outcomes, durations, the practice's time zone); `CommContactEdit` (the card's checks and the update); `CommTimelineRows` and
  `CommTimelineMerge` (entries keyed by `Kind` and `Resource`, replaced on refresh, paged by `Offset`); `CommInboxRows` (with `SeenAt` from
  the server's clock); `CommAudio` and `CommSoundPlayer` (type and size checks; the player behind `ICommSoundOutput`).
- **Settings:** the two preference rows are fork-owned rows of `preference`, named with the `Fork` prefix (crm.md 11.5); no migration.

## Tests

- `tests/OpenPmsApiTests` (`[assembly: DoNotParallelize]`): the fake API's communication part (`FakeCommApi`, served by `FakeApiServer`
  when a test sets its `Comm`; synthetic contacts with 555-01xx numbers) and `CommClientTests`: availability (no address, no permission, a
  part off, an operation missing, the API down and back, presence kept once available, an ended session), a call refused after a user
  switch, list and search, create, update (only changed fields, cleared as `null`, the window's own `ETag`, `412`, none without an `ETag`),
  classify (Lost's reason; the no-caller-ID contact), merge, the timeline's paging and refresh, notes (revisions, `412`, another user's
  note), make patient (`duplicates_changed`, `EmailLeftOut`), link and unlink, the inbox (Handled's `SeenAt` with the clocks apart, Not a
  fit, Reopen, put in inbox, the count, `403`), recordings and voicemail (the permission, `404`, another media type), and the log.
- `CommLogicTests`: the card's checks, the update's JSON, availability, the settings and the activity gate, the badge, permissions, the
  audio checks and the player, the words people read, the timeline's rows, the `403` text.

## Not done here

- **The windows and the module** (crm.md 11.2): `CtrlCrm` and its WinForms host, the contact window, the patient matches, the patient's
  Communication window, the small dialogs and Setup > CRM; `EnumModuleType.Crm` and the main window's code paths (11.1); the module bar's
  slot for a hidden button; the toolbar's Inbox; `CrmHost` (the sign-in generation, the activity-gated poll).
- **Playback through NAudio** (11.4): the package is to be declared in `Directory.Packages.props` with its lock files; the program's
  `ICommSoundOutput` on NAudio's wave-out device.
- **The gallery at 100% and 150%, the layout audits, and the how-to guide with its screenshots.**
- The design's questions for the owner and for the API's session are in crm.md, sections 11.5 and 11.8.
