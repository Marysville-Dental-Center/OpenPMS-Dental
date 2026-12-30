# UPDATE-SVC: updating without an administrator, with the office's release key (built)

Design: [update-service.md](../specs/update-service.md). The owner chose the updater service on 2026-12-12 and, on 2026-12-13, "Office key +
attestations (Recommended)", "One computer publishes+signs (Recommended)", "Exactly one key", "Leave it in Preferences", "Office key now,
SignPath later" and, on the taskbar icon, "Ok leave it out" ([owner-questions.md](../decisions/owner-questions.md#update-svc-office-release-key-and-attestations-2026-12-13)).
No schema change: the signature and the key are two new part types of `forkreleasepart` (4 and 5), which has no foreign keys or enum
checks.

## Done

- **The rows** (`OpenPmsDentalBusiness/Misc/ForkRelease/ReleaseSignature.cs`, dependency-free, linked into the updater and the signer):
  `ReleaseSigning` (ECDSA P-256 with SHA-256 over "Open PMS - Dental release manifest 1\n" and the manifest's bytes, the signature in
  IEEE P1363 form; the fingerprint, the SHA-256 of the SubjectPublicKeyInfo, shown as eight groups of four), `ReleaseSignatureRow`,
  `ReleaseKeyRow`, the answers and codes of the pipe (`UpdaterAnswer`, `UpdaterCodes`) and the signer's pipe protocol (`SignerProtocol`).
  `ForkReleasePartType` 4 `ProgramManifestSignature` (`ForkRelease.manifest.sig`) and 5 `ReleaseKey` (`ReleaseKey.txt`);
  `ForkReleaseParts.Replace` writes the signature row before the manifest row and removes an old one; `ReplaceReleaseKey`, `GetSingle`.
- **One trust behind one interface** (design 6.8): `IReleaseTrust` (`CheckManifest`, `CheckFiles`, its refusal codes, `Describe`) with
  `OfficeKeyTrust` over an `ITrustedKeyStore` (the registry in the service, `MemoryTrustedKeyStore` in tests). The rule that the service
  installs only a build known to be newer (`ForkReleases.IsKnownNewer`) runs outside the trust, whatever trust is used. SignPath's project
  signature (section 12) would be a second `IReleaseTrust`; it is not built.
- **Moved, no behaviour change:** the copier's copy is `ReleaseInstaller` (`ReleaseInstaller.cs`, with `DoReplaceFilesInUse` for the
  service: a program file in use is renamed `*.opms-old` and replaced, the leftovers deleted at the service's next start) and the
  decision, the download and the verification are `ForkReleaseCore.cs` (`IReleaseRowSource`, `ReleaseVersionOrder`), both linked into the
  copier and the updater. The moved code keeps its file's style (no `#nullable`).
- **The signer helper** `OpenPmsDentalReleaseSigner.exe` (its own project, `requireAdministrator`): `create`, `replace` and `sign`, each
  with a random pipe name the program passes, the manifest over the pipe. The key is a CNG machine key `OpenPmsDental-ReleaseKey`, in the
  TPM (Microsoft Platform Crypto Provider) or else the software provider, export policy none, access list SYSTEM and Administrators
  (`CngReleaseKeyStore`; the access list is checked after creation). It signs only a manifest whose every file is in its own program
  folder with that size and SHA-256, with no `Updater\` path, from under Program Files (`SignerChecks`).
- **Publishing signs** (`ForkReleases.Publish` with a `ReleasePublishSigner`; `ReleaseKeys.SignForPublish`): on the computer the key row
  names, UAC and the signer; if signing fails, a question (default No) or, in a silent run, nothing is published
  (`ReleaseSigningException`). On another computer the publish question warns that the release will not be signed; without a key nothing
  changes. The security log says signed or not signed. Recopy and Replace Unreadable Release sign the same way.
- **Update Setup** (Help > Update > Setup): the **Update server** row (read-only, with where it is set) and the **Release key** row with
  **Create Release Key** (**Replace Release Key** when one exists): Security Admin, only on the named update server, UAC, then the public
  part is published and the fingerprint shown. The window is 739 x 275 (`grid-main-sizes.tsv` names the change).
- **The updater** `OpenPmsDentalUpdater.exe` (its own project, `requireAdministrator`): verbs `install`, `install-quiet` (a silent setup:
  no trust question), `trust`, `uninstall` and `service`. `install` builds `{app}\Updater\` from the updater's files and the runtime and
  library files its `.deps.json` names, after checking them against the installed `ForkRelease.manifest`, registers the service with
  `sc.exe` (start auto, LocalSystem, restart on failure, Users may query its status only), opens the log folder, then runs the trust step.
  `trust` reads the key row from the database itself, checks it, shows the fingerprint and, on Yes, writes
  `HKLM\SOFTWARE\OpenPMS-Dental\Updater` (`TrustedReleaseKey`, `TrustedFingerprint`, `TrustedUtc`; access list protected). The service
  answers `status` and `update` on `\\.\pipe\OpenPmsDentalUpdater` (first instance only; the network denied; interactive users read and
  write) and checks, in this order: busy, the trust, a known newer build, no `Updater\` path and no reparse point, the download and every
  file, the trust's file check, the manifest row unchanged, no other service and no other session from the program folder. It then
  installs with `ReleaseInstaller` and starts the program in the caller's session with the caller's duplicated token.
- **The program's side** (`UpdaterPull`, `UpdaterClient`, `PrefL.PullThroughUpdater`): when the program uses the database its
  `FreeDentalConfig.xml` names and the service runs, the pull asks the service; `refused no-trusted-key` or `other-key` with a published key
  runs the trust step (one UAC prompt) and asks again; any other refusal shows its message and falls back to the copier and UAC, as before
  (`not-signed` and `wrong-signature` are written to the security log). Help > Update's **Published** row says whether the release is
  signed, **Updates here** says whether this computer installs it without an administrator, and **Trust Release Key** runs the trust step
  ahead of time. No taskbar icon: all update status stays in the program (owner, 2026-12-13).
- **A release that changes the updater** goes through the copier (`UpdaterPull.IsUpdaterChanged`): the copier's end runs `install`, so a
  fix to the updater costs one UAC prompt per computer. What counts is the updater's number (`OpenPmsDentalUpdater.number.txt`, shipped beside its four files and copied into `Updater\` with them). Up to 0.5.3 the bytes of its files were
  compared: they hold the release's version number, so every release with a new one needed an administrator. A computer with an updater from before the number takes the first release that has one through the copier.
  `UpdaterNumberTests` fails when the updater's own code changes, so that somebody decides about the number ([release process](../develop/release-process.md#the-updaters-number)).
- **The copier starts the program only for the person at the screen** (`PersonAtScreen`): it runs as the administrator who allowed the update, and what it starts does too. When the account of the Windows session is another
  one, or Windows does not say which it is, it starts nothing and says to start the program from the desktop. The service starts the program with the caller's own token, so nothing changes there.
- **The setup deletes `ForkRelease.manifest`** that an update left in the program folder: `install` compares the updater's files with it and refused them (`refused, files differ from the installed release`, exit code 11).
- **The setup** (`installer/OpenPmsDental.iss`) runs `install` (or `install-quiet` when silent) at the end and `uninstall` before removing
  files; `{app}\Updater` is removed with the program. **The release build** (`tools/Build-Release.ps1`) ships the updater and the signer
  (their exe, dll, `.runtimeconfig.json` and `.deps.json`); both dlls are in the build id (`ForkReleases.ListBuildIdFiles`).
- **GitHub attestations** (design 7): `release-build.yml` attests the setup, the source archive and `SHA256SUMS.txt` with
  `actions/attest@1e69f48acb82d1966a394da916b4c1698aa569d6 # v4.2.2`; the permissions `id-token: write` and `attestations: write` are on
  the build job only (and on nightly's build job, which calls it). The administrator checks a setup with `gh attestation verify`
  ([installing.md](../admin/installing.md#workstations)). The program never calls GitHub.

## Deviations from the design

- **Where the updater's files ship:** at the top of the program folder (`OpenPmsDentalUpdater.exe` and the signer beside the program, as
  UpdateFileCopier), not in an `UpdaterFiles\` folder: `OpenPmsDental.csproj` references both projects without their assembly and copies
  their four files each, like the copier's. The service still runs only from `Updater\`, which `install` builds and a release never writes.
  The design's 6.1 now says so.
- **Tests compile the updater's and the signer's source files** (linked into `tests/UpdaterServiceTests`) instead of referencing the two
  exe projects.
- **The publish-signing tests on a database** are in `FORKROWSTests` (`PublishSigningDbTests`, on FORK-ROWS' scratch database), not in a
  new `updsvc_` database; the signer, key store, signature and attestation tests are in `UpdaterServiceTests`, not ReleaseFlowTests.
- **`install-quiet`**, a verb the design did not list, for the silent setup: it installs and registers without the trust question, which
  the first update then asks.
- **Help > Update's Updates here** also says "With an administrator for this release: it is not signed with the key the updater trusts"
  when the updater trusts the key but the published release is not signed with it.
- **The owner's elevated script** (`tools/updater/Test-UpdaterElevated.ps1`) runs one end-to-end test (`ElevatedEndToEndTests`, category
  `Elevated`, skipped in every other run) on a test computer: install, release key, signed release, refusal before trust, trust, update, a
  changed manifest refused, then removes everything. A standard user's session and the key's replacement are not in it.

## Tests

- `UpdaterServiceTests` (new, `DoNotParallelize`): `UpdateRunnerTests` (the whole check of 6.3 on synthetic releases signed with test keys:
  accepted, and refused for each code; known newer independent of the trust), `UpdaterSetupTests` (the files from `.deps.json`, the build of
  `Updater\`, registration through a recorder, the trust step), `PipeAndProtocolTests` (the answers, the pipe's security descriptor, a real
  pipe on a test name, a second server refused), `SignerTests` (the signer's checks and answers, the command line, the key store's creation
  parameters, a user test key that cannot be exported), `ReleaseInstallerTests`, `ReleaseSignatureTests` (the signature, the rows, the
  fingerprint, the publish warning), `UpdaterPullTests` (the pull's outcomes and messages, Help > Update's and Update Setup's rows),
  `SourceChecksTests` (processes only through the seams, the key row read only by the trust step, the elevated manifests, the attestation
  step and its permissions), `ElevatedEndToEndTests` (the owner's, skipped otherwise).
- `FORKROWSTests`: `PublishSigningDbTests` (the key row, the signature row before the manifest, no key no signature, a failed signing
  publishes nothing, no signature in `documentmisc`); `RoutingTests` for the new part types.
- UiRefresh data: the layout snapshot (slices 11 and 14), `grid-main-sizes.tsv`, Update Setup's layout script.

## Gallery

G-UPDATE-SVC at 100% and 150% (`UpdateCheckGallery`, `FitGallery`): Help > Update before and after with a signed release the updater
trusts, an unsigned one, and one whose key the updater does not trust yet (Trust Release Key); Update Setup before and after with the
update server named elsewhere and no key, no update server, the key on this computer, and a key made on another computer. The trust
question and the refusals are message boxes; their texts are in `UpdaterSetup.GetTrustQuestion` and `UpdaterPull.GetRefusalMessage`. Approved by the owner (2026-12-13, "Approve"; the changed after pictures are rows of
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv)).

## Follow-up: Sign and Publish (2026-12-14)

A release published before the key was made could only be signed through Recopy. Help > Update now offers **Sign and Publish** on the
key-holding update server for its own published build that is not signed with the key, and Create Release Key asks to sign it
([update-service.md](../specs/update-service.md) 5.6): `UpdateCheck.IsSignOffered`, `AddSigning`, `GetSignNowQuestion`,
`MarkRemoteClientPublisher` (a publisher name 0.4 recorded over Remote Desktop). Tests: `UpdateCheckTests`
(`AddSigning_OnlyTheKeyHoldingUpdateServer_ForItsOwnUnsignedBuild`, `MarkRemoteClientPublisher_SaysTheNameIsTheRemoteClients`); gallery
state `upd-sign`.
