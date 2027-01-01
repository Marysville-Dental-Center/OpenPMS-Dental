# Port note: MA-ROUTE-SECURITY, users, permissions, providers and clinics through the OpenPMS API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Design: [api-security-practice.md](../specs/api-security-practice.md), with its [operations](../specs/api-security-operations.md), part of the [migration plan](../specs/api-migration.md). A feature of the fork's own.
Specification: OpenPMS-Dental-API, `fa5e3f7` for the **first half** (users, passwords, user groups, permissions, a dental school's groups, a user's own settings) and `07fadf5` for the **second** (providers, clinics and their
preferences, old Audit Trail entries, SSH host keys, replication servers, the maintenance checks).

**When this was built, for 1.0, the program stayed as it was:** `ApiArea.Security` was not in `ApiRouting.AreasInThisBuild`, so every save below still ran the program's own code. It was switched on last of all areas, whole
([the design](../specs/api-security-practice.md#43-nobody-is-locked-out), "The first switch-on").

Routed, a save makes no direct write, tells no other computer and writes no line in the Audit Trail that the API writes. A refusal is shown in the program's words and the window stays open with what was typed.

## Saves

The code is in `OpenPmsDentalBusiness/Api/SecurityArea`; the windows share `WpfControlsOD/Logic/SecurityAreaL.cs`. The tests: **U** `SecurityUsersTests`, **G** `SecurityGroupsTests`, **P** `SecurityPasswordTests`,
**S** `SecuritySettingsTests`, **I** `SecuritySignInTests`, **V** `SecurityProvidersTests`, **C** `SecurityClinicsTests` (`tests/OpenPmsApiTests`), **W** `SecurityRoutedWindowTests`, **R** `SecurityRoutedSetupTests` (`tests/ODOPTSTests`).

| Save | Routed in | Operation | Tests |
|---|---|---|---|
| Edit User and Add User, Save: `userod`, `usergroupattach`, `userclinic`, the log-off time and eRx IDs (`userodpref`), `alertsub`, a password an administrator gives, the former provider's instructor mark | `UserEdit.Save` | `getUserodWhole`, `saveUserod` | U, W |
| Copy User | `UserCopy`, kept by the window until an answer came | `copyUserod`, the next name at `user_name_in_use` | U, W |
| Edit User, Unlock | `Userods.Unlock` | `unlockUserod` | U |
| Setup, Security Badges | `Userods.UpdateBadgeId` | `setUserodBadgeId` | U |
| Setup, Tasks, Inboxes | `UserSaves.SetInboxes` | `setUserodInboxes`, the changed ones in one request | U |
| Provider Setup, Create Users | `ProviderUsersCreate` | `createProviderUsers`; after a lost answer the same request again, so the start passwords shown are those stored; they are kept until the API refused for good, also when other providers are picked meanwhile | U, W |
| File, User Password; a weak password that must be changed at sign-in | `Userods.UpdatePassword` | a new session, then `setUserodPasswordHash` (`Own`) | P |
| The change an administrator asked for, at sign-in | the same, from `UserLogOn.ResetPasswordIfRequired` | the same | P, W |
| An older stored form of a password renewed | `Userods.CheckUserAndPassword` keeps it, `Security.IsUserLoggedIn` sends it | `setUserodPasswordHash` (`Upgrade`), in the background | P, W |
| A user group added, renamed, deleted | `UserGroups.Insert`, `Update`, `Delete` | `createUserGroup`, `updateUserGroup`, `deleteUserGroup` | G |
| The permission tree: a tick, a date, Set All, Set None | `GroupSaves.Grant`, `Revoke`, `SetAll` | `setUserGroupPermissions`, with the ETag of `listGroupPermissions` | G, W |
| Denied adjustment types | `GroupPermissions.Sync` | the same | G |
| Report Setup and Dashboard Setup, who may use which | `GroupPermissions.Sync` | `setItemPermissions`, all groups that changed in one request; one group a request for somebody with Setup alone, who allows a dashboard they just made | G |
| Dental School Setup, a user group picked | `GroupSaves.CountMoved`, `SetDentalSchoolGroup` | `setDentalSchoolUserGroup`, first with `IsDryRun` | G |
| A user's own settings (`userodpref`), every kind | `UserOdPrefs`, each writer | `setUserOdPrefs` | S, W |
| Edit Provider and Student Edit, Save: `provider`, the numbers (`providerclinic`), the clinics (`providercliniclink`), the supplemental IDs (`providerident`), the user of a student or an instructor | `ProviderEdit.Save` | `getProviderWhole`, `saveProvider` | V, R |
| Provider Setup, Up, Down, Alphabetize | `ProviderSaves.Reorder`, `Alphabetize` | `reorderProviders` | V, R |
| Student Bulk Edit | `ProviderSaves.SetColors` | `setProviderColors` | V |
| The provider of an electronic prescription whose prescriber nobody here is | `ProviderSaves.EnsureErxUnknown` | `ensureErxUnknownProvider` | V |
| Edit Clinic, the Setup Wizard's and DoseSpot's clinic: `clinic`, its specialties (`deflink`), its own billing type and assignment preferences, a new one's card settings | `ClinicEdit.Save` | `getClinicWhole`, `saveClinic` | C, R |
| Clinics, Up, Down | `ClinicEdit.Reorder` | `reorderClinics` | C, R |
| Billing Defaults, Billing Options (Save Defaults) and Sheet Defaults of a clinic (`clinicpref`) | `ClinicPrefSaves.Set` | `setClinicPrefs`, one request for each clinic | C, R |
| SSH host keys: a key that a server showed, Accept New Key, Remove Key | `SshHostKeys`, each writer (`SshHostKeySaves`) | `recordSshHostKey`, `acceptSshHostKey`, `deleteSshHostKey` | C |
| Replication: a server added, changed, deleted, Set Ranges | `ReplicationSaves` | `createReplicationServer`, `updateReplicationServer`, `deleteReplicationServer`, `setReplicationRanges` | C, R |
| Remove Old Data, the Audit Trail | `OldSecurityLogs.DeleteUpTo` | `deleteOldSecurityLogs`, until none is left | C |
| Database Maintenance: `ClinicNumMissingInvalid`, `GroupPermissionInvalidNewerDays`, `PreferenceInsBillingProv`, `PreferencePracticeProv`, `ProviderMissingFromDB`, `ProviderWithInvalidFeeSched`, `UserodInvalidClinicNum`, `UserodInvalidRestrictedClinic`; the area's tables in `DatesNoZeros` | `SecurityMaintenance.Run`, `WideMaintenance` | `runSecurityMaintenanceCheck` | C |

- **Edit User** sends only what the administrator changed. A part of the user that somebody else changed since the window opened stops the save when it is one of these; any other stays as it is now. The question of the DoseSpot
  IDs is asked before, as always; whether to hide a user that other programs work as is the API's question. A Yes counts for what it was about: with other IDs, or hidden or not, it is asked again.
- **After an answer that was lost,** Save again sends the same request with its key, which does nothing twice. The API leaves a password's hash out of what it compares, so for a new user who was changed since, the password too,
  `UserEdit` first sends the first request again and then saves the rest as a change of the user who was made. Copy User pressed again for the same user asks after the same copy, with the password it had. A key is kept too when
  a call was stopped before the API looked at it (`401`, `408`, `429`).
- **Own settings** change on this computer at once and are sent two seconds later, together, in the background (`UserSettings`): no window, no sign-in and no log-off waits for them. What gets no answer, or one that is over in
  a moment (`429`, `record_busy`, `idempotency_in_progress`), is sent again after one minute, then after pauses that double up to ten, with one line in the log; it stays over a refresh that still has the old value, and is sent once
  more before the session ends, for at most three seconds. A request that is refused is divided until only the setting at fault is left, which is given up. What waits belongs to one sign-in: a request that ends after it touches
  nothing of the next user's. A vendor's account (Oryx) is saved with an answer, since its window says when it failed.
- **A password** is checked, judged and hashed by the program, as before; only the salted hash is sent, in one request that is not kept. The new session takes the place of the open one (`ApiConnection.OpenAgain`), with the saves
  that wait for an answer there; one that the API ended before its time is not replaced.
- **One's own password** in Edit User, Edit Provider or Student Edit is asked for first, and the save goes in a session opened after that. What only a user with Security Admin does to a user is
  [the program's rule too](ANS-ACCESS.md#who-may-change-what-of-a-user).
- **A session is its own user's** (`ApiSignInSession`), for every area: when somebody else is signed in, it is ended and not handed out, and work asked in the former sign-in is refused. The log-on window ends it too when a new
  password was refused and nobody is signed in. A session refused because of a badge without a stored password (`badge_needs_password`) is shown in the words of the log-on window, which refuses such a badge first
  ([ANS-ACCESS](ANS-ACCESS.md#badges)). It names the clinic once the sign-in has chosen it (`Clinics.GetClinicNumOf`), and how the user signed in as it was: password, badge or Windows (`ApiConnection.NoteSignIn`).
- **Edit Provider, Student Edit and Edit Clinic** send only what the person changed. What somebody else changed since the window opened stops the save when it is a part of these; any other stays as it is now. A supplemental ID and a
  specialty wait for the window's Save. The windows ask and refuse first, in their own words; a question or a refusal that is left is the API's. Clinics and numbers that the window does not show stay, and the window names the
  clinics that the provider keeps (`KeptClinicNums`). A new provider whose first save got no answer, and who was changed since, is first looked for and then changed, as a new user is. A new provider's place in the list is named by the
  provider they come before (`InsertBeforeProvNum`).
- **The values of a clinic** go with the value that the window showed, one request for each clinic. Refused for one clinic, the clinics before it are saved, the window stays open and Save goes on where it stopped. An e-mail's text
  and its type go together.
- **An SSH host key** is stored only after the server took the user name and password, as before. While the API is away, a server whose key is not stored yet is not trusted, and the connection is refused with a message; a
  server with a stored key is compared with it and connected.
- **Old Audit Trail entries** go in parts. Cancel stops between two requests; what is deleted stays deleted. The API writes the lines.
- **Transworld's address** (setup lists): when the API asks whether a stored host key that nobody accepted is the server's (`stored_host_key`), the window shows the fingerprint and says who compares it with what; Yes sends the same
  request with the answer, No saves nothing (`ProgramLinkSaveTests.AStoredHostKey_...`).
- **A field that is left out** of an answer is not known here, not empty: [api-rows.md](../specs/api-rows.md).
- **Who may see the menus** is still decided from the caches, which are read from the database.

## Signing in

It never waits for the API and never fails with it ([4.1](../specs/api-security-practice.md#41-signing-in-with-the-api-there-or-away)). Written directly, area on or off:

| What | Where |
|---|---|
| `FailedAttempts`, `DateTFail` | `Userods.CheckUserAndPassword`, `RecordLogOnAttempt` |
| `DateTLastLogin` | `Userods.UpdateDateTLastLogin` |
| the password of an administrator while none has a way to log on | `Userods.SetPasswordOfAdminWithoutPassword` |
| a user whom eClinicalWorks names at the program's start | `FormOpenDental.ProcessCommandLine` |

A password that must be changed, while the API is away or refuses it: the user is signed in with the old one and asked again at the next log on. Only a refusal of what was typed (`password_blank`, `password_not_strong`,
`password_is_user_name`) keeps a user with a weak one in the log-on window, where another can be typed. After a badge alone the present password is asked for first
([ANS-ACCESS](ANS-ACCESS.md#new-passwords)), and the new one is sent in a session that says so; the API takes none from a badge.

## Not routed, and why

`SecurityCalls.KeepDirect` and `WriteDirect` name the reason of each write that stays the program's; `SecurityDirect` is the whole list.

| Reason | What | Ends |
|---|---|---|
| `EClinicalWorks` | with eClinicalWorks in its tight or full mode, which keeps the practice's passwords, the API takes none: Edit User, Copy User, Create Users, one's own password, and the window of a student or an instructor, whole, are saved as before; and a user it names at the start | with that bridge's own design |
| `AdminWithoutPassword` | above | stays |
| `Hl7Messages` | a provider that a message of another program names, made or renamed by the service that reads the messages | with [HL7's own move](../specs/api-hl7.md) |
| `LabBridge` | the Glidewell bridge's account of a provider, one column that no save of the API takes | with that bridge's own design |

Never changed by anyone: `securitylog`, `dbmlog` and `entrylog`. With the area on, `DatesNoZeros` names the dates of zeros in them and leaves them. `AuditTrailDeleteDuplicateApptCreate` counts and deletes nothing, area on or off.

Of other areas, and stopped here: strong passwords turned off (`savePreferences`), a task list archived (tasks), a layout deleted (images and forms), inventory tracking turned on (`updateProgramSettings`). The Central Manager
writes its own database and the practices' as before (`PreferenceSave.IsOtherProgram`); its push is `applyCentralSecurity`, later. The hours of a provider who is hidden are the appointments' area's; the merge of providers has been
routed already ([procedures](MA-ROUTE-PROC.md)).

## Parity

Read save by save against the program and the specification (`fa5e3f7`; from number 17 on `07fadf5`), and from number 31 on found by the [trial](../specs/api-trial.md) of the service (`67266a27`; number 45 `0647a301`), which does every save in the windows on both sides. Each difference has the verdict the [plan](../specs/api-migration.md) asks for. With the area
off nothing differs.

| # | Save | Difference, routed | Verdict |
|---|---|---|---|
| 1 | Every save | API away: the windows open, show and stay open; nothing is saved, Unlock included. A user's own settings wait, and are lost when they log off before it answers | OWNER: ["Unavailable until back"](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29) |
| 2 | Every save | Someone else's change of the same part stops it; of another part it is kept | OWNER: ["Refuse with a message"](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29) |
| 3 | Edit User | All or nothing. The program saves the user, the groups, the clinics, the settings and the alerts one after another, and a failure between leaves some | BUG |
| 4 | Users, groups, permissions | Two administrators who take the other's right at the same moment: the second is refused, so one always stays. The program looks and then writes, with nothing between | BUG |
| 5 | Edit User, Security Badges | A badge number that another shown user has is refused. The program stores it, and then the badge signs in neither | BUG |
| 6 | Edit User, hidden | A user that other programs or shared devices work as: asked first, with their names | OWNER: [2026-12-24](../decisions/owner-questions.md#card-transactions-claims-that-may-be-with-the-payer-and-the-way-back-in-for-an-administrator-2026-12-24) |
| 7 | Edit User, clinics | Hidden clinics that the user keeps are named after the save. The program keeps them and says nothing | BUG |
| 9 | Permission tree | A new date for Existing Procedure Edit adds the three permissions that come with it, if the group lacks one. The program adds them only with the first tick | BUG |
| 10 | Denied adjustment types | One line in the Audit Trail when something changed. The program writes one also when nothing did, and none after a double-click | BUG |
| 12 | An older stored form renewed | At sign-in only, not when a signature asks for a password | OWNER: [2026-12-24](../decisions/owner-questions.md#card-transactions-claims-that-may-be-with-the-payer-and-the-way-back-in-for-an-administrator-2026-12-24) |
| 13 | Dental School Setup | Says first how many users would get the group, and whether they can | OWNER: a step that changes the whole practice says so first ([RISKY-STEPS](RISKY-STEPS.md)) |
| 14 | Create Users | The API makes the names by the program's rule. One that would end with a blank: the program refuses it; the specification does not say | CLOSED (API): such a name is not refused; it is passed over, and the next letter is tried |
| 15 | Own settings | Rows that say the same twice go with the next change of that setting | BUG |
| 17 | Edit Provider, Student Edit, Edit Clinic | All or nothing. The program saves the provider, the user, the numbers and the clinics one after another, and a clinic before its specialties and preferences; a failure between leaves some | BUG |
| 18 | Edit Provider, supplemental IDs; Edit Clinic, specialties | Saved with the window's Save. The program saves an ID at once, also when Edit Provider is then cancelled | BUG |
| 19 | Provider Setup | One line in the Audit Trail for a save that changed something. The program writes "Provider: ... edited." also when nothing did | BUG |
| 20 | Clinics, Replication Setup | One line for each save. The program writes one, "Clinics" or "Replication setup.", whenever the window closes, also when nothing was changed. Putting the numbers of the clinics' order right is a save of its own | BUG |
| 22 | Student Edit, a new one | The user name offered, the next number, stays as shown. The program puts the number the provider then got in its place when it is another one (somebody else added a provider meanwhile) | CLOSED (API): the provider's own number, but not when another user has that name, when the password is the same as it, or with random keys |
| 23 | Edit Provider | One who is deleted (merged) meanwhile is not changed. The program writes over it | BUG |
| 24 | Edit Provider | Hidden clinics that the user may use and that the provider keeps are named after the save; of clinics the user may not use nothing is said. The program keeps them all and says nothing | BUG |
| 25 | Clinics, Up and Down | A clinic that somebody else added meanwhile stops it, and the list is read again. The program gives two clinics the same place | BUG |
| 26 | Values of a clinic | Somebody else's change of the same value stops the save | OWNER: ["Refuse with a message"](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29) |
| 27 | Remove Old Data | A line that the deletion was started, before anything goes, and one with the number for each part that was deleted, both with the user. The program writes one line with the number when it is done or stopped | Decision of the move's lead (2026-12-27), on the list of intended differences that the owner sees before the release |
| 28 | SSH host keys | While the API is away an unknown server is refused | OWNER: ["Unavailable until back"](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29) |
| 29 | `DatesNoZeros` | Names a date of zeros in the Audit Trail and the maintenance log, and leaves it. The program writes it over | OWNER: their entries never change |
| 30 | `PreferenceDateDepositsStarted` | The fix asks for Deposit Slips, as the preference does (`savePreferences`), and says so when it is missing | CLOSED (API) |
| 16 | Oryx User Settings | The password box is empty and says that a password is stored; an empty box changes nothing | OWNER: [2026-12-25](../decisions/owner-questions.md#passwords-a-badge-oryx-and-duplicates-in-the-audit-trail-2026-12-25) |
| 31 | Edit User, the providers' windows, deleting a user group | The other computers are told that the users changed only when they did. The program tells them also when nothing changed, when only a provider did, and when the deletion is refused | BUG |
| 32 | Unlock, supplemental IDs, the provider for an unknown prescriber, Database Maintenance | The other computers are told. The program told them nothing, and they kept the old list until they were started again (supplemental IDs and students' colours are [fixed](#fixed-in-the-program-with-it)) | BUG |
| 33 | Users made for providers and students, Dental School Setup, Billing Defaults and Sheet Defaults of a clinic | A line in the Audit Trail: the new user, the new default group, the changed values. The program writes none | BUG |
| 34 | Permission tree, Set All | Every permission there is. The program also stores a row of the permission "None", which stands for nothing | BUG |
| 35 | Edit Provider | Numbers are stored when there are any. The program stores an empty row of them for a provider who had none | BUG |
| 36 | Clinics, Add | The new one is the last of all. The program counts only the clinics shown, so with hidden ones it comes before some | BUG |
| 37 | `ClinicNumMissingInvalid`, `ProviderMissingFromDB` | Several missing ones are made in the order of their numbers. The program makes them in the order the database happens to give | BUG |
| 38 | Edit User, Dental School Setup, Student Edit | The lines of one save in the Audit Trail come in the program's order: out of the old user group, then into the new one; the password, then the provider | CLOSED (API) |
| 39 | Student Edit, a new one | No empty row of numbers is stored, as in the program | CLOSED (API) |
| 40 | A user's settings | The signal names the user whose settings changed, as the program's does, so only that user's computers read them again | CLOSED (API) |
| 41 | A new user, however made | `userod.AnesthProvType` is 0, as in the program, not the column's own default of 3 | CLOSED (API) |
| 42 | Copy User | The other computers read the users' clinics again, as after the program's copy | CLOSED (API) |
| 43 | Permission tree, Set All | The program's permissions 10200 to 10206 are among them | CLOSED (API) |
| 44 | Edit Clinic, a new one | X-Charge's Auth Key, copied to it, is marked as high security, also when the practice's own row is not yet. The program copies the mark as it is | OWNER: [2026-12-22](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22) |
| 45 | Edit Provider, of an old provider | A Blue Cross ID that is missing (NULL) stays so: no window shows or changes that number, and the save does not have it. The program writes an empty text over it with any other change; both read the same | BUG |
| 46 | The reports and dashboards that a user group may open | A line for each right that was given or taken. The program writes one more, "Permission '...' changes made for '...'", also when nothing was changed | BUG |

BUG 22, OWNER 10 (rows 1, 2, 6, 12, 13, 16, 26, 28, 29, 44), closed by the API 10 (rows 14, 22, 27, 30, 38 to 43), by the program 0, none open; what was row 8 is [fixed in the program](#fixed-in-the-program-with-it), and what was row 11, a password that is the
user's name, is [refused by the program too](ANS-ACCESS.md#new-passwords); what was row 21, that Up and Down in Provider Setup need Provider Add or Provider Edit, the program asks too
([owner, 2026-12-25](../decisions/owner-questions.md#quarterly-charges-money-given-back-signatures-and-the-order-of-providers-2026-12-25); `ProviderSetup_UpAndDown_NeedProviderAddOrProviderEdit`). Not differences: the lines and their words, the questions and refusals not named here, the start passwords, the order in which windows close.

## Fixed in the program with it

Found while routing, in the program's own path too, each with a test that failed before:

| What | Test (`tests/ODOPTSTests`) |
|---|---|
| Dental School Setup, "Update all existing students to this user group?": nobody was moved, because only a column was written that no longer counts. The students or instructors there are get the group in place of theirs, with a line for each; nobody is moved when no administrator would be left | `AccessUserTests.DentalSchool_...` (2) |
| Dental School Setup, the same, when one of them cannot be moved: those moved before are shown on this computer and signalled to the others | `AccessUserTests.DentalSchool_StoppedHalfWay_TheOnesMovedAreRefreshed` |
| Edit User: any save took the alert subscriptions at clinics that are hidden, which the window does not show. They stay, unless every clinic is chosen or the category is taken away | `AccessUserTests.EditUser_AlertsOfAHiddenClinic_StayWithTheUser` |
| Permission tree: the default user group could get Security Admin, though Global Security offers no group with it as the default one. It is refused, with a message that says what to do first (`GroupPermissions.Insert`, so in the Middle Tier too). A group that has both already keeps them; only a user with Security Admin can add a user then, and Add User says why | `AccessUserTests.DefaultUserGroup_DoesNotGetSecurityAdmin`, `AddUser_WhileTheDefaultUserGroupHasSecurityAdmin_IsForSecurityAdminOnly` |
| Permission tree: Fee Schedule Edit added a second row of the permission that comes with it to a group that had it | `SecurityRoutedWindowTests.PermissionTree_FeeSchedules_AddNoSecondRow` |
| Student Edit: a new student had no fee schedule and no specialty, and Database Maintenance named them (`ProviderWithInvalidFeeSched`). They get the first of each list, as Edit Provider shows | `SecurityRoutedSetupTests.ANewStudent_GetsTheFirstFeeScheduleAndSpecialty` |
| Edit User, Edit Provider, the colours of students: a user's automatic logoff time and DoseSpot IDs, a provider's supplemental IDs and the colours did not reach the other computers, which kept the old ones. Edit User told of the administrator's settings in place of the user's, the others of nothing | `AccessUserTests.EditUser_ChangedSettings_ReachTheComputersOfTheirUsers`, `AccessProviderClinicTests.EditProvider_ADeletedSupplementalId_ReachesTheOtherComputers`, `StudentsInBulk_OnlyTheSelectedGetTheColour` |
| Sheet Defaults: a refusal of the OpenPMS API as another clinic was picked ended the program with an error; it is shown, and the clinic stays | `SecurityRoutedSetupTests.SheetDefaults_RefusedAsAnotherClinicIsPicked_TheClinicStays` |
| Edit User, a DoseSpot ID that is also a user's who is gone (old rows): the window stopped with an error after it had taken the ID from the others, so nobody had it. The ID is moved; the question and the Audit Trail say "(unknown)" for that user | `AccessUserTests.EditUser_DoseSpotIdOfAUserWhoIsGone_IsMoved` |

A user group whose new name was refused had the new name in the list until the window was opened again; it keeps the old one.

## Tests

New: 68 in `OpenPmsApiTests`, against the stand-in, whose bodies are read by the generated request types (`SecurityUsersTests` 23, `SecurityGroupsTests` 10, `SecurityPasswordTests` 10, `SecuritySettingsTests` 18, `SecuritySignInTests` 7, through the
real `ApiConnection`), without a database, so a routed writer that touches one fails; 18 in `SecurityRoutedWindowTests` (`ODOPTSTests`), the windows and signing in on a scratch database, where the checksums of the area's eight tables are the same after a save; 6 in `AccessUserTests` for
the fixes. `EveryWriter_IsRouted_Stopped_OrNamedHere` reads the six classes and fails for a write that is neither routed, nor stopped, nor in its list with a reason. No test sends, logs or shows a password but the start password
in its window. The tests of the fixes, and those of the review's findings, failed without them.

Gate of 2026-12-25, after the review and on `main` with LEGACY-LS4: a full build with analyzers and 29 suites, 7,659 tests, 7,477 passed, 182 skipped (galleries, devices), none failed. Among them:
`OpenPmsApiTests` 2,883, 24 skipped of 2,907; `UnitTests` 1,722, 3 skipped of 1,725; `UiRefreshTests` 507, 98 skipped of 605; `ODOPTSTests` 357, 5 skipped of 362; `ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is
shorter by two); `MiddleTierMockTests` 152; `NoHqTests` 147; `M2MISCTests` 102; `WindowChecksTests` 31, 48 skipped of 79.

The second half, and what the review found, have theirs in the same way: `SecurityProvidersTests`, `SecurityClinicsTests` and the others of `~Security` in `OpenPmsApiTests` (98 together), and `SecurityRoutedSetupTests`, `SecurityRoutedWindowTests` and the
access tests in `ODOPTSTests` (205, 3 skipped of 208). Without the fixes that followed the review 22 of them fail.

Gate of 2026-12-26, with the second half and the owner's rules of 2026-12-25 on `main`: a full build with analyzers and 35 suites, 9,731 tests, 9,543 passed, 188 skipped (galleries, devices), none failed. Among them: `OpenPmsApiTests` 2,989, 24 skipped of
3,013; `UnitTests` 1,722, 3 skipped of 1,725; `UiRefreshTests` 511, 100 skipped of 611; `ODOPTSTests` 394, 7 skipped of 401; `ProjectFileTests` 177, 1 skipped of 178; `MiddleTierMockTests` 152; `NoHqTests` 147; `WindowChecksTests` 31, 48 skipped of 79.

Not driven against the stand-in: the buttons of Report Setup, Dashboard Setup and Task Inboxes, whose saves are tested. The pictures: `SecurityRoutedGallery` (`OPMS_ROUTE_SECURITY_GALLERY`), G-ROUTE-SECURITY, Oryx User
Settings, and G-BADGE-PASSWORD, the window for a new password after a badge, at 100% and 150%.
