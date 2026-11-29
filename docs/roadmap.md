# Roadmap

Planned work, as agreed with the owner. Each item is scoped with the owner and starts with a design document in
[specs/](specs/) before any code (CLAUDE.md, "Design before code"). The owner's decisions are in
[decisions/owner-questions.md](decisions/owner-questions.md).

Status on 2026-11-28.

## Planned

Not scheduled yet; the owner sets the order.

### CRM: leads, calls and texts

Owner, 2026-11-26: "Add CRM functionality with lead tracking and in program VOIP calls (integrating with Unifi Talk) and text".

- **Built on the OpenPMS API** (owner, 2026-11-28: "Same thing: the CRM module uses the communication API; update the OpenPMS roadmap";
  "OpenPMS has native softphone with local config to toggle. communication API is for call log, texting, etc"). The call log, texts,
  voicemail, leads and notes come from the API's communication part ("The OpenPMS API" below; specification in
  [OpenPMS-Dental-API](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API)), not from tables of the program's own. Calls are placed and answered by a **native softphone in the
  program**, turned on per workstation in its local settings, with its credentials kept in the workstation's key store like the
  database certificates.
- **Lead tracking.** Prospective patients before they have a chart: source (referral, web, phone, campaign), status through a pipeline
  (new, contacted, scheduled, converted, lost), follow-up tasks and reminders, notes and the history of every contact. A lead becomes a
  patient without typing the data again, and keeps its history. Reports on lead sources and conversion.
- **Calls from the program.** Click to call a patient or lead, see who is calling (the caller's chart or lead on an incoming call), and
  log each call as a communication item, through UniFi Talk. The design first settles what UniFi Talk's published interfaces allow (call
  control, call events, call records) and where they run (the console on the practice's network, the workstation).
- **Texts.** Send and receive texts with patients and leads from the program, threaded with the calls, through UniFi Talk where it
  supports messaging or another provider the office chooses.
- **Rules that apply.** Off until the office turns it on; the program talks to the office's own phone system or provider with the office's
  own account, never through Open Dental's servers; consent and opt-out for texts are recorded; the data is held by the API's
  communication part.
- Design: a new spec in `specs/` (data model, the UniFi Talk interface, consent, the windows), then packages.

### Scribing with a local speech-to-text model

Owner, 2026-11-26: "add some scribing features with OSS voice-to-text local model".

- **Dictation and visit notes.** Speech to text for clinical notes, procedure notes and the perio chart, with the transcript reviewed and
  edited before it is saved; nothing is filed without the user's OK.
- **Local only.** An open-source speech-to-text model running on the workstation (candidates for the design: Whisper models through
  whisper.cpp, both MIT-licensed), so no audio or text leaves the computer. Audio is not kept after the transcript is saved unless the
  office chooses to keep it.
- **To settle in the design:** the model and its size against workstation hardware (CPU and GPU), dental vocabulary (tooth numbers,
  surfaces, CDT terms), the microphone and push-to-talk, how it relates to the existing voice perio charting, recording consent, and how
  the model files are shipped with their licences.
- Design: a new spec in `specs/`, then packages.

### The OpenPMS API (replaces the Rust Middle Tier plan)

Owner, 2026-11-28: "our plan today will replace the prior The Middle Tier plan." The server component the program will talk to is the
OpenPMS API: an HTTP API (REST and JSON, described in OpenAPI 3.1, shape-compatible with Open Dental's published API) whose specification
is published in the [OpenPMS-Dental-API](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API) repository, starting with its
[proposal](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API/blob/main/docs/proposal.md). It replaces the plan of
2026-11-26 for a Rust Middle Tier carrying the Middle Tier's messages: that protocol calls any business method by name, sends the user's
password in every request and checks no permissions on the server, so it is neither extended nor written again.

- **An "API" mode in the program**, next to the direct and Middle Tier modes. At the point every business method already passes through,
  a method whose endpoint the server lists in its capabilities goes to the API; every other method runs against the database as today.
  The methods that write a table move together, so each table has one writer at a time.
- **The end state:** workstations hold a certificate instead of database credentials, and only the API connects to the database.
- **Workflow alerts in the program** (owner, 2026-11-28: "have UI in openPMS to show workflow failed. so staff
  know"): a view of the API's open workflow alerts (a reminder job failing, a payer site an adapter can no
  longer use, a reply that failed checks), shown as they are raised, which staff acknowledge.
- **The API's permissions** (owner, 2026-11-29: "Add fork-only permissions for each (contacts, recordings, workflow setup, analytics
  drill-down)"): Communication Contacts, Notes and Inbox, Listen to Call Recordings, Workflow Setup and Analytics Drill Down
  in the program's security tree, granted per user group, and fork step 2026112801 granting the first, third and fourth to the
  groups holding the permissions that stood in for them ([specs/openpms-api-permissions.md](specs/openpms-api-permissions.md)).
  **Status:** package API-PERMS is written and on `main` ([port-notes/API-PERMS.md](port-notes/API-PERMS.md)), not yet built or
  run through the suites on Windows; `new-database.sql` is regenerated after that. It moves to "Done in the next version" once
  the gate passes.
- The Middle Tier server (`OpenPmsDentalServer`) stays ported to .NET 10 and left out of the release.
- Design: a new spec in `specs/` for the program's API mode, then packages.

### Open Dental 26.3

When Open Dental marks it stable: `main` moves to its schema and its features are re-implemented from its public documents, as 24.4 to
26.2 were ([specs/features-26.2.md](specs/features-26.2.md)).

### Smaller items

- **Remove the security log's hash** (owner, 2026-11-28: the OpenPMS API writes security-log entries without it, and the program
  is to remove it too). Each `securitylog` entry has a row in `securityloghash` (SHA-256 over the entry's permission, user, time, text,
  patient and previous time, with no key, so anyone who can write SQL can recompute it), and the Audit Trail shows an entry without a
  matching row in red. It is the security log's counterpart of the row hashes removed in 0.1.1, and as weak; the audit trail's real
  protection is that programs other than the program's own administration may only add entries. To remove: the program stops writing
  `securityloghash` rows and the Audit Trail stops colouring entries; the table stays, with its rows, so the schema still matches Open
  Dental's (as the `SecurityHash` columns did in [specs/remove-tamper-detection.md](specs/remove-tamper-detection.md)). Until then, entries
  written by the OpenPMS API show in red. A design first, as every package.
- **A setting "each active patient has a different e-mail address"** (owner, 2026-11-25; **deferred**, owner, 2026-11-26). Off by
  default; when on, checked before saving, with a clear message, wherever a patient's e-mail or status changes. It must be coordinated with
  the patient portal that uses `patient._portal_active_email`, and will likely move that column out of Open Dental's tables. The design and
  its review's findings: [specs/unique-patient-email.md](specs/unique-patient-email.md). Until then adoption keeps such a column and key,
  and a duplicate shows MariaDB's error ([ADOPT-PORTAL-EMAIL](port-notes/ADOPT-PORTAL-EMAIL.md)).
- **A sensor's driver settings saved per device in the database** (owner, 2026-11-24). Today Capture settings keeps them in each computer's
  capture.ini, so a USB sensor moved between computers needs the same `Source.*` values on each one. Stored with the imaging device, every
  computer would use them after one save; only the driver install, the calibration files and the hardware binding stay per computer.
  Needs moving the values already saved in capture.ini and keeping the gated-settings check and its log working across computers.
  Designed and reviewed, not built yet: [specs/sensor-settings-per-device.md](specs/sensor-settings-per-device.md).
- **Compressed DICOM decoders**, only if such files turn up: JPEG Extended and Lossless, JPEG 2000 and JPEG-LS, through a thin layer over
  libjpeg-turbo, OpenJPEG and CharLS, plugged into the in-house reader's decoder hook. Today the reader opens uncompressed DICOM, RLE and
  JPEG Baseline, and names the format of any other compressed file
  ([reports/2026-11-02-dicom-codecs-research.md](reports/2026-11-02-dicom-codecs-research.md)).
- **The next release**, when the owner asks for one ([develop/release-process.md](develop/release-process.md)).

## Done in the next version

Built after 0.1.1 (tagged on 2026-11-26); the release notes collect them in [release-notes/next.md](release-notes/next.md). Nothing yet.

## Released in 0.1.1

Released on 2026-11-26; what each one changes is in [release-notes/v0.1.1.md](release-notes/v0.1.1.md).

- **Adoption**: Open Dental databases whose version labels differ from their schema version (25.3.47.0 / 25.3.54.0 with the 25.3.48
  schema) ([ADOPT-LABELS](port-notes/ADOPT-LABELS.md)); Open Dental 26.2 databases, checked against the published 26.2 schema
  ([ADOPT-262](port-notes/ADOPT-262.md)); a patient portal's unique e-mail column kept as it is
  ([ADOPT-PORTAL-EMAIL](port-notes/ADOPT-PORTAL-EMAIL.md)); `claimpayment`'s table checksum change
  ([ADOPT-CLAIMPAYMENT-CHECKSUM](port-notes/ADOPT-CLAIMPAYMENT-CHECKSUM.md)); the runbook brought up to date with the code
  ([RUNBOOK-R4](port-notes/RUNBOOK-R4.md)).
- **Visuals in their own windows**: the camera, the X-ray preview and the graphical perio chart open in ordinary windows
  ([specs/visuals-in-own-windows.md](specs/visuals-in-own-windows.md)).
- **Camera and sensor settings**: every driver setting shown readably, flexible camera buttons, light and brightness
  ([IMG-SRCSET](port-notes/IMG-SRCSET.md), [FB-1](port-notes/FB-1.md)).
- **Feedback fixes** (FB-1): hover flicker, the tooltip crash, crash reports.
- **The new database file**: no third-party copyrighted content, and program link passwords start blank
  ([INITSQL-COPYRIGHT](port-notes/INITSQL-COPYRIGHT.md)).
- **Tamper detection removed**: the program neither computes nor checks the `SecurityHash` columns (kept, with their values); no warning
  triangles, no Security Hashes tool, no rehash after adoption ([specs/remove-tamper-detection.md](specs/remove-tamper-detection.md),
  [NOHASH](port-notes/NOHASH.md)).
- **Documentation**: how-to guides with screenshots, the docs arranged by reader, the link check, the standing rules in CLAUDE.md, and the
  Open Dental 26.2 design documents ([specs/features-26.2.md](specs/features-26.2.md),
  [specs/schema-changes-26.1-to-26.2.md](specs/schema-changes-26.1-to-26.2.md)) ([DOCS-HOWTO](port-notes/DOCS-HOWTO.md)).

## Released in 0.1

Released on 2026-11-25; what each one changes is in [release-notes/v0.1.md](release-notes/v0.1.md).

1. **.NET 10, 64-bit and self-contained**: the program, its libraries, tools and services on `net10.0-windows` x64 with their own runtime,
   the 32-bit helper on its own x86 runtime, the Middle Tier as an ASP.NET Core server, the 64-bit setup and self-update
   ([specs/net10-plan.md](specs/net10-plan.md), [specs/native64-survey.md](specs/native64-survey.md)). The 32-bit-only vendor components
   (QuickBooks Desktop, Schick CDR, Topaz, Guru) work through 32-bit helpers.
2. **The tooth chart on WPF 3D** with Helix Toolkit, replacing the DirectX 9 and OpenGL engines, with free text, orthodontic hardware, the
   extraction graphic and TextBelow ([specs/wpf-tooth-chart-plan.md](specs/wpf-tooth-chart-plan.md)).
3. **EHR rebuilt as open code**, on the 2027 quality measures ([specs/ehr-rebuild-plan.md](specs/ehr-rebuild-plan.md),
   [specs/ehr-2027-measures-plan.md](specs/ehr-2027-measures-plan.md)).
4. **The UI refresh**: tokens, the window frame, Fluent icons, Segoe UI 9 pt, every window on one layout grid, final review approved on
   2026-11-24 ([specs/ui-refresh-plan.md](specs/ui-refresh-plan.md), [release-notes/ui-refresh.md](release-notes/ui-refresh.md)).
5. **Native intraoral capture**, with the sensor driver's twain-contract 1.3 and 1.4
   ([specs/imaging-capture-design.md](specs/imaging-capture-design.md)).
6. **Open Dental 26.2 features** on its 26.2.0 schema: appointments, billing and statements, claims and insurance, the Perio Chart, tools,
   reports, eForms and recalls, program links, and Glidewell lab cases without a connection to Glidewell yet
   ([specs/features-26.2.md](specs/features-26.2.md)), with Open Dental 25.3's settings read under their own names and its eight options.
7. **Library updates (security)** and client-side database security: SSH.NET, MailKit/MimeKit 4, Newtonsoft.Json 13, MSAL and the Google
   APIs, remembered SSH host keys, and encrypted database connections with the program's own account.
8. **Library updates (maintenance)**: WebView2 in place of Internet Explorer, WeCantSpell.Hunspell, PDFsharp/MigraDoc 6.5 built from
   source, and the in-house DICOM reader in place of fo-dicom.
9. **Routine maintenance** and **inventory tracking** ([specs/routine-maintenance.md](specs/routine-maintenance.md),
   [specs/inventory-tracking.md](specs/inventory-tracking.md)).
10. **Storage rename**: `OpenPmsDentalCloud` became `OpenPmsDentalStorage`.
11. **Fixes from the owner's answers of 2026-11-07**: a declined PayConnect 2 charge is a decline, an edited X-ray attached to a claim is
    saved, the Insurance History step leaves the frequency code groups unchanged, the DentX, Dexis Integrator and Vipersoft links work
    without NDde.dll, capture is on for new installs, and the backup to another server works.
