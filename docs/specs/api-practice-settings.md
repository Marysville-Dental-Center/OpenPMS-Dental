# Practice settings kept by the OpenPMS API: forms, online scheduling, patient self-service (API-SET)

Status (2026-12-08): design, decided by the owner (section 7), the homes revised the same day under the rule that the program is designed
as a whole (section 4; [ui-organization.md](ui-organization.md) U12); packages API-SET-1 to API-SET-3, all three built ([API-SET-1](../port-notes/API-SET-1.md), [API-SET-2](../port-notes/API-SET-2.md), [API-SET-3](../port-notes/API-SET-3.md)). It details
[openpms-api-mode.md](openpms-api-mode.md) section 3.10 (the owner, 2026-11-29: "The 8 PM–8 AM setting should be extracted as settings in
openPMS. Apply this type of extraction in the future too.") against the specification the program is pinned to (OpenPMS-Dental-API
`51454e3`), and applies the UI rules of 2026-12-02 ([ui-organization.md](ui-organization.md)), which came after section 3.10. The owner's
answers of 2026-12-07 are in section 7 and in [the decision record](../decisions/owner-questions.md).

## 1. What and why

The OpenPMS API serves the practice's other front ends: the patients' app and website, the shared front-desk devices, online booking. How
they behave is kept by the API. Today nothing in Open PMS edits it, so a practice runs on the API's defaults. API-SET gives staff a place in
Open PMS to change what is theirs to decide. The program never copies these values into its own preferences: it reads them from the API and
saves them back (section 3.10; one writer per table).

Three parts of the API have settings without a window of their own (the workflow's are in the Workflow window, the shared devices' in Front
Desk Devices, the communication part's in Setup > CRM):

| Part | Operations in the specification today | Shape |
|---|---|---|
| **Forms** | `getFormsSettings`, `updateFormsSettings` | one settings object |
| | `listFormsRules`, `getFormsRule`, `createFormsRule`, `updateFormsRule`, `deleteFormsRule` | a list of due rules |
| **Online scheduling** | `listSchedulingRules`, `getSchedulingRule`, `createSchedulingRule`, `updateSchedulingRule`, `deleteSchedulingRule` | a list of booking rule sets |
| **Patient self-service** | `getPatientMeSettings`, `updatePatientMeSettings` | one settings object |

The API serves all of them (OpenPMS-Dental-API-Service `d0257ef`), each save with `If-Match` and `412` on a stale `ETag`. Not in API-SET:
the practice's closed dates (`/scheduling/closures`, schedule work, a later package beside the schedule) and the open hours
(`/scheduling/hours`, read-only, derived by the API).

## 2. Settings, constants, and what Open PMS already knows

The owner asked, for every value, whether it needs to be a setting at all (2026-12-07). A value is one of three kinds:

- **A setting**: practice policy that differs between practices and that staff may want to change (the rule of 2026-11-29: "a value that
  shapes how the practice runs ... limits staff may want to change"). Edited in Open PMS.
- **Derived**: Open PMS already records it in its own setup, so the API reads it from there and nobody sets it twice (one authoritative
  home for each kind of data).
- **A constant**: a technical value no practice decides (retry timing, abuse limits, token lifetimes). The API keeps it, named and
  documented, with today's value.

### 2.1 Forms

| Value | Kind | Where it comes from |
|---|---|---|
| Minor age (18) | **setting** | the age of majority differs by jurisdiction (18, 19 or 21) |
| A guardian may sign remotely | **setting** | practice policy |
| Forms never offered to patients | **derived** | a form is offered to patients only when a due rule makes it due (section 3.2); no list to keep |
| Languages forms are offered in | **derived** | Open Dental's "Languages used by patients" (Setup > Miscellaneous) |
| Image category for signed form PDFs, and for the health history's PDFs | **derived** | the image category flagged **(U) Autosave Sheet Forms** (Setup > Definitions > Image Categories) |
| Image category for signed treatment plans | **derived** | the category flagged **(R) Treatment Plans** |
| Image categories for insurance cards and for photo IDs | **setting** | Open Dental has no flag for them |
| Consent fields filled with the planned teeth and surfaces | **constant** | a naming rule for form authors (`consent##_tooth`, `consent##_surfaces`), documented in the eForms how-to |
| PDF retry (every 15 minutes, 12 tries); unsigned draft kept 24 hours | **constant** | technical |

So Forms keeps four settings (minor age, remote signing, the two image categories) and its due rules.

### 2.2 Patient App

| Value | Kind |
|---|---|
| Where a low feedback rating's task goes (task list, priority) | **setting** |
| What counts as a positive rating (4 of 5) | **setting** |
| Where registration, new-patient and insurance tasks go, and their priorities | **setting** |
| How long a discount plan request stands (365 days) | **setting** |
| The dental anxiety answer from which it is charted (Tense) | **setting** (clinical policy) |
| Problems listed as dental conditions | **setting** (the practice's own problem list) |
| Placeholder carrier for a payer that matches none | **constant**: the API makes one when it first needs it |
| Limits on sign-ups from apps without an account (5 values), how long an app may read a sign-up back (7 days) | **constant** |

### 2.3 Online scheduling

A booking rule set is the practice's policy almost whole (section 3.2). Its technical values become constants: the most preferred times in a
request (3), how long a link in a message lasts (21 days) and how long a confirmation stays valid (3 days).

### 2.4 The other parts (the catalog for every part, the owner, 2026-12-07)

The owner chose to move every part's settings to the catalog now, so the five other settings objects are sorted the same way. Each keeps the
permission that changes it today and its place in the program.

| Part (where the program edits it) | Settings | Constants |
|---|---|---|
| **Communication** (Setup > CRM; permission Setup) | the inbox's amber and red waits (15 and 60 minutes); the users communication never names as staff; the lead sources | how far back closed items list (4 days); how often texts are read when notifications are relayed |
| **Front desk devices** (Front Desk Devices; Security Admin) | idle timeouts: staff (20 min), patient self check-in (5 min), chairside (15 min), employee (3 min); end an employee's session after a punch; revoke a device unused for (30 days); a health history is stale after (365 days); the user devices write as | the session maxima (staff 10 h, patient 1 h, employee 6 min); lockout (5 failures in 1 h, 15 min); the practice-wide PIN failure cap and alert (300, 20); the enrolment code's lifetime (10 min); the schedule days a device may read (31); the handoff window (1 day before, 7 after); new PINs per person per hour (5) |
| **Workflow** (the Workflow window's Settings; Workflow Setup) | an unacknowledged alert's task: delay (1 h), task list, priority; the user alert tasks are filed under | - |
| **Speech** (Setup > Chart > Dictation, tab Practice; Security Admin) | drafts by the language model on or off; the model; ambient recording on or off, its appointment types, consent text, announcement, resume line, longest recording (60 min); how long jobs are kept (7 days) | the effort per kind of draft; a claim's lease (15 min) and the claims that may lapse (3); how long a live phrase waits (5 s) |
| **Maintenance** (routine maintenance's work days; Maintenance Setup) | the weekdays maintenance falls on past the schedule (Monday to Friday) | - |

Two values are records rather than values and get their own typed lists (section 3): the speech review assistants (which users may review
which providers' jobs) and the lead sources (an ordered list the CRM offers; it stays a list of text in the catalog, as today).

## 3. The settings catalog (the owner, 2026-12-07: "We might add more in the future. Think about a design that's more extensible.")

Today each API part has its own settings object in the specification (`FormsSettings`, `PatientMeSettings`, `CommSettings`,
`FrontdeskSettings`, `WorkflowSettings`, `SpeechSettings`, `MaintWorkDaySettings`), and the program draws each from a field table generated
at build time. A new value means a specification change, an API release and a program release, and moving a value between setting and
constant means all three again. The catalog makes both a change to one entry in the API:

- **Every behaviour value is a named entry** in the API's catalog: a key (`Forms.MinorAge`), its part and group, label and description
  (written for staff), type (integer, boolean, duration, text, list of text, choice, or a **reference** to one of the practice's records),
  unit, limits, default, the permission that changes it, and its **kind**: `Setting`, `Derived` (with where it is read from) or `Constant`.
- **The API serves** `getSettingsCatalog` (`GET /settings/catalog`, by part), `getSettingValues` (`GET /settings/values?Part=`, the values,
  with an `ETag`) and `updateSettingValues` (`PUT /settings/values?Part=`, only the keys changed, with `If-Match`; a `Constant` or `Derived`
  key is refused with `422`), in the specification since OpenPMS-Dental-API 6a46375; the entries, one by one, are in the API's
  implementation design (OpenPMS-Dental-API-Service `docs/settings-catalog.md`). The API's own
  code reads its values through the catalog, so a constant is the same entry with no stored value.
- **Open PMS draws each section from the catalog when it opens**, not from a table compiled in: groups in order, one row per `Setting`
  entry, a picker for each reference kind it knows (task lists, task priorities, image categories, carriers, eForm definitions, problem
  definitions, appointment types, operatories, providers, clinics), read-only for a kind it does not know yet. `Derived` entries show where
  they come from, with the value they have now ("Treatment plans are filed in the image category flagged (R): X-Rays"), so staff know where to
  change it. `Constant` entries are not shown.
- **What changes cost then:** a new setting is a catalog entry in the API and appears in its section with no program release (unless it
  needs a picker kind the program does not have yet). A constant becomes a setting, or a setting becomes a constant, by changing its kind in
  the catalog. The specification describes the catalog's shape once, not each value.
- **Rules stay typed.** Forms due rules and booking rule sets are lists of records the practice keeps, with their own operations; they are
  data, not values, and keep their schemas.
- **Every part moves now** (the owner, 2026-12-07: "Catalog for every part now"). API-SET-1 stops using the seven settings objects and their
  operations, which the specification marks deprecated (it keeps them, since `v1` changes only by addition) (`getFormsSettings`, `updateFormsSettings`, `getPatientMeSettings`, `updatePatientMeSettings`, `getCommSettings`,
  `updateCommSettings`, `getFrontdeskSettings`, `updateFrontdeskSettings`, `getWorkflowSettings`, `updateWorkflowSettings`,
  `getSpeechSettings`, `updateSpeechSettings`, `getMaintWorkDaySettings`, `updateMaintWorkDaySettings`). The program's settings screens that
  exist (Setup > CRM, Front Desk Devices, the Workflow window's Settings, maintenance's work days) draw from the catalog instead of
  `ApiSettingsEditor`'s compiled table; their look stays as approved, with the constants gone. The speech review assistants become a typed
  list (`listSpeechReviewAssistants`, `setSpeechReviewAssistants`).
- **Types** the catalog needs for these parts: integer, boolean, duration, text, list of text, choice, weekdays, a reference to one record,
  and a list of references.

### 3.1 A setting that is a colour (decided on 2026-12-31)

An entry of the type `Text` may say what its text is, in the optional member `TextFormat`. `Color` means a colour written `#rrggbb`. Any other
value, or none, is plain text as before, so a format that the program does not know yet never stops a setting from being changed.

- **The value** is `#` and six hexadecimal digits, typed in upper or lower case and sent in lower case. Typing the colour that is stored in
  another case is no change. It may be empty only where the entry is nullable (`null` is sent). A stored value that is not a colour is shown as its text, and
  may be corrected; it stays as it is while nobody changes it.
- **The list of a section** (Setup > CRM, Front Desk Devices, eForms, Dictation) has a narrow column with the colour before the value, only in
  a section that has such an entry.
- **Edit Setting and the Workflow window's form** show the same field (`SettingColorBox`): the code, which can be typed; the colour beside it,
  which follows the typing; and **Pick color...**, which opens the program's colour window (`FrmColorDialog`) with the colour there is, else the
  default's. The default is named in the hint, as for every entry.
- **The swatch's colour is the practice's data,** not a colour of the program's look: the tokens of `UiTheme` draw its frame and everything around it.
- **No preview of an e-mail.** The catalog does not say which entry colours an e-mail's head, line or link. A preview would tie the program to
  the entries' keys, which this section avoids.

### 3.2 A setting whose permission the user lacks

Each entry names the permission that changes it. Where the signed-in user lacks it, the list shows the setting in the secondary colour, and **Edit...**
opens Edit Setting to read only, with "Changing it needs the permission ..." under the description, as the Workflow window's form does. Before, it could be
edited, and Save then refused every change of the section. Save still checks, and the API decides.

An entry may also name the permission that reads it (`ReadPermission`). For a user who lacks it the API leaves the entry out of the catalog and its
value out of the values. The program checks it once more: it leaves such an entry out of the list and of the Workflow window's form, and never sends it. A value left out otherwise means that the entry has its
default; that rule holds only for what the user may read, or the default would stand there as if it were the practice's value.

### 3.3 Where the catalog is built

The catalog's shape goes into the specification repository (OpenPMS-Dental-API) from here, and a design for building it into the API's
implementation; that repository's session builds it (CLAUDE.md, 2026-12-04).

## 4. Where they go

| Part | Home | Why |
|---|---|---|
| Online scheduling | **Setup > Appointments > Online Scheduling**, after Appointment Types | configuration of one module's work (U2, 2.8); its rule sets name operatories, appointment types, providers and blockout types, set beside it |
| Forms | **Setup > Forms and Notes > eForms**, Open Dental's window, one place for patient forms: its list of forms (tab **Forms**, as today, with a **Due when** column), and tabs **Due Rules** and **Settings** | U12: editing a form and deciding when it is due are one job; the owner, 2026-12-07: "1 is good. You can keep the name as eforms" |
| Patient App | **Setup > Forms and Notes > eForms**, tab **Patient App** | what patients fill in on their own, beside the forms (owner, 2026-12-07: "Beside their work") |

Every entry is shown on a computer with an API address (U8); without one, Setup > Forms and Notes > eForms shows only its Forms tab, as Open Dental's window
does. A save without the permission says which one is missing. **Setup > OpenPMS API > Practice settings** is not used: it would have held
only the Patient App, and it is named after the technology (U7); the hidden window and its menu entry are removed in API-SET-1, and with
them Setup > OpenPMS API's last entry, so that submenu goes. API-SET-1 adds these homes to [ui-organization.md](ui-organization.md) section 4.

*Before (decided earlier on 2026-12-07, replaced the same day):* forms' due rules and settings in a new Setup > Patient Forms beside Open
Dental's unchanged eForms window, and the Patient App in Setup > OpenPMS API > Practice settings: three homes for one permission, and the
forms split over two windows.

### 4.1 Minors in the form

An Open Dental eForm is data: its fields (`eformfielddef`) are shown or hidden only by another field's answer (`ConditionalParent`,
`ConditionalValue`), and nothing in it knows who signs. The minor age is not part of a form; it is the practice's rule about the signer,
which the API applies to every form with a signature box. The owner decided on 2026-12-07 to join the two ("Link to the form"):

- **A built-in condition, "Patient is a minor"**, in the eForm designer's conditional logic: a field with it shows only when the patient is
  younger than the minor age (the Forms setting), on the date the form is filled. It is stored in the existing columns, `ConditionalParent`
  holding a reserved name no field label can have, so no schema change; Open Dental's own editor shows such a field as conditional.
- **"Used as" the signer's name or relationship**, on a text field: its answer is the `SignerName` or `SignerRelationship` of the
  signature, so the guardian answers once, in the form, and it is printed under the signature. Stored as the field's `ReportableName`
  (reserved names), as the consent fields use names.
- A form without such fields keeps the API's own prompt for the signer. In the office, the program's own fill window resolves the condition
  the same way.
- The specification describes both reserved names (forms part, OpenPMS-Dental-API e0a021f); the API resolves the condition when it serves
  a form for a patient and takes the signer from the marked fields (OpenPMS-Dental-API-Service's design `docs/forms-minors.md`, 213388b).
  Built with API-SET-2. The names:
  - `ConditionalParent` = **`{PatientIsMinor}`** (its `ConditionalValue` stored empty). The designer refuses `{PatientIsMinor}` as a
    field's label, so no field is its parent; the API serves such a field for a minor only, with no condition, and leaves it out for anyone
    else (never required, shown or stored for an adult).
  - `ReportableName` = **`SignerName`** or **`SignerRelationship`** on a text field (compared without regard to case), served with
    `UsedAs`; its answer is the signature's signer when the signing request leaves that one empty, and a value the request sends is
    kept. The designer's "Used as" sets the name; the program's fill window, once both are on a minor's form, does not ask again.

## 5. The rule lists (forms due rules, booking rule sets)

Each is a list (Add, Edit, Delete, and for due rules Up and Down for their order) and an edit window, built by hand: a rule's rows depend on
its kind, which a generic form cannot show well. The logic (rule to rows, rows to the JSON sent, the checks before sending) is in business
classes, testable without a window.

**Forms due rules** (Setup > Forms and Notes > eForms, Due Rules): the grid shows the form, when it is due (trigger and frequency), the ages, the clinic,
"required before the visit" and "staff present only". Editing a rule:

- **Form** (eForm definition) and **Clinic** (with clinics).
- **Due for:** Patient (each patient), Appointment (the appointment types, or every visit), Treatment (procedure code ranges, From and To),
  Discount plan (the plans or any; plans whose members are never asked; joined on or after a date, and the undated plans' cut-off). Only the
  rows of the chosen trigger are shown.
- **How often:** once, each visit, or every so many days.
- **Ages** from and to (blank for no bound).
- **Required before the visit** (shown on the day's schedule and the check-in checklist) and **Only with staff present**.
- **When signed, file a task:** task list, priority, text, and the answers the task names (the eForm's fields, picked from its definition).

**Booking rule sets** (Setup > Appointments > Online Scheduling): the grid shows name, enabled, clinic, who may book (existing patients, new
patients, links in messages, staff) and the open days. A rule set opens in a window with tabs:

| Tab | What it holds |
|---|---|
| General | name, enabled, clinic, who may book; the operatories that may be booked, those whose appointments also block a time, the blockout types that block times |
| Visit types | the appointment types offered: the name and description patients see, who may book it, book or request or both, narrower operatories, providers, offered first |
| Hours | each open day: open, close, latest start, breaks; other days are closed (times in the practice's time zone, `HH:MM`) |
| Booking | slot step and least notice (h:mm), last bookable day (days ahead, 1 to 730), the most future appointments a patient may hold; packing (on, the gaps not allowed) |
| Statuses | the confirmation status an online booking gets for each kind of booker, and the one a patient's own confirmation sets (definitions, Appointment Confirmed) |
| Cancellation | whether patients may cancel; the late window (or the practice's broken appointment interval); the late fee code and its mode (per hour of the visit, or flat); whether an on-time cancellation is recorded at no charge |
| Requests and waitlist | the task list and priority for requests; the length used to check preferred times; recall hold days; the reasons a patient may give, each mapped to a visit type; the waitlist (on, days out) |
| Staff tasks | which events file a task (booked, cancelled, booked from a link, asked for an earlier time), the task list, or one per kind |

A save the API refuses (`409`, `422`) shows the API's message and keeps the window open with what was typed.

## 6. Permission: Patient Services Setup

Open PMS has no eServices (the owner, 2026-12-07: "we've decoupled from od. It's not eServices anymore. We need to invent our own concept").
**Patient services** is Open PMS's own name for what patients do on their own: online booking, the forms they owe, the patient app. One new
permission, **Patient Services Setup** (a fork permission, `EnumPermType` 10206; 10204 and 10205 were taken), guards saving their settings
and rules:

- The specification's eight operations that check `EServicesSetup` today (the scheduling and forms rules' create, update and delete, and
  the two settings updates) check `PatientServicesSetup`; so does `updateSettingValues` for these parts. The API checks it on every save;
  the program checks it first, so the click says what is missing.
- A fork migration step, 2026120701, grants it to every user group that holds Setup (the owner, 2026-12-07; built first, see
  [port note API-SET-1](../port-notes/API-SET-1.md)), so whoever sets up the practice today can
  set these too; the administrator can take it away in Security.
- Opening a window to look needs Setup.

## 7. Packages, and what the owner has decided

1. **API-SET-1**: the catalog (its shape and every part's entries in the specification, its design for the API's implementation; in the
   program, sections drawn from the catalog with the record pickers), every part moved to it (the existing screens rewired), the permission
   and its step, Setup > Forms and Notes > eForms' **Settings** and **Patient App** tabs, the Practice settings window removed. The largest of the three now.
2. **API-SET-2**: Setup > Forms and Notes > eForms' **Due Rules** tab and the **Due when** column, and minors in the form (4.1).
3. **API-SET-3**: **Online Scheduling** booking rule sets (the largest). Built: [port note API-SET-3](../port-notes/API-SET-3.md).

Each: a design check against this document, its operations in `tools/api-client/operations.txt`, tests against the fake API (read, save with
`If-Match`, `412`, a part not served, each kind of entry, each rule kind's JSON), a before/after gallery at 100% and 150% for the owner, a
how-to with screenshots, a port note.

Decided on 2026-12-07: the order 1, 2, 3; one permission, Patient Services Setup, granted at upgrade to groups that hold Setup; online
scheduling in Setup > Appointments; values sorted into settings, derived values and constants (sections 2.1 to 2.3 accepted as designed); the settings catalog,
for every part now. The other parts' sorting (section 2.4): front desk devices, speech and communication "Yes, as designed". Later the
same day, under the new rule that the program is designed as a whole (owner: "Overall rule: approach ux holistically. Don't make it an addon
to opendental. Find opportunities to consolidate when makes sense."): forms in Open Dental's Setup > Forms and Notes > eForms, extended ("1 is good. You can
keep the name as eforms"), the patient app as its tab and no Practice settings window ("Beside their work"), and minors in the form ("Link
to the form"); section 4.

## Not in API-SET

The closed dates and the open hours (schedule work), the patients' bookings, requests and waitlist (daily work, their own packages), the eForm
designer itself (apart from 4.1), and the API's events. The speech settings came with [Setup > Chart > Dictation](scribe-1-dictation.md) (section 8).
