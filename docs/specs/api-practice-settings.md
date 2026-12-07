# Practice settings kept by the OpenPMS API: forms, online scheduling, patient self-service (API-SET)

Status (2026-12-07): design, decided by the owner (three rounds, section 7); packages API-SET-1 to API-SET-3, API-SET-1 next. It details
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
| **Speech** (no window yet; Security Admin) | drafts by the language model on or off; the model; ambient recording on or off, its appointment types, consent text, announcement, resume line, longest recording (60 min); how long jobs are kept (7 days) | the effort per kind of draft; a claim's lease (15 min) and the claims that may lapse (3); how long a live phrase waits (5 s) |
| **Maintenance** (routine maintenance's work days; Maintenance Setup) | the weekdays maintenance falls on past the schedule (Monday to Friday) | - |

Two values are records rather than values and get their own typed lists (section 3): the speech review assistants (which users may review
which providers' jobs) and the lead sources (an ordered list the CRM offers; it stays a list of text in the catalog, as today).

## 3. The settings catalog (the owner, 2026-12-07: "We might add more in the future. Think about a design that's more extensible.")

Today each API part has its own settings object in the specification (`FormsSettings`, `PatientMeSettings`, `CommSettings`,
`FrontdeskSettings`, `WorkflowSettings`, `SpeechSettings`, `MaintWorkDaySettings`), and the program draws each from a field table generated
at build time. A new value means a specification change, an API release and a program release, and moving a value between setting and
constant means all three again. The catalog makes both a change to one entry in the API:

- **Every behaviour value is a named entry** in the API's catalog: a key (`forms.minorAge`), its part and group, label and description
  (written for staff), type (integer, boolean, duration, text, list of text, choice, or a **reference** to one of the practice's records),
  unit, limits, default, the permission that changes it, and its **kind**: `Setting`, `Derived` (with where it is read from) or `Constant`.
- **The API serves** `GET /settings/catalog` (the entries of the parts the user may see), `GET /settings/{part}` (the values, with an
  `ETag`) and `PATCH /settings/{part}` (only the keys changed, with `If-Match`; a `Constant` or `Derived` key is refused). The API's own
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
- **Every part moves now** (the owner, 2026-12-07: "Catalog for every part now"). API-SET-1 retires the seven settings objects and their
  operations (`getFormsSettings`, `updateFormsSettings`, `getPatientMeSettings`, `updatePatientMeSettings`, `getCommSettings`,
  `updateCommSettings`, `getFrontdeskSettings`, `updateFrontdeskSettings`, `getWorkflowSettings`, `updateWorkflowSettings`,
  `getSpeechSettings`, `updateSpeechSettings`, `getMaintWorkDaySettings`, `updateMaintWorkDaySettings`). The program's settings screens that
  exist (Setup > CRM, Front Desk Devices, the Workflow window's Settings, maintenance's work days) draw from the catalog instead of
  `ApiSettingsEditor`'s compiled table; their look stays as approved, with the constants gone. The speech review assistants become a typed
  list (`listSpeechReviewAssistants`, `setSpeechReviewAssistants`).
- **Types** the catalog needs for these parts: integer, boolean, duration, text, list of text, choice, weekdays, a reference to one record,
  and a list of references.

The catalog's shape goes into the specification repository (OpenPMS-Dental-API) from here, and a design for building it into the API's
implementation; that repository's session builds it (CLAUDE.md, 2026-12-04).

## 4. Where they go

| Part | Home | Why |
|---|---|---|
| Online scheduling | **Setup > Appointments > Online Scheduling**, after Appointment Types | configuration of one module's work (U2, 2.8); its rule sets name operatories, appointment types, providers and blockout types, set beside it |
| Forms | **Setup > Patient Forms**: tabs **Due Rules** and **Settings** | the owner, 2026-12-07; Open Dental's eForms window stays as it is, holding the form definitions (U11) |
| Patient App | **Setup > OpenPMS API > Practice settings**, its first section, **Patient App** | practice-wide, used by no Open Dental module; the window and its menu exist, hidden until a section is added |

Setup > OpenPMS API > Practice settings shows (and so Setup > OpenPMS API, owner, 2026-12-02, question 8) once API-SET-1 is built. Every
entry is shown on a computer with an API address (U8); a click without the permission says so. The three are added to
[ui-organization.md](ui-organization.md) section 4.

## 5. The rule lists (forms due rules, booking rule sets)

Each is a list (Add, Edit, Delete, and for due rules Up and Down for their order) and an edit window, built by hand: a rule's rows depend on
its kind, which a generic form cannot show well. The logic (rule to rows, rows to the JSON sent, the checks before sending) is in business
classes, testable without a window.

**Forms due rules** (Setup > Patient Forms, Due Rules): the grid shows the form, when it is due (trigger and frequency), the ages, the clinic,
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
permission, **Patient Services Setup** (a fork permission, `EnumPermType` 10204), guards saving their settings and rules:

- The specification's eight operations that check `EServicesSetup` today (the scheduling and forms rules' create, update and delete, and
  the two settings updates) check `PatientServicesSetup`; so does `PATCH /settings/{part}` for these parts. The API checks it on every save;
  the program checks it first, so the click says what is missing.
- A fork migration step grants it to every user group that holds Setup (the owner, 2026-12-07), so whoever sets up the practice today can
  set these too; the administrator can take it away in Security.
- Opening a window to look needs Setup.

## 7. Packages, and what the owner has decided

1. **API-SET-1**: the catalog (its shape and every part's entries in the specification, its design for the API's implementation; in the
   program, sections drawn from the catalog with the record pickers), every part moved to it (the existing screens rewired), the permission
   and its step, **Patient App** (Practice settings shown) and **Patient Forms' Settings** tab. The largest of the three now.
2. **API-SET-2**: **Patient Forms' Due Rules**.
3. **API-SET-3**: **Online Scheduling** booking rule sets (the largest).

Each: a design check against this document, its operations in `tools/api-client/operations.txt`, tests against the fake API (read, save with
`If-Match`, `412`, a part not served, each kind of entry, each rule kind's JSON), a before/after gallery at 100% and 150% for the owner, a
how-to with screenshots, a port note.

Decided on 2026-12-07: the order 1, 2, 3; one permission, Patient Services Setup, granted at upgrade to groups that hold Setup; online
scheduling in Setup > Appointments and the patient app in Practice settings; forms in Setup > Patient Forms, Open Dental's eForms window
unchanged; values sorted into settings, derived values and constants (sections 2.1 to 2.3 accepted as designed); the settings catalog,
for every part now. The other parts' sorting (section 2.4): front desk devices, speech and communication "Yes, as designed".

## Not in API-SET

The closed dates and the open hours (schedule work), the patients' bookings, requests and waitlist (daily work, their own packages), the form
definitions themselves (Open Dental's eForms window, unchanged), a speech settings window (speech has none yet), and the API's events.
