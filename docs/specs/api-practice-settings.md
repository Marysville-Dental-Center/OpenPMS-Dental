# Practice settings kept by the OpenPMS API: forms, online scheduling, patient self-service (API-SET)

Status (2026-12-07): design for the owner's review, packages API-SET-1 to API-SET-3. It details
[openpms-api-mode.md](openpms-api-mode.md) section 3.10 (the owner, 2026-11-29: "The 8 PM–8 AM setting should be extracted as settings in
openPMS. Apply this type of extraction in the future too.") against the specification the program is pinned to (OpenPMS-Dental-API
`51454e3`), and applies the UI rules of 2026-12-02 ([ui-organization.md](ui-organization.md)), which came after section 3.10.

## 1. What and why

The OpenPMS API serves the practice's other front ends: the patients' app and website, the shared front-desk devices, online booking. How
they behave is kept by the API as settings. Today nothing in Open PMS edits these settings, so a practice runs on the API's defaults. API-SET
gives staff a place in Open PMS to change them. The program never copies them into its own preferences: it reads them from the API and
saves them back (section 3.10; one writer per table).

Three parts of the API have settings without a window of their own (the workflow's are in the Workflow window, the shared devices' in Front
Desk Devices, the communication part's in Setup > CRM):

| Part | Operations (permission to save) | Shape |
|---|---|---|
| **Forms** | `getFormsSettings`, `updateFormsSettings` (EServicesSetup) | one settings object |
| | `listFormsRules`, `getFormsRule`, `createFormsRule`, `updateFormsRule`, `deleteFormsRule` (EServicesSetup) | a list of due rules |
| **Online scheduling** | `listSchedulingRules`, `getSchedulingRule`, `createSchedulingRule`, `updateSchedulingRule`, `deleteSchedulingRule` (EServicesSetup) | a list of booking rule sets |
| **Patient self-service** | `getPatientMeSettings`, `updatePatientMeSettings` (EServicesSetup) | one settings object |

Every save sends `If-Match` with the `ETag` read (a change saved first elsewhere answers `412`, shown as the program's other API windows
show it: reopen to see the change). Every read is checked against `/capabilities` first: a part the server does not serve is shown as "not
offered by the OpenPMS API" and nothing is sent.

Not in API-SET: the practice's closed dates (`/scheduling/closures`, permission Schedules) are schedule work, a later package beside the
schedule; the open hours (`/scheduling/hours`) are read-only, derived by the API.

## 2. Where they go (for the owner: question 1)

Section 3.10 put all three in **Setup > OpenPMS API > Practice settings**. U2 and U9 (2026-12-02) put a feature's setup in the Setup place
Open Dental uses for comparable configuration, which is why the Communication section moved to Setup > CRM. Applied here:

| Part | Proposed home (recommended) | Why | Alternative |
|---|---|---|---|
| Online scheduling | **Setup > Appointments > Online Scheduling**, after Appointment Types | configuration of one module's work (U2, 2.8); its rule sets name operatories, appointment types, providers and blockout types, set beside it | Practice settings |
| Forms | **Setup > eForms**: Open Dental's eForms window gains **Due Rules** and **Settings** buttons (U11) | the forms the rules make due are the eForms defined there; one setup home for forms (U1) | Practice settings |
| Patient self-service | **Setup > OpenPMS API > Practice settings**, its first section, named **Patient App** (U7: what staff see) | practice-wide, used by no Open Dental module; the window and its menu exist, hidden until a section is added | Setup flat list, **Patient App** |

With the recommendation, Setup > OpenPMS API > Practice settings shows (and so Setup > OpenPMS API, owner, 2026-12-02, question 8) once
API-SET-1 is built. Every entry is shown on a computer with an API address (U8); a click without the permission says so. The three are added
to [ui-organization.md](ui-organization.md) section 4 with the owner's answer.

## 3. The editors

### 3.1 The settings objects (Forms settings, Patient App)

API-1's settings editor (`ApiSettingsEditor`) draws a flat form: integers, check boxes, durations, text and lists of text, from the field
table generated out of the specification (`ApiSchemaFields`). These two objects need more, so the editor and the generator grow, for every
section to come:

- **Groups.** A nested object is a group box with its own rows (`Feedback`, `Registration`, `Intake`, `HealthHistory`;
  `ImageCategories`). The generator writes nested fields with their path (`Feedback.PositiveFrom`).
- **Choices.** A string with an `enum` is a combo box of its values (`DentalAnxietyChartedFrom`: Relaxed, Uneasy, Tense, Anxious, Very
  Anxious).
- **The practice's own records.** A number that names a record is a picker of that record, never a typed number. The program keeps the
  map in one table, by schema and field, not guessed from names:

| Field | Picker |
|---|---|
| `TaskListNum` | the practice's task lists |
| `PriorityDefNum`, `TaskPriorities.*` | definitions, Task Priorities |
| `DefaultImageCategory`, `ImageCategories.*` | definitions, Image Categories |
| `PlaceholderCarrierNum` | carriers |
| `HiddenFromPatients` | eForm definitions, several |
| `DentalConditionNames` | problem definitions, several (by name, as the API keeps them) |
| `Languages` | languages, several (ISO 639-2 codes, shown by name) |

- **Null.** A field that may be null has **None** in its picker ("files no task").
- **Unknown fields are kept.** The editor reads the object as JSON and writes back only the fields staff changed, on top of what it read;
  a field the program does not know (a newer server) is shown read-only and sent back unchanged, never dropped. The PUTs replace the whole
  object, so this matters.

**Forms settings** (button **Settings** in Setup > eForms): minor age (1 to 21, 18) and whether a guardian may sign remotely; the eForms never
offered to patients; the languages forms are offered in; the image category for signed PDFs, and the four categories the documents patients
bring are filed in (insurance cards, photo IDs, signed treatment plans, the health history); how long an unsigned draft is kept (hours, 1 to
720, 24); the PDF retry (every 0:15:00, 12 tries); the consent fields filled with the planned teeth and surfaces (patterns, one per line).

**Patient App** (Practice settings): visit feedback (positive from 1 to 5, 4; the task list and priority for a low rating); registration
(the task list, a priority per kind: new patient, registration, insurance; how long a discount plan request stands, 365 days; the carrier for
a pending plan whose payer matches none); the limits on intakes from apps without an account (per caller per hour 20, charts per app per
hour 30 and per day 100, referrals per day 20, kept 7 days); the health history (the dental anxiety answer from which it is charted, Tense;
the problems listed as dental conditions).

### 3.2 The rule lists (forms due rules, booking rule sets)

Each is a list window (Add, Edit, Delete, and for due rules Up and Down for their order) and an edit window, built by hand: a rule's rows
depend on its kind, which a generic form cannot show well. The logic (rule to rows, rows to the JSON sent, the checks before sending) is in
business classes, testable without a window.

**Forms due rules** (button **Due Rules** in Setup > eForms): the grid shows the form, when it is due (trigger and frequency), the ages, the
clinic, "required before the visit" and "staff present only". Editing a rule:

- **Form** (eForm definition) and **Clinic** (with clinics).
- **Due for:** Patient (each patient), Appointment (the appointment types, or every visit), Treatment (procedure code ranges, From and To),
  Discount plan (the plans or any; plans whose members are never asked; joined on or after a date, and the undated plans' cut-off).
  Only the rows of the chosen trigger are shown.
- **How often:** once, each visit, or every so many days.
- **Ages** from and to (blank for no bound).
- **Required before the visit** (shown on the day's schedule and the check-in checklist) and **Only with staff present**.
- **When signed, file a task:** task list, priority, text, and the answers the task names (the eForm's fields, picked from its
  definition).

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
| Requests and waitlist | the task list and priority for requests; the length used to check preferred times; how many preferred times; recall hold days; the reasons a patient may give, each mapped to a visit type; the waitlist (on, days out) |
| Staff tasks | which events file a task (booked, cancelled, booked from a link, asked for an earlier time), the task list, or one per kind |
| Links | how long a link in a message lasts, and how long a confirmation stays valid |

Defaults are the specification's. A save that the API refuses (`409`, `422`: a rule set that conflicts with another, a field the API does
not accept) shows the API's message and keeps the window open with what was typed.

## 4. Permissions

Saving needs **eServices Setup** (Open Dental's `EServicesSetup`, which the API checks on every save). The program checks it first, so the
click says which permission is missing; opening a window to look needs Setup, as Setup > eForms does today. A practice that has given no
group eServices Setup (Open Dental's eServices are not available in this program) grants it in Security; the how-to says so.

## 5. Packages

1. **API-SET-1**: the editor's groups, choices and record pickers, with the generator's nested field table; **Forms settings**; **Patient
   App** (Practice settings shown). Small to medium.
2. **API-SET-2**: **Forms due rules** (list and edit windows). Medium.
3. **API-SET-3**: **Online scheduling** booking rule sets (list and tabbed edit window, its menu entry). The largest.

Each: a design check against this document, its operations added to `tools/api-client/operations.txt`, tests against the fake API
(`OpenPmsApiTests`: read, save with `If-Match`, `412`, unknown fields kept, a part not served, each rule kind's JSON), a before/after gallery
at 100% and 150% for the owner, a how-to with screenshots, a port note.

## 6. Questions for the owner

1. **Where:** the homes of section 2 (online scheduling in Setup > Appointments, forms in Setup > eForms, the patient app in Practice
   settings), or all three in Setup > OpenPMS API > Practice settings as section 3.10 had them?
2. **Order:** API-SET-1, 2, 3 as above, or online scheduling first?
3. **Permission:** eServices Setup to save, as the API checks, or the program's Setup permission as well?

## Not in API-SET

The closed dates and the open hours (schedule work), the patients' bookings, requests and waitlist (daily work, their own packages), the
form definitions themselves (Open Dental's eForms window, unchanged), and the API's events.
