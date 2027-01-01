# SIGNIN-1: what the Windows domain says of an account

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

The first piece of signing in with Windows accounts ([api-reads.md, section 8](../specs/api-reads.md#8-signing-in)). It only added: passwords of the program went on working until version 1.0, in which people sign in with Windows accounts only.

## What the program does now

One class asks the practice's domain (`WindowsAccountCheck`, `OpenPmsDentalBusiness/Misc/WindowsAccountCheck.cs`), for the two places that sign somebody in with a Windows account today:

- **Change User with "Use domain login"** (signature boxes, the ortho chart, a task). It knew only yes and no. Now it tells these apart:

  | The domain says | The person reads | Counts as a wrong attempt in Open PMS |
  |---|---|---|
  | right | - | no; earlier ones are forgotten as before |
  | wrong name or password | one text, also for an account that is linked to nobody | yes |
  | disabled, expired, or not allowed to sign in here or now | whoever looks after the Windows accounts can help | no |
  | password expired or to be changed | change it in Windows first | no |
  | locked in Windows | Open PMS cannot unlock it | no |
  | nothing | the domain could not be reached | no |

- **The program's start,** which signs in the Windows user who runs it. It asks first whether the account is active: not disabled, not locked, not expired. Anything else, no answer too, brings the log-on window. The Central Manager's start follows the same rule.

**One typed password is one question.** An account that is linked to no shown user is not asked about, nor is a blank password sent, nor anything while the user is locked in Open PMS.

## How it asks

| Computer | Way | What it can tell |
|---|---|---|
| in the domain of the login path | Windows' sign-in as a network client (`LogonUser`, `LOGON32_LOGON_NETWORK`): one call, and [Windows keeps nothing of it](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-logonuserw) on the computer | everything in the table |
| any other | one bind to the domain's server, with named options. Before, without options, several ways could be tried in turn | right, wrong, or no answer |

A computer of the domain is one of the conditions of the change (8.5), so the second way ends with it.

**Never this computer's own accounts:** Windows can fall back to an account of the computer, or to Guest, for a domain it does not know. So it is asked only with the computer's own domain, and an answer for an account of the computer or for Guest counts as wrong.

The state without a password comes from the account's attributes `userAccountControl`, `msDS-User-Account-Control-Computed` (whether a lock still holds) and `accountExpires`, read with the Windows account that runs the program. What cannot be read is "no answer" and never "active".

## A user without a link

"None" in the list of accounts (Edit User, and the Central Manager's) stores a blank. It stored the domain's identifier with a backslash and no name, which counted as a Windows account wherever only "not blank" was asked. Such rows stay; every place that reads the link asks `DomainLogin.IsLinked`, to which an identifier without a name is no link: whether an administrator has a way in, whether a database is new, whether a badge needs a password, the check of Database Maintenance, and how the API is told that somebody signed in.

## Windows Accounts: all users in one window

Security's menu, [the design](../specs/windows-accounts-window.md). `WindowsAccountList` (Business) has the rules, the texts and the saving, `FormWindowsAccounts` the window. The domain's accounts come with one question
(`IDomainDirectory.GetAccounts`), in the background (`ScreenLoader`). `SecurityLogs.GetLastWindowsSignIns` reads the last sign-in of each user from the Audit Trail's lines, which `AccessLog.WindowsSignIn` writes: one more direct read of
`securitylog`, since the Audit Trail is still read from the database and the OpenPMS API has no operation for it. A link made or taken away leaves a line there (`AccessLog.WindowsAccountChanged`), from Edit User too.

## Badges

[The design](../specs/api-reads.md#84-badges) (owner, 2026-12-27). A swiped badge of somebody who is linked to a Windows account signs them in only while that account is active:

- `UserLogOn.CheckBadge` finds the user in the database, as before. One who is linked to an account of the practice's domain (`DomainLogin.IsOfPracticeDomain`), with domain login on, needs no password, with eClinicalWorks neither.
- **Anybody else's badge works as before,** until people sign in with Windows accounts only. `DomainLogin.IsWindowsAccountsOnly` is the one switch for that, on since version 1.0: with it, a badge without a linked account ends at the same
  moment as the passwords. `AccessBadgeTests` has both states.
- `UserLogOn.CheckBadgeAsync` then asks the domain, at every swipe, whether the account is active. Off, expired, locked or gone: the badge does not work, with the reason. No answer, or none within ten seconds: nobody is signed in,
  and the text says to sign in another way. Where Change User offers "Use Windows (domain) login", it is ticked.
- **With Windows accounts only** the window says "Windows password" and "Type my Windows account", and a refusal adds that the old Open PMS password is not meant (`FormLogOn.ShowWindowsAccountTexts`, `WindowsAccountCheck.GetText`).
  It gets as much wider as the longer labels need. The other state keeps its words and places.
- **The log-on window goes on** while both are asked (`ScreenLoader`): "Checking your badge..." stands where "or swipe your badge" was. OK gives the badge up. The card's numbers are taken out of the password box at once, and put
  back when no user has that badge.
- None of it counts as a wrong attempt, and no message names the user.
- **With "badges require a password"** (Global Security Settings) a badge only picks the name, as before. It signs nobody in, so the domain is not asked.
- **One badge, one user:** `UserRules.GetRefusalOfBadge` refuses a number that another shown user has, with that user's name, in Edit User, Add User, Security Badges and where a user is stored; also when a hidden user is shown again
  with a number that somebody else has got since. Where the users are saved through the OpenPMS API, the API refuses it (`badge_in_use`). Two users who share a number already are signed in neither, as before.

Before that release every badge's user has to be linked ([Windows Accounts](../how-to/link-users-to-windows-accounts.md)).

## No password in any window

With Windows accounts only (`DomainLogin.IsWindowsAccountsOnly`, on since version 1.0) nobody has a password of Open PMS, so no window asks for one or shows one ([api-reads.md, 8.6](../specs/api-reads.md#86-what-goes)):

| Window | Then |
|---|---|
| File | without User Password |
| Edit User, Add User | without Create or Change Password and Require Password Reset. The Windows account is always there |
| Copy User | makes the copy at once. It has no Windows account until one is entered, so nobody can sign in with it |
| Provider Setup, Create Users | shows no list of start passwords |
| Edit Provider (dental school), Student Edit | without the password and what is said about it |
| Global Security Settings | without the three rules for passwords, which are the domain's then and stay stored as they are, and without the two switches of Domain Login, which are always on. The domain's path stays; this computer's own domain is offered once when the box is empty |

**The OpenPMS API is told nothing about a password** of a new user, a copied one, a provider's or a student's. Its specification still asks for one; the switch goes on only with the version that takes a new user without.
Create Users then can't show the API that a repeated request is its own. When an answer was lost, the API refuses the providers whose users it had made already, and the program sends the others once more.

Only where the program stores a new user itself they still have a random password, told to nobody and not to be changed: an older version would let a blank one in (`StartPasswords`).

## Not proven yet

No real domain was asked for this, by a test or otherwise. What has to be tried on a test domain, first of all how often the domain counts one wrong password: [windows-sign-in-test.md](../develop/windows-sign-in-test.md).

## Tests

- `tests/SignatureTests/DomainLoginTests.cs`: `WindowsAccountCheckTests` (6: Windows' errors, the texts, blanks, no answer, the account's attributes, names in a filter), and in `DomainLoginSwitchTests` the account linked to nobody, one question for each password, and what counts as an attempt.
- `tests/ODOPTSTests/AccessLogOnTests.cs`: `Startup_OnlyAnActiveAccount_IsSignedInWithoutAsking`.
- `tests/SignatureTests/WindowsAccountListTests.cs`: what is said of each user, what is marked, what is proposed, the line at the top. `tests/ODOPTSTests/WindowsAccountsWindowTests.cs`: each click with its question, its save and its line; a change on
  another computer; the same through the OpenPMS API. `tests/UiRefreshTests/WindowsAccountsGallery.cs` draws the window.
- `tests/ODOPTSTests/AccessAnswersTests.cs`: `WindowsAccountsOnly_NoWindowHasAPassword`, and in `AccessSettingsTests.cs` `WindowsAccountsOnly_TheRulesForPasswordsStayAsTheyAre`; what is sent in `SecurityRoutedWindowTests.cs` and in `SecurityUsersTests` (`tests/OpenPmsApiTests`); the File menu in `StartWithoutDatabaseTests` (`tests/OpenPmsApiTests`).
- `tests/ODOPTSTests/AccessBadgeTests.cs`: each answer of the domain, silence, a user without a link, another domain, the window while it asks, and a number that two users would share.
- An identifier without a name: `AnIdentifierWithoutAName_IsNoLink`, and lines in `AccessAnswersRulesTests` (an administrator's way in, a new database) and `AccessUserRulesTests` (a badge).

The tests give the program a directory of their own (`DomainLogin.Directory`). The program has no setting that would.
