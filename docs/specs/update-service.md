# UPDATE-SVC: updating without an administrator, with the office's release key (design)

Status: design, written 2026-12-13 and revised the same day after the owner's decision **"Office key + attestations (Recommended)"**
([owner-questions.md](../decisions/owner-questions.md#update-svc-office-release-key-and-attestations-2026-12-13)), which replaces the
earlier answer "Project code signature", and after the owner's two answers of the same day: "One computer publishes+signs (Recommended)"
and "Exactly one key", "Office key now, SignPath later" and "Ok leave it out" (no taskbar icon) (section 13; what changes then: section 12). **Built** ([port note UPDATE-SVC](../port-notes/UPDATE-SVC.md), which lists the deviations).
The SignPath trust of section 12 is not built. The owner chose the updater service on 2026-12-12 ("Updater service (Recommended)",
[update-check.md](update-check.md) section 6, option (a)).

## Contents

- [1. What the service does](#1-what-the-service-does)
- [2. The finding: who could become SYSTEM](#2-the-finding-who-could-become-system)
- [3. The decision: the office's release key and GitHub attestations](#3-the-decision-the-offices-release-key-and-github-attestations)
- [4. The office release key](#4-the-office-release-key)
- [5. Signing at publish](#5-signing-at-publish)
- [6. The service](#6-the-service)
- [7. GitHub attestations](#7-github-attestations)
- [8. In the program](#8-in-the-program)
- [9. How it composes with FORK-ROWS, UPDATE-CHECK and older releases](#9-how-it-composes-with-fork-rows-update-check-and-older-releases)
- [10. Tests](#10-tests)
- [11. Documents, gallery and build plan](#11-documents-gallery-and-build-plan)
- [12. When SignPath signs](#12-when-signpath-signs)
- [13. The owner's answers](#13-the-owners-answers)

## 1. What the service does

"Open PMS - Dental Updater", a Windows service running as LocalSystem on each workstation. When the program finds a newer published build
(at startup, after the idle time, or from Help > Update; UPDATE-CHECK), it asks the service over a local named pipe to update instead of
starting the elevated copier. The service reads the published release from the database itself, checks that the office's release key signed
its manifest and that every file matches the manifest, ends the program in the asking user's session, copies the files and starts the
program again in that session as that user. Nobody is asked for an administrator's password. The service is installed once per computer
(one UAC prompt per computer, ever), by the setup or by the elevated copier of one update.

## 2. The finding: who could become SYSTEM

The release channel trusts the database: whoever can write the release rows (`forkreleasepart`, FORK-ROWS; during FORK-ROWS-1 also
`documentmisc` types 100 to 103) and `ForkProgramVersion` can publish a build, with a manifest whose hashes match it. Every program user can
write them. The database password is protected with DPAPI in machine scope (`MachineSecret`), which every process on the computer can read
back by design (db-connection-security.md, Q2), and the program's account has the rights publishing needs.

- **Today** a published build is installed only after an administrator consents to UAC for `UpdateFileCopier.exe` (unsigned). A malicious
  build can still reach every workstation, but each install needs a person with an administrator's password to click Yes.
- **A service that installs whatever is published** removes that click, and two things running as LocalSystem load code from the program
  folder the service writes: the HL7 service (`OpenPmsDentalHL7.exe`, registered by ServiceManager as LocalSystem from the program folder,
  `CodeBase/Utilities/ServicesHelper.cs`), and the updater itself if it ran from files of the release. So **any program user on any
  workstation could get SYSTEM on every workstation**, and, even with those two closed, a planted build would run as whichever user next
  starts the program, with no administrator's consent at all.

Under the security rule (no security by obscurity: protection only from things an attacker who knows the design cannot change) the service
needs a check a database writer cannot pass: a **signature** made with a key the database writer does not have.

## 3. The decision: the office's release key and GitHub attestations

The owner, 2026-12-13, asked "The administrator prompt stays until releases are signed: let's talk about options here. We are currently using
gh to build, how can it use an office key?", and chose **"Office key + attestations (Recommended)"**:

- GitHub builds unchanged, with no secrets, and adds a **build attestation** (section 7).
- The administrator verifies the setup with `gh attestation verify` before installing it on the update server.
- Publish signs the release manifest with the **office's key** (non-exportable, on the update server; sections 4 and 5).
- The service installs **only office-signed releases** (section 6).
- One administrator prompt per release on one computer (the update server's publish); SignPath can be added later.

Then, asked where a release may be published and signed, the owner answered **"One computer publishes+signs (Recommended)"**: the key
holder is the update server named in Update Setup (`WebServiceServerName`); it installs each new version and Publish signs in the same step;
another computer may still publish unsigned, as today's rules allow, and the workstations then use the copier and UAC; there is no separate
signing step. Asked whether to allow more than one signing key, the owner answered **"Exactly one key"**: each service trusts exactly one
office public key, and replacing it (a new update server, or the old one lost) takes one administrator step on each workstation (4.5). The
lead had recommended a short list of up to three trusted keys, because losing the one key computer means a step at every workstation.

**Alternatives the owner saw and did not choose:**

- "Project code signature" (the answer of earlier the same day, now replaced): the service installs only builds carrying the project's
  code signature (SignPath or Microsoft Artifact Signing, with a signed catalog). It needs an outside signing service that is not set up, and
  builds the office makes itself could not use the service.
- "Publish anywhere, sign separately": any computer publishes; a separate step on the key computer signs the published release, and only if
  its files match an attested file list from GitHub's build.
- "Both": that separate signing step beside the update server's own signing.
- A short list of up to three trusted keys (the lead's recommendation for the second question; above).

What each part stops, for an attacker who knows this design:

| Who | Wants to | Stopped by |
|---|---|---|
| Any program user (writes the release rows and the key row) | publish a build that computers install unattended | The service installs only a manifest that verifies with the key it trusts, kept where only administrators and SYSTEM can write (6.2), and every file must match the signed manifest's SHA-256. The key row in the database is shown, never trusted by a service that has a key. |
| The same, before a computer's first registration | get their own key trusted | The administrator approving that one elevated step compares the key's fingerprint with the one Create Release Key showed (6.2). What remains is today's trust at every UAC prompt, once per computer instead of at every update. |
| A program user on the update server | get the office key to sign their build | Signing needs an administrator (UAC) every time, and the signer signs only a manifest whose every file is the file installed in its own folder under Program Files (5.3). |
| Whoever tampers with a download | have the update server install and sign it | `gh attestation verify` before installing: the setup was built by this repository's release workflow from the release tag (7.3). |
| A database writer replaying an older signed release | roll computers back to it | The service installs only a build known to be newer than the installed one (6.3). |
| A database writer swapping segments or the runtime part | slip other files under a valid signature | The signed manifest carries the archive SHA-256, the runtime key and runtime archive SHA-256, and every file's SHA-256 (6.3). |
| Someone with a database backup | sign | The database holds only the public key. |
| An administrator of the update server | sign anything | Trusted: they install the release anyway. The key is non-exportable (in the TPM where there is one), so it cannot be copied off and used elsewhere. |

## 4. The office release key

### 4.1 Create Release Key

- **Where:** Update Setup (Help > Update > Setup), the release channel's setup home (ui-organization U2 and U9), as consolidated by
  [UPDATE-SETUP](update-setup.md) (Notification Time, Recopy, the check interval). Two rows go under the check interval:
  - **Update server:** its name, **read-only**, with "(set in Setup > Preferences > Main Window - General > Miscellaneous)", or "Not named
    (set it in Setup > Preferences > Main Window - General > Miscellaneous)". The owner answered "Leave it in Preferences": the name is
    edited only there, where it also names the computer that runs the automatic ITRANS update; Update Setup shows it because the key
    belongs to that computer, and an administrator making the key needs to see which computer that is.
  - **Release key:** its fingerprint beside the server's name (the owner's answer, "One computer publishes+signs"): "3F2A 91C0 7B1E 44D2
    0C9A E851 6F07 B3D8 (in the TPM of <computer>, created 12/13/2026)", or "None: every computer needs an administrator for each update",
    with the button **Create Release Key** (**Replace Release Key** when one exists).
- **Permission:** Security Admin. Update Setup already saves its settings with it, and the key decides what every computer installs without
  asking, which is more than Update Install (publishing) allows. A missing permission is said on the click (U8).
- **Only on the update server** (the owner's answer, "One computer publishes+signs"): the key holder is the computer `WebServiceServerName`
  names. When it names another computer, the button is disabled with "Create it on the update server, <name>". When it is blank, the button
  is disabled with "Name the update server first (Setup > Preferences > Main Window - General > Miscellaneous, Update Server); only that
  computer holds the release key." Update Setup never sets the name. A key row whose `Computer` is not the named update server (the name was
  changed after the key was made) is shown as "on <computer>, which is not the update server: releases it publishes are not signed until a
  key is created on <name>". "The named update server" follows the role's rule (`IdIsThisComputer`): the preference may name it by its
  computer name or by one of its addresses. So the key's computer is the update server when the names match (case ignored), when both are
  the computer Update Setup runs on, or, on another computer, when the two names resolve to a shared address (`ReleaseKeys.IsKeyOnUpdateServer`).
- **Windows administrator:** the key is made by the signer helper (5.3), started elevated, so UAC asks. The program then publishes the key's
  public part (4.4) and shows its fingerprint: "Release key created in this computer's TPM. Fingerprint: 3F2A 91C0 7B1E 44D2 0C9A E851 6F07
  B3D8. Keep a note of it: each computer shows it once, for an administrator to compare." The security log gets an entry (UpdateInstall).

### 4.2 The key

- **ECDSA P-256 with SHA-256.** Chosen over RSA-3072 because every TPM 2.0 implements P-256, while RSA-3072 is optional in TPM 2.0 and many
  chips offer only RSA-2048; the signature is 64 bytes.
- **Provider:** the `Microsoft Platform Crypto Provider` (the TPM) when it is present and creates the key; otherwise the `Microsoft Software
  Key Storage Provider`.
- **Both:** a machine key (`NCRYPT_MACHINE_KEY_FLAG`), export policy none (`NCRYPT_EXPORT_POLICY_PROPERTY` 0, set before the key is
  finalized), and an access list (`NCRYPT_SECURITY_DESCR_PROPERTY`, DACL) giving SYSTEM and BUILTIN\Administrators full access and no one
  else. In .NET: `CngKey.Create(CngAlgorithm.ECDsaP256, name, CngKeyCreationParameters { Provider, KeyCreationOptions = MachineKey,
  ExportPolicy = None })` with the security descriptor as a creation property. Both properties are read back after creation; a provider that
  did not keep either one gets its key deleted and the next provider is tried; when neither works, nothing is published and the reason is
  shown.

### 4.3 Its name, and how a program finds it

One fixed name in the machine key store, **`OpenPmsDental-ReleaseKey`** (exactly one key, the owner's answer). The signer opens it by that
name (`CngKey.Exists` and `CngKey.Open` with `CngKeyOpenOptions.MachineKey`, the TPM provider first, then the software provider) and signs
only when its public key has the fingerprint the program passes (the published key row's, 32 hex digits), so a key row and a store that
disagree are found before anything is signed. Replace Release Key deletes the old key and creates the new one under the same name. An
administrator sees it with `certutil -key -csp "Microsoft Platform Crypto Provider"` (or `-csp "Microsoft Software Key Storage Provider"`).

### 4.4 Its public part in the database, and the fingerprint

- A `forkreleasepart` row of a new part type **`ReleaseKey` (5)**, file name `ReleaseKey.txt`, one row, written through `ForkReleaseParts`
  (`ReplaceReleaseKey`), its text as base64 like every other row:

  ```text
  Format=1
  Algorithm=ECDSA-P256-SHA256
  PublicKey=<base64 SubjectPublicKeyInfo, DER>
  Fingerprint=<64 hex digits: SHA-256 of the SubjectPublicKeyInfo>
  Provider=Platform|Software
  Computer=<the update server's own name: Environment.MachineName, also over Remote Desktop>
  CreatedUtc=2026-12-13T18:04:11Z
  ```

  Not a fork setting: the settings table holds behaviour values edited in setup; the key belongs with the release rows it signs, read and
  written through the same class, copied by the same backup.
- **The fingerprint** is the SHA-256 of the SubjectPublicKeyInfo; people see its first 128 bits as 32 hex digits in eight groups of four,
  upper case (`3F2A 91C0 …`). Shown by Create Release Key, in Update Setup, in Help > Update on every computer (the published key, and the
  key this computer's updater trusts) and in the elevated trust step (6.2).

### 4.5 Replacing the key, and losing it

Each service trusts exactly one key (the owner's answer), and never takes a key from the database by itself (6.2); there is no rollover and
no list. So a new key, whether the update server moved to another computer or the old key was lost (the server reinstalled, its TPM cleared,
the key deleted), needs **one administrator step on each workstation**. It is made as small as it can be:

1. On the update server, an administrator clicks **Create Release Key** (or **Replace Release Key**) in Update Setup, approves UAC and notes
   the fingerprint shown. From then on its publishes are signed with the new key.
2. On each workstation, **one UAC prompt and one Yes**, at whichever comes first:
   - **the next update:** the program says "This update is signed with a new release key (3F2A 91C0 …). An administrator confirms it once on
     this computer; after that updates need no administrator.", UAC asks, the trust question (6.2) shows the fingerprint, Yes, and the
     service installs the update at once; or
   - **ahead of time,** while the administrator walks round: Help > Update shows **Trust Release Key** whenever this computer's updater does
     not trust the published key; one click, UAC, the same question, Yes.

   Nothing else: no setup to run, no file to carry, no service to restart. A workstation nobody confirms keeps working and updates with the
   copier and UAC at each update, as today.

The old key, when its computer still exists, is deleted by Replace Release Key; a lost one is gone with its computer. The documents
(installing.md, the how-to) give these two steps under "A new update server".

## 5. Signing at publish

### 5.1 When

Every publish on the computer that holds the key signs: the startup publish (`PrefL.CheckProgramVersion` → `PublishRelease`), **Publish This
Build** (Help > Update), **Recopy** and its replacement of an unreadable manifest (`ForkReleases.ReplaceUnreadableRelease` → `Publish`).
"The computer that holds the key" is decided by the computer's own name (`ReleaseKeys.GetThisComputerName`, `Environment.MachineName`),
which the key row's `Computer` and the manifest's `PublishedBy` record. Never `ODEnvironment.MachineName`: in a Remote Desktop session it is
the client's name, so in 0.4 a key made over Remote Desktop was recorded under the client's name, and the server holding it published unsigned.
`ForkReleases.Publish` gets a signing seam (`Func<byte[], ReleaseSignResult>`); the program passes the signer helper, the tests a test key.

### 5.2 Order

`Publish` builds the runtime part (unchanged) and the program part, serializes the manifest to its bytes, has them signed, then
`ForkReleaseParts.Replace` for the program part deletes its rows of types 0, 1 **and 4** and writes the segments, **the signature**, and the
manifest last. A reader that finds the manifest finds its signature.

### 5.3 The signer helper

`OpenPmsDentalReleaseSigner.exe`, in the program folder and published with the release; its manifest says `requireAdministrator`; the program
starts it with ShellExecute, so UAC asks each time.

- **Its command line** is a verb and a pipe name matching `^OpenPmsDentalSigner-[0-9a-f]{32}$`, plus, for `sign`, the key's fingerprint
  (32 hex digits). Verbs: `create` (4.1), `replace` (4.5: deletes the key and creates a new one) and `sign`. Anything else is refused.
  No paths.
- **The pipe:** the program creates it with a random name, one instance, its access list the current user and BUILTIN\Administrators (an
  over-the-shoulder administrator's elevated process is another user). The signer connects, reads one request of at most 4 MB (for `sign`,
  the manifest bytes; a manifest is about 100 KB) and writes one answer, `ok <signature base64> <public key base64>` or `refused <code>`.
- **Before it signs**, it checks that:
  - its own folder is under `%ProgramFiles%` and reached through no reparse point (only administrators wrote it);
  - the bytes are UTF-8 and parse as a release manifest of our product (`ReleaseManifest.Parse`);
  - every `File` and `RuntimeFile` line names a file in its own folder with exactly that size and SHA-256 (`ReleaseManifest.VerifyFile`),
    so it signs only the build an administrator installed there, and no path is under `Updater\`;
  - the key the fingerprint names exists.
- **It signs** the SHA-256 of `"Open PMS - Dental release manifest 1\n"` followed by the manifest bytes (the prefix keeps the signature
  from ever standing in for one of another kind the key might make later), and logs the release, the build id, the fingerprint and the
  outcome to the log folder. It never connects to the database.
- `create` makes the key of 4.2 when neither name exists; when one exists it returns that key's public part, so a restored database gets its
  key back without a new one.

### 5.4 The signature row

Part type **`ProgramManifestSignature` (4)**, file name `ForkRelease.manifest.sig`:

```text
Format=1
Algorithm=ECDSA-P256-SHA256
KeyFingerprint=<64 hex digits>
ManifestSha256=<64 hex digits: SHA-256 of the manifest bytes>
Signature=<base64 of the IEEE P1363 signature, r then s, 64 bytes>
```

`ManifestSha256` only lets a reader tell a stale row (a signature of another manifest: "not signed") from a wrong signature in its message;
the decision rests on the signature alone. **Never in `documentmisc`:** `PublishForOlderReleases` writes types 100 and 101 as now; releases
before UPDATE-SVC neither read nor need it.

### 5.5 Without a key, and when signing fails

- **No key** (no `ReleaseKey` row): `Publish` signs nothing and writes no signature row (the old one goes with the part), exactly as today.
  The computers update with the copier and UAC.
- **Published on a computer that does not hold the key** (the owner's answer: another computer may still publish unsigned, as today's rules
  allow; for example after `WebServiceServerName` was changed to a computer without a key, or Recopy on a new update server before its key
  is made): `Publish` signs nothing, as above. **It warns first**, because otherwise a publish there silently costs an administrator at
  every workstation: the publish question (startup, Publish This Build and Recopy) gets "This computer does not hold the office's release
  key (3F2A …, on <computer>), so this release will not be signed and every computer needs an administrator to install it. To sign it,
  publish on the computer that holds the key, or, on the named update server, replace the key in Update Setup." The default answer stays as
  today's question has it; a silent run there publishes unsigned as today and logs the same warning.
- **A key on this computer, but signing failed** (UAC declined, the signer refused, the key is gone): "The release could not be signed
  (<reason>). Publish it without a signature? Every computer then needs an administrator to install it." Yes/No, No by default: No publishes
  nothing, the other computers keep the previous release, and Publish This Build tries again. A silent run never publishes unsigned while a
  key exists.
- **The startup publish question** gets one line while a key exists: "Sign and publish only a setup you checked with gh attestation verify
  (Installing, Updates)."
- Publishing stays a direct-connection operation (Middle Tier clients never publish).

### 5.6 Signing a release that is already published

A release published before the key was made (or signed with an earlier key) stays unsigned until the next publish, and in 0.4 the only way
to sign it was Update Setup's **Recopy**: Help > Update showed "up to date" with no button, since the build was the running one. So the
update server offers it (v0.4 follow-up, 2026-12-14):

- **Help > Update, Sign and Publish.** When this computer is the named update server (`WebServiceServerName`), holds the published
  release key (the signing plan of 5.1), runs the published build, and the published release is not signed with that key (not signed,
  signed with another key, or a signature that does not match), the state line says "The published release is not signed with the
  office's release key. Sign and Publish signs it, so the other computers update without an administrator." and the button is **Sign and
  Publish**, enabled with **Update Install**. It runs Recopy's publish (`PrefL.CopyFromHereToUpdateFiles`), which signs as every publish on
  this computer does (5.2, UAC for the signer); a failed signing asks as in 5.5. The rule is `UpdateCheck.IsSignOffered`, applied by
  `UpdateCheck.AddSigning` after `Evaluate` and `AddUpdater`.
- **Create (or Replace) Release Key** asks right after the key is made, by the same rule: "Sign the published release now? It was
  published without this key, so every computer needs an administrator to install it until it is signed." Yes (the default) runs the same
  publish, with Update Install.
- Nothing else changes: a workstation installs an unsigned release as before (with an administrator, 6.3), and a release of another build
  is the publish rules' (Publish This Build signs it).
- **The publisher's name.** Since the fix of 4.1 every publish records `Environment.MachineName`. A release 0.4 published over Remote
  Desktop names the session's client instead; in that session Help > Update's Published row adds "(this Remote Desktop session's client:
  version 0.4 recorded it in place of the computer that published)" (`UpdateCheck.MarkRemoteClientPublisher`), and Sign and Publish
  records the server's own name.

## 6. The service

The hardening of the first version of this design stays; what changed is the signature, the trusted key and the refusals.

### 6.1 Where it runs

- `OpenPmsDentalUpdater.exe`, its own project (net10.0-windows x64, self-contained), in **its own folder**, `{app}\Updater\`. A release never
  writes there: the service refuses a manifest with any path under `Updater\` and never writes there itself. The release carries the
  updater's own files at the top of the program folder, beside the program, as it carries UpdateFileCopier's (nothing runs them from
  there but the setup's and the copier's `install`); the `install` verb (6.2) builds
  `Updater\` from them and from the runtime and library files its `.deps.json` names, copied from the program folder after checking them
  against the installed release manifest. So `Updater\` changes only with the setup or an update an administrator consented to; a change to
  the updater costs one UAC prompt per computer, which should be rare.
- It reads the database with the program's own connection code (DataConnectionBase: the program folder's `FreeDentalConfig.xml`, the
  `MachineSecret` password or the computer's client certificate, both readable by LocalSystem), never a second implementation. The pure parts
  it shares with the program (the manifest, the signature, `ReleaseInstaller`, the decision of `ForkReleases.Decide`) move into
  dependency-free files linked into both, as `ReleaseManifest.cs` already is into the copier.
- It runs only from under `%ProgramFiles%` (its folder and the program folder, no reparse points); a copy elsewhere refuses to run as a
  service. Registered with `sc.exe create` (as ServicesHelper does for HL7): start auto, LocalSystem, the binary path quoted, failure actions
  restart; its service security descriptor lets Users query its status only.

### 6.2 Installing it, and the key it trusts

- **`OpenPmsDentalUpdater.exe install`**, run elevated by the setup (new installs and setup upgrades) and by the elevated copier at the end of
  a successful update when the service is not registered or `Updater\` differs from the program folder's updater files: checks the folders
  as above, builds
  `Updater\`, registers and starts the service, opens the log folder `C:\ProgramData\OpenPMS-Dental\Logger` to the Users group on computers
  installed before (UPDATE-CHECK section 7), then runs the trust step. One UAC prompt per computer, ever, when a key is already published.
- **Renewing it while it runs:** Windows calls a service stopped a moment before its process has ended, so the old files can still be held.
  The step writes the new files beside the old ones, waits up to 30 seconds until none of the old is held, and only then puts them in place.
  - Nothing replaced yet (a file stays held, or the service doesn't stop within two minutes): the old service is started again; code 12 or 13.
  - From the first replaced file until all are in place, Windows doesn't start the service by itself (start type manual), so files of two
    versions never run as LocalSystem. When the change breaks off there, the service stays stopped; code 12. The step run again cures it.
  - A file that the new updater no longer has and that can't be deleted is left, with a line in the log: the updater is whole without it.
  - `Updater\` as a junction or link is refused with a code of its own, 14.
  The setup and the copier say it in their window when the step ends with a code other than 0 and 10 (a program folder outside Program Files
  has no service); a silent setup writes it to its log. Up to 1.0 the copy began at once; when a file was held, the service stayed stopped and
  only `updater.log` said so. The cure there: `OpenPmsDentalUpdater.exe install` from the program folder, as an administrator, or the setup
  once more.
- **`OpenPmsDentalUpdater.exe uninstall`**, run by the uninstaller: takes away the service and the trusted key when the service is that
  folder's. Another installation's service and key stay (up to 1.0 they were taken away too).
- **The trust step, `OpenPmsDentalUpdater.exe trust`** (also started elevated by the program, 8.3): reads the `ReleaseKey` row from the
  database itself, checks its format and that `Fingerprint` is the SHA-256 of `PublicKey`, and asks:

  > Trust the office's release key? Fingerprint 3F2A 91C0 7B1E 44D2 0C9A E851 6F07 B3D8, created on <computer> on 12/13/2026. Compare it
  > with the fingerprint Update Setup shows on the update server. Yes: this computer installs releases signed with this key without asking
  > for an administrator.

  Yes writes `HKLM\SOFTWARE\OpenPMS-Dental\Updater` values `TrustedReleaseKey` (the public key), `TrustedFingerprint` and `TrustedUtc`,
  with the key's access list set explicitly and protected from inheritance: SYSTEM and Administrators full, Users read. No trusts nothing:
  the service refuses with `no-trusted-key` and updates keep the copier and UAC. With no key published, `install` registers the service
  without one; the first update after the key exists runs the trust step (one more prompt on that computer).
- **Why a program user cannot substitute the key:** the service reads the key it trusts only from that registry key, which only
  administrators and SYSTEM can write, and holds exactly one; only the elevated trust step changes it. It never takes a key from the
  database, the pipe or a command line. The database copy is read only by the elevated trust step, and used only after an
  administrator confirms its fingerprint. A program user who replaces the key row makes computers refuse updates (they fall back to UAC, as
  today); they cannot make one install anything.
- **Better than passing the key from the program** (the lead's proposal): the elevated step reads the key itself instead of receiving it
  from the user's process. It then works for the first update from a release before UPDATE-SVC, whose program knows nothing of keys, and the
  user's process takes no part in the trust decision; the administrator still sees and compares the fingerprint.
- **The honest limit:** on a computer updated from the database, the code of that first elevated step came from the database too, run with
  the administrator's consent at UAC, which is exactly today's trust at every prompt. From then on a database writer can no longer get code
  run on that computer. A computer installed with a verified setup (7.3) runs the trust step from the setup's own files.

### 6.3 What it checks before an update

In this order; each refusal is a code of 6.5, logged with the release and the reason:

1. `busy`: another request, or `UpdateInProgressOnComputerName` is set (a publish is writing the rows).
2. `no-trusted-key`.
3. **The signature.** The manifest row is read once; its bytes are verified, then parsed from those same bytes. `not-signed`: no signature
   row, or one for another manifest; `other-key`: signed with another fingerprint; `wrong-signature`: the trusted fingerprint, but the
   signature does not verify. After the download the manifest row is read again and must be byte for byte the same (else `busy`).
4. **The decision.** `ForkReleases.Decide` must give Pull for this computer with its role, and the build must be **known to be newer** than
   the installed one (a higher release version, or the same version with both build times and a later one); an unknown order is refused
   (`not-newer`). This keeps a database writer from replaying an older signed release. Another runtime or architecture is refused as Decide
   refuses it.
5. **The files** (`download-failed`, `check-failed`): the archive's SHA-256, only listed files, every file's size and SHA-256; the runtime
   part's row must name the key, version, architectures and archive SHA-256 the signed manifest names, its archive must match, every runtime
   file its SHA-256 (as `DownloadAndVerify` does today).
6. `updater-path`: a manifest path under `Updater\`; and the path rules of the copier (no `..`, no rooted path, no reparse point on the way).
7. `other-service`: another service runs from the program folder (the HL7 service as LocalSystem).
8. `other-session`: a program process from the folder runs in another session (another user's open work).

Then it ends the program's processes from the folder in the caller's session, installs with `ReleaseInstaller` (the copier's checks and copy
moved out of `UpdateFileCopier/FormMain.cs` into a class both use: verify, back up, copy, check the runtime files, write the manifest last),
restores the backup on `copy-failed`, and starts the program again (6.6).

### 6.4 What it may write

Only the files the signed manifest lists (program part, and runtime part when its key differs), only inside the program folder (the parent
of its own folder), never under `Updater\`. A file in use is replaced by rename-and-replace; leftovers are deleted at the next start. Its
downloads go to a new folder under its own temporary folder (`GetTempPath2`: `C:\Windows\SystemTemp` for SYSTEM, not readable by users). An update that was cut off is put back from there at the next start ([UPDATE-API](../port-notes/UPDATE-API.md)).

### 6.5 The pipe

- `\\.\pipe\OpenPmsDentalUpdater`, created with `PipeOptions.FirstPipeInstance` (a squatter makes the service refuse to start). Its security
  descriptor: SYSTEM and Administrators full; INTERACTIVE read/write; NETWORK denied. One instance, one request at a time.
- The request is one line of at most 16 ASCII bytes: `update` or `status`. Anything else closes the connection.
- The answer is one line from a fixed list: `ok idle`, `ok last-failed <code>`, `ok installing`, or `refused <code>` with the codes
  `busy`, `no-trusted-key`, `not-signed`, `other-key`, `wrong-signature`, `not-newer`, `nothing-to-update`, `download-failed`,
  `check-failed`, `updater-path`, `other-service`, `other-session`, `not-under-program-files`, `no-database`, `copy-failed`. No path, value
  or message from the database crosses it.
- The program checks the server before it sends: `GetNamedPipeServerProcessId` must be the service's process id (`QueryServiceStatusEx`),
  so a user's own pipe of the same name is never trusted.

### 6.6 Starting the program again

For `update`, the service reads the caller's process and session (`GetNamedPipeClientProcessId`, `ProcessIdToSessionId`; session 0 is
refused), impersonates it only to take its token (`ImpersonateNamedPipeClient`, `OpenThreadToken`, `DuplicateTokenEx` to a primary token),
does every check of 6.3 including the download, answers `ok installing`, waits for the caller to exit (it exits itself; after 30 seconds the
service ends it), installs, and starts `OpenPmsDental.exe` with `CreateProcessAsUser` on `winsta0\default` in that session, with no
arguments: the program reads `FreeDentalConfig.xml`, the same database the service read. It never runs anything else, and nothing as SYSTEM.

### 6.7 Logs

Each request and its outcome go to the updater's log in `C:\ProgramData\OpenPMS-Dental\Logger\Updater` (written as SYSTEM; IDs, release
numbers and codes only). On a refusal for a signature reason the program also writes a security log entry (UpdateInstall) with the release
and the code, so the office sees an unsigned or wrongly signed publish.

### 6.8 One trust, behind one interface

The owner answered "Office key now, SignPath later" (section 13). So everything that decides **whose** release the service trusts is behind
one interface, `IReleaseTrust`, and adding the project's signature later changes that and nothing else:

- `CheckManifest(manifestBytes, signatureRowText)`: before anything is downloaded (the office key: the signature row against the key);
- `CheckFiles(downloadFolder, manifest)`: after the download and the hash checks (the office key: nothing more; a catalog later);
- `RefusalCodes`: the codes it may answer, which join the pipe's fixed list (the office key: `no-trusted-key`, `not-signed`, `other-key`,
  `wrong-signature`);
- `Describe()`: what Help > Update shows of it (the office key: the trusted fingerprint).

`OfficeKeyTrust` is the one implementation: it holds the trusted-key store (`ITrustedKeyStore`, the registry value of 6.2) and the
signature check (`ReleaseSignature.Verify`). The rest of 6.3 is the service's own and does not change with the trust: `busy`, the
decision and the **known-newer rule**, the file and path checks, `other-service`, `other-session`, the install and the restart.

## 7. GitHub attestations

### 7.1 The release build

`release-build.yml` gets one step after `Build-Release.ps1` and before the uploads:

```yaml
      - name: Build provenance attestation
        uses: actions/attest@1e69f48acb82d1966a394da916b4c1698aa569d6 # v4.2.2
        with:
          subject-path: |
            ${{ runner.temp }}/release/OpenPmsDental-*-Setup.exe
            ${{ runner.temp }}/release/OpenPmsDental-*-source.zip
            ${{ runner.temp }}/release/SHA256SUMS.txt
```

- **Which action:** `actions/attest-build-provenance` v4.2.2 (`4d101475d8b20a2381f78447822ac1eab6504dd8`, released 2026-08-06) is, since
  version 4, only a wrapper that calls `actions/attest`, and its own README says new workflows should use `actions/attest`. The design uses
  `actions/attest` v4.2.2 (`1e69f48acb82d1966a394da916b4c1698aa569d6`), which writes the same SLSA build provenance, with one pin instead of
  a pin that pins another.
- **Permissions on the `build` job only:** `contents: read`, `id-token: write`, `attestations: write`. The workflow's top-level permissions
  stay `contents: read`. (`artifact-metadata: write` is only for storage records of registry images; not needed.)
- **No secrets:** the job's OIDC token is minted for the run; Sigstore's public-good instance signs (a public repository); GitHub keeps the
  attestation. The header comment of the workflow says so.

### 7.2 The nightly build

`nightly.yml`'s `build` job grants the same three permissions: a called workflow's job can never have more than the calling job grants, and
without them the run would not start. **Nightlies are attested too:** it costs nothing, lets the owner check that a nightly he tests came from
`main`, and the office's check (7.3) names the release tag, so a nightly never passes for a release.

### 7.3 The administrator's check

On any computer with the GitHub CLI, before installing a setup on the update server (installing.md, "Workstations" step 2 and "Updates", and
the how-to):

```text
gh attestation verify OpenPmsDental-<version>-Setup.exe --repo <owner>/OpenPMS-Dental --signer-workflow <owner>/OpenPMS-Dental/.github/workflows/release-build.yml --source-ref refs/tags/v<version> --deny-self-hosted-runners
```

`<owner>` is the repository's owner, as in the address of the release page. **A pass:** the command ends with exit code 0, prints
"Verification succeeded!", and lists the attestation with the build workflow `.github/workflows/release-build.yml@refs/tags/v<version>`.
Anything else: do not install it. The same command checks the source archive and `SHA256SUMS.txt`. The SHA-256 check of today stays. The
documents state that releases built before this package have no attestation. The real output of the first attested release replaces the
description in the documents.

### 7.4 Nothing phones home

The program never calls GitHub: the check is a person's step on their own computer, written in the documents. NoHqTests is unchanged.

## 8. In the program

### 8.1 Help > Update

- The **Published** row adds the signature: "signed with the office's release key 3F2A 91C0 …", "not signed", or "signed with another
  key (…)" (the program checks it with the published key row; informational only, the service decides for itself).
- A new row, **Updates here:** "Without an administrator (the updater trusts key 3F2A …)"; "With an administrator: the updater is not
  installed yet; the next update installs it"; "With an administrator once: the updater does not trust the published key yet"; "With an
  administrator for this release: it is not signed with the key the updater trusts" (the updater trusts the key, the release is not
  signed with it). The program
  reads the trusted key from the registry (Users may read it), the service's state from the service manager, and `status` over the pipe.
- **Trust Release Key**, a button on that row, shown only when the updater is installed and a key is published that it does not trust
  (4.5, the step ahead of time): it runs the trust step (6.2) elevated. No program permission beyond signing in: the gate is Windows'
  (UAC) and the administrator's Yes.
- `UpdateCheck.Evaluate` takes these as inputs; the form only shows them (a seam for the gallery).

### 8.2 Update Setup

The **Update server** (read-only) and **Release key** rows of 4.1, under the check interval of the consolidated window (UPDATE-SETUP,
afee854ec), on its grid: the label column right-aligned to x 243, the field column at x 249, the row pitch 24; the window grows by those two
rows and Save moves down with them (its layout script `tools/UiFit/hand/FormUpdateSetup.py`, `grid-main-sizes.tsv` with the approved
change named). Nothing moves out of Preferences.

### 8.3 The pull

`PrefL.PullRelease`:

1. When the program is connected to the database `FreeDentalConfig.xml` names (the service's), and the service is registered and running,
   and the pipe's server is the service: `status`.
2. `ok idle` or `ok last-failed`: `update`, with the progress window "Updating this computer to 0.4..."; on `ok installing` the program
   exits and the service starts it again.
3. `refused no-trusted-key` or `refused other-key` while a key is published: "This computer's updater does not trust the release key yet
   (3F2A …). An administrator confirms it once; after that updates need no administrator." Then the trust step (6.2) elevated, then
   `update` again. One UAC prompt.
4. Any other refusal: its message (8.4), then the copier with UAC, as today. `not-signed` and `wrong-signature` also write the security log
   entry of 6.7.
5. Service not registered, or a database other than the configured one: the copier with UAC, as today; the copier's end runs `install`.

### 8.4 Messages

One line per refusal code, then "An administrator can install it now." before the copier starts: `not-signed` "This release is not signed
with the office's release key."; `wrong-signature` "This release's signature does not match it; it may have been changed after it was
published."; `not-newer` "The updater installs only a newer build."; `other-service` "Another service runs from the program folder.";
`other-session` "The program is open in another user's session."; the others "The updater could not install it (<code>)." Texts say "Open
PMS", never "Open Dental".

## 9. How it composes with FORK-ROWS, UPDATE-CHECK and older releases

- **FORK-ROWS:** two new values of `ForkReleasePartType` (4 `ProgramManifestSignature`, 5 `ReleaseKey`), stored only in
  `forkreleasepart`; no schema change (`PartType` is a `tinyint`; the unique key on `PartType` and `FileName` holds one row of each).
  Written and read only through `ForkReleaseParts`; the backup copies them with the table; `ForkRowsCheck` and the adoption row check (a new
  database holds the table empty) are unchanged; step 2026121242 copies only types 100 to 103; `documentmisc` never gets them, and
  FORK-ROWS-2 is unaffected.
- **UPDATE-CHECK:** `Decide`, the roles and the periodic check are unchanged; the service decides with the same code plus "known newer";
  `PullRelease` asks the service first (8.3); Help > Update shows the new rows.
- **Older releases:** a workstation before UPDATE-SVC reads only part types 0 to 3 (or `documentmisc` 100 to 103), so it ignores 4 and 5 and
  updates with the copier and UAC, whose end installs the service. If an older build ever published (only a downgraded update server could),
  its `Replace` would leave the signature row of the previous manifest; that row names another manifest, so the services say `not-signed`
  and fall back.
- **No key anywhere:** everything works as today.

## 10. Tests

Test keys only: made in memory (`ECDsa.Create(ECCurve.NamedCurves.nistP256)`) or as a user-scope software key with a test name that the test
deletes; never a machine key, never a real one. Every elevated part is behind a seam the tests call without elevation: the key store
(`IReleaseKeyStore`: the machine key store, or a test key), the trusted key (`ITrustedKeyStore`: the registry, or a test file), the
registration (`IServiceRegistrar`: `sc.exe`, or a recorder), the restart (`IUserProcessLauncher`: `CreateProcessAsUser`, or a recorder),
the program's elevated starts (`IElevatedRunner`: ShellExecute, or a recorder).

- **ReleaseFlowTests** (new classes): `ReleaseSignatureTests` (sign and verify; one changed byte of the manifest; a changed signature; the
  wrong key; no signature row; a stale row; a signature without the domain prefix that never verifies; refusals of the row formats:
  bad base64, wrong lengths, unknown or repeated keys; the fingerprint's form); `PublishSigningTests` (scratch databases `updsvc_*`: a
  publish with a test signer writes the signature before the manifest; without a key no signature row and an old one removed; a failed
  signing replaces nothing; `documentmisc` gets no signature; an older reader still finds the release); `SignerTests` (the signer's checks:
  a manifest with a file not in its folder, another size or hash, a runtime file, an `Updater\` path, a folder outside Program Files (seam),
  bad command lines and pipe names, a fingerprint that is not the stored key's, all refused; a matching one signed); `PublishWarningTests`
  (the publish question's unsigned warning on a computer that does not hold the key, none on the key computer or with no key);
  `ReleaseKeyStoreTests` (the creation parameters: machine key,
  export none, the access list; a user-scope test key proves export is refused and the access list is kept); `WorkflowAttestationTests` (the
  step pinned by a 40-digit SHA with its version comment, the three permissions on `build` only, top level `contents: read`, nightly's
  `build` job granting the same).
- **FORKROWSTests** `ReleasePartDbTests`: the new part types with `Replace`, `ReplaceReleaseKey` (one row, replaced); the readers of
  types 0 to 3 unchanged.
- **New assembly `tests/UpdaterServiceTests`** (`[assembly: DoNotParallelize]`: temporary folders, a test pipe): the pipe's parser and
  answers; its security descriptor; a squatting pipe refused; the whole check of 6.3 in temporary folders on a test release
  (`ForkReleases.BuildRelease`, signed with a test key): accepted, and refused for each code (a changed manifest, a changed file in the
  archive, a swapped runtime row, the wrong key, unsigned, stale, an older, equal or unknown-order build, an `Updater\` path, a path outside,
  a reparse point, another service and another session through seams); the trusted key store holds exactly one key, and the trust step
  replaces it only after the question's Yes (a seam answers);
  `ReleaseInstaller`, through which `CopierEndToEndTests` now runs, with rename-and-replace of a file in use; the service run as a plain
  process in a test folder with a test pipe name; source checks (no `Process.Start` in the updater outside the launcher seam,
  `CreateProcessAsUser` only with the caller's duplicated token, nothing writes under `Updater\`, no key read from the database outside the
  trust step).
- **WindowChecksTests and UiRefreshTests:** Help > Update in each new state (with Trust Release Key) and Update Setup with no update server,
  with no key, with a key and with a key on another computer, on the grid at 100% and 150%; the layout snapshot, `grid-main-sizes.tsv` and
  `grid-hand` rows through their tools. **NoHqTests:** unchanged.
- **For the owner, never run by an agent:** `tools/updater/Test-UpdaterElevated.ps1`, run as an administrator on a test computer (never the
  office's; it refuses a computer with the program, the service or a release key): copies the built program into a test folder under
  Program Files, makes a scratch database `updsvc_e2e`, installs the service (`install-quiet`), creates a release key with the signer,
  publishes a signed test release, sees it refused before trust, runs the trust step (the owner answers Yes), has the service install it,
  sees a changed manifest refused, and removes everything (the test `ElevatedEndToEndTests`, category `Elevated`). As built, the tests the
  design placed in ReleaseFlowTests are in UpdaterServiceTests, and the publish-signing tests on a database in FORKROWSTests (port note).

The gate: a full `OpenDental.Local.slnf` build and the targeted suites (ReleaseFlowTests, FORKROWSTests, UpdaterServiceTests,
WindowChecksTests, UiRefreshTests, NoHqTests), then `-Mode Full` once (the package touches startup, the setup and the release).

## 11. Documents, gallery and build plan

- **Documents:** [installing.md](../admin/installing.md) (the attestation check; the release key on the update server; the updater service
  and its one prompt per computer), [release-process.md](../develop/release-process.md) ("Building on GitHub Actions": the attestation;
  "Publishing a release": signing, the signer, no key), the how-to [update-the-program.md](../how-to/update-the-program.md) (Create Release
  Key with a screenshot, what Help > Update shows), [db-connection-security.md](../admin/db-connection-security.md) (the service reads the
  computer's credential as LocalSystem), [update-setup.md](update-setup.md) (the two new rows), port note UPDATE-SVC, the release notes' Next, [docs/README.md](../README.md),
  [ui-organization.md](ui-organization.md) row 63, the project site if it lists the update.
- **Gallery G-UPDATE-SVC:** Help > Update before and after (signed and trusted, not signed, trust needed with Trust Release Key) and Update
  Setup before (UPDATE-SETUP's) and after (no update server named, no key, a key, a key on another computer), at 100% and 150%. The trust question and the refusal messages are message boxes; their texts are listed in the port note.

| Step | What |
|---|---|
| 1 | The row formats (signature, key; dependency-free, linked into the copier, the signer and the updater), the part types, `ForkReleaseParts`; their tests |
| 2 | `ReleaseInstaller` and the decision moved out of the copier and `ForkReleases` into linked files (no behaviour change); their tests |
| 3 | The signer helper; `Publish` signs, and warns where it cannot; Update Setup's update server and release key rows; their tests |
| 4 | The updater project: `install`, `trust`, the service, the pipe, the checks of 6.3; UpdaterServiceTests |
| 5 | The program's side: the pull through the service, the trust step, the fallbacks, Help > Update's rows and Trust Release Key, the copier's `install` at its end |
| 6 | The setup and uninstaller (`Updater\`, the service), `Build-Release.ps1` (the updater and the signer), the two workflows; their tests |
| 7 | Documents, the owner's script, gallery, gate, `-Mode Full` |

## 12. When SignPath signs

Not built: the owner chose "Office key now, SignPath later". When the project's releases are code-signed (SignPath's open-source signing,
release-process.md "Building on GitHub Actions"), the project's signature replaces the office key:

- **The release build** makes a Windows catalog, `OpenPmsDental.cat`, listing the SHA-256 of every file the setup installs (`New-FileCatalog`
  or `makecat` over the staging folder), and SignPath signs it with the project's certificate, with the setup and the programs. The catalog
  is a file of the program folder, so it is published with the release like any other file.
- **The service** gets a second implementation, `ProjectSignatureTrust`, behind `IReleaseTrust` (6.8): `CheckFiles` verifies the
  catalog's Authenticode signature with `WinVerifyTrust`, requires the signer's certificate to be the project's (its publisher and the
  certificate's thumbprint or public key, fixed in the updater's code, which a release cannot change because `Updater\` is never written by
  a release), and requires every file of the manifest to be in the catalog with its hash. `CheckManifest` then has nothing to check
  (the manifest is unsigned; the files carry the proof). Its refusal codes: `catalog-missing`, `catalog-not-signed`, `catalog-other-signer`,
  `file-not-in-catalog`.
- **The downgrade rule stays as it is:** known newer only (6.3, step 4), whatever the trust.
- **The office key is retired:** Create Release Key, the signer helper, the signature row and the `ReleaseKey` row go (the part type values
  stay unused, never reused); Update Setup's release key row and Help > Update's Trust Release Key go; publishing needs no administrator.
- **What each computer needs:** an updater with `ProjectSignatureTrust`, which comes, as any change to the updater, with the setup or one
  update an administrator approves (one UAC prompt per computer, 6.1). Until a computer has it, its updater keeps the office key, so the
  office keeps signing (or computers use UAC) through that release. No trust step: the project's certificate is in the updater's code.
- **What the office loses:** builds the office makes itself can no longer use the service (they are not signed with the project's
  certificate); they update with the copier and UAC.

## 13. The owner's answers

All of 2026-12-13, recorded in [owner-questions.md](../decisions/owner-questions.md#update-svc-office-release-key-and-attestations-2026-12-13):

1. **How releases are signed:** "Office key + attestations (Recommended)" (section 3), replacing "Project code signature".
2. **Where a release may be published and signed:** "One computer publishes+signs (Recommended)": the named update server holds the key and
   signs as it publishes; another computer may still publish unsigned (warned, 5.5); no separate signing step; the fingerprint beside the
   update server's name in Update Setup (4.1). Not chosen: "Publish anywhere, sign separately" and "Both" (section 3).
3. **How many keys:** "Exactly one key", against the lead's recommendation of a short list of up to three: a new key takes one
   administrator step per workstation (4.5).
4. **The update server's name:** "Leave it in Preferences", against the recommendation to move it into Update Setup beside the key. It is
   edited only in Setup > Preferences > Main Window - General > Miscellaneous; Update Setup shows it read-only with that pointer (4.1).
5. **SignPath:** asked "We won't need this if we use SignPath right?", the owner was told that a SignPath project signature plus a signed
   catalog of every file would replace the office key, and chose **"Office key now, SignPath later"** over waiting for SignPath or designing
   for SignPath now. The trust is behind one interface (6.8); section 12 says what changes then.
6. **A taskbar icon:** asked "Now there's an update service. Does it make sense to have a task bar icon?", the owner was told the service has
   no window and acts only when the program asks, an icon would be a third program running all day on every computer, and the program
   already shows the update state (the Alerts row, Help > Update, the restart and fallback messages); it would only help updates while the
   program is closed. The owner answered **"Ok leave it out"**: no tray or notification-area icon and no per-user status process; all
   update status stays inside the program.

No question is open.
