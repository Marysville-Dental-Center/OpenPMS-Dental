# Installing in an office

How an office installs Open PMS - Dental: the database server, the workstations and updates. Building from source is in [building.md](../develop/building.md); the release process is [release-process.md](../develop/release-process.md).


A release is a setup program, `OpenPmsDental-<version>-Setup.exe`, with its `SHA256SUMS.txt` and release notes ([docs/release-notes/v0.5.3.md](../release-notes/v0.5.3.md) for 0.5.3, [v0.5.2.md](../release-notes/v0.5.2.md) for 0.5.2, [v0.5.1.md](../release-notes/v0.5.1.md) for 0.5.1, [v0.5.md](../release-notes/v0.5.md) for 0.5, [v0.4.md](../release-notes/v0.4.md) for 0.4, [v0.3.1.md](../release-notes/v0.3.1.md) for 0.3.1, [v0.3.md](../release-notes/v0.3.md) for 0.3, [v0.2.1.md](../release-notes/v0.2.1.md) for 0.2.1, [v0.2.md](../release-notes/v0.2.md) for 0.2, [v0.1.1.md](../release-notes/v0.1.1.md) for 0.1.1, [v0.1.md](../release-notes/v0.1.md) for 0.1, [v0.0.md](../release-notes/v0.0.md) for 0.0). `tools/Build-Release.ps1` builds it from a **Release | x64** build ([docs/develop/release-process.md](../develop/release-process.md#building-the-installer)). Nothing here contacts Open Dental's servers, and nothing is installed on the database server by this program.

## Database server

The office installs [MariaDB Server](https://mariadb.org/download/) **10.11** itself. These settings go in the `[mysqld]` section of `my.ini` (Windows) or `/etc/mysql/mariadb.conf.d/50-server.cnf` (Debian and Ubuntu):

```ini
[mysqld]
sql_mode=
default-storage-engine=MyISAM
max_allowed_packet=40M
```

- `sql_mode` must be blank. If it isn't, the program runs `SET GLOBAL sql_mode=''` at startup, which needs an account with that privilege.
- The tables are MyISAM; with another default engine, new tables end up in a different engine.
- `max_allowed_packet` must be at least 40 MB. Smaller values make large inserts (images, releases stored in the database) fail with "Please add the following to your my.ini file: max_allowed_packet=40000000".
- `max_connections` should be at least **10 for each workstation plus 40**. MariaDB's default, 151, is enough for up to 11 workstations; 30 need 340. One workstation held 5 connections at its peak: counted by a relay between the program and the server, on a synthetic practice, from the start of the program through opening Images and Appointments quickly after each other ([SPEED.md](../port-notes/SPEED.md#after-steps-2-and-3)). The rest is an allowance, not a count: for reports, user queries, a second window of the program and the server's own services, and because the OpenPMS API warns when half of the number is in use, which an ordinary busy moment should not reach. Each open connection takes memory on the server, so do not set the number far higher than needed. When it is reached, the server refuses further connections ("Too many connections").
- Give each office its own database account, and back the database up.
- A server the workstations reach over the network must have TLS with a certificate from the office's own CA, and each workstation needs the client certificate and that CA certificate (in a Windows domain, Group Policy can put the CA on every workstation, and then no CA file is needed): see [docs/admin/db-connection-security.md](db-connection-security.md), which also gives the order for an office that runs version 0.0.

**A new office's database:** see [db/README.md](../../db/README.md) and the script `db/init/new-database.sql`.

**An existing Open Dental database** (Open Dental 24.3.63, 25.3.48 or 26.2 only) is adopted once, on a restored copy: see [Adopting a database](../develop/release-process.md#adopting-a-database) and the office procedure in [docs/admin/adoption-runbook.md](adoption-runbook.md).

## Workstations

Prerequisites:

- **Windows 11, 64-bit** (the baseline). The setup also runs on Windows 10 version 1903 or later, after a warning: Microsoft supports .NET 10 on Windows 10 only in some editions ([its list](https://learn.microsoft.com/en-us/dotnet/core/install/windows)).
- **No .NET to install.** The program, its tools and the 32-bit helper carry their own .NET 10 runtime (x64 beside the programs, x86 in the `Helper32` sub folder); the setup installs them with the program, also in a silent install.
- **Microsoft Visual C++ 2015-2022 Redistributable, x64** (`vc_redist.x64.exe`; `Direct2dWrapper.dll` needs it)
- **Microsoft Edge WebView2 Runtime** (Evergreen; Windows 11 already has it). Every window that shows a page uses it: the wiki, email previews, PDFs in the Imaging module, vendor pages. The program keeps its WebView2 data per Windows user in `%LOCALAPPDATA%\OpenPMS-Dental\WebView2`.
- For scanners and sensors: the device's own 64-bit TWAIN driver. The setup installs the TWAIN Working Group's 64-bit TWAIN data source manager (`TWAINDSM.dll`, into the Windows system folder) when it is missing or older.

When the Visual C++ runtime is missing, the setup offers to download Microsoft's installer from Microsoft and run it, or to skip it (`/PREREQS=ask|download|skip`). The setup only checks for the WebView2 Runtime: when it is missing, the setup says so and how to install it (Microsoft's Evergreen Bootstrapper or Standalone Installer, Windows Update or device management), and it never downloads it.

Version 0.0, the .NET Framework 4.8 build, needed the **.NET Framework 4.8**, the **Microsoft Visual C++ 2015-2022 Redistributable, x86** (`vc_redist.x86.exe`) and the **Microsoft Edge WebView2 Runtime, x86**, and installed into `C:\Program Files (x86)\Open PMS - Dental\` ([docs/release-notes/v0.0.md](../release-notes/v0.0.md)). The .NET 10 setup is a separate 64-bit installation; nothing moves from 0.0.

Steps:

1. Install the program on the **update server** first: the workstation named in the `WebServiceServerName` preference (Setup > Preferences > Main Window - General > Miscellaneous, Update Server).
2. Check the setup's SHA-256 against `SHA256SUMS.txt` and, on a computer with the GitHub CLI, that GitHub built it from the release's tag:
   `gh attestation verify OpenPmsDental-<version>-Setup.exe --repo <owner>/OpenPMS-Dental --signer-workflow <owner>/OpenPMS-Dental/.github/workflows/release-build.yml --source-ref refs/tags/v<version> --deny-self-hosted-runners`
   (`<owner>` as in the address of the release page) must end with "Verification succeeded!"; otherwise do not install it. Releases
   built before UPDATE-SVC (0.3.1 and earlier) have no attestation; 0.4 is the first that has one. Then run the setup as an administrator. It installs into `C:\Program Files\Open PMS - Dental\` (64-bit), creates the Start menu shortcut "Open PMS - Dental", adds the Windows Defender Firewall rule "Open PMS - Dental softphone" (inbound, the program, private and domain networks only) for the softphone's incoming calls, and writes `FreeDentalConfig.xml` from its database connection page (server, database, user, never a password; and the **OpenPMS API address (optional)**, `/APIADDRESS=` in a silent install, which the parts of the program that work through the OpenPMS API need: [Set up the OpenPMS API](../how-to/set-up-the-openpms-api.md)). For a database server over the network the next page asks for the client certificate (`.pfx`) and the office CA certificate, which is optional: left blank, the office CA that Group Policy puts on the computer is used. Setup then opens the connection settings tool, `OpenPmsDentalDbSettings.exe`, which imports the client certificate or stores the database password on this computer with Windows DPAPI; for a database on the same computer it opens in password mode (Cancel when the database user has no password). The setup is not signed, so SmartScreen may warn. At the end it installs the updater service, **Open PMS - Dental Updater**
   (`OpenPmsDentalUpdater`, LocalSystem, from `C:\Program Files\Open PMS - Dental\Updater\`): when a release key is published it shows
   the key's fingerprint and asks whether this computer trusts it; compare it with Update Setup on the update server. A silent setup asks
   nothing; the first update then asks once.
3. Start the program from the Start menu. It never asks for the database password: to change the connection later, an administrator runs `OpenPmsDentalDbSettings.exe` in the program folder.
4. On the update server, the program offers to publish the release at that first start, so the other workstations update to it. Once, in
   Help > Update > Setup, click **Create Release Key** (Security Admin; Windows asks for an administrator) and keep a note of the
   fingerprint it shows: releases published there are then signed, and each workstation installs them without an administrator
   ([how-to](../how-to/update-the-program.md#sign-releases-with-the-office-release-key)).
5. On the other workstations repeat steps 2 and 3. A workstation that runs an older build pulls the published one when it starts.

Silent installs, the setup's switches and the uninstall are described in the release notes.

## Users and passwords

> **Planned:** with the next large release, everybody signs in with their Windows account, and Open PMS keeps no passwords of its own; so the practice needs a Windows domain. Prepare it with
> [Link users to their Windows accounts](../how-to/link-users-to-windows-accounts.md). Until then, what follows holds.

- **A new user** gets a start password unless one is typed: the program makes it, shows it once, and the user must change it at the first log on.
- **A new database** opens as its first administrator, without the log-on window. It is new while no user has a password or a Windows account, domain login is off, and there is no patient.
- **A blank password** signs in nobody else but an administrator in the case below. Give every user a password; Tools, Database Maintenance names those without one.
- **An administrator without a password** can log on as long as no administrator has a way to: they leave the box empty and must choose a password at once. The Audit Trail says so.
- **No administrator can log on,** because the password is forgotten or cannot be read any more, or the Windows account is gone? Whoever administers the database server can give one a password, with the database client on
  the server. Write a password in place of the text, and the administrator's user name if it is not `Admin`. It must be changed at the first log on:

  ```sql
  UPDATE userod SET Password=TO_BASE64(UNHEX(MD5(CONVERT('write a password here' USING utf16le)))),IsPasswordResetRequired=1,
  FailedAttempts=0,DateTFail='0001-01-01 00:00:00' WHERE UserName='Admin';
  ```

## Updates

A new build reaches the office through the release channel described in [docs/develop/release-process.md](../develop/release-process.md): install it on the update server with its setup (as an administrator) and start it (as any Windows user); it publishes the release into the database, and every other workstation updates to it, without asking, at its next start or when it becomes active again after the idle time, through the updater service when the release is signed with the office's release key and the computer's updater trusts that key (no
administrator), otherwise through `UpdateFileCopier.exe` (Windows asks for an administrator once per update). Each computer's updater is
told to trust the key once, by an administrator who compares its fingerprint (at setup, at the first update, or with Help > Update > Trust
Release Key). Replacing the key needs that step once more on every computer. Check a new setup with `gh attestation verify` (step 2)
before installing it on the update server: the release key signs whatever that computer publishes. While someone works, Alerts says "A new version is available" (checked every 30 minutes; Update Setup changes that) and Help > Update installs it at once ([how-to](../how-to/update-the-program.md)). The program's logs are in `C:\ProgramData\OpenPMS-Dental\Logger`, one folder per computer that every user may write (the setup grants the Users group Modify on it); where it cannot write there, a user's logs go to `%LOCALAPPDATA%\OpenPMS-Dental\Logger`. Debug builds never publish or pull. A workstation that is not the update server refuses to run a build newer than the published one (exit code 174), so always update the update server first.

When a release moves a part of the program to the OpenPMS API (its release notes say so), update the OpenPMS API to the release that serves that part before the update server and the workstations, and make sure every workstation has the API's address: see [Parts of the program that use the API](../how-to/set-up-the-openpms-api.md#parts-of-the-program-that-use-the-api).
