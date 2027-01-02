# CRM: leads, calls and texts in the program

Owner decisions ([owner-questions.md](../decisions/owner-questions.md); [roadmap.md](../roadmap.md), "CRM: leads, calls and texts"):
2026-11-26: "Add CRM functionality with lead tracking and in program VOIP calls (integrating with [the office's phone system]) and text"; 2026-11-28: "Same
thing: the CRM module uses the communication API", and "OpenPMS has native softphone with local config to toggle. communication API is for
call log, texting, etc". 2026-11-29: features built on the OpenPMS API come first ([openpms-api-mode.md](openpms-api-mode.md), section 1).

> **Status (2026-11-29): designed; the owner answered its seven questions the same day (section 9).** Packages in section 8. CRM-1 (the
> CRM module) is built: its design is section 11, its port note [CRM-1](../port-notes/CRM-1.md). CRM-3a, the softphone core, is built
> (section 4.1; [port note](../port-notes/CRM-3a.md)). CRM-1b, the module's flow and navigation after the practice's CRM website, is
> built (section 12; [port note](../port-notes/CRM-1b.md)); its gallery was approved on 2026-11-30 (12.14, step 9). CRM-2, texts, is built
> (section 14; [port note](../port-notes/CRM-2.md)); its gallery was approved on 2026-11-30 (14.17, step 9; `G-CRM-2`). CRM-3c, click to call everywhere, is built
> ([click-to-call.md](click-to-call.md); [port note](../port-notes/CRM-3c.md)) and CRM-3b, who is calling, is built (section 13;
> [port note](../port-notes/CRM-3b.md)); their galleries were approved on 2026-11-30 (`G-CRM-3c`, `G-CRM-3b`). The CRM's packages are all built.

## 1. What it is

The program's side of the CRM. Everything the CRM stores lives in the OpenPMS API's **communication part**
([`openapi/comm.yaml`](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API/blob/main/openapi/comm.yaml)): contacts and
prospects, their timeline, notes, calls, voicemail, texts, e-mails, faxes, opt-outs, the follow-up inbox, phone lines and each
workstation's softphone settings (without credentials). The program adds no table of its own for it. It brings three things:

1. **The windows** staff use: contacts and leads, the follow-up inbox, a contact's timeline, texts, and the patient's side of it.
2. **A native softphone** in the program, turned on per workstation in its local settings, that registers with the office's phone system
   as a SIP device and places and answers calls.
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
| A lead becomes a patient, keeping its history | `.../PatientMatches`, `.../LinkPatient`, `.../CreatePatient` | Patient Edit (creating a chart named Patient Create until 2026-12-22, which no group can be given) |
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
- **One SIP device per workstation** (owner, 2026-11-29: "One device per workstation", the phone system's documented way; it supersedes the
  same day's "Will generate a single one and all workstations share."): the office creates one third-party SIP device per workstation in
  its phone system, each with its own credentials, kept on that workstation protected with DPAPI for the computer, as the database
  connection's are; they go only to the phone system. A **ring group** in the phone system rings every workstation's device together on an
  incoming call; each workstation calls out under its own device. Nothing in the program assumes the workstations share credentials: a
  phone system that takes several registrations of one account works the same way.
- **Registers with the phone system as a third-party SIP device.** A phone system that accepts third-party devices lets an administrator
  add one and gives its SIP server, port, user name and password; the softphone uses those. What a phone system allows (third-party
  devices, how many, codecs, TLS for the signalling and SRTP for the media) differs between systems and plans, so the transport and SRTP
  are settings of the workstation (section 4.1.4), and an office checks them on its own system.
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
    SIP phone system that offers SRTP speaks. A setting of the workstation, **Off by default** (owner, 2027-01-01; a
    settings file without the entry, from when Optional was the default, is read as Optional), Optional (offered over TLS only, so the keys never
    cross the network in clear; a call without it is taken; over TCP and UDP the library is told Off, because PJSIP refuses every call of
    an account that asks for SRTP without secure signalling, also when SRTP is optional), or Mandatory (over any transport): a softphone that requires SRTP gets
    "488 Not Acceptable Here" from a phone system that offers plain RTP, as third-party phones report from such systems.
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
  choice (Off, the default; Optional; Mandatory). The transport (TLS preferred, TCP, UDP) is a setting too: a phone system may not offer
  TLS to third-party devices, and a TLS registration that fails says so, with what to try.
- **Who may change it:** the program folder of an all-users install is administrator-only, like `FreeDentalConfig.xml`, so a standard
  user cannot point the softphone at another server; Setup > Manage > Softphone needs the Setup permission and, when Windows refuses the write, says
  the settings are saved by starting Open PMS - Dental as an administrator (owner, 2026-11-29: the settings stay in Setup > Manage > Softphone). The audio devices are each user's own choice:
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

- **Softphone settings** (Setup > Manage > Softphone): the settings of section 4.1.4, and a **Test** button that registers with what is typed and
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
  hold and resume (the other side sees the hold), DTMF, a blind transfer to a third softphone, SRTP between two of them, a
  workstation on Optional calling and called over UDP, TCP and TLS, a call over TLS
  (Schannel; the callee's self-signed listener certificate refused with the check on, taken with it off), no dialled number in the log,
  an engine started again in the same process, and a clean shutdown with a call up.
- The windows: a layout audit of each state without drawing, and a gallery at 100% and 150% where WPF and WinForms draw (opt-in),
  as `tests/ImagingCaptureTests/CaptureSettingsGallery.cs` does.

What a phone system must offer, checked on it before an office turns the softphone on (the how-to lists it): a third-party SIP device for
each workstation and a ring group that rings them together, G.711 or G.722, and for encrypted calls TLS signalling with SRTP (SDES), which
the softphone takes when offered and does without otherwise when SRTP is set to Optional. Over TCP or UDP Optional's calls are not
encrypted.

## 5. Texts

Sent and received through the API (`comm/texts`), threaded with calls on the timeline. Which provider carries them is the API's integration,
configured in the API, not in the program (owner, 2026-11-29: "API should cover this"). Consent and
opt-out are recorded and checked by the API; STOP and START replies change the opt-out state there.

Package CRM-2's design (texts in the contact window's History and the patient's Communication window) is section 14, which holds where
the two differ.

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
| CRM-1b | The CRM module's flow and navigation after the practice's CRM website, which staff already use: its tabs, lists, columns, actions and words, in this program's look (design: section 12; designed, the owner's answers in 12.15) | CRM-1; FORKSET; API-PIN2 (the specification pin with the lead sources, the wait colours, `listCommLiveCalls` and `assignCommCallNumber`) |
| CRM-2 | Texts: threads, send, opt-out and consent results (design: section 14, the owner's answers in 14.18; built, [port note](../port-notes/CRM-2.md), its gallery approved 2026-11-30) | CRM-1, CRM-1b; a text provider behind the API |
| CRM-3a | The softphone core: PJSIP as a GitHub dependency and the program's shim, the local settings with this workstation's SIP device, registration with the phone system as a third-party SIP device, placing and answering calls, hold, transfer, mute, DTMF, audio devices, the incoming-call notice on every softphone (section 4.1) | Nothing of the API; a third-party SIP device per workstation and a ring group in the phone system (section 4.1.7) |
| CRM-3b | Who is calling (`comm/contacts/Match`) on the incoming-call notice, the placed calls reported (`comm/placedcalls`), the workstation's line from `comm/softphones/{ComputerNum}` (design: section 13, the owner's answers in 13.12; built, [port note](../port-notes/CRM-3b.md), its gallery approved 2026-11-30) | API-0, CRM-1, CRM-3a (its seams, section 4.1.6) |
| CRM-3c | Click to call everywhere: every window that shows a phone number gets the same click-to-call control, only where the workstation's softphone is on (owner, 2026-11-29; [roadmap](../roadmap.md); design and audit: [click-to-call.md](click-to-call.md); built, slices 1 to 6, its gallery approved 2026-11-30) | CRM-3a (`SoftphoneService.Dial`, section 4.1.3) |

Each gets its design section before code, a how-to guide with screenshots, and its tests.

## 9. The owner's answers (2026-11-29)

Recorded in [owner-questions.md](../decisions/owner-questions.md), "The CRM and scribing designs":

1. **The SIP library:** "Check reviews for these sip libs. Pick a solid one": PJSIP, through a thin P/Invoke layer over its C interface
   (section 4).
2. **Where the CRM lives:** "New module" (section 3).
3. **Softphone credentials:** "Will generate a single one and all workstations share." (superseded 2026-11-29: "One device per
   workstation", each with its own credentials, in a ring group; section 4).
4. **Incoming calls:** "Every softphone" (section 4).
5. **Call recordings:** "[The phone system] handles it. It's out of your scope" (section 4).
6. **911:** out of scope; the phone system and its carrier handle emergency calling (section 4).
7. **Texts:** "API should cover this"; the provider is the API's integration (section 5).

## 10. Sources

- The OpenPMS API: [proposal](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API/blob/main/docs/proposal.md) (4.2
  Communication), `openapi/comm.yaml`.
- SIP libraries: [PJSIP](https://www.pjsip.org/) ([licensing](https://www.pjsip.org/licensing.htm), [documentation](https://docs.pjsip.org/)), [baresip](https://github.com/baresip/baresip),
  [SIPSorcery on NuGet](https://www.nuget.org/packages/SIPSorcery) (its licence's added restriction).

## 11. CRM-1: the CRM module, contacts, the timeline and the inbox

Package CRM-1 (API-3 in [the API mode's packages](openpms-api-mode.md), section 8), on API-0's connection (its sections 3.2, 3.3, 3.5 and
3.11). Port note: [CRM-1](../port-notes/CRM-1.md). Not here: texts (CRM-2), the softphone, who is calling and placed calls (CRM-3a, CRM-3b),
click to call (CRM-3c), and the Workflow and Front Desk windows (API-2, API-1).

### 11.1 When the module is there

> **UI-ORG-1 (owner, 2026-12-02, [ui-organization.md](ui-organization.md) question 4: "Hide only if unusable"; rule U8) replaces when the
> CRM's entries are shown.** The **CRM** module, the toolbar's **Inbox**, **Communication** in the Family and Chart modules and **Setup > CRM**
> are always there, never put in after the background check, so the module bar and the menus never change while staff work (since 2026-12-31 also not by an API
> address: [no-api-question.md](no-api-question.md), section 2; only **Basic Modules Only** leaves them out). The check below still runs after each sign-in;
> it decides whether the module shows its lists, that it is loading, or why it cannot be shown (`CrmEntry`), as the other modules do, and it asks again by itself.
> **Communication** says the same in a message while the CRM is
> not there. A user without **Communication Contacts** sees the module and its buttons and is refused with the permission's name when
> clicking them, as Open Dental's modules refuse; no API session is opened for that user. The toolbar's Inbox sits after the program links'
> buttons, beside Workflow alerts (U4). The rest of this section is CRM-1's original design where the paragraph above does not change it.

CRM-1 showed the **CRM** module in the module bar, after Manage, only when all three held for the signed-in user:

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
API is back; a permission answer is final until the next sign-in. Since API-RECONNECT (API mode 3.13; owner, 2026-12-13) a capability
answer is not: `NotServed` is checked again at every refresh too, so the CRM appears when the API's communication part is turned on or its
service is back, without a new sign-in. The decision is a pure function (`CrmAvailability.Decide`:
address, permission, capabilities or the error, to `Off`, `NoPermission`, `NotServed`, `Unavailable` or `Available`), tested without a
window.

**Once there, it stays for the sign-in** (review finding 5): only sign-in decides presence, so an outage never pulls the module or an open
contact window (with unsaved card edits) out from under the user. While the API is not answering, the module and its windows stay, a banner
says "The OpenPMS API at <address> is not answering; the CRM's lists may be out of date.", edits are kept and Save, Sort as and the other
writes are disabled until a refresh answers again. A session that has **ended** is a state of its own, `Ended`: writes are disabled and the
banner says why. Since API-RECONNECT (API mode 3.13) it depends on how it ended: a session that **timed out** (its 12 hours over, or idle
past the practice's time-out) says "The connection to the OpenPMS API timed out; it reconnects when you use the program.", and at each
refresh while the user is active the CRM asks for the session again; once the program has opened a new one for the same sign-in it runs the
full check (capabilities and permissions anew) and is `Available` again, its module, windows and drafts kept. A session the API **ended
early** (revoked, signed out elsewhere, the user locked) stays `Ended` for the sign-in, "The OpenPMS API session has ended. Log off and
sign in again.", and polling stops.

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
`ElementHost`, as the Imaging module's toolbar is. **CRM-1b (section 12, built) changed the module's and the windows' layout and flow
after the practice's CRM website: section 12 is now the description of the module, the contact window and Add to Open PMS.** What
follows is CRM-1's design; where it differs from section 12 (the Contacts tab and its Stage filter, the inbox's dialogs, the card on the
left, Sort as, Make patient and Link to patient, the note dialog), section 12 holds.

**The module bar takes no space for a hidden CRM** (review finding 3; until 2026-12-31: the button is always there now, and a hidden one keeps its place). `ModuleBar.ComputeButtonSizes` and `GetButtonsHeight` give every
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
  opens it. Link and Other patient need Patient Edit; Make new patient too; each button is hidden without its permission
  and the window is not offered when both are missing. A `409` `duplicates_changed` says "A chart that may be this person was added since
  the list was shown. Look at the list again." and the list is read again.
- **The patient's Communication window** (`FrmCrmPatientComm`): a **Communication** button on the Family and Chart modules' toolbars
  while the CRM is available; it is there but disabled while no patient is selected, as the modules' other patient buttons are (review
  finding 17), and absent when the CRM is not available. It lists the contacts linked to the patient (`listCommContacts` with `PatNum`)
  and shows the selected one's timeline, read only, with **Open contact**. The patient's commlog is the program's own and stays as it is:
  this window shows the API's timeline beside it and copies nothing into it. A patient with no linked contact shows "No contact in the
  CRM is linked to this patient." 
- **Setup > CRM** (`FrmCrmSettings`, Setup permission, UI-ORG-1): the refresh
  interval and idle minutes (11.5), and since UI-ORG-1 (owner, 2026-12-02, [ui-organization.md](ui-organization.md) question 3) also the
  Communication settings the OpenPMS API keeps (12.15, answer 5), moved from Setup > OpenPMS API > Practice settings: one window for the
  CRM's setup, each value saved to its owner (the refresh settings to `forksetting`, the Communication settings to the API with their `ETag`).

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
  second setting (`CrmPollActiveMinutes`, 1 to 120, 10 by default, beside the interval in Setup > CRM). An idle workstation stops
  polling, its badge keeps the last count with "Not refreshed while this computer is idle" in its tool tip, and the next input resumes
  polling at once. The session's own refresh then stays lazy, as API-0 designed it. Owner question: whether a CRM shown all day may keep its
  session alive instead (it would need an exception recorded in API mode 3.5).
- **The inbox count** (`countCommInbox`) for the toolbar's **Inbox** badge (the number of contacts; nothing shown at 0), on a background
  thread every interval while the CRM is available and the user active, and right after every action that succeeds (CRM-1c, 12.16),
  coalesced. The module's Inbox tab, while it is on screen, reads its first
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
  setting for it), so it is a row of the program's own settings table `forksetting`, `CrmRefreshSeconds` (package FORKSET,
  [fork-settings-table.md](fork-settings-table.md): read with `ForkSettings`, a missing row reads as the default), **60 seconds** by default,
  15 to 3600, edited in Setup > CRM (Setup permission; the save writes one security-log entry naming the changed values). Each workstation
  reads both settings at its next refresh, so nothing is signalled. CRM-1 first kept them as the preference rows `ForkCrmRefreshSeconds` and
  `ForkCrmPollActiveMinutes`; a row of the program's own in Open Dental's `preference` table conflicts with CLAUDE.md's schema rule (review
  finding 16), so FORKSET's migration step 2026112911 moved their values into `forksetting` and deleted the two preference rows (owner,
  2026-11-29, 12.15 answer 9).
- Polling stops at log off, exit and while the CRM is unavailable, not served or timed out (then only the availability check runs at that
  interval, while the user is active; API-RECONNECT), and for good after an early end. A refresh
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
  checks and the MP3 wrapping); `CrmRefreshSetting` (the two settings in `forksetting` and their bounds); `CrmRefreshState` (what a poll's answer changes:
  the badge, a reload of the inbox tab, the availability).
- **State:** none static. `CrmSession` (business) holds the sign-in's availability, features served, time zone and `CommClient`; the
  main window owns one per sign-in (`CrmHost`, in the program: the timer, the background calls, the module bar and toolbar updates) and
  passes it to the module, the Family and Chart modules and the windows.
- **Permissions:** hidden in the UI (`Security.IsAuthorized(..., suppressMessage:true)`), enforced by the API. The module needs
  Communication Contacts; Make new patient, Link, Other patient and Unlink Patient Edit; Play a recording Listen to Call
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
decisions log) are in the specification, and package API-PIN2 moved the pin to them ([openpms-api-mode.md](openpms-api-mode.md) section
3.12): `CommExtras` reads the generated properties (`Contacted`, `Booking`, a list item's `ETag`, `ContactName`), and the program shows
nothing of a field a server of an older specification does not send. CRM-1 read them by hand before the pin moved; the source it expected
as a `Source` member is the contact's `ReferralSource`, with `IsReferralSourceListed`, and its filter the parameter `ReferralSource`.

1. **The pipeline.** The stages stay as they are. Each contact gets two derived facts, never set by staff: **Contacted** (`State`
   NotYet, Tried or Reached, and `DateTime`) and **Booking** (`State` None, Scheduled or FirstVisitDone, and `AptDateTime`). The Contacts
   tab's Contacted and Booking columns appear when the server's contacts carry them (section 3).
2. **The source.** A list the practice sets (a setting of the communication part); contacts filter and sort by it, and a counts-by-source
   read serves reports. The Contacts tab's **Source** filter appears when the server's contacts carry `IsReferralSourceListed`, offers
   the sources seen, and sends `ReferralSource` (API-PIN2).
3. **Events.** An event stream (Server-Sent Events) for staff clients. The refresh is behind one seam (`ICrmRefreshTrigger`): today a timer
   (`PollingRefreshTrigger`, 11.5); an event-stream trigger replaces it, the timer kept as its fallback. The stream's other half is built
   (API-EVENTS, [clearinghouse-followups.md](clearinghouse-followups.md) section 7): the sign-in's `ApiEventStream`
   (`ApiConnection.GetEvents`), where a trigger subscribes to `comm.*` with an `ApiEventRefresh`; the CRM's trigger is a package of its own.
4. **Editing a note.** A note of one's own needs Communication Contacts only; another user's also Commlog Edit. The program already checks
   that (`CrmPermissions.CanEditNote`).
5. **Calls and voicemails** get a `ContactName`. The Caller column uses it when present, else the program's patient; the caller ID name has a column of its own (2026-12-31, [no-api-question.md](no-api-question.md), section 3).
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

## 12. CRM-1b: the module's flow after the practice's CRM website

Package CRM-1b, after CRM-1 (section 11), on the same API connection and the same adapters (11.6). The owner, 2026-11-29: "For CRM UI.
Make it close to the CRM website. That's what the staff is familiar with." and "doesn't have match 100%, but flow navigation should be very
samiliar". Status: **built** (2026-11-30; the owner answered its questions on 2026-11-29, 12.15), after FORKSET and API-PIN2; its gallery
was approved on 2026-11-30 (12.14, step 9; `G-CRM-1b` in `approved.tsv`). Port note: [CRM-1b](../port-notes/CRM-1b.md), with the choices the build made where this
section left one open. Where this section and 11.2 differ, this section describes what is built.

### 12.1 The principle

- **Flow and navigation as staff know them** from the practice's CRM website: the same places in the same order, each list with its
  columns in the same order, the same actions in the same order beside what they act on, the same words (12.10), and the same result of a
  press: an action that applies at once on the website applies at once here, and a box that opens in place there opens in place here
  instead of a dialog.
- **This program's look:** the theme's fonts and colours (`UiTheme`), the layout grid, the program's grids, buttons and toolbars, ordinary
  windows. Nothing of the website's styling is copied (its cards, text bubbles, rounded badges, links styled as buttons); a badge is a label
  coloured with theme tokens.
- **Desktop habits stay where a web page has none:** a contact opens in its own window (one per contact, CRM-1) beside the module, so the
  list stays where it was instead of being navigated away from; double-click or Enter opens a row; buttons have access keys; Refresh stays.
- **Nothing is cut** (CLAUDE.md): what CRM-1 has and the website lacks stays, placed where it disturbs the website's order least (12.7).
- **Only what the API serves:** every control is backed by an operation of `comm.yaml` (section 2); what the website does that the API cannot
  serve, or that waits for the specification pin, is listed in 12.9 and not designed in.

### 12.2 Where each of the website's places goes

| The website | The module |
|---|---|
| The bar across the top: Inbox (with its count), Lead, Patient, Not going ahead, Spam, Business, All, Sync | The CRM module's tabs in that order: **Inbox (3)**, **Lead**, **Patient**, **Not going ahead**, **Spam**, **Business**, **All**, then CRM-1's **Calls** and **Voicemail**, then **Sync**. The module opens on Inbox, as the website opens on its inbox. The main toolbar's **Inbox** button and its count (CRM-1) open the Inbox tab. |
| The inbox: calls going on now, Needs attention and Recently closed, the order | The Inbox tab (12.3). |
| A status tab, or All: the contacts list with its filters | The six contact tabs, one list each (12.4). |
| Add a number | **Add a number** at the right end of the contact tabs' filters: CRM-1's Add contact window, renamed, with the website's fields (Phone number; First name and Last name, optional; **Add**); the contact then opens. |
| The contact page | The contact window (12.5). |
| Add to the practice's chart system: the new chart, the charts that may be them, link or create | **Add to Open PMS...** in the contact window: one window with the same three parts (12.6). It replaces CRM-1's two buttons Make patient and Link to patient. |
| Sync status, and the banner on every page when a source is down | The **Sync** tab (12.4.2), and the module's banner (CRM-1) with a **Sync status** link to it, shown in each contact window too. |
| Sign in, the signed-in name, Sign out | The program's own sign-in; not repeated in the module. |
| Ringing calls on every page, the call window, answering | The softphone and its incoming-call notice (CRM-3a, CRM-3b); not CRM-1b. |
| Send a text on the contact page | CRM-2, at the top of the contact window's History (12.5.2 keeps its place). |
| Turn on notifications (the browser's) | Not carried over (12.8). |

### 12.3 The Inbox tab

Top to bottom:

1. **On a call now** (`listCommLiveCalls`, added to the operations), only while a call is going on: a grid at most three rows high, columns
   **Caller** (the contact's name, else the number), **Caller ID** (the name the phone company sends), **State** (Answered, Not answered yet) and
   **Time** (how long, from `DateTimeStart` and the answer's `ServerDateTime`), and for the selected row **Open** (a contact the API knows) or
   **Add and open** (a new number: `createCommContact`, then the contact opens). With `IsStale`, one line instead: "Calls in progress can't be
   seen right now."; with live calls off (`IsEnabled` false), nothing. Read with the inbox at each refresh while the tab is on screen (11.5;
   question 4). It replaces CRM-1's On a call column.
2. **The view row:** two toggle buttons, **Needs attention** and **Recently closed** (one pushed); for Needs attention **Order:** with
   **Newest first** and **Waiting longest** (two radio buttons, the API's `Newest` and `Waiting`, kept through refreshes and actions); then
   CRM-1's **Why** and **Assigned to** filters (the website has none; Any by default; question 7); at the right, "Updated 10:42 AM" (the
   server's time of the last read). For Recently closed: **in the last** [1, 4, 7 or 30] **days** (4 by default, the API's default).
3. **Needs attention**, one row per contact (`listCommInbox`), the columns in this order:

   | Column | Shows |
   |---|---|
   | Contact | The name; without one the number |
   | Phone | The number, when the row shows a name |
   | Caller ID | The name the phone company sends |
   | Status | The contact's status (12.10) |
   | Reached | The derived fact (12.10), when the server sends it (11.8) |
   | Booked | The derived fact (12.10), when the server sends it |
   | Why | The open items' reasons (12.10), comma-separated |
   | Latest | The latest call's outcome or text's first words (`LatestInboundSummary`); for a contact staff put in, "<user>: <the note>"; for a call waiting for its note, who answered it ("Answered by <user>", or the extension) |
   | Waiting | How long it has waited ("just now", "12 min", "3 h 5 min", "2 days"), and "Overdue" once it is red |
   | Since | When the wait began (`DateTimeWaitingSince`), in the practice's time |

   A row's background shows its wait: none under the first threshold, the theme's `WarningSubtle` until the second, `DangerSubtle` after it
   (two settings in Setup > CRM, 12.7).
4. **The action strip** directly above the list, under the view row (CRM-1c, 12.16; CRM-1b had it under the list), for the selected row,
   always all there in this order so nothing moves under the pointer: **Lead**,
   **Patient**, **Spam**, **Business** (toggle buttons, the row's current status pushed; `classifyCommContact`; pressing the pushed one again
   closes what was reopened since, as the API does), **Open**, **Mark handled** (it reads **Add note** for a row waiting only for a call's note),
   **Not a fit** (not for the contact for callers with no caller ID). Buttons of operations the server does not serve are hidden (11.1).
5. **The box in place**, which opens in the strip's own row in its place, with **Cancel** to go back (one at a time; 12.16), replacing CRM-1's
   Handled... and Not a fit... dialogs:
   - Mark handled: one line, "What was done, e.g. left VM" (required, 500 characters), and **Done** (`handleCommInboxContact` with the items
     and the `SeenAt` the row was read with, 11.2).
   - Add note: one line, "What the call was about", and **Done** (the same call; the API saves the note on the answered call).
   - Not a fit: **Why...** (the lost reasons in two groups, 12.10), an optional note (CRM-1 has it; the website does not), and **Save**
     (`markCommContactNotAFit`).
   - Enter is Done or Save; Esc closes the box and drops what was typed. A refusal (`changed_since_read`, 11.6) shows its message in the box,
     which stays open; the list is read again and the next Done closes what is now shown.
6. **Recently closed**, one row per closed item (not per contact as in CRM-1), newest first, columns **Contact**, **Caller ID**, **Was** (its reason),
   **Closed** (when), **How** (12.10), **By** (the user; empty when it closed on its own) and **Note** (the resolution note). Strip: **Reopen**
   (`reopenCommInboxItem` for the selected item) and **Open**.
7. **Empty:** Needs attention: "All caught up." and under it "Missed calls, voicemails and texts show up here until someone follows up, and
   calls staff answered until someone writes a note." Recently closed: "Nothing closed in the last 4 days." (its number of days). Each is a
   label in the list's place.

**Keyboard and refresh.** Enter or a double-click on a row opens the contact. After an action takes a row out of the list, the selection
moves to the row now in its place (the next one; the last when it was last) and the keyboard stays in the list; with no rows left, it goes
to the view row. The refresh (11.5) keeps the selection by contact. While a box is open, the refresh waits, at most two minutes, then reads
the list, keeps the box with what was typed and the `SeenAt` it was opened with, as the website does.

### 12.4 The contact tabs: Lead, Patient, Not going ahead, Spam, Business, All

One list; the tab fixes `Stage`: **Lead** (`Lead`), **Patient** (`Patient`: new and existing patients, each row's Status saying which),
**Not going ahead** (`Lost`), **Spam**, **Business**, and **All** (no stage, with the Status filter). A new number has no tab of its own: it
waits in the inbox and shows under All, as on the website. Choosing a tab shows its list with the filters cleared, as the website's tabs do.

**The filters**, two rows of label and field on the grid's pitch:

- Row 1: **Search** ("Name or number"; `Q`), **Status** (All only: Any status, New, Lead, Patient, Not going ahead, Spam, Business),
  **Assigned** (Anyone, Assigned to me, Nobody, each user), **Reached** (Reached or not, Not reached yet, Called, no answer, Reached),
  **Booked** (Booked or not, Not booked, Booked, First visit done).
- Row 2: **How they heard of us** (Any way they heard of us, each source, Not known), **Follow-up due** (a check box), **Sort by** (Last heard
  from (newest first), Name (A-Z), Newest added, Follow-up date, Status, How they heard of us), **Filter**, **Clear** (while filtered), and at
  the right edge **Open** and **Add a number** (TOOLBAR-ROWS, [toolbar-rows.md](toolbar-rows.md): Open is on this row, not alone on a row of
  its own; the filters wrap before the two buttons).
- Enter in Search is Filter. Reached, Booked, the source filter and the source sort are shown only when the server serves them (11.8, 12.9).

**The list**, columns in this order:

| Column | Shows |
|---|---|
| Contact | The name; without one the number |
| Phone | The number, when the row shows a name |
| Caller ID | The name the phone company sends |
| Heard of us | How they heard of the practice; "(not on the practice's list)" after one that is not (`IsReferralSourceListed` false) |
| Status | The status (12.10); "Not going ahead (Cost)" with its reason |
| Reached | The derived fact with its date (12.10) |
| Booked | The derived fact with its date (12.10) |
| Assigned | The user, else empty |
| Follow-up | Date and time; in the theme's `Danger` colour with "Due" once it has passed |
| Last heard from | Their latest call or text in, never the practice's own; a dash when never |
| In the inbox | CRM-1's Open items: the open reasons (the website has no such column; last, so the website's order stands) |

Above the list, at the right end of the last filter row: **Open** (CRM-1c, 12.16; TOOLBAR-ROWS). Under the list: **Previous** and **Next** (12.15, answer 3). Enter or a
double-click opens the contact.

**Empty:** All with no filter: "No contacts yet." and "Calls and texts from new numbers will show up here."; a status tab with no filter:
"Nobody here yet."; filtered: "No contacts match.", with **Search all contacts** on a status tab (the same search on All) and **Add
(555) 555-0123** when the search is a whole number and nothing else is filtered (`createCommContact`, then the contact opens).

#### 12.4.1 Calls and Voicemail

As CRM-1 (11.2): unchanged, after All. The website has no such lists (calls and voicemail are in each contact's history); question 1.

#### 12.4.2 Sync

`getCommStatus`, one row per source: **Source** (Call history, Calls going on now, Texts, E-mail, Fax, Chart matching, Inbox), **State** (OK,
Behind, Down, Off: the API's `Ok`, `Stale`, `Failing`, `Disabled`), **Last good read**, **Problem** (the last error, "3 failed in a row, last
10:42 AM", and a warning with its time), **Stored**, **Unusable records**. Under it: "The OpenPMS API reads these sources; one shows as down
when it has had no good read for longer than it should take." With no source reporting: "No calls or texts sync yet." The module's banner
(CRM-1, 11.2) gains a **Sync status** link that opens this tab. Hidden with the banner when `getCommStatus` is not served.

### 12.5 The contact window

The same window (`FrmCrmContact`, one per contact, resizable, minimise and maximise). Its layout follows the website's page: the **header**
across the top, then **History** on the left, taking the window's extra width, and **Details** on the right, a fixed column. CRM-1 has the
card on the left and the timeline on the right; CRM-1b swaps them. **Close** stays bottom right.

#### 12.5.1 The header, top to bottom

1. **Who:** the name in the theme's title font (`UiTheme.FontTitle`), then the number and **Call** (CRM-1's seam: disabled until CRM-3c
   passes its dial action); under the name "Name from chart #1234" when the name shown is the linked chart's, "Caller ID: NAME" for a number
   without a name, and CRM-1's other numbers ("Also: ..."). At the right: **Status**, **Reached** and **Booked** labels, and "Replied STOP"
   (`IsOptedOut` true) or "STOP status unknown" (null), each with a tool tip saying what it means; under them CRM-1's open inbox reasons ("In
   the inbox: Missed call, Voicemail").
2. **The message line:** CRM-1's banner (the API not answering, the session ended, the contact changed elsewhere, a refusal), and "Saved".
3. **Status:** a toolbar of toggle buttons (the program's `ToolBar` with toggle buttons), in this order: **New**, **Lead**, **Patient**,
   **Why not going ahead...** (a combo of the lost reasons in their two groups), **Not going ahead**, **Spam**, **Business**; the current status
   pushed, each with its meaning as a tool tip. A press sorts the contact at once (`classifyCommContact`); Not going ahead needs a reason picked
   first ("Pick why first."), and a new reason picked while it is pushed is applied. The contact for callers with no caller ID offers New, Spam
   and Business only. This replaces CRM-1's read-only stage, **Sort as**, **Sort** and the **Correction** check box.
4. **The patient line**, for a patient only: what kind, with its corrections as link buttons, each a `classifyCommContact` with
   `IsCorrection`:

   | Status | The line | Corrections |
   |---|---|---|
   | New patient | "New patient: booked on chart #N (found automatically)." (`LinkedHow` `AutoBooked`), "New patient: on chart #N.", or "New patient (no chart linked yet)." | **It was already a patient** (`ExistingPatient`) |
   | Already a patient | "Already a patient: this number is on chart #N (found automatically)." (`AutoMatched`, `AutoBooked`), "Already a patient: chart #N.", or "Already a patient." | **They're a new patient we won** (`NewPatient`); **Someone new calling from that number? Make them a Lead** (`AutoMatched`, whose chart the Lead lets go) or **Not a patient after all? Make them a Lead** (otherwise) (`Lead`) |

5. **Assigned to** (Nobody, each user) and **Save**; then **Follow up** (date and time, in the practice's time zone, 11.6), **Set**, **Clear**
   (when one is set), and "Due" once it has passed. Each saves at once on its own (`updateCommContact` with that field only and the window's
   `ETag`), not with the details: the website saves them apart. For the contact for callers with no caller ID this row is the line "Calls
   that hid their number are collected here, from many people. There is no number to call back: add notes to the calls themselves."
6. **The chart:** a linked chart shows "Chart #N, created from the CRM" (or linked by staff, found when they booked, found by the number) as a
   link that opens it (CRM-1's Open chart), and **Unlink** (Patient Edit; CRM-1). A contact with none has **Add to Open PMS...** (12.6; at
   the right end of the Assigned to row where it fits, else on a row of its own: TOOLBAR-ROWS),
   enabled for New and Lead only, as on the website; for any other status it is disabled with the tool tip "Only new numbers and leads are
   added. Mark this number as a Lead first."

#### 12.5.2 History, on the left

1. The title **History** (CRM-2 puts Send a text above it).
2. **The call bar**, only when it applies: "On a call with the office now, 2:31. Write what they say in the note below as you talk." (a live
   call of this contact, `listCommLiveCalls`, read at each refresh while the window is active), or "No note yet for the call answered at
   10:42 AM. Write one below: saving it clears it from the inbox." (an open `CallNote` reason).
3. **Add a note:** a box of three lines (5000 characters), **Save note** and **Put in inbox** beside it at the right (TOOLBAR-ROWS; the same
   note with `PutInInbox`; not for spam or the contact for callers with no caller ID). This replaces CRM-1's Add note dialog for a general note and its Put in inbox... dialog.
4. **The entries** (`listCommContactTimeline`, newest first; CRM-1's grid with its keyed refresh and paging, 11.5), columns **What** (Call in,
   Call out, Voicemail, Text in, Text out, Note, or empty for a change), the **line** (a call's outcome and length, its Caller ID, "answered by
   <user>" or the extension, and "No note yet" for an answered call waiting for one; a change worded as 11.2) and **When**, last, as on the
   website. A call's or text's notes are rows under it spanning the list (the grid's note rows): "<author>, <time>, edited" and the text.
5. **The strip** under the entries, for the selected entry: **Add note** (a call or a text: the box in place below the strip, with **Save
   note**; it opens by itself on an answered call waiting for its note), **Edit** (the user's own note, or with Commlog Edit: the box in place
   with its text and **Save**, `updateCommNote` with its `ETag`), **Earlier versions...** (an edited note: CRM-1's list of its versions, read
   only), **Play** and **Stop** (CRM-1, 11.4), **Got their number?** (a call on the contact for callers with no caller ID: the box in place
   with the number and **Move this call to that number**, `assignCommCallNumber`, added; the number's contact then opens), and **More**.
6. **Empty:** "No calls, texts or notes yet."

#### 12.5.3 Details, on the right

The title **Details**, then the fields in this order, side by side where the website pairs them: **First name** and **Last name**; **Goes by**;
**Email**; **Date of birth** and **Gender** (blank, Female, Male, Unknown); **Address**; **Address line 2**; **City**, **State** and **ZIP**;
**How they heard of us** (a combo of the practice's sources when the server serves the list, else CRM-1's text box, 12.9; a value not on the
list is offered as itself, "(not on the practice's list)"). Then **Save details** with "Saved" beside it, or "Fix the fields marked above." with
each refused field's reason under it; it sends only what changed (CRM-1, 11.6). **Merge...** (CRM-1) at the column's right end, on Save
details' row. For the contact for callers with no caller ID the column is the line "Calls without caller ID are grouped here and can't be
given a name. Use Add a number for the caller."

**Keyboard.** When the window opens, the keyboard goes to Add a note when the contact is on a call or a call waits for its note, else to
the entries. The tab order is the header (Status, Assigned to, Follow up, the chart row), History (the note box, its buttons, the entries,
the strip), Details, Close. After a Status press the keyboard stays on the pushed button; after Save note, on the note it saved.

### 12.6 Add to Open PMS

A modal window from the chart row (`FrmCrmPatientMatch`, reworked), top to bottom:

1. **The new chart:** "Add someone when they are confirmed and ready to schedule. The chart is made as a patient, with the practice's
   default provider and billing type." Then what the chart will carry (label and value: name, goes by, date of birth, gender, address, the
   number; "No details yet." with none), a line when the email will be left off (`EmailLeftOut`), and "Fill in their first name and last name
   under Details first." when a name is missing, with Create disabled.
2. **Already in Open PMS?** "These charts share the number, the name or the email. If one is them, link it instead of making another." The
   grid (`listCommContactPatientMatches`): **Chart** (name and #number), **Born**, **Status**, **Matched on** (CRM-1); **Link to this chart**
   for the selected row; "No chart has this number, name or email." with none. **Other patient...** (CRM-1: the program's patient select).
3. At the bottom right **Create a new chart** (`createCommContactPatient` with the `ShownPatNums`) and **Cancel**.

Permissions as 11.2 (link, Other patient and create: Patient Edit); a missing one hides its button and says so in a line
("Linking a chart needs the permission Patient Edit."). After a link or a create, as 11.3: the contact is read again and the chart opens.

### 12.7 What changes from CRM-1 and what stays

| Place | CRM-1 | CRM-1b |
|---|---|---|
| Module tabs | Contacts, Inbox, Calls, Voicemail | Inbox (count), Lead, Patient, Not going ahead, Spam, Business, All, Calls, Voicemail, Sync |
| Module toolbar | Add contact, Refresh, the banner | The banner (with Sync status) above the tabs while it says something; Refresh at the right end of the tab strip, or under the message while the CRM is not there (TOOLBAR-ROWS, 2026-12-20); Add a number moves to the contact tabs' filter row |
| Contacts | One list, a Stage filter | A list per status tab; Status filter on All only; Reached, Booked and source filters; the website's column order and sort words |
| Inbox | Open or Closed combo; Handled... and Not a fit... dialogs; Reopen of the contact's latest item | On a call now; Needs attention and Recently closed; the order as two choices; the four sort buttons, Open, Mark handled, Not a fit in a strip; boxes in place; Recently closed per item with How and By |
| Contact window | Card left, timeline right; one Save for everything; Sort as and Correction; Make patient, Link to patient; dialogs for notes and Put in inbox | Header, History left, Details right; Status buttons that sort at once, with the patient line's corrections; Assigned and Follow up saved on their own; Add to Open PMS; notes and Put in inbox in place |
| Make or link a patient | Patient matches, from two buttons | Add to Open PMS, one window in the website's order |
| Setup > CRM | Refresh interval, idle minutes | Also the two inbox colour thresholds (12.3): the OpenPMS API's practice setting, read and saved through `/comm/settings` (12.15, answer 5), not program settings; the two refresh settings stay rows of `forksetting` (FORKSET, 11.5) |

**Stays as it is:** when the module is there and its sign-in rules (11.1), the module bar's slot (11.2), actions off the UI thread, the
refresh and its activity gate (11.5), the adapters, `ETag`s and messages (11.6), recordings and voicemail (11.4), the patient's
Communication window (its timeline drawn as 12.5.2's entries), the merge picker, the API's permissions and the controls hidden for them,
Calls and Voicemail.

**The logic, out of the windows** (CLAUDE.md), in `OpenPmsDentalBusiness/Api/Comm/`, each tested without a window: `CrmContactQuery` (a tab
and its filters to `listCommContacts`' parameters, invariant), `CrmStatusRow` (the buttons a contact offers, which is pushed, the patient
line and its corrections, and the classify request of a press), `CrmInboxStrip` (which strip buttons a row shows and enables, Mark handled or
Add note), `CrmInboxAge` (the wait's words and colour from a `TimeProvider` and the two settings), `CrmClosedWords` (Recently closed's How),
`CrmEmptyState` (which empty text and buttons a list shows), `CrmLiveCalls` (the band's rows and the contact window's call bar), and the words
of 12.10 in `CommFormat`.

### 12.8 Dropped and added, and why

- **Added from the website:** the status tabs; On a call now; Needs attention and Recently closed with the order; the inbox's four sort
  buttons; boxes in place; Recently closed per item; the header's Status buttons and patient line; Assigned and Follow up saved apart; the
  call bar; Put in inbox beside Save note; Got their number?; Add to Open PMS's single window; the Sync tab; the website's words and empty
  states; the inbox's wait colours.
- **Dropped:** the dialogs Handled..., Not a fit... and Put in inbox... (`FrmCrmInboxAction`) and the general note dialog (`FrmCrmNoteEdit`
  keeps only its list of earlier versions): their features move into the boxes in place. CRM-1's Contacts tab and its Stage filter: the status
  tabs replace them. The Sort as combo, its Sort button and the Correction check box: the Status buttons and the patient line's corrections
  replace them. The inbox's On a call column: the band replaces it. None is a feature removed.
- **Not carried over from the website:** browser notifications for new inbox items (the main toolbar's count is the program's; question 6);
  the website's own sign-in and sign-out; its call window and ringing banner (the softphone, CRM-3a and CRM-3b); its fixing of a linked chart
  that has no guarantor (the program's own Family module and Database Maintenance do that); the phone line on its Sync page (the softphone's
  line is CRM-3b's, from `comm/softphones/{ComputerNum}`).
- **Kept though the website lacks them** (nothing is cut): Calls and Voicemail tabs, the inbox's Why and Assigned to filters, Not a fit's
  optional note, Merge, Unlink, Other patient, Earlier versions, Matched on, the In the inbox column, More, Refresh.

### 12.9 What the website does that the API cannot serve, and what waits for the pin

Not designed in; none stops the package.

1. **The wait colours' thresholds** were the website's own configuration; the API now keeps them (`CommSettings.InboxAmberMinutes` and
   `InboxRedMinutes`, at the program's pin since API-PIN2), so the two clients share them (12.15, answer 5).
2. **The answering service's name:** the website names the practice's answering service in its words; the API gives `AnsweredByService`
   only, so the program says "Answering service took the call".
3. **Recently closed's reply:** the call that closed an item on its own is one `getCommCall` per row (its time, extension, length, no
   answer), which the module reads for the rows shown; the item could carry them. A text reply needs `getCommText` (Text Message View, CRM-2),
   so until CRM-2 it reads "staff texted them at <the item's close time>".

**At the pin since API-PIN2** ([openpms-api-mode.md](openpms-api-mode.md) section 3.12; answer 8, 12.15): the practice's list of lead
sources and the wait colours' thresholds (`getCommSettings`, `updateCommSettings`), the `Contacted`, `Booking` and `ReferralSource` filters
and the `Source` sort of `listCommContacts` (`CommContactQuery`), `listCommLiveCalls` and `assignCommCallNumber`: the operations are in
`tools/api-client/operations.txt`, the generated types in `ApiModels.g.cs`, their methods in `CommClient` and their answers in `FakeCommApi`.
Nothing of the CRM-1b design waits for the pin any more. CRM-1b sends the filters and the sort when the server's contacts carry them, and
offers How they heard of us from the practice's list when the server serves `getCommSettings`.

### 12.10 The words

Labels the staff know from the website, in the program's own spelling; "chart #N" for the program's patient (never another program's
name, `BrandTests`).

| What | Words |
|---|---|
| Status | New; Lead; Patient (new patient); Patient (already a patient); Not going ahead (with its reason in brackets); Spam; Business |
| Status meanings (tool tips) | New: not sorted yet. Lead: could become a new patient. Patient: a lead who booked, or a number already a patient. Not going ahead: a lead who will not book; nothing of theirs comes to the inbox until they call or text again. Spam: sales calls, robocalls and the like. Business: a lab, an insurer, a pharmacy; not a lead. |
| Reached | Not reached yet; Called Nov 28, no answer; Reached Nov 28 (filter: Reached or not, Not reached yet, Called, no answer, Reached) |
| Booked | Not booked; Booked Mar 4; First visit Dec 1 (filter: Booked or not, Not booked, Booked, First visit done) |
| Inbox reasons | New number to sort; Missed call; Answering service took the call; Voicemail; Text; Called twice, hung up; Follow-up due; Answered: needs a note; Put in inbox; Fax; Web message |
| Lost reasons | Not a good fit for us: Wants in-network only; Public coverage we don't take; Insurance we don't take; Treatment we don't offer; Too far away. Their choice: Cost; Chose another office; Stopped responding; Other (see notes) |
| How an item closed | Closed automatically: staff called back at <time> (<ext.>, no answer, <length>); Closed automatically: staff texted them at <time>; Closed automatically: booked; Closed automatically: found to be a patient; Sorted as patient (already a patient); Sorted as business; Sorted as lead; Not going ahead: <reason>; Marked spam; Marked handled; Follow-up date changed; Note written; Fax filed |
| History changes | "<user> marked as Lead", "marked as Patient (new patient)", "marked as Not going ahead (Cost)", "Found automatically: marked as Patient (already a patient)", "No longer booked: back to Lead", from the API's `Change` (11.2) |

CRM-1's words that change: Stage becomes Status; Lost becomes Not going ahead; New patient and Existing patient become Patient (new
patient) and Patient (already a patient); Last heard becomes Last heard from; Source becomes Heard of us (column) and How they heard of us
(filter, field); Handled... becomes Mark handled; Follow up on becomes Follow up; Preferred name becomes Goes by; E-mail becomes Email;
Birth date becomes Date of birth; Address 2 becomes Address line 2.

### 12.11 Layout and theme rules that apply

- **Fonts and colours from `UiTheme`** and its tokens, never literals (`element_inventory.py --check`, `colour_literals.py --check`): the
  name in `FontTitle`, the rest in the body and grid fonts; the status labels in token colours (New and Lead `AccentSubtle` with `Accent`
  text, Patient `Success`, Not going ahead `SurfaceSubtle` with `TextSecondary`, Spam `DangerSubtle`, Business plain), the wait rows
  `WarningSubtle` and `DangerSubtle`, Due and Overdue in `Danger`.
- **On the layout grid** (UI-12; `GridRulesTests`, `FinalSweepTests`): 8 px padding, labels 6 px before their fields, fields 23 px on a
  27 px pitch, the filter rows' fields sharing their columns, toggle buttons in one toolbar, the strips' buttons 8 px apart in one row,
  dialog buttons bottom right. `ControlCrm` stays on the layout grid's list (slice 16, laid out by code), and the reworked windows keep
  their entries.
- **A window never shrinks, nothing is cut at 100% or 150%:** the contact window keeps at least CRM-1's size (1040 by 600 at 100%; at 150%
  it still fits a 1080-pixel screen), History takes the extra width; the module's filter rows fit the module's narrowest width at 150%
  (they wrap to a third row there rather than cut); grid columns hold their values (`GridColumnFit`), with the horizontal scroll bar CRM-1
  added for narrow modules.
- **No hard-coded pixel sizes** in code: the boxes in place and the bands that appear and hide are laid out from the grid's numbers and
  scaled with the window's DPI; showing one moves only what is below it, never the strip's buttons.
- **"Open PMS" in every text** (`BrandTests`); the GPL attribution untouched. Synthetic data only in the gallery (555-01xx, example.com).

### 12.12 Tests

- **The logic** (`tests/OpenPmsApiTests`, `CommLogicTests`): each class of 12.7 without a window: a tab and filters to the query (each status
  tab, All with Status, Reached, Booked, the source, the sorts, formatted invariantly, the filters sent only when served); the status row for
  each status and for the contact for callers with no caller ID, Not going ahead without a reason refused, the corrections for each linked
  kind; the strip for each reason mix (Add note for a call-note-only row; Not a fit hidden for no caller ID); the wait's words and colour at
  each threshold with a fake `TimeProvider`; the How words for each resolution; the empty states (Search all contacts, Add a number for a
  whole number); the live calls' rows (stale, off); the changed words of 12.10.
- **Against the fake API** (`CommClientTests`, `FakeCommApi` learning `listCommLiveCalls` and `assignCommCallNumber`): the band and the call
  bar from live calls; Add and open; Got their number? moving a call (a practice line's number refused, `422`); a press of the pushed sort
  button sending the classify again; Assigned and Follow up each sending one field with the window's `ETag`; Put in inbox from the note box;
  Recently closed per item and Reopen of the selected one; the refresh waiting while a box is open and not past two minutes, keeping its
  `SeenAt`.
- **`CrmWindowGallery`'s layout audit** (every control inside its container, no overlap, no text cut, at 100% and 150%, everywhere) covers
  every state of 12.13; the states of the retired dialogs (`inbox-handled`, `inbox-notafit`, `inbox-put`, `note-new`) go, as their windows
  do. `CrmModuleBarTests` unchanged.
- `NoHqTests`, `BrandTests`, `element_inventory.py --check`, `colour_literals.py --check`, `GridRulesTests`, `FinalSweepTests` and
  `GridColumnFit` keep passing; the gate runs `-Mode Full` (a UI change).

### 12.13 The gallery the owner reviews

Each state at 100% and 150% (`OPMS_CRM1_GALLERY`, `crm-<state>-<100|150>.png`), **before and after**: "before" is CRM-1's state of the same
place drawn from the CRM-1 commit, "after" CRM-1b's; a state CRM-1 does not have is after only. Audited and fixed before the owner sees it.

- **The module:** `inbox` (rows of each wait colour, Overdue), `inbox-live` (On a call now with Open and Add and open), `inbox-live-stale`,
  `inbox-box-handled` (the box open, text typed), `inbox-box-callnote`, `inbox-box-notafit`, `inbox-empty`, `inbox-closed`,
  `inbox-closed-empty`; `tab-lead`, `tab-patient` (both kinds), `tab-lost` (reasons), `tab-spam`, `tab-business`, `tab-all` (the Status
  filter), `tab-all-facts` (Reached, Booked and the source), `contacts-empty`, `contacts-nomatch` (Search all contacts, Add a number),
  `calls`, `voicemail`, `sync`, `sync-down` (the banner and its link).
- **The contact window:** `contact-new`, `contact-lead` (assigned, follow-up due), `contact-lost` (the reason combo), `contact-patient-new`,
  `contact-patient-matched` (the patient line and its corrections), `contact-nocallerid` (New, Spam, Business; Got their number? open),
  `contact-oncall`, `contact-needsnote` (the call bar, Add note open on the call), `contact-note-edit`, `contact-stop`,
  `contact-history-empty`, `contact-api-down` (writes disabled).
- **The other windows:** `addtoopms-matches`, `addtoopms-none`, `addtoopms-missing-name`, `add-number`, `note-versions`, `contact-pick`,
  `patient-comm`, `patient-comm-none`, `settings` (with the two thresholds).

The owner's approvals go to `tests/WindowChecksTests/UiApproved/approved.tsv` after the review; none is added before it.

### 12.14 The package's steps

1. The owner reviews this section and answers 12.15; the answers are recorded in [owner-questions.md](../decisions/owner-questions.md) and
   applied here.
2. (Done in API-PIN2: `getCommSettings`, `updateCommSettings`, `listCommLiveCalls` and `assignCommCallNumber` are in the operations, in
   `CommClient` and in `FakeCommApi`.) Use them; nothing is regenerated unless the pin moves again. (CRM-1b moved the pin to the
   specification's main at `8488901b`, which adds `CommSettings.TextPollSeconds` for the operations the program calls; `notifyCommText` is
   the website's and is not added.)
3. The logic classes of 12.7 and the words of 12.10, with their tests (targeted: `OpenPmsApiTests`).
4. The module: the tabs, the contact tabs' filters and list, the Sync tab, the banner's link.
5. The Inbox tab: the band, the view row, the two lists, the strip and the boxes in place, the refresh's wait.
6. The contact window: the header, History with its strip and boxes, Details; Add to Open PMS; Setup > CRM's thresholds; the dialogs retired.
7. The gallery before and after at 100% and 150%, its audit and fixes, the layout audit's states; a full build of `OpenDental.Local.slnf`
   and `tools\run-tests.ps1 -Mode Full`.
8. The port note `docs/port-notes/CRM-1b.md`, the how-to [use-the-crm.md](../how-to/use-the-crm.md) with new pictures, section 11.2 brought in
   line (this section's layout becomes the description), the roadmap and the project site where they link it; commit and push.
9. The owner reviews the gallery; the approvals go to `approved.tsv`.

### 12.15 Questions for the owner

**Answered (owner, 2026-11-29, "All as recommended").** These answers override the sections above where they differ:

1. Calls and Voicemail stay, after All (12.4.1).
2. **Add to Open PMS...** (12.6) replaces Make patient and Link to patient.
3. Lists page with **Previous** and **Next** under the list, as the website does, not More (12.4, the Inbox, the History's entries).
4. **On a call now** (12.3, 12.5.2's call bar) is read every 10 seconds while the Inbox tab or a contact window is on screen and the user
   is active (11.5's gate), apart from the CRM's refresh.
5. The wait colours are a practice setting kept by the OpenPMS API, shared with the website: `CommSettings.InboxAmberMinutes` (15,
   1 to 1440) and `InboxRedMinutes` (60, above amber, at most 10080), read and saved through `/comm/settings` with its `ETag`. The API
   is their one home (the common rule: one authoritative home for each kind of data): API-PIN2 pins a specification that has them, so the
   program keeps no copy. CRM-1b edited them where the owner put the API's own settings (2026-11-29, owner-questions.md): Setup > OpenPMS
   API > Practice settings, in its Communication section (`getCommSettings`, `updateCommSettings`, with the practice's lead sources and the
   users left out of the CRM), built as the first section of package API-SET with API-1's settings editor (`ApiSettingsEditor`).
   **UI-ORG-1 (owner, 2026-12-02, [ui-organization.md](ui-organization.md) question 3: "Move to Setup > CRM") moved that section to
   Setup > CRM**, below the program's own two settings (FORKSET): staff find a feature's setup by its name, and each value is still saved to
   its owner. 12.7's two preference rows are not added.
   With the API unreachable the inbox is too, so no local fallback is needed; the API's limits apply (red at most 10080 minutes).
6. No desktop notification in CRM-1b.
7. The inbox's Why and Assigned to filters stay, after the order.
8. The specification pin moves first, in a package of its own (API-PIN2), so How they heard of us is the practice's list from the start.
9. (Raised in review.) The CRM's settings (`ForkCrmRefreshSeconds`, `ForkCrmPollActiveMinutes`) move out of Open Dental's
   `preference` table into a fork table of the program's own (package FORKSET); the other `Fork*` preference rows follow over time.

The questions as asked:

1. **Calls and Voicemail tabs:** the website has none (calls and voicemail are in each contact's history). Keep them after All (this
   design), or remove them?
2. **"Add to Open PMS...":** the website's button names the chart system; in the program this design says Add to Open PMS, with the
   website's three parts. Or keep CRM-1's words, Make patient and Link to patient?
3. **Paging:** More adds the next page under the list (CRM-1, usual in the program); the website pages with Previous and Next. Keep More?
4. **On a call now:** the website reads it every 5 seconds; this design reads it at the CRM's refresh (60 seconds by default, and only
   while the user is active, 11.5). Read it faster while the Inbox tab is on screen (every 10 seconds, say), or wait for the event stream?
5. **The wait colours:** program settings (15 and 60 minutes, this design), or ask the API for a practice setting the website and the
   program share (12.9, 1)?
6. **Notifications:** the website can show a desktop notification for each new inbox item; the program has the toolbar's count. Add a
   notice in a later package, or leave it?
7. **The inbox's Why and Assigned to filters** (CRM-1; the website has none): keep them after the order (this design)?
8. **The pin:** move the specification pin before CRM-1b (a package of its own) so How they heard of us is the practice's list from the
   start, or build CRM-1b at the current pin with the text box (this design) and move the pin after?

### 12.16 The action strip at the top, and counts after every action (owner, 2026-12-02)

The owner, 2026-12-02: "UI improvements in CRM: 1. action tool bar on the bottom too hard to find. Move to top 2. count for each category
doesn't get refreshed after action". Package CRM-1c, on CRM-1b's module; port note [CRM-1c](../port-notes/CRM-1c.md). Status: **built**
(2026-12-02); its gallery waits for the owner's review.

**1. The action strip sits directly above its list,** under the filters (or the view row), the first thing over the rows, in every list
that has one; the same buttons in the same order:

| List | The strip, above the list | Under the list |
|---|---|---|
| Inbox, Needs attention | Lead, Patient, Spam, Business \| Open \| Mark handled, Not a fit (a box opens in this row, in the strip's place) | Previous, 1-5, Next at the right |
| Inbox, Recently closed | Reopen, Open | Previous, 1-5, Next at the right |
| Lead, Patient, Not going ahead, Spam, Business, All | Open | Previous, 1-5, Next |
| Calls | Open contact, Play, Stop | More |
| Voicemail | Open contact, Play, Stop | More |

- **Paging stays under the list,** as the owner's answer put it (12.15, answer 3: Previous and Next under the list, as the website
  does): the website pages under its rows, and the last row read is where staff look for the next page. Beside the strip at the top it
  would also sit far from the rows it moves through.
- **Columns staff resize** (GRID-RESIZE, [grid-column-resize.md](grid-column-resize.md); the owner, 2026-12-20): in every list of the
  module and of the CRM's windows, as in a table in Windows, a drag on a column's right edge in the header sizes it and a double-click
  fits it to its heading and its rows' full texts. A sized column keeps its width while the module or window is open; the fill column
  takes the room left, never less than its heading; columns wider than the list scroll sideways. A cut text follows its column's width.
- **The boxes in place** (Mark handled, Add note for a call, Not a fit) open in the strip's own row, in its place: the strip is replaced by
  the box (its label, its field or fields, **Done** or **Save**, and **Cancel**), the same height, so nothing below moves (12.11), and the
  keyboard goes into its field. Done that succeeds, Cancel or Esc brings the strip back. A refusal's message stays in the box's row after
  Cancel, whole in its tool tip. No band is kept under the list: the list fills down to the paging row. (A first build opened the box in a
  band kept under the list; the review of the gallery, 2026-12-02, found clicking at the top and typing at the bottom disconnected and the
  band dead space the rest of the time.)
- **Not moved:** the contact window's History strip (Add note ... More, 12.5.2) sits right under its entries, beside the box it opens, in
  a window a fraction of the module's height, so it is not hard to find there; the On a call now band's Open (beside the band); the Sync
  tab's Refresh (a tab action, not a row action, at the bottom right beside its note).
- **Keyboard:** the tab order follows the screen: the view row or the filters, the strip, the list, the box, the paging.

**2. The counts refresh after every action.**

- **Which counts:** the practice's CRM website shows one count, the Inbox's (its bar shows the number of contacts waiting; the status tabs
  Lead to All and Needs attention and Recently closed show none). So the program keeps one count too, on the Inbox tab ("Inbox (4)") and
  the main toolbar's **Inbox** badge, and no count is added to the other tabs (no API request is needed).
- **When:** at the refresh's interval (11.5, unchanged), and now also **right after every action that succeeds**: a status button, Mark
  handled, Add note, Not a fit and Reopen in the inbox; Add a number and Add and open; and anything done in a contact window or the
  patient's Communication window (a status, Assigned, Follow up, details, a note that clears an inbox reason, Put in inbox, Add to Open
  PMS, Unlink, Merge, Got their number?, a text sent), each of which raises the CRM's `ContactChanged` (CRM-1), and Add and open in the
  softphone's caller band (CRM-3b).
- **How:** the count is read again from the OpenPMS API (`countCommInbox`, the operation the badge already uses), never worked out
  locally, on a background thread, the answer shown with `BeginInvoke` (11.5). Rapid actions are coalesced: while a read is on its way,
  any number of actions add one read after it, no more. A read started earlier never overwrites one started later: each read takes a
  ticket, and an answer is shown only when no later read's answer was shown already (a poll sent before an action and answered after the
  action's read does not bring the old count back). A read after an action needs no activity gate (11.5): the user has just acted. It is
  not sent while the CRM is unavailable or its session ended. A failure is logged once, like the poll's, and the badge keeps its count.
- **The lists:** the list on screen is read again after an action as before (CRM-1's `ContactChanged`; the inbox's own actions read it
  themselves).
- **The logic, out of the windows:** `CrmCountRefresh` in `OpenPmsDentalBusiness/Api/Comm/` (the coalescing and the tickets, with the read
  and the threads passed in), used by `CrmHost`; tested against the fake API (`CrmCountRefreshTests`): the count after each action the fake
  models (Mark handled, Not a fit, Spam, Business, a call's note, Reopen, Put in inbox, a text sent, Add to Open PMS), coalescing, a stale
  poll's answer dropped, a failure.

**3. The left bar (owner, 2026-12-02: "the left side bar has an issue: CRM is sometimes covered by Op1, Op2 etc").** The CRM button takes its
slot after the main window's first layout (11.1); the module bar now raises `SlotsChanged` when a button takes or gives up its slot, and the
main window lays out again, so the signal lights stay a section gap under the buttons (port note CRM-1c).

**Gallery:** every module state whose layout changes (12.13's module states: `inbox` to `inbox-closed-empty`, `tab-lead` to
`contacts-nomatch`, `calls`, `voicemail`, `sync-down`), before (CRM-1b) and after, at 100% and 150%, audited before the owner sees it; the
layout audit (`CrmWindowGallery`) passes in every state. No approval is recorded before the owner's review.

## 13. CRM-3b: who is calling

Package CRM-3b, on CRM-3a's seams (4.1.6), API-0's connection and CRM-1's adapters (11.6). The owner, 2026-11-30: the CRM's packages go
first ([owner-questions.md](../decisions/owner-questions.md), "Priorities, 2026-11-30"). Status: **built** (2026-11-30;
[port note](../port-notes/CRM-3b.md), [how-to](../how-to/see-who-is-calling.md)); the owner answered 13.12 on 2026-11-30, and the API's
placed-call request (13.9) is in the program's pin. Three things, each off until the office has the API and its staff Communication Contacts:

1. **Who is calling:** the caller's chart or CRM contact on the incoming-call notice and in the softphone window, from
   `matchCommPhoneNumber` (`GET /comm/contacts/Match`).
2. **The calls the softphone places and answers, reported** to `comm/placedcalls`, so the API's timeline and inbox know who called whom
   from which workstation, and a call placed from a patient is tied to that patient (`Phone` and `PatNum`, 13.9).
3. **This workstation's line** from `getCommSoftphone` (`GET /comm/softphones/{ComputerNum}`): the softphone window shows the API's line
   text.

Not here: click to call (CRM-3c, [click-to-call.md](click-to-call.md)), texts (CRM-2), the event stream (11.8, 3), and the softphone's SIP
settings, which stay this workstation's own (4.1.4).

### 13.1 The operations, and the pin

All at the program's pin (`8488901b` when this was designed; CRM-2 moved it to `e6e47bc`, which also has placed calls by `Phone` and
`PatNum` and who answered where, `tools/api-client/spec-pin.txt`); none needs the pin to move again. `listCommLines` is already in the
operations since CRM-2.

| Operation | What CRM-3b uses it for | Permission | In `operations.txt` |
|---|---|---|---|
| `matchCommPhoneNumber` (`GET /comm/contacts/Match?Phone=`) | Who is calling; the contact of a number dialled | Communication Contacts | **added** |
| `createCommPlacedCall` (`POST /comm/placedcalls`) | A call about to be placed (outbound) or just answered (inbound) | Communication Contacts | **added** |
| `updateCommPlacedCall` (`PUT /comm/placedcalls/{PlacedCallNum}`) | Answered, ended with its reason; a hidden caller's number | Communication Contacts (its owner only) | **added** |
| `getCommPlacedCall` | Read again after a `412` | Communication Contacts | **added** |
| `getCommSoftphone` (`GET /comm/softphones/{ComputerNum}`) | The line text | none | already (CRM-3c) |
| `listCommLines` (`GET /comm/lines`) | The names and numbers of the lines the workstation calls out on | none | already (CRM-2) |
| `listCommLiveCalls` | The phone system's ringing call that the softphone answered (13.5) | Communication Contacts | already (API-PIN2) |
| `createCommContact`, `getCommContact` | Add and open; the contact window | Communication Contacts | already (CRM-1) |

The four new operations went into `tools/api-client/operations.txt` under a `# CRM-3b` heading and `ApiModels.g.cs` was regenerated at the
same pin (the generator names `CommPhoneMatch`'s inline items `CommPhoneMatchPatientsItem` and `CommPhoneMatchBusinessesItem`); the
earlier types came out unchanged. `CommClient` gains one method each; `FakeCommApi` learns them. Each control that
needs one is hidden when the server does not list it (`ApiRouting.IsServed`, 11.1).

### 13.2 When it works, and the sign-in

- **The lookup and the reports go through the CRM's session** (`CrmSession`, 11.6), so they run only while the CRM is **Available** for
  the signed-in user (11.1: an API address, Communication Contacts, the core set served). In any other state nothing is sent and the
  softphone works as CRM-3a: the notice shows the number and the phone system's caller name, and calls are placed unreported.
- **The softphone is the workstation's, the session the user's.** The softphone runs while the program runs (4.1.3), through log off and
  user switch; the lookup and the reports use whoever is signed in when the call rings or is placed. Every result carries the CRM's
  **sign-in generation** (11.1) and is dropped on the UI thread when the generation has moved on, so user A's lookup never shows on user
  B's screen. At the sign-in window (nobody signed in) the notice shows the number only.
- **A report belongs to the sign-in that made it.** The API lets only the call's owner update it, and `CommClient` refuses to send for
  another user (11.1); so when the user logs off or switches during a reported call, the program sends nothing more for it, and the API
  ends it itself (`ClientGone` or, at its restart, `Lost`). The next user's own calls are reported as theirs.
- **The line text** needs no permission, but it needs a session: it is read through the CRM's session when there is one and the program
  opens none of its own for it (as 11.1: a user without Communication Contacts opens no API session); without one the window shows
  CRM-3a's account line.

### 13.3 The incoming-call notice

`FormSoftphoneIncoming` (CRM-3a, 4.1.5) keeps its place, its size rules and its buttons; CRM-3b widened it once, from 300 to 420 px at
100%, so the band's longest lines ("Who is calling can't be looked up: ...") show whole. **Nothing slows answering:**

- The notice opens **at once** with what the phone system sent (the number, formatted as the program formats numbers, and the caller ID
  name), Answer focused, exactly as in CRM-3a. The lookup starts at the same moment on the thread pool, never on the UI or the engine
  thread.
- **The caller area is reserved from the start:** a fixed band of four rows on the grid's pitch under the caller ID name, whose last row
  holds the caller's buttons at the left. A result that arrives fills the band and never moves **Answer** or **Decline**, nor takes the
  keyboard from them.
- **The lookup is bounded:** one request with its own time limit of **3 seconds** (`ApiCall.Timeout`, not the transport's 30). While it
  runs the band says "Looking up who is calling..."; after 3 seconds without an answer, "Open PMS could not look up who is calling in
  time." An answer that comes later is still shown while the call is on screen. When the CRM is already known to be unavailable (the API
  not answering, 11.1) no request is sent and the band says at once "Who is calling can't be looked up: the OpenPMS API is not answering."
- Answer and Decline work whatever the band shows; answering does not wait for the lookup, and the lookup is not cancelled by answering
  (its result moves to the softphone window, 13.4).

**What the band shows** (`CallerView`, 13.10, from the `CommPhoneMatch` answer; the words are CRM-1b's, 12.10):

| The answer | The band | Buttons |
|---|---|---|
| One patient (`Patients` has one) | The patient's name in the body font, bold; under it "Patient, home phone" (which field the number is in: home, work, mobile), and "Has an appointment booked" when `HasUpcomingAppointment`. With a contact too: "In the CRM: <status>", and "In the inbox: <reasons>" when it has open items | **Open chart**; **Open contact** with a contact |
| Several patients, or patients and businesses (a family's home number) | A list three rows high, one row per match: patients first (name, field), then businesses ("Insurance carrier: <name>", "Referral: <name>", "Pharmacy: <name>"); the first row selected. More than three: the last row reads "<N> more..." | **Open chart** for the selected patient; "<N> more..." opens the program's Select Patient with the number in its phone box; **Open contact** with a contact |
| A contact, no patient (a lead, a new number already called in, a business, spam) | The contact's name (12.10's "Caller ID: NAME" without one); its status, "Not going ahead (Cost)" with its reason; "Assigned to <user>"; "In the inbox: <reasons>"; a Spam contact in the theme's `Danger` text: "Marked spam" | **Open contact** |
| Businesses only, no contact | "Insurance carrier: <name>" (or Referral, Pharmacy), one line each, at most three | none |
| Nothing matched | "New number" and under it "Not in Open PMS or the CRM yet." | **Add and open** (`createCommContact`, which returns the number's contact if the API made one meanwhile, then the contact window opens) |
| `IsPracticeLine` | "One of the practice's own lines." | none |
| `Phone` null (not a valid number) | "Not a number Open PMS can look up." | none |
| No caller ID (the phone system sent no number, or "anonymous") | The number row reads "No caller ID"; the band "The caller's number is hidden." No request is sent | none (after answering: Got their number?, 13.4) |
| No permission, CRM not available, nobody signed in | Nothing: the band stays empty, as CRM-3a | none |

**What each button does.** None answers or declines the call, and none closes the notice:

- **Open chart** selects the patient in the main window (the Family module, as CRM-1's Open chart, 11.2) and brings the main window
  forward; the notice stays on top while the call rings. Where the program cannot change the patient now (a modal window is open), the
  band says "Close the open window first to open the chart." instead of waiting.
- **Open contact** opens or brings forward the CRM-1b contact window (12.5) for the match's `ContactNum`.
- **Add and open**, then the contact window as above. Shown only when `createCommContact` is served.

The program's own patient row is not read to show the name: the API's answer names the chart (`Patients[].Name`), and **Open chart**
reads the chart by `PatNum` as any selection does. A `PatNum` the program's database does not have is shown without the button and logged
with its `PatNum` only.

### 13.4 The softphone window

`FormSoftphone` (CRM-3a, 4.1.5) gains the same caller band above its call controls, for the current call:

- **An answered call** carries its band over from the notice (the result is kept with the call, `SoftphoneCall.CallerView`), so Open chart
  and Open contact stay at hand during the call; a lookup that finishes after the answer fills it there.
- **An outgoing call** shows who is being called: the dialled number is looked up as an incoming one is (13.3), on the thread pool after
  the call is placed, and a call placed from a chart shows that patient when the match lists it; only an answer that names someone (or a
  new number) shows, never the lookup's own state.
- **Got their number?** (CRM-1b's words, 12.5.2), only for an answered incoming call without caller ID that was reported (13.5): a box in
  place with the number and **Move this call to that number** (`updateCommPlacedCall` with `Phone`); the number's contact then shows in
  the band. The API keeps one contact for hidden callers (11.2), so this is how the call reaches the right person.
- **The line text** (13.7) replaces CRM-3a's account line at the top of the window.
- The band is cleared when the call ends; nothing of the match is kept after the window shows the next call.

### 13.5 The placed-call report

What the API expects (`comm.yaml`, `createCommPlacedCall`): a client's softphone posts **before dialling** (`Direction: Outbound`, the
`ContactNum` or the `Phone` dialled, and the `PatNum` it is placed from) and the server answers with the record and **`DialString`, the number to dial** on the workstation's line, with the line's
dial prefix; it posts **when it answers** a ringing call (`Direction: Inbound`, the live call's `CallNum`); then it reports
`DateTimeAnswered`, and `DateTimeEnded` with `EndReason` (`updateCommPlacedCall`, `If-Match`). Each user has one open softphone call at a
time (`409` `already_on_a_call`). The API matches the record to the phone system's history, so the timeline shows one call.

**Outbound, when.** `SoftphoneService.Dial` (CRM-3c) and the softphone window's Call build a **dial request** (`SoftphoneDialRequest`:
the number as clicked or typed, the patient's `PatNum` when the call comes from a patient, the contact's `ContactNum` when it comes from
the CRM). Before the engine dials, the service asks the reporter to start the report, **bounded to 2 seconds in all**:

1. Whom: the request's `ContactNum` when it has one (the contact window's Call); otherwise the number dialled as `Phone`: the API files the
   call under the number's contact and makes one (`Unreviewed`) when there is none (13.9, closed). No Match is sent first.
2. `createCommPlacedCall` with `Direction` `Outbound`, the `ContactNum` or `Phone`, the `PatNum` of the chart it is placed from (click to
   call's), and this workstation's `ComputerNum` (`Computers.GetCur()`); no `LineNum` (the API takes the workstation's line from its
   softphone settings).
3. **What is dialled:** the answer's `DialString`, through CRM-3a's `DialString.Normalize` like any number (digits, `*`, `#`, a leading
   `+`; anything else refused as a whole, logged with its reason and the record ended `Failed`). CRM-3c's extension stays the program's own
   (Send extension, after the call connects). The dial prefix's one home is the API (13.12, answer 1): its `DialString` includes it.
   **A number typed in the softphone window** is reported too, and is not given the prefix twice (owner, 2026-11-30: "Don't double it"):
   when it starts with the workstation's prefix (the API's record, read with the report), is longer than a normal number (not 7 or 10
   digits, 11 starting with 1, or written with +) and what follows the prefix parses as a complete number (click to call's parser), it is
   reported without the prefix, so the `DialString` adds it once (`CallNumber.RemoveTypedPrefix`); otherwise it is reported as typed.
   Unreported, it is dialled as typed. Without the API or a prefix nothing changes.
4. **Without a report** (the CRM not available, no contact, a refusal, a `409` it cannot clear, no answer within 2 seconds) the call is
   placed at once as CRM-3a and CRM-3c place it, unreported: a click to call number with the API's dial prefix (CRM-3c's read of the same
   record, started with the report, at most 3 seconds), a number typed in the softphone window as typed; the phone system's
   history still has it (`comm/calls`). A `422` (a practice line, an internal extension, a number not valid for calling) is such a case:
   the softphone still dials it, since staff call extensions too.

**Inbound, when.** When this softphone answers a call (the other workstations' notices close as in CRM-3a), the reporter reads the live
calls (`listCommLiveCalls`) and takes the one whose number is the caller's (E.164, from the lookup's `Phone`, or the number as the phone
system sent it when the lookup has not answered yet; compared by their last 10 digits), `Ringing` or `Answered` without an answering user. Exactly one: `createCommPlacedCall` with `Direction` `Inbound`, its `CallNum` and the `ComputerNum`, then its `DateTimeAnswered` (the
record's start). None or
several (two hidden callers at once, live calls off or stale): not reported. This runs after the answer, never before it, and nothing
waits for it. The API then knows who answered: CRM-1b's On a call now and the inbox's "Answered by <user>" (12.3, from the row's
`LatestInboundAnsweredByUserNum`) name the user instead of the extension (question 3).

**What is sent, and what never is.** Sent: the direction, the `ContactNum`, the `Phone` dialled or the live `CallNum`, the `PatNum` and the
`ComputerNum`, then the answered and
ended times and the end reason; a hidden caller's number only when staff type it (Got their number?). Never: the SIP `Call-ID` (it can
hold the workstation's address), the SIP server, user name or password, the caller ID name, the audio, or anything of the chart.

**The times are the server's clock.** The record's `DateTimeStart` is the server's time of the create. The answered and ended times are
that `DateTimeStart` plus the time elapsed on the workstation since the create's answer (`TimeProvider.GetTimestamp`, monotonic), never
the workstation's wall clock: a workstation clock minutes off would otherwise put the answer before the start (the lesson of `SeenAt`,
11.2). ISO 8601 with the offset, invariant.

**The end reason**, from the call's last SIP state (`PlacedCallEnd.From`, 13.10):

| The call | `EndReason` |
|---|---|
| Staff hung up a connected call, or ended one that never connected; the program closed with a call up | `HungUp` (never connected and ended by staff: `NoAnswer`) |
| The other side hung up | `TheyHungUp` |
| 486 or 600 | `Busy` |
| 408, 480, or no answer within the phone system's time | `NoAnswer` |
| 603 | `Declined` |
| 404, 484, 604 | `BadNumber` |
| 403, 488 and any other final 4xx to 6xx | `Refused` |
| The transport failed, 5xx, or the engine stopped with an error | `Failed` |
| A blind transfer (REFER accepted) | `HungUp` (the specification has no `Transferred`; the phone system's history shows the transfer) |

**Idempotency, the softphone's own call ID.** CRM-3a's `CallId` is PJSIP's call slot, which is reused; CRM-3b gives each call a
**`ClientCallKey`** (a new GUID when the engine creates the call record), the program's own ID for the call. The create's
`Idempotency-Key` is made from it, so the transport's one retry and any later retry of the same create never make two records; the key
and the `PlacedCallNum` are kept with the call. The updates send `If-Match` with the `ETag` of the last answer; a `412` reads the record
again (`getCommPlacedCall`) and sends once more; a `409` (already ended: the API ended it, `TooLong` or `ClientGone`) is final and logged.

**Failures and the one open call.** An update that cannot be sent (the API down) is kept in memory with its call (at most 20 reports, for
at most 15 minutes) and sent again at the CRM's next refresh (11.5) or before the next create, oldest first; after that it is dropped and
logged, and the API ends the record itself. A create answered `409` `already_on_a_call` first sends this workstation's own pending end for
the same user, if it has one, and tries once more; otherwise (the user is on a call on another workstation) the call is placed unreported.
At exit, the pending ends are tried once within the softphone's stop (4.1.3, at most 2 of its 5 seconds); the session's end follows.

**Never patient data in logs.** A report logs its step, the HTTP status, the problem's `type`, the API's request ID, the `ClientCallKey`
and the `PlacedCallNum`, `ContactNum` or `PatNum` (IDs only): never the number, the dial string, the caller ID name, a patient's or
contact's name, or the text of a problem (it can quote values, CLAUDE.md "Secrets and patient data"). The lookup logs its outcome
(matched, no match, timed out, refused, with the counts of patients and businesses) and its duration. An outage is logged once until the
next success, as CRM-1's refresh does (11.5). The match is held in memory with its call and dropped with it; nothing of it is written to
disk.

### 13.6 Permissions

| User | Notice and window | Reports | Line |
|---|---|---|---|
| Communication Contacts, CRM available | The band, its buttons | Sent | The API's line text |
| Without Communication Contacts | **Only the number** and the phone system's caller ID name, as CRM-3a; no request is sent | Not sent (the phone system's history still has the call) | CRM-3a's account line (no session, 13.2) |

**Open chart** needs nothing more than selecting a patient does today; **Add and open** needs `createCommContact` served; the API checks
every request again (`403` is logged and the band says "Not authorized to look up callers." once).

### 13.7 The line text

`getCommSoftphone` for this workstation's `ComputerNum`, read at sign-in when the CRM becomes available and when the softphone window
opens (at most once a minute), and `listCommLines` for the lines named in its `LineNums`:

- The text: "<DisplayName>, extension <Extension>", then " · calls out on <line name> <number>" for the first line that can call
  (`CanCall`), and ", and <N> more" for the rest; parts the API leaves empty are left out ("Extension 201 · calls out on Main line
  (555) 555-0100"). A line whose `State` is not `Ok` adds " · <name>: <StateDetail>" ("Main line: not registered") and the row shows in
  the theme's `Warning` colour. The row is two rows high (wrapped), so the text with a line's problem shows whole.
- **Untrusted text:** each value cut to 100 characters, printable characters only; the numbers formatted as the program formats them.
- `404` (the API has no softphone for this workstation), no session, or an error: CRM-3a's account line, unchanged; an error is logged
  once.
- **Shown, not applied.** The other fields of `CommSoftphone` (`Server`, `Port`, `Transport`, `Codecs`, `StunServers`, `RegisterInterval`,
  `RingTimeout`, `MaxCallLength`, `AnswersIncoming`) do not change the softphone: its SIP settings are this workstation's own file (4.1.4)
  and no STUN server is ever used (4.1.1). `DialPrefix` is the dial prefix's one home (13.12, answer 1; CRM-3c's Setup > Manage > Softphone).

### 13.8 The API unreachable

| Moment | What happens |
|---|---|
| Already known down (the CRM's state `Unavailable` or `Ended`, 11.1) | No request. The notice: the number and "Who is calling can't be looked up: the OpenPMS API is not answering." Calls placed at once, unreported. The line: the account line |
| A lookup that does not answer | 3 seconds, then the timed-out line (13.3); the call is untouched |
| A create that does not answer | 2 seconds, then the call is placed unreported (13.5); a create that succeeds after that is ended at once as `Failed` with the time it took, so the API holds no open call for it |
| An update that does not answer | Kept and sent again (13.5) |

The softphone never waits on the API to ring, answer, hold, transfer or hang up; CRM-3a's behaviour without the API is the floor.

### 13.9 What the specification lacked: requests to the API

**Closed (2026-11-30):** the API built request 1 (spec `e6e47bc`, the program's pin since CRM-2): `Phone` on `CommPlacedCallCreate` (outbound,
instead of `ContactNum`; both: 400), `PatNum` on the create and on `CommPlacedCall` (422 `no_such_patient`), answered calls reported with
`Direction: Inbound` and the live call's `CallNum`, `AnsweredByComputerNum` on calls and live calls, and the inbox's
`LatestInboundAnsweredBy*`. CRM-3b sends them; no pin package was needed. The request as made:

1. **A placed call by number, tied to the chart** (a request to the API). `CommPlacedCallCreate` takes only `ContactNum` for an outbound call,
   and `CommPlacedCall` has no `PatNum`. Click to call (CRM-3c) dials a patient's number with the patient's `PatNum`; at this pin such a
   call is reported only when its number already has a contact, and it is tied to that contact (whose linked chart may be another family
   member's, or none), not to the chart it was placed from. The request: **`Phone`** on `CommPlacedCallCreate` (the number dialled; the
   server finds the number's contact, or makes one without an inbox item, and answers with its `DialString` as today) and **`PatNum`** on
   `CommPlacedCallCreate` and `CommPlacedCall` (the chart the call was placed from, checked to exist, shown on the timeline and on the
   chart's Communication view). Once a pin has them, a pin package of its own moves the pin (as API-PIN2) and CRM-3b sends them; every
   call from a patient is then reported and tied to that patient, and 13.5's step 1 sends no Match first.
2. Not requests, noted: there is no `Transferred` end reason (a transfer reports `HungUp`); an inbound report needs the live call's
   `CallNum`, so it is not made when live calls are off. Neither blocks this package.

### 13.10 The logic, out of the windows

In `OpenPmsDentalBusiness/Softphone/` (no API types: the softphone stays free of the API) and `OpenPmsDentalBusiness/Api/Comm/` (the
adapters), `#nullable enable`, each tested without a window or database:

- **The seams, reworked** (4.1.6; one change of shared signatures, made in the first step): `ICallerLookup.LookupAsync` returns a
  **`CallerView`** (its state: looking up, matched, no match, no caller ID, practice line, not a number, timed out, unavailable, not
  allowed; its rows: kind, name, detail line, `PatNum`, `ContactNum`; its buttons) in place of `SoftphoneCallerMatch`.
  **`IPlacedCallReporter`** becomes the record's life: `StartOutboundAsync(dialRequest, clientCallKey)` returning the dial string or none,
  `StartInboundAsync(clientCallKey, phone, patNum)`, `AnsweredAsync(clientCallKey)`, `EndedAsync(clientCallKey, endReason)`, and, as built,
  `MoveToNumberAsync` (Got their number?), `IsReported` and `FlushAsync` (the kept updates); CRM-3a's `ReportAsync` at the end goes. As built,
  `ICallerLookup` also has `GetInitialView(number)` (the band at once, without a request), and the band of each call is kept by
  `SoftphoneService` under the call's `ClientCallKey` (`GetCallerView`, `CallerViewChanged`) rather than in the `SoftphoneCall` snapshot.
  **`SoftphoneDialRequest`** (number, `PatNum`, `ContactNum`) and `SoftphoneService.Dial(SoftphoneDialRequest)` beside CRM-3a's
  `Dial(number, patNum)`, which stays and builds one. The no-op defaults stay, so CRM-3a without the API is unchanged.
- **`CallerView`** from a `CommPhoneMatch` (`CallerViewBuilder`): the rows' order, the words of 13.3 and 12.10, the buttons per row and
  per permission and served operation, the "<N> more" row.
- **`PlacedCallReport`**: the record's states (none, starting, open, answered, ended, given up), the server-clock times from a
  `TimeProvider`, the pending updates and their limits, the `409` and `412` handling.
- **`PlacedCallEnd.From`**: the end reason from the call's last SIP code and who ended it (13.5's table).
- **`LiveCallPick`**: the live call an answered call is (exactly one, by number and state).
- **`SoftphoneLineText`**: the text of 13.7 from a `CommSoftphone` and the lines.
- **The adapters:** `ApiCallerLookup`, `ApiPlacedCallReporter` and `ApiSoftphoneLineSource`, made by `CrmHost` for each sign-in and given
  to `SoftphoneService` (it takes them as providers, so a sign-in replaces them without restarting the softphone); they call `CommClient`
  synchronously on the thread pool with their time limits, and carry the sign-in generation (13.2).

### 13.11 The windows, and the gallery

Ordinary windows as CRM-3a's (4.1.5): the notice and the softphone window are WinForms, built in code on the layout grid (`UiGrid`), fonts
and colours from `UiTheme` (the name in the body font bold, details in `TextSecondary`, Spam and warnings in token colours, never literals),
"Open PMS" in every text (`BrandTests`). The band's height is the grid's: four rows on the 27 px pitch at 100%, scaled with the window's DPI;
the notice grows by that band once, in CRM-3b, and never with its content (a long name is cut with an ellipsis and its full text in a tool
tip, never wrapped). Nothing cut at 100% or 150%; the windows never shrink.

The gallery (`OPMS_SOFTPHONE_GALLERY`, CRM-3a's, `softphone-<state>-<100|150>.png`), **before and after** where CRM-3a has the state
("before" drawn from the CRM-3a commit), at 100% and 150%, audited and fixed before the owner sees it, synthetic data only (555-01xx
numbers, fictional names):

- **The notice:** `incoming-number-only` (before and after, the same but for the reserved band), `incoming-looking-up`,
  `incoming-patient`, `incoming-patient-contact` (inbox reasons), `incoming-several` (a family's home number with a carrier),
  `incoming-more` (five matches), `incoming-contact-lead`, `incoming-contact-spam`, `incoming-business`, `incoming-new` (Add and open),
  `incoming-nocallerid`, `incoming-practice-line`, `incoming-timed-out`, `incoming-api-down`.
- **The softphone window:** `call-connected-patient` (the band carried over), `call-outgoing-patient`, `call-nocallerid-number` (Got their
  number? open), `line-text` (a line not registered), `line-none` (CRM-3a's account line).

The approvals go to `tests/WindowChecksTests/UiApproved/approved.tsv` after the owner's review, none before.

### 13.12 Questions for the owner

**Answered (owner, 2026-11-30, as cards):** (1) the dial prefix has one home, the OpenPMS API's per-workstation softphone record
(`updateCommSoftphone`): Setup > Manage > Softphone shows and edits it through the API, the program keeps no copy, and with the API unreachable the
softphone dials the number as stored ("The API (Recommended)"); this replaces CRM-3c's local prefix. (2) Answering does not open the chart
by itself: Open chart stays a button ("No, a button (Recommended)"). (3) Calls the workstation's softphone answers are reported too, so the
inbox shows who answered ("Yes (Recommended)"). (4) The `Phone`/`PatNum` request went to the API side as a request and is being
built (with answered calls reported and `updateCommSoftphone` confirmed); CRM-3b moves the pin to the spec commit that has them.

The questions as asked:

1. **The dial prefix's one home.** The API's softphone settings hold a `DialPrefix` per workstation and the API's `DialString` includes
   it; CRM-3c (owner, 2026-11-30) put a dial prefix in `softphone.xml`. Two homes can disagree (the API's empty, the workstation's "9", and
   the reported call dials without it). Recommended: when the API serves this workstation's softphone (`getCommSoftphone` 200), the API's
   prefix is the one home and Setup > Manage > Softphone shows it read only ("Set in the OpenPMS API"), and the API's `DialString` is dialled;
   `softphone.xml`'s prefix applies only where the API has no softphone for the workstation or cannot be reached. Or: keep
   `softphone.xml`'s prefix always, and dial the number with it, not the API's `DialString`?
2. **Open the chart on answer?** When exactly one patient matches, open the chart by itself when the call is answered, or only on **Open
   chart** (recommended: a button; the person answering may be in another patient's chart in the middle of something)?
3. **Report the calls this softphone answers** (13.5, inbound) as well as those it places, so the inbox and On a call now say which user
   answered (recommended), or only the calls it places?
4. **Send request 1 of 13.9** (`Phone` and `PatNum` on a placed call) to the API side now (recommended: without it
   click to call from a chart is reported only for numbers the CRM already has)?

### 13.13 Tests

- **The logic** (`tests/SoftphoneTests`, no API, synthetic numbers): `CallerViewBuilder` for each row of 13.3's table, each permission and
  each operation not served, the "<N> more" row, a hostile name (control characters, 10,000 characters); `PlacedCallEnd.From` for each row
  of 13.5's table; `PlacedCallReport` with a fake `TimeProvider` (server-clock times with the workstation's clock an hour off, pending
  updates kept, sent in order and dropped at their limits, `409` and `412`); `LiveCallPick` (one, none, several, hidden callers);
  `SoftphoneLineText` (each part empty, a line down, long and hostile values).
- **The engine and the service** on CRM-3a's fake library: the notice's call shown before the lookup answers and Answer completing while
  a lookup hangs; a lookup result after the call ended, and one of an earlier sign-in generation, dropped; the create awaited at most 2
  seconds and the call placed unreported after it; the API's dial string dialled, a bad one refused and the number not dialled from it;
  the reporter called on the thread pool, never on the engine thread; the same `ClientCallKey` on a retried create.
- **Against the fake API** (`tests/OpenPmsApiTests`, `FakeCommApi` learning the six operations, synthetic contacts and patients): Match
  for each kind; the placed call's create, answered and ended with `If-Match`; `Idempotency-Key` kept on the transport's retry; `422`
  dialled unreported; `409` `already_on_a_call` cleared by the pending end; `403` for a user without Communication Contacts and nothing
  sent for them; another user's update refused by `CommClient` after a switch; `getCommSoftphone` `404`; the generated file at the pin
  with the new operations and the older types unchanged.
- **The log:** after a looked-up, a placed and an answered call, the log holds none of the synthetic numbers, dial strings or names
  (searched as CRM-3a's test searches PJSIP's log).
- **The windows:** the layout audit of every gallery state at 100% and 150% (controls inside, no overlap, no text cut, Answer and
  Decline at the same place in every state); the gallery opt-in, drawn on a connected desktop.
- `NoHqTests`, `BrandTests`, `element_inventory.py --check`, `colour_literals.py --check`, `GridRulesTests` and `FinalSweepTests` keep
  passing; the gate runs `-Mode Full` (a UI change).

### 13.14 The package's steps

Steps 1 to 7 are done (2026-11-30; [port note](../port-notes/CRM-3b.md)); step 8 is done (the owner approved the gallery on
2026-11-30, `G-CRM-3b`), and step 9 was not needed (13.9).

1. The owner reviews this section and answers 13.12; the answers go to [owner-questions.md](../decisions/owner-questions.md) and are
   applied here; request 1 of 13.9 goes to the API side if the owner says so.
2. The six operations into `operations.txt`, `ApiModels.g.cs` regenerated at the same pin, `CommClient`'s methods, `FakeCommApi`
   (targeted: `OpenPmsApiTests`).
3. The seams reworked (13.10) with CRM-3a's tests kept passing (targeted: `SoftphoneTests`); the shared signatures change here only.
4. The logic classes and their tests; the adapters and `CrmHost`'s wiring.
5. The notice's band and buttons; the softphone window's band, Got their number? and line text; CRM-3c's `Dial` through the dial request.
6. The gallery before and after at 100% and 150%, its audit and fixes; a full build of `OpenDental.Local.slnf` and
   `tools\run-tests.ps1 -Mode Full`.
7. The port note `docs/port-notes/CRM-3b.md`; the how-to (a "See who is calling" guide with pictures, linked from the how-to index and
   from [turn-on-the-softphone.md](../how-to/turn-on-the-softphone.md)); this file's section 8 and status, the roadmap, the release notes
   and the project site where they say what is built; commit and push.
8. The owner reviews the gallery; the approvals go to `approved.tsv`.
9. Later, in a package of its own: when the API's pin carries request 1, move the pin and send `Phone` and `PatNum` (13.9).
## 14. CRM-2: texts

Package CRM-2, after CRM-1 (section 11) and CRM-1b (section 12), on the same API connection, adapters and refresh (11.5, 11.6). The owner,
2026-11-30: the CRM's packages go first; and for the module's flow (2026-11-29, CRM-1b): "doesn't have match 100%, but
flow navigation should be very samiliar". Status: **built** (2026-11-30; the owner answered its questions the same day, 14.18), at the specification pin `e6e47bc`, which
has the API's answers to the two requests of 14.12. Port note: [CRM-2](../port-notes/CRM-2.md), with the choices the build made where
this section left one open; its gallery was approved on 2026-11-30 (14.17, step 9; `G-CRM-2`). Where this section and sections 3 and 5 differ, this
section holds; where it and 14.18's answers differ, the answers hold (templates are in, Open Dental's own patient text window is replaced).

Texts go through the OpenPMS API's communication part only: the API sends and reads them through the practice's text provider, checks
every rule before a text leaves and records each send (section 2); the program never talks to a provider and keeps no text in its own
database. Not here: e-mail and fax, desktop notices for new texts (12.15, answer 6), the event stream (11.8, 3).

### 14.1 The principle

The same as 12.1: the website's places, order, words and results of a press, in this program's look. On the practice's CRM website texting
is one box, **Send a text**, above a contact's History, and the texts themselves are in that History, grouped into conversations; there is
no separate texts page and no reply box in the inbox. CRM-2 keeps that shape: there is **no new texting window**. A text is written in the
contact window (or the patient's Communication window, which shows the same History) and read in its History; the inbox brings a reply to it.

### 14.2 Where each of the website's texting places goes

| The website | The program |
|---|---|
| **Send a text** above the contact page's History: who it goes to and from, the box, an optional picture, the hint about privacy and length, **Send text** | The **Send a text** band at the top of the contact window's History column, above the title History (12.5.2 kept its place): 14.3 |
| The box replaced by a line saying why a text cannot go (STOP, the chart says not OK to text, not a textable number, test mode) | The same: the band shows the reason in place of the box (14.4) |
| After hours: a warning in the box and **Send anyway** | The same, with the practice's quiet hours from the API (14.4) |
| A refused send keeps the words (and the picture) in the box with why; a send done twice is not sent twice | The same (14.5) |
| The History: texts close together form one **Texts** entry, each text with who, when, the words, its picture and its state | The same, as rows of the History's grid (14.6) |
| **Add note** on a text | CRM-1b's Add note on a text (12.5.2, 5): unchanged |
| "Replied STOP" and "STOP status unknown" in the header | CRM-1b's labels (12.5.1): unchanged; the tool tip gains when (14.8) |
| Texts not shown without Text Message View | The same line in the History (14.10) |
| The inbox: a text in needs attention ("Text", its first words under Latest); **Open** the contact to reply; a reply closes it | The same (12.3), with the keyboard put in the text box when the row is there for a text (14.7) |
| Recently closed: "staff texted them at ..." | Now read from the text that closed it (14.7) |

### 14.3 The Send a text band

Top to bottom, in the History column of the contact window (`FrmCrmContact`), and above the timeline of the patient's Communication window
(14.7). It is one control (`CtrlCrmTextBox`, WPF) used in both.

1. **The title row:** **Send a text** in the font of CRM-1b's History and Details titles, and beside it "To (555) 555-0123, from Main line." (the contact's number
   formatted as 11.6; the texting line's name from `listCommLines`, the line `IsDefaultForTexts` for the contact's clinic, else the
   practice's). When more than one line has `CanText`, "from" is a **From** combo of those lines (the default chosen), sent as `LineNum`.
2. **The box:** a text box six lines high at the window's smallest size (five where the list under it would be short of room; the website's has
   two), wrapping, scrolling past its height, and growing with the window up to twelve lines (14.14); line breaks allowed (Enter is a new
   line; **Ctrl+Enter** sends). No `MaxLength`: a pasted text is never cut silently; the counter says when it is too long.
3. **Beside the box,** at the right: **Send text** (Alt+X) and under it **Picture...** (choose a picture; 14.3.2), so that no row is spent
   on them. Send text is disabled while the box is empty, too long, a picture is being made ready, or a send is going.
4. **The picture's row,** only with a picture: a small preview, its size ("412 KB") and **Remove**, and the counter at the right. Its room
   comes out of the box, so nothing under the band moves.
5. **The last row:** the hint, in `TextSecondary`: "Keep health details out of texts: they are not private." (its tool tip gives the length
   rules of 14.3.1); the **counter** (14.3.1); and **Asked not to be texted?** (14.8). A counter too long to stand beside the hint has a
   line of its own above it, at the right, its room taken from the box. In the hint's place too, when there is something to say:
   - **the message**, the band's own (not the window's): what the last send did ("Sent at 10:42 AM.", a refusal and why, 14.4 and
     14.5), in `TextSecondary`, or `Danger` for a refusal;
   - **the quiet-hours line**, only inside quiet hours (14.4): "Quiet hours (8:00 PM to 8:00 AM): the practice's automatic texts are held
     until they end. Send anyway to send this one now."

   A message has the row to itself, in as many lines as it needs; the counter then stands in row 4.

Where a text cannot go (14.4) the band keeps the title row and shows the reason in place of the box and its buttons; words typed before
the state changed stay readable in a read-only box, to copy. The contact for callers with no caller ID has no band (as on the website). The band is
absent without Text Message Send (14.10).

**Keyboard.** The band comes first in the History's tab order (From, Template, the box, Send text, Picture..., Remove), before Add a note. When the window
opens for an inbox row that is there for a text, the keyboard goes to the box (14.7); otherwise as 12.5.3. After a send the keyboard stays
in the box.

**A draft is kept**: through every refresh, while the window is open; a refresh never replaces the band's box. Closing the window with words
in the box asks "Close and drop the text you were writing?" (Yes, No); the website's page warns the same way. Saving a note leaves the box
alone, and a send leaves the note box alone (the website's rule).

#### 14.3.1 Length and the counter

The API takes 1 to 2048 characters, with no control characters but line breaks, and itself picks a single text or a picture message
(MMS) from the length and the characters; one text is never split into several (`sendCommText`). The counter tells staff which it will be,
as phones count it, so they can shorten a text that would go as a picture message:

- The words are composed first (Unicode NFC, as phones show them), and counted in characters (Unicode code points, as the API's limit).
- **One text** holds 160 characters of the GSM 7-bit alphabet (English and most Western European letters; `[ ] { } € ~ ^ | \` count two),
  or 70 when any other character is in it (Cyrillic, Chinese, many accented letters, curly quotes, emoji).
- The counter reads "38 of 160: one text", "38 of 70: one text (it has characters outside the basic set)", "212 characters: goes as one
  picture message (MMS)", with a picture "Goes as a picture message (MMS)", and over the limit, in `Danger`, "Too long: 2,100 of 2,048
  characters." (Send text disabled).
- The counter is a guide: the API decides, and the answer's `Channel` is what is shown afterwards (14.6). A text with characters the API
  refuses (control characters) is refused before sending with "Remove the special characters from the text (only line breaks are allowed)."

#### 14.3.2 A picture

One picture per text, with words (the API's picture send needs a `Text` part with a `Body`; the website asks for words too).

- **Picture...** opens the program's file dialog for pictures (JPEG, PNG, GIF, BMP; whatever Windows' imaging can read). The file is
  untrusted input (CLAUDE.md): at most 50 MB read, at most 100 million pixels, decoded through Windows' imaging with no network access;
  anything else is refused with "Open PMS cannot use this file as a picture (its format is ...)." and nothing is kept.
- It is **made ready on a background thread**: scaled so its longest side is at most 1600 pixels, turned to match the camera's orientation,
  and saved as a JPEG, lowering the quality until it fits the API's picture limit. Saving it anew drops what the camera wrote into the file
  (where it was taken, the device). While it is made ready the row says "Getting the picture ready..." and Send text waits; a later choice, or
  Remove, drops what an earlier one finishes (the website's rule).
- **The limit:** the API's own: `CommLine.MaxPictureBytes` of the line the text goes from (the API's answer to 14.12, gap 1, at the pin
  `e6e47bc`; 900000 for a texting line, null for a line that cannot text). A line without one takes no pictures: Picture... is disabled.
- The picture lives in memory only: never written to a file, never logged (neither it nor its size), and dropped when the text is sent,
  Remove is pressed or the window closes.

### 14.4 Whether a text may go

The API checks everything at the send and fails closed (`sendCommText`'s table); the program asks the same question first, so the band can
say why before anyone types (`checkCommTextable` with the contact's `ContactNum`, or the patient's `PatNum`, 14.7). The answer
(`CommSendCheck`) sets the band:

| `Allowed`, `Code` | The band | The words |
|---|---|---|
| true | The box | (none) |
| true, `NeedsQuietHoursConfirmation` | The box, the quiet-hours line, **Send anyway** | The quiet hours from `getWorkflowCalendar` for the contact's clinic (practice-wide otherwise), in the practice's time; without them "Quiet hours: the practice's automatic texts are held until they end." |
| `opted_out` | The reason | "They replied STOP: no texts are sent to them until they reply START." (CRM-1b's words, 12.5.1) |
| `no_text_consent` | The reason | "Their chart says not OK to text, or a chart with this number does (Edit Patient, Text OK)." With a linked chart, **Open chart** beside it (CRM-1). |
| `not_textable` | The reason | "This number cannot take texts: only mobile numbers that are not toll-free, and not the practice's own." |
| `sending_disabled` | The reason | The send switch is off: "Texting is turned off for the practice (the OpenPMS API's send switch). A user with Workflow Setup can turn it on in Manage, Workflow, Settings." (question 6). The server answers with the same code when it has no text service, which shows by no line that can text: "No text service is set up on the server, so no texts can be sent." When the lines cannot be read: "No texts can be sent now: the server has no text service, or texting is turned off in Manage, Workflow, Settings." After a refused send, the server's title goes before these when it says more than that texting is turned off. |
| `not_on_test_allowlist` | The reason | "Only the test numbers can be texted now (the practice's test mode)." |
| `daily_limit` | The box, Send text disabled | "The practice has sent the most texts it sends in a day. Try again tomorrow." |
| `consent_unknown` | The box | "The STOP list or the chart's Text OK cannot be checked right now, so a text would not go. Try again in a few minutes." |
| any other code | The box | "The OpenPMS API says a text cannot go now (<code>)." |

With `RemainingToday` at 10 or fewer, the message line says "5 texts left today." The check is read when the band appears, at each refresh
while the window is active (14.9), and after every send; the state of the band follows it, keeping what is typed. A user without Text Message
View cannot ask (`checkCommTextable` needs it): the band shows the box and the API's answer to the send says why (14.10).

### 14.5 Sending

**Send text** runs `sendCommText` off the UI thread (11.2) with the box and the band's buttons disabled and "Sending the text..." on the
message line ("Sending the text and its picture (up to two minutes)..."), as JSON (`ContactNum` or `PatNum`, `Body`, `LineNum`
when chosen, `AllowQuietHours` when the user pressed Send anyway), or with a picture as `multipart/form-data` (the `Text` JSON part and the
`Picture` JPEG part). The call waits up to 150 seconds (a picture is slow to upload; API-0's 30 seconds are for other calls).

**Never twice.** Each draft has its own `Idempotency-Key` (`sendCommText` requires one), made when the box is first typed in and kept with
the draft: a send whose answer was lost, sent again from the same box, gets the first attempt's answer back (`Idempotent-Replayed`), never a
second text. A new key is made after an answer that settles the draft (`201` with `Sent`, `Delivered`, `Failed` or `Unknown`, or a refusal
the user then changes the words for) and when the box is emptied.

| The answer | The band | The words (message line) |
|---|---|---|
| `201`, `Sent` or `Delivered` | Box and picture cleared, new key; the text shown at once in the History (14.6) | "Sent at 10:42 AM." |
| `201` replayed | As above | "This text had already gone; it was not sent a second time." |
| `201`, `Unknown` | As above | "The text service did not answer, so it may have gone: the History shows it once it is known." |
| `201`, `Failed` | Words and picture kept, new key | "Not sent: <the reason, 14.6>." |
| `409` `quiet_hours` | Words kept; the quiet-hours line and Send anyway | (the quiet-hours line; the hours may have begun since the check) |
| `409` `opted_out`, `no_text_consent`, `not_on_test_allowlist`, `sending_disabled`; `422` `not_textable` | The reason of 14.4 in place of the box, the words read only, to copy; the picture dropped | "Not sent: " and the reason of 14.4 |
| `429` `daily_limit` | Words kept | "Not sent: the practice has sent the most texts it sends in a day." |
| `503` `consent_unknown` | Words kept | "Not sent: the STOP list or the chart's Text OK cannot be checked right now. Try again in a few minutes." |
| `400` | Words kept | "Not sent: " and the problem's field message (the `Body` or the `Picture`) |
| No answer (the API down, a timeout) | Words, picture and key kept; the banner (14.11) | "Open PMS did not hear back, so the text may have gone. Look at the History in a moment; Send text again sends it only if it did not go." |
| `403` | Words kept | API-0's message in display names (11.6): "Not authorized for Text Message Send." |

A sent text is the API's: the program writes nothing of it (no commlog, no row of its own; the patient's commlog stays the program's, 11.2),
and the security log entry is the API's under the real user (11.6). The program's own log carries the `TextNum` and the outcome only, never
the words, the number or the picture (CLAUDE.md, "Patient data").

### 14.6 The conversation in History

**What is read.** The timeline (`listCommContactTimeline`) gives a `Text` entry for each text the provider has listed, with its `Key` (the
`TextNum`) and the notes on it; a text the program has just sent is not on it until the provider lists it. So the History also reads the
contact's texts (`listCommTexts` with `ContactNum`, 100 a page, newest first): their words, who sent them, their state and pictures. Each
`Text` entry of the timeline is drawn from its text; a text not yet on the timeline (a send not yet listed) is placed by its time.

**Conversations.** As on the website, texts with nothing else between them (no call, note or change) and less than four hours apart form
one **conversation**: one entry of the History, its texts in the order they were written (oldest at the top, as a conversation reads),
while the entries stay newest first (12.5.2). The four hours are the website's, a fixed rule of how the list is drawn, not a behaviour
setting.

**The rows** (CRM-1b's grid, What, the line, When; no bubbles, 12.1):

- The conversation's **head row**: What **Texts**, the line "3 texts" with the latest state that needs a look ("1 not sent"), When the
  latest text's time.
- **One row per text** under it, indented: What **Text in** or **Text out**; the line "<who>: <the words>", wrapping, with under it the
  state where it says something (in `TextSecondary`; `Danger` for Not sent), "Picture message" for an `Mms` text, and for each picture a
  **Picture 1** link button; When the time.
- **Who:** an incoming text "Them"; one sent by staff the user's name (`SentByUserNum`, the program's user list); `Workflow` "Automatic:
  <what for>" (`Purpose`: Appointment reminder, Recall reminder...; "Automatic" alone when unknown); `Other` "Another program";
  `Unverified` "The practice (sender not confirmed yet)". A `Keyword` text in (STOP, START, HELP) adds "(STOP: no more texts)", "(START: texts again)",
  "(HELP)".
- **States** (`CommTextState`; the API's clock for how long, as 12.3's wait): `Sending` "Sending..." for two minutes, then as `Unknown`;
  `Sent` nothing (the row is plain); `Delivered` "Delivered 10:43 AM" (`DateTimeDelivered`); `Failed` "Not sent: <reason>"; `Unknown` "The
  text service did not answer, so it may have gone." for 15 minutes, then "The text service never confirmed it: it probably did not go.";
  `Received` nothing.
- **Reasons** from `ErrorCode`: `invalid_destination` "this number cannot take texts"; `message_too_long` "it is too long for the text
  service"; `limit_reached` "the text service's daily limit is reached"; `no_connection` "the text service could not be reached";
  `no_answer` "the text service did not answer"; any other "the text service refused it (<code>)".
- **Notes** on a text (CRM-1b) are rows under that text, as under a call (12.5.2, 4); **Add note** in the strip works on a text row.
- **Pictures:** **Picture 1** (or a double-click on the row with one picture) reads the picture (`getCommTextMedia`, through CRM-1's media
  call, 11.4, with the types JPEG, PNG and GIF allowed and at most 16 MB; anything else refused as a whole: "Open PMS cannot show this
  picture (its type is ...)."), and shows it in the **Picture** window (`FrmCrmTextPicture`: an ordinary resizable window, the picture
  scaled to fit, the text's time and who in its title, **Close**), from memory, never written to a file (as recordings, 11.4; question 5).
  A text whose `HasPicture` is true and whose `Media` is empty says "Picture sent (the text service has not listed it yet)".

**Paging:** Previous and Next as CRM-1b (12.15, answer 3); the texts page with the timeline's page (the texts from the oldest entry shown to
the newest).

**Empty:** CRM-1b's "No calls, texts or notes yet." stays.

### 14.7 The patient's Communication window, and a reply from the inbox

**The patient's Communication window** (`FrmCrmPatientComm`, 11.2) is the patient's side of the same thing: for the selected linked
contact it shows the Send a text band above the timeline, and the timeline's texts as conversations (14.6); a text sent there is the
contact's (`ContactNum`). A patient with no linked contact keeps CRM-1's line ("No contact in the CRM is linked to this patient.") and gets the
band too, sending to the patient (`PatNum`: the API sends to the chart's wireless phone, its checks as 14.4 with `PatNum`), and lists the
patient's texts (`listCommTexts` with `PatNum`) under it as conversations. After a send the window reads the linked contacts again, in
case the API filed the text under a contact linked to the chart (14.12, gap 2).

**A reply from the inbox**, as on the website: the inbox's row says "Text" under Why and the text's first words under Latest (12.3);
**Open** (or Enter, or a double-click) opens the contact window, and when the row has an open `InboundText` item the keyboard goes straight
to the Send a text box (14.3). The API closes the contact's open items when staff reply (`Responded`), so the row leaves Needs attention at
the next refresh; no Mark handled is needed. (A reply box in the inbox's strip itself: question 1.)

**Recently closed** (12.3, 6) words an item a staff text closed from the text itself (`ClosedByResource` is `/comm/texts/{TextNum}`:
`getCommText`, one per such row shown, each once, as calls are read there): "Closed automatically: <user> texted them at <time>". This
closes 12.9, 3.

### 14.8 Opt-outs

- **Shown:** CRM-1b's header labels "Replied STOP" (`IsOptedOut` true) and "STOP status unknown" (null) stay; the STOP label's tool tip says
  since when (`getCommOptOutStatus` for the contact's number, `DateTimeChanged`): "They replied STOP on Nov 28: no texts are sent to them
  until they reply START." A STOP or START text in the History says so on its row (14.6).
- **Asked not to be texted** (not on the website; the API has it, question 3): a link button **Asked not to be texted?** at the end of the
  band's last row opens a box in place under it (12.3's boxes): "How did they ask?" (one line, 255 characters, e.g. "asked at the front
  desk"), **Record** and Esc to close. It records the opt-out (`createCommOptOut`, `Channel` Text, `State` OptedOut, the contact's number),
  the band then shows the STOP reason. Only with Text Message Send. Staff cannot undo it: only a START texted from the number does (the
  API's rule), which the box says: "Only a START texted from their phone turns texts back on."
- **The chart's Text OK** stays the program's own field (Edit Patient); the API reads it for consent and a STOP or START sets it on every
  chart with the number. The program adds nothing to it.

### 14.9 What refreshes when

CRM-1's polling (11.5), only while the user is active, never overlapping, off the UI thread:

- **An open contact window** (or Communication window), while it is the active window: at each CRM interval (60 seconds by default) it reads
  the timeline's first page as now, the texts changed since its last read (`listCommTexts` with `ContactNum` and `DateTStamp` set to the
  last answer's `ServerDateTime`: new texts in and the states of texts out), and the check (14.4). A changed text replaces its row (keyed by
  `TextNum`), a new one is added without moving what the user scrolled to (11.5).
- **After a send**, while a text of the window is `Sending`, `Unknown`, or sent but not yet on the timeline: the texts are read every 10
  seconds for at most two minutes (the website reads again a few seconds after a send; 10 seconds is CRM-1b's fast read, 12.15 answer 4),
  then at the interval.
- **New texts** reach the program when the API has read them from the provider (its own `CommSettings.TextPollSeconds`, or at once when a
  notice is relayed) and the program's next read; the inbox's count and the Inbox tab as CRM-1 (11.5).
- When the event stream comes (11.8, 3), `comm.text.received`, `comm.text.sent`, `comm.text.updated`, `comm.text.failed` and
  `comm.optout.updated` replace the timers behind `ICrmRefreshTrigger`, the timers kept as the fallback.

### 14.10 Permissions

The API checks; the program hides what a user cannot do (section 6). The permissions are Open Dental's own, already in the program's
security tree (`EnumPermType`):

| What | Needs | Without it |
|---|---|---|
| The CRM module, the contact window, the Communication window | Communication Contacts (CRM-1) | As CRM-1: absent |
| Seeing texts: the conversations, their pictures, the check, when a STOP was | **Text Message View** (`listCommTexts`, `getCommText`, `getCommTextMedia`, `checkCommTextable`, `getCommOptOutStatus`) | The API leaves texts off the timeline; the History says "Texts are hidden: seeing them needs the permission Text Message View." (as the website says it). The inbox's Latest has no words for a text (the API's `null`, 12.3). |
| Sending; Asked not to be texted? | **Text Message Send** (`sendCommText`, `createCommOptOut`) | No band |
| Send without View | Text Message Send only | The band without the check: the box, and the API's refusal at the send says why (the website's way) |

Each control also needs its operation served (11.1): the band needs `sendCommText`, the check `checkCommTextable`, the conversations
`listCommTexts`, the pictures `getCommTextMedia`, the From combo `listCommLines`, Asked not to be texted? `createCommOptOut`.

### 14.11 The OpenPMS API not answering

As CRM-1 (11.1): the window stays, the banner says the API is not answering, and writes are disabled: Send text, Picture... and Asked not to
be texted? are disabled with the band's message "Texts wait for the OpenPMS API.", the words and picture kept. A send under way when the API
stops answering is the "No answer" row of 14.5: its key is kept, so the send pressed again once the API is back cannot send the text twice.
An ended session (`Ended`) disables the band with the banner's words, for good after an early end and until the CRM reconnects after a
time-out (11.1); the draft can still be copied.

### 14.12 Operations to add, and what the API lacks

**Added to `tools/api-client/operations.txt`** (a `# CRM-2` block; built: the pin moved to the specification's `main` at `e6e47bc`, which has
the answers to gaps 1 and 2, and `ApiModels.g.cs` was regenerated from it): `listCommTexts`, `sendCommText`, `checkCommTextable`, `getCommText`, `getCommTextMedia`, `createCommOptOut`,
`getCommOptOutStatus` and `listCommLines`. `listCommOptOuts` (a number's opt-out history) is not added: nothing here reads it. Already there (API-2): `getWorkflowCalendar`
(the quiet hours) and, for templates later, `listWorkflowTemplates` and `previewWorkflowTemplate`. `notifyCommText` is the relaying client's,
not the program's (CRM-1b), and is not added.

**What the transport and generator learn:** `sendCommText` declares its `Idempotency-Key` header itself (the generator already reads header
parameters by name) and takes the box's key (`ApiCall.IdempotencyKey`); its `multipart/form-data` body is a new transport call
(`ApiTransport.SendMultipart`: one JSON part of the operation's request type and one file part, its media type from a list the caller
allows, `image/jpeg` here, bounded by the transport's 16 MB); `getCommTextMedia` answers `image/*` through CRM-1's `SendForMedia` with
`image/jpeg`, `image/png` and `image/gif` allowed.

**What the API lacks** (none stops the package; each went to the API side as a request):

1. **The picture limit** (*a request to the API*). `sendCommText` takes a picture "at most the provider's limit" but no operation says what it
   is, so every client hard-codes one. Ask: `CommSendCheck` (or `CommLine`) to carry the largest picture the provider takes in bytes and the
   types it takes. Until then the program's own 900 KB (14.3.2), and the API's refusal (`400` on `Picture`) is shown as 14.5 says.
   **Answered at `e6e47bc`:** `CommLine.MaxPictureBytes` (900000 for a texting line, null for one that cannot text); a larger picture is
   refused with the `Picture` field's code `too_large`. The program's own ceiling is gone.
2. **A text sent to a patient with no contact** (*a request to the API, a clarification*). `sendCommText` with `PatNum` sends to the chart's
   wireless phone; the specification does not say whether the text is filed under a contact (made for the number, linked to the chart) or
   only under the `PatNum`. The patient's Communication window (14.7) works either way, but would show the contact at once if one is made.
   **Answered at `e6e47bc`:** a text sent by `PatNum` or `Phone` is filed under the contact with that number, or a new `Unreviewed` one, and
   the answer's `ContactNum` says which; sending by `PatNum` does not link the contact, so the text's `PatNum` (its contact's linked chart)
   is null until it is linked. The Communication window keeps reading the contacts it texted by their `ContactNum`, so the text just sent
   still shows.
3. **Templates for a contact without a chart** (*later*; templates are in, 14.18 answer 2): `previewWorkflowTemplate` fills a template's
   variables from a `PatNum` only, so a lead's name cannot go into a template; a `ContactNum` there would. Built: a contact with no chart
   is offered only the templates without variables (never the API's sample values in a real text).
4. **Whether a text goes as one text or a picture message** (*later*): the API decides from rules it does not publish; the counter
   (14.3.1) follows the common rules. `checkCommTextable` taking the words and answering `Channel` would make the counter exact.

### 14.13 The logic, out of the windows

In `OpenPmsDentalBusiness/Api/Comm/` (`#nullable enable`, no window, no database, no static mutable state), each tested without a window:

- `CommTextLength`: NFC, code points, the GSM 7-bit alphabet and its two-character signs, one text or a picture message, too long, the
  counter's words; refuses control characters but line breaks.
- `CrmTextBand`: from the permissions, what is served, the availability (11.1), the contact (no caller ID), the check and the last send's
  answer, the band's state: absent, the box, the reason, quiet hours (Send anyway), disabled; its words (14.4, 14.5).
- `CrmTextDraft`: the words, the picture, the key and when a new key is made (14.5).
- `CrmTextSendResult`: an answer or a problem to the band's next state and words (the table of 14.5).
- `CrmTextRows`: the timeline's entries and the texts to the History's rows: conversations by the four-hour rule, the order, texts not yet
  on the timeline, notes under their text, who, states and reasons with a `TimeProvider` and the server's clock offset (as `CrmInboxAge`).
- `CommTextPicture`: a picked file to a JPEG within the limit (bounded reading, orientation, scaling, quality steps, no metadata), or the
  reason it cannot be used; it uses Windows' imaging, not a window.
- `CrmQuietHours`: the calendar's quiet hours for the clinic to the line's words ("8:00 PM to 8:00 AM"), in the practice's time zone.
- `CommClient` gains one method per operation of 14.12; the words of 14.4 to 14.6 go in `CommFormat`.

### 14.14 Layout and theme

As 12.11: fonts and colours from `UiTheme` (the reasons and Not sent in `Danger`, states in `TextSecondary`, the band's title in the heading
font), on the layout grid (8 px padding, fields 23 px on a 27 px pitch, the band's two buttons one under the other beside the box), no hard-coded
pixel sizes, nothing cut at 100% or 150%, "Open PMS" in every text (`BrandTests`).

**The contact window keeps its size** (1040 by 660 at 100%, 990 high at 150%, inside a 1080-pixel screen; CRM-1b): the band takes about
six rows of the History column (the title, six lines of box, the hint; since 1.0.1), so the History's grid is shorter at the
window's smallest size; a test checks it still shows at least six rows. When the window is larger or maximised the box is as wide as the
column and takes a quarter of the extra height, up to twelve lines; the grid takes the rest. The reason lines and the quiet-hours line take the place of the
box's rows, so showing them moves nothing below the band. The Communication window's band is the same control, over the window's whole
width. That window grows by the band's height (its minimum height checked against a 1080-pixel screen at 150%). The Picture window opens at most 800 by 600 at 100%, never larger than the screen's working area.

### 14.15 Tests

- **The logic** (`tests/OpenPmsApiTests`, `CommLogicTests`): `CommTextLength` (plain English at 160 and 161, a two-character sign at the
  edge, a Cyrillic or accented letter making it 70, an emoji, a combining accent composed by NFC, 2048 and 2049 code points, control
  characters refused, line breaks kept); `CrmTextBand` for each check code, quiet hours, no permission, View without Send, Send without View,
  not served, the API down and ended, the contact for callers with no caller ID; `CrmTextDraft`'s key kept through a lost answer and renewed
  after each settled answer; `CrmTextSendResult` for every row of 14.5; `CrmTextRows` (the four-hour rule, a call between two texts making
  two conversations, a send not yet on the timeline, notes under their text, each who and each state's words at its time edges with a fixed
  clock and the server's clock ahead); `CommTextPicture` (a large photo scaled to 1600 px, an orientation tag applied, the location removed,
  the quality lowered to fit the limit, a file that is not a picture or is too large refused); `CrmQuietHours` across midnight.
- **Against the fake API** (`CommClientTests`; `FakeCommApi` learns texts: per-contact texts with states, the check with each code, quiet
  hours with `AllowQuietHours`, the daily limit, the send's JSON and multipart bodies, `Idempotency-Key` replay with `Idempotent-Replayed`,
  `DateTStamp` reads, media, opt-outs, lines): a send from the contact, from the patient (`PatNum`), with a picture (the multipart parts
  checked); a lost answer sent again with the same key and answered as replayed, never stored twice; each refusal to its words, the words
  kept; quiet hours refused, then sent with `AllowQuietHours`; the fast read after a send and its end at two minutes; a delivery state
  replacing its row; Recently closed's "texted them at" from `getCommText`; Asked not to be texted? recording the opt-out; `403` for a user
  without Text Message Send; nothing sent to the API without the permission.
- **No patient data in the log:** the words, the number and the picture are never in the program's log or the transport's (API-0's checks
  over the CRM's calls, extended to the texts).
- **`CrmWindowGallery`'s layout audit** (every control inside, no overlap, no text cut, at 100% and 150%) covers each state of 14.16;
  `NoHqTests`, `BrandTests`, `element_inventory.py --check`, `colour_literals.py --check`, `GridRulesTests`, `FinalSweepTests`,
  `GridColumnFit` and `UiRefreshTests` (Ctrl+Enter in the box joins its reviewed list of windows that look at Enter) keep passing; the gate
  runs `-Mode Full` (a UI change).

### 14.16 The gallery the owner reviews

Each state at 100% and 150% (`OPMS_CRM1_GALLERY`, `crm-<state>-<100|150>.png`), **before and after**: "before" is CRM-1b's state of the same
place, "after" CRM-2's; a state CRM-1b does not have is after only. Audited and fixed before the owner sees it. Synthetic data only
(555-01xx numbers, fictional names).

- **The contact window:** `text-ready` (the band, empty), `text-typing` (one text, the counter), `text-unicode`
  (70), `text-long` (a picture message), `text-toolong`, `text-picture` (preview, size, Remove), `text-picture-preparing`, `text-from`
  (two lines), `text-quiet` (the line, Send anyway), `text-stop`, `text-noconsent` (Open chart), `text-nottextable`, `text-stopped`,
  `text-testmode`, `text-limit`, `text-refused` (words kept with why), `text-sending`, `text-noanswer`, `text-sent`, `text-optout-box`,
  `text-api-down`, `text-noview` (the History's line, the band), `text-nosend` (no band);
- **The History:** `texts-thread` (two conversations around a call; in and out; staff, automatic, a STOP keyword; Delivered, Not sent,
  Unknown; a picture message; a note on a text), `texts-pending` (Sending..., not yet on the timeline);
- **The other windows:** `text-picture-window`, `patient-comm-texts` (a linked contact), `patient-comm-nocontact-text` (by `PatNum`),
  `inbox-closed` (a "texted them at" row).

The owner's approvals go to `tests/WindowChecksTests/UiApproved/approved.tsv` after the review; none is added before it.

### 14.17 The package's steps

1. The owner reviews this section and answers 14.18; the answers are recorded in [owner-questions.md](../decisions/owner-questions.md) and
   applied here. The requests of 14.12 go to the API side.
2. The operations of 14.12 added at the same pin and `ApiModels.g.cs` regenerated (`--check`); `CommClient`'s methods; the transport's
   multipart call and the image types of the media call; `FakeCommApi`'s texts.
3. The logic classes of 14.13 and the words of 14.4 to 14.6, with their tests (targeted: `OpenPmsApiTests`).
4. The band (`CtrlCrmTextBox`) and the History's conversations in the contact window; the Picture window; Recently closed's words.
5. The patient's Communication window: the band and the conversations, by contact and by `PatNum`.
6. Asked not to be texted? (as question 3 answers).
7. The gallery before and after at 100% and 150%, its audit and fixes; a full build of `OpenDental.Local.slnf` and
   `tools\run-tests.ps1 -Mode Full`.
8. The port note `docs/port-notes/CRM-2.md`, the how-to [use-the-crm.md](../how-to/use-the-crm.md) with a "Text a contact" part and its
   picture, sections 3 and 5 and the status block brought in line, the roadmap and the project site where they link it; commit and push.
9. The owner reviews the gallery; the approvals go to `approved.tsv`.

### 14.18 Questions for the owner

**Answered (owner, 2026-11-30, as cards):** (1) a reply from the inbox opens the contact with the keyboard in the text box, as the
website does ("Open the contact (Recommended)"). (2) **Templates are included** ("Include"): a template list beside the text box, from the
API's message templates, filled for the contact or patient. (3) **Asked not to be texted?** records an opt-out made by phone or at the desk
("Yes (Recommended)"). (4) **Pictures received** can be viewed and saved to the patient's images ("View and save to chart (Recommended)").
(5) **Open Dental's own patient text window is replaced** by CRM-2's band: wherever it opened, the patient's Communication window opens with
**Send a text** ("Replace it with CRM-2's band"). (6) With the practice's send switch off, one line says texting is turned off for the
practice and who can turn it on ("Show why (Recommended)"). The two requests (the provider's largest picture, and what a text sent
by chart number is filed under) went to the API side and are being built; CRM-2 moves the pin to the spec commit that has them.

The questions as asked:

1. **A reply from the inbox:** the website has none in the inbox: staff open the contact and text from there. This design does the same,
   with the keyboard in the text box when the row is there for a text (14.7). Or add **Reply** to the inbox's strip, a Send a text box in
   place under the list?
2. **Templates:** the website has none. The API keeps shared text templates (`listWorkflowTemplates`); an **Insert template** in the band
   could fill one in, with the patient's details for a contact linked to a chart (a lead's would need the API change of 14.12, 3). Leave
   templates out of CRM-2 (this design), or add them?
3. **Asked not to be texted?** (14.8): the website cannot record a request made by phone or at the desk; the API can, and only a START
   texted from the number undoes it. Add it to the band (this design), or leave it to the chart's Text OK?
4. **The program's own patient text window** (Open Dental's text message window, `FormTxtMsgEdit`, opened from patient windows): its
   service is Open Dental's hosted texting, which is excluded (port backlog, "Excluded"). Send it through the API in a package after
   CRM-2 (this design's recommendation), now in CRM-2, or leave it?
5. **Pictures received:** shown from memory, never saved (this design, as recordings). Or also **Save to the chart's images** for a contact
   linked to a chart?
6. **Texts stopped for the practice** (the send switch): the website hides the box; this design shows the line saying why (14.4). Keep the
   line?
