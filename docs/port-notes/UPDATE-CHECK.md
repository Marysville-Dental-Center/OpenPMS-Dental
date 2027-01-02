# UPDATE-CHECK: updates that copy, and Help > Update from the database (built)

Design: [update-check.md](../specs/update-check.md). The owner reported on 2026-12-12 that the in-program update still did not work and said
how it should: "It should check the db for the version. Update if newer version exist". The owner's answers of the same day (startup and
re-activation update without asking, an alert while someone works, one shared log folder) are in
[owner-questions.md](../decisions/owner-questions.md). The updater service (section 6, option a) is the next package, UPDATE-SVC.
No schema change: the interval is a row of the program's settings table (`forksetting`), read with its default.

## Done

- **F1, the copier's arguments as a list.** `ForkReleases.GetFileCopierArguments` builds them (`CopierArguments.ToList`: 5, or 9 with the
  database connection) and `GetFileCopierStartInfo` puts them into `ProcessStartInfo.ArgumentList`, so .NET quotes a folder ending in `\`
  correctly. `PrefL.OpenFileCopier` uses them; the hand-made quoting is gone.
- **F2, the copier reads its arguments strictly** (`OpenPmsDentalBusiness/Misc/ForkRelease/CopierArguments.cs`, linked into
  UpdateFileCopier): 5 or 9 arguments, or the 3 that Windows makes of the line of 0.1 to 0.3.1, repaired (`RepairLegacyLine`); full folder
  paths, no quotes or control characters, bounded lengths, a process id and two booleans that read, a download folder with the release
  manifest and a program folder with the program (`GetFolderProblem`). Anything else is refused with a message before any program is
  closed. The fixed `UpdateFiles` folder fallback is gone.
- **F3, the copier stops only the programs running from the program folder** (`FormMain.KillProcessesInFolder`); the stop by process
  name, which ended every Open PMS process on the computer (other users' sessions too), is gone.
- **The pull asks nothing** (owner, 2026-12-12): `PrefL.PullRelease` is public, returns whether the copier started, and its progress
  window names the version. `PrefL.PullPublishedRelease` reads the published release and decides as startup does.
- **Re-activation updates:** `ProgramGate` (`RunningProgramCheck`) says when the restart is for a newly published build
  (`isNewBuildPublished`); the program then runs `PullPublishedRelease` before the old message and exit.
- **The check while someone works** (`FormOpenDentalUpdateCheck.cs`): a thread of the sign-in (`FormODThreadNames.UpdateCheck`) wakes
  every minute and reads the version rows when `UpdateCheckMinutes` have passed (default 30, 0 = never, read each time); the manifest is read
  only when another build is named. `UpdateCheck.GetNotice` gives the notice when the startup rules would pull it; never in a Debug build.
- **Alerts:** `AlertListKind.Computer`, From "This computer", Alert # blank (no stored alert, no number), under the disabled Acknowledge
  "(goes after the update)" (`AlertList.GetComputerRow`, `NoteAcknowledgeComputer`), only Open; counted in Alerts (n)
  (`GetUpdateNoticeCount`), listed first in the Alerts window (`FormAlerts.UpdateNotice`); Open opens Help > Update.
- **Help > Update** (`FormUpdate`): three rows (This computer, Published, Update server), the state line and one action from
  `UpdateCheck.Evaluate`: **Update** (`PullPublishedRelease`) or **Publish This Build** (`PrefL.CopyFromHereToUpdateFiles`, Update
  Install). Open Dental's download controls (the build groups, Check, Download, the website path, the update code) are gone, and the window
  is 820 x 202. Setup and Update History stay.
- **Update Setup:** **Check for a new version every** _n_ **minutes (0: never)** under Recopy, saved with `ForkSettings.Save` (Security
  Admin, a security-log entry, the signal); the window is 27 pixels taller.
  Recopy's line says what Recopy does now ("Publishes this build into the database; the other computers update to it."), in place of
  Open Dental's shared Update Files folder; the hiding of Open Dental's update-server settings is `HideUnusedSettings`, called by Load.
- **Logs** (owner, 2026-12-12, "One shared folder"): `Logger.GetDirectory` uses `C:\ProgramData\OpenPMS-Dental\Logger` when this user
  can write it, else `%LOCALAPPDATA%\OpenPMS-Dental\Logger` (`ChooseComputerLogDirectory`, `CanWriteFolder`, once per process); the My
  Documents switch and `LoggerDirOverride` still win, ParseLogs' error file follows, the web branch is unchanged. The setup makes the folder
  and grants the Users group (S-1-5-32-545) Modify (`OpenLoggerFolder`, after a reparse-point check). On a computer installed before, the
  folder is made and opened by UPDATE-SVC's elevated step; until then the fallback holds.
- **Docs:** [how-to](../how-to/update-the-program.md) with two screenshots, [release-process.md](../develop/release-process.md),
  [installing.md](../admin/installing.md#updates), the release notes, [ui-organization.md](../specs/ui-organization.md) row 63, the design's
  status.

## Tests

- `CopierCommandLineTests`: the program's arguments reach the copier as they were, as Windows splits them (a trailing `\`, a UNC path, a
  drive root, 5 and 9 arguments); the legacy line repaired; a long list of bad lines refused; the folder checks; the copier's source stops
  only by folder.
- `CopierEndToEndTests` (`DoNotParallelize`): the real UpdateFileCopier, started on a hidden desktop with the program's arguments and with
  the legacy line, copies a synthetic release into a test folder and writes the manifest; the process running from the test folder is
  stopped, a process of the same name elsewhere keeps running.
- `UpdateCheckTests`: each state and action of Help > Update; the notice; the interval setting; the Alerts row; the log folder (a real
  probe) and the setup's ACL; the re-activation, the thread, the count and Update Setup's save (source checks).
- Updated: `FileCopierStartTests` (the list, the pull without a question), `VersionSourceTests`, `Brand2Gallery` (no fixed folder),
  `Slice14States` (the old FormUpdate states removed), WindowChecks K10 (the new rows), the UiRefresh data of the removed controls.

## Gallery

G-UPDATE-CHECK, every window in its run-time state, at 100% and 150% (`UpdateCheckGallery`, `FitGallery`): Help > Update before (as
its Load left it, drawn from the commit before) and after in its three states (Update, up to date, Publish This Build for a user with Update
Install), the Alerts window with the notice selected, and Update Setup before and after as Load leaves it. Approved by the owner
(2026-12-13, "Approve"; the after pictures are rows of [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv)).

## Where the build differs from the design

- The design's row "Refused: newer than published" keeps Decide's message, which names the update server, rather than a new sentence.
- The Alerts row has no Acknowledge or Delete: it goes when the computer runs the published build.
