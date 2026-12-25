# ANS-ACCESS: start passwords, whole badge numbers, old Audit Trail entries, screenings

Built on the owner's answers (owner, 2026-12-23). This note says what the program does now.

## Start passwords

- A new user gets a start password unless one is typed: Add User, users made for providers, students, instructors, copied users, and the Central Manager's users. In the security windows, an empty password box asks
  whether to make one, also for a user who exists.
- It is random (the system's cryptographic generator), such as `Kdt4-Rfx7-Hpc3`: 12 letters and digits in three groups, without vowels and without characters that are taken for one another. It is strong whatever
  the settings ask for (`StartPasswords`).
- It is shown once, to whoever makes the user, in a window with Copy All; several users at once are one list (`StartPasswordL`). Only its hash is stored, and no log has it.
- It must be changed at the first log on, from the window and from the command line. A central user changes it in the Central Manager; until then a practice's program does not sign them in, and the sync of users brings the
  password and whether it must be changed together (`UserLogOn.ResetPasswordIfRequired`, `CentralPasswordReset`, `Userods.UpdateCEMT`).

## Blank passwords

- A new database opens as its first administrator, who has no password yet, without the log-on window; in that window a blank password signs them in too, but never over the Middle Tier. A database is new while no
  shown user has a password or a Windows account, domain login is off, and there is no patient. The rule is `Userods.GetFirstSecurityAdminUserNumNoPasswordNoCache`; who uses it:

  | Where | In a new database | In every other |
  |---|---|---|
  | The program's start (`FormOpenDental.LogOnOpenDentalUser`) | opens as the first administrator, who chooses a password when that is asked for (in `new-database.sql` it is) | domain login when it is on, else the log-on window |
  | A blank password (`Userods.CheckUserAndPassword`: the log-on window, Change User and signatures, the Middle Tier, the Central Manager) | signs in the first administrator, not over the Middle Tier | signs in nobody |
  | An administrator without a password, below (`Userods.GetAdminWithoutPassword`) | does not ask the first administrator; the Central Manager, whose own database has no patients, always asks | asks for a password at once |
  | Database Maintenance (`UserodWithoutPassword`) | does not name the first administrator | names every shown user without a password |

- In every other database an administrator without a password is let in while no administrator has a way to log on, so that somebody can manage the users: in the log-on window and in the Central Manager's, on a direct connection, never by a
  badge, for a signature or for Change User. A way to log on is a stored password the program can read, or a Windows account while domain login is on; hidden users do not count, nor in a practice's database the Central
  Manager's; a lock is over after minutes, so an administrator who is locked still counts, and does not get in. They must choose a password at once. Cancel logs nobody on and changes nothing. The save looks again, in one
  statement, so of two at the same moment only the first is let in, and the Audit Trail has a line (`Userods.GetAdminWithoutPassword`, `SetPasswordOfAdminWithoutPassword`, `UserLogOn.ResetPasswordIfRequired`).
- Another user without a password is told to ask their security admin. Database Maintenance names those users (`UserodWithoutPassword`, under Checks).
- Nobody can change their password to a blank one.
- When no administrator can log on for another reason: [Installing in an office](../admin/installing.md#users-and-passwords).

## Badges

- The whole number must match. Both numbers are compared without leading zeros and without blanks around them, digit for digit: `00012345` from the reader is `12345` or `00012345` in Edit User
  (`UserLogOn.GetBadgeCompared`). A number of zeros only is no badge.
- A swipe that finds only the end of its number at a user signs in nobody, and says that the whole number has to be entered, and how.
- Edit User and Setup, Security Badges: a card swiped in the Badge ID box fills it, in place of what was there (`BadgeSwipe`: 8 digits, each within a tenth of a second of the last). The text beside the box says "Swipe
  the card".
- Whether a badge alone signs in stays the practice's setting. A new database asks for the password too, as its first row already says; `InitSqlTests` checks it.

## New passwords

[The owner's answers of 2026-12-25](../decisions/owner-questions.md#passwords-a-badge-oryx-and-duplicates-in-the-audit-trail-2026-12-25), with the OpenPMS API or without it:

- **A new password is never the user name,** compared without case and without blanks around either, also where strong passwords are not asked for (`UserLogOn.GetRefusalOfPassword`): one's own, the one that must be changed at log-on,
  Edit User, Add User, Copy User, students and instructors, and the Central Manager's. Edit User compares the name and the password of the same save; a user who is only renamed keeps their password, which nobody can read. Signing
  in with one that is stored already works as before, and a start password is not compared, since nobody typed it.
- **After a badge alone,** a password that must be changed is asked for first (`UserLogOn.IsPresentPasswordAsked`, `SecurityL.AskNewPassword`), in the Change Password window that File, User Password opens. A wrong one counts as at the
  log-on window, and after five the user is locked (`UserLogOn.CheckPresentPassword`). Closing the window closes the program, as always; the text says to ask an administrator for a new password then. A user without a stored
  password is not asked for one. With a badge and a password nothing changes.

## Old Audit Trail entries

Backup, Remove Old Data: deleting Audit Trail entries needs Security Admin besides Backup, and those of the last 12 months stay, by the database server's clock. The Audit Trail then says `<number> Audit Trail entries up to
<date> deleted.`, also when the deletion stopped halfway (`SecurityLogs.DeleteBeforeDateInclusive`, `GetDeleteRefusal`, `DatabaseTime`). The box is greyed for a user without the permission.

## Screenings

Exams, cleanings and sealants ticked on a screening are made complete only by a user who can complete them in the Chart: Create Completed Procedure, with its date limit and the lock date
([owner, 2026-12-23](../decisions/owner-questions.md#card-payments-time-cards-accounting-and-screenings-2026-12-23)). Without it the screening is saved as filled in, a sealant that was planned stays planned, and the
user is told which procedures are not in the chart and why, in the words the program has for the OpenPMS API's refusals (`Screens.ProcessScreenChart`, `ScreeningApi.GetTextRefused`). Sealants to plan are planned as before.

## Tests

- **New:** `tests/ODOPTSTests/AccessAnswersTests` (21, the windows and saves) and `AccessAnswersRulesTests` (12, the rules), two in `tests/BPROCTests/ProcedureBugsDbTests` (screenings) and one in `tests/InitSqlTests`.
- **Failing first:** 19 of the 21 and one of the two screenings failed on the code before; the other three are the ordinary cases (a typed password, a new database, a user with the permission). The rules' tests use what is new.
- Changed with the rules: `AccessLogOnTests` (a badge's whole number; a blank password), `SecurityLogNoHashDbTests` (who deletes).
- **Gate** (2026-12-23): the full build with analyzers, then 30 suites: 7,911 tests, 7,704 passed, 204 skipped, 3 failed. `MiddleTierMockTests.MiddleTier_PathToError`: names `InsPlans.ThrowIfCannotDelete`, which is not of this package. `ProjectFileTests.DirectWrites_...`: two more writes to `userod` (the sync of central users, an administrator's first password) are not in
  `tests/ProjectFileTests/DirectWriters.tsv` yet. `ReleaseFlowTests.BuiltOwnFiles_...`: `opms_sip.dll`, which `tools/Build-Softphone.ps1` makes, was not built in this tree.
- **The window checks** (`WindowChecksTests`, opt-in) give the users of their copy of the database a password and start the program with it: groups A and J ran, with every start and log-on passed.
- `AccessNewPasswordTests` (`tests/ODOPTSTests`): the two rules about new passwords, through the windows.
- **Not tested by a run:** the badge reader itself, and the Central Manager's windows.

## After the update, an administrator checks

- **Administrators:** each has a password, or a Windows account while domain login is on. If none has, an administrator logs on with an empty box and chooses a password at once.
- **Database Maintenance:** the users named as having no password. Give each a start password in Edit User (Change Password, leave the box empty).
- **Badges:** each number is entered whole. Swipe each card once in the user's Badge ID box.
- **Central Manager:** sync the users after a new central user has changed the start password.
- **Backup, Remove Old Data:** who uses it for the Audit Trail has Security Admin.
- **Screenings:** who fills them in and completes work there has Create Completed Procedure.

## Release notes

In [the next version's release notes](../release-notes/next.md), "Signing in: start passwords, badges and old Audit Trail entries".
