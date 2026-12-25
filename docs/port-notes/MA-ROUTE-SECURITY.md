# Port note: MA-ROUTE-SECURITY, users, user groups and permissions through the OpenPMS API, switched off

Design: [api-security-practice.md](../specs/api-security-practice.md), with its [operations](../specs/api-security-operations.md), part of the [migration plan](../specs/api-migration.md). A feature of the fork's own.
Specification: OpenPMS-Dental-API `fa5e3f7`. This is the area's **first half**: users, passwords, user groups, permissions, a dental school's groups, a user's own settings. Providers, clinics, old Audit Trail entries,
SSH host keys, replication servers and the maintenance checks are the second half.

**The program is unchanged:** `ApiArea.Security` is not in `ApiRouting.AreasInThisBuild`, so every save below still runs the program's own code. It is switched on last of all areas, whole
([the design](../specs/api-security-practice.md#43-nobody-is-locked-out), "The first switch-on"), and only when none of the [reasons that end](#not-routed-and-why) is left.

Routed, a save makes no direct write, tells no other computer and writes no line in the Audit Trail that the API writes. A refusal is shown in the program's words and the window stays open with what was typed.

## Saves

The code is in `OpenPmsDentalBusiness/Api/SecurityArea`; the windows share `WpfControlsOD/Logic/SecurityAreaL.cs`. The tests: **U** `SecurityUsersTests`, **G** `SecurityGroupsTests`, **P** `SecurityPasswordTests`,
**S** `SecuritySettingsTests`, **I** `SecuritySignInTests` (`tests/OpenPmsApiTests`), **W** `SecurityRoutedWindowTests` (`tests/ODOPTSTests`).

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
- **A session is its own user's** (`ApiSignInSession`), for every area: when somebody else is signed in, it is ended and not handed out, and work asked in the former sign-in is refused. The log-on window ends it too when a new
  password was refused and nobody is signed in. It names the clinic once the sign-in has chosen it (`Clinics.GetClinicNumOf`), and how the user signed in as it was: password, badge or Windows (`ApiConnection.NoteSignIn`).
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
| `EClinicalWorks` | with eClinicalWorks in its tight or full mode, which keeps the practice's passwords, the API takes none: Edit User, Copy User, Create Users and one's own password are saved as before; and a user it names at the start | with that bridge's own design |
| `AdminWithoutPassword` | above | stays |
| `ProviderWindow` | the user of a student or an instructor, in Student Edit and Edit Provider | second half: `saveProvider` |
| `DatabaseMaintenance` | the fixes `UserodInvalidClinicNum`, `UserodInvalidRestrictedClinic`, `GroupPermissionInvalidNewerDays` | second half: `runSecurityMaintenanceCheck` |
| `Wiki` | users' home pages when a page is renamed or archived | with the wiki ([it is removed](../specs/wiki-removal.md)) |

The area is not switched on while `ProviderWindow` or `DatabaseMaintenance` is used. With the second half too: `ApiArea.Security`'s tables in the checks that Database Maintenance runs over every table (`WideMaintenance`).

Of other areas, and stopped here: strong passwords turned off (`savePreferences`), a task list archived (tasks), a layout deleted (images and forms), inventory tracking turned on (`updateProgramSettings`). The Central Manager
writes its own database and the practices' as before (`PreferenceSave.IsOtherProgram`); its push is `applyCentralSecurity`, later. HL7 writes providers only, so it is no matter of this half.

## Parity

Read save by save against the program and the specification `fa5e3f7`; the service has none of it yet, so it is read again when it has. Each difference has the verdict the [plan](../specs/api-migration.md) asks for. With the area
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
| 14 | Create Users | The API makes the names by the program's rule. One that would end with a blank: the program refuses it; the specification does not say | CLOSE (API) |
| 15 | Own settings | Rows that say the same twice go with the next change of that setting | BUG |
| 16 | Oryx User Settings | The password box is empty and says that a password is stored; an empty box changes nothing | OWNER: [2026-12-25](../decisions/owner-questions.md#passwords-a-badge-oryx-and-duplicates-in-the-audit-trail-2026-12-25) |

BUG 7, OWNER 6 (rows 1, 2, 6, 12, 13, 16), CLOSE by the API 1 (row 14), by the program 0; what was row 8 is [fixed in the program](#fixed-in-the-program-with-it), and what was row 11, a password that is the
user's name, is [refused by the program too](ANS-ACCESS.md#new-passwords). Not differences: the lines and their words, the questions and refusals not named here, the start passwords, the order in which windows close.

## Fixed in the program with it

Found while routing, in the program's own path too, each with a test that failed before:

| What | Test (`tests/ODOPTSTests`) |
|---|---|
| Dental School Setup, "Update all existing students to this user group?": nobody was moved, because only a column was written that no longer counts. The students or instructors there are get the group in place of theirs, with a line for each; nobody is moved when no administrator would be left | `AccessUserTests.DentalSchool_...` (2) |
| Dental School Setup, the same, when one of them cannot be moved: those moved before are shown on this computer and signalled to the others | `AccessUserTests.DentalSchool_StoppedHalfWay_TheOnesMovedAreRefreshed` |
| Edit User: any save took the alert subscriptions at clinics that are hidden, which the window does not show. They stay, unless every clinic is chosen or the category is taken away | `AccessUserTests.EditUser_AlertsOfAHiddenClinic_StayWithTheUser` |
| Permission tree: the default user group could get Security Admin, though Global Security offers no group with it as the default one. It is refused, with a message that says what to do first (`GroupPermissions.Insert`, so in the Middle Tier too). A group that has both already keeps them; only a user with Security Admin can add a user then, and Add User says why | `AccessUserTests.DefaultUserGroup_DoesNotGetSecurityAdmin`, `AddUser_WhileTheDefaultUserGroupHasSecurityAdmin_IsForSecurityAdminOnly` |
| Permission tree: Fee Schedule Edit added a second row of the permission that comes with it to a group that had it | `SecurityRoutedWindowTests.PermissionTree_FeeSchedules_AddNoSecondRow` |

A user group whose new name was refused had the new name in the list until the window was opened again; it keeps the old one.

## Tests

New: 68 in `OpenPmsApiTests`, against the stand-in, whose bodies are read by the generated request types (`SecurityUsersTests` 23, `SecurityGroupsTests` 10, `SecurityPasswordTests` 10, `SecuritySettingsTests` 18, `SecuritySignInTests` 7, through the
real `ApiConnection`), without a database, so a routed writer that touches one fails; 18 in `SecurityRoutedWindowTests` (`ODOPTSTests`), the windows and signing in on a scratch database, where the checksums of the area's eight tables are the same after a save; 6 in `AccessUserTests` for
the fixes. `EveryWriter_IsRouted_Stopped_OrNamedHere` reads the six classes and fails for a write that is neither routed, nor stopped, nor in its list with a reason. No test sends, logs or shows a password but the start password
in its window. The tests of the fixes, and those of the review's findings, failed without them.

Gate of 2026-12-25, after the review and on `main` with LEGACY-LS4: a full build with analyzers and 29 suites, 7,659 tests, 7,477 passed, 182 skipped (galleries, devices), none failed. Among them:
`OpenPmsApiTests` 2,883, 24 skipped of 2,907; `UnitTests` 1,722, 3 skipped of 1,725; `UiRefreshTests` 507, 98 skipped of 605; `ODOPTSTests` 357, 5 skipped of 362; `ProjectFileTests` 171, 1 skipped of 172 (`DirectWriters.tsv` is
shorter by two); `MiddleTierMockTests` 152; `NoHqTests` 147; `M2MISCTests` 102; `WindowChecksTests` 31, 48 skipped of 79.

Not driven against the stand-in: the buttons of Report Setup, Dashboard Setup and Task Inboxes, whose saves are tested. The pictures: `SecurityRoutedGallery` (`OPMS_ROUTE_SECURITY_GALLERY`), G-ROUTE-SECURITY, Oryx User
Settings, and G-BADGE-PASSWORD, the window for a new password after a badge, at 100% and 150%.
