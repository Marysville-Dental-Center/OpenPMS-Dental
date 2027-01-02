# Users, permissions, providers, clinics and the security log onto the OpenPMS API (M-K): inventory and design

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Status: in version 1.0. Inventory and design (2026-12-25). Served then: [5.1](#51-served-used-as-they-are). The whole area but the Central Manager's push is specified (`07fadf5`) and routed in the program
([7.6](#76-as-built-the-first-half), [7.7](#77-as-built-the-second-half), [port note](../port-notes/MA-ROUTE-SECURITY.md)); the preferences and the merge of providers are routed too.
Read against the program at `894ce6a36`, the specification at `ddf94331e` and the service at `3fd7900fc`. It details track M-K of the [migration plan](api-migration.md). Three parts of the track have documents of their
own: the two tables of grants ([fork-rows.md](fork-rows.md)), the preferences ([api-preferences.md](api-preferences.md)) and the program's own settings (`forksetting`, [setup lists, part 2](api-setup-lists-2.md), 3.14).

Paths: `DI/` = `OpenPmsDentalBusiness/Data Interface/`, `B/` = `OpenPmsDentalBusiness/`, `O/` = `OpenPmsDental/`, `F/` = `O/Forms/`, `MM/` = `O/Main Modules/`, `UC/` = `O/User Controls/`, `W/` =
`WpfControlsOD/Frms/`, `CM/` = `CentralManager/`. "Signal X n" is the refresh signal `InvalidType.X` with its number. "Admin" is the permission `SecurityAdmin`. "Log" is a line of the security log, its type first.

## 1. Summary

1. 30 tables: 18 move, 7 stay direct until reads and signals end, 3 are the Central Manager's own, 2 are dead.
2. **People sign in to the program, never to the API** (owner, 2026-12-23: "Need A and C. Need to keep ad sign in"). The program checks the password, or the practice's directory does. The API stores the salted hash of a
   new password and decides who may set whose (4.2). Domain sign-in stays as it is.
3. **Signing in never waits for the API.** Its reads stay direct, and so do the few columns it writes (4.1).
4. **Nobody may be locked out** ([4.3](#43-nobody-is-locked-out)). There is always a shown user with Security Admin; one lock for the whole area keeps two saves from passing each other; every save adds first and removes
   last.
5. **The API checks the permission on every request**, with the grants of that moment. The program goes on hiding what a user cannot do, from its caches, also while the API is away.
6. Each window becomes one save, one call: Edit User, a click in the permission tree, Edit Provider, Edit Clinic (4.4).
7. Served already: the preferences (`savePreferences`), the merge of providers, the grants row by row. Missing: 29 operations ([5.3](#53-missing)).
8. Build order: (a) the lock, users, groups, grants and passwords; (b) a user's own settings; (c) providers; (d) clinics with their preferences; (e) the log's old entries, SSH keys, replication; (f) the Central
   Manager's push. The area is switched on last of all, whole.

## 2. Tables

| Table | Verdict | Notes |
|---|---|---|
| `userod` | moves | but for the columns that signing in writes (4.1). `UserGroupNum`, `MobileWebPin`, `MobileWebPinFailedAttempts` and `EClipboardClinicalPin` belong to removed features and are never sent |
| `usergroup`, `usergroupattach` | move | a user's rights are the union of their groups' |
| `grouppermission`, `forkgrouppermission` | move | one list; numbers of 10000 and up are in the second ([fork-rows.md](fork-rows.md), 2.3) |
| `userclinic` | moves | the clinics of a user restricted to clinics |
| `userodpref` | moves | a user's own settings, 28 kinds in use (3.6) |
| `provider`, `providerclinic`, `providercliniclink`, `providerident` | move | |
| `clinic`, `clinicpref` | move | |
| `preference` | moves | many owners; its operation is served and routed, switched off ([api-preferences.md](api-preferences.md)) |
| `securitylog` | moves, two writers until reads move | append only: the API for what it does, the program for the rest (3.8) |
| `securityloghash` | moves | never written; its rows go with the old entries |
| `replicationserver`, `sshhostkey` | move | the specification left both out as internal; they need operations (5.3) |
| `activeinstance` | stays direct | a row for each running program, written every 3 minutes (7.4); since 2027-01-01 nothing writes it, the open sessions say it |
| `terminalactive` | stays direct | the kiosk's rows; its signals (`Kiosk`, `EClipboard`) are the program's to the end |
| `forkreleasepart`, `updatehistory` | stay direct | the program's own release channel, written at an update, before anyone signs in |
| `databasemaintenance`, `dbmlog` | stay direct | the Database Maintenance window's list and its log. The API writes `dbmlog` for the checks it runs: both add rows, neither changes the other's |
| `entrylog` | moves with the appointments | a copy of each `AppointmentCreate` log line (`DI/SecurityLogs.cs:342`). Nothing in the program reads it. The API is to write it with the new appointment, as the program does; service `67266a27` does not yet |
| `centralconnection`, `connectiongroup`, `conngroupattach` | the Central Manager's | rows of its own database, which has no API (3.10) |
| `loginattempt`, `sessiontoken` | dead | nothing in the program writes them |

Alert subscriptions (`alertsub`) are served and routed with the tasks' area and are saved with a user (4.5); sites, computers and `computerpref` are in the setup lists.

### 2.1 Dead writers of kept tables (no caller: remove, do not move)

`Clinics.Delete` (3.5); `UserClinics.Insert`, `Update`, `Delete`, `DeleteForUser`, `DeleteForClinic`; `UserGroupAttaches.AddForUser`; `GroupPermissions.Delete`, `UpdateNoCache`; `Userods.Update`, which writes the whole
row; `SecurityLogs.DeleteWithMaxPriKey` (removed 2026-12-25); every writer of `DI/SecurityLogHashes.cs` but `DeleteForSecurityLogEntries`; `ProviderClinics.Update`; `Prefs.RemoveFlagNoCache`; all of
`O/UI/ClinicSelector/ClinicPrefHelper.cs`; `TerminalActives.DeleteAllForComputer`, `Update`. Searched by name in the program's projects without the tests.

## 3. Writers

### 3.1 Users (`userod`, `usergroupattach`, `userclinic`)

| Writer | Called by | Permission | Signal |
|---|---|---|---|
| `Userods.Insert` (`DI/Userods.cs:1039`) | Edit User, Save (`F/FormUserEdit.cs:462`), from Setup > Users and Security > Security > Users, Add | Admin | Security 19; UserClinics 67 and UserOdPrefs 100 when changed |
| the same | Edit User from Setup > Users and Security > Security > Add User | `AddNewUser` or Admin; else `Not authorized to add a new user.` | the same |
| the same | Edit Provider, a new instructor (`F/FormProvEdit.cs:584`); Student Edit (`F/FormProvStudentEdit.cs:153`, 169) | the provider windows' (3.4) | on close: Providers 22 |
| the same | Provider Setup, Create Users (`F/FormProviderSetup.cs:736`) | Admin | on close: Providers, Security |
| the same | eClinicalWorks starts the program with a user the program does not know (`MM/FormOpenDental.cs:1139`) | before sign-in | Security |
| `Userods.UpdateChanged` (`DI/Userods.cs:873`): what differs from the user as the window opened | Edit User, Save (`F/FormUserEdit.cs:482`); Student Edit and Edit Provider, for the user's name and a typed password (`UpdateNameAndPassword`) | Admin; the provider windows' | as above |
| `Userods.Unlock` (`DI/Userods.cs:917`) | Edit User, Unlock (`F/FormUserEdit.cs:314`) | Admin | |
| `Userods.UpdateBadgeId` | Setup > Users and Security > Security Badges (`W/FrmBadgeEdit.xaml.cs:55`) | `BadgeIdEdit` | Security |
| `Userods.UpdateTaskListInBox` | Setup > Manage > Tasks > Inboxes (`F/FormTaskInboxSetup.cs:94`) | `Setup` | Security |
| `Userods.UpdatePassword` (`DI/Userods.cs:1002`) | File > User Password (`O/Logic/SecurityL.cs:32`); the change asked for at sign-in (`B/Misc/UserLogOn.cs:109`) | one's own password: signed in. A user of the Central Manager: `Use the CEMT tool to change your password.` | Security |
| `Userods.SetPasswordOfAdminWithoutPassword` (`DI/Userods.cs:616`) | signing in, when no administrator has a way to log on ([ANS-ACCESS](../port-notes/ANS-ACCESS.md#blank-passwords)) | the rule itself | Security |
| `Userods.CopyUser` (`DI/Userods.cs:1199`) | Security > Users, Copy (`F/FormSecurity.cs:83`) | Admin | Security, UserClinics |
| `Userods.CheckUserAndPassword`, `RecordLogOnAttempt`, `UpdateDateTLastLogin` | every sign-in, and a change of the signing user (4.1) | | |
| `Userods.UpdateUserGroupsForDentalSchools` | Dental School Setup, "Update all existing students to this user group?" (`F/FormDentalSchoolSetup.cs:45`; instructors 77) | Admin | |
| `Userods.ResetStrongPasswordFlags` | "Passwords must be strong" turned off | Admin | already in `savePreferences` |
| `Userods.DisassociateTaskListInBox` | a task list archived (`DI/TaskLists.cs:648`) | the tasks' area | Security |
| `DatabaseMaintenances.UserodInvalidClinicNum`, `UserodInvalidRestrictedClinic` | Database Maintenance | the window's | |

**Checks of a user** (`Userods.Validate`, `DI/Userods.cs:1067`), in this order, exact text:

1. The user is not hidden, and a user of the Central Manager has the name: `UserName already in use by CEMT member.`; any other user has it: `UserName already in use.` Hidden users count too. Names compare as the
   column's collation does, without case.
2. No group: `The current user must be in at least one user group.`
3. An update after which none of the user's groups has Admin, and no other shown user has it: `At least one user must have Security Admin permission.`
4. Hidden, not the Central Manager's, and in a group with Admin: `Admins cannot be hidden.` For a new user this comes before all others.

**Checks of Edit User's Save** (`F/FormUserEdit.cs:363`), before those, in order:

- `Please enter a username.`; new: `User Name cannot end with white space.`
- Clinics on, none picked: `This user does not have a User Default Clinic set.  Please choose one to continue.`; `Users must have at least one user group associated. Please select a user group to continue.`
- From Add User without Admin, any other choice than the group in `DefaultUserGroup`: `This user must be assigned to the default user group.`
- `Invalid 'Automatic logoff time in minutes'.` + line break + `Must be blank, 0, or a positive integer.`
- Clinics picked and the default clinic not among them: `User cannot have a default clinic that they are not restricted to.`
- Then the question `Duplicate DoseSpot ID(s) found on multiple users. ...` with those users. OK takes the IDs from the others; Cancel saves nothing. An ID is stored and compared without
  blanks around it.

**What Edit User writes, in its order:** `userod` (what was changed), with `ClinicIsRestricted` = at least one clinic picked; `usergroupattach`; the former provider's `IsInstructor` 0 when the user gets another provider or
none; `userclinic`; the other users' DoseSpot IDs, taken; the log-off override; `alertsub`; the user's DoseSpot IDs. An override saved while `SecurityLogOffAllowUserOverride` is off is saved, and says:
`User logoff overrides will not take effect until the Global Security setting "Allow user override for automatic logoff" is checked`.

**Copy User** copies `ClinicIsRestricted`, `ClinicNum`, groups, clinics and alert subscriptions; not the provider, employee, inbox, domain user or badge. The name is `<UserName>(Copy)`, then `(Copy)(2)` and so on, 100
tries; none free: `Could not generate a unique username.`

**Create Users** makes the name from the provider's last name and as many letters of the first name as it takes to be free, then `x` after it (`F/FormProviderSetup.cs:746`). A provider who has
a user already refuses the whole: `Not allowed to create users on providers which already have users.`

**A user is never deleted.** Hiding one has no in-use check; their inbox, alerts and subscriptions stay.

### 3.2 Signing in and passwords

What the program does is in [ANS-ACCESS](../port-notes/ANS-ACCESS.md) (start passwords, blank passwords, badges) and [BUGS-ACCESS](../port-notes/BUGS-ACCESS.md). What the API needs of it:

- **Only the salted hash of a password is stored.** A new user gets a random start password unless one is typed; it is shown once, and must be changed at the first log on (`IsPasswordResetRequired`).
- **Strong passwords** (`Userods.IsPasswordStrong`, `DI/Userods.cs:1286`) are checked by the program, where the password is typed. Whether one is strong is stored with it
  (`PasswordIsStrong`). A weak one is refused with `PasswordsMustBeStrong`; with `PasswordsWeakChangeToStrong` too it must be changed at sign-in:
  `You must change your password to a strong password due to the current Security settings.`
- **One's own password** (`F/FormUserPassword.cs`): the current one first, `Current password incorrect.`; `Password may not be blank.`
- **Lockout:** 5 failures, the last less than 5 minutes ago by the database's clock: `Account has been locked due to failed log in attempts.` + line break +
  `Call your security admin to unlock your account or wait at least 5 minutes.` The same columns serve domain sign-in (`B/Misc/DomainLogin.cs:264`) and the API's `recordAuthDirectoryAttempt`.
- **Domain users:** `DomainUser` is `<ObjectGuid of the domain>\<account>`: a link to the account in the practice's directory. The directory checks the password; no hash of it is made.
- **Badges:** the whole number, compared without leading zeros and blanks; a number of zeros only is none. Whether a badge alone signs in is the practice's setting (`SecurityBadgesRequirePassword`).
  A user without a stored password gets no session after a badge alone (403 `badge_needs_password`), but for a user with a `DomainUser` while `DomainLoginEnabled` is on, and for everybody while eClinicalWorks is in tight or full mode.
  With the release that ends the passwords ([api-reads.md, 8.4](api-reads.md#84-badges); owner, 2026-12-27) a badge alone gives a session only to a user who is linked to a Windows account, eClinicalWorks or not. The client asks the
  directory at each swipe before. A badge number belongs to one shown user (409 `badge_in_use`), also when a hidden one is shown again.

### 3.3 Groups and grants

| Writer | Called by |
|---|---|
| `UserGroups.Insert`, `Update` (`DI/UserGroups.cs:138`, 96) | Edit User Group (`W/FrmUserGroupEdit.xaml.cs:72`): `Please enter a description.` |
| `UserGroups.Delete` (155): `usergroup`, then its `grouppermission`, then its `forkgrouppermission` | the same, Delete. Refused by the four messages below |
| `GroupPermissions.Insert` (266), `RemovePermission` (312) | a tick in the permission tree (`UC/UserControlSecurityTree.cs:829`), saved at once |
| `Insert`, `Update` | a permission with a date (`F/FormGroupPermEdit.cs:82`): more than 3000 days: `Days must be less than 3000.` |
| `GiveUserGroupPermissionAll`, `Insert`, `DeleteForPermTypeAndUserGroup` | Set All (`UC/UserControlSecurityTree.cs:726`), Set None (767) |
| `Sync` | adjustment types denied (`F/FormSecurity.cs:162`); Report Setup, for an administrator only (`F/FormReportSetup.cs:337`); Dashboard Setup (`F/FormDashboardWidgetSetup.cs:346`) |
| SQL | a layout deleted: its `DashboardWidget` rows (images and forms); stock tracking turned on (`B/Db Multi Table/InventoryTracking.cs`), already in `updateProgramSettings`; Database Maintenance `GroupPermissionInvalidNewerDays`: below 0 becomes 0, above 3000 becomes 3000 |

A group's delete is refused with `Cannot delete user group that is set as the default user group.` (`DefaultUserGroup`), `Must move users to another group first.` (any `usergroupattach`),
`Group is the default group for students and cannot be deleted.  Change the default student group before deleting.` and
`Group is the default group for instructors and cannot be deleted.  Change the default instructors group before deleting.`

Signal: Security 19, at once for a group, Report Setup and Edit User, and when the Security window closes (`F/FormSecurity.cs:180`).

**The rules of the grants:**

1. A reserved permission is never granted (`This permission is reserved and cannot be granted in Open PMS - Dental.`), never counts, and its rows are never deleted by Set None.
2. `Date or days can be set, but not both.`; `This type of permission may not have a date or days set.` (`PermTakesDates`: 36 permissions).
3. Admin to a group with hidden users: `The Security Admin permission cannot be given to a user group with hidden users.`
4. Admin taken from the last group with a shown user: `There must always be at least one user in a user group that has the Security Admin permission.`
5. **One tick, several grants:** `ProcExistingEdit` also grants `ProcCompleteNote`, `ProcCompleteAddAdj` and `ProcCompleteEditMisc`, those the group lacks, with the same date or days; `FeeSchedEdit` also
   `AllowFeeEditWhileReceivingClaim`. Taking one of the three away takes `ProcExistingEdit` too. `AllowFeeEditWhileReceivingClaim` cannot go while `FeeSchedEdit` is there:
   `<its name> cannot be removed from a user who has <name of FeeSchedEdit>. Please remove this permission first.` Each grant has its own log line.
6. **Set All** grants every permission the group lacks, without dates, but `SecurityAdmin`, `StartupMultiUserOld`, `StartupSingleUserOld`, `EhrKeyAdd` and the reserved ones. For `DashboardWidget` and `Reports` it is one
   row with `FKey` 0; for `AdjustmentTypeDeny`, which denies, it deletes the rows. Dates of grants already there stay.
7. **Set None** deletes the same permissions' rows, and writes one `AdjustmentTypeDeny` row with `FKey` 0: every type denied.
8. `FKey` 0 means all, for `AdjustmentTypeDeny`, `DashboardWidget` and `Reports`. All adjustment types picked is saved as `FKey` 0. A type is denied to a user only when every one of their groups denies it.

### 3.4 Providers

| Writer | Called by | Permission |
|---|---|---|
| `Providers.Insert`, `Update` | Edit Provider, Save (`F/FormProvEdit.cs:377`) | new: `ProviderAdd`; else `ProviderEdit`. With dental schools and a provider who has a user: student `AdminDentalStudents`, instructor `AdminDentalInstructors`, other `ProviderEdit` (`F/FormProviderSetup.cs:398`) |
| `Insert`, `Update`, `Delete` | Student Edit (`F/FormProvStudentEdit.cs:99`) | `AdminDentalStudents` |
| `Update`, the two colours only | Update students' colours (`F/FormProvStudentBulkEdit.cs:101`) | `AdminDentalStudents` |
| `MoveDownBelow`: `ItemOrder`+1 on every provider at or after the new one | after a new provider (`F/FormProviderSetup.cs:324`, `UC/SetupWizControls/UserControlSetupWizProvider.cs:169`) | as the add |
| `UpdateItemOrders`, the order only | Provider Setup: Up, Down | the window's: any of `ProviderAdd`, `ProviderEdit`, `ProviderAlphabetize` |
| the same | Alphabetize (`F/FormProviderSetup.cs:781`), after its question: shown persons, shown others, hidden ones; each by `GetAbbr()` | `ProviderAlphabetize` |
| `ClearIsInstructor` | Edit User (3.1) | Admin |
| `Merge` (`DI/Providers.cs:1002`) | Merge Providers (`F/FormProviderMerge.cs:82`) | `ProviderMerge` |
| `Insert`, `Update` | HL7 for eClinicalWorks: found by `EcwID`, its name kept in step (`B/HL7/FieldParser.cs:231`, `B/HL7old/EcwSegmentPID.cs:290`); [HL7 messages](api-hl7.md) take it with them | the service's user |
| `Insert` | NewCrop, a prescriber nobody matches (`B/WebBridges/Erx/NewCrop/NewCrop.cs:349`): hidden, `UNK`, `ERX UNKNOWN` | |
| SQL on `GlidewellAcctNum` | the lab bridge's accounts (`DI/GlidewellAccts.cs`), with the lab cases | the bridge's window |
| `Insert` with a given key; SQL | Database Maintenance `ProviderMissingFromDB`, `ProviderWithInvalidFeeSched` (the first shown fee schedule) | the window's |

Signal: Providers 22, which refreshes clinics too, when Edit Provider closes with Save, and with Security 19 when Provider Setup closes changed. Closing Provider Setup asks about equal abbreviations:
`Warning.  The following abbreviations are duplicates.  Continue anyway?` + the names.

**Checks of Edit Provider's Save**, in order (Q = a question, not a refusal):

| Check | Text |
|---|---|
| dates, codes | `Term Date invalid.`; `Abbreviation not allowed to be blank.`; `SSN/TIN not allowed to have dash.` |
| hidden | `Not allowed to hide practice default provider.` (`PracticeDefaultProv`); `Not allowed to hide a clinic default provider.` (`clinic.DefaultProv`); Q `You are about to hide the default ins billing provider. Continue?`; Q `You are about to hide a clinic ins billing provider. Continue?`; in a view: `Not allowed to hide a Provider associated to an Appointment View.` + line break + `To continue remove them from the following Appointment View(s):` + the views |
| abbreviation of another, dental schools off | Q `This abbreviation is already in use by another provider.  Continue anyway?` |
| Canada, CDAnet | `CDA number must be 9 characters long and composed of numbers and letters only.`; `Office number must be 4 characters long and composed of numbers and letters only.` |
| `IsNotPerson` with a first name or initial | `When the 'Not a Person' box is checked, the provider may not have a First Name or Middle Initial entered.` |
| newly hidden | Q `If there are any future hours on this provider's schedule, they will be removed.  This does not affect scheduled appointments or any other appointments in any way.` |
| dental school user | `User Name is not allowed to be blank.`; an instructor's: `User Name cannot end with white space.` |
| billing override | `E-claim Billing Prov Override cannot be a person.`; `E-claim Billing Prov Override cannot be the same provider.` |
| the rest | Q eRx newly turned on (the vendor's charges); `Birthdate invalid.`; `Hourly production goal invalid.` |

**Writes:** the online scheduling defaults first, through the API already (`ReleaseDefaults_Save`); the user's name and typed password, or a new instructor's user; `provider`; when it was hidden, its schedule after today;
`providerclinic`, replaced for the clinics the user may see and clinic 0, whose four numbers are also columns of `provider` (`StateLicense`, `DEANum`, `StateRxID`, `StateWhereLicensed`); `providercliniclink`, signal
ProviderClinicLink 95. After the save, a term date in the past shows the provider's outstanding claims (a read).

- **`providercliniclink`**: no rows = every clinic; one row with `ClinicNum` -1 = no clinic. A user who sees only some clinics changes only those: links to others stay, and when "all" is taken away, links to the clinics
  they do not see are added.
- **`providerident`**: the supplemental IDs, saved one by one as they are edited (`W/FrmProviderIdentEdit.xaml.cs:47`).
- **A provider is never deleted**, but one just made whose user could not be made.
- **Signatures**: `SigOnFile` is a yes or no for claims. Signatures themselves belong to procedures, treatment plans and forms.
- **eRx**: `IsErxEnabled` is the provider's column (0 no, 1 yes, 2 also the older vendor); who may prescribe is `providererx`, served (`setProviderErxEnabled`).

**Merge** is served and routed (`mergeProviders`, `B/Api/ProviderMergeApi.cs:19`): the program calls it as soon as one of the areas that name a provider is the API's.
`You must select two different providers to merge.`; two questions, the second naming fields that differ (NPI, full name) and counting active patients and claims.

### 3.5 Clinics

`Clinics.Insert`, `Update`, `Sync`. Permission `ClinicEdit`. Log `ClinicEdit`: `Clinics`, once, when the window closes. Signal Providers 22 (it stands for clinics too).

- **Clinics window**: a new clinic is inserted when its own window is saved (`F/FormClinics.cs:161`); changed ones when the list closes (447). On close:
  `ClinicListIsAlphabetical` (`savePreferences`); `Sync`; every clinic's `ItemOrder` made 1, 2, 3 ... unless the list is alphabetical, with hidden clinics and those the user may not see; missing PayConnect and X-Charge
  properties copied (`copyProgramPropertiesToClinics`, served). Specialties are `deflink` rows (`setDefLinks`, served).
- **Edit Clinic, Save** (`F/FormClinicEdit.cs:270`), in order: `Description cannot be blank.`; `Abbreviation cannot be blank.`; `You must select a provider.`; not hidden, and the abbreviation taken,
  without case: `Abbreviation already exists.`; in the US `Invalid phone`, `Invalid fax` (0 or 10 digits once brackets, spaces and dashes are out);
  `The MedLab Account Number entered is already in use by another clinic.`; hidden:
  `You may not hide this clinic as the following users are restricted to only this clinic: <names>`; `Please fix data entry errors first.` + line break +
  `, The External ID must be a number. No letters or symbols allowed.`; `The Email Alias Override can only contain letters, numbers, period (.), and the at sign (@).` Ticking Hidden is refused while patients have the
  clinic: `There are <n> patient(s) attached to this clinic. It cannot be hidden until they are removed.`
- It has three preferences of the clinic: `PracticeDefaultBillType`, `InsDefaultAssignBen` (`0`), `InsAutoReceiveNoAssign`, each deleted when the practice's value is used.
- It is opened from the Clinics window, the Setup Wizard (`UC/SetupWizControls/UserControlSetupWizClinic.cs:130`) and the DoseSpot window (`F/FormDoseSpotProperyEdit.cs:81`), and each saves the
  clinic for it.
- `InsBillingProv`: 0 the practice's, -1 the treating provider, else a provider.
- **No window deletes a clinic.** `Clinics.Delete` keeps its rules for whoever adds the button; `deleteClinic` stays in the specification, not served, until a design names every table with a `ClinicNum`.
- **A user restricted to clinics** sees exactly the clinics chosen for them, with or without a default clinic, and none when none is chosen
  ([BUGS-ACCESS](../port-notes/BUGS-ACCESS.md#restriction-to-clinics)). With clinics turned off nobody is restricted. The API reads it the same way.

### 3.6 A user's own settings (`userodpref`)

65 calls in 29 files, each one row by its key, or by user, kind (`FkeyType`) and record (`Fkey`). Signal UserOdPrefs 100.

| Kinds | Written by |
|---|---|
| ClinicLast 1 | at sign-in and at each change of clinic with `ClinicTrackLast` = `User`; at log-off always (`DI/Clinics.cs`) |
| ImageCategoryExpanded 0, ImageSelectorWidth 27 | the Imaging module, as a folder opens or the divider moves (`WpfControlsOD/UI/Controls/ImagingModule/ImageSelector.xaml.cs`, `MM/ControlImages.cs`) |
| Dashboard 16, DynamicChartLayout 18 | `MM/FormOpenDental.cs`, `MM/FormOpenDentalThreads.cs`, `O/UI/SheetLayoutController.cs` |
| AcctProcBreakdown 13, ShowAutomatedCommlog 23, PatientFormsView 114 | boxes of the Account and Chart modules, Edit Appointment, Patient Forms, at once |
| WikiHomePage 2, WikiSearchIncludeContent 25, AutoNoteExpandedCats 3, QueryMonitorHasStackTraces 24, ReceivedSupplyOrders 21 | their windows. A renamed or archived wiki page changes every user's home page ([setup lists, part 2](api-setup-lists-2.md), 3.12) |
| Perio 8, 19, 31; Commlog 5, 6, 7; Tasks 4, 10, 26 | the Perio Chart, Commlog and Tasks options, on close or Save |
| SuppressLogOffMessage 12, ToothChartUsesDiffColorByProv 22 | File > User Settings (`W/FrmUserSetting.xaml.cs`): the row's presence is the value |
| LogOffTimerOverride 20, Program 11 (the user's DoseSpot IDs, by clinic) | Edit User only: **not the user's to change** |
| ProgramUserName 14, ProgramPassword 15 | Oryx (`O/Bridges/FormOryxUserSettings.cs`): the user's own account at a vendor; the second is a credential: written, never answered |

Nothing uses SmsGroupBy 9 and UserTheme 17; 28 and 29 are Open Dental headquarters'.

### 3.7 SSH keys, replication, running programs, kiosks

- **`sshhostkey`** (`DI/SshHostKeys.cs`): the key a server shows at the first connection is stored; another key is refused and recorded. Setup > Advanced Setup > SSH Host Keys accepts the refused key
  (`F/FormSshHostKeys.cs:115`) or removes the row (136): Admin.
  `Only a user with Security Admin can accept or remove SSH host keys.`; `This SSH host key was not found. It may have been removed.`;
  `No changed key of this server was refused, so there is no key to accept.`;
  `A connection refused another key of this server since the list was filled. Look at the keys again before you accept one.` Log type `SshHostKeys`, `FKey` the row:
  `SSH host key stored on first use: <host>:<port>, <key>`; `SSH host key refused: <host>:<port> presented <key>, the stored key is <key>` (once for each refused key);
  `SSH host key accepted: <host>:<port>, <key> (old) replaced by <key> (new)`; `SSH host key removed: <host>:<port>, <key>. The next connection stores the key the server presents.` No signal, no cache.
- **`replicationserver`** (`F/FormReplicationEdit.cs:121`, `F/FormReplicationSetup.cs:140`): permission `ReplicationSetup`; log `ReplicationSetup`: `Replication setup.` on
  close; signal ReplicationServers 48. `Please fix server_id.`; `Please enter a server_id number greater than zero.`; `Please fix range start.`; `Please fix range end.`;
  `The end of the range must be at least 999,999 greater than the start of the range.`; `The end of the range must be less than or equal to nine quintillion.` The box and Delete set or clear
  `ReplicationUserQueryServer`. One button splits 10,000 to 9,000,000,000,000,000,000 between the servers. Data Paths writes one column, `AtoZpath` (`F/FormPath.cs:451`, `Setup`).
- **`activeinstance`**: every 3 minutes, beside the computer's heartbeat (`MM/FormOpenDentalThreads.cs`); deleted at exit, with rows older than 4 minutes. Closing others' sessions is a signal, not a write; log
  `CloseOtherSessions`: `User <UserName> ended <n> sessions via Shutdown Workstations.`
- **`terminalactive`**: a kiosk's row while it runs, and its patient while one fills forms (`F/FormTerminal.cs`, `F/FormTerminalManager.cs`).

### 3.8 The security log

**Who writes it.** (1) The API, for what it does, under the caller, with the program's words. (2) The program for the rest: log-on and log-off, windows opened, things printed, viewed, exported or sent, and saves of areas
not yet moved. (3) Services, as their own user. `MakeLogEntryNoInsert` (`DI/SecurityLogs.cs`) fills the signed-in user, the computer (behind remote desktop up to three names) and the source; the time is the database's.

**This area's lines.** `UserLogOnOff`: `User: <UserName> has logged on.`; `... has logged on via command line.`; `... has logged on automatically via ActiveDirectory.`; `... has logged off.`; `... has auto logged off.` When a
setup window closes: `SecurityAdmin` `Security Window`; `Setup` `Preferences`, `Practice Info`, `Dental Schools`, `Data Path`; `ShowFeatures` `Show Features`; `ClinicEdit` `Clinics`; `ProviderEdit` `Provider Setup`;
`ReplicationSetup` `Replication setup.`; `AuditTrail` `Audit Trail`. These stay the program's. The lines of the saves, which the API writes from then on:

| Type | Line |
|---|---|
| `AddNewUser` | `New user '<UserName>' added` |
| `SecurityAdmin` | `User <UserName> added to User group(s): <a, b> by: <user>`; `User <UserName> removed from User group(s): <a, b> by: <user>` |
| | `Password changed for user '<UserName>'`; `User '<UserName>' hidden` (`shown`, `unlocked`); `User '<UserName>' copied from '<UserName>'` |
| | `User '<UserName>' logged on without a password, because no administrator had one, and has now set one` (stays the program's, 4.1) |
| | `User group '<name>' added`; `User group '<name>' renamed from '<old>'`; `User group '<name>' deleted` |
| | `Permission '<PermType>' granted to '<group>'`; `Permission '<PermType>' revoked from '<group>'`; `Permission '<PermType>' changes made for '<group>'` (reports, denied adjustment types) |
| | `All permissions granted to '<group>'`; `All permissions revoked from '<group>'`; `Report permissions have been changed.` |
| | a line `DoseSpot ID <id> removed from user <UserName>` for each (`(unknown)` for a user who is gone, whose row in an old database can still be there), then `The DoseSpot ID(s) have been added to <UserName>.` |
| `BadgeIdEdit` | `The BadgeId for <UserName> was edited.` |
| `ProviderAdd`, `ProviderEdit` | `Provider: <Abbr> added.`; `Provider: <Abbr> edited.`, `FKey` the provider |
| `ProviderMerge` | `Providers merged: <from> merged into <into>.` + line break + `Rows changed: <n>` (served) |
| `Backup` | `<n> Audit Trail entries up to <date> deleted.` |

A line never has a password, nor whether one is strong or weak.

**Reading.** The Audit Trail window (`F/FormAudit.cs`) needs `AuditTrail`. Filters: dates (10 days back by default), permission, user, source, patient (with the patients merged into them) and the changed record's date
(`DateTPrevious`); the newest `AuditTrailEntriesDisplayed` rows. It may read the report server (`AuditTrailUseReportingServer`). Six windows have a trail of their own record (`W/FrmAuditOneType.xaml.cs`), by permission
types and `FKey`. All of it stays a direct read until reads move; how they do is in [api-reads.md, 3.5](api-reads.md#35-the-audit-trail).

**`FKey` and `DateTPrevious`.** `FKey` is the key of the record the permission type stands for, else 0. When a record is deleted, the entries of its types get `FKey` 0 (`ClearFkey`, in each record's own delete, so it moves
with that area). An entry is otherwise never changed.

**Deletion.** Backup, Remove Old Data (`DI/SecurityLogs.cs:94`): `Backup` and Admin; the entries of the last 12 months stay, by the database's clock; each batch's
`securityloghash` rows first; the line also after a stop halfway, with the number so far. Refused: `Only a user with the permissions Backup and Security Admin can delete Audit Trail entries.`;
`The Audit Trail's entries of the last 12 months stay. Choose this date or an earlier one: <date>`. Database Maintenance deletes doubled `AppointmentCreate` entries (the appointments' area).

### 3.9 Preferences, and a clinic's own values

The practice's preferences are done: every key with its owner, permission, values, words and what follows a change is in [api-preferences.md](api-preferences.md); `savePreferences` serves them, and the program's windows
save through it, switched off ([MA-ROUTE-PREFS](../port-notes/MA-ROUTE-PREFS.md)). That includes the settings of Global Security, the global lock and Dental School Setup's two groups.

A clinic's own values are rows of `clinicpref` (signal ClinicPrefs 75); the practice's value counts where a clinic has none:

| Window | Keys | Permission |
|---|---|---|
| Edit Clinic (`F/FormClinicEdit.cs:397`) | the three of 3.5 | `ClinicEdit` |
| Billing defaults (`B/Logic/BillingDefaultsByClinic.cs:167`) | the e-mail's subject, text, kind and autograph, the invoice note | `Setup` |
| Billing Options, Save Defaults (`B/Logic/BillingOptionsClinicDefaults.cs:139`) | the billing options | the window's |
| Sheet Def Defaults (`F/FormSheetDefDefaults.cs:96`) | `SheetsDefaultRx`, `SheetsDefaultChartModule`, `SheetsDefaultTreatmentPlan` | `Setup` |

### 3.10 The Central Manager

**Gone since 2027-01-01** ([central-manager-removal.md](central-manager-removal.md)): the program has left the source, `applyCentralSecurity` is not built, and what it wrote into a practice is changed like everything else. This section says what it did.

A program of its own, built and not shipped ([net10-plan.md](net10-plan.md)), for a group of practices. It opens its own database and each practice's. Security > Sync writes into the practices' databases
(`CM/Db/CentralSyncHelper.cs:253`), one thread each:

1. `CentralManagerSyncCode` must match, and the schema level must be the same.
2. The global lock, and that the practice's window may not change it (`CentralManagerSecurityLock`); signal Prefs; log `SecurityAdmin`: `Enterprise Management Tool updated security settings`.
3. A name taken by a practice's own user stops it: `<UserName> already exists in <server>`.
4. Groups by `UserGroupNumCEMT`: added, renamed; then for each its users by `UserNumCEMT` (`UserName`, `Password`, `PasswordIsStrong`, `IsPasswordResetRequired`, `IsHidden`, and `DomainUser` while the
   Central Manager's domain login is on; the other columns are the practice's) and the difference of its grants, reports matched by `InternalName`, single adjustment types left out; then memberships in the Central
   Manager's groups, log `User: <a> added to user group: <b> by CEMT user: <c>` or `removed from`; then groups the Central Manager no longer has are deleted with their memberships, and the result names the
   practice's own users who are in no group now.
5. Signal Security; log `Enterprise Management Tool synced users.` Alert subscriptions are left alone.

It also reads the practices for its patient search and reports; those are reads and wait for them.

## 4. Saves

### 4.1 Signing in, with the API there or away

People sign in to the program; the API's session opens afterwards, on another thread ([openpms-api-mode.md](openpms-api-mode.md), 3.5). Signing in never waits for the API and never fails because of it.

**Reads that stay direct**, until section 7 of the migration plan moves them: `userod`, `usergroup`, `usergroupattach`, `grouppermission`, `forkgrouppermission`, `preference`, `clinic`, `userclinic`, `userodpref`,
`computerpref`, and the caches made from them. The program's own permission checks read those caches, so they work without the API. The API checks again on every request.

| What signing in and off writes | From now on | The API away |
|---|---|---|
| `FailedAttempts`, `DateTFail`, `DateTLastLogin` | **direct**: statements that touch these three columns only | works |
| A password that must be changed (`IsPasswordResetRequired`, or a weak one) | `setUserodPasswordHash`, `Reason` `Own`, once the session is open | as any save of it that fails today: the user is signed in, keeps the old one and is asked again at the next log on: `Your password must be changed, but the OpenPMS API is not answering. You will be asked again at your next log on.` |
| An old stored password renewed after a good sign-in | `setUserodPasswordHash`, `Reason` `Upgrade`, in the background once the session is open; signing in never waits for it and never fails with it | not renewed; the next sign-in tries again |
| The password of an administrator while no administrator has a way to log on ([ANS-ACCESS](../port-notes/ANS-ACCESS.md#blank-passwords)) | **direct**, by its one statement: it is the way back in, so it may not depend on anything else | works |
| The domain's identifier (`DomainObjectGuid`), when a user with Admin signs in and none is stored | `savePreferences` | used in memory, stored another time |
| Log-on and log-off lines | direct (3.8) | works |
| ClinicLast (`userodpref`) | `setUserOdPrefs`, in the background | kept in memory, else lost |
| `activeinstance` | direct (7.4) | works |
| A user eClinicalWorks names and the program does not know | direct, with that bridge's own log-on, until the bridge has a design | works |

`FailedAttempts` and `DateTFail` have two writers, by one rule: the program, and the API's `recordAuthDirectoryAttempt` and `unlockUserod`. What signing in writes directly ends when reads move: then the directory
checks every sign-in, and the API alone counts the attempts the program reports ([the design for reads](api-reads.md#8-signing-in)).

### 4.2 Passwords

**This holds until reads move.** In that release everybody signs in with a Windows account, and Open PMS keeps no password (owner, 2026-12-27; [the design for reads](api-reads.md#8-signing-in)): then this whole section ends, with `setUserodPasswordHash` and the start passwords.

**What the API is never sent:** a password, typed, old or new. `createAuthSession` refuses a field `Password`; so does every operation here. The same holds for every log, error, event and audit entry. The one thing made
from a password that it may get is its salted hash, to store it: of an Open PMS user's new password (owner, 2026-12-23; CLAUDE.md, "Identity and permissions"), and of a present one whose stored form is renewed at sign-in
(owner, 2026-12-24). It accepts one from nobody as a sign-in.

1. The program checks the current password (own change) or that a password was typed or a start password made (an administrator), and the strong-password rules, as today.
2. It makes the hash as today and sends **`setUserodPasswordHash`** `{PasswordHash, IsStrong, Reason, IsPasswordResetRequired}`; in `saveUserod`, `copyUserod`, `createProviderUsers` and `saveProvider` the same two members
   go with the user.
3. The API checks before it writes:
   - **who:** `Own` only for the caller's own user; `Admin` needs `SecurityAdmin`. A user of the Central Manager: 409 `central_user`, `Use the CEMT tool to change your password.`;
   - **a fresh sign-in** for `Own`: the session was opened at most 10 minutes ago by a sign-in of the user (`Password`, `Directory` or `OperatingSystem`), which the session's row keeps; else 403 `sign_in_again`, also for a
     session from before the row kept it. So the program **opens a new session right after it has checked the current password**, and sends the hash in that one. A refreshed token does not make a session fresh;
   - **the form:** exactly the form in which the program stores a new password; anything else is 422, a blank one 422 `Password may not be blank.`;
   - with `PasswordsMustBeStrong`, `IsStrong` is true; the user is in at least one group.
4. One `UPDATE` of `Password`, `PasswordIsStrong` and `IsPasswordResetRequired` (`Own` clears it): all or nothing. Then the user's other sessions with the API end, the log line, signal Security. Answer: 204.
5. **`Upgrade`** renews the stored form of an unchanged password at a good sign-in: the caller's own user, a fresh sign-in as with `Own`, and only from a client that signs its users in itself (`AuthenticatesUsers`). The
   `UPDATE` itself checks that the stored value still has the older form, so a password that an administrator sets at that moment is never replaced: then nothing is written, and the answer is 204 all the same. A hash of an
   older form is never accepted. `IsPasswordResetRequired` and the user's other sessions stay as they are. Log: `Stored password of <UserName> renewed in the current form at sign-in.`
6. The request is marked so that nothing of it is kept for a replay, its body is in no log, and an error names the member, never its value. The event `userod.updated` carries the number only.

**What it rests on:** the workstation's certificate, the session's user and the grants of that moment, read by the API at the request. Who may set whose password is decided there, whatever a program says.

The form of the stored hash does not change with this move, so an earlier release reads what the API stored. A slower hash, in a table of the program's own, is a package after it (owner, 2026-12-23).

### 4.3 Nobody is locked out

A mistake in this area can shut a whole practice out. So:

**There is always an administrator.** "Another administrator" is one query, the program's (`Userods.IsSomeoneElseSecurityAdmin`): a shown user, not the one being changed, in a group with `SecurityAdmin`, by
`usergroupattach` and `grouppermission`. **One named lock for the area** (`security`) is held by every operation that writes `userod`, `usergroup`, `usergroupattach`, `grouppermission` or `forkgrouppermission`, from the
check to the last write: of two administrators who each take the other's right at the same moment, the second is refused. It is the
mechanism of the ledger's lock for a family: a wait of a few seconds, then 409 `record_busy`, and Save can be pressed again. It is never taken together with a family's lock.

| What could take the last administrator away | Check, and exact message | A stop part way leaves |
|---|---|---|
| Edit User: hidden | `Admins cannot be hidden.` (nobody with Admin can be, so never the last) | nothing: one statement |
| Edit User: the groups | `At least one user must have Security Admin permission.` | groups **added first, removed last**: too many rights, never none; Save again finishes |
| The permission tree: Security Admin unticked | `There must always be at least one user in a user group that has the Security Admin permission.` | nothing: one row |
| Dental School Setup: all students or instructors moved | `Cannot move students to the new user group because it would leave no users with the SecurityAdmin permission.  Give the SecurityAdmin permission to at least one user that is in another group or is not flagged as a student.` (instructors the same) | each user added to the new group before leaving the old ones |
| The Central Manager's push | the same query on what will be there: refused, `last_admin`, before the first write | grants and memberships added before others are deleted |
| A password for the only administrator that cannot be read | the form (4.2) | nothing: one statement |

Deleting a group cannot do it, because a group with a user is refused, and Set None leaves Security Admin alone.

**The API away.**

| | |
|---|---|
| Signing in and off, domain sign-in, badges, the change of the signing user | work (4.1) |
| What each user may do in the program | as before: from the caches |
| A user locked by failed attempts | the lock ends by itself after 5 minutes; Unlock needs the API |
| A forgotten password | an administrator sets a new one once the API answers. If that cannot wait: the way back in, below |
| The Security, Provider and Clinic windows | open and show; Save says that the OpenPMS API is not answering, keeps what was typed, and nothing is stored |

**A wrong grant.**

- *Too little:* whoever has Security Admin opens Setup > Users and Security > Security whatever else they lack, and gives the right back. No click takes Security Admin from the last group that has it with a shown user.
- *Too much:* the API reads the grants at every request, so what is taken away is gone at the next one; the program's menus follow the signal. Hiding a user and setting their password as an administrator end that user's
  sessions with the API.
- *By whom and what:* each grant, each membership and each security setting has its line in the Audit Trail, with the old and the new value, so it can be put back by hand.
- *A user made with the wrong rights:* `AddNewUser` alone makes a user of the default group only; every other choice needs Security Admin.
- *A setting:* domain login turned off, strong passwords turned on, the log-on window's choices go through `savePreferences`: Security Admin, and logged. If no administrator has a way to log on after one of them, the
  rule for an administrator without a password lets one in, who must choose a password at once.
- *A user another program works as:* a service or website works as an Open PMS user (`AuthClient.UserNum`); hiding that user stops it. `saveUserod` answers 409 `confirm_required`, `Reason` `acts_for_client`, with the
  clients' names, and hides the user when it is sent again with `Confirm` (owner, 2026-12-24).

**The first switch-on.** The area comes last, when every other area needs the API anyway.

1. *Before the release:* two administrators have each logged on with their own password or Windows account; at least one has a password of the program, for a day on which the directory does not answer. Database
   Maintenance names no user without a password and none restricted to clinics without a clinic. Whoever administers the database server knows
   [the statement that gives an administrator a password](../admin/installing.md#users-and-windows-accounts).
2. *The API first:* the service lists the feature `SecurityArea` by its version, as it does the other areas'. The rights its database account needs for these tables come with the same install, before the service starts. With
   an older service the program says so at a save, and signing in goes on as before.
3. *The switch changes no row.* The tables, the grants and the stored form of a password stay as they are; only who writes them changes. Whoever could sign in and had a right has it after the update.
4. *Computers of two releases:* users, groups and grants are changed once every computer has the new release, because an older one writes directly, outside the lock.
5. *After it,* an administrator adds a user, gives and takes a right, sets a password, logs on as that user, and hides them. The release notes list these steps.

**Going back.** The release before reads and writes the same tables in the same form, so nothing has to be converted. But it stops at the schema step of the release that routes the area: going back means the backup made before that step, without what was entered since
([api-reads.md](api-reads.md#11-order-and-packages)). The service of the version before goes back with it: the new
one does its work only on a database that has the step. If only the API fails, going back is not needed: everyone still signs in and works in what does not need it.

**The way back in**, when no administrator can log on, was a statement in the installing guide, run on the database server by whoever administers it; it went with the release that keeps no passwords. In its place there is **`restore-admin <UserName>`**, a command of the API's program on its server and never an operation of the API (owner, 2026-12-24): a new start password, shown in that terminal only and in no
log, which must be changed at the first sign-in, and Security Admin if nobody has it. Once everybody signs in with a Windows account, it links such an account instead ([8.5](api-reads.md#85-the-first-sign-in-and-the-day-of-the-change)). It writes under the lock `security`, with a line in the Audit Trail. At start the program says
`There are no users with the SecurityAdmin permission.  Call support.` and closes; the guide's section gets that case too.

### 4.4 Each save as one operation

Order inside: every check first, under the lock; then the writes as listed; then the log, the signals and the events. All tables are MyISAM: "stop" says what a failure part way leaves. The same request sent again, or a
second Save, completes it.

| | Save | Operation | Writes, in the safest order; stop |
|---|---|---|---|
| S1 | Edit User and Add User, Save | `saveUserod` | 4.5 |
| S2 | Copy User | `copyUserod` | as a new user in S1; stop: a user without rights |
| S3 | A password: File > User Password, the change asked for at sign-in | `setUserodPasswordHash` | one statement |
| S4 | Unlock | `unlockUserod` | `FailedAttempts` 0, `DateTFail` none; nothing else |
| S5 | Security Badges | `setUserodBadgeId` | one column |
| S6 | Setup > Manage > Tasks > Inboxes | `setUserodInboxes` | one column a user, only the changed ones; stop: some done |
| S7 | Edit User Group | `createUserGroup`, `updateUserGroup`, `deleteUserGroup` | delete: both grant tables, then the group; stop: a group without rights and users |
| S8 | A tick, a date, Set All, Set None, denied adjustment types | `setUserGroupPermissions` | grants added, then changed, then deleted; stop: some of them |
| S9 | Report Setup, Save; Dashboard Setup, on close | `setItemPermissions`, after `setDisplayReports` and `savePreferences` in Report Setup | grants added, then deleted; stop: some of them. Each of the window's three calls is whole |
| S10 | Global Security, the lock's window, Preferences, Practice Info, Show Features and every other window of settings | `savePreferences` | served |
| S11 | Clinic values of billing defaults, billing options, default sheets | `setClinicPrefs` | a row each; stop: some of them |
| S12 | Dental School Setup, a group picked | `setDentalSchoolUserGroup` | memberships (4.3), then the preference |
| S13 | Edit Provider, Save; Student Edit, Save | `saveProvider` | 4.7 |
| S14 | Provider Setup: Up, Down, Alphabetize | `reorderProviders` | one column a row; stop: some moved |
| S15 | Provider Setup, Create Users | `createProviderUsers` | a user, then its groups, one after another; stop: those before are whole, and are in the answer of the same request sent again |
| S16 | Update students' colours | `setProviderColors` | one statement |
| S17 | Merge Providers | `mergeProviders` | served |
| S18 | Edit Clinic, from its three windows | `saveClinic` | 4.8 |
| S19 | Clinics, on close | `reorderClinics`; `savePreferences` for the box "Order Alphabetical" | `ItemOrder`, a row each |
| S20 | A user's own settings | `setUserOdPrefs` | a row each |
| S21 | Backup, Remove Old Data: the Audit Trail's part | `deleteOldSecurityLogs` | 100,000 at a time: the hashes, then the entries; the line at the end, also of a part; stop: older entries still there |
| S22 | SSH host keys | `recordSshHostKey`, `acceptSshHostKey`, `deleteSshHostKey` | one row |
| S23 | Replication Setup; Data Paths | plain rows; `setReplicationRanges` | a row each; `ReplicationUserQueryServer` with the row |
| S24 | The Central Manager's push | `applyCentralSecurity` | 4.9 |
| S25 | The provider an eRx answer needs | `ensureErxUnknownProvider`, inside the chart's prescription save | one row, once |

### 4.5 `saveUserod`

`POST /userods/Save`; `UserNum` null for a new one; `If-Match` with the ETag of `getUserodWhole` for a change. Members: `UserName`, `EmployeeNum`, `ClinicNum`, `ProvNum`, `IsHidden`, `DomainUser`,
`IsPasswordResetRequired`, `UserGroupNums`, `ClinicNums` (`[]`: not restricted), `LogOffAfterMinutes` (null: none), `ErxUserIds` (`[{ClinicNum, ValueString}]`), `AlertCategoryNums` with `AlertClinicNums` (as
`replaceAlertSubs`), `BadgeId` (write only), `PasswordHash` with `IsStrong` (4.2), `Confirm`. A member left out is unchanged; `UserGroupNums: []` is refused.

- **Checks:** those of 3.1, in their order and words. A new user needs `PasswordHash`. A badge number another shown user has: 409 `badge_in_use`. DoseSpot IDs of other users: 409 `confirm_required`, `Reason`
  `erx_ids_in_use`, with those users; the window asks its question and sends it again.
- **Who:** `SecurityAdmin` for everything. `AddNewUser` alone: a new user, in exactly the group of `DefaultUserGroup`.
- **A new user:** the row whole, then groups, clinics. Stop: a user without rights.
- **A change:** groups and clinics added; the row, only the members sent; groups and clinics removed. Then the former provider's `IsInstructor`, the other users' DoseSpot IDs, the user's own, the log-off override, the alert
  subscriptions; the log; signals 19, 67, 100 as changed.
- **Hidden:** the user's sessions with the API end.

### 4.6 `setUserGroupPermissions`

`POST /usergroups/{UserGroupNum}/Permissions`, `If-Match` with the ETag of the group's grants, over both tables, which `listGroupPermissions` answers when `UserGroupNum` is its only filter: one of `Grant` `[{PermType, NewerDate, NewerDays}]`, `Revoke` `[PermType]`, `SetAll`, `SetNone`, `DeniedAdjustmentTypes` `[DefNum]` or all.
The server applies the eight rules of 3.3, so the tree sends one call for a click and draws the answer: the group's grants as they are now. A grant the group has already is changed, never added twice. The five served row
operations stay for other clients, by the same rules and under the same lock.

`setItemPermissions` is the same across groups for a permission that names items (`Reports`, `DashboardWidget`): each group's items, or all.

### 4.7 `saveProvider`

`POST /providers/Save`: the provider's columns, `StateLicense`, `DEANum`, `StateRxID`, `StateWhereLicensed` (written to `provider` and to clinic 0's row together); `ProviderClinics` (of the clinics the caller may see);
`ClinicNums` or `IsAllClinics` or `IsNoClinic`; `Idents`, the supplemental IDs whole; `User` `{UserName, PasswordHash, IsStrong}` for a student or an instructor of a dental school; `Confirm`.

- The questions of 3.4 are 409 `confirm_required` with their `Reason`: `default_billing_provider`, `clinic_billing_provider`, `abbr_in_use`, `future_schedule`. The window asks them as today and sends the answers with the
  first request, so the server's question comes only when something changed meanwhile.
- **A new one:** every check, the user's too; the providers at or after its place moved down; the row; its lists; then the user in the group of `SecurityGroupForStudents` or `SecurityGroupForInstructors`. Nothing is ever
  deleted again.
- **A change:** the row; its lists; the user's name and password; last, when newly hidden, its schedule after today, by the appointments' area's rule. Stop: a hidden provider with a schedule, which the maintenance check
  `SchedulesDeleteHiddenProviders` finds.
- Signals: Providers 22, ProviderClinicLink 95 and ProviderIdents 45 as changed, Security 19 with a user.

### 4.8 `saveClinic`

`POST /clinics/Save`: the clinic's columns with `MedLabAccountNum`; `SpecialtyDefNums`; the clinic's own `DefaultBillingType`, `IsBenefitToPatient` and `AutoReceiveNoAssign`, each null for the practice's value. Checks: 3.5's,
the patients of a clinic that is hidden too. Order: the row (a new one at the end of the list), specialties, the clinic's own values, for a new one the payment links' settings (`copyProgramPropertiesToClinics`). Stop: a
clinic with the practice's values. Signals: Providers 22, ClinicPrefs 75, Programs with a copied setting. Log: `Clinics`, once a save.

### 4.9 The others

- **`createProviderUsers`** takes a hash for each provider and gives back each user's name, made by the program's rule, so that the window can show the start passwords.
- **`setDentalSchoolUserGroup`** `{IsInstructor, UserGroupNum, MoveUsers}`: the group for new students or instructors; with `MoveUsers` those there are get this group in place of theirs. The window says how many it moves.
- **`setUserOdPrefs`** `{UserNum, Items: [{FkeyType, Fkey, ClinicNum, ValueString or null}]}`: null deletes the row. The caller's own need no permission; another user's, and the kinds LogOffTimerOverride and Program for
  anyone, `SecurityAdmin`. It never answers a credential.
- **`recordSshHostKey`** is told which key a server showed, and answers `Stored` (the first one), `Known` or `Refused` (another one, recorded), in one step, so two connections cannot both be the first.
- **`applyCentralSecurity`**: the sync code, the lock, the groups with their grants, the users with their password hashes and `IsPasswordResetRequired`, the memberships, all by the Central Manager's numbers. The caller has no
  user in this practice, so its right rests on what this practice's administrator gave: a client registered with it (`createAuthClient`, `SecurityAdmin`), its certificate the proof. It reaches only rows with a Central
  Manager's number, and leaves inbox, badge and last sign-in to the practice. Order: the lock; groups and grants added; users; memberships added; then memberships, grants and groups removed. The log lines of 3.10.

## 5. Operations

### 5.1 Served, used as they are

`savePreferences`, `updateProgramSettings`, `updateUserProgramSetting`, `listPreferences`, `getPreference`; `mergeProviders`, `movePatientsToProvider`, `reassignPrimaryProviders`, `movePatientsToClinic`; `listUserods`,
`getUserod`, `listProviders`, `getProvider`; `listGroupPermissions`, `getGroupPermission`, `createGroupPermission`, `updateGroupPermission`, `deleteGroupPermission`; `setProviderErxEnabled`,
`copyProgramPropertiesToClinics`, `setDefLinks`, `setDisplayReports`, `clearSchedules`, `replaceAlertSubs`; `listAuthSessions`, `revokeAuthSession`, `recordAuthDirectoryAttempt`, `createAuthClient`, `updateAuthClient`.

### 5.2 Specified, not served

| Operations | Verdict |
|---|---|
| `unlockUserod`, `setUserodBadgeId` | serve as specified, with their log lines; the badge's number compared as in 3.2, unique among shown users |
| `createUserGroup`, `updateUserGroup`, `deleteUserGroup`, `listUserGroups`, `getUserGroup` | serve as specified, with the four refusals and their words |
| `createUserod`, `updateUserod`, `createProvider`, `updateProvider`, `createClinic`, `updateClinic` | do not serve: they cannot make the checks of a window's save. The three `save` operations take their place |
| writes of `usergroupattaches`, `userclinics`, `providerclinics`, `providercliniclinks`, `provideridents`, `clinicprefs`, `userodprefs` | do not serve: they go through the save they belong to. Their reads come with reads |
| `updatePreference` | do not serve: `savePreferences` |
| `deleteClinic` | do not serve (3.5) |
| `listSecurityLogs`, `getSecurityLog`, and the lists of this area | with reads |

### 5.3 Missing

Each with its fields, permission, checks, log lines and refusals: [api-security-operations.md](api-security-operations.md).

| Operation | Permission |
|---|---|
| `getUserodWhole` | `SecurityAdmin` |
| `saveUserod` | `SecurityAdmin`, or `AddNewUser` as in 4.5 |
| `copyUserod` | `SecurityAdmin` |
| `setUserodPasswordHash` | the caller's own user (`Own`, `Upgrade`); another's: `SecurityAdmin` |
| `setUserodInboxes` | `Setup` |
| `createProviderUsers` | `SecurityAdmin` |
| `setDentalSchoolUserGroup` | `SecurityAdmin` |
| `setUserGroupPermissions` | `SecurityAdmin` |
| `setItemPermissions` | `SecurityAdmin`; `DashboardWidget` for a dashboard just made or gone: `Setup` |
| `setUserOdPrefs` | 4.9 |
| `getProviderWhole` | as `saveProvider` |
| `saveProvider` | new: `ProviderAdd`; else `ProviderEdit`; with a user: a student `AdminDentalStudents`, an instructor `AdminDentalInstructors` |
| `reorderProviders` | `ProviderAdd` or `ProviderEdit`; `IsAlphabetized`: `ProviderAlphabetize` |
| `setProviderColors` | `AdminDentalStudents` |
| `ensureErxUnknownProvider` | the prescription save's |
| `getClinicWhole`, `saveClinic`, `reorderClinics` | `ClinicEdit` |
| `setClinicPrefs` | the key's, by the registry of preferences |
| `deleteOldSecurityLogs` | `Backup` and `SecurityAdmin` |
| `recordSshHostKey` | any signed-in user or service |
| `acceptSshHostKey`, `deleteSshHostKey` | `SecurityAdmin` |
| `createReplicationServer`, `updateReplicationServer`, `deleteReplicationServer`, `setReplicationRanges` | `ReplicationSetup`; a change of `AtoZpath` alone also `Setup` |
| `applyCentralSecurity` | a client registered for it (4.9) |
| `runSecurityMaintenanceCheck` | `Setup`. Checks: `UserodInvalidClinicNum`, `UserodInvalidRestrictedClinic`, `UserodWithoutPassword`, `GroupPermissionInvalidNewerDays`, `ProviderMissingFromDB`, `ProviderWithInvalidFeeSched`, `ClinicNumMissingInvalid`, `PreferencePracticeProv`, `PreferenceInsBillingProv` |

### 5.4 Where the specification differs from what the area needs

1. `UserOdPref`: the kind ProgramPassword is never answered; the answer says only that there is one.
2. `Provider` leaves out `StateLicense`, `DEANum`, `StateRxID` and `StateWhereLicensed`: they are stored twice, and `saveProvider` writes both.
3. `Clinic` leaves out `MedLabAccountNum`, which Edit Clinic saves while a MedLab definition is enabled.
4. `Userod` says that a new user has no password until one is set: with `saveUserod` it has one from the first write.
5. `replicationserver` and `sshhostkey` are excluded as internal: they get operations.
6. `securitylogs` need `AuditTrail`; the windows with a trail of one record do not. Decide with reads.

## 6. Generic or by hand

| Table | How |
|---|---|
| `usergroup` | the generic layer with a hook: `Description` required; the four refusals; the grants of a deleted group; the area's lock; its log lines; signal Security |
| `replicationserver` | the generic layer with hooks: the messages of 3.7; `ReplicationUserQueryServer`; signal ReplicationServers |
| `usergroupattach`, `userclinic`, `providerclinic`, `providercliniclink`, `providerident`, `userodpref`, `clinicpref`, `securitylog` | read only in the generic layer, with reads |
| `userod`, the grants, `provider`, `clinic`, `sshhostkey` and all of 5.3 but the plain rows of replication servers | by hand |

## 7. Program side

### 7.1 Where the routing goes

One `ApiArea.Security` with the feature `SecurityArea`, outside `AreasInThisBuild`; the saves in `B/Api/SecurityArea/`. One area and not four, because Edit User, Edit Provider and Edit Clinic write each other's tables.
Preferences keep their own area, `ApiArea.Preferences`, which can be switched on before.

- **In the business classes:** `UserGroups`, `GroupPermissions.Sync`, `Clinics`, `ClinicPrefs`, `UserOdPrefs`, `SshHostKeys`, `ReplicationServers`, `SecurityLogs.DeleteBeforeDateInclusive`, the maintenance checks. Every other
  writer of the area's tables stops and names itself when the area is on; what signing in writes directly (4.1) is one list in code, held by `DirectWriterTests`.
- **A user's own settings:** 65 calls, some while a divider is dragged. `UserOdPrefs` changes the cache at once and keeps what was changed; it is sent together, a moment later and before a log-off, in the background.
- **Passwords:** `Authentication` goes on making the hash; `UserLogOn.ResetPasswordIfRequired`, `SecurityL` and the windows hand it to one call.

### 7.2 Windows that change

| Window | Change |
|---|---|
| Edit User, Add User | checks as today, then one call; the DoseSpot question before it; the start password shown after it; Unlock sends only the unlock |
| Security, the tree | each click one call, drawn from the answer; Set All and Set None one call each; a refusal shows its words and draws the group again |
| User Password, the change asked for at sign-in | the current password checked, a new session, then the hash |
| Edit Provider, Student Edit | the supplemental IDs kept until Save; one call; nothing to delete on Cancel |
| Provider Setup | Up and Down one call each; Create Users one call |
| Clinics, Edit Clinic | Edit Clinic saves itself, for its three callers alike; the list only reorders |
| Report Setup, Dashboard Setup | their grants one call |
| Dental School Setup | one call; it says how many users it moves |
| Backup, Remove Old Data | the Audit Trail's part as a job with its progress |
| Every setup window of the area | with the API away it opens and shows; Save says so and keeps what was typed |

### 7.3 Caches, signals and events

Caches: users, groups, memberships and grants (Security 19), preferences (Prefs 5), providers and clinics (22), provider clinic links (95), user clinics (67), clinic preferences (75), own settings (100), provider IDs (45),
replication (48). The API sends the program's signals until every area has moved. Events: `userod.*`, `usergroup.*`, `grouppermission.*`, `usergroupattach.*`, `userclinic.*`, `userodpref.*`, `provider.*`, `clinic.*` are
there; `clinicpref.*`, `providerident.*`, `providercliniclink.*` are added where missing. A save sends one event for each kind of record it changed. None carries a hash, a badge number or a name.

### 7.4 Written on a timer, at start or at an update

| Writer | From now on |
|---|---|
| `activeinstance`, every 3 minutes | direct, until signals end; then the open sessions the API knows (`listAuthSessions`) serve Shutdown Workstations. The timer must not call the API: a poll would keep an idle session alive |
| `terminalactive` | direct, until signals end |
| the computer's heartbeat | the setup lists', served |
| Start-up and update (`O/Logic/PrefL.cs`, `B/Misc/ForkRelease/ForkReleases.cs`, `O/Misc/ClassConvertDatabase.cs`): version and update marks, `forkreleasepart`, `updatehistory`, a log line | direct: before sign-in there is no session, and the step makes the schema the API needs |
| SSH keys, in any file transfer | through the API. Away: a known key still connects, because the read is direct; an unknown server is refused, as a changed key is, and staff are told why |

### 7.5 Raw SQL outside the classes

`DI/Defs.cs` (merges: served, `mergeDefinitions`); `DI/SheetDefs.cs` (the images' area); `DI/WikiPages.cs` (setup lists); `DI/GlidewellAccts.cs` (one column of `provider`, with the lab bridge's own save, the appointments'
lab cases); `DI/DatabaseMaintenances.cs` (5.3); `B/Db Multi Table/MiscData.cs` (copies rows into a backup's database, not the practice's); `B/Misc/ForkMigrations/` (steps, not the program's). The raw preferences are in
[api-preferences.md](api-preferences.md).

### 7.6 As built, the first half

MA-ROUTE-SECURITY, 2026-12-25, off: users, passwords, user groups, permissions, a dental school's groups and own settings; every save, test, reason for a direct write and difference is in the
[port note](../port-notes/MA-ROUTE-SECURITY.md). Different from the design above:

- **Edit User sends the clinics of its list** and not the hidden ones: the API keeps those and names them (`KeptClinicNums`), and the window says so. A restriction ends by `ClinicIsRestricted` false, never by an empty list.
- **Dashboard Setup, on close,** asks whether to close without saving when the API refuses or is away, as the windows of settings do.
- **eClinicalWorks in its tight or full mode** keeps the practice's passwords, and the API takes none then (`passwords_kept_elsewhere`): Edit User, Copy User, Create Users and one's own password are saved as before there.
- **What signing in writes** is a list in a test (`SecurityUsersTests.EveryWriter_IsRouted_Stopped_OrNamedHere`), and every other direct write names its reason in code (`SecurityDirect`).

### 7.7 As built, the second half

Providers, clinics and their preferences, old Audit Trail entries, SSH host keys, replication servers and the maintenance checks; the details are in the [port note](../port-notes/MA-ROUTE-SECURITY.md) too. Different from the
design above:

- **A new provider's place** is named by the provider they come before (`InsertBeforeProvNum`), which Provider Setup works out from the one selected; Up and Down send the whole list.
- **The numbers of a hidden clinic** are left out of the save and stay; the API answers none of them.
- **A clinic's values** go in one request for each clinic, not one for the window: a refusal in the middle leaves the clinics before it saved.
- **Providers that a message of another program names** are still written by the service that reads the messages (`SecurityDirect.Hl7Messages`), and the lab bridge's account by its window (`LabBridge`).
- **The dates of the Audit Trail and the maintenance log** are never written over: `DatesNoZeros` names them.

## 8. Ties to other areas

| Save | Also writes | Until that area has moved |
|---|---|---|
| Edit User, Copy User | `alertsub` (tasks and alerts) | in `saveUserod` from the first day: that area is switched on before this one |
| A provider hidden | `schedule`, `scheduleop` (appointments) | the same |
| Merge Providers | some 50 tables, of nearly every area | served and routed (`mergeProviders`) |
| Edit Clinic | `deflink`, `programproperty` (setup lists) | inside `saveClinic`, by the served functions |
| Report Setup, Dashboard Setup | `displayreport` (setup lists), layouts (images and forms) | their own calls, before the grants |
| Edit Employee, the time clock's security settings | `employee` (time clock) | the settings are preferences, employees are there |
| A prescription nobody's provider matches | `rxpat` (chart) | `ensureErxUnknownProvider` inside that save |
| HL7 for eClinicalWorks | `provider`, by `EcwID` | with [HL7 messages](api-hl7.md), whose exchange the API takes over |
| The Central Manager's patient transfer | patients and forms of another practice | not here |

## 9. Bugs found

Those of the program's windows and rules are fixed in it, each with a test: [BUGS-ACCESS](../port-notes/BUGS-ACCESS.md), [ANS-ACCESS](../port-notes/ANS-ACCESS.md), [RISKY-STEPS](../port-notes/RISKY-STEPS.md),
[BUGS-PREFERENCES](../port-notes/BUGS-PREFERENCES.md). The rules of the operations above are the ones that hold. The port note that routes the area lists every difference from the program with its verdict, as for each area
([api-migration.md](api-migration.md), section 8); an area with a row "to close" is not switched on.

## 10. The owner's answers

Answered: who stores a new password, and that domain sign-in stays ([2026-12-23](../decisions/owner-questions.md#passwords-when-users-move-to-the-api-and-domain-sign-in-2026-12-23)); start passwords, blank passwords,
badges and old Audit Trail entries (owner, 2026-12-23, [ANS-ACCESS](../port-notes/ANS-ACCESS.md)); steps that change the whole practice need Security Admin and a warning (owner, 2026-12-24,
[RISKY-STEPS](../port-notes/RISKY-STEPS.md)).

Answered on 2026-12-24, "Yes to all" ([the decisions](../decisions/owner-questions.md#card-transactions-claims-that-may-be-with-the-payer-and-the-way-back-in-for-an-administrator-2026-12-24)):

1. **Hiding a user that a website or service works as:** the program asks first, with the names of what would stop.
2. **A way back in for an administrator:** a command of the API's server (4.3, "The way back in").
3. **Renewing an old stored password at sign-in** goes through the API too, as the salted hash only (4.2).

Decided here, for the record: groups and grants keep the program's rules; `entrylog` is written by the API as by the program (this said until 2026-12-26 that it is not carried over); the Central Manager gets an operation, because nothing is cut; it changes a
practice's users only after that practice's administrator has registered it (4.9); the grants of Dashboard Setup need `SecurityAdmin`, and `Setup` alone for a dashboard just made (5.3).

## 11. Tests to keep or add

- **Keep:** `AccessLogOnTests`, `AccessUserTests`, `AccessProviderClinicTests`, `AccessSettingsTests`, `AccessAnswersTests`, `AccessAnswersRulesTests` (`tests/ODOPTSTests`), `FORKROWSTests`, `DomainLoginTests`, `InitSqlTests` (a new
  database has an administrator), `GrantablePermissionTests`, the Central Manager's in `UnitTests`.
- **Never without an administrator:** each row of 4.3 against the direct code and the API; two administrators removing each other at once, one is refused; a stop after each statement of `saveUserod`,
  `setUserGroupPermissions`, `setDentalSchoolUserGroup` and `applyCentralSecurity` leaves an administrator who can sign in.
- **The API away:** signing in by password, domain and badge; the change asked for at sign-in; the lockout; log-off; an administrator without a password. No direct write but signing in's own (4.1).
- **Switching on and going back:** a database of the release before, opened by the new one: the same users sign in with the same rights, and no row of the area has changed. The release before, on that
  database, stops at its start and changes nothing; on the backup made before, it opens as it did.
- **No password leaves:** every request of the program captured while a user is made, copied, changed, reset and signed in; none holds a typed or a start password. The service's logs, events, audit and stored replays searched
  for the hash.
- **The hash:** other forms and lengths; one's own with an old session; another's without `SecurityAdmin`; sessions ended. `Upgrade`: a password set by an administrator meanwhile stays; signing in with the API away or refusing
  it is as fast as before and says nothing.
- **`restore-admin`:** the password is in no log; two at once with an administrator's change; the user must change it at the first sign-in.
- **Grants:** the eight rules, the linked grants, Set All and Set None, a grant twice; the served row operations by the same rules.
- **Providers and clinics:** a refused save changes nothing, the schedule included; a new provider with supplemental IDs keeps them; a new clinic's own values are the clinic's; specialties from all three windows; a user
  restricted to clinics changes only those.
- **Log and signals** of each operation, text by text, against the direct code.
