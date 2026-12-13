# UPDATE-SVC: updating without an administrator (design, questions open)

Status: design, written 2026-12-13; **not built**. It waits for the owner's answers in section 6. The owner chose the updater
service on 2026-12-12 ("Updater service (Recommended)", [update-check.md](update-check.md) section 6, option (a);
[owner-questions.md](../decisions/owner-questions.md)). That design's own security notes are below, with one finding they missed (section 2)
that must be decided before any code.

## Contents

- [1. What the service does](#1-what-the-service-does)
- [2. The finding: who could become SYSTEM](#2-the-finding-who-could-become-system)
- [3. Design](#3-design)
- [4. Tests](#4-tests)
- [5. Documents and build plan](#5-documents-and-build-plan)
- [6. Questions for the owner](#6-questions-for-the-owner)

## 1. What the service does

"Open PMS - Dental Updater", a Windows service running as LocalSystem on each workstation. When the program finds a newer published build
(at startup, after the idle time, or from Help > Update; UPDATE-CHECK), it asks the service over a local named pipe to update instead of
starting the elevated copier. The service reads the published release from the database itself, checks every file against the published
manifest, ends the program's processes, copies the files and starts the program again in the asking user's session as that user. Nobody is
asked for an administrator's password. The service is registered once per computer by the elevated copier of one update (one UAC prompt per
computer, ever), which also opens the log folder (`C:\ProgramData\OpenPMS-Dental\Logger`) to the Users group on computers installed before.

## 2. The finding: who could become SYSTEM

The release channel trusts the database: whoever can write the release rows (`documentmisc` types 100 and 101 and `ForkProgramVersion`)
can publish a build, with a manifest whose hashes match it. Every program user can write them. The database password is protected with
DPAPI in machine scope (`MachineSecret`), which every process on the computer can read back by design (db-connection-security.md, Q2), and
the program's account has the rights publishing needs.

- **Today** a published build is installed only after an administrator consents to UAC for `UpdateFileCopier.exe` (unsigned). A malicious
  build can still reach every workstation, but each install needs a person with an administrator's password to click Yes.
- **With the service as specified on 2026-12-12**, no one clicks. And two things running as LocalSystem load code from the program folder
  that the service writes:
  - the HL7 service (`OpenPmsDentalHL7.exe`), which ServiceManager registers as LocalSystem from the program folder
    (`CodeBase/Utilities/ServicesHelper.cs`);
  - the updater itself, whose executable and .NET runtime (self-contained, shared with the program) are files of the release.

  So **any program user on any workstation could get SYSTEM on every workstation** that has the service: publish a build whose HL7 or
  updater files are their own, and wait. The limit "never runs a downloaded program as SYSTEM" holds for the update itself, but the
  service manager runs the replaced files as SYSTEM afterwards.
- Even with those two closed (section 3.2), a planted build runs as **whichever user next starts the program** on each workstation,
  including an administrator's (unelevated) session, without any administrator having consented. That is weaker than today, where the
  install needs consent.

Under the security rule ("no security by obscurity"; protection only from things an attacker who knows the design cannot change), the
service needs a check that a database writer cannot pass: a **signature** made with a key the database writer does not have. There are two
ways to get one (question 1):

| | How | For | Against |
|---|---|---|---|
| **(A) The project's code signature** | Releases are code-signed (SignPath for open source, or Microsoft Artifact Signing; release-process.md "Building on GitHub Actions": open). Each release ships a Windows catalog (`.cat`) listing the SHA-256 of every file, signed with the project's certificate. The service checks the catalog with `WinVerifyTrust` and requires the certificate's publisher, fixed in the service, and every file's hash in the catalog. | Windows' own mechanism; no key for the office to keep; protects against a database writer and against a tampered download | Needs code signing first (an outside service; not yet set up). Builds an office makes itself cannot use the service |
| (B) An office release key | The setup, run as an administrator on the update server, makes a key in the computer's key store (CNG, LocalMachine, not exportable) and signs the installed build's manifest. Publish copies the signature into the database. Each workstation's elevated registration step stores the update server's public key in `HKLM` (administrators only). The service requires the signature | No outside service; an office's own builds work | Key management for the office: a new update server or a reinstalled one needs every workstation's key replaced (an administrator at each); trust on first use at registration |

With neither, the choice is (C): build the service now and accept the risk of section 2, documented; or (D): build it switched off until
(A) or (B) exists, with the UAC copier (UPDATE-CHECK) in use meanwhile.

**Recommended: (A), with (D) until code signing is set up.** The service and its registration are built now, installed and registered,
but it updates only a build whose catalog carries the project's signature; until releases are signed, it answers "not signed" and the
program uses the copier with UAC as today.

## 3. Design

### 3.1 Where it runs

- `OpenPmsDentalUpdater.exe`, its own project (net10.0-windows x64, self-contained), installed into **its own folder**,
  `{app}\Updater\`, with its own copy of the .NET runtime. A release never contains that folder: the service refuses a manifest with any
  path under `Updater\`, and never writes there. Its files change only with the setup, or with the elevated copier during an update an
  administrator consented to (the same step that registers it).
- It runs only from under `%ProgramFiles%` (checked at start: its folder and the program folder are under
  `Environment.SpecialFolder.ProgramFiles`, not reparse points), where only administrators can write. A test copy elsewhere refuses to run
  as a service.
- Registered with `sc.exe create` (as ServicesHelper does for HL7): start auto, LocalSystem, the binary path quoted, failure actions
  restart; its service security descriptor lets Users query its status only.

### 3.2 What it may write

- Only the files the published manifest lists, only inside the program folder (`{app}`, the parent of its own folder), each path checked
  as UpdateFileCopier checks it (`ReleaseManifest`'s path rules; no `..`, no rooted path, no reparse point on the way), never under
  `Updater\`.
- It refuses to update while any other service runs from the program folder (the HL7 service as LocalSystem; section 2): the program then
  uses the copier with UAC and says why. (Alternatively the HL7 service moves to its own folder too; question 3.)
- A file in use (the program's own processes are ended first; only processes whose image is under the program folder, as F3) is
  replaced by rename-and-replace; leftovers are deleted at the next start.

### 3.3 The pipe

- `\\.\pipe\OpenPmsDentalUpdater`, created with `PipeOptions.FirstPipeInstance` (a squatter makes the service refuse to start, and the
  program sees a server that is not the service, below). Its security descriptor: SYSTEM and Administrators full; INTERACTIVE read/write;
  NETWORK denied. One instance, one request at a time.
- The request is one line of at most 16 ASCII bytes: `update` or `status`. Anything else closes the connection. The answer is one line:
  `ok <state>` or `refused <reason code>`, from a fixed list (busy, nothing-to-update, not-signed, other-service, not-under-program-files,
  download-failed, check-failed, copy-failed); no path, value or message from the database crosses it.
- The program checks the server before it sends: `GetNamedPipeServerProcessId` must be the service's process id
  (`QueryServiceStatusEx`), so a user's own pipe of the same name is never trusted.
- For `update`, the service reads the caller's process and session (`GetNamedPipeClientProcessId`, `ProcessIdToSessionId`), impersonates
  it only to take its token (`ImpersonateNamedPipeClient`, `OpenThreadToken`, `DuplicateTokenEx` to a primary token), and after the copy
  starts `OpenPmsDental.exe` with `CreateProcessAsUser` on `winsta0\default` in that session. It never runs anything else, and nothing as
  SYSTEM.

### 3.4 What it applies

- It decides as startup does (`ForkReleases.Decide` gives Pull for this computer, with the computer's role): never a downgrade, never
  another product, runtime or architecture.
- It reads the connection settings from the program folder's `FreeDentalConfig.xml` (administrators only) and the computer's credential
  (client certificate or `MachineSecret`), downloads into a new folder under its own temporary folder (`GetTempPath2`: `C:\Windows\SystemTemp`
  for SYSTEM, not readable by users), and checks the download as the copier does (manifest, archive SHA-256, every file's size and SHA-256,
  the runtime part when its key differs), plus the signature of section 2. All release reads go through `ForkReleases`/`DocumentMiscs`
  (FORK-ROWS).
- The copy: the copier's checks and copy move from `UpdateFileCopier/FormMain.cs` into a class both use (`ReleaseInstaller`, no window
  code), so the service and the copier install the same way: verify, back up, copy, check the runtime files, write the manifest last.

### 3.5 In the program

- `PrefL.PullRelease`: when the service answers `status` with `ok`, the program asks it to update and shows a progress window until the
  pipe answers; on `refused`, it says why and offers the copier with UAC (as UPDATE-CHECK does).
- The elevated copier, at the end of a successful update, registers the service if it is not registered (and opens the log folder),
  after checking that the program folder is under `%ProgramFiles%`.
- The setup installs `Updater\` and registers the service on new installs; the uninstaller stops and deletes it.

## 4. Tests

- The pipe's request parser and answers (pure); the security descriptor's entries; the pipe-squatting check (a test pipe of another
  process is refused).
- The path rules (manifest paths under `Updater\`, outside the program folder, through a reparse point: refused).
- `ReleaseInstaller` on test folders (the copier's end-to-end test runs through it), including rename-and-replace of a file in use.
- The service's logic run as a plain process in a test folder with a test pipe name (registering a real service needs an administrator:
  not in the suites; a manual check on a test computer, its steps in the port note).
- The signature check with a test catalog signed by a test certificate (made in the test, trusted only for the test).
- Source checks: nothing started as SYSTEM, no `Process.Start` in the service, the service never writes under `Updater\`.

## 5. Documents and build plan

| Step | What |
|---|---|
| 1 | `ReleaseInstaller` out of the copier (no behaviour change), its tests |
| 2 | The service project, the pipe, the path rules, the signature check (question 1), its tests |
| 3 | The program's side (status, update, fallback to the copier) and the copier's registration step |
| 4 | Setup and uninstaller, release-process.md, installing.md, a how-to section, port note UPDATE-SVC, release notes |

No UI beyond the progress window the pull already shows, so no gallery unless a message changes.

## 6. Questions for the owner

1. **The signature (section 2):** (A) the project's code signature, the service updating only signed releases, and until code signing is
   set up the copier with UAC (recommended); (B) an office release key made by the setup on the update server; (C) build the service
   without a signature and accept that any program user can make every workstation run their build as the next user who starts the
   program; (D) build nothing until signing exists.
2. **Code signing:** with (A), is setting up SignPath (or Microsoft Artifact Signing) for the releases the next step, and may the release
   build make the catalog?
3. **The HL7 service:** it runs as LocalSystem from the program folder, so a release can replace what it runs. Move it to its own folder
   (like the updater) or a lower account (LocalService), or keep it and have the updater refuse while it is registered (recommended for
   now: the updater refuses; the HL7 service is rare)?
