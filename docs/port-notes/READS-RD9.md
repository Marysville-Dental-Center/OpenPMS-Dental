# READS-RD9: signing in, the update, backup, plug-ins and the settings without the database

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

What these parts ask the database today, what the service answers in its place, and what ends in the program. For the package RD-9 of [reading through the OpenPMS API](../specs/api-reads.md#11-order-and-packages); the decisions are in its sections
[6](../specs/api-reads.md#6-when-the-api-is-away), [8](../specs/api-reads.md#8-signing-in) and [9](../specs/api-reads.md#9-what-else-needs-the-database). Section 7 says what is built. It is on since version 1.0.

**Compared:** the program at `d2a3a9fd5` with OpenPMS-Dental-API's specification at `155edd6a` (2026-12-29). By reading only: nothing was run or measured, and the service's code was not read. No release of the service has the operations of sections 2, 3 and 5 yet.

**In short.** Before anybody is signed in, a computer has only its certificate. With it the service says which release the practice runs, what the log-on window shows, who is linked to a Windows account, and gives the files of the update.
Everything else that the start asks comes after the sign-in with the user's lists, or ends in the program because it is the server's work.

## 1. The start

| What the start asks today | Place | Then |
|---|---|---|
| The connection | `ChooseDatabaseInfo`, `CentralConnections.TryToConnect` | the API's address and the certificate |
| Enabled plug-ins | `PluginLoader.LoadAllPlugins` | `getSignInScreen` names them: section 4 |
| All preferences | `PrefsStartup` | after the sign-in, with the user's lists (`ApiLists`); what the log-on window needs is in `getSignInScreen` |
| The version of the program and the database, the update server, an update that is running or failed | `ForkVersions.ReadState`, `PrefL.CheckForkVersionGuard`, `CheckProgramVersion`, `DataConnection` | `getProgramStatus`; built, used where reads are on (`ProgramGate`) |
| The database's time | `MiscData.GetNowDateTime` | `ServerDateTime` of `getProgramStatus`, then of every answer and of the event stream; built, used where reads are on (`ApiServerClock`, `ServerNow`). Between two answers it goes on by the computer's running time. The API checks each date limit by its own clock |
| The computer's sign of life | `Computers` | `recordComputerHeartbeat`; built |

## 2. Signing in

| | Today | Then |
|---|---|---|
| Is there a domain, and which | three preferences | `getAuthDirectory` |
| Names in the window, whether they are typed, whether a badge is enough | `Userods.GetUserNamesNoCache`, `UserNameManualEntry`, `SecurityBadgesRequirePassword` | `getSignInScreen`, kept in memory only and asked for again (`If-None-Match`) when the window opens |
| Users linked to a Windows account that was typed | `Userods.GetUsersByDomainUserNameNoCache` | `findAuthDirectoryUsers` with `Account` |
| The account of a user who was picked, or whose badge was read | `userod.DomainUser`, `Userods.GetUsersByBadgeId` | `findAuthDirectoryUsers` with `UserNum` or `BadgeNumber`; for a badge `Outcome` says `Found`, `NotFound`, `Several` or `EndOnly` |
| An attempt | `Userods.RecordLogOnAttempt` | `recordAuthDirectoryAttempt` |
| The session, and the line in the audit trail | `SecurityLogs.MakeLogEntry` | `createAuthSession`; the service writes the line |
| The copy of the schedule | a file on the computer | the same |

**For the window:**

- While names are typed, the box is for the Windows account, never the Open PMS name, also after a pause, and its label says so. A question by `UserNum` is refused then.
- The list of a server up to 1.0.0 has no users that a Central Manager once made. So the Windows account can always be typed beside it, and that is how they get in.
- A badge is asked about at each swipe, never from memory. The account's name is shown and logged nowhere. When the service says to wait (429), the window says how long, and that signing in with the Windows account works.
- eClinicalWorks: a name that it hands over signs in only when the Windows account that runs the program is linked to that user; else the window comes (`StartWithoutDatabase.GetUsersToSignIn`; the same for any `UserName=` on the command line). No user is added for a name that is not there.

`FormLogOn` and `DomainLogin` get one source for these questions, today's queries or the service, so that both ways run in the same window and the same tests.

## 3. The update

| | Today | Then |
|---|---|---|
| Help > Update, and the updater: the published release with its signature | `ForkReleases.GetPublishedManifest`, `UpdaterSupport.cs:145` | `getPublishedRelease` |
| The files | `ForkReleaseParts.GetSegments`, `UpdaterSupport.cs:155` | `downloadReleaseFiles`; the updater checks the signature itself, as now |
| Publishing | `PrefL.PublishRelease`, `ForkReleases.Publish` | `publishReleasePart`, `finishReleasePublish`, `replaceReleaseKey`, by somebody who is signed in |
| The check for a new version while somebody works, every `UpdateCheckMinutes` | `ForkVersions.ReadState`, `ForkReleases.GetPublishedManifestOrMarker` | `getProgramStatus`, by the same rule (`ProgramGate.AskUpdateNoticeAsync`): built, switched off. Without an answer Alerts keep what they said until the next check |
| A release that was refused | the log of the computer | `logReleaseRefusal`, so that it is in the audit trail |
| When this release was installed, the history | `UpdateHistories` | with the lists (`getReferenceData`) |

The updater is a Windows service of its own; how it gets the address and the certificate, and what each computer does during the changeover: [the update without the database](../specs/update-through-api.md).

## 4. Plug-ins

They are loaded before the log-on window, as today: `getSignInScreen` names those that are enabled (`PlugIns`). The file is in the program's folder. Only a name with `[VersionMajMin]` fetches a newer copy from `Plugins` in the image folder first; where
that folder is, is known after the sign-in, so that copy is fetched then (`PluginLoader.FetchNewer`) and works from the next start on: it is put beside the program under its versioned name, since the file of a loaded plug-in can't be replaced, and the next start takes it from there. One that cannot be loaded says so and does not stop the start.

## 5. Backup

`getBackupStatus` says when the records were last backed up well, and whether that is as it should be; `startBackup` starts one where the server can. The window keeps the status, Back up now and Remove Old Data. Before a step that asks for a backup first
(Fee Schedules, Database Maintenance): a new one where it can be started, else a good one within the hours that count, else a question with the date of the last one; whoever goes on is in the audit trail (`logStepWithoutBackup`). Built, switched off ([READS-SETUP](READS-SETUP.md), section 11). No server can start one yet: the question names the last good one, also when it is recent enough.

## 6. What ends in the program

It is the server's work, or there is nothing left to ask. None of it has an operation.

| What | Place | Instead |
|---|---|---|
| Server, database, user and password in the settings, Choose Database | `FormChooseDatabase.cs`, `CentralConnections.cs:216` | the API's address and the certificate |
| Open Dental's conversion and the schema steps | `ClassConvertDatabase.cs:29`, `PrefL.cs:104`, `PrefL.cs:138` | the service applies them at deploy |
| The database's version, its SQL mode | `PrefL.cs:639`, `MiscData.cs:669` | the service checks its database when it starts |
| Indexes that a backup left switched off | `ClassesShared.cs:153`, `MiscData.cs:733` | the same |
| Repair and optimize | `ClassesShared.cs:74` | a tool on the server |
| The copy of the database, restoring it | `MiscData.cs:145`, `FormBackup.cs:379`, `FormBackup.cs:495` | the server's backup |
| Replication | `FormReplicationSetup.cs` | the service's settings |
| Which server of the database this computer is connected to, and the image folder set for that server | `ReplicationServers.GetServerId`, `GetAtoZpath`, Data Paths | nothing: only the service is connected to one. The practice's folder counts, or the computer's own path in Data Paths, for a site that keeps its images nearer. Built |
| Is there an administrator, and one without a password | `Userods.cs:30`, `Userods.cs:158` | end with the passwords ([8.6](../specs/api-reads.md#86-what-goes)) |
| A sign-in that the database refuses later | `FormLoginFailed.cs` | the session's own end |

## 7. The order in the program

1. One source for the log-on window, the domain login, program start and a badge (`ISignInSource`): **built**. The database answers (`SignInFromDatabase`), with the behaviour as before. The service answers (`SignInFromApi`) once a build reads through it and people sign in with Windows accounts only, as they do since version 1.0. An attempt that the service can't count signs nobody in. The window that picks a name and asks for the Windows password, the session's row in place of the user's, and the plug-ins from `getSignInScreen` came with item 2.
2. The start without a database up to the lists of the user: **built** (section 8). The test that [the design](../specs/api-reads.md#10-proof) asks for signs somebody in with no database settings and every question to a database refused. Opening every window that way comes at the end, when all areas are read through the service.
3. The updater: [built](UPDATE-API.md).
4. Backup, and what ends, with version 1.0.

## 8. The start without a database

`StartWithoutDatabase.IsOn` is true once this build has its lists from the service **and** people sign in with Windows accounts only: without a database no password of the program can be checked. Both are off. Then the main window goes this way (`FormOpenDentalStart.cs`), and today's way, unchanged, stands beside it as `ConnectToDatabase`:

1. **May this program go on?** `getProgramStatus`, judged by the rule that running programs have (`ProgramGate`, `RunningProgramCheck`). No answer, or an update on another computer: it can be asked again, or the program ends. No address: the message names the tool that sets it. A newer release is fetched first, by the updater service or by the program itself, both from the service with the same code (`ApiReleaseSource`; `ForkReleaseParts` asks `ReleaseFromApi` in place of its table). A build that this computer is to publish is asked about after the sign-in ([UPDATE-API](UPDATE-API.md)).
2. **The plug-ins** that `getSignInScreen` names, from the program's folder.
3. **Who is it?** The Windows user who runs the program, when their account is linked and the domain says that it is active; else the log-on window, and the program's log (`OpenPmsApi`) always has the step that ended it, and why, without a name (`StartWithoutDatabase.GetUsersOfWindowsAccount`). There a name is picked and the Windows password typed, or the Windows account is typed (always possible beside the list). A password on the command line is refused with a message.
4. **The session,** and with it all lists in one call. Until they are here the user is a number and a name; then their whole row takes its place. Without a session the window says why, with Retry, Log On as Somebody Else and Exit Program: a user whom the API refuses would be signed in by Windows again at the next start, and nobody else could use the computer.
5. **The Audit Trail's lines** that somebody logged on or off are the service's (`LogSignIn` of `createAuthSession`), so the program writes none (`AccessLog.SignInOrOut`). A new session for the same sign-in, as after 12 hours, is no log-on.

6. **This computer's own settings** (`computerpref`: the zoom, the task list's place, the scanner) come from `listComputerPrefs`, asked for once by name after the sign-in (`ComputerPrefs.LocalComputer`). Until then, and while the service is away, the defaults stand in; they are never saved, so they can't replace what is stored. Lists, Computers says so when another computer's settings can't be read, and opens no window with defaults.
7. **The zoom, the spelling and the setting for Asian input** (`ImeCompositionCompatibility`) asked `Db.HasDatabaseConnection` first, so without a database they would have stopped without a word. They ask `Db.HasPractice` now: a database, or somebody signed in at the service.

Never reached without a database, so nothing is to be done for them: the forced change of a password, the check for an administrator without a password, the user's row read again and `DateTLastLogin` (`LogOnOpenDentalUser` goes its own way first, and `ShowLogOn` checks no password with Windows accounts only), `SignInFromDatabase` (`SignInSource.Get`), and the checks of versions, of MySQL and of patients who share an e-mail address (`PrefL`, from `PrefsStartup`).

8. **What only the practice's settings can say** is asked as soon as the lists are here, before the schedule shows and before a release is published (`StartWithoutDatabase.GetProblemOfPractice`): Canada's claims with Legacy Open Dental claims on, claims that the program would still write itself, and, on the computer that is about to publish this release, HL7 messages that the service doesn't exchange and card companies whose payments the service doesn't run yet (`CardCompanyCheck`, exit code 180). The program then says why and ends, with the exit codes of a start with a database. A release that is published already goes on without the card companies: whoever has the Setup permission reads at the start which one is missing.
9. **Help > Update and Update Setup** show the published release, its signature and the office's key from `getPublishedRelease`, asked for under the progress window (`PublishedReleaseL`). Without an answer they say so and close. After a publish or a new key they ask anew.
   The same question stands before a publish and before the release that this computer needs is fetched. Right after the sign-in, in the middle of the start, no answer is said and can be asked again; else the start goes on and nothing is published. A computer that needs another release before it can
   start says that it did not get it, with Retry; it ends with exit code 312 otherwise.

10. **The program starts no Windows service.** With a database it starts its own ones before the sign-in, on the computer that is named as the update server. Without one it does not, on purpose: the HL7 service does not run in this
    version ([HL7-GUARD](HL7-GUARD.md)), and the updater starts with Windows by itself; its setup sets it to manual while its files are replaced, and the program would start it just then.
11. **`IsSilentUpdate=true`** on the command line is refused, with exit code 182 and the reason in the program's log and on the error output. It needs the names and passwords of a database, so it could only end with 104 or 106. Nothing of
    the program, its setup or its updater starts it so; a practice's own script could. Every computer takes the published version by itself.

What comes after the lists (the modules, the command line's patient) goes the way of its area: through the service, since version 1.0.

Tests: `StartWithoutDatabaseTests`, `SignInFromApiTests`, `SetupListsDefinitionTests.Settings_OfThisComputer_…` (`OpenPmsApiTests`); the comparison is "Setup, ComputerPrefs". Not tried with a real domain nor against the service itself.
