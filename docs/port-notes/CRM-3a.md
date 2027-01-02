# Port note: CRM-3a, the softphone core

Design: [specs/crm.md](../specs/crm.md), section 4.1. How-to: [Turn on the softphone](../how-to/turn-on-the-softphone.md). A feature of
the fork's own (no Open Dental code); nothing of the OpenPMS API (CRM-3b adds that).

## 1. What it adds

- **PJSIP as a GitHub dependency:** [third-party/native-dependencies.json](../../third-party/native-dependencies.json) pins
  `pjsip/pjproject` 2.18 at commit `bd4a7189d83d94237b6f42f3b8274664dbe6ff94` (the newest release on 2026-11-29).
  `tools/Get-NativeDependencies.ps1` fetches that commit by its SHA into the native dependency folder (beside the offline NuGet folder;
  `OPMS_NATIVE_DEPS`), checks the tag still names it and exports its tree; `tools/Build-Softphone.ps1` builds PJSIP there with its own CMake
  build (x64, static, toolset v143; Schannel TLS, bundled libsrtp without OpenSSL, G.711 and G.722, WMME, the Speex echo canceller and
  libresample; no video, C++, UPnP) and then the shim. No PJSIP source is in the repository ([building.md](../develop/building.md),
  "Native dependencies").
- **The shim** `native/softphone` (`opms_sip.c`, `opms_sip.h`, `config_site.h`, `CMakeLists.txt`, `opms_sip.rc`): one `opms_sip.dll`
  with flat functions (section 4.1.2 of the design); no PJSIP struct crosses it. Its log lines are level 3 or lower with every `sip:`,
  `sips:` and `tel:` user part replaced by `***`; SIP outbound (RFC 5626) is off; WMME device names are converted to UTF-8; the ring and
  ringback tones come from PJSIP's tone generator. The build checks that the DLL imports only Windows' own DLLs and the Visual C++ runtime.
- **The C# layer** `OpenPmsDentalBusiness/Softphone/` (`#nullable enable`): `SipLibrary` (loads the DLL by full path, binds each export as
  a delegate), `ISipLibrary`, `SoftphoneEngine` (one thread of its own calls the library; commands are tasks completed off it, events posted
  to the UI's synchronisation context), `SoftphoneCall`/`SoftphoneRegistration`, `DialString`, `CallerId`, `SoftphoneSettings` with
  `SoftphoneSettingsFile` and `SoftphoneAudioSettings`, `SoftphonePanelState`, the CRM-3b seams (`ICallerLookup`, `IPlacedCallReporter`,
  `ISoftphoneLineSource`, each with a no-op default) and `SoftphoneService` (CRM-3c's `IsEnabledOnThisWorkstation` and
  `Dial(number, patNum)`).
- **One SIP device per workstation** (owner, 2026-11-29, superseding one shared account): each workstation's own credentials; the phone
  system's ring group rings them together. Nothing assumes shared credentials; a phone system that takes several registrations of one
  account works too (tested both ways). SRTP is a setting, **Off** by default (owner, 2027-01-01;
  Optional before, which a settings file without the entry keeps), Optional or Mandatory: third-party phones that required SRTP
  got 488 from a phone system that offers plain RTP (community reports, given by the coordinator). Optional is SRTP over TLS only: over
  TCP and UDP the library is told Off, because PJSIP refuses a call, out or in, whose account asks for SRTP without secure signalling
  (`PJSIP_ESESSIONINSECURE`), also when SRTP is optional. The transport is a setting (TLS preferred, TCP, UDP), and a failed
  TLS registration says so and what to try.
- **Settings:** `softphone.xml` beside `FreeDentalConfig.xml` (its own file; `DbConnectionConfig` is not touched); the password through
  `CodeBase.MachineSecret` (DPAPI, machine scope, the database password's helper, called as it is). Each user's audio devices:
  `%LOCALAPPDATA%\OpenPMS-Dental\softphone-audio.xml`.
- **Windows** (code-built, on the layout grid, theme fonts and colours): `FormSoftphoneSettings` (Setup > Softphone), `FormSoftphone` (the
  main menu's **Phone** item, shown only when the softphone is on), `FormSoftphoneIncoming`. `FormOpenDentalSoftphone.cs` holds the
  service in an instance field, starts it on Load, shows the windows (`ISoftphoneWindowHost`) and, on close, cancels the first close, awaits
  the unregistration (at most 5 seconds) and closes again; `FormOpenDental.S_GetSoftphone()` passes the service on (CRM-3c).
- **The release:** `opms_sip.dll` is copied next to the program by `OpenPmsDental.csproj` when built, staged and checked (x64) by
  `tools/Build-Release.ps1`, and PJSIP's source at the pinned commit goes into the source archive as
  `third-party-source/pjproject-2.18.zip`. `.github/workflows/release-build.yml` restores the native dependency folder from
  `actions/cache` (v6.1.0, pinned by SHA), runs `Build-Softphone.ps1` online and keeps the folder for the next run.
  `THIRD-PARTY-NOTICES.txt` lists PJSIP and its parts (libsrtp, Speex, libresample, getopt, the public-domain hashes, G.722).

## 2. The design review

One read-only review of section 4.1 before code. Its findings and what was done with them:

| Finding | Done |
|---|---|
| libsrtp links an OpenSSL it finds (GitHub's images have one) | `SRTP_WITH_OPENSSL=OFF`; the build checks the DLL imports only Windows' own DLLs and the Visual C++ runtime |
| libresample is LGPL 2.1, not BSD; pjlib-util has the GNU C library's getopt (LGPL) and public-domain hashes | the licences in the design and in `THIRD-PARTY-NOTICES.txt` |
| The design named one office's phone system and plans | the requirements on a phone system are generic (section 4.1.7) |
| PJSIP logs the address of a call it makes at level 4 | the shim forwards level 3 or lower and replaces the user part of every `sip:`, `sips:` and `tel:` address; a test dials 555-0123 and searches the log |
| TLS: wildcard certificates refused, IP addresses, self-signed phone systems | written down (section 4.1.4, the how-to); a test calls a self-signed TLS peer with the check on (refused) and off (taken, SRTP) |
| Shutdown without blocking; posts to a closed window | FormClosing awaits `StopAsync`; a failed post is logged and dropped |
| Continuations on the engine thread | `RunContinuationsAsynchronously`; the CRM-3b seams run on the thread pool (tests) |
| The null sound device | `pjsua_set_null_snd_dev`, no audio back end needed |
| RFC 5626 instance from a hash of the host name | SIP outbound off for the account; a test registers two softphones with one account and checks both bindings |
| WMME device names in the ANSI code page | converted to UTF-8 in the shim |
| An engine restarted in the same process; Test while registered | a test stops a softphone with a call up and starts it again; Test stops the running softphone first |

## 3. Tests

`tests/SoftphoneTests` (new; `[assembly: DoNotParallelize]`): 48 tests.

- Settings (14): round trip, the SRTP setting (Off by default) and the engine options it gives, the password never in the file in plain text, UTF-16 or Base64, another computer's DPAPI blob, a DTD, an
  oversized file, bad values refused whole, another root, the transport's default port, validation, the audio file and device lookup.
- Dial strings and caller IDs (7), the panel state (1).
- The engine on a fake library (8): every library call on the engine thread, events posted (never sent), a command completes while the
  program's thread is busy, continuations off the engine thread, a refused start and a start after it, commands after a stop fail, the
  placed call reported off the engine thread, the incoming call and decline (486), `SoftphoneService.Dial`.
- The real `opms_sip.dll` (15; inconclusive when it is not built): copies of the DLL as independent softphones on 127.0.0.1 and a minimal
  registrar in the test (`TestRegistrar`, digest MD5): registration and unregistration with the password never on the wire, a wrong
  password (403), no answer (408 after SIP's 32 seconds), two workstations each with its own device (one's password refused for the other's),
  two softphones with one account, a call with ringing, answer, hold and resume
  (the other side sees the hold), DTMF, mute and hang-up, a declined call, a blind transfer to a third softphone, SRTP,
  Optional over UDP, TCP and TLS with a phone system with and without SRTP (calls out and in), TLS through Schannel, no dialled number in the log, shutdown with a call up and a restart, the audio device list.
- The windows (3): a layout audit of six states at 100% and 150% (controls inside, no overlap, no label or button text cut); the gallery
  (`OPMS_SOFTPHONE_GALLERY`) and the how-to pictures (`OPMS_UI_DOC_SCREENSHOTS`), drawn with the windows shown off screen and taken with
  PrintWindow (a connected desktop).

Results (2026-11-29, this PC): the native build (PJSIP 2.18 and the shim) and the full build of `OpenDental.Local.slnf` (x64) pass; the
Core gate passes, 127 assemblies, 11,613 tests: 11,492 passed, 0 failed, 121 skipped (SoftphoneTests 46: 44 passed, the two opt-in
picture tests skipped; their gallery and how-to pictures were drawn on a connected desktop and audited at 100% and 150%).

## 4. What CRM-3b needs

- An `ICallerLookup` that calls `comm/contacts/Match` and an `IPlacedCallReporter` that posts to `comm/placedcalls`, passed to
  `SoftphoneService` in `FormOpenDentalSoftphone.StartSoftphone` (the service's constructor takes them); the incoming-call notice already
  shows the match (`ShowCallerMatch`).
- An `ISoftphoneLineSource` for `comm/softphones/{ComputerNum}` (the softphone window shows its text in place of the account line).
- The placed call's patient: `SoftphoneService.Dial(number, patNum)` carries it to the report.

## 5. Open points for the owner

- An office's own phone system, its TLS and SRTP for third-party devices and its certificate are the office's to check: they are kept in
  its own records, not in this repository (owner, 2026-11-29).
- Answered (owner, 2026-11-29): saving Setup > Softphone needs the program started as an administrator (the program folder is
  administrator-only), and the settings stay there ("Setup > Softphone yes"), not in the connection settings tool.
- Answered (owner, 2026-11-29, "Add firewall too"): the setup adds the Windows Defender Firewall rule **Open PMS - Dental softphone** for
  the program on private and domain networks, so Windows no longer asks on the first start; the uninstall removes it
  ([specs/crm.md](../specs/crm.md), section 4.1.4).
