# Port note: HQPERMS (Open Dental HQ permissions reserved and refused)

Why: the roadmap's "Remove security by obscurity" table, item 9 (owner, 2026-11-28: "General security rule: remove security by obscurity"):
"Marked reserved and refused, the enum values kept (they are in the schema)". Design: [specs/reserved-hq-permissions.md](../specs/reserved-hq-permissions.md).

## What changes

1. **Reserved** (`OpenPmsDentalBusiness/TableTypes/GroupPermission.cs`): `[IsODHQ]` and a "Reserved (HQPERMS)" summary on `EhrKeyAdd` (50),
   `CommlogPersistent` (166), `VerifyPhoneOwnership` (167), `SalesTaxAdjEdit` (168), `HeadmasterSetup` (172), `FAQEdit` (176),
   `TextingAccountEdit` (240), `PreferenceEditBroadcastMonitor` (244), `CloudCustomerEdit` (250), `ChanSpy` (251) and `AiChatSession` (254).
   With the six reserved before (`FeatureRequestEdit`, `SendAlertsFromHQ`, `TextAllEmployees`, `PhoneExtension`, `LogScraperHQ`,
   `AdvancedTextingAccountEdit`), 17 values. Numbers, names and descriptions are unchanged.
2. **Refused** (`GroupPermissions`): `IsReserved` reads a frozen set built once from the attributes (it runs on every check);
   `HasPermission` (both overloads) returns false for a reserved value; `Insert` and `GiveUserGroupPermissionAll` throw
   `RESERVED_GRANT_MESSAGE` ("This permission is reserved and cannot be granted in Open PMS - Dental.") with the description.
   `UserGroups.GetForPermission` returns no group for one. `Security.IsAuthorized` refuses one first, with `RESERVED_CHECK_MESSAGE`
   ("This permission is reserved: Open PMS - Dental does not use it.").
3. **Security window** (`UserControlSecurityTree`): Set All already skipped `IsReserved` values (now 17, so it no longer grants the 11);
   Set None skips them too, so their rows are never deleted. The tree has no node for any of them (unchanged).
4. **Adoption** (`tools/AdoptionValidation/MigrationPreview.cs`): a line counts the stored grants of reserved permissions
   (`GetReservedGrantsLine`, `ToReservedGrants`; 272 on a database from before 25.4 counts as `PhoneExtension`); the adoption runbook lists
   it. No fork migration step, no schema or row change; adopt's row check is unchanged (the rows stay identical).
5. **Not reserved:** `EditReadOnlyTasks` (227), which guards task editing in every office (`Tasks.IsAuthorizedOrOwner`): the owner chose
   on 2026-11-29 to show it ("Show it under Tasks"): it is in the security tree under Tasks, right after Task Edit, and in the audit
   trail filter; rights unchanged. `ApiAccountEdit` (234) belongs to the OpenPMS API's work.

## Tests

- `tests/RegistryTests/PermissionTests.cs`: `HqPermissions_AreReserved_WithTheirNumbers` (exactly the 17, their numbers, no audit trail
  entry, descriptions kept; `EditReadOnlyTasks`, `ApiAccountEdit` and `SecurityAdmin` not reserved), `HasPermission_IgnoresTheRowsOfReservedPermissions`,
  `Grants_AndChecks_OfReservedPermissions_AreRefused` (source order of the refusals in `Insert`, `GiveUserGroupPermissionAll`,
  `GetForPermission` and `IsAuthorized`; the messages say Open PMS), `SecurityTree_SetNoneKeepsReservedRows`; the tree test loses its
  `FeatureRequestEdit` exception (the tree has no node for it).
- `tools/AdoptionValidation/AdoptionValidation.Tests/RunbookToolsTests.cs`: `MigrationPreview_ReservedGrantsLineCountsTheHqPermissions`.
- Ported: `tests/EhrTests/Support/ScratchDb.MakeUser` writes a reserved grant (`EhrKeyAdd`) through the CRUD, as Open Dental would have,
  since `GroupPermissions.Insert` refuses it; the EHR tests keep their meaning.

## Review

One read-only reviewer. Applied: the port note, the docs index and the owner question; the 25.3 `PhoneExtension` number in the preview's
count; the API permissions' spec (`ChanSpy` was the API's stand-in for recordings); messages without Open Dental's name and with the
description; `GiveUserGroupPermissionAll` refuses too, and the design names the copy paths (`InsertNoCache`, `Sync`) that keep existing
rows; `GetForPermission` returns no group; the design says Set None also keeps rows earlier Set All runs gave; the unused
`GetReservedGrants` removed.

## Open question for the owner

- **Edit Read Only Tasks** (also in [decisions/owner-questions.md](../decisions/owner-questions.md), "Security by obscurity"): show it in
  the security tree (under Tasks), or reserve it too? The conservative choice taken: unchanged.

## Build and gate

- Inner loop: lane builds of `OpenPmsDental`, `RegistryTests`, `EhrTests`, `NoHqTests` and `AdoptionValidation.Tests`;
  targeted `RegistryTests` 49/49, `EhrTests` 328/330 (2 skipped), `NoHqTests` 140/140 (it caught the first wording of the messages,
  which named Open Dental).
- Gate (both packages, HQPERMS on top of BCBSGA-CUT): a full lane build of `OpenDental.Local.slnf`, 0 errors; then
  `tools/run-tests.ps1 -Mode Core -Platform x64 -RequireBuildOutput -Include ForkMigrationTests,AdoptionValidation.Tests`:
  127 assemblies, 11662 tests, 11544 passed, 0 failed, 118 skipped (among them BINBTests 100/107, RegistryTests 49/49, EhrTests
  328/330, NoHqTests 140/140, ForkMigrationTests 70/72, AdoptionValidation.Tests 71/71, UnitTests 1728/1731, UiRefreshTests 412/439).
- No gallery: neither package changes a window's layout (BCBSGA-CUT adds a message box; the security tree never showed the reserved
  permissions).
