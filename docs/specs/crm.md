# CRM: leads, calls and texts in the program

Owner decisions ([owner-questions.md](../decisions/owner-questions.md); [roadmap.md](../roadmap.md), "CRM: leads, calls and texts"):
2026-11-26: "Add CRM functionality with lead tracking and in program VOIP calls (integrating with Unifi Talk) and text"; 2026-11-28: "Same
thing: the CRM module uses the communication API", and "OpenPMS has native softphone with local config to toggle. communication API is for
call log, texting, etc". 2026-11-29: features built on the OpenPMS API come first ([openpms-api-mode.md](openpms-api-mode.md), section 1).

> **Status (2026-11-29): draft for the owner's review.** Nothing is built. Questions in section 9; packages in section 8.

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

- **CRM** (a module, question 2): the contact list with the pipeline (new, contacted, scheduled, converted, lost) as columns or a filter,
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
  (`comm/softphones/{ComputerNum}`); the SIP user name and password stay on the workstation, protected with DPAPI as the database
  connection's secrets are (question 3).
- **Registers with UniFi Talk as a third-party SIP device.** UniFi Talk lets an administrator add a third-party device and gives its SIP
  server, port, user name and password; the softphone uses those. What a UniFi Talk plan allows (third-party devices, how many, codecs,
  encryption of the signalling and media) is checked on the office's own system before the package is built; Ubiquiti documents its own
  softphone (in its UniFi Identity app) and third-party desk phones, and a reseller documents third-party softphones, but no Ubiquiti page
  covers them (sources in section 10).
- **Calls:** click to call from a contact, a patient's phone number or the dialpad; answer, hold, transfer, mute, end; a headset or the
  computer's audio devices, chosen in its settings. Signalling over TLS and media over SRTP when the phone system offers them; G.711 at
  least.
- **Who is calling:** on an incoming call the program looks the number up (`comm/contacts/Match`) and shows the contact or patient, with a
  button to open the chart or contact card. A number it does not know shows as new; the API's inbox picks it up if it is missed.
- **The call log is the phone system's:** the API's adapter for the phone system records calls (`comm/calls`); the softphone additionally
  reports the calls it placed (`comm/placedcalls`), so a call started from a patient is tied to that patient. No call record is kept in the
  program's own tables.
- **Emergency calls:** a softphone on a computer has no fixed location. Multi-line phone systems must let a 911 call through without a
  prefix and give a dispatchable location (in the US, Kari's Law and RAY BAUM'S Act); how the office's UniFi Talk handles emergency calls
  from a third-party device is checked before the package, and the softphone either passes 911 to the phone system with the workstation's
  configured location or refuses it with "Use a desk phone for 911" (question 6).
- **The SIP library:** an open-source SIP stack with Windows audio, native 64-bit, built from source and compatible with the program's GPL v2
  or later (question 1). Candidates: **PJSIP** (pjsua2; GPL v2 or later, or commercial), **baresip** (BSD 3-clause). Not SIPSorcery: its
  licence adds a restriction on who may use it, which the GPL does not allow.

## 5. Texts

Sent and received through the API (`comm/texts`), threaded with calls on the timeline. Which provider carries them is the API's choice and
the office's (the API names none): UniFi Talk where it offers messaging, or another provider the office picks (question 7). Consent and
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
  credentials never written in plain text, a 911 dial handled as question 6 decides).
- Number matching and the incoming-call popup without a window (logic out of form code-behind).

## 8. Packages

After API-0 (the API connection) and API-1 (Front Desk Devices), in the API mode's order ([openpms-api-mode.md](openpms-api-mode.md),
section 8):

| Package | What | Needs |
|---|---|---|
| CRM-1 (API-3) | Contacts and leads, the timeline, notes, the follow-up inbox and its count, make patient and link patient, the patient's Communication view | API-0; the API's `comm` contacts, notes, inbox, timeline |
| CRM-2 | Texts: threads, send, opt-out and consent results | CRM-1; a text provider behind the API |
| CRM-3 | The softphone: settings, registration with UniFi Talk, calls, who is calling, placed calls reported, emergency calls as decided | CRM-1; the SIP library (question 1); the office's UniFi Talk checked (section 4) |

Each gets its design section before code, a how-to guide with screenshots, and its tests.

## 9. Questions for the owner

1. **The SIP library** for the softphone: PJSIP (GPL v2 or later; mature, widely used) or baresip (BSD 3-clause; smaller)? Recommended:
   PJSIP, built from source in `third-party/` like PDFsharp.
2. **Where the CRM lives:** a new module in the module bar (beside Appointments, Family, Account...), or a window opened from the main
   toolbar?
3. **Softphone credentials:** one SIP device per workstation (the credentials protected for the computer, any user who signs in uses that
   phone), or per person (each user enters their own extension's credentials, protected for their Windows account)?
4. **Incoming calls:** shown on every workstation whose softphone is on, or only on those whose line or extension is called?
5. **Call recordings:** if the phone system records calls, who tells callers (an announcement in the phone system), and is listening
   limited to Listen to Call Recordings as the API does (recommended)?
6. **911 from the softphone:** pass it to the phone system with each workstation's configured location, or refuse it and point to a desk
   phone (recommended until the office's system is checked)?
7. **Texts:** through UniFi Talk if it offers messaging on the office's plan, or another provider?

## 10. Sources

- The OpenPMS API: [proposal](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API/blob/main/docs/proposal.md) (4.2
  Communication), `openapi/comm.yaml`.
- Ubiquiti: [Using the UniFi Talk Softphone](https://help.ui.com/hc/en-us/articles/27791888654871-Using-the-UniFi-Talk-Softphone) (its own
  softphone, in the UniFi Identity app).
- A reseller's test of third-party softphones with UniFi Talk ("Add Third-Party Device", SIP host, port, user name and password):
  [UniFi Talk: testing third party softphone apps](https://blog.linitx.com/?p=6750).
- SIP libraries: [PJSIP](https://www.pjsip.org/), [baresip](https://github.com/baresip/baresip),
  [SIPSorcery on NuGet](https://www.nuget.org/packages/SIPSorcery) (its licence's added restriction).
