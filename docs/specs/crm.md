# CRM: leads, calls and texts in the program

Owner decisions ([owner-questions.md](../decisions/owner-questions.md); [roadmap.md](../roadmap.md), "CRM: leads, calls and texts"):
2026-11-26: "Add CRM functionality with lead tracking and in program VOIP calls (integrating with Unifi Talk) and text"; 2026-11-28: "Same
thing: the CRM module uses the communication API", and "OpenPMS has native softphone with local config to toggle. communication API is for
call log, texting, etc". 2026-11-29: features built on the OpenPMS API come first ([openpms-api-mode.md](openpms-api-mode.md), section 1).

> **Status (2026-11-29): designed; the owner answered its seven questions the same day (section 9).** Packages in section 8; CRM-1's
> design is section 11.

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
| CRM-1 (API-3) | Contacts and leads, the timeline, notes, the follow-up inbox and its count, make patient and link patient, the patient's Communication view; calls and voicemail as read views (design: section 11) | API-0; the API's `comm` contacts, notes, inbox, timeline |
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

## 11. CRM-1: the CRM module, contacts, the timeline and the inbox

Package CRM-1 (API-3 in [the API mode's packages](openpms-api-mode.md), section 8), on API-0's connection (its sections 3.2, 3.3, 3.5 and
3.11). The port note, `docs/port-notes/CRM-1.md`, comes with the code. Not here: texts (CRM-2), the softphone, who is calling and placed calls (CRM-3a, CRM-3b),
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
session refused), the module stays absent and the check is repeated at every refresh (11.5), so it appears when the API is back; a
permission or capability answer is final until the next sign-in. Log off and user switch remove the module and stop the refresh; a user
on the CRM module at log off returns to the module the next user's start-up rules choose (`Security.GetModule`). The decision is a pure
function (`CrmAvailability.Decide`: address, permission, capabilities or the error, to `Off`, `NoPermission`, `NotServed`,
`Unavailable` or `Available`), tested without a window.

**Operations outside the core set** each hide their own control when the server does not list them: add contact (`createCommContact`),
classify, merge, patient matches, link, unlink and create patient, note revisions, calls and the recording, voicemail and its audio, put
in inbox, handled, not a fit, reopen, and the status banner (`getCommStatus`).

### 11.2 The windows

All are ordinary windows (CLAUDE.md, "Native UI"): the contact window and the patient's Communication window can be minimised, maximised
and resized, and several stay open beside the program; the small dialogs are modal with OK and Cancel. Fonts and colours from `UiTheme`,
the layout grid's numbers (8 px padding, labels 6 px before their fields, fields 23 px on a 27 px pitch, dialog buttons bottom right 8 px
apart). Texts say "Open PMS" or "OpenPMS API". All are WPF (`WpfControlsOD`, as Setup > OpenPMS API); the module's WinForms host is one
`ElementHost`, as the Imaging module's toolbar is.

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
    `handleCommInboxContact` with the row's open items and the time they were read as `SeenAt`), **Not a fit...** (a lost reason and an
    optional note: `markCommContactNotAFit`), and in the Closed view **Reopen** (the selected row's item closed most recently:
    `reopenCommInboxItem`). Its count is the toolbar's badge.
  - **Calls** (read only): **Direction**, **From** and **To** dates; columns Started, Direction, Number, Contact, Outcome, Duration,
    Answered by, Recording. **Play** and **Stop** for a call with a recording, shown only with Listen to Call Recordings (11.4).
  - **Voicemail** (read only): columns Left, Number, Contact, Mailbox, Duration, Heard, Transcript; **Play** and **Stop** (no permission:
    owner, 2026-11-28).
- **Add contact** (modal): number (required), first and last name; `createCommContact` returns the number's contact if it already has one,
  which then opens.
- **The contact window** (`FrmCrmContact`, one per contact): the card on the left, the timeline on the right.
  - The card: name, preferred name, phone and other phones, email, birth date, gender, address, city, state, ZIP, how they heard of the
    practice; stage, category and prospect status (and lost reason), the linked patient and how it was linked, opted out of texts, open
    inbox reasons; **Assigned to** and **Follow-up** (date and time in the practice's time zone, 11.6, or none). **Save** sends only what
    changed (`updateCommContact` with the `ETag` read when the window opened); a field emptied is sent as `null`, which clears it. The
    API's rules are checked before sending (names 100 characters, an email with one `@` and a dotted domain, a birth date from 1900 to
    today, a two-letter state, a 5-digit or ZIP+4 code, the follow-up from now to two years ahead), the API checks them again.
  - **Stage** and **Sort as** (`classifyCommContact`; Lost asks for the reason; **Correction** marks a mistaken sort). **Merge...** picks
    another contact by search (a small window with the Contacts tab's search) and merges it into this one after a confirmation
    (`mergeCommContacts`, `If-Match` of this contact).
  - **Make patient** and **Link to patient** (11.3); **Unlink** for a linked contact; **Open chart** goes to the linked patient in the
    program (the main window's patient, Family module).
  - **Call** is there and disabled, with the tool tip "Calling comes with the softphone." The seam: the window takes an optional action
    that dials a number; CRM-3c passes it and the button turns on. Nothing else of calling is in CRM-1.
  - **Add note** (`createCommNote`, with **Also put in the inbox** for a general note: `PutInInbox`); **Edit note** for a note of the
    user's own or with Commlog Edit, which reads the note alone first (`getCommNote`, its `ETag`) and saves with `If-Match`
    (`updateCommNote`); **History** lists its earlier versions (`listCommNoteRevisions`); notes are never deleted. **Put in inbox...**
    (`putCommContactInInbox`, a note required).
  - The timeline (`listCommContactTimeline`, newest first, 100 at a time, **More** pages back with `Before`): When, What (Call, Placed call,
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
  while the CRM is available and a patient is selected. It lists the contacts linked to the patient (`listCommContacts` with `PatNum`)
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
otherwise, the operation's `x-permission` and problem details as for JSON calls). WAV (PCM, mu-law, A-law, ADPCM, GSM: what Windows'
audio codecs decode) plays through Windows' `PlaySound` from memory; MP3 is wrapped as a WAVE of format MPEG Layer-3 (frame headers read
and checked, a bounded scan) and played the same way through Windows' MP3 decoder; anything else, or a file Windows cannot play, gives "Open
PMS cannot play this recording (its format is ...)." Play, Stop, one recording at a time. `getCommCallRecording` needs Listen to Call
Recordings: without it the Recording column says whether one exists and Play is not shown; the API checks again (`403`).

### 11.5 Refresh: polling, its interval a setting

API-0 has no event stream (`GET /api/v1/events` is designed for later, the API mode 3.6), so CRM-1 polls:

- **The inbox count** (`countCommInbox`) for the toolbar's **Inbox** badge (the number of contacts; nothing shown at 0), on a background
  thread every interval while the CRM is available. When the count or `NewestItemNum` changes and the module shows the Inbox tab, the tab's
  first page is read again (keeping the selection). The status banner is read at the same time (`getCommStatus`).
- **An open contact window** reads its timeline's first page again every interval while it is the active window and no note is being
  edited; a new entry is added at the top without moving what the user scrolled to.
- **The interval is a setting** (CLAUDE.md, "Behaviour values are settings, edited in Open PMS"): the program owns it (the API serves no
  setting for it), so it is a fork-owned preference row, `ForkCrmRefreshSeconds` (`PrefC.GetRawOrDefault` and `PrefC.UpsertRaw`, as the
  fork's other preference rows; no migration: a missing row reads as the default), **60 seconds** by default, 15 to 3600, edited in
  Setup > CRM. A change signals the preferences cache and takes effect at each workstation's next refresh.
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
  `Idempotency-Key` on every create and action (the transport adds and keeps it for its one retry). `If-Match` on every update, merge,
  link and unlink, from `ApiConnection.ETags` by resource path (`/comm/contacts/{ContactNum}`, `/comm/notes/{NoteNum}`), remembered from
  each single-object answer and forgotten for a merged-away contact; an update whose `ETag` was never read reads the object first and
  then sends nothing, telling the user to open it again. A list never supplies an `ETag` (3.3): the contact window reads the contact alone
  when it opens.
- **Clearing a field:** the shared JSON options leave out `null`s, and `updateCommContact` takes `null` as "clear". `CommContactUpdate`
  gets a hand-written partial declaration (beside the generated file, which is not edited) with the set of fields to send as `null` and a
  converter that writes exactly the fields set plus those, by their specification names.
- **Problem details to messages:** API-0's mapping (`403` "Not authorized for" the operation's permission, `409` and `422` the problem's
  title, the request ID kept) plus the CRM's words: `412` "This contact (note) was changed on another computer. Close it and open it again
  to see the change."; `409` `duplicates_changed` and `changed_since_read` (Handled: "Something new arrived for this contact after you
  opened it. Look at it again before marking it handled."). A `404` for a merged-away contact closes its window with "This contact was
  merged into another one." The API down: "The OpenPMS API at <address> is not answering; the CRM cannot be used until it is back."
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

### 11.8 What the API's specification lacks for these windows

For the API's session (the windows above work without them):

- The pipeline: section 3 and the roadmap name new, contacted, scheduled, converted and lost; the API's stages are New, Lead, NewPatient,
  ExistingPatient, Lost, Spam and Business, with no "contacted" or "scheduled". CRM-1 shows the API's stages.
- The source: section 3 names referral, web, phone and campaign; the API has a free-text `ReferralSource` and `CreatedFrom` (Call, Text,
  Staff, Import), and `listCommContacts` cannot filter or sort by source. CRM-1 shows them and does not filter by source.
- No event stream yet for the program (API-0); CRM-1 polls (11.5).
- `updateCommNote`'s `x-permission` lists `CommContacts` and `CommlogEdit` while its text needs Commlog Edit only for another user's note.
- The list answers carry no `ETag`s, so the contact window reads the contact alone before an update (as 3.3 expects).
