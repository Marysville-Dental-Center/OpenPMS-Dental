# CRM: leads, calls and texts in the program

Owner decisions ([owner-questions.md](../decisions/owner-questions.md); [roadmap.md](../roadmap.md), "CRM: leads, calls and texts"):
2026-11-26: "Add CRM functionality with lead tracking and in program VOIP calls (integrating with Unifi Talk) and text"; 2026-11-28: "Same
thing: the CRM module uses the communication API", and "OpenPMS has native softphone with local config to toggle. communication API is for
call log, texting, etc". 2026-11-29: features built on the OpenPMS API come first ([openpms-api-mode.md](openpms-api-mode.md), section 1).

> **Status (2026-11-29): designed; the owner answered its seven questions the same day (section 9).** Nothing is built. Packages in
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

- **Turned on per workstation**, in its local settings (the same place as its database and API connection, not a database preference):
  off by default. The API holds the line and the softphone's settings for that workstation without credentials
  (`comm/softphones/{ComputerNum}`).
- **One SIP account for every workstation** (owner, 2026-11-29: "Will generate a single one and all workstations share."): the office
  creates one third-party SIP device in its phone system, and each workstation's softphone registers with the same credentials, kept on
  the workstation protected with DPAPI for the computer, as the database connection's are; they go only to the phone system. Every
  workstation then rings together and calls out under the same extension. That the phone system accepts several registrations of one
  device at once is checked in CRM-3 before the package is built.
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
  credentials never written in plain text, several workstations registered with one account).
- Number matching and the incoming-call popup without a window (logic out of form code-behind).

## 8. Packages

After API-0 (the API connection) and API-1 (Front Desk Devices), in the API mode's order ([openpms-api-mode.md](openpms-api-mode.md),
section 8):

| Package | What | Needs |
|---|---|---|
| CRM-1 (API-3) | Contacts and leads, the timeline, notes, the follow-up inbox and its count, make patient and link patient, the patient's Communication view | API-0; the API's `comm` contacts, notes, inbox, timeline |
| CRM-2 | Texts: threads, send, opt-out and consent results | CRM-1; a text provider behind the API |
| CRM-3 | The softphone: settings, the shared SIP account, registration with UniFi Talk, calls, who is calling on every softphone, placed calls reported | CRM-1; PJSIP declared and built from its official archive (section 4); several registrations of one account checked (section 4) |

Each gets its design section before code, a how-to guide with screenshots, and its tests.

## 9. The owner's answers (2026-11-29)

Recorded in [owner-questions.md](../decisions/owner-questions.md), "The CRM and scribing designs":

1. **The SIP library:** "Check reviews for these sip libs. Pick a solid one": PJSIP, through a thin P/Invoke layer over its C interface
   (section 4).
2. **Where the CRM lives:** "New module" (section 3).
3. **Softphone credentials:** "Will generate a single one and all workstations share." (section 4).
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
