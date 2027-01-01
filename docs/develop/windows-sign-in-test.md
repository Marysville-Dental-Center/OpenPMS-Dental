# Signing in with Windows accounts: what to try on a test domain

The program's tests ask a directory of their own, never a real one. This list is what only a real domain can show. Run it once on a **test domain with made-up accounts** before a release that depends on it, and again when `WindowsAccountCheck.cs` changes. Never on a practice's domain: some steps lock accounts.

Design: [api-reads.md, section 8](../specs/api-reads.md#8-signing-in). What is built: [SIGNIN-1](../port-notes/SIGNIN-1.md).

## What is needed

- A domain with **two** domain controllers, and a lock after 10 wrong passwords, for 15 minutes.
- Computer A, in the domain. Computer B, in no domain, with the domain's DNS server. On both the program, connected to an OpenPMS API server of its own, with made-up data.
- In the program: the domain's path (Global Security Settings). Domain login needs no switch any more: people sign in with Windows accounts only.
- Accounts, each linked to a shown user of the same name (Edit User): `t-good`, `t-off` (disabled), `t-gone` (expired yesterday), `t-old` (password expired), `t-new` (must change the password at the next sign-in), `t-hours` (may not sign in at this hour), `t-lock` (to be locked). `t-free` is linked to nobody.
- On computer A also a **local** account `t-local` with the password `Local-Only-1`, and a domain account `t-local` with another password, linked to a user.

## Reading the domain's counter

Each domain controller has its own count, and they do not copy it to each other. The one with the PDC emulator role gets every wrong password as well. So read all of them, before and after each step:

```powershell
Import-Module ActiveDirectory
foreach($server in (Get-ADDomainController -Filter *).HostName) {
	Get-ADUser t-good -Server $server -Properties badPwdCount,badPasswordTime,LockedOut |
		Select-Object @{n='Server';e={$server}},badPwdCount,@{n='Last';e={[DateTime]::FromFileTime($_.badPasswordTime)}},LockedOut
}
(Get-ADDomain).PDCEmulator
```

The count that matters is the one of the PDC emulator, since it decides on the lock.

- **Use a wrong password that the account never had.** The domain does not count one of the account's last two former passwords.
- A right sign-in sets the count back to 0.
- Beside the count, the controller's security log says how the question came: event 4771 or 4776, one line for each question.

## The tries

"Change User" is the one of a procedure's signature box. It asks for the Windows account.

| | On | Do | Expected |
|---|---|---|---|
| 1 | A | Change User, `t-good`, a wrong password, **once** | The text for a wrong name or password. **The count goes up by exactly 1** |
| 2 | B | the same | the same |
| 3 | A, B | Change User, `t-good`, the right password | Signs. The count is 0 |
| 4 | A | `t-good`, wrong five times, then the right one | The sixth is refused as locked in Open PMS, and the count stays at 5: the domain was not asked |
| 5 | A | `t-off`, `t-gone`, `t-old`, `t-new`, `t-hours`, each with the right password | The text of its own for each; `FailedAttempts` of the user stays 0 |
| 6 | A | the same five, each with a wrong password | Write down what Windows says. It may name the state without the right password; that is acceptable, since only accounts linked to a user are asked about |
| 7 | A | Lock `t-lock` with 10 wrong passwords at Windows' own sign-in screen, then Change User with the right one | "Locked in Windows"; `FailedAttempts` stays 0 |
| 8 | A | `t-free` with its right password, and with a wrong one | The text for a wrong name or password both times, and **no** event at any controller |
| 9 | A | `t-local` with `Local-Only-1` | Refused: the computer's own account does not count |
| 10 | A | Both controllers off the network, then `t-good` with the right password | "The domain could not be reached", and how many seconds it took. `FailedAttempts` stays 0 |
| 11 | A | A new sign-in to Windows as `t-good` with the controllers still off, after 3: is anything of the program's check kept? | Only what Windows' own sign-in kept before. An account that has only ever signed in to the program (use a new one) cannot sign in to Windows |
| 12 | A | Start the program in the Windows session of `t-good` | Signed in without asking; the Audit Trail has the line |
| 13 | A | Disable `t-good` while its Windows session is open, start the program again. The same with it locked, and with it expired | The log-on window each time |
| 14 | A | 12 with the login path of a part of the domain in which `t-good` is not | Signed in: the whole domain is searched |
| 15 | A | 12 in a domain where "Pre-Windows 2000 Compatible Access" has no members | Write down whether the state can still be read. If not, the log-on window comes, and the guide has to say so |
| 16 | A | Security > Windows Accounts, with every account above linked to a user, and a domain of more than 1000 accounts | Each account's state is right (`t-off`, `t-gone` switched off; `t-lock` locked while the lock holds), nobody is missing, and no count goes up. Write down how many seconds it took |
| 17 | A | Give `t-good` a badge and swipe it in the log-on window. Then disable the account, lock it, and let it expire, with a swipe after each | Signed in; then refused each time, with the reason. No count goes up |
| 18 | A, B | A swipe with both controllers off the network; on B, and on A in a Windows session of a local account, a swipe with them on | "The Windows domain can't be reached" within about ten seconds, and the window can be used meanwhile. On B and with the local account: write down whether the state can be read; if not, the same text |
| 19 | A | Try 12 with three accounts of their own Windows sessions: one that **never expires** (a new account's ordinary setting), and two that expire on different days next year | Signed in without asking, all three. The time of expiry is a number in two halves, and what a computer makes of it depends on its bits, so one account proves nothing for another |

## When try 1 or 2 counts more than 1

Then one of our questions is several to the domain, and the way has to change before the release. The candidates, each tried the same way (1, 3, 5, 9, 10):

1. `LogonUser` with `LOGON32_PROVIDER_WINNT40` in place of the default: one protocol only (NTLM). Not possible where NTLM is turned off.
2. One LDAP bind (`System.DirectoryServices.Protocols.LdapConnection`) with one named method. The reason of a refusal is then in the server's message.

Microsoft describes [one sign-in that counted as two](https://support.microsoft.com/en-gb/topic/single-logon-attempt-is-counted-as-two-logon-attempts-in-active-directory-in-windows-server-2012-b66ae65c-e5ae-d3b3-3fc6-f7aa87472ed3) with older servers, so it is no idle question.

## What to write down

The date, the Windows versions of the controllers and the computers, and for each try the answer, the counts before and after, and the events. No names of a practice, a person or a real server. The result goes into [SIGNIN-1](../port-notes/SIGNIN-1.md), "Not proven yet".
