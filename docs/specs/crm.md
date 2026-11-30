# CRM: leads, calls and texts in the program

Owner decisions ([owner-questions.md](../decisions/owner-questions.md); [roadmap.md](../roadmap.md), "CRM: leads, calls and texts"):
2026-11-26: "Add CRM functionality with lead tracking and in program VOIP calls (integrating with Unifi Talk) and text"; 2026-11-28: "Same
thing: the CRM module uses the communication API", and "OpenPMS has native softphone with local config to toggle. communication API is for
call log, texting, etc". 2026-11-29: features built on the OpenPMS API come first ([openpms-api-mode.md](openpms-api-mode.md), section 1).

> **Status (2026-11-29): designed; the owner answered its seven questions the same day (section 9).** Packages in section 8. CRM-1 (the
> CRM module) is built: its design is section 11, its port note [CRM-1](../port-notes/CRM-1.md).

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
apart). Texts say "Open PMS" or "OpenPMS API". All are WPF (`WpfControlsOD`, as Setup > OpenPMS API); the module's WinForms host is one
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
