# Windows Accounts: every user with their Windows account, in one window

Status: built, in version 1.0; its gallery is [approved](../decisions/owner-questions.md). Part of [signing in with Windows accounts only](api-reads.md#85-the-first-sign-in-and-the-day-of-the-change), steps 3 and 4 of 8.5
([port note](../port-notes/SIGNIN-1.md)). For administrators: [Link users to their Windows accounts](../how-to/link-users-to-windows-accounts.md).

**The job.** Before a practice signs in with Windows accounts only, an administrator sees to it that each person's user is linked to their account, and that the link works. Later the same window answers "who has no account yet?" and
"whose account was switched off?".

## Where it is

| Place | What it does today | With this design |
|---|---|---|
| **Setup > Users and Security > Security > Edit User** | the Windows account of one user, picked from the domain's list | stays: a new user gets their account where everything else of them is entered |
| **Security > Global Security Settings** | turns domain login on, with the domain's path | stays: a setting of the practice, not of a user |
| **Security's menu, Windows Accounts** | - | the new window, beside Global Security Settings |

**Rejected:**
- *Columns in Security's list of users:* the list stands beside the permissions and has no room for a state and a reason. The domain would be asked each time somebody opens Security, and the Central Manager shows the same list.
- *An entry in the Setup menu:* whoever links accounts is in Security already, and needs its permission.
- *A report:* nothing can be linked in one.

It opens for users with Security Admin, as Security does. While domain login is off or has no path, the menu item says that this is set in Global Security Settings first.

## The window

An ordinary window. **At the top** a line that counts: how many of the shown users are linked, and how many administrators with an active account have signed in with it. With fewer than two it adds: "Two are recommended: with one alone, nobody else can let people in." Beside it **Only what needs a look**.

**The list** has every shown user, and hidden ones only when they still have a link. It opens at once with what the database knows; the domain is asked in the background ("Asking the domain...").

| Column | |
|---|---|
| User | the name in Open PMS |
| Name | of the employee, else of the provider |
| Admin | X for Security Admin |
| Windows Account | the account's name; "No account" for none, also for a user stored with the domain's identifier and no name |
| In Windows | Active, Switched off (disabled or expired), Locked, Not found, Not known |
| Last Signed In with It | the last time that the program signed this user in by itself, from the Audit Trail; "Never yet" for a link that was not used so, or "None since" a date when whoever answers has seen sign-ins only since then. It is no obstacle: where all share one Windows account, nobody can sign in that way |
| To Look At | one sentence, below; yellow for those that need somebody |

| To Look At | When | Yellow |
|---|---|---|
| Same name in Windows: jsmith (Jordan Smith) | not linked, and exactly one active account that nobody has fits | |
| Also linked to Front2 | two users have one account. Whoever uses it can choose between them when the program starts | yes |
| This user is hidden, but still linked | if the account's name is given to somebody else later, that person would be this user | yes |
| Switched off in Windows; Locked in Windows; The domain has no such account | as the domain says | yes |
| Linked to an account of another domain | the link has another domain's identifier, and signs nobody in | yes |

**The same name** is: the account's name is the user's, or the account's display name is the user's, or that of their employee or provider (first name, last name). When two users fit one account, or two accounts one user, nothing is proposed.

**Buttons** under the list:

- **Link to Same Name:** links the selected users that have a proposal, after one question that names each user with their account. Nothing is ever linked without this click.
- **Choose Account:** the list of the domain's accounts that Edit User has, for one user; a double-click does it too. An account that another user has is linked only after a question that says what it means.
- **Remove Link:** for one user, after a question. It says so when the user has no password either, since nobody could sign in as them then. With Windows accounts only it says so for every user, since a password that is still stored signs nobody in.
  Before the only shown administrator with an account of the domain loses it, a warning with No as its default asks first (`WindowsAccountList.IsLastAdmin`), as Edit User does for None, Hidden and another user group.
- **Refresh, Close.**

Each click saves at once, so that there is nothing to lose when the window is closed.

## Saving

A link is saved as Edit User saves it: `saveUserod` with `DomainUser` alone once users are saved through the OpenPMS API, else the one column that changed. The user is read again before; when somebody else has changed the link meanwhile, nothing is
saved, and the window says so and shows the list anew. **The Audit Trail gets a line for each link made or taken away,** also from Edit User, which wrote none: "UserNum 12: Windows account linked", "UserNum 12: Windows account link removed", under Security Admin, without the account's name.
A change from one account to another is "linked"; between a blank and the domain's identifier without a name there is no line. A new user made with a link gets one too.
Through the API it is the API that writes it (`saveUserod` with a `DomainUser` that changes, for one with a name or for none), never both.

The window never asks for a password, and no question to the domain in it counts as an attempt.

## What it reads

| What | From |
|---|---|
| The users, employees, providers, permissions | the lists in memory |
| The domain's accounts with their state | one question for the whole domain (`IDomainDirectory.GetAccounts`); a linked account whose state is missing in the answer is asked for by itself |
| The last sign-ins | the Audit Trail's lines of a sign-in by itself (`SecurityLogs.GetMany`), with a time only for each user |

Once people sign in with Windows accounts only, the last sign-ins come from the OpenPMS API: the start of each linked user's newest session (`listAuthSessions`). It doesn't say since when it knows sessions, so a user
without one has "Not known", as everybody has when it can't be asked; the accounts are shown and linked all the same.

Both of the last two in the background. When the domain does not answer, the list stays with "Not known", the line at the top says why, and links can still be taken away.
