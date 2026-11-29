# Open Dental HQ permissions: reserved and refused

The roadmap's "Remove security by obscurity" table, item 9 (owner, 2026-11-28: "General security rule: remove security by obscurity"):
the permissions Open Dental used only at its own headquarters are hidden from the Security window, yet still granted and checked like any
other. To do: "Marked reserved and refused, the enum values kept (they are in the schema)". Package **HQPERMS**.

## What the program does today

`EnumPermType` keeps every Open Dental value, because `grouppermission.PermType` and `securitylog.PermType` store the numbers. Two kinds
of HQ value exist:

- **Already reserved** (`[IsODHQ]`, so `GroupPermissions.IsReserved` is true): `FeatureRequestEdit` (177), `SendAlertsFromHQ` (268),
  `TextAllEmployees` (269), `PhoneExtension` (274), `LogScraperHQ` (276), `AdvancedTextingAccountEdit` (277). The security tree does not show
  them, Set All skips them, the audit trail filter leaves them out, and the fork seed steps never grant them (`Seed25_3`, `Seed26_1`).
- **Hidden only**: the other values of the "only used at OD HQ" list in `GroupPermissions.HasAuditTrail`, which Open Dental showed only at
  HQ (its tree's "HQ Only" node, under `PrefC.IsODHQ`): `EhrKeyAdd` (50), `CommlogPersistent` (166), `VerifyPhoneOwnership` (167),
  `SalesTaxAdjEdit` (168), `HeadmasterSetup` (172), `FAQEdit` (176), `TextingAccountEdit` (240), `PreferenceEditBroadcastMonitor` (244),
  `CloudCustomerEdit` (250), `ChanSpy` (251), `AiChatSession` (254), and `EditReadOnlyTasks` (227). The tree does not show them, but
  **Set All grants all of them except `EhrKeyAdd`**, so every administrator group holds invisible grants, and `Security.IsAuthorized` answers
  for them like for any permission.

What the hidden ones guard in this program:

| Value | Checked by | Effect today |
|---|---|---|
| `SalesTaxAdjEdit` | `FormAdjust`, `FormProcEdit` | Only behind `AvaTax.IsEnabled()`, which is always false here (AvaTax was HQ's own billing): guards nothing |
| `EditReadOnlyTasks` | `Tasks.IsAuthorizedOrOwner` (`FormTaskEdit`, `UserControlTasks`) | **Guards something in every office:** a user who holds it may change the read-only box of, send, and edit other users' tasks |
| the other ten | nothing | Nothing |

## The change

**Reserved:** the eleven hidden values that guard nothing (`EhrKeyAdd`, `CommlogPersistent`, `VerifyPhoneOwnership`, `SalesTaxAdjEdit`,
`HeadmasterSetup`, `FAQEdit`, `TextingAccountEdit`, `PreferenceEditBroadcastMonitor`, `CloudCustomerEdit`, `ChanSpy`, `AiChatSession`)
get `[IsODHQ]` and a summary that says "Reserved". With the six already reserved, **17 values** are reserved and refused.

**`EditReadOnlyTasks` is not reserved in this package** (a conservative choice, an open question for the owner): the roadmap's premise
"none guards anything today" does not hold for it, and refusing it would take from every administrator group that ran Set All the right to
edit and send other users' tasks, which the rule "Nothing is cut" forbids without the owner's word. It stays as today (hidden, granted by
Set All, checked). The owner chose on 2026-11-29: "Show it under Tasks": a follow-up shows it in the security tree under Tasks, right
after Task Edit, and in the audit trail filter; nobody's rights change. The roadmap's "`ChanSpy` and 17 more" counts it; this package
reserves 17 of the 18 and shows the 18th.

`ApiAccountEdit` (234), in Open Dental's "HQ Only" node too, is not on the audit trail's HQ list and belongs to the OpenPMS API's work;
it is out of scope.

**What "reserved and refused" means**, for every value `IsReserved` is true for (the 17 and any later `[IsODHQ]` value):

- **Cannot be granted:** the security tree does not show it (already so; the tree has no node for any of them); Set All skips it (already
  so through `IsReserved`); `GroupPermissions.Insert`, the path of every new grant, and `GiveUserGroupPermissionAll` (Set All's all-items
  grant) refuse it with "This permission is reserved and cannot be granted in Open PMS - Dental." and its description. Two paths copy rows
  that already exist and are left as they are: `InsertNoCache` (the Central Manager's sync of a central database's rows) and `Sync` (the
  report, dashboard, adjustment type and Central security windows, which save the rows they loaded); a copied reserved row is ignored like
  the original.
- **An existing row is ignored, never deleted:** rows Open Dental wrote (an adopted database; the new database's own seed has one,
  `FeatureRequestEdit` for group 1) stay in `grouppermission`, unchanged. Set None no longer deletes them (it skips reserved values, as it
  skips `EhrKeyAdd`). Deleting a user group still deletes its rows, as for every permission. Set None keeps also the rows that earlier
  Set All runs of this program gave (it granted 11 of the 17 until now); no window removes them, and they are ignored. Should a value ever
  be un-reserved, those groups would hold it again: such a change must decide about these rows.
- **Every check is refused:** `GroupPermissions.HasPermission` (both overloads) returns false for a reserved value, whatever the rows say,
  and `UserGroups.GetForPermission` (with `Userods.GetUsersByPermission`) returns no group; `Security.IsAuthorized` refuses it first, before
  the eServices check, and says "This permission is reserved: Open PMS - Dental does not use it." instead of telling the user to ask a
  Security Admin for it. The messages name no other product (CLAUDE.md, the "Open PMS" wording).
- **Reported:** `AdoptionValidation migration-preview` lists the reserved grants it finds ("grouppermission: N grant(s) of reserved Open
  Dental HQ permissions, kept as they are and ignored by the program ...: ChanSpy (251) x 2, ..."), so the rehearsal shows them. On a
  database from before 25.4, 272 is Open Dental 25.3's `PhoneExtension` (which `Seed26_1` moves to 274), not 25.4's `BlockoutAdd`, and is
  counted as `PhoneExtension`.
- The audit trail filter keeps leaving them out (`HasAuditTrail` already returns false for all of them), and security log entries with
  such a `PermType` still show with their names.

`IsReserved` reads the attribute once: a frozen set of the reserved values, built on first use (no mutable static state), because
`HasPermission` runs on every permission check.

## Adoption and rehearsal

- No fork migration step and no schema change: rows and enum numbers stay. The adopted copy's `grouppermission` stays identical row by
  row (adopt's row check, unchanged).
- The seed steps that grant new permissions (`Seed25_3`, `Seed26_1`, the API permission step 2026112801) already skip reserved values;
  none copies from a newly reserved one (the API step's spec chose not to copy from `ChanSpy`).
- `tools/AdoptionValidation`'s migration-preview gains the report line above; `AdoptionValidation.Tests` covers the line
  (`RunbookToolsTests`); the rehearsal's own runs print it.

## Tests

`tests/RegistryTests/PermissionTests.cs` (no database):

- the 17 values are reserved (exactly these), keep their numbers and descriptions, and have no audit trail entry; `EditReadOnlyTasks`, `ApiAccountEdit`,
  `SecurityAdmin` and the four API permissions are not reserved;
- `HasPermission` returns false for a reserved value with a zero-FKey row in the list passed in, and true for a normal one;
- the tree places no reserved value (the `FeatureRequestEdit` exception in today's test goes: the tree has no node for it); Set All and
  Set None skip reserved values; `GroupPermissions.Insert` refuses one (source check: the refusal precedes the insert);
- `Security.IsAuthorized` refuses a reserved value before the rows are read, with the message.

`AdoptionValidation.Tests`: migration-preview's reserved-grants line, with none and with two kinds, and the counting of the stored rows
(272 before and after 25.4).

Ported: `tests/EhrTests` `ScratchDb.MakeUser` grants its users `EhrKeyAdd` among other non-Setup permissions (to show they are not
Setup). It now writes such a reserved row through the CRUD, as Open Dental would have, instead of `GroupPermissions.Insert`, which refuses
it; the tests keep their meaning (a stored `EhrKeyAdd` row is not Setup either).

## Docs

Port note [port-notes/HQPERMS.md](../port-notes/HQPERMS.md); the roadmap's item 9 marked done (with `EditReadOnlyTasks` as the owner's
question) and a "Done in the next version" entry; the release notes; the adoption runbook's migration-preview lines; the open question in
[decisions/owner-questions.md](../decisions/owner-questions.md) ("Security by obscurity"); the API permissions' spec, where `ChanSpy`
was the API's stand-in for recordings ([openpms-api-permissions.md](openpms-api-permissions.md)).
