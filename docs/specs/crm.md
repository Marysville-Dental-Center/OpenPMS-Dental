# CRM: leads, calls and texts in the program

Owner decisions ([owner-questions.md](../decisions/owner-questions.md); [roadmap.md](../roadmap.md), "CRM: leads, calls and texts"):
2026-11-26: "Add CRM functionality with lead tracking and in program VOIP calls (integrating with Unifi Talk) and text"; 2026-11-28: "Same
thing: the CRM module uses the communication API", and "OpenPMS has native softphone with local config to toggle. communication API is for
call log, texting, etc". 2026-11-29: features built on the OpenPMS API come first ([openpms-api-mode.md](openpms-api-mode.md), section 1).

> **Status (2026-11-29): designed; the owner answered its seven questions the same day (section 9).** Packages in section 8. CRM-1 (the
> CRM module) is built: its design is section 11, its port note [CRM-1](../port-notes/CRM-1.md). CRM-3a, the softphone core, is built
> (section 4.1; [port note](../port-notes/CRM-3a.md)).

## 1. What it is

The program's side of the CRM. Everything the CRM stores lives in the OpenPMS API's **communication part**
([`openapi/comm.yaml`](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API/blob/main/openapi/comm.yaml)): contacts and
prospects, their timeline, notes, calls, voicemail, texts, e-mails, faxes, opt-outs, the follow-up inbox, phone lines and each
workstation's softphone settings (without credentials). The program adds no table of its own for it. It brings three things:

1. **The windows** staff use: contacts and leads, the follow-up inbox, a contact's timeline, texts, and the patient's side of it.
2. **A native softphone** in the program, turned on per workstation in its local settings, that registers with the office's UniFi Talk
   phone system as a SIP device and places and answers calls.
3. **The glue:** who is calling (the caller's chart or contact on an incoming call), click to call from a patient or contact, and the
   calls the softphone placed reported to the API.

Off until the office turns it on: with no API configured, nothing of it shows. The office turns it on by setting up the API and its
communication part, and by giving its staff Communication Contacts; there is no separate CRM switch in the program (section 11.1).

## 2. What the API already serves

From `comm.yaml` (operation and permission), so the program needs no new API resource for sections 3 and 4:

| Need | API | Permission |
|---|---|---|
| Contacts and leads: list, create, edit, classify (prospect, patient, vendor, spam...), status, assignee, follow-up date, merge | `comm/contacts`, `.../Classify`, `.../Merge` | Communication Contacts |
| Who is calling | `comm/contacts/Match` (a phone number to its contact and patient) | Communication Contacts |
| A lead becomes a patient, keeping its history | `.../PatientMatches`, `.../LinkPatient`, `.../CreatePatient` | Patient Edit / Patient Create |
| The timeline: calls, texts, voicemail, notes, changes in order | `comm/contacts/{ContactNum}/timeline` | Communication Contacts |
| Notes with revisions, never hard-deleted | `comm/notes`, `.../revisions` | Communication Contacts (editing also Commlog Edit) |
| Calls, live calls, recordings | `comm/calls`, `comm/calls/Live`, `.../recording` | Communication Contacts; recordings: Listen to Call Recordings |
| Voicemail | `comm/voicemails` (+ audio) | none (owner, 2026-11-28) |
| Calls the softphone placed | `comm/placedcalls` | Communication Contacts |
| Texts: history, send, can this number take a text | `comm/texts`, `comm/texts/Check` | Text Message View / Send |
| Opt-outs (STOP/START, unsubscribes) | `comm/optouts`, `.../Status` | as texts and e-mail |
| The follow-up inbox: items needing a person; handled, not a fit, reopen | `comm/inbox`, `.../Handle`, `.../NotAFit`, `.../Reopen`, `comm/inbox/Count` | Communication Contacts |
| Phone lines; this workstation's softphone settings | `comm/lines`, `comm/softphones/{ComputerNum}` | read: none; change: Setup / Phone Extension |
| The communication part's health | `comm/status` | none |
| Events (a ringing call, a new text, an inbox item) | `GET /api/v1/events` (Server-Sent Events) | the record's own |

The API checks consent and opt-outs before it sends a text (fail closed) and records each send; the program shows the result.

## 3. The windows

- **CRM**, a new module in the module bar (owner, 2026-11-29: "New module"): the contact list with the pipeline as columns and filters:
  the API's **stage** (New, Lead, New patient, Existing patient, Lost, Spam, Business), and beside it two facts the API derives and staff
  never set (owner, 2026-11-29: "Crm should know whether it's scheduled or not. Contacted, comm should go through openPMS anyways"):
  **Contacted** (not yet, tried, reached, with when) from the practice's own calls and texts, and **Booking** (none, scheduled, first visit
  done, with the appointment's time) from the linked chart. The **source** is a list the practice sets (a setting of the API's
  communication part), with a filter and counts by source for reports. Also the assignee and the follow-up date; search by name or number. Opening a contact shows its card and
  timeline; from it: note, text, call, assign, set the follow-up, classify, merge, and **Make patient** (the API's `CreatePatient`, which
  carries the contact's data, so nothing is typed again) or **Link to patient** (`PatientMatches`, then `LinkPatient`).
- **Follow-up inbox:** what needs a person (a missed call from a new number, a text reply, a web message), with its count on the main
  toolbar; Handled, Not a fit, Reopen.
- **The patient's side:** for a patient linked to a contact, a **Communication** view (from the Family and Chart modules) with the same
  timeline, so the front desk sees calls and texts next to the patient's commlog. The patient's commlog stays the program's own; the API's
  timeline is shown beside it, not copied into it.
- **Texts:** a thread per contact or patient, with send (checked by the API), delivery state and pictures; a text that is refused shows the
  API's reason (opted out, no consent, not textable).
- **Reports:** lead sources and conversion come from the API's analytics part when it serves them; no report of its own here.

All windows are ordinary standalone windows (CLAUDE.md, "Native UI"), on the layout grid, with the theme's fonts and colours.

## 4. The softphone

Owner: "OpenPMS has native softphone with local config to toggle."

- **Turned on per workstation**, in its local settings (a file of its own beside the connection settings, section 4.1.4; not a database preference):
  off by default. The API holds the line and the softphone's settings for that workstation without credentials
  (`comm/softphones/{ComputerNum}`).
- **One SIP device per workstation** (owner, 2026-11-29: "One device per workstation", UniFi Talk's documented way; it supersedes the
  same day's "Will generate a single one and all workstations share."): the office creates one third-party SIP device per workstation in
  its phone system, each with its own credentials, kept on that workstation protected with DPAPI for the computer, as the database
  connection's are; they go only to the phone system. A **ring group** in the phone system rings every workstation's device together on an
  incoming call; each workstation calls out under its own device. Nothing in the program assumes the workstations share credentials: a
  phone system that takes several registrations of one account works the same way.
- **Registers with UniFi Talk as a third-party SIP device.** UniFi Talk lets an administrator add a third-party device and gives its SIP
  server, port, user name and password; the softphone uses those. What a UniFi Talk plan allows (third-party devices, how many, codecs,
  encryption of the signalling and media) is checked on the office's own system before the package is built; Ubiquiti documents its own
  softphone (in its UniFi Identity app) and third-party desk phones, and a reseller documents third-party softphones, but no Ubiquiti page
  covers them (sources in section 10).
- **Calls:** click to call from a contact, a patient's phone number or the dialpad; answer, hold, transfer, mute, end; a headset or the
  computer's audio devices, chosen in its settings. Signalling over TLS and media over SRTP when the phone system offers them; G.711 at
  least.
- **Who is calling:** every workstation whose softphone is on shows an incoming call (owner, 2026-11-29: "Every softphone"); the program
  looks the number up (`comm/contacts/Match`) and shows the contact or patient, with a
  button to open the chart or contact card. A number it does not know shows as new; the API's inbox picks it up if it is missed.
- **The call log is the phone system's:** the API's adapter for the phone system records calls (`comm/calls`); the softphone additionally
  reports the calls it placed (`comm/placedcalls`), so a call started from a patient is tied to that patient. No call record is kept in the
  program's own tables.
- **Emergency calls and recordings are the phone system's** (owner, 2026-11-29: both "out of your scope"): the softphone dials 911 like any
  other number and leaves emergency calling (location, routing) to the phone system and its carrier; whether calls are recorded, and the
  announcement, is the phone system's too. The program only plays a recording the API serves, to users with Listen to Call Recordings.
- **The SIP library: PJSIP** (owner, 2026-11-29: "Check reviews for these sip libs. Pick a solid one"). PJSIP, GPL v2 or later (with a commercial
  licence its authors also offer), fits the program's GPL v2 or later; it is mature and the most used open SIP stack in commercial
  softphones, with TLS and SRTP. PJSIP publishes no package (no official NuGet package; no vcpkg port), so it is **a GitHub dependency,
  declared, not copied** (owner, 2026-11-29: "Declare as dependence if possible. Don't copy source"; "Use gh dependency"): a dependency
  manifest in the repository names PJSIP's official repository, `pjsip/pjproject` on GitHub, at a release tag and that tag's commit SHA
  (today 2.18, released 2026-11-25, commit `bd4a7189d83d94237b6f42f3b8274664dbe6ff94`; the newest stable release when CRM-3 is built). A
  script fetches exactly that commit from GitHub into the build's offline package folder (beside the NuGet packages, `OPMS_NUGET_OFFLINE`)
  and checks it is that commit; the build compiles it there, native 64-bit. The commit SHA, not a hash of GitHub's tag archive, pins it,
  because GitHub does not promise those archives stay byte for byte the same. No PJSIP source is committed. If PJSIP or vcpkg later publishes
  a package, the manifest gives way to it. The program
  calls its C interface (`pjsua`) through a thin P/Invoke layer of its own, not the SWIG C# binding `pjsua2`, whose documentation lists
  garbage-collector crashes among its known issues; all calls into PJSIP run on one thread the layer owns, registered with PJSIP, and events
  are passed to the UI thread with `BeginInvoke`. Its Windows audio back end, its TLS back end and the codecs are chosen in CRM-3. baresip
  (BSD 3-clause) was the alternative: lighter, but with little evidence of production softphone use. SIPSorcery is excluded: its licence adds
  a restriction on who may use it, which the GPL does not allow.

### 4.1 CRM-3a: the softphone core (package design)

CRM-3 is split by what each part needs (section 8): **CRM-3a**, this section, is the softphone that works without the OpenPMS API;
**CRM-3b** adds who is calling (`comm/contacts/Match`), the placed calls reported (`comm/placedcalls`) and the workstation's softphone
settings from the API (`comm/softphones/{ComputerNum}`), after API-0 and CRM-1; **CRM-3c** is click to call everywhere. CRM-3a builds the
seams 3b and 3c plug into (section 4.1.6) and nothing of theirs. Port note: [CRM-3a](../port-notes/CRM-3a.md).

#### 4.1.1 PJSIP, a GitHub dependency

- **The manifest:** `third-party/native-dependencies.json` names each native library the program builds from source: its name, its
  official GitHub repository, the release tag, the commit SHA the tag names, the release date, the licence and what uses it. PJSIP:
  `https://github.com/pjsip/pjproject.git`, tag `2.18` (the newest release on 2026-11-29, `gh api repos/pjsip/pjproject/releases/latest`),
  commit `bd4a7189d83d94237b6f42f3b8274664dbe6ff94`, GPL v2 or later. An upgrade changes the tag and the commit in one commit, after the
  tests pass on the new one.
- **The fetch:** `tools/Get-NativeDependencies.ps1` keeps a bare git repository per dependency as its cache, fetches the pinned commit by
  its SHA (`git fetch --depth 1 <repository> <commit>`) and the tag, stops when the tag names another commit (a tag moved upstream), and
  exports that commit's tree (`git archive`, no `.git`) into `<tag>-<commit12>\src`, marked with the commit. With `-Offline` it uses the
  cache only. The **native dependency folder** is `OPMS_NATIVE_DEPS`, else the folder `native-dependencies` beside the offline NuGet folder
  (`OPMS_NUGET_OFFLINE`, which `tools/Initialize-BuildEnvironment.ps1` finds; on the project's build PC `.git\od-tools\native-dependencies`).
  Nothing of PJSIP is committed or lands inside the working tree.
- **The build:** `tools/Build-Softphone.ps1` copies the fetched tree into `build-<hash12>` beside it, puts the program's
  `native/softphone/config_site.h` in as `pjlib/include/pj/config_site.h`, and builds it with PJSIP's own CMake build (new in 2.18's tree:
  `CMakeLists.txt` at the root): Visual Studio 18 2026, x64, toolset v143 (the toolset of `Direct2dWrapper` and of GitHub's image),
  Release, static libraries, the dynamic C runtime (the setup already installs the Visual C++ runtime for `Direct2dWrapper.dll`). The hash
  covers `config_site.h`, the CMake options and the commit, so a changed option builds again and an unchanged one never does; one PJSIP
  build at a time on the computer (a named mutex); the compilers run at below-normal priority.
- **The options, and why:**
  - **TLS through Windows Schannel** (`PJLIB_WITH_SSL=schannel`, a back end PJSIP has had since 2.14): Windows' own TLS, its certificate
    store and its updates; no OpenSSL to ship, patch and declare. The phone system's certificate is checked against the Windows store
    (a setting, on by default, section 4.1.3).
  - **SRTP** with PJSIP's bundled libsrtp and its built-in crypto (`SRTP_WITH_OPENSSL=OFF`; libsrtp otherwise links an OpenSSL it
    finds, as on GitHub's images; the build checks the DLL imports only Windows' own DLLs and the Visual C++ runtime): SDES keys in the SDP, AES-CM-128 with HMAC-SHA1, which every
    SIP phone system that offers SRTP speaks. A setting of the workstation, **Optional by default** (offered over TLS only, so the keys never
    cross the network in clear; a call without it is taken), Off, or Mandatory (over any transport): a softphone that requires SRTP gets
    "488 Not Acceptable Here" from a phone system that offers plain RTP, as third-party phones on UniFi Talk report.
  - **Codecs:** G.711 (PCMU, PCMA), which every phone system takes, and G.722 (wideband) when the phone system offers it; DTMF as RFC 4733
    events. No other codec is built.
  - **Audio: WMME**, PJSIP's default and best-tested Windows desktop back end, in C, with every input and output device by name (headsets
    too); its WASAPI back end is opt-in and needs PJSIP's C++ parts, which this build leaves out. The bundled libresample (devices at 44.1 or
    48 kHz) and the Speex echo canceller are built in. WMME gives device names in the ANSI code page: the shim converts them to UTF-8. The
    tests use no sound device (`pjsua_set_null_snd_dev` right after start, which needs no audio back end of its own).
  - **Left out:** video, the C++ parts (and so `pjsua2`), UPnP, the applications and PJSIP's own tests. No STUN, TURN or ICE server is ever
    configured (nothing phones home); PJSIP's DNS SRV resolver is not used (Windows resolves the server's name).
- **The shim:** `native/softphone/opms_sip.c`, the program's own, built by `native/softphone/CMakeLists.txt` against the installed PJSIP
  (`find_package(Pj)`) into one `opms_sip.dll`, x64, PJSIP linked in statically, in `native/softphone/bin/x64/Release` (ignored by git).
  `OpenPmsDental.csproj` copies it next to `OpenPmsDental.exe` when it is there, as it copies `Direct2dWrapper.dll`; without it the
  program runs and the softphone says it is not installed. The Release build (`tools/Build-Release.ps1`) stages it and checks it is x64;
  no `opms_sip.dll`, no release.
- **GitHub Actions:** `.github/workflows/release-build.yml` restores the native dependency folder from `actions/cache` (key: the manifest's
  commit and the hash of `config_site.h` and `tools/Build-Softphone.ps1`), sets `OPMS_NATIVE_DEPS` to it, runs `tools/Build-Softphone.ps1`
  (online: the fetch from GitHub fills the cache the first time) before `tools/Build-Release.ps1`, and saves the cache.
- **Licences:** `THIRD-PARTY-NOTICES.txt` gains PJSIP (GPL v2 or later) and the parts of it the DLL contains, each with its own licence:
  libsrtp (BSD 3-clause, Cisco) and Speex (BSD 3-clause, Xiph.Org) from `third_party/`, libresample (LGPL 2.1,
  `third_party/resample`), the GNU C library's getopt in pjlib-util (LGPL 2.1 or later), the public-domain CRC-32, MD5 and SHA-1 code in
  pjlib-util, and PJSIP's own G.722 code. The LGPL parts may be conveyed under the GPL (LGPL 2.1, section 3) and their source goes with
  the release as below. The source archive of a release (`OpenPmsDental-<version>-source.zip`) carries PJSIP's source at the pinned commit as
  `third-party-source/pjproject-<tag>.zip` (`git archive` of the commit from the cache), so the Corresponding Source of the shipped
  `opms_sip.dll` goes with the release, as the TWAIN DSM's does.

#### 4.1.2 The shim's interface

Flat C functions with plain arguments (ints, UTF-8 strings, caller-owned buffers), `opms_sip.h`; no PJSIP type crosses it and **no PJSIP
struct is declared in C#**: the shim fills PJSIP's config structs itself, so a PJSIP upgrade that changes one fails to compile the shim
instead of crashing at run time. It returns PJSIP's status codes (0 is success) and has `opms_sip_status_text`.

| Function | What |
|---|---|
| `opms_sip_api_version` | The shim's interface version, checked by the C# layer before anything else. |
| `opms_sip_init(log_level, null_audio)`, `opms_sip_shutdown` | `pjsua_create`/`pjsua_init`/`pjsua_start` with no worker thread (`thread_cnt = 0`), no STUN or name server, message logging off, the user agent `OpenPMS-Dental`; `pjsua_destroy`. |
| `opms_sip_handle_events(msec)` | `pjsua_handle_events`: the C# layer's thread polls it, so PJSIP's SIP callbacks run on that thread. |
| `opms_sip_transport_create(kind, port, verify_server, &bound_port)` | A UDP, TCP or TLS transport (port 0: any free one). |
| `opms_sip_account_add(server, port, kind, user, password, srtp_mode, secure_signaling, do_register, &acc)`, `opms_sip_account_remove(acc)` | The phone system's account (registers, digest credentials, the realm `*`); removing it unregisters. `do_register = 0` is an account with no registration (direct calls in the tests). |
| `opms_sip_call_make(acc, uri, &call)`, `opms_sip_call_answer(call, code)`, `opms_sip_call_hangup(call, code)` | Place, answer (180 ringing or 200), end or decline. |
| `opms_sip_call_hold(call)`, `opms_sip_call_unhold(call)`, `opms_sip_call_transfer(call, uri)`, `opms_sip_call_dtmf(call, digits)` | Hold (re-INVITE sendonly), resume, blind transfer (REFER), DTMF. |
| `opms_sip_set_mute(mute)` | The microphone's level into the call (0 or 1). |
| `opms_sip_audio_device_count`, `opms_sip_audio_device_info(i, name, cap, &inputs, &outputs)`, `opms_sip_audio_set_devices(capture, playback)` | The audio devices, and the ones used (-1: the Windows default). |
| `opms_sip_poll_event(&kind, &id, &state, &code, text, cap)` | The next event: registration state, an incoming call, a call's state, its media (active, held, held by the other side), a received DTMF digit, a transfer's progress, a log line (level 3 or lower only, with the user part of every `sip:`, `sips:` and `tel:` address replaced by `***`, so no dialled number reaches the log). The shim maps PJSIP's enums to its own fixed numbers. |

The callbacks only put events in a queue the shim guards with a lock (media callbacks come on PJSIP's media thread); the C# layer drains
it. The shim connects a call's audio to the sound device when its media is active, disconnects it on hold, and plays the ring and
ringback tones (PJSIP's tone generator) while a call rings. Text from the network (the caller's address, a reason phrase) is cut to the
caller's buffer, always terminated.

#### 4.1.3 The C# layer

`OpenPmsDentalBusiness/Softphone/` (namespace `OpenPmsDentalBusiness.Softphone`, `#nullable enable`), no window and no database in it:

- **`SipLibrary`** loads `opms_sip.dll` by its full path next to the program (`NativeLibrary.Load`, never a search of `PATH`) and binds each
  export as a delegate (`Marshal.GetDelegateForFunctionPointer`; the project is C# 8, which has no function pointers); it checks the
  interface version. Behind **`ISipLibrary`**, so the engine's logic is tested with a fake too. Because PJSIP keeps its state in the DLL
  (`pjsua_var`, the Schannel state), two copies of the DLL under other names in one process are two independent softphones: the tests' way
  to call one softphone from another.
- **`SoftphoneEngine`** owns one thread, the only one that calls the library (`opms_sip_init` registers it with PJSIP): it runs the
  commands the program queues (start, register, dial, answer, hold, transfer, mute, DTMF, devices, stop) and polls events every 10 ms.
  Each command returns a `Task` whose `TaskCompletionSource` runs its continuations asynchronously, so no caller's code ever runs on the
  engine thread; the program never waits on it on the UI thread (`await` only). Events (registration, a call's state, an incoming call)
  are posted to the `SynchronizationContext` the program gives it (the main window's, so `BeginInvoke` underneath) and handlers run on the
  UI thread; a post that fails because the window is gone is logged and dropped, never thrown on the engine thread. `ICallerLookup` and
  `IPlacedCallReporter` are called on the thread pool, never on the engine thread. `StopAsync` hangs up, unregisters, waits up to 3
  seconds for the phone system's answer and destroys PJSIP on that thread; the thread then ends. The main window's FormClosing cancels the
  first close while the softphone runs, awaits `StopAsync` (at most 5 seconds) and closes again, so the registration is removed on exit and
  the UI thread never blocks. The thread is a background thread: a PJSIP that hangs cannot keep the process alive.
- **Registrations:** the shim turns RFC 5626 (SIP outbound) off for the account, so a registration is an ordinary binding of the
  workstation's contact (address and port); with it on, PJSIP derives `+sip.instance` from a hash of the host name, and a phone system that
  supports RFC 5626 could replace one computer's binding with another's should two ever register the same account.
- **`SoftphoneCall`** (number, direction, state: calling, ringing, early, connected, on hold, held by the other side, ended; start and
  connect times from a `TimeProvider`), **`SoftphoneRegistration`** (state, the phone system's code and reason).
- **`DialString`** turns what was typed or clicked into a SIP address: digits, `*`, `#` and a leading `+` are kept, the usual punctuation of
  a phone number (spaces, `-`, `.`, `(`, `)`) dropped, anything else refused; then `sip:<digits>@<server>:<port>` with the account's
  transport. 911 is dialled like any number (owner: emergency calling is the phone system's). A full `sip:` address is taken only from the
  program itself (the tests), never from a user's typing.
- **`CallerId`** reads the caller's number and display name from the remote address of an incoming call: untrusted, cut to 64 characters,
  digits and `+*#` for the number, printable characters for the name.
- **Settings:** `SoftphoneSettings` and `SoftphoneSettingsFile`, section 4.1.4.
- **`SoftphoneService`**: what the program holds (one instance, an instance field of the main window, no static state): it reads the
  settings, starts the engine when the softphone is on, restarts it after the settings change, and is the entry point of CRM-3c:
  `IsEnabledOnThisWorkstation`, `Dial(string number, long patNum = 0)` (normalises the number with `DialString`, opens or brings forward the
  softphone window and places the call). The main window passes it on (`FormOpenDental.S_GetSoftphone`).

#### 4.1.4 Settings: this workstation, local

- **`softphone.xml` in the program folder, beside `FreeDentalConfig.xml`**, read and written by `SoftphoneSettingsFile` only (the
  workstation's connection settings stay the API-0 and database code's; nothing of the softphone goes into `FreeDentalConfig.xml` or the
  database). Values: on/off (off by default; no file is off), SIP server (a host name or an IP address), port (default 5061 for TLS, 5060
  otherwise), transport (TLS preferred, TCP, UDP), user name, the password, and "check the phone system's certificate" (TLS; on).
- **The password is protected with DPAPI for the computer**, through the database connection's helper `CodeBase.MachineSecret` (called,
  not copied): `dpapi1$...` in the file, never in plain text, never in the database, never in a log or an exception message; the shim
  gets it only to answer the phone system's digest challenge. The window shows a stored password as unchanged dots and keeps it unless one
  is typed.
- **One SIP device per workstation** (owner, 2026-11-29): each workstation's file holds its own device's user name and password (the
  server is the same); the phone system's ring group rings them all on an incoming call ("Every softphone"). Values: also the SRTP
  choice (Optional, the default; Off; Mandatory). The transport (TLS preferred, TCP, UDP) is a setting too: a phone system may not offer
  TLS to third-party devices, and a TLS registration that fails says so, with what to try.
- **Who may change it:** the program folder of an all-users install is administrator-only, like `FreeDentalConfig.xml`, so a standard
  user cannot point the softphone at another server; Setup > Softphone needs the Setup permission and, when Windows refuses the write, says
  the settings are saved by starting Open PMS - Dental as an administrator (owner, 2026-11-29: the settings stay in Setup > Softphone). The audio devices are each user's own choice:
  `%LOCALAPPDATA%\OpenPMS-Dental\softphone-audio.xml`, by device name, changed in the softphone window.
- **Read as untrusted input:** `DtdProcessing.Prohibit`, a size limit (16 KB), each value checked (host names and addresses by their
  characters, a port 1 to 65535, the user name's SIP characters, lengths bounded); a bad file is refused whole, with a reason in the log,
  and the softphone stays off.
- **The phone system's certificate (TLS):** PJSIP checks the chain against the Windows certificate store and the server's name itself
  (RFC 5922): a wildcard certificate is refused, and an IP address in the settings matches only a certificate that names that address. A
  phone system with a self-signed certificate is trusted by importing its certificate into the computer's Trusted Root store, or the
  check is turned off for it (the how-to says what that gives up: with the check off, a machine in the middle could read the SRTP keys).
  The Test button shows PJSIP's reason when the TLS connection fails.
- **The network:** a TLS transport also listens (PJSIP always does; Schannel gives the listener a self-signed certificate of its own with
  a persistent key, `CN=lab.pjsip.org`), and over UDP the phone system sends calls to the workstation's address. No STUN, TURN, ICE or
  UPnP: the phone system and the workstations are on the office's network.
- **Windows Defender Firewall** (owner, 2026-11-29): the setup adds an inbound rule, so Windows does not ask on the softphone's first start
  and an incoming call reaches the workstation. The softphone's SIP transport and its media take any free port (port 0), so the rule is the
  program's, not a port's: **Open PMS - Dental softphone**, inbound, allow, for `OpenPmsDental.exe` in the program folder, every protocol,
  the **private and domain** profiles only (never public), no edge traversal, and no remote address limit (a phone system on a voice VLAN
  is on another subnet). Setup deletes the rule of that name for that program and adds it again at every install, so an upgrade or a moved
  folder leaves one rule; the uninstall deletes it. Both go through `netsh advfirewall firewall` with the rule's name and the program's path,
  so another installation's rule is never touched. A failure (a policy that manages the firewall, for example) is logged and never stops
  setup: Windows then asks as before. The rule is added whether or not the softphone is on: with it off, the softphone opens no port.

#### 4.1.5 Windows

Ordinary standalone windows (CLAUDE.md, "Native UI"), built in code on the layout grid (`UiGrid`), the theme's fonts and colours, the text
"Open PMS":

- **Softphone settings** (Setup > Softphone): the settings of section 4.1.4, and a **Test** button that registers with what is typed and
  shows the phone system's answer (registered, wrong password, no answer, the TLS reason). The test stops this workstation's running
  softphone first (one PJSIP per process, and a second registration of the same contact would replace the first) and the softphone
  starts again with the saved settings when the window closes.
- **Softphone** (the main menu's **Phone** item, shown only when the softphone is on; it shows the registration state): a number box with
  a dial pad, Call, Answer, Hang up, Hold/Resume, Transfer, Mute, the call's state and time, the microphone and speaker. During a call the
  dial pad sends DTMF.
- **Incoming call** notice: a small window brought to the front on every workstation, with the caller's number and name as the phone
  system sends them, Answer and Decline; the first workstation to answer takes the call and the phone system ends the others' ringing.
  Who the caller is comes in CRM-3b.

#### 4.1.6 What CRM-3b and CRM-3c plug into

- `ICallerLookup.LookupAsync(number, cancellationToken)`: the caller's contact or patient; CRM-3a's default `NoCallerLookup` finds
  nobody, and the notice shows the number. CRM-3b's API implementation calls `comm/contacts/Match`.
- `IPlacedCallReporter.ReportAsync(placedCall, cancellationToken)`: the engine calls it when a call it placed ends (number, patient,
  start, connect, end); CRM-3a's `NoPlacedCallReporter` does nothing. CRM-3b's posts to `comm/placedcalls`.
- `ISoftphoneLineSource`: the line and extension the API holds for this workstation (`comm/softphones/{ComputerNum}`), shown in the
  softphone window; CRM-3a's default has none.
- CRM-3c: `SoftphoneService.IsEnabledOnThisWorkstation` and `Dial(number, patNum)` (section 4.1.3).

#### 4.1.7 Tests

`tests/SoftphoneTests` (MSTest, `[assembly: DoNotParallelize]`: ports and files), no phone system and no audio hardware (the null audio
device), synthetic numbers (555-01xx):

- Settings: the file round trip; the password never in plain text in the file (the bytes are searched); a file from another computer's
  DPAPI, a DTD, an oversized file or a bad value refused whole; no file is off.
- `DialString` and `CallerId`: what is kept, dropped and refused, 911, a hostile remote address.
- The engine with a fake library: commands run on its own thread, events arrive on the given synchronisation context, the UI thread is
  never blocked (a command from a busy-waiting context completes), shutdown ends the thread.
- With the real `opms_sip.dll` (inconclusive when it has not been built): a **minimal registrar in the test** (UDP, digest MD5) for
  registration, a wrong password (the 401 after the credentials), a server that does not answer, unregistration, two workstations each
  with its own device and password (and one workstation's password refused for the other's device), and two softphones registered with
  one account at once; **two or three softphones on 127.0.0.1** (copies of the DLL) for a call each way, answer, decline,
  hold and resume (the other side sees the hold), DTMF, a blind transfer to a third softphone, SRTP between two of them, a call over TLS
  (Schannel; the callee's self-signed listener certificate refused with the check on, taken with it off), no dialled number in the log,
  an engine started again in the same process, and a clean shutdown with a call up.
- The windows: a layout audit of each state without drawing, and a gallery at 100% and 150% where WPF and WinForms draw (opt-in),
  as `tests/ImagingCaptureTests/CaptureSettingsGallery.cs` does.

What a phone system must offer, checked on it before an office turns the softphone on (the how-to lists it): a third-party SIP device for
each workstation and a ring group that rings them together, G.711 or G.722, and for encrypted calls TLS signalling with SRTP (SDES), which
the softphone takes when offered and does without otherwise (SRTP Optional).

## 5. Texts

Sent and received through the API (`comm/texts`), threaded with calls on the timeline. Which provider carries them is the API's integration,
configured in the API, not in the program (owner, 2026-11-29: "API should cover this"). Consent and
opt-out are recorded and checked by the API; STOP and START replies change the opt-out state there.

## 6. Rules that apply

- Off until the office turns it on; the program talks only to the office's own API and phone system, with the office's own accounts;
  never to Open Dental's servers (`NoHqTests`).
- No staff credential reaches the API (CLAUDE.md, "Identity and permissions"); the softphone's SIP credentials stay on the workstation and
  go only to the office's phone system.
- Permissions are the API's to check; the program hides what a user cannot do (section 2).
- Recordings and voicemail stream from the API and are not saved on the workstation.
- Synthetic data only in tests, screenshots and docs (555-01xx numbers).

## 7. Tests

- The CRM windows against the fake API server of API-0 (contacts, timeline, inbox, texts refused for opt-out, make patient, link patient),
  with layout audits or galleries at 100% and 150%.
- The softphone against a local test SIP server in the test process (register, place, answer, hold, transfer, a failed registration, the
  credentials never written in plain text, several workstations each registered with its own device).
- Number matching and the incoming-call popup without a window (logic out of form code-behind).

## 8. Packages

After API-0 (the API connection) and API-1 (Front Desk Devices), in the API mode's order ([openpms-api-mode.md](openpms-api-mode.md),
section 8):

| Package | What | Needs |
|---|---|---|
| CRM-1 (API-3) | Contacts and leads, the timeline, notes, the follow-up inbox and its count, make patient and link patient, the patient's Communication view; calls and voicemail as read views (design: section 11) | API-0; the API's `comm` contacts, notes, inbox, timeline |
| CRM-2 | Texts: threads, send, opt-out and consent results | CRM-1; a text provider behind the API |
| CRM-3a | The softphone core: PJSIP as a GitHub dependency and the program's shim, the local settings with this workstation's SIP device, registration with the phone system as a third-party SIP device, placing and answering calls, hold, transfer, mute, DTMF, audio devices, the incoming-call notice on every softphone (section 4.1) | Nothing of the API; a third-party SIP device per workstation and a ring group in the phone system (section 4.1.7) |
| CRM-3b | Who is calling (`comm/contacts/Match`) on the incoming-call notice, the placed calls reported (`comm/placedcalls`), the workstation's line from `comm/softphones/{ComputerNum}` | API-0, CRM-1, CRM-3a (its seams, section 4.1.6) |
| CRM-3c | Click to call everywhere: every window that shows a phone number gets the same click-to-call control, only where the workstation's softphone is on (owner, 2026-11-29; [roadmap](../roadmap.md)) | CRM-3a (`SoftphoneService.Dial`, section 4.1.3) |

Each gets its design section before code, a how-to guide with screenshots, and its tests.

## 9. The owner's answers (2026-11-29)

Recorded in [owner-questions.md](../decisions/owner-questions.md), "The CRM and scribing designs":

1. **The SIP library:** "Check reviews for these sip libs. Pick a solid one": PJSIP, through a thin P/Invoke layer over its C interface
   (section 4).
2. **Where the CRM lives:** "New module" (section 3).
3. **Softphone credentials:** "Will generate a single one and all workstations share." (superseded 2026-11-29: "One device per
   workstation", each with its own credentials, in a ring group; section 4).
4. **Incoming calls:** "Every softphone" (section 4).
5. **Call recordings:** "Unifi handles it. It's out of your scope" (section 4).
6. **911:** out of scope; the phone system and its carrier handle emergency calling (section 4).
7. **Texts:** "API should cover this"; the provider is the API's integration (section 5).

## 10. Sources

- The OpenPMS API: [proposal](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API/blob/main/docs/proposal.md) (4.2
  Communication), `openapi/comm.yaml`.
- Ubiquiti: [Using the UniFi Talk Softphone](https://help.ui.com/hc/en-us/articles/27791888654871-Using-the-UniFi-Talk-Softphone) (its own
  softphone, in the UniFi Identity app).
- A reseller's test of third-party softphones with UniFi Talk ("Add Third-Party Device", SIP host, port, user name and password):
  [UniFi Talk: testing third party softphone apps](https://blog.linitx.com/?p=6750).
- SIP libraries: [PJSIP](https://www.pjsip.org/) ([licensing](https://www.pjsip.org/licensing.htm), [documentation](https://docs.pjsip.org/)), [baresip](https://github.com/baresip/baresip),
  [SIPSorcery on NuGet](https://www.nuget.org/packages/SIPSorcery) (its licence's added restriction).

## 11. CRM-1: the CRM module, contacts, the timeline and the inbox

Package CRM-1 (API-3 in [the API mode's packages](openpms-api-mode.md), section 8), on API-0's connection (its sections 3.2, 3.3, 3.5 and
3.11). Port note: [CRM-1](../port-notes/CRM-1.md). Not here: texts (CRM-2), the softphone, who is calling and placed calls (CRM-3a, CRM-3b),
click to call (CRM-3c), and the Workflow and Front Desk windows (API-2, API-1).

### 11.1 When the module is there

The **CRM** module is in the module bar, after Manage, only when all three hold for the signed-in user:

1. this computer has an OpenPMS API address (API-0's `FreeDentalConfig.xml` element);
2. the server serves CRM-1: its capabilities list, in a part that is not turned off, every operation of the **core set** (`listCommContacts`,
   `getCommContact`, `updateCommContact`, `listCommContactTimeline`, `createCommNote`, `getCommNote`, `updateCommNote`, `listCommInbox`,
   `countCommInbox`; `ApiRouting.IsServed`);
3. the user has **Communication Contacts** (`CommContacts`, the fork's permission 10200).

Otherwise it is absent (not greyed): no button, no toolbar **Inbox**, no **Communication** in the Family and Chart modules, and no request
is sent. With no address the program sends nothing to the API, as before. A user without the permission opens no API session.

**When it is decided:** after each sign-in (start-up, log on again, user switch), on a background thread, so sign-in never waits for the
API: the user's session is opened (`ApiConnection.GetSession`, API-0's first use) and `GET /capabilities` read. Until the answer the module
is absent; with it the module bar, the toolbar and the two modules are updated on the UI thread. If the API cannot be reached (down, the
session refused) before the module first appears, it stays absent and the check is repeated at every refresh (11.5), so it appears when the
API is back; a permission or capability answer is final until the next sign-in. The decision is a pure function (`CrmAvailability.Decide`:
address, permission, capabilities or the error, to `Off`, `NoPermission`, `NotServed`, `Unavailable` or `Available`), tested without a
window.

**Once there, it stays for the sign-in** (review finding 5): only sign-in decides presence, so an outage never pulls the module or an open
contact window (with unsaved card edits) out from under the user. While the API is not answering, the module and its windows stay, a banner
says "The OpenPMS API at <address> is not answering; the CRM's lists may be out of date.", edits are kept and Save, Sort as and the other
writes are disabled until a refresh answers again. A session that has **ended** (`ApiSession.MessageEnded`: revoked, idle, its 12 hours
over) is a final state of its own, `Ended`: the banner says "The OpenPMS API session has ended. Log off and sign in again.", writes are
disabled and polling stops, because the program never opens another session for the same sign-in (API mode 3.5).

**Sign-ins are kept apart** (review finding 2). The main window's `CrmHost` carries a **sign-in generation**, a number it increments at
every sign-in and log off; a background check or poll records the generation it started under, and its result is dropped on the UI thread
when the generation has moved on, so user A's answer is never applied to user B's module bar. At log off and user switch the host is
stopped and detached (its timer stopped, its windows closed) **before** `ApiConnection.EndSession`, and the `CrmSession` is discarded.
`CommClient` is made with the `UserNum` it serves and refuses to send (an `ApiConfigurationException`, nothing sent) when `Security.CurUser`
is no longer that user, so a call still in flight at a switch cannot open a session for the next user before that user's permission check.
Checks and polls run on background threads (`IsBackground`), so exit never waits for a call's 30 seconds.

**The module's code paths** (review finding 13): a new `EnumModuleType.Crm`, added after `Manage` so the stored module numbers of the
existing modules do not change; its cases in `moduleBar_ButtonClicked` (Communication Contacts), `SetModuleSelected`, `AllNeutral`,
`UnselectActive`, `RefreshCurrentModule` and `ModuleBar.RefreshButtons`. `Security.GetModule` and `PermofModule` know modules 0 to 6
only, so a user whose last module was CRM gets `Security.GetModule(-1)` at log on again (the first module the user may open), and CRM is
not in the start-up module names (`/module=`, `dictionaryModuleTypes`): the module cannot be there at start-up, before the check answers.
The module button uses the existing `Call` picture (a telephone, in the icon manifest at 32 px), so no new icon is added.

**Operations outside the core set** each hide their own control when the server does not list them: add contact (`createCommContact`),
classify, merge, patient matches, link, unlink and create patient, note revisions, calls and the recording, voicemail and its audio, put
in inbox, handled, not a fit, reopen, and the status banner (`getCommStatus`).

### 11.2 The windows

All are ordinary windows (CLAUDE.md, "Native UI"): the contact window and the patient's Communication window can be minimised, maximised
and resized, and several stay open beside the program; the small dialogs are modal with OK and Cancel. Fonts and colours from `UiTheme`,
the layout grid's numbers (8 px padding, labels 6 px before their fields, fields 23 px on a 27 px pitch, dialog buttons bottom right 8 px
apart). Texts say "Open PMS" or "OpenPMS API". All are WPF (`WpfControlsOD`); the module's WinForms host is one
`ElementHost`, as the Imaging module's toolbar is.

**The module bar takes no space for a hidden CRM** (review finding 3). `ModuleBar.ComputeButtonSizes` and `GetButtonsHeight` give every
button a slot, hidden or not, and the main window places the signal grid under that height, so a hidden CRM button would move every
office's signal grid down by one button (57 px at 100%), against "nothing of it shows". The CRM button is therefore marked to take no slot
while hidden (it is last, so no other button moves); the other modules' hidden buttons keep their slots, as today. A test checks the
module bar's height with the CRM hidden equals its height today. Eight buttons need 464 px at 100% and 696 px at 150%, which fit above
the signal grid on a 1080-pixel screen at 150%; the gallery draws the bar both ways.

**Actions do not freeze the window** (review finding 14). Opening a contact, Save, Sort as, Merge, Link, Make patient, Handled, Not a fit,
Reopen and Play run their call on a background thread with the window's controls disabled and the wait cursor, and are applied on the UI
thread, as Setup's Test does (API mode 3.3): with the API down a call can take its 10 seconds to connect and 30 to answer. The adapters
stay synchronous; the window runs them off its thread and awaits that thread, never blocking its own. Failing fast for a while after an
outage, which API mode 3.3 left to "the first package that routes an area", is not added here: CRM-1 routes no area, and the banner
(11.1) already tells the user the API is down.

**The contact for callers with no caller ID** (review finding 11): the API keeps one contact (`IsNoCallerId`, `Phone` null) for calls
with no number. It cannot be updated, merged or put in the inbox (`409`), and may only be sorted New, Spam or Business, so for it the card
is read only, Merge, Put in inbox, Make patient and Link are hidden, and Sort as offers only those three stages. Its number shows as "(no
caller ID)".

- **The CRM module** (`CtrlCrm`, in the main window like the other modules): a toolbar (**Add contact**, **Refresh**), a banner when
  `getCommStatus` reports a source stale ("The phone system's call history has not been read since 10:42 AM: the inbox may be missing
  calls."), and four tabs:
  - **Contacts:** search by name or number (`Q`: a name, or at least three digits), **Stage** (the pipeline: All, New, Lead, New patient,
    Existing patient, Lost, Spam, Business), **Assigned to** (anyone, me, unassigned, a user), **Follow-up due**, **Sort** (Last heard,
    Name, Added, Follow-up, Status). Columns: Name, Phone, Stage, Source, Assigned to, Follow-up, Last heard, Open items. "Source" is the
    contact's `ReferralSource` (how they heard of the practice), else how it was created (Call, Text, Staff, Import). Double-click or
    **Open** opens the contact window. **More** loads the next page (`Offset`, 100 a page).
  - **Inbox** (the follow-up inbox): **Open** or **Closed in the last** N days (`ClosedDays`, 1 to 30, 4 by default), **Reason**, **Assigned
    to**, **Sort** (Newest, Waiting longest). Columns: Name, Phone, Why (the open items' reasons), Waiting since, Latest (the latest call's
    outcome or text's first words, as the API gives them), On a call now. Actions: **Open contact**, **Handled...** (a note, required:
    `handleCommInboxContact` with the row's open items), **Not a fit...** (a lost reason and an optional note: `markCommContactNotAFit`),
    and in the Closed view **Reopen** (the selected row's item closed most recently: `reopenCommInboxItem`). Its count is the toolbar's
    badge. **`SeenAt` is the server's clock** (review finding 4): it is the `ServerDateTime` of the `listCommInbox` answer that showed the
    row, kept with the row, never the workstation's time. A workstation clock ahead of the server's would otherwise let Handled close items
    with events the person never saw, defeating `changed_since_read`, and one behind would give false `409`s. A test runs the two clocks
    apart.
  - **Calls** (read only): **Direction**, **From** and **To** dates; columns Started, Direction, Number, Caller, Outcome, Duration,
    Answered by, Recording; **More** pages with `Offset`. **Play** and **Stop** for a call with a recording, shown only with Listen to
    Call Recordings (11.4).
  - **Voicemail** (read only): columns Left, Number, Caller, Mailbox, Duration, Heard, Transcript; **More** pages with `Offset`; **Play**
    and **Stop** (no permission: owner, 2026-11-28).
  - **Caller, not a contact name** (review finding 7): a call and a voicemail carry only `ContactNum` and `PatNum`, no name, so a contact
    name per row would need a `getCommContact` per row. The Caller column shows the call's `CallerName` and the formatted number, and the
    patient's name from the program's own patient by `PatNum` when there is one; **Open contact** opens the contact by its `ContactNum`.
    The missing name is listed in 11.8.
- **Add contact** (modal): number (required), first and last name; `createCommContact` returns the number's contact if it already has one,
  which then opens.
- **The contact window** (`FrmCrmContact`, one per contact): the card on the left, the timeline on the right.
  - The card: name, preferred name, phone and other phones, email, birth date, gender, address, city, state, ZIP, how they heard of the
    practice; stage, category and prospect status (and lost reason), the linked patient and how it was linked, opted out of texts, open
    inbox reasons; **Assigned to** and **Follow-up** (date and time in the practice's time zone, 11.6, or none). Read only on the card
    (review finding 17): the phone and other phones, the stage, category and prospect status (changed by Sort as), the linked patient
    (changed by Link, Unlink, Make patient), opted out (shown as "unknown" when the API gives `null`: the opt-out list could not be read),
    and the open inbox reasons. **Save** sends only what changed (`updateCommContact` with the `ETag` of what the window shows, 11.6); a
    field emptied is sent as `null`, which clears it. The
    API's rules are checked before sending (names 100 characters, an email with one `@` and a dotted domain, a birth date from 1900 to
    today, a two-letter state, a 5-digit or ZIP+4 code, the follow-up from now to two years ahead), the API checks them again.
  - **Sort as** (`classifyCommContact`) with a stage list and a **Sort** button, beside the read-only stage. The list is the stages
    Classify takes: New, Lead, **Patient** (Classify's own word: a lead becomes a new patient, anyone else an existing patient), Lost,
    Spam and Business (review finding 17); Lost asks for the reason; **Correction** marks a mistaken sort. **Merge...** picks another contact
    by search (a small window with the Contacts tab's search) and merges it into this one after a confirmation (`mergeCommContacts`,
    `If-Match` of this contact); the merged-away contact's open window, if any, is closed with "This contact was merged into another one."
  - **Make patient** and **Link to patient** (11.3); **Unlink** for a linked contact; **Open chart** goes to the linked patient in the
    program (the main window's patient, Family module).
  - **Call** is there and disabled, with the tool tip "Calling comes with the softphone." The seam: the window takes an optional action
    that dials a number; CRM-3c passes it and the button turns on. Nothing else of calling is in CRM-1.
  - **Add note** (`createCommNote`, with **Also put in the inbox** for a general note: `PutInInbox`); **Edit note** for a note of the
    user's own or with Commlog Edit, which reads the note alone first (`getCommNote`, its `ETag`) and saves with `If-Match`
    (`updateCommNote`); **History** lists its earlier versions (`listCommNoteRevisions`); notes are never deleted. **Put in inbox...**
    (`putCommContactInInbox`, a note required).
  - The timeline (`listCommContactTimeline`, newest first, 100 at a time, **More** pages back with `Offset`, 11.5): When, What (Call, Placed call,
    Voicemail, Text, E-mail, Fax, Note, Change, Inbox), In/Out, the API's summary line, By (the user's name). A note attached to a call is
    shown under it, indented. A `Change` is worded from its `Change` object where the API gives one ("Sorted as Lead", "Assigned to
    alex"), else the summary. Texts appear as the API lists them (no thread or send: CRM-2).
- **Patient matches** (`FrmCrmPatientMatch`, modal, from **Make patient** or **Link to patient**): the charts that may be this person
  (`listCommContactPatientMatches`: name, birth date, status, guarantor, matched on phone, name or email). **Link** links the selected
  chart (`linkCommContactPatient`, `SetGuarantor` true); **Other patient...** links a chart chosen in the program's patient select window;
  **Make new patient** creates the chart from the contact (`createCommContactPatient` with the `PatNum`s shown as `ShownPatNums`) and then
  opens it. Link and Other patient need Patient Edit; Make new patient needs Patient Create; each button is hidden without its permission
  and the window is not offered when both are missing. A `409` `duplicates_changed` says "A chart that may be this person was added since
  the list was shown. Look at the list again." and the list is read again.
- **The patient's Communication window** (`FrmCrmPatientComm`): a **Communication** button on the Family and Chart modules' toolbars
  while the CRM is available; it is there but disabled while no patient is selected, as the modules' other patient buttons are (review
  finding 17), and absent when the CRM is not available. It lists the contacts linked to the patient (`listCommContacts` with `PatNum`)
  and shows the selected one's timeline, read only, with **Open contact**. The patient's commlog is the program's own and stays as it is:
  this window shows the API's timeline beside it and copies nothing into it. A patient with no linked contact shows "No contact in the
  CRM is linked to this patient." 
- **Setup > CRM** (`FrmCrmSettings`, Setup permission, shown only while the CRM is available): the refresh interval (11.5).

### 11.3 Make patient and Link to patient

Both start with the duplicate check, so a person who already has a chart is not given a second one: the window of 11.2 shows the
candidates first. Making a patient carries the contact's details (`CreatePatient` uses them: nothing is typed again), makes the chart its
own guarantor with the practice's default provider and billing type (the API's rules, not the program's), and the contact becomes a
converted prospect; when the API left the email off because another chart has it (`EmailLeftOut`), the window says so. After either, the
contact is read again (its `ETag` too) and the main window selects the patient. The API writes the patient (`patient.created`); the
program writes no row of its own for it. The program's caches of the patient are refreshed from the database as for a patient another
workstation added (the patient is read by `PatNum` when selected).

### 11.4 Recordings and voicemail

Played in the program from memory, never written to a file, and freed when stopped or the window closes (section 6). The audio is read
with a new transport call for media answers (`ApiTransport.SendForMedia`: a `GET` whose operation answers with no JSON body, the answer's
media type checked against the list the caller allows, `audio/wav` and `audio/mpeg`, at most the transport's 16 MB, refused as a whole
otherwise, the operation's `x-permission` and problem details as for JSON calls). No `Range` is sent, and a `206` is refused: the
program always asks for the whole recording. 16 MB is about 17 minutes of 8 kHz 16-bit PCM, or over an hour of 32 kbps MP3; a longer one
is refused with "This recording is longer than Open PMS can play (more than 16 MB)."

**Played through NAudio** (review finding 6), a .NET audio library declared from NuGet (MIT licence; locked by version and content hash
in the offline package folder, CLAUDE.md "Declare dependencies, never copy their source"; its newest stable release when CRM-1 is built).
Its own wave-out device plays from a `MemoryStream`: a WAV through its WAV reader (PCM, and mu-law, A-law and ADPCM through Windows'
codecs), an MP3 through Windows' Media Foundation decoder (NAudio's stream reader for Media Foundation). This replaces an earlier plan to
call Windows' `PlaySound` and to wrap MP3 frames by hand, which the review found risky: `PlaySound` plays one sound per process, so the
program's own signal sounds (which use it) would cut a recording off; it needs its buffer pinned until it stops; it gives no end notice;
and a hand-written MP3 frame parser is a new reader of untrusted input. NAudio's player tells the window when the sound ends, so the bytes
are freed at the natural end too. The program keeps only the media-type and size checks, done before NAudio sees the bytes.

Play, Stop, one recording at a time. `getCommCallRecording` needs Listen to Call Recordings: without it the Recording column says whether
one exists and Play is not shown; the API checks again (`403`). A voicemail whose `IsAvailable` is false shows "No longer on the phone
system" and no Play. A recording or voicemail `404` says "The phone system no longer has this recording." (not the merged-contact message,
11.6). Anything NAudio cannot open gives "Open PMS cannot play this recording (its format is ...)."

### 11.5 Refresh: polling, its interval a setting

API-0 has no event stream (`GET /api/v1/events` is designed for later, the API mode 3.6), so CRM-1 polls:

- **Only while the user is active** (review finding 1). A timer that sent the token all day would keep an idle session alive past the
  practice's log-off-after-inactivity, which the API applies to the session, and API mode 3.5 forbids refreshing "on a timer". So a poll is
  sent only when the user was active (`Security.DateTimeLastActivity`, which the program already keeps) within the last **10 minutes**, a
  second setting (`ForkCrmPollActiveMinutes`, 1 to 120, 10 by default, beside the interval in Setup > CRM). An idle workstation stops
  polling, its badge keeps the last count with "Not refreshed while this computer is idle" in its tool tip, and the next input resumes
  polling at once. The session's own refresh then stays lazy, as API-0 designed it. Owner question: whether a CRM shown all day may keep its
  session alive instead (it would need an exception recorded in API mode 3.5).
- **The inbox count** (`countCommInbox`) for the toolbar's **Inbox** badge (the number of contacts; nothing shown at 0), on a background
  thread every interval while the CRM is available and the user active. The module's Inbox tab, while it is on screen, reads its first
  page again at every interval (keeping the selection): `NewestItemNum` ignores new numbers, calls waiting for a note and items staff put
  in (review finding 17), so a changed count alone would miss them. The status banner is read at the same time (`getCommStatus`).
  Clicking the toolbar's **Inbox** opens the CRM module on its Inbox tab.
- **An open contact window** reads its timeline's first page again every interval while it is the active window and no note is being
  edited (review finding 8). Entries have no ID of their own, so each is keyed by (`Kind`, `Resource`): a new key is added at the top
  without moving what the user scrolled to, and an entry whose key is already shown **replaces** it (a call's outcome is read from the
  phone system later; notes are attached later). When a new `Change` entry arrives and the card has no unsaved edits, the contact is read
  again (its `ETag` too), so the card is not stale and Save does not meet a `412`; with unsaved edits the card keeps them and shows "This
  contact was changed elsewhere; Save will be refused. Close and reopen it to see the change."
- **Paging back** uses `Offset` within the first read, not only `Before`: `Before` is exclusive, so entries that share the oldest page's
  timestamp would be skipped. **More** reads the next page with `Offset` and drops any key already shown. The Contacts tab's **More**
  drops a `ContactNum` already shown, since new callers sorted by Last heard can move rows between pages.
- **The interval is a setting** (CLAUDE.md, "Behaviour values are settings, edited in Open PMS"): the program owns it (the API serves no
  setting for it), so it is a fork-owned preference row, `ForkCrmRefreshSeconds` (`PrefC.GetRawOrDefault` and `PrefC.UpsertRaw`; no
  migration: a missing row reads as the default), **60 seconds** by default, 15 to 3600, edited in Setup > CRM. A change signals the
  preferences cache and takes effect at each workstation's next refresh. A row in Open Dental's `preference` table looks like a row of an
  Open Dental table, which CLAUDE.md's schema rule forbids adding (review finding 16); it follows the fork's established exception for
  preference rows of its own, named with the `Fork` prefix so a later Open Dental name cannot clash: B-SERVER's
  `ForkReportsIncompleteProcsAllNoNotes` and `ForkReplicationSignalLookbackMs`, and `ForkInventoryTrackingEnabled`
  (`OpenPmsDentalBusiness/Db Multi Table/InventoryTracking.cs`). Such a row changes no column, key or Open Dental row, so Open Dental's next
  schema still applies on top and `SchemaVerifier` still matches.
- Polling stops at log off, exit and while the CRM is unavailable (then only the availability check runs at that interval). A refresh
  never overlaps itself, never blocks the UI thread (the call runs on a background thread, the result is applied with `BeginInvoke`), and a
  failed one is logged once and retried at the next interval; the badge keeps its last count and its tool tip says when it was last read.
- When CRM-3b or the API's event stream arrives, events replace the timers (`comm.inboxitem.*`, `comm.contact.updated`,
  `comm.note.*`); the setting then applies only to the fallback.

### 11.6 Adapters

In `OpenPmsDentalBusiness/Api/Comm/` (`#nullable enable`, C# 8), no window code:

- **Generated types and table:** the 27 operations CRM-1 uses are added to `tools/api-client/operations.txt` and
  `ApiModels.g.cs` regenerated at **the same pin** (commit `48f76936`, unchanged). The generator learns two shapes `comm.yaml` uses:
  `oneOf: [X, {type: 'null'}]` is X that may be null, and `allOf: [X]` around an enum is X (both were `JsonElement` or empty classes);
  API-0's types come out unchanged.
- **`CommClient`**: one method per operation, synchronous through API-0's transport and the signed-in user's session
  (`ApiConnection.GetSession`, passed in as a function so the tests pass their own). Path values by name, query parameters formatted
  invariantly (`ToString(CultureInfo.InvariantCulture)`, times ISO 8601 with their offset, `Kinds` comma-separated), one page per call.
  `Idempotency-Key` on every create and action (the transport adds and keeps it for its one retry).
- **Which `ETag` an update sends** (review finding 9): the `ETag` **of what the window shows**, passed in by the window, never the latest
  one in the shared store. If the Inbox tab's Not a fit refreshed a shared `ETag` while a contact window stayed open, that window would
  otherwise save over values it never displayed. So `If-Match` on every update, merge, link and unlink comes from the `ETag` the window
  read with the contact it shows (`getCommContact` when it opens; a list never supplies one, 3.3) and kept with that contact;
  `ApiConnection.ETags` keeps them by resource path (`/comm/contacts/{ContactNum}`, `/comm/notes/{NoteNum}`) only as API-0's store for the
  session, cleared at log off. An update without an `ETag` sends nothing and tells the user to open the contact again.
  `markCommContactNotAFit` and `handleCommInboxContact` answer without an `ETag`, and `createCommContactPatient` without one either, so after
  any of them the contact is read again before the next update; a merged-away contact's `ETag` is forgotten.
- **Permissions in messages** (review finding 10): API-0's `403` text ("Not authorized for" the operation's `x-permission`) names the
  permissions by their enum names ("CommContacts, CommlogEdit"), which a person should not read. The text uses their display names
  (`GroupPermissions.GetDesc`: "Communication Contacts, Notes and Inbox", "Commlog Edit"), a change to API-0's message that every later
  package shares. `updateCommNote` gets its own message: "Only the note's author, or a user with Commlog Edit, can change this note.",
  because its `x-permission` lists both while only another user's note needs Commlog Edit (11.8).
- **Clearing a field:** the shared JSON options leave out `null`s, and `updateCommContact` takes `null` as "clear". `CommContactUpdate`
  gets a hand-written partial declaration (beside the generated file, which is not edited) with the set of fields to send as `null` and a
  converter that writes exactly the fields set plus those, by their specification names.
- **Problem details to messages:** API-0's mapping (`403` "Not authorized for" the operation's permission, `409` and `422` the problem's
  title, the request ID kept) plus the CRM's words: `412` "This contact (note) was changed on another computer. Close it and open it again
  to see the change."; `409` `duplicates_changed` and `changed_since_read` (Handled: "Something new arrived for this contact after you
  opened it. Look at it again before marking it handled."). A `404` means "merged into another one" only for the operations on
  `/comm/contacts/{ContactNum}` (review finding 12), where it closes the contact's window with "This contact was merged into another one.";
  a `404` for a recording or voicemail means the phone system no longer has it (11.4), and for a note that it is gone. The API down: the
  banner of 11.1.
- **Logic out of the windows** (each testable without a window or database): `CrmAvailability` (11.1); `CommContactEdit` (the card's
  values, their checks and the update with its fields to clear); `CommFormat` (phone numbers from E.164 to the practice's format,
  stages, reasons, outcomes, durations, the practice time zone's wall-clock time from capabilities' `TimeZone` with the workstation's
  zone only when that name is unknown, logged once); `CommTimelineRows` and `CommInboxRows` (answers to grid rows); `CommAudio` (the WAV
  checks and the MP3 wrapping); `CrmRefreshSetting` (the preference and its bounds); `CrmRefreshState` (what a poll's answer changes:
  the badge, a reload of the inbox tab, the availability).
- **State:** none static. `CrmSession` (business) holds the sign-in's availability, features served, time zone and `CommClient`; the
  main window owns one per sign-in (`CrmHost`, in the program: the timer, the background calls, the module bar and toolbar updates) and
  passes it to the module, the Family and Chart modules and the windows.
- **Permissions:** hidden in the UI (`Security.IsAuthorized(..., suppressMessage:true)`), enforced by the API. The module needs
  Communication Contacts; Make new patient Patient Create; Link, Other patient and Unlink Patient Edit; Play a recording Listen to Call
  Recordings; editing another user's note Commlog Edit; Setup > CRM Setup; voicemail none.
- **The security log:** the API writes its entries under the real user (API mode 3.6); the program writes none for the CRM's actions.

### 11.7 Tests

In `tests/OpenPmsApiTests` (`[assembly: DoNotParallelize]`, the fake API on loopback), the fake API learns the communication part
(`FakeCommApi`, synthetic contacts with 555-01xx numbers and example.com addresses, per-user permissions, `ETag`s per object):

- the generated file at the pin with the CRM's operations, and the generator's two new shapes (and API-0's types unchanged);
- from the review: a poll not sent while the user is idle and resumed on input; a result of an earlier sign-in generation dropped, and a
  `CommClient` call refused when the signed-in user changed; the module bar's height unchanged with the CRM hidden; `SeenAt` the server's
  `ServerDateTime` with the workstation's clock hours apart; the module kept through an outage and an `Ended` session; the window's own
  `ETag` sent, not a newer one from the store; the `403` text in display names; the no-caller-ID contact read only; a recording's `404`
  not worded as a merge; the timeline refresh replacing an entry by (`Kind`, `Resource`) and paging by `Offset` without duplicates;
- availability: no address (nothing sent), no permission (no session opened), not served (a part off, an operation missing), the API
  down (unavailable, served again when it is back), served;
- list and search (`Q`, stage, assignee, follow-up due, sort, paging, the query formatted invariantly); the card and timeline (paging
  back with `Before`, changes worded, notes under their call); create contact (the existing contact returned);
- update: only changed fields sent, a cleared field sent as `null`, the `ETag` as `If-Match`, `412` to the contact's message, an
  update without a read `ETag` not sent; classify (Lost needs a reason); merge (`If-Match`, the merged contact forgotten);
- notes: create (with `PutInInbox`), edit with `ETag` and `412`, revisions, another user's note refused (`403` to "Not authorized for
  Commlog Edit");
- make patient (`ShownPatNums` from the matches; `409` `duplicates_changed` to its message; `EmailLeftOut`), link and unlink;
- the inbox: list open and closed, Handled (items and `SeenAt` sent; `409` `changed_since_read`), Not a fit, Reopen, put in inbox, the
  count; `403` for a user without Communication Contacts, and the controls hidden for the missing permissions (`CrmPermissions`);
- calls and voicemail lists; a recording played only with the permission (`403` otherwise), a media answer of another type or over 16 MB
  refused, the WAV and MP3 checks;
- the refresh: the setting's default, bounds and stored value; a poll that changes the badge and reloads the inbox; no overlap; a
  failure kept quiet until the next one;
- no request to any host but the configured one, no token or body in the log (API-0's checks over the CRM's calls);
- the windows' layout audit (every control inside, no overlap, no text cut) for the module and each window in their states, at 100% and
  150%, everywhere; the gallery and the how-to pictures opt-in (`OPMS_CRM1_GALLERY`, `OPMS_UI_DOC_SCREENSHOTS`), drawn on a connected
  desktop.

`NoHqTests`, `BrandTests`, `element_inventory.py --check` and `colour_literals.py --check` keep passing. No approval is added to
`approved.tsv`: the owner reviews the gallery first.

### 11.8 What the API's specification lacks for these windows, and its answers

CRM-1 asked the API's session six things (the windows work without them). The answers (2026-11-29, owner-decided, in the Architecture
decisions log) are being added to the specification; until the pin moves, the program reads each one when the server's answer has it
(`CommExtras` and the hand-written partial declarations beside the generated file, which keep members the pinned types do not know), and
shows nothing of it otherwise. When the pin moves, `CommExtras` is the one place that reads the generated properties instead.

1. **The pipeline.** The stages stay as they are. Each contact gets two derived facts, never set by staff: **Contacted** (`State`
   NotYet, Tried or Reached, and `DateTime`) and **Booking** (`State` None, Scheduled or FirstVisitDone, and `AptDateTime`). The Contacts
   tab's Contacted and Booking columns appear when the server's contacts carry them (section 3).
2. **The source.** A list the practice sets (a setting of the communication part); contacts filter and sort by it, and a counts-by-source
   read serves reports. The Contacts tab's **Source** filter appears when the server's contacts carry a `Source`, and sends `Source`.
3. **Events.** An event stream (Server-Sent Events) for staff clients. The refresh is behind one seam (`ICrmRefreshTrigger`): today a timer
   (`PollingRefreshTrigger`, 11.5); an event-stream trigger replaces it, the timer kept as its fallback.
4. **Editing a note.** A note of one's own needs Communication Contacts only; another user's also Commlog Edit. The program already checks
   that (`CrmPermissions.CanEditNote`).
5. **Calls and voicemails** get a `ContactName`. The Caller column uses it when present, else the caller ID name and the program's patient.
6. **List items** carry their own `ETag`. A contact opened from a list with one is shown as it is and saved with that `ETag`, with no
   second read; without one, the window reads the contact alone first (as 3.3 expects).

### 11.9 The design review (2026-11-29)

Reviewed once by a read-only reviewer against `comm.yaml`, API-0's code and the main window's: 17 findings, applied above. Must fix: the
poll keeping an idle session alive (11.5, polling only while the user is active); races at log off and user switch (11.1, a sign-in
generation, the host stopped before the session ends, `CommClient` bound to its user); a hidden CRM button taking a module bar slot (11.2);
`SeenAt` taken from the server's clock (11.2); presence decided only at sign-in, with an `Ended` state (11.1). Should fix: playback through
NAudio instead of `PlaySound` and a hand-written MP3 parser (11.4); the Caller column without a request per row (11.2, 11.8); timeline paging
by `Offset`, entries keyed and replaced, the card re-read on a change (11.5); the window's own `ETag` (11.6); permissions by display name
in messages (11.6); the contact for callers with no caller ID (11.2); the `404` wording scoped to contacts (11.6); the module's code paths
named (11.1); actions off the UI thread (11.2). Consider: sections 1 and 3 brought in line with section 11 (section 8 keeps its CRM-3 row,
which the roadmap's CRM-3a, 3b and 3c refine); the `Fork` preference row's precedent cited (11.5); the smaller points (11.2, 11.5).
