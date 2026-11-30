# Port note: API-PIN2 (the specification pin before CRM-1b)

Why: the owner's answer of 2026-11-29 to CRM-1b's question 8 ("All as recommended", [crm.md](../specs/crm.md) 12.15): the specification pin
moves first, in a package of its own, so CRM-1b starts from the practice's lead sources, the Reached, Booked and source filters, the source
sort, the inbox's wait colours and the calls going on now. Design: [openpms-api-mode.md](../specs/openpms-api-mode.md) section 3.12,
reviewed once (three answers, applied there).

## What it does

- **The pin moved** from `2ef99f91` to the specification's `main` at `229bce5dfc0777f5571e65fd0987405e4536c676` (2026-11-29, still
  `1.0.0-draft`, bundle SHA-256 `40a1448b...`, in `tools/api-client/spec-pin.txt`): the first commit with `CommSettings.InboxAmberMinutes`
  and `InboxRedMinutes`. `ApiModels.g.cs` was regenerated from GitHub by the pinned commit and its hash (`python -P
  tools/api-client/generate_api_client.py`, then `--check`): 80 operations, 101 types, 3 settings field tables.
- **What changed between the two commits** for the operations the program calls (both bundles generated and compared, every parameter and
  schema they reach): no field renamed, removed, retyped or newly required; new optional fields, parameters and enum values only. The
  program's own code broke in five places, all handled (3.12): CRM-1's guessed `Source` (the contact's `ReferralSource`, with
  `IsReferralSourceListed`; the filter `ReferralSource`); the lead source checked on update (`400 validation_failed` with a field error);
  `updateCommNote`'s permission (`403 not_author`, already worded by `CommClient`); `403 client_unregistered` and `403 service_account` at
  sign-in; the required members of `Contacted` and `Booking`.
- **Operations added** to `tools/api-client/operations.txt` for CRM-1b: `getCommSettings`, `updateCommSettings` (with
  `ApiSchemaFields.CommSettings`: `InboxClosedDays` 1 to 60, `InboxAmberMinutes` 1 to 1440 (15), `InboxRedMinutes` 2 to 10080 (60),
  `ExcludedUserNames`, `LeadSources`, `DateTimeModified`), `listCommLiveCalls`, `assignCommCallNumber`. Not added: `countCommContactSources`
  (reports, a later package).
- **The code:**
  - `CommExtras` reads the generated `Contacted`, `Booking`, list item `ETag` and `ContactName`; `GetSource` is replaced by
    `GetFilterSource` (the contact's `ReferralSource` when the server says whether it is listed); the hand-written `[JsonExtensionData]`
    partial declarations of `CommContact`, `CommCall` and `CommVoicemail` are gone.
  - `CommClient`: `CommContactQuery.ReferralSource` (null not sent, `""` sent empty for the contacts with none), `Contacted`, `Booking`, and
    `Sort` `Source`; `GetSettings` and `UpdateSettings` (the `ETag` under `/comm/settings`; a new body of the changed fields only, never
    `DateTimeModified`; `412` worded for the setting; `400` and `422 red_not_after_amber` with their field errors), `ListLiveCalls`,
    `AssignCallNumber` (with its `Idempotency-Key`).
  - `CtrlCrm`: the source filter appears when the server's contacts carry `IsReferralSourceListed`, offers the sources seen (compared
    without regard to case) and sends `ReferralSource`; the Source column is the contact's `ReferralSource` as before. No layout change.
  - `ApiTls.CodeClientUnregistered` and `IsCertificateNotRegistered` (DataConnectionBase): `client_unregistered` gets the registration
    words in the connection settings tool's Test, `ApiTransport.GetForbiddenMessage` and `CommClient.UpdateNote`;
    `ApiTransport.CodeServiceAccount` and `MessageServiceAccount` for `service_account`.
  - The program never sends `LogSignIn`; the API now writes a log-off only for a session it logged on, so the sign-out's doubled log-off of
    3.5 is gone.
  - API-1 (front desk) and API-2 (workflow): unchanged; none of their operations changed in shape.
- **Not in this package:** editing the communication settings (lead sources, the users left out, the thresholds): Setup > OpenPMS API >
  Practice settings, its Communication section, built by CRM-1b (crm.md 12.15, answer 5). The program keeps no copy of the thresholds.

## Tests

- `tests/OpenPmsApiTests`: `FakeCommApi` serves the new fields (the facts, `IsReferralSourceListed`, list items' `ETag`, `ContactName`),
  the three filters and the source sort, the lead source check, `not_author`, `getCommSettings` and `updateCommSettings` (`ETag`, `If-Match`,
  `412`, `400` for a value out of range or a bad lead source list, `422 red_not_after_amber`; Setup), `listCommLiveCalls` (live, stale,
  off) and `assignCommCallNumber` (a practice line refused, `422`).
- New: `CommClientTests` `ListContacts_FactsSourceAndItemETag_FiltersSentAndApplied`, `UpdateContact_SourceNotOnTheList_RefusedWithTheFieldsReason`,
  `Settings_ReadAndSavedWithTheirETag_OnlyTheFieldsChanged_412_422_400` (both field errors of an out-of-range save carried),
  `Settings_SavedOnlyWithSetup`, `LiveCalls_Live_Stale_Off`, `AssignCallNumber_MovesTheCall_PracticeLineRefused`; `ApiTransportTests`
  `ClientUnregistered_And_ServiceAccount_HaveTheirWords`, `SessionRequest_NeverAsksTheServerToLogTheSignIn`; `ConnectionTestTests`
  (`client_unregistered`); `CommLogicTests.Extras_ReadWhenTheServerSendsThem` on the typed fields, with `Contacted` missing a required
  member refused and a contact of the older specification read without the columns.
- **The CRM gallery before and after:** `CrmWindowGallery` sets the typed fields instead of `ExtraMembers`. Its 19 states at 100% and 150%
  (38 pictures) were drawn from `origin/main` and from this package and compared: all 38 are byte for byte the same, so no approval changes.
- `element_inventory.py --check` and `colour_literals.py --check` pass. The gate: a full build of `OpenDental.Local.slnf` (Debug, x64) and
  `tools\run-tests.ps1 -Mode Core -Platform x64 -RequireBuildOutput`, counts below.

## Results

- Full build of `OpenDental.Local.slnf` (Debug, x64): 0 errors.
- `tools\run-tests.ps1 -Mode Targeted -Include OpenPmsApiTests,NoHqTests`: OpenPmsApiTests 145 (139 passed, 6 skipped: the opt-in galleries
  and pictures), NoHqTests 143 passed.
- `tools\run-tests.ps1 -Mode Core -Platform x64 -RequireBuildOutput` (2026-11-29): 128 assemblies, 11,778 tests, 11,638 passed, 139
  skipped, 1 failed: `M2MISCTests.Cancel_RunParallelPool_StartsNoFurtherAction_NoWriteAfterTheCancel_ParentStops` (a progress window's
  cancel timing, nothing this package touches), which passed when M2MISCTests ran again at once (98 of 98).
