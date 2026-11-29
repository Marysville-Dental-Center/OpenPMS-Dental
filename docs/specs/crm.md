# CRM: leads, calls and texts in the program

Owner decisions ([owner-questions.md](../decisions/owner-questions.md); [roadmap.md](../roadmap.md), "CRM: leads, calls and texts"):
2026-11-26: "Add CRM functionality with lead tracking and in program VOIP calls (integrating with Unifi Talk) and text"; 2026-11-28: "Same
thing: the CRM module uses the communication API", and "OpenPMS has native softphone with local config to toggle. communication API is for
call log, texting, etc". 2026-11-29: features built on the OpenPMS API come first ([openpms-api-mode.md](openpms-api-mode.md), section 1).

> **Status (2026-11-29): designed; the owner answered its seven questions the same day (section 9).** CRM-3a, the softphone core, is built (section 4.1; [port note](../port-notes/CRM-3a.md)). Packages in
> section 8.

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

Off until the office turns it on: with no API configured, or the CRM not enabled, nothing of it shows.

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

- **CRM**, a new module in the module bar (owner, 2026-11-29: "New module"): the contact list with the pipeline (new, contacted, scheduled, converted, lost) as columns or a filter,
  source (referral, web, phone, campaign), assignee and follow-up date; search by name or number. Opening a contact shows its card and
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
  the settings are saved by starting Open PMS - Dental as an administrator. The audio devices are each user's own choice:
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
  a persistent key, `CN=lab.pjsip.org`), and over UDP the phone system sends calls to the workstation's address. Windows Defender
  Firewall may ask, on the first start with the softphone on, whether Open PMS - Dental may accept connections; an administrator allows
  it on the office's private network. No STUN, TURN, ICE or UPnP: the phone system and the workstations are on the office's network.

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
| CRM-1 (API-3) | Contacts and leads, the timeline, notes, the follow-up inbox and its count, make patient and link patient, the patient's Communication view | API-0; the API's `comm` contacts, notes, inbox, timeline |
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
