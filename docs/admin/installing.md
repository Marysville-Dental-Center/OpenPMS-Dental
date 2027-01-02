# Installing in an office

How an office installs Open PMS - Dental: the OpenPMS API server with its database, the workstations and updates. **You begin a new practice?** Follow [Set up a new practice](../how-to/set-up-a-new-database.md), which has the steps in their order; this page is the reference. Building from source is in [building.md](../develop/building.md); the release process is [release-process.md](../develop/release-process.md).


A release is a setup program, `OpenPmsDental-<version>-Setup.exe`, with its `SHA256SUMS.txt` and release notes ([docs/release-notes/v1.1.md](../release-notes/v1.1.md) for 1.1, [v1.0.5.md](../release-notes/v1.0.5.md) for 1.0.5, [v1.0.4.md](../release-notes/v1.0.4.md) for 1.0.4, [v1.0.2.md](../release-notes/v1.0.2.md) for 1.0.2, [v1.0.1.md](../release-notes/v1.0.1.md) for 1.0.1, [v1.0.md](../release-notes/v1.0.md) for 1.0, [v0.5.3.md](../release-notes/v0.5.3.md) for 0.5.3, [v0.5.2.md](../release-notes/v0.5.2.md) for 0.5.2, [v0.5.1.md](../release-notes/v0.5.1.md) for 0.5.1, [v0.5.md](../release-notes/v0.5.md) for 0.5, [v0.4.md](../release-notes/v0.4.md) for 0.4, [v0.3.1.md](../release-notes/v0.3.1.md) for 0.3.1, [v0.3.md](../release-notes/v0.3.md) for 0.3, [v0.2.1.md](../release-notes/v0.2.1.md) for 0.2.1, [v0.2.md](../release-notes/v0.2.md) for 0.2, [v0.1.1.md](../release-notes/v0.1.1.md) for 0.1.1, [v0.1.md](../release-notes/v0.1.md) for 0.1, [v0.0.md](../release-notes/v0.0.md) for 0.0). `tools/Build-Release.ps1` builds it from a **Release | x64** build ([docs/develop/release-process.md](../develop/release-process.md#building-the-installer)). Nothing here contacts Open Dental's servers, and nothing is installed on the database server by this program.

> **The program works only with the practice's own OpenPMS API server:** [OpenPMS-Dental-API-Service](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API-Service), whose guide is `packaging/INSTALL.md` there. Today it is ready for practices that **begin** with Open PMS. An Open Dental database fits too, but the tool that moves one to the
> new server isn't finished yet: please wait for it, and don't try it with your practice's data.

## Database server

**With the server's own package there is nothing to do here:** it brings MariaDB along, sets it up and loads the empty practice, and only the server itself reaches the database.

Where a practice looks after the database itself, it installs [MariaDB Server](https://mariadb.org/download/) **10.11** or **11.8**. These settings go in the `[mysqld]` section of `my.ini` (Windows) or `/etc/mysql/mariadb.conf.d/50-server.cnf` (Debian and Ubuntu):

```ini
[mysqld]
sql_mode=
default-storage-engine=MyISAM
max_allowed_packet=40M
```

- `sql_mode` must be blank. The workstations no longer set it: nothing corrects it when this line is missing.
- The tables are MyISAM; with another default engine, new tables end up in a different engine.
- `max_allowed_packet` must be at least 40 MB. Smaller values make large inserts (images, releases stored in the database) fail.
- `max_connections` should be at least **10 for each workstation plus 40**. MariaDB's default, 151, is enough for up to 11 workstations; 30 need 340. This was counted while each workstation connected to the database itself; a practice whose computers all have this version needs fewer, and the number does no harm. One workstation held 5 connections at its peak: counted by a relay between the program and the server, on a synthetic practice, from the start of the program through opening Images and Appointments quickly after each other ([SPEED.md](../port-notes/SPEED.md#after-steps-2-and-3)). The rest is an allowance, not a count: for reports, a second window of the program and the server's own services, and because the OpenPMS API warns when half of the number is in use, which an ordinary busy moment should not reach. Each open connection takes memory on the server, so do not set the number far higher than needed. When it is reached, the server refuses further connections ("Too many connections").
- Only the OpenPMS API server connects to the database, with an account of its own. The workstations don't. Back the database up.

**A new office's database,** where the server's package doesn't make it: see [db/README.md](../../db/README.md) and the script `db/init/new-database.sql`.

**An existing Open Dental database** (Open Dental 24.3.63, 25.3.48 or 26.2 only) is adopted once, on a restored copy, with a tool that isn't finished yet (above): see [Adopting a database](../develop/release-process.md#adopting-a-database) and the office procedure in [docs/admin/adoption-runbook.md](adoption-runbook.md).

## The OpenPMS API server

The program reads and saves through the practice's own OpenPMS API server, so an office needs one before the first workstation. It is a project of its own, [OpenPMS-Dental-API-Service](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API-Service), runs on a computer of the practice with Linux, which has the database too, and is installed by its own guide (`packaging/INSTALL.md` there). With its package the first two points below are done for you: it makes the practice's certificates,
registers the workstations' one, and writes a folder that [connects a computer](../how-to/set-up-the-openpms-api.md#with-the-folder-that-the-server-makes). For the workstations it needs:

- a certificate from the office's own CA that names the server as the workstations type it;
- the workstations' client certificate, registered with it ([how the certificates are made](db-connection-security.md#1-the-office-ca), [Set up the OpenPMS API](../how-to/set-up-the-openpms-api.md));
- its port open from the workstations to the server, and from nowhere else: TCP 8090 with the server's package;
- the version that goes with the program: the notes of the server's release name the program's version. **The server is always updated before the program:** it applies the release's steps to the database.

The office also needs a **Windows domain** (Active Directory) of its own: everybody signs in with a Windows account ([below](#users-and-windows-accounts)).

## Workstations

Prerequisites:

- **Windows 11, 64-bit** (the baseline), as a member of the practice's Windows domain. The connection to the OpenPMS API server needs TLS 1.3, which Windows has from Windows 11 and Windows Server 2022 on. The setup itself also runs on Windows 10 version 1903 or later, after a warning: Microsoft supports .NET 10 on Windows 10 only in some editions ([its list](https://learn.microsoft.com/en-us/dotnet/core/install/windows)).
- **No .NET to install.** The program, its tools and the 32-bit helper carry their own .NET 10 runtime (x64 beside the programs, x86 in the `Helper32` sub folder); the setup installs them with the program, also in a silent install.
- **Microsoft Visual C++ 2015-2022 Redistributable, x64,** version 14.44 or later (`vc_redist.x64.exe`; `Direct2dWrapper.dll` needs it). An older one, which other programs may have brought, counts as missing
- **Microsoft Edge WebView2 Runtime** (Evergreen; Windows 11 already has it). Every window that shows a page uses it: email previews, PDFs in the Imaging module, vendor pages. The program keeps its WebView2 data per Windows user in `%LOCALAPPDATA%\OpenPMS-Dental\WebView2`.
- For scanners and sensors: the device's own 64-bit TWAIN driver. The setup installs the TWAIN Working Group's 64-bit TWAIN data source manager (`TWAINDSM.dll`, into the Windows system folder) when it is missing or older.

When the Visual C++ runtime is missing or too old, the setup offers to download Microsoft's installer from Microsoft and run it, or to skip it (`/PREREQS=ask|download|skip`). A silent setup doesn't ask and skips it unless it gets `/PREREQS=download`. `connect.cmd` installs it by itself, from Microsoft or from the file [`vc_redist.x64.exe`](https://aka.ms/vs/17/release/vc_redist.x64.exe) in its folder. The setup only checks for the WebView2 Runtime: when it is missing, the setup says so and how to install it (Microsoft's Evergreen Bootstrapper or Standalone Installer, Windows Update or device management), and it never downloads it.

Version 0.0, the .NET Framework 4.8 build, needed the **.NET Framework 4.8**, the **Microsoft Visual C++ 2015-2022 Redistributable, x86** (`vc_redist.x86.exe`) and the **Microsoft Edge WebView2 Runtime, x86**, and installed into `C:\Program Files (x86)\Open PMS - Dental\` ([docs/release-notes/v0.0.md](../release-notes/v0.0.md)). The .NET 10 setup is a separate 64-bit installation; nothing moves from 0.0.

Steps:

1. Install the program on the **update server** first: the workstation named under Setup > Preferences > Main Window - General > Miscellaneous, Update Server. In a new practice none is named yet: any computer will do, and you name it there after the first sign-in.
2. Check the setup's SHA-256 against `SHA256SUMS.txt` and, on a computer with the GitHub CLI, that GitHub built it from the release's tag:
   `gh attestation verify OpenPmsDental-<version>-Setup.exe --repo <owner>/OpenPMS-Dental --signer-workflow <owner>/OpenPMS-Dental/.github/workflows/release-build.yml --source-ref refs/tags/v<version> --deny-self-hosted-runners`
   (`<owner>` as in the address of the release page) must end with "Verification succeeded!"; otherwise do not install it. Releases
   built before UPDATE-SVC (0.3.1 and earlier) have no attestation; 0.4 is the first that has one. Then run the setup as an administrator. It installs into `C:\Program Files\Open PMS - Dental\` (64-bit), creates the Start menu shortcut "Open PMS - Dental", adds the Windows Defender Firewall rule "Open PMS - Dental softphone" (inbound, the program, private and domain networks only) for the softphone's incoming calls, and asks for the **OpenPMS API address**, without which the program can't work, and for the two certificates: the office CA (left blank, the one that Group Policy puts on the computer is used) and this computer's client certificate (`.pfx`). It then opens the connection settings tool, `OpenPmsDentalDbSettings.exe`, which imports the certificate and tests the connection to the API ([Set up the OpenPMS API](../how-to/set-up-the-openpms-api.md), also for a silent install). It asks for no database: a workstation has no connection to one, and an upgrade by setup takes an old one out of the computer's settings. The setup is not signed, so SmartScreen may warn. At the end it installs the updater service, **Open PMS - Dental Updater**
   (`OpenPmsDentalUpdater`, LocalSystem, from `C:\Program Files\Open PMS - Dental\Updater\`): when a release key is published it shows
   the key's fingerprint and asks whether this computer trusts it; compare it with Update Setup on the update server. A silent setup asks
   nothing; the first update then asks once.
3. Start the program from the Start menu. To change the API's address or the certificates later, an administrator runs `OpenPmsDentalDbSettings.exe` in the program folder.
4. On the update server, somebody with the permission Update Install signs in and publishes the release, so that the other workstations update to it. Once, in
   Help > Update > Setup, click **Create Release Key** (Security Admin; Windows asks for an administrator) and keep a note of the
   fingerprint it shows: releases published there are then signed, and each workstation installs them without an administrator
   ([how-to](../how-to/update-the-program.md#sign-releases-with-the-office-release-key)).
5. On the other workstations repeat steps 2 and 3, or run `connect.cmd` from the server's folder, which does both. A workstation that runs an older build pulls the published one when it starts.

Silent installs and the setup's switches are in [Set up the OpenPMS API](../how-to/set-up-the-openpms-api.md#when-you-install), setup's exit codes in [db-connection-security.md](db-connection-security.md#6-the-workstations).

## Users and Windows accounts

Everybody signs in with their Windows account ([Sign in](../how-to/sign-in.md)). There is no separate password for Open PMS.

- **A new user** is added in **Setup** > **Users and Security** > **Security** and [linked to a Windows account](../how-to/link-users-to-windows-accounts.md). Without a link the user can't sign in, and a badge doesn't work.
- **Two administrators** with linked accounts are needed in practice: one of them can let the other back in.
- **No administrator can sign in,** because the account is gone or the only administrator has left? Whoever administers the OpenPMS API's server links a Windows account to a user in Open PMS there, and the user becomes an administrator when there is no other. The server's guide has the command (`openpms-api-setup administrator`). It takes a file with what the domain says of the account: on any computer of the domain, run
  `powershell -ExecutionPolicy Bypass -File .\Read-WindowsAccount.ps1 <account>` (it comes with the server, and is in this repository's `tools/WindowsAccount`) and take the file to the server within the hour ([more](../specs/public-install.md#2-the-facts-about-a-windows-account)).
- **Two directory servers** are recommended. When none answers, nobody can sign in, also to Windows itself.
- **A lock in the domain** after a number of wrong passwords is recommended. Open PMS locks a user for five minutes after five wrong ones; that is a lock of its own.

## Updates

A new build reaches the office through the release channel described in [docs/develop/release-process.md](../develop/release-process.md): install it on the update server with its setup (as an administrator), start it and sign in with the permission Update Install; it asks whether to publish the release, and every other workstation updates to it, without asking, at its next start or when it becomes active again after the idle time, through the updater service when the release is signed with the office's release key and the computer's updater trusts that key (no
administrator), otherwise through `UpdateFileCopier.exe` (Windows asks for an administrator once per update). Each computer's updater is
told to trust the key once, by an administrator who compares its fingerprint (at setup, at the first update, or with Help > Update > Trust
Release Key). Replacing the key needs that step once more on every computer. Check a new setup with `gh attestation verify` (step 2)
before installing it on the update server: the release key signs whatever that computer publishes. While someone works, Alerts says "A new version is available" (checked every 30 minutes; Update Setup changes that) and Help > Update installs it at once ([how-to](../how-to/update-the-program.md)). The program's logs ([what is in them](when-a-computer-does-not-connect.md#where-the-program-writes-things-down)) are in `C:\ProgramData\OpenPMS-Dental\Logger`, one folder per computer that every user may write (the setup grants the Users group Modify on it); where it cannot write there, a user's logs go to `%LOCALAPPDATA%\OpenPMS-Dental\Logger`. Debug builds never publish or pull. A workstation that is not the update server refuses to run a build newer than the published one (exit code 174), so always update the update server first.

**The order is always the same:** the OpenPMS API server first, to the version that the release notes name; then the update server; then the workstations. The [move to the version that works through the OpenPMS API](move-to-the-openpms-api.md) has more steps, once.
