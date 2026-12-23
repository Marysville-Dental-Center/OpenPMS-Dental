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

- A blank password signs in one user only: the first administrator of a database in which no shown user has a password, so that a new database can be opened
  (`Userods.GetFirstSecurityAdminUserNumNoPasswordNoCache`), and never over the Middle Tier. The rule is in `Userods.CheckUserAndPassword`, which the log-on window, the change of user for a signature, the command line, the
  Middle Tier and the Central Manager all use.
- Another user without a password is told to ask their security admin. Database Maintenance names those users (`UserodWithoutPassword`, under Checks).
- Nobody can change their password to a blank one.
- When no administrator can log on: [Installing in an office](../admin/installing.md#users-and-passwords).

## Badges

- The whole number must match. Both numbers are compared without leading zeros and without blanks around them, digit for digit: `00012345` from the reader is `12345` or `00012345` in Edit User
  (`UserLogOn.GetBadgeCompared`). A number of zeros only is no badge.
- A swipe that finds only the end of its number at a user signs in nobody, and says that the whole number has to be entered, and how.
- Edit User and Setup, Security Badges: a card swiped in the Badge ID box fills it, in place of what was there (`BadgeSwipe`: 8 digits, each within a tenth of a second of the last). The text beside the box says "Swipe
  the card".
- Whether a badge alone signs in stays the practice's setting. A new database asks for the password too, as its first row already says; `InitSqlTests` checks it.

## Old Audit Trail entries

Backup, Remove Old Data: deleting Audit Trail entries needs Security Admin besides Backup, and those of the last 12 months stay, by the database server's clock. The Audit Trail then says `<number> Audit Trail entries up to
<date> deleted.`, also when the deletion stopped halfway (`SecurityLogs.DeleteBeforeDateInclusive`, `GetDeleteRefusal`, `DatabaseTime`). The box is greyed for a user without the permission.

## Screenings

Exams, cleanings and sealants ticked on a screening are made complete only by a user who can complete them in the Chart: Create Completed Procedure, with its date limit and the lock date
([owner, 2026-12-23](../decisions/owner-questions.md#card-payments-time-cards-accounting-and-screenings-2026-12-23)). Without it the screening is saved as filled in, a sealant that was planned stays planned, and the
user is told which procedures are not in the chart and why, in the words the program has for the OpenPMS API's refusals (`Screens.ProcessScreenChart`, `ScreeningApi.GetTextRefused`). Sealants to plan are planned as before.

## Tests

- **New:** `tests/ODOPTSTests/AccessAnswersTests` (17, the windows and saves) and `AccessAnswersRulesTests` (9, the rules), two in `tests/BPROCTests/ProcedureBugsDbTests` (screenings) and one in `tests/InitSqlTests`.
- **Failing first:** 16 of the 17 and one of the two screenings failed on the code before; the other two are the ordinary cases (a typed password, a user with the permission). The rules' tests use what is new.
- Changed with the rules: `AccessLogOnTests` (a badge's whole number; a blank password), `SecurityLogNoHashDbTests` (who deletes).
- **Gate** (2026-12-23): the full build with analyzers, then 30 suites: 7,861 tests, 7,655 passed, 204 skipped, 2 failed. `ProjectFileTests.DirectWrites_...`: one more write to `userod` (the sync of central users) is not in
  `tests/ProjectFileTests/DirectWriters.tsv` yet. `ReleaseFlowTests.BuiltOwnFiles_...`: `opms_sip.dll`, which `tools/Build-Softphone.ps1` makes, was not built in this tree.
- **Not tested by a run:** the badge reader itself, and the Central Manager's windows.

## Before and after the update, an administrator checks

- **Before:** at least one administrator has a password ([how](../admin/installing.md#users-and-passwords)), and who else has none.
- **Database Maintenance:** the users named as having no password. Give each a start password in Edit User (Change Password, leave the box empty).
- **Badges:** each number is entered whole. Swipe each card once in the user's Badge ID box.
- **Central Manager:** sync the users after a new central user has changed the start password.
- **Backup, Remove Old Data:** who uses it for the Audit Trail has Security Admin.
- **Screenings:** who fills them in and completes work there has Create Completed Procedure.

## For the release notes

- New users get a random start password, shown once, which they must change at the first log on.
- Every user needs a password: a blank one works only for the first administrator of a new database. Database Maintenance lists users without one.
- Badges: the whole number of the card must be entered. Swipe the card in Edit User to fill the box.
- Deleting old Audit Trail entries needs Security Admin, keeps the last 12 months, and is itself logged.
- Screenings: completing procedures needs the same permission as in the Chart.
