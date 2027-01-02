# BUGS-ACCESS: signing in, users, security settings, providers and clinics

Fixes of the owner's rule of 2026-12-22, "fix all bugs as you find them", in the windows and rules that decide who signs in and what they may do. This note says what the program does now. The Central Manager has left the source since
([central-manager-removal.md](../specs/central-manager-removal.md)): what is said of it here is history, and its users, its groups and its lock are changed in the program like all others.

## Signing in

| What | The program now | Where | Tests (`tests/ODOPTSTests`) |
|---|---|---|---|
| Domain sign-in at program start | signs in the Windows user who runs the program, when their domain is the one at the domain login path and the domain says that their account is active ([SIGNIN-1](SIGNIN-1.md)); else the log-on window. The user the Central Manager passes on is signed in when it is that same Windows user | `DomainLogin.GetStartupUsers`, `GetStartupDomainUser`, `FormOpenDental` | `AccessLogOnTests.Startup_...` (6) |
| Domain sign-in of the Central Manager | follows the same rule, and is off when domain login is off | `Userods.GetDomainUsers`, `DomainLogin.GetStartupUsers` | the same five and `Startup_OnlyAnActiveAccount_...` |
| Badge | signs in one user who is shown and not locked, and has the whole number ([ANS-ACCESS](ANS-ACCESS.md)); a number that more than one shown user has signs in nobody and says why. `0` is no badge | `UserLogOn.CheckBadge`, `Userods.GetUsersByBadgeId`, `FormLogOn` | `AccessLogOnTests.Badge_...` (7) |
| Password | a stored one the program cannot read is never blank; who can log on with a blank one: [ANS-ACCESS](ANS-ACCESS.md) | `Authentication.CheckPassword` | `AccessLogOnTests.Password_...` (5) |
| Password an administrator asks to change | the new password and "done" are stored in one save. A save that fails keeps the old password and asks again next time. Cancel changes nothing, signs nobody in and closes the program | `UserLogOn.ResetPasswordIfRequired`, `FormOpenDental` | `AccessLogOnTests.PasswordReset_...` (4) |
| Last sign-in, new password, badge, inbox, unlock | each writes its own columns only | `Userods` | `AccessLogOnTests` (4), `AccessUserTests` |
| Clinic at log-on | a user restricted to clinics starts in one of theirs: the last used, else their default clinic, else the first | `Clinics.LoadClinicNumForUser` | `AccessProviderClinicTests.Clinics_AtLogOn_...` |

## Users and groups

| What | The program now | Where | Tests |
|---|---|---|---|
| Edit User, Save | writes what was changed in the window; what another computer changed meanwhile stays. The user's provider is written only when the user is given another one or none, and then only its instructor mark. A hidden provider or employee stays with the user | `FormUserEdit`, `Userods.UpdateChanged`, `Providers.ClearIsInstructor`; the Central Manager's Edit User | `AccessUserTests.EditUser_...` (10) |
| Edit User, Unlock | forgets the failed attempts; what was typed in the window waits for Save | the same | the same |
| Edit User, DoseSpot IDs | an ID another user has is asked about before anything is saved; clearing the default ID keeps those of the clinics, and OK in the window with an ID for each clinic keeps those of clinics it does not show; no empty row is stored; IDs are stored and compared without blanks around them | `FormUserEdit`, `DoseSpot` | the same |
| Edit a student or an instructor | an empty password box keeps the password, as the window says | `Userods.UpdateNameAndPassword`, `FormProvStudentEdit`, `FormProvEdit` | `AccessUserTests.Student_...`, `Instructor_...` |
| Audit Trail, under Security Admin | a password changed (never the password); a user hidden, shown, unlocked, copied; a user group added, renamed, deleted; Set All, Set None; each changed setting of Global Security with its old and new value ("Lock includes administrators" in Preferences under the global lock's own permission, as its window logs it) | `AccessLog`, `SecuritySettings` | `AccessUserTests`, `AccessSettingsTests` |

## Settings

| What | The program now | Where | Tests (`AccessSettingsTests`) |
|---|---|---|---|
| Preferences, Enterprise - General | the settings Global Security has too, and the lock's Change button, need Security Admin here as there; they are logged, and strong passwords turned off asks and takes the users' marks off | `UserControlEnterpriseGeneral`, `SecuritySettings` | `EnterpriseGeneral_...` (3) |
| The global lock under the Central Manager's lock, until it was gone | could not be changed in either window that shows it, nor in Global Lock itself, which reads the setting again at Save | `UserControlEnterpriseGeneral`, `FormSecurityLock`; `FormGlobalSecurity` as before | `EnterpriseGeneral_UnderTheCentralLock_...` (2), `SecurityLock_UnderTheCentralLock_...`, `GlobalSecurity_UnderTheCentralLock_...` |
| Global Security | any change reaches the other computers; the monthly backup reminder is touched only by its own box | `FormGlobalSecurity` | `GlobalSecurity_...` (5) |
| Kiosk Manager | the closing password is shown to and changed by users with Setup; everything else is for all | `FormTerminalManager` | `KioskManager_...` (2) |

## The Central Manager's push

Tests: `CentralPushTests` (10), the tool's own code from one scratch database into a second.

- **Users:** the push writes the user name, the password, whether it is strong and must be changed, and whether the user is hidden (`Userods.UpdateCEMT`; the columns of `Userod` that are not marked `IsNotCemtColumn`). The
  domain user is written only while the tool's domain login is on, because its Edit User shows it only then. The rest is the practice's own, and a user new in the practice starts without it. Two user names that differ in
  capitals only are a conflict, as in Edit User.
- **Permissions:** only the difference is written, in both grant tables, new grants first (`CentralGroupPermissions.Sync`): the tables have no transactions.
- **Memberships:** the push is about the tool's groups. A central user in a practice's own group stays in it (`UserGroupAttaches.GetForCEMTUsersAndUserGroups`).
- **A deleted group** goes with its memberships and grants (`UserGroups.DeleteNoCache`). The practice's own users who are then in no group are named in the result; nobody is put in another group.
- **The lock:** the date is stored as Global Lock stores it. Pushing the lock alone now compares the practice's sync code, as the other two pushes do.

## Restriction to clinics

Restricted means the clinics chosen for the user, with or without a default clinic (`Clinics.GetForUserod`, `GetAllForUserod`; the names in alerts and logs, `RecordNames`). What each user sees, with clinics A and B shown and C hidden:

| Restricted | Default clinic | Clinics chosen | Sees |
|---|---|---|---|
| no | none or A | none, or A left from before | all and headquarters |
| yes | A | A | A |
| yes | A | A, B, C | A, B |
| yes | A | none | none |
| yes | none | B | B |
| yes | none | none | none |

- With clinics turned off nobody is restricted.
- Logging off, and logging on, forgets the clinic that the user before chose in the menu (`Clinics.LogOff`, `LoadClinicNumForUser`): it was kept beside the user's own and came first.
- Database Maintenance gives a restricted user without a valid default clinic one of their clinics and keeps the restriction; a user without any is named in its log.
- Edit User shows the clinics of a restricted user without a default clinic, and asks for a default before it saves.
- Edit User keeps a user's clinics that are hidden now, and a restriction without any clinic; with clinics turned off it leaves both alone. A restriction ends when **All** is chosen as the default clinic, or
  when the last clinic is taken away and the question that follows is answered with Yes.
- The OpenPMS API's session of a restricted user without a clinic names none.

Tests: `AccessProviderClinicTests` (`Clinics_...`, `RecordNames_...`, `DatabaseMaintenance_...`, `EditUser_...`, `ApiSession_...`), `OpenPmsApiTests.RecordNamesTests`.

## Providers and clinics

- With dental schools on, Provider Setup writes its line for students and instructors too ("Provider: ... added.", "... edited."), whichever permission let the user in. Before, only somebody with Provider Edit left one, and a student's never.
- Edit Clinic stores the clinic's own values of three preferences once a new clinic has its number, and tells the other computers (`FormClinicEdit.SaveSpecialtiesAndPrefs`). Before, a new clinic's went to `ClinicNum` 0, which is read for claims and patients without a clinic.
- Dashboard Setup: Set All asks for Security Admin, as Allowed does. Where a practice has no dashboard of its own, opening the window no longer gives the selected group all of them; whoever has Setup alone allows a new dashboard for the group that is selected, and nothing else.
- Edit Provider keeps a provider's clinics that are hidden. When a user who is restricted to clinics chooses none for a provider who works in every clinic, the provider goes on working in the clinics this user does not see.
- In the windows of students and instructors, the user name and password of a user with Security Admin are changed only by a user who has it, and a new one is not put in a group that has it.

| What | The program now | Where | Tests (`AccessProviderClinicTests`) |
|---|---|---|---|
| Provider Setup | writes nothing when it opens; the order is numbered when a provider is moved, and then only the order is written | `FormProviderSetup`, `Providers.UpdateItemOrders` | `ProviderSetup_Opened_...` |
| Create Users | looks at each selected provider for a user they already have | the same, `Providers.IsAnyAttachedToUser` | `CreateUsers_...` |
| Hide a provider | the future schedule is removed once the provider is saved as hidden | `FormProvEdit` | `ProviderHidden_...` |
| Students' colours in bulk | the selected students, and only the colours | `FormProvStudentBulkEdit` | `StudentsInBulk_...` |
| Edit Clinic from the Setup Wizard and from the DoseSpot window | saves the specialties too | `FormClinicEdit.SaveSpecialties` | `EditClinic_...` (2) |
| The clinics of the Setup Wizard | those of the user, as in the Clinics window, and the ones just added; its status counts the user's own. The list of the DoseSpot window did so already | `UserControlSetupWizClinic`, `SetupWizard.ClinicSetup` | `SetupWizard_...` (2) |
| Edit Clinic, specialties that the OpenPMS API refuses after the clinic was saved | the message says why, and that the clinic was saved without them | `FormClinicEdit.SaveSpecialtiesAndPrefs`, `SetupSaveL.TrySaveAfter` | `EditClinic_WithSpecialtiesRefused_...` |
| A list of grants handed to `GroupPermissions.HasPermission` | only the user's own grants of that permission count, and the list is not changed | `GroupPermissions` | `HasPermission_...` |
| `Clinics.Delete` (no window uses it) | a clinic that cannot be deleted is left as it is | `Clinics` | `ClinicThatCannotBeDeleted_...` |

## Left

- What the owner decided about start passwords, blank passwords, badges and old Audit Trail entries is built in [ANS-ACCESS](ANS-ACCESS.md).
- The rest of the area is saved by the OpenPMS API's operations, which take these rules over ([the plan](../specs/api-migration.md)).

## Tests

- **New:** 65 tests in `tests/ODOPTSTests` (`AccessLogOnTests` 26, `AccessUserTests` 15, `AccessProviderClinicTests` 14, `AccessSettingsTests` 10), on its scratch database, which the run drops. The windows are driven unseen
  (`AccessRig`), and their questions answered.
- **Failing first:** 49 of the 65 failed on the code before the fixes. The other 16 are the ordinary cases, which passed before and pass now: the right password, one of an older kind, none, the lockout, a weak password
  changed at log-on, a user's own badge, the Windows user of the domain, the same user from the Central Manager, a password change that was asked for, clinics turned off.
- Changed with the rules: `RecordNamesTests` (a restricted user without a default clinic) and `ChartAndMainWindowWiringTests` (the call at program start).
- **Gate** (2026-12-23): the full build with analyzers, then 27 suites: 7,247 tests, 7,048 passed, 197 skipped, 2 failed. `ProjectFileTests.DirectWrites_AreExactlyThoseOfTheList_WhichOnlyGetsShorter`: the writes
  added and removed here are not in `tests/ProjectFileTests/DirectWriters.tsv` yet, which is written anew for all the bug tracks together. `M2MISCTests.Cancel_RunParallelPool_...` waits for a pool of threads to stop,
  touches nothing changed here, and passed when run again alone.
- **Not tested by a run:** a real domain (the rule is tested, the directory is not asked), the badge reader's keys, and closing the program after Cancel at a password change.

## After the update, an administrator checks

- **Badge numbers, in Edit User:** each user has their own, entered whole, as the badge has it. Users who share a number log on with a password until it is corrected.
- **A user who cannot log on any more:** their stored password cannot be read. Give them a new one in Edit User.
- **Tools, Database Maintenance:** the lines about users restricted to clinics. Give each user it names their clinics and a default clinic in Security.
- **Preferences, Enterprise - General:** who sets the password and log-off settings there needs Security Admin.
- **Kiosk Manager:** who changes the closing password needs Setup.
- **Students and instructors:** each has a password.
- **The Central Manager with domain login:** each central user opens the practices under their own Windows account.

## Release notes

In [the next version's release notes](../release-notes/next.md), "Who may do what, and rules" and "Setup and the program itself".
