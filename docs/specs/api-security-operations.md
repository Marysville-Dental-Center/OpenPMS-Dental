# Users, permissions, providers, clinics, the security log (M-K): the operations that are missing

To be specified in the API's specification and built by the service. The design: [api-security-practice.md](api-security-practice.md) (read against the specification ddf94331e and the service 3fd7900fc). 29 operations are missing, 5 specified ones are to be
served as well. The area is switched on last and whole, with the feature `SecurityArea`.

All of them but `applyCentralSecurity` are in the specification: users, user groups, their permissions and own settings (1 to 10, and those served as specified beside them) since `ed55d3b`, the rest since `07fadf5` (2026-12-25). The
specification holds where it differs from the text below:

- `getUserodWhole` needs `SecurityAdmin`. `AddNewUser` alone makes a user of the default group only while that group has no `SecurityAdmin` (`default_group_admin`), and the server sets `IsPasswordResetRequired`.
- `saveUserod`: an empty `ClinicNums` does not end a restriction; `ClinicIsRestricted` false does. Hidden clinics that are missing stay, and `KeptClinicNums` names them. An eRx ID is taken away by a blank one.
  `acts_for_client` has the names in `Clients`.
- Users and groups of the Central Manager: `central_user`, `central_group` for what its tool sets.
- `setUserodPasswordHash`: also `password_is_user_name`, and `passwords_kept_elsewhere` where eClinicalWorks keeps the passwords.
- `setUserOdPrefs`: null deletes, an empty text is stored; for `ClinicLast`, `Dashboard` and `DynamicChartLayout` the `Fkey` is the value, so a change is two items of one request.
- `setItemPermissions`: a group at fault is in `errors`, `Groups[i]`. `DashboardWidget` needs `SecurityAdmin`; `Setup` alone allows one group a request a dashboard that no group has yet, and takes away the rows of one that is
  gone. `IsAll` is only what the request says.
- `setDentalSchoolUserGroup`: with `IsDryRun` how many users would move and what would be refused. A group with `SecurityAdmin` is refused, `school_group_admin`, also without `MoveUsers`, and by `savePreferences`.
- A group of the Central Manager is given to a user in its tool only (`central_group`); `copyUserod` leaves it out.

## For all of them

- **One lock, `security`**, held from the first check to the last write by every operation that writes `userod`, `usergroup`, `usergroupattach`, `grouppermission` or `forkgrouppermission`, the served row operations of `/grouppermissions` too. The mechanism of the families' lock: a wait of a few seconds, then 409 `record_busy`; never taken together with a family's lock.
- **"Another administrator":** a user with `IsHidden` 0, not the one being changed, in a group (`usergroupattach`) with a `grouppermission` row of `SecurityAdmin`.
- **Order:** every check before the first write, under the lock; writes that add, then writes that change, then writes that remove; then the log line, signals, events. The tables are MyISAM: the same request sent again finishes one that stopped.
- **Permissions** are read at each request. A refusal has the program's words, below in quotation marks, in `detail`, and a code. `not_granted` 403 as everywhere.
- **`Whole` and `Save`** as in docs/style.md: `If-Match` on every change; 412 when somebody else changed it. A member left out stays as it is.
- **Questions** are 409 `confirm_required` with `Reason`; the same request with it in `Confirm` goes on. `Confirm` may be in the first request.
- **`PasswordHash`:** write only. The salted hash of a new Open PMS password, in exactly the form in which the program stores one. Any other form: 422 `invalid_hash`; blank: 422 "Password may not be blank." Never answered, logged, in an event, in an error, or kept for a replay. A field `Password` anywhere is refused, as in `createAuthSession`. With `PasswordsMustBeStrong` on, `IsStrong` must be true (422 `password_not_strong`).
- **Events** carry the record's number only.

## Users

### 1. `getUserodWhole` — GET /userods/{UserNum}/Whole
Permission: `SecurityAdmin` or `AddNewUser`. The `Userod` with `UserGroupNums`, `ClinicNums`, `LogOffAfterMinutes`, `ErxUserIds` `[{ClinicNum, ValueString}]`, `AlertCategoryNums`, `AlertClinicNums`; `HasPassword`, `HasBadge` in place of what is never answered. One ETag for all.

### 2. `saveUserod` — POST /userods/Save
Permission: `SecurityAdmin`; with `AddNewUser` alone only a new user in exactly the group of `DefaultUserGroup`: 403 `default_group_only` "This user must be assigned to the default user group."
Body: `UserNum` (null: new), `UserName`, `EmployeeNum`, `ClinicNum`, `ProvNum`, `IsHidden`, `DomainUser`, `IsPasswordResetRequired`, `UserGroupNums`, `ClinicNums` (`[]`: not restricted), `LogOffAfterMinutes` (null: none), `ErxUserIds`, `AlertCategoryNums`, `AlertClinicNums`, `BadgeId` (write only, null clears), `PasswordHash`, `IsStrong`, `Confirm`.
Checks, in this order:
1. new: `PasswordHash` is there: 422; `UserName`: 400 "Please enter a username."; new: "User Name cannot end with white space."
2. clinics on, `ClinicNum` left out for a new user: "This user does not have a User Default Clinic set.  Please choose one to continue."
3. `UserGroupNums` empty: "Users must have at least one user group associated. Please select a user group to continue."
4. `LogOffAfterMinutes` below 0: "Invalid 'Automatic logoff time in minutes'." and "Must be blank, 0, or a positive integer."
5. `ClinicNums` not empty and `ClinicNum` not among them: "User cannot have a default clinic that they are not restricted to."
6. new, hidden, in a group with `SecurityAdmin`: 409 `admin_hidden` "Admins cannot be hidden."
7. not hidden, the name taken, hidden users too, by the column's collation: 409 `user_name_in_use` "UserName already in use by CEMT member." for one of the Central Manager's, else "UserName already in use."
8. a change after which none of the user's groups has `SecurityAdmin`, and there is no other administrator: 409 `last_admin` "At least one user must have Security Admin permission."
9. hidden, not the Central Manager's, in a group with `SecurityAdmin`: 409 `admin_hidden`.
10. `BadgeId`, trimmed of blanks and leading zeros, the same as another shown user's: 409 `badge_in_use`. A number of zeros only is none.
11. Questions: `erx_ids_in_use` (another user has one of `ErxUserIds`; `references` name them); `acts_for_client` (hiding a user that is the `UserNum` of an active `AuthClient`; `references` have the clients' names; goes on with it in `Confirm`).
Writes, new: `userod` whole, `usergroupattach`, `userclinic`. Change: groups and clinics added; `userod`, only what was sent, `ClinicIsRestricted` from `ClinicNums`; groups and clinics removed. Then the former provider's `IsInstructor` 0 when the user's `ProvNum` changed; other users' eRx ids taken; `userodpref` (LogOffTimerOverride 20, Program 11); `alertsub` as `replaceAlertSubs`. Hidden: the user's sessions end.
Log: `AddNewUser` "New user '<UserName>' added". `SecurityAdmin`: "User <UserName> added to User group(s): <a, b> by: <user>"; "User <UserName> removed from User group(s): <a, b> by: <user>"; "User '<UserName>' hidden" or "shown"; "Password changed for user '<UserName>'" for a change with `PasswordHash`; "DoseSpot ID <id> removed from user <UserName>" for each with a line break, then "The DoseSpot ID(s) have been added to <UserName>."
Signals: Security 19; UserClinics 67, UserOdPrefs 100, Providers 22 as changed. Events: `userod.created`, `userod.updated`, `usergroupattach.*`, `userclinic.*`, `userodpref.*`, `alertsub.*`.
Answers: `UserNum` and the new ETag.

### 3. `copyUserod` — POST /userods/{UserNum}/Copy
Permission: `SecurityAdmin`. Body: `UserName`, `PasswordHash`, `IsStrong`, `IsPasswordResetRequired`. Copies `ClinicIsRestricted`, `ClinicNum`, groups, clinics, alert subscriptions; nothing else. Checks 1 and 7 of `saveUserod` (the program tries the next name).
Log `SecurityAdmin`: "User '<new>' copied from '<old>'". Signals 19, 67. Answers `UserNum`.

### 4. `setUserodPasswordHash` — POST /userods/{UserNum}/SetPasswordHash
Permission: `Reason` `Own` or `Upgrade`: the caller's own user, no other permission; `Admin`: `SecurityAdmin`. Body: `PasswordHash`, `IsStrong`, `Reason`, `IsPasswordResetRequired` (with `Admin` only; `Own` clears it).
`Upgrade` (owner, 2026-12-24) renews the stored form of an unchanged password after a good sign-in: a session as with `Own`, and only a client with `AuthenticatesUsers`. The `UPDATE` itself checks that the stored value still has an older form, so a password that an administrator sets at that moment is never replaced: then 204 without a write. A hash of an older form is 422 `invalid_hash`. `IsPasswordResetRequired` and the user's other sessions stay; nothing is refused for a weak password, which is as strong as it was. Log `SecurityAdmin`: "Stored password of <UserName> renewed in the current form at sign-in." The program sends it in the background: signing in never waits for it, nor fails with it.
Refusals: another's user with `Own` 403 `not_own_user`; `Own` in a session opened more than 10 minutes ago, or by anything but `Password`, `Directory` or `OperatingSystem`, or without a stored `AuthMethod`: 403 `sign_in_again` (a refreshed token does not make a session fresh); a user of the Central Manager 409 `central_user` "Use the CEMT tool to change your password."; a user in no group 409 `no_group` "The current user must be in at least one user group."; hidden users may be set by an administrator.
Writes: one `UPDATE` of `Password`, `PasswordIsStrong`, `IsPasswordResetRequired`. The user's other sessions end (with `Own` not this one). Log `SecurityAdmin`: "Password changed for user '<UserName>'". Signal 19. Answer 204.

### 5. `setUserodInboxes` — POST /userods/SetInboxes
Permission: `Setup`. Body: `Items` `[{UserNum, TaskListInBox, TaskListInBoxOld}]`, at most 1000. 409 `changed_elsewhere` naming the users whose inbox is not the old one, nothing written. `TaskListInBox` null: none; a list that does not exist or is archived: 400. Writes one column a user, only where it differs. Signal 19.

### 6. `createProviderUsers` — POST /userods/CreateForProviders
Permission: `SecurityAdmin`. Body: `UserGroupNums` (at least one: "Please select at least one User Group first."), `Items` `[{ProvNum, PasswordHash, IsStrong}]`, at most 200. A provider with a user: 409 `provider_has_user` "Not allowed to create users on providers which already have users."
Name: the last name and the first letter of the first name; while taken (hidden users too) one more letter of it; then `x` added until it is free. `IsPasswordResetRequired` 1.
Writes: one user after another, each with its groups. Log `AddNewUser` a line each. Signals 19, 22. Answers `Items` `[{ProvNum, UserNum, UserName}]`; the same request sent again answers those it made and makes the rest.

### 7. `setDentalSchoolUserGroup` — POST /usergroups/SetDentalSchool
Permission: `Setup` and `SecurityAdmin`, both. Body: `IsInstructor`, `UserGroupNum`, `MoveUsers`. Students: users whose provider has a `SchoolClassNum` and is no instructor; instructors: whose provider is one.
With `MoveUsers` their memberships become this one group. When the group has no `SecurityAdmin` and nobody else would be an administrator: 409 `last_admin` "Cannot move students to the new user group because it would leave no users with the SecurityAdmin permission.  Give the SecurityAdmin permission to at least one user that is in another group or is not flagged as a student." (instructors: "move instructors", "as an instructor").
Writes: each user added to the group, then taken out of the others; then `SecurityGroupForStudents` or `SecurityGroupForInstructors`, by the rules of `savePreferences` with its line. Log: the membership lines of `saveUserod` for each user. Signals 19, 5. Answers how many moved. A read of how many it would move: `Count` with `IsDryRun`.

### Served as specified
- **`unlockUserod`**: `FailedAttempts` 0, `DateTFail` none, nothing else. Log `SecurityAdmin` "User '<UserName>' unlocked". Signal 19.
- **`setUserodBadgeId`**: check 10 above. Log `BadgeIdEdit` "The BadgeId for <UserName> was edited." Signal 19.

## Groups and grants

### 8. `setUserGroupPermissions` — POST /usergroups/{UserGroupNum}/Permissions
Permission: `SecurityAdmin`. `If-Match`: an ETag over the group's grants, over both tables, which `listGroupPermissions` answers on every page when `UserGroupNum` is its only filter, whatever `Offset` and `Limit`, and which this operation answers too. Body, exactly one of: `Grant` `[{PermType, NewerDate, NewerDays}]`; `Revoke` `[PermType]`; `SetAll` true; `SetNone` true; `DeniedAdjustmentTypes` `[DefNum]` or `AreAllAdjustmentTypesDenied` true.
Rules:
1. A reserved permission: 422 `permission_reserved` "This permission is reserved and cannot be granted in Open PMS - Dental." Its rows are never touched.
2. "Date or days can be set, but not both."; "This type of permission may not have a date or days set."; more than 3000 days: "Days must be less than 3000."
3. `SecurityAdmin` to a group with hidden users: 409 `hidden_users` "The Security Admin permission cannot be given to a user group with hidden users."
4. `SecurityAdmin` taken from the last group with a shown user: 409 `last_admin` "There must always be at least one user in a user group that has the Security Admin permission."
5. `Grant` of `ProcExistingEdit` also grants `ProcCompleteNote`, `ProcCompleteAddAdj`, `ProcCompleteEditMisc`, those the group lacks, with the same date or days; of `FeeSchedEdit` also `AllowFeeEditWhileReceivingClaim`. `Revoke` of one of the three also takes `ProcExistingEdit`. `Revoke` of `AllowFeeEditWhileReceivingClaim` while the group has `FeeSchedEdit`: 409 `needed_by_other` "<its name> cannot be removed from a user who has <name of FeeSchedEdit>. Please remove this permission first."
6. A grant the group has already is changed (its date or days), never a second row; the linked grants it lacks are added then as well, and the dates of those it has stay. A request that changes nothing has no line and no event. For `Reports`, `DashboardWidget` and `AdjustmentTypeDeny`, `FKey` 0 means all: it replaces the group's other rows of the permission, and a row beside it is refused.
7. `SetAll`: every permission the group lacks, without dates, but `SecurityAdmin`, `StartupMultiUserOld`, `StartupSingleUserOld`, `EhrKeyAdd` and the reserved ones; `DashboardWidget` and `Reports`: one row with `FKey` 0; `AdjustmentTypeDeny`: its rows deleted. Dates that are there stay.
8. `SetNone`: the same permissions' rows deleted, and one `AdjustmentTypeDeny` row with `FKey` 0.
9. Denied adjustment types: a row each; all of the category: one row with `FKey` 0.
The table by the number: 10000 and up in `forkgrouppermission`.
Log `SecurityAdmin`, one line for each grant: "Permission '<PermType>' granted to '<group>'", "Permission '<PermType>' revoked from '<group>'"; "All permissions granted to '<group>'", "All permissions revoked from '<group>'"; "Permission 'AdjustmentTypeDeny' changes made for '<group>'". Signal 19. Events `grouppermission.*`. Answers the group's grants and the ETag.
The served row operations: the same rules and the lock; their linked grants as in 5.

### 9. `setItemPermissions` — POST /grouppermissions/SetItems
Permission: `Reports` `SecurityAdmin`; `DashboardWidget` `Setup`. Body: `PermType` (one of the two), `Groups` `[{UserGroupNum, FKeys, IsAll, FKeysOld, IsAllOld}]`. 409 `changed_elsewhere` naming the groups. An item that does not exist: 400. `IsAll`: one row with `FKey` 0.
Log: `Reports`: `SecurityAdmin` "Report permissions have been changed." Signal 19.

### Served as specified
- **`createUserGroup`, `updateUserGroup`, `deleteUserGroup`** (`SecurityAdmin`): `Description` required: 400 "Please enter a description." Delete refused, in this order, 409 `in_use` with the words: "Cannot delete user group that is set as the default user group." (`DefaultUserGroup`); "Must move users to another group first."; "Group is the default group for students and cannot be deleted.  Change the default student group before deleting."; "Group is the default group for instructors and cannot be deleted.  Change the default instructors group before deleting." Delete writes: both grant tables, then the group.
Log `SecurityAdmin`: "User group '<name>' added"; "User group '<name>' renamed from '<old>'" (nothing for the same name); "User group '<name>' deleted". Signal 19.

## A user's own settings

### 10. `setUserOdPrefs` — POST /userodprefs/Set
Permission: the caller's own: none; `UserNum` another's, and `FkeyType` `LogOffTimerOverride` or `Program` for anyone: `SecurityAdmin`. Body: `UserNum` (null: the caller), `Items` `[{FkeyType, Fkey, ClinicNum, ValueString}]`, at most 200; `ValueString` null deletes the row. One row for each user, kind, record and clinic: written if it differs, added if missing.
`ProgramPassword` is written and never answered, here and in the lists. No log. Signal 100 once. Events `userodpref.*`. Called in the background: `Openpms-Background` keeps an idle session idle.

## Providers

### 11. `getProviderWhole` — GET /providers/{ProvNum}/Whole
Permission: as `saveProvider` for that provider. The `Provider` with `StateLicense`, `DEANum`, `StateRxID`, `StateWhereLicensed`; `ProviderClinics`; `ClinicNums`, `IsAllClinics`, `IsNoClinic`; `Idents`; `User` `{UserNum, UserName}` with dental schools. One ETag.

### 12. `saveProvider` — POST /providers/Save
Permission: new `ProviderAdd`, else `ProviderEdit`. With dental schools on (`EasyHideDentalSchools` 0) and a provider who has a user: a student `AdminDentalStudents`, an instructor `AdminDentalInstructors`; a new student `ProviderAdd` and `AdminDentalStudents`, a new instructor `ProviderAdd` and `AdminDentalInstructors`.
Body: `ProvNum` (null: new), the columns, the four licence members, `ProviderClinics` (of the clinics the caller may see, and clinic 0), `ClinicNums` or `IsAllClinics` or `IsNoClinic`, `Idents` whole, `User` `{UserName, PasswordHash, IsStrong}`, `InsertBeforeProvNum` for a new one, whose place it takes, `Confirm`.
Checks, in this order: "Abbreviation not allowed to be blank."; "SSN/TIN not allowed to have dash."; hidden: "Not allowed to hide practice default provider." (`PracticeDefaultProv`), "Not allowed to hide a clinic default provider." (`clinic.DefaultProv`), questions `default_billing_provider` "You are about to hide the default ins billing provider. Continue?" and `clinic_billing_provider` "You are about to hide a clinic ins billing provider. Continue?", 409 `in_use` "Not allowed to hide a Provider associated to an Appointment View." with the views; question `abbr_in_use` (dental schools off) "This abbreviation is already in use by another provider.  Continue anyway?"; CDAnet: "CDA number must be 9 characters long and composed of numbers and letters only.", "Office number must be 4 characters long and composed of numbers and letters only."; `IsNotPerson`: "When the 'Not a Person' box is checked, the provider may not have a First Name or Middle Initial entered."; newly hidden: question `future_schedule` "If there are any future hours on this provider's schedule, they will be removed.  This does not affect scheduled appointments or any other appointments in any way."; a student's or instructor's user: "User Name is not allowed to be blank.", an instructor's "User Name cannot end with white space.", and `saveUserod`'s check 7; "E-claim Billing Prov Override cannot be a person."; "E-claim Billing Prov Override cannot be the same provider." eRx newly turned on is the program's question. A new one with a user: the group of `SecurityGroupForStudents` or `SecurityGroupForInstructors`, else "Security Group for Students must be set from the Dental School Setup window before adding students." (instructors the same).
Clinic links: no row = every clinic, one row with -1 = none. A caller who sees only some clinics changes only those: other links stay, and when "all" is taken away, links to the clinics they do not see are added.
Writes, new: `ItemOrder`+1 on the providers at or after its place, the row, its lists, the user and its group. Change: the row (only what was sent; the four numbers into `provider` and clinic 0's `providerclinic`), its lists, the user's name and hash, and last the schedule after today of one newly hidden, by the appointments' rule.
Log: `ProviderAdd` "Provider: <Abbr> added."; `ProviderEdit`, `FKey` the provider, "Provider: <Abbr> edited."; for the user `saveUserod`'s. Signals: 22; ProviderClinicLink 95, ProviderIdents 45, Security 19 as changed. Events `provider.*`, `providerident.*`, `providercliniclink.*`.

### 13. `reorderProviders` — POST /providers/Reorder
Permission: `ProviderAdd` or `ProviderEdit`; `IsAlphabetized`: `ProviderAlphabetize`. Body: `ProvNums` (every provider, in order; 409 `changed_elsewhere` when they are not all there) or `IsAlphabetized` (shown persons, shown others, hidden ones; each by abbreviation, else by name, as `GetAbbr`). Writes `ItemOrder` from 0 where it differs. Signal 22.

### 14. `setProviderColors` — POST /providers/SetColors
Permission: `AdminDentalStudents`. Body: `ProvNums` (students only: 400), `ProvColor`, `OutlineColor`. One statement. Signal 22.

### 15. `ensureErxUnknownProvider` — POST /providers/EnsureErxUnknown
Used inside the save of a prescription; for the program while the chart's area is not whole. Permission: the prescription save's. Finds the hidden provider `UNK`, `ERX UNKNOWN`, or makes it as NewCrop does. Signal 22 when made. Answers `ProvNum`. A provider by `EcwID` belongs to the HL7 exchange.

## Clinics

### 16. `getClinicWhole` — GET /clinics/{ClinicNum}/Whole
Permission: `ClinicEdit`. The `Clinic` with `MedLabAccountNum`, `SpecialtyDefNums`, `DefaultBillingType`, `IsBenefitToPatient`, `AutoReceiveNoAssign` (null: the practice's). One ETag.

### 17. `saveClinic` — POST /clinics/Save
Permission: `ClinicEdit`. Body: `ClinicNum` (null: new) and the same members.
Checks, in this order: "Description cannot be blank."; "Abbreviation cannot be blank."; `InsBillingProv` a provider that does not exist: "You must select a provider."; not hidden and the abbreviation taken, without case: 409 `abbr_in_use` "Abbreviation already exists."; in the US "Invalid phone", "Invalid fax" (0 or 10 digits); 409 "The MedLab Account Number entered is already in use by another clinic."; hidden: 409 `in_use` "There are <n> patient(s) attached to this clinic. It cannot be hidden until they are removed." and "You may not hide this clinic as the following users are restricted to only this clinic: <names>"; "The Email Alias Override can only contain letters, numbers, period (.), and the at sign (@)."
Writes: the row (a new one last in the order), specialties (`deflink`), the clinic's own `PracticeDefaultBillType`, `InsDefaultAssignBen` (`0` when `IsBenefitToPatient`), `InsAutoReceiveNoAssign` (a row, or none for the practice's), for a new clinic `copyProgramPropertiesToClinics`.
Log `ClinicEdit`: "Clinics". Signals 22; ClinicPrefs 75, Programs as changed. Events `clinic.*`, `clinicpref.*`, `deflink.*`.

### 18. `reorderClinics` — POST /clinics/Reorder
Permission: `ClinicEdit`. Body: `ClinicNums` as the caller sees them; clinics they may not see keep their own place. Writes `ItemOrder` 1, 2, 3 ... where it differs. 409 `alphabetical` while `ClinicListIsAlphabetical`. Signal 22.

### 19. `setClinicPrefs` — POST /clinicprefs/Set
Permission: the key's, from the registry of `savePreferences`; the three of `saveClinic` are refused here (409 `use_other_operation`). Body: `ClinicNum` (above 0, one the caller may see), `Items` `[{PrefName, ValueString, ValueOld}]`; `ValueString` null: the practice's value. Only keys that may have a clinic's value, marked in the registry: 422 `not_by_clinic`: `BillingEmailSubject`, `BillingEmailBodyText`, `BillingEmailType`, `BillingEmailIncludeAutograph`, `BillingDefaultsInvoiceNote`; the billing options' defaults; `SheetsDefaultRx`, `SheetsDefaultChartModule`, `SheetsDefaultTreatmentPlan`. 409 `changed_elsewhere`. Log: as `savePreferences`, with the clinic's abbreviation. Signal 75.

## The log's old entries

### 20. `deleteOldSecurityLogs` — POST /securitylogs/DeleteOld
Permission: `Backup` and `SecurityAdmin`, both; else 403 "Only a user with the permissions Backup and Security Admin can delete Audit Trail entries." Body: `DateTo`. The last date is the database's today less one year and a day: 409 `too_recent` "The Audit Trail's entries of the last 12 months stay. Choose this date or an earlier one: <date>".
A job, followed as `mergePatients` is; one at a time. 100,000 at a time: `securityloghash`, then `securitylog`, by `LogDateTime`. Log `Backup`: "<n> Audit Trail entries up to <date> deleted.", also of a part when it stopped.

## SSH host keys

### 21. `recordSshHostKey` — POST /sshhostkeys/Record
Permission: any signed-in user or service. Body: `Host`, `Port`, `KeyType`, `FingerprintSha256`, as the server showed it. Answers `Outcome`: `Stored` (no row for the server: this is its key), `Known`, `Refused` (another key is stored: recorded in the row's refused columns with the time, the client must not connect). One step under a lock for the server.
Log `SshHostKeys`, `FKey` the row: "SSH host key stored on first use: <host>:<port>, <key>"; "SSH host key refused: <host>:<port> presented <key>, the stored key is <key>", once for each refused key.

### 22. `acceptSshHostKey` — POST /sshhostkeys/{SshHostKeyNum}/Accept
Permission: `SecurityAdmin`, else "Only a user with Security Admin can accept or remove SSH host keys." Body: `RefusedKeyType`, `RefusedFingerprintSha256`, as the user saw them. 404 "This SSH host key was not found. It may have been removed."; 409 `nothing_refused` "No changed key of this server was refused, so there is no key to accept."; 409 `changed_elsewhere` "A connection refused another key of this server since the list was filled. Look at the keys again before you accept one."
Log: "SSH host key accepted: <host>:<port>, <key> (old) replaced by <key> (new)".

### 23. `deleteSshHostKey` — DELETE /sshhostkeys/{SshHostKeyNum}
The same permission and 404. Log: "SSH host key removed: <host>:<port>, <key>. The next connection stores the key the server presents."

## Replication servers

### 24 to 26. `createReplicationServer`, `updateReplicationServer`, `deleteReplicationServer` — /replicationservers
Permission: `ReplicationSetup`; a change of `AtoZpath` alone also `Setup`. The row's columns and `IsUserQueryServer`. Checks: "Please fix server_id."; "Please enter a server_id number greater than zero."; "Please fix range start."; "Please fix range end."; "The end of the range must be at least 999,999 greater than the start of the range."; "The end of the range must be less than or equal to nine quintillion."
`ReplicationUserQueryServer` is set to the server, or to 0 when it was this one, also with the delete. Log `ReplicationSetup` "Replication setup." Signals ReplicationServers 48, Prefs 5 as changed.

### 27. `setReplicationRanges` — POST /replicationservers/SetRanges
Permission: `ReplicationSetup`. No body members. Splits 10,000 to 9,000,000,000,000,000,000 evenly between the servers, in the list's order. None there: 409 "Please add at least one replication server to the list first". Log and signal as above.

## The Central Manager

Not built, and not needed any more: the Central Manager has left the source (2027-01-01, [central-manager-removal.md](central-manager-removal.md)), and a server after 1.0.0 treats its users and groups as all others (no `central_user`, no `central_group`).

### 28. `applyCentralSecurity` — POST /security/ApplyCentral
Caller: a client registered for it (a new mark of `AuthClient`, set by `createAuthClient` and `updateAuthClient` with `SecurityAdmin`), without a user. Body: `SyncCode`; `Lock` `{Date, Days, IncludesAdmin, IsCentral}`; `Groups` `[{UserGroupNumCEMT, Description, Grants}]`, a report's grant by `InternalName`; `Users` `[{UserNumCEMT, UserName, IsHidden, PasswordHash, IsStrong, IsPasswordResetRequired}]`; `Memberships` `[{UserNumCEMT, UserGroupNumCEMT}]`; `ByUserName`.
Checks: `SyncCode` as `CentralManagerSyncCode`: 403 `sync_code`; a name a practice's own user has: 409 `user_name_in_use` "<UserName> already exists in <server>"; what will be there has an administrator: 409 `last_admin`.
Reaches only rows with a Central Manager's number, and leaves a user's inbox, badge and last sign-in. Order: the lock; groups and grants added or changed; users; memberships added; memberships, grants and groups removed.
Log, no user: `SecurityAdmin` "Enterprise Management Tool updated security settings"; "User: <a> added to user group: <b> by CEMT user: <c>", "User: <a> removed from user group: <b> by CEMT user: <c>"; "Enterprise Management Tool synced users." Signals 5, 19.

## Maintenance

### 29. `runSecurityMaintenanceCheck` — POST /security/MaintenanceCheck
As the other areas' (`runClinicalMaintenanceCheck`): permission `Setup`, `Check`, `IsFix`, `IsVerbose`, the program's words, `dbmlog` where the check writes it. Checks: `UserodInvalidClinicNum`, `UserodInvalidRestrictedClinic` (the first shown clinic of the user becomes the default; the restriction is never taken off; a user without a clinic is named), `UserodWithoutPassword` (names only), `GroupPermissionInvalidNewerDays` (below 0: 0; above 3000: 3000), `ProviderMissingFromDB`, `ProviderWithInvalidFeeSched` (the first shown fee schedule), `ClinicNumMissingInvalid`, `PreferencePracticeProv`, `PreferenceInsBillingProv`.

## A command of the server, not an operation

**`restore-admin <UserName>`** (owner, 2026-12-24), for whoever administers the API's server, when no administrator can sign in. It gives the user a new start password, which is shown in the terminal only and in no log, and which must be changed at the first sign-in; and a group with `SecurityAdmin` if no shown user has it. All writes under the lock `security`; a line in the Audit Trail; signal 19. It is never reachable through the API. In the release that moves reads it links a Windows account to the user instead of giving a password ([api-reads.md](api-reads.md#85-the-first-sign-in-and-the-day-of-the-change)).

## In the specification, to change

- Not to be served: `createUserod`, `updateUserod`, `createProvider`, `updateProvider`, `createClinic`, `updateClinic`, `deleteClinic`, `updatePreference`, and the writes of `usergroupattaches`, `userclinics`, `providerclinics`, `providercliniclinks`, `provideridents`, `clinicprefs`, `userodprefs`.
- `Userod`'s description: a new user has a password from the first write (`saveUserod`).
- `UserOdPref`: the kind `ProgramPassword` is never answered, only that there is one.
- `Provider` and `Clinic` get the members of 11 and 16 in their `Whole` only.
- `replicationserver` and `sshhostkey` leave the excluded tables.
- An `AuthClient` that a user is the `UserNum` of: `listAuthClients` can filter by `UserNum`.

## Agreed between the two

The API's session answered on 2026-12-24. It builds this area last.

1. **A fresh sign-in is 10 minutes.** The session's row gets a column with its `AuthMethod`; a session from before has none and gets 403 `sign_in_again`. The program opens a **new** session (`Password`, `Directory` or `OperatingSystem`) right after it has checked the present password, and sends the hash in that one. A refreshed token does not make a session fresh.
2. **The lock `security`** is the mechanism of the families' lock: a wait of a few seconds, then 409 `record_busy`. It is never taken together with a family's lock.
3. **`SecurityArea` is listed by the service's version**, as the other areas' features, not by looking at the database account's rights at run time. The rights come with the same install, before the service starts.
4. **The ETag of a group's grants**, over both tables, comes with every page of `listGroupPermissions` when `UserGroupNum` is the only filter; with no other filter.
