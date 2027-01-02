# Where UI elements go

> **Status (2026-12-02): approved; the owner answered section 5 the same day; built by UI-ORG-1** ([port note](../port-notes/UI-ORG-1.md);
> the owner approved its gallery on 2026-12-02, `G-UI-ORG-1`). The rules (section 3) hold for every UI element the program adds from now on and for the
> program's own additions so far; Open Dental's own elements change only with a design the owner approves, on a staff request or to
> consolidate (U11, U12; owner, 2026-12-07: the program is designed as a whole, never an add-on). Section 4 lists what UI-ORG-1 changed;
> section 6.2's test is built.

The owner, 2026-12-02: "we want the UI to be more consistent. Just having everything show up everywhere in all modules defeat the purpose.
should have an organization strategy", then "have a design yes. but don't change OD's existing stuff b/c we want to keep staff
familariarty. This design the rule for future UI elements", and "future UI element and stuff we have added from OD". Later the same day,
on five requests from staff: "Obey what staff wants. change my earlier rule. You can replace OD" ([owner-questions.md](../decisions/owner-questions.md)).
On 2026-12-07: "Overall rule: approach ux holistically. Don't make it an addon to opendental. Find opportunities to consolidate when makes sense." (U12).

The trigger: the Workflow window was hard to find. It is under Setup > Manage > Workflow and stays hidden until a background poll of the
OpenPMS API has answered; staff looked for it in the Manage module. Adding a Manage module button as well would have put one window in two
more places. This document sets where each kind of element goes, so a feature has one home that staff can predict.

## Contents

1. [Scope](#1-scope)
2. [How Open Dental organizes its UI](#2-how-open-dental-organizes-its-ui)
3. [The rules](#3-the-rules)
4. [What the program has added so far](#4-what-the-program-has-added-so-far)
5. [Questions for the owner](#5-questions-for-the-owner)
6. [How it is enforced](#6-how-it-is-enforced)

## 1. Scope

The rules cover **every UI element the program adds on top of Open Dental**: those built from now on, and those already built (section 4).
An element is a menu item, a module, a module button, a toolbar button (main or module), a right-click item, a setup page, a window and
whatever opens a window.

**Open Dental's own elements stay where they are and as they are unless staff ask for a change**, for staff familiarity: its menus and their
items, the modules, the main toolbar's buttons, the module toolbars, the Manage module's buttons, right-click menus and windows. The rules
never move, rename, hide or reorder them on their own; a staff request may change or replace Open Dental's behaviour, with a design and the
owner's approval (owner, 2026-12-02: "Obey what staff wants. change my earlier rule. You can replace OD"). They are the model the rules
follow (section 2).

Two kinds of element count as Open Dental's, not the program's:

- a feature **re-implemented from an Open Dental release** (the parity lists, `features-<version>.md`) goes where that release puts it;
- an integration **rebuilt direct to its vendor** ([vendor-direct](vendor-direct/README.md)) keeps Open Dental's place for it (Setup >
  Program Links, the Setup > Manage > E-mail address window, Tools > Advertising).

An element the program adds **inside** an Open Dental window (an Inventory menu in Supply Inventory, a Materials tab in the procedure
window) is the program's and follows the rules; the window around it is not touched beyond the addition.

## 2. How Open Dental organizes its UI

Read from `OpenPmsDental/Main Modules/FormOpenDentalMenus.cs` (the menu bar), `FormOpenDental.cs` (`LayoutToolBar`, the main toolbar),
the modules' `LayoutToolBar` methods (`ControlFamily`, `ControlAccount`, `ControlChart`, `ControlImages` and the others) and
`ControlManage.designer.cs` (the Manage module).

### 2.1 The menu bar

| Menu | What lives there |
|---|---|
| Log Off | One action. |
| **File** | The signed-in user's own things (User Password, User Email Address, User Settings), this computer's printer and graphics, Exit. |
| **Setup** | Configuration only, in three groups ([setup-menu.md](setup-menu.md); owner, 2026-12-26). What the whole program shares: Preferences, Definitions, Display Fields, Practice. One **submenu per module** (Appointments, Family / Insurance, Account, Chart, Imaging, Manage) and CRM. The practice's tools: **Forms and Notes**, **Users and Security**, Program Links, and **Advanced Setup** for this computer, the network and the server. |
| **Lists** | Reference records used across the program: procedure codes, allergies, clinics, contacts, employees, employers, carriers, insurance plans, medications, providers, referrals, zip codes. |
| **Reports** | Standard (the window of standard reports), Graphic, User Query and their favourites, Unfinalized Payments. Custom Reports beside it. |
| **Tools** | Work done now and then on the whole practice or database: Audit Trail, Billing/Finance Charges, CC Recurring Charges, Database Maintenance, Kiosk, Repeating Charges, Setup Wizard, Zoom; **Misc Tools** for one-off fixes and merges; the screen tools first. |
| **Clinics** | Choose the clinic. |
| **Alerts (n)** | A live status item: the count of the user's alerts, and the list of them. Program events that need someone (low stock, a task due) become alerts here. |
| **Help** | Monitors (Payload, Query, File), Update, About. |

### 2.2 The module bar

Appointments, Family, Account, Treatment Plan, Chart, Imaging, Manage: each a **work area** staff spend their day in, with its own lists
and its own toolbar. The set is fixed; Show Features and HL7 settings hide some for a whole practice.

### 2.3 The main toolbar

Select Patient, Commlog, E-mail, Text, Letter, Forms, Tasks, Label, Popups: **actions on the selected patient, the same in every module**,
plus **Tasks**, which carries the count of new tasks. After them, the buttons of the program links the practice placed there (Setup >
Program Links).

### 2.4 The module toolbars

**Actions on that module's records for the selected patient**: Family has the family members, clones, super family, insurance and
discount plan; Account has payment, adjustment, claim, payment plan, statement; Imaging has acquisition, scanning, import, export. A
patient button is there but disabled while no patient is selected.

### 2.5 The Manage module

A **Daily** group of buttons for **office-wide daily operations** that are not one patient's: Billing, Send Claims, Batch Ins, ERAs,
Deposits, Collections, Emails, Tasks, Supply Inventory, Accounting, Backup, Import Ins Plans. Then Messaging (between workstations) and
the Time Clock.

### 2.6 Right-click menus

**Actions on the row or object under the mouse**, in the grid or schedule that shows it (an appointment: break, complete, send a text; a
procedure; an image).

### 2.7 Daily windows and their setup

A daily window often carries a **Setup** button that opens the same window as its Setup menu item: the Email inbox (Setup > Manage >
E-mail), Time Card Manage (Setup > Manage > Time Cards), Accounting, the Reports window (Setup > Manage > Reports). Daily and setup are separate
windows with the same name in two places: the Manage module's **Tasks** and **Setup > Manage > Tasks**, its **Emails** and **Setup > Manage >
E-mail**. Records a daily window manages (supplies, equipment) are added and edited in that window.

### 2.8 In short

| Kind of thing | Open Dental puts it in |
|---|---|
| Configuration of one module's work | Setup > that module's submenu |
| Configuration for this computer, the network, servers | Setup > Advanced Setup |
| Practice-wide configuration used across modules | Setup > Forms and Notes, Users and Security, or the module that uses it most |
| A single choice of the practice, without a setup window of its own | Setup > Preferences, the page of its module |
| Another program's link and its settings | Setup > Program Links |
| The signed-in user's own settings | File |
| Reference records used across the program | Lists |
| An action on the selected patient, in every module | The main toolbar |
| An action on a module's records | That module's toolbar |
| An action on one row or object | Its right-click menu |
| An office-wide daily operation | The Manage module, Daily group |
| Work done now and then on the whole practice | Tools (one-off fixes: Misc Tools) |
| A report | Reports |
| Something that needs someone's attention | Alerts (n); Tasks' count |
| Diagnostics | Help |

## 3. The rules

**U1. One home per part.** A feature has one home for its daily part and one for its setup part. Every other entry point is an attention
count (U4), one in-context shortcut (U5) or an action on a value (U5), and each opens the same home. *Example:* routine maintenance's daily
home is the Manage module's **Maintenance** button; its alerts open the same board.

**U2. Configuration lives in the Setup menu**, in the place section 2.8 gives: the submenu of its module or its group, Program Links, or File
for the user's own. A new entry at the menu's first level needs the owner. **Preferences or a setup window** (owner, 2026-12-26;
[setup-menu.md](setup-menu.md), section 3): a subject with its own setup window keeps all its settings there; a single choice without such a
window is in Preferences, on its module's page; lists are never in Preferences; a setting is in one place, and other places link to it. A daily window may carry a **Setup** button as its one shortcut to it (2.7). Records the daily work
manages are edited in the daily window, as supplies are. *Example:* inventory tracking's on/off and expiry warning go to **Setup > Manage >
Inventory**; Supply Inventory's own Setup stays as the shortcut.

**U3. Daily work goes where Open Dental puts comparable work** (2.8): an office-wide operation in the Manage module's Daily group, a
patient's record work in its module's toolbar or right-click menu, an occasional whole-practice job in Tools, a report in Reports,
diagnostics in Help. *Example:* workflow's runs and alerts are office-wide operations, so their home is the Manage module.

**U4. The main toolbar takes only counts that need attention now**: a queue staff work through during the day, shown as a count, opening
the feature's daily home at that queue. The program adds **at most three** such buttons, together, after Open Dental's buttons and the program links.
A one-off event goes to the **Alerts** menu instead (as low stock and maintenance reminders do). Patient actions on the main toolbar stay
Open Dental's. *Example:* the CRM's **Inbox (n)** opens the CRM module on its Inbox.

**U5. At most one in-context shortcut per part**, where the user works on the same record, opening the same home on that record (same
window, tab and record). An **action on a value** is not a shortcut: it goes with the value wherever the value shows, through one shared
control, and every place is listed in an audit file. *Examples:* the Family module's right-click **Workflow history** (one shortcut); a call
button on every phone number (click to call, audited in `tests/SoftphoneTests/ClickToCall/phone-places.tsv`).

**U6. A new module only for a whole work area**: staff spend part of their day in it, it has its own lists and its own toolbar, and the
owner approved it. It goes after Manage. A feature is never a module because it is large. *Example:* the CRM.

**U7. Names and order.** Names say what staff do or see, in the program's words ("Open PMS"), not the technology ("API", "SIP", "OAuth").
The same name in the Setup menu and in a module is the setup and the daily part of one feature (Tasks, 2.7). In an alphabetical list an
element takes its alphabetical place; in an ordered group (a toolbar, the Manage buttons) it goes at the end of the group it belongs to.
No new top-level menu; the menu bar's right side takes only a live status item, as Alerts (n) is. *Example:* **Setup > Manage > Softphone** in the
group its daily part belongs to ([setup-menu.md](setup-menu.md)).

**U8. Visibility is decided at sign-in from local facts, never from a background check.** An element is hidden only when this computer
cannot use the feature at all: it is turned off for this workstation (the softphone), the program link or Show Features switch is off.
Whether the computer has an OpenPMS API address is no longer asked: the program needs one to start (owner, 2026-12-31;
[no-api-question.md](no-api-question.md)), so where section 4 says "shown with an API address" the element is always there. Otherwise it is
shown. When it cannot work right now (the API not answering, the server not offering
that part), it is still there and says why when opened, or is disabled with the reason. A missing permission does not hide it: the click
says which permission is needed, as Open Dental's `Security.IsAuthorized` does. Nothing appears or disappears while staff work. *Example:*
the Workflow entries are always shown; with the API down the window says so.

**U9. A feature with daily and setup parts splits along U2 and U3.** Each part has its own entry; both may use one window class, but each
entry shows only its part's tabs. Settings kept by another component (the OpenPMS API) are edited in the feature's setup home and saved to
their owner: the UI home follows the feature, the storage follows the component. A feature whose setup is a handful of values puts them in
its Setup entry, not in the daily window. *Example:* the Manage module's **Workflow** (alerts, runs, history) and **Setup > Manage >
Workflow** (jobs, templates, settings).

**U10. Windows.** A new window is an ordinary standalone window (CLAUDE.md, "Native UI"), opened from one of the entries above. A window
opens on its own only for an event that needs the user now and in that flow. *Examples:* the incoming-call notice; **Materials used** when a
procedure is completed.

**U11. Open Dental's elements change only by design.** A fork element may be added to an Open Dental menu, toolbar or window where U1 to U10
put it; no Open Dental element is moved, renamed, hidden or reordered just to make room. Open Dental's own menus, modules, windows and
behaviour change, or are replaced, with a design and the owner's approval: on a staff request (owner, 2026-12-02), or to consolidate
(U12). Re-implemented Open Dental features and
vendor-direct rebuilds take Open Dental's place (section 1).

**U12. One program, designed as a whole** (owner, 2026-12-07: "Overall rule: approach ux holistically. Don't make it an addon to opendental. Find opportunities to consolidate when makes sense."). Staff use one program, so a feature
is designed as part of it, never as an add-on beside Open Dental's screens. Its design starts from the job staff do and looks for the place
that job already has, in Open Dental's elements or the program's, and consolidates where that makes sense: one window for one job (the
setup of one thing in one place, not an Open Dental window for half of it and a fork window for the rest), one permission for one area, one
name for one concept. Where an Open Dental element should change to consolidate, the design says so and the owner approves it (U11);
staff familiarity is weighed, not a veto. Consolidation is not merging for its own sake: two jobs stay two places. *Example:* the patient
services (online booking, the forms patients owe, the patient app) share one permission, so their setup is weighed as one place rather
than three.

## 4. What the program has added so far

Searched: the menu bar (`FormOpenDentalMenus.cs` and the partial classes `FormOpenDentalCrm.cs`, `FormOpenDentalSoftphone.cs`,
`FormOpenDentalWorkflow.cs`), the main toolbar (`LayoutToolBar`), the module bar, the module toolbars and right-click menus
(`ControlFamily`, `ControlChart`, `ControlAppt`, `ControlImages`), the Manage module, the click-to-call audit, the how-to guides and the
feature designs. **Fits** means it follows section 3 as it is; otherwise the last column is the proposed change for UI-ORG-1.

### 4.1 The OpenPMS API connection

| # | Element | Where now | Fits | Proposed |
|---|---|---|---|---|
| 1 | API address and certificate | Outside the program: the setup's connection page and the connection settings tool (`OpenPmsDentalDbSettings.exe`), beside the database connection | Yes (owner, 2026-11-29; [API mode](openpms-api-mode.md) 3.9) | - |
| 2 | What the server serves | Help > About, read only | Yes (diagnostics in Help) | - |
| 3 | **Setup > OpenPMS API > Practice settings** (its Communication section: the CRM inbox's wait colours, closed days, lead sources, excluded users) | Setup flat list, a submenu; hidden without an API address, or without Setup or Security Admin | **No**: the CRM's setup is split between this and Setup > CRM (U1); named for the technology (U7); hidden by permission (U8) | The Communication section moves to **Setup > CRM** (#13). The submenu stays for settings of what the API serves to its other front ends (forms, online scheduling, patient self-service; later the area switches of [API mode](openpms-api-mode.md) 3.1). Shown with an API address; a click without the permission says so. Question 3. **Owner, 2026-12-02 (question 8):** hidden until API-SET adds its first section, and Setup > OpenPMS API with it while Practice settings is its only item. **MAINT-API-1 (2026-12-04):** the submenu gains **Areas**, the area switches (Security Admin; a click without it says so), so it is shown with an API address; Practice settings stays hidden until API-SET. **API-SET-1 (2026-12-07): removed**, the window, its menu entry and Setup > OpenPMS API with it (its last entry): forms' and the Patient App's settings went to their own home, Setup > Forms and Notes > eForms (#40; [api-practice-settings.md](api-practice-settings.md) section 4). |
| 4 | **Setup > Users and Security > Front Desk Devices** (shared devices, PINs, sessions, their settings) | Setup flat list; hidden without an API address or without Security Admin | Place yes; visibility **no** (U8) | Shown with an API address; a click without Security Admin says so. |
| 5 | **File > Get a new PIN for the shared devices** | File, after User Settings; hidden without an API address | Yes (the user's own, 2.1) | - |

### 4.2 Workflow

| # | Element | Where now | Fits | Proposed |
|---|---|---|---|---|
| 6 | **Setup > Manage > Workflow**: one window with Alerts, Jobs, Templates, Runs, History and Settings | Setup > Manage; hidden until the first alert poll has answered | **No**: the daily part sits in Setup (U3, U9); hidden until a background check (U8) | Daily part (Alerts, Runs, History): a **Workflow** button in the Manage module's Daily group. Setup part (Jobs, Templates, Settings): **Setup > Manage > Workflow**, as today. Both shown whenever an API address is set (the visibility fix being built separately does this for the menu item). Question 1. ALERTS-ONE (owner, 2026-12-11, [consistency-fixes.md](consistency-fixes.md) section 4): the daily part keeps Runs and History and opens on Runs; its Alerts went to the Alerts window (#7). |
| 7 | **Workflow alerts (n)** | Main toolbar, last; shown after the first poll answers | Place yes (U4); visibility **no** (U8) | Shown whenever an API address is set; until the first answer, and while the API is down, the button says so (as its Failed state does today). Opens the Manage module's Workflow on Alerts. Question 2. **Gone with ALERTS-ONE** (owner, 2026-12-11: "one alert list, in the Alerts menu"; U12, U4: one count freed): Open Dental's **Alerts (n)** counts the API's open alerts with the program's ("Alerts (2?)" when the API's cannot be read), and its **Alerts** window lists both, From Program or Workflow, with Open, Acknowledge and Resolve on a workflow row. |
| 8 | **Workflow history** | Family module, patient grid right-click; shown while workflow is served and the user may see history | Place yes (U5, the one shortcut); visibility **no** (U8) | Shown with an API address; the window says when it cannot load the history. Opens the daily Workflow on History. |

### 4.3 The CRM

| # | Element | Where now | Fits | Proposed |
|---|---|---|---|---|
| 9 | **CRM** module | Module bar, after Manage; there only after the sign-in's background check finds the CRM served and the user has Communication Contacts | Place yes (U6, owner-approved); visibility **no** (U8) | Shown with an API address. Until the check answers, and while the API is down or does not offer the CRM, the module says why (its banner already does this once shown). Without the permission, the click says so. This changes [crm.md](crm.md) 11.1. Question 4. |
| 10 | **Inbox (n)** | Main toolbar, after Popups and before the program links' buttons; with the module | Place yes (U4); visibility as #9 | As #9; placed beside Workflow alerts (n), after the program links' buttons, so the program's counts sit together (Workflow alerts (n) is gone since ALERTS-ONE, #7). |
| 11 | **Communication** (the patient's Communication window) | Family module toolbar; with the module | Yes (U5, one shortcut) | Visibility as #9. |
| 12 | **Communication** | Chart module toolbar; with the module | **No**: a second shortcut to the same window (U5) | **Kept** (owner, 2026-12-02, question 5: "Keep both"): an exception to U5, so clinical staff open it from the Chart too. |
| 13 | **Setup > CRM** (refresh interval) | Setup flat list; with the module | Place yes; visibility **no** (U8); half of the CRM's setup (U1) | Shown with an API address; also holds the Communication settings of #3, each value saved to its owner (U9). |
| 14 | Open Dental's text entry points (main toolbar **Text**, the appointment's right-click text items) open the patient's Communication window with Send a text | Open Dental's places, unchanged | Yes (U11; owner, 2026-11-30) | - |

### 4.4 The softphone and calls

| # | Element | Where now | Fits | Proposed |
|---|---|---|---|---|
| 15 | **Setup > Manage > Softphone** | Setup > Manage; always shown | Yes (U2, U7) | - |
| 16 | **Phone** / **Phone (not registered)** | Menu bar, after Alerts; shown when the softphone is on at this workstation | Yes, as a live status item (U7); the condition is local (U8) | Question 6 confirms. |
| 17 | The softphone window | From Phone, and when a call is answered | Yes (U10) | - |
| 18 | The incoming-call notice | Opens on a ringing call | Yes (U10) | - |
| 19 | **Click to call**: the call button in phone fields and detail grids, Call items in list grids' and the appointment's right-click menus | Every place a number shows, when the softphone is on | Yes: an action on a value, one shared control, audited (U5) | - |

### 4.5 Inventory tracking (inside Open Dental's Supply Inventory)

| # | Element | Where now | Fits | Proposed |
|---|---|---|---|---|
| 20 | **Inventory > Setup** (tracking on, expiry warning days) | Supply Inventory window only | **No**: configuration outside Setup (U2) | **Setup > Manage > Inventory** opens it; the Supply Inventory entry stays as its shortcut. |
| 21 | **Inventory > Default Materials of Procedure Codes** | Supply Inventory window only | **No** (U2) | Reached from Setup > Manage > Inventory as well; the Supply Inventory entry stays as the shortcut. |
| 22 | **Stock Count**, Orders > **Receive** | Supply Inventory window | Yes (daily records in their window, 2.7) | - |
| 23 | **Inventory > Usage Report** | Supply Inventory window only | **No**: a practice report outside Reports (U3) | Listed in **Reports > Standard**; the Supply Inventory entry stays as its shortcut. |
| 24 | **Materials used** on completing a procedure; Materials in the procedure window | In the procedure's flow | Yes (U10, U5) | - |
| 25 | Low stock and expiry alerts | Alerts menu | Yes (U4) | - |

### 4.6 Routine maintenance

| # | Element | Where now | Fits | Proposed |
|---|---|---|---|---|
| 26 | **Maintenance** (the board) | Manage module, Daily group | Yes (U3) | - |
| 27 | Item setup, history, corrections | From the board | Yes (records the daily window manages, U2) | - |
| 28 | Maintenance reminders | Alerts menu | Yes (U4) | - |

### 4.7 Imaging

| # | Element | Where now | Fits | Proposed |
|---|---|---|---|---|
| 29 | **Camera** (drop-down: photo mounts, Quick photos, Unsaved photos (n), Video window) | Imaging module toolbar, in the place of Open Dental's Video | Yes (U11: replaces it in place) | - |
| 30 | The X-ray capture session, its Last image window, the camera session and its own window (F11) | From Mount / Acquire and Camera | Yes (U10; [visuals in their own windows](visuals-in-own-windows.md)) | - |
| 31 | **Camera settings**: Picture settings, Learn button | Only from a running camera session | **No**: setup reached only from daily work (U2) | **Setup > Imaging > Camera** opens the same window (it starts the camera for the live picture); the session's Camera settings stays as its shortcut. |
| 32 | **Capture settings**, **Test capture**, the Shared column | Setup > Imaging > Devices, the device's window | Yes (U2) | - |

### 4.8 Other

| # | Element | Where now | Fits | Proposed |
|---|---|---|---|---|
| 33 | **Setup > Advanced Setup > SSH Host Keys** (and its button on Data Paths' SFTP tab, the prompt on a refused key) | Setup > Advanced Setup | Yes (beside Data Paths; one shortcut) | - |
| 34 | The program's own permissions (Communication Contacts, Workflow Setup, Patient Services Setup, Maintenance Setup, Inventory Adjust and the others) | Setup > Users and Security > Security | Yes | - |
| 35 | The settings table (`forksetting`) | No window of its own; each value is edited in its feature's setup ([settings table](fork-settings-table.md)) | Yes (U9) | - |
| 36 | Vendor-direct rebuilds (Microsoft 365 email, Gmail API, PostcardMania, CareCredit and the others) | Setup > Program Links, Setup > Manage > E-mail, Tools > Advertising | Yes (U11) | - |
| 37 | **Open in its own window**, Show its window, Put back in the main window (a right-click or Shift+click on a module's button; FB-2c); **Show on the right side**, Remove from the right side, and the right side's "Beside *module*:" row (FB-2c-5) | Module bar | Yes (U11: a staff-requested change to an Open Dental element, approved with its design, [modules side by side](fb2-modules-side-by-side.md); owner, 2026-12-02) | - |
| 38 | **Patients Sharing an E-mail Address** (UNIQUE-EMAIL; the same window shown before the update that sets the rule), **Phones same for entire family** in Edit Patient (relabelled), Add Family's e-mail setting in Setup > Preferences > Family (shown unavailable) | Reports > Standard > Lists, in its alphabetical place, made in code as Supply Usage (#23) | Yes (a report in Reports; the other two stay where Open Dental has them) | - |
| 39 | **Claims to Send** (HELD-CLAIMS: the claims the OpenPMS API holds for staff to send, and the failed ones; named Held Claims until CH-MAIL added **To mail**, the mailings to print, with Print, View, Mark Mailed and Cancel Mailing, in the same window: one window for one job, U12), and **Payers** in Clearinghouses (each payer's **Send claims automatically**, kept by the API; CH-PAYERS: **Add** and **Edit**, opening **Edit Payer**, the payer's settings the API keeps, one window per payer; PAYERS-ONE: the one payer list while the API is the dental clearinghouse, with its **Medicaid** column and search, Edit Payer's **Medicaid payer**, and **Other clearinghouses' payer IDs...** (#53); CH-INTERVENE: a payer's site that needs a person is answered with **Open** on its alert in the Alerts window (ALERTS-ONE; **Respond...** in the Workflow window's Alerts until then), opening **Payer Site Needs a Person**, no entry of its own: U12; a failed delivery's alert opens Claims to Send on Failed) | Insurance Claims' toolbar (Manage > Send Claims), after Get Reports; Setup > Family / Insurance > Clearinghouses, under Add; both shown with an API address | Yes (U3: beside Send E-Claims, as comparable work; U2 and U9: the API's setting edited in the clearinghouse setup; U8; U11) | - |
| 40 | **Scheduling releases** (SREL-1: how the provider wants a planned visit scheduled): the **Scheduling** tab of a planned appointment's window, beside the Comm Log; the Chart's Planned Appts **Scheduling** column and right-click **Scheduling...**; Treatment Plan's **Plan + Release**; the tracker's **Released** filter | Edit Planned Appointment, in the Comm Log's place; Chart > Planned Appts; Treatment Plan, under Plan Appt; Lists > Planned Appointment Tracker, under Refresh; all shown with an API address | Yes (owner, 2026-12-07: "Inside the appointment window"; U12: in the planned appointment's own window, not a window of its own; U5: the Chart's right-click opens the same home; U8; U11: Plan Appt and Refresh keep their clicks, the column closes up) | - |
| 41 | **Settings** and **Patient App** tabs of Open Dental's **Setup > Forms and Notes > eForms** (API-SET-1: the forms' and the Patient App's settings the OpenPMS API keeps; Due Rules is #43) | Setup > Forms and Notes > eForms, beside its Forms tab; the tabs are shown with an API address, and without one the window is Open Dental's list of forms, as before | Yes (U12: one window for patient forms; U2 and U9: the API's settings edited where the feature is set up; U8; owner, 2026-12-07, [api-practice-settings.md](api-practice-settings.md) section 4) | - |
| 42 | **Patient is a minor** in the eForm field editors' Conditional Logic (first in the parent picker) and **Used as** (the signer's name or relationship) in the text field editor (API-SET-2: minors in the form) | Each eForm field editor, in Open Dental's Conditional Logic box; Used as under Reportable Name in Edit TextBox | Yes (U12: in the field's own editor, beside the conditional logic and the reportable name it sets; U11: Open Dental's boxes and Pick keep their places; [api-practice-settings.md](api-practice-settings.md) section 4.1) | - |
| 43 | **Due Rules** tab of **Setup > Forms and Notes > eForms** and its **Edit Due Rule** window (API-SET-2: the forms' due rules the OpenPMS API keeps; Add, Edit, Delete, Up, Down), and the Forms tab's **Due when** column | Setup > Forms and Notes > eForms, after its Forms tab; shown with an API address, the column only while the API serves the rules | Yes (U12: one window for patient forms, the rules beside the forms they make due; U2 and U9; U8; [api-practice-settings.md](api-practice-settings.md) section 5) | - |
| 44 | **Online Scheduling** and its **Edit Rule Set** window (API-SET-3: the online booking rule sets the OpenPMS API keeps; Add, Edit, Delete; the tabs General, Visit types, Hours, Booking, Statuses, Cancellation, Requests and waitlist, Staff tasks) | Setup > Appointments, after Appointment Types; shown with an API address | Yes (U2: configuration of one module's work, beside the appointment types, operatories and blockouts it names; U8; U11: Open Dental's items keep their places; [api-practice-settings.md](api-practice-settings.md) sections 4 and 5) | - |
| 45 | **Predet** column of the Treatment Plan module (PREDET-2: the provider decides each predetermination; click or Space; right-click **Withdraw Predetermination...** on a sent one), and **Setup > Family / Insurance > Predeterminations** (the candidate codes, the quiet time and the follow-up settings the OpenPMS API keeps), and PREDET-3's note in **Edit Appointment** while the answer is out (when it is expected, the payer's figures, a lapse warning) | Treatment Plan module, the procedure grid's first column (a display field, shown by default); Setup > Family / Insurance, after Payer IDs; Edit Appointment, the middle column's foot above the appointment note (where the appointment is booked: U3); all shown with an API address | Yes (owner, 2026-12-06: the provider decides in the Treatment Plan module; U3: a patient's record work in its module; U2: configuration in the module's Setup submenu; U5: Withdraw is an action on the value; U8; U11: Open Dental's columns and items keep their places; [predetermination-decision.md](predetermination-decision.md) sections 2 to 5) | - |
| 46 | **Releases** tab of the **Edit Rule Set** window (SREL-2: how the rule set treats scheduling releases, and its automatic releases), and the **Online Scheduling** tab of the provider's window with its group **Online scheduling releases** (the provider's defaults for releases: one set, SREL-3, written into each rule set covering the provider) | Setup > Appointments > Online Scheduling > Edit Rule Set, after Staff tasks; Lists > Providers > Edit, after Open Dental's tabs; both shown with an API address | Yes (owner, 2026-12-07: "the provider's preset in the provider's window"; U9: the storage follows the API, the screen follows the provider; U12: the rule set's release settings in the rule set's own window, not a window of their own; U8; U11: Open Dental's tabs keep their places; [scheduling-releases.md](scheduling-releases.md) section 5) | - |
| 47 | **Claim Number** box of **Select Patient** (CH-CLAIMSEARCH: a patient found by the payer's claim number or the one Open PMS sent) | Select Patient's search boxes, with Open Dental's other number boxes (Chart Number, Invoice Number) | Yes (U3: a search box beside the numbers it searches like; U11: no Open Dental element moves; U12: the patient search's own window; [find-patient-by-claim-number.md](find-patient-by-claim-number.md)) | - |
| 48 | Edit Claim's **Attachments** tab for the OpenPMS API connection (CH-ATTACH: the attached images sent with the claim, the Attachment ID made by Open PMS) and **Send Claims**' warnings of a payer's attachment requirements | Edit Claim > Attachments > NEA/Manual, in Open Dental's Attached Images box (the tab widened to hold it); Send Claims' validation messages; shown with the API as the clearinghouse | Yes (U12: one box for a claim's images, whichever way they go; U11: the owner approved the change to Open Dental's window; [clearinghouse-followups.md](clearinghouse-followups.md) section 9) | - |
| 49 | **Declined**, **Chose** and **Resp Party** columns of the Treatment Plan module's plan list, and the list 200 px wider (TP-DECLINE; owner, 2026-12-11: each kind of data in its own column) | Treatment Plan module, the plan list's columns after Signed; the buttons, Show/Sort/Printing tabs and Pre Authorizations beside it moved right | Yes (U3: the plans' own list; U11: Open Dental's columns keep their places, the responsible party moved out of the heading into its own column at the owner's request; [declined-treatment-plans.md](declined-treatment-plans.md)) | - |
| 50 | Chart notes typed in the Chart module and claim payments typed into Edit Claim's procedure grid (FB-2a, a staff request) | The Chart's Progress Notes rows (the group note typed in its row, Sign Note); Edit Claim's procedure grid, its payment columns | Yes (U11: staff-requested changes to Open Dental elements, approved with their design, [fb2-chart-notes-and-claims.md](fb2-chart-notes-and-claims.md)) | - |
| 51 | Blockouts dragged, resized and double-clicked on the schedule; images dragged out of and into mounts (FB-2b, a staff request) | The Appointments module's schedule; the Imaging module's mounts | Yes (U5: the action on the item itself; U11: approved with their design, [fb2-blockouts-and-mounts.md](fb2-blockouts-and-mounts.md)) | - |
| 52 | Group notes typed in their row, the tooth chart's resize grip, the Family module's Recall under Family Members, **Delete** in the Treatment Plan module, the **Visit** column of **Edit Procedure Button**, and ">" on menu items with a submenu (FB-3, a staff request) | The Chart (Progress Notes, the tooth chart's lower right corner); the Family module, Recall under Family Members; the Treatment Plan module, Delete between Save TP and Refresh (and the Delete key); Setup > Chart > Procedure Buttons > Edit; every menu | Yes (U11: staff-requested changes to Open Dental elements, approved with their gallery on 2026-12-11; [fb3-revisions.md](fb3-revisions.md)) | - |
| 53 | Edit Claim's **Delivery** row with **Claims to Send** and **Send Again** (**Send Later** and **Send Now** since CH-SENDNOW), the questions before a held, to-mail or sending claim is sent again, and the **Delivery** display field of **Outstanding Insurance Claims** (CH-DELIVERY: a claim's delivery at the OpenPMS API) | Edit Claim's status column, under Date Sent and Resend (shown for a claim sent through the API); Outstanding Insurance Claims' grid, after DateSent, one of its display fields (Setup > Display Fields) | Yes (U5: Claims to Send is the one in-context shortcut to the window holding the claim; U8: the row says which permission is missing; U11: a fork element inside Open Dental's window, approved with its design; U12: the claim's state where the claim is, not a second window; [consistency-fixes.md](consistency-fixes.md) section 1) | - |
| 54 | **Setup > Family / Insurance > Payer IDs** opening **Clearinghouse Payers** while the OpenPMS API is the dental clearinghouse (PAYERS-ONE: one payer list), Insurance Plan's **Search IDs** picking from it (OK, Cancel; **Use the Payer IDs list** when the API does not answer), and Open Dental's **Payer IDs** window's line "This list is for other clearinghouses" with **Clearinghouse Payers** | Open Dental's menu item, in its name and place; Insurance Plan's Search IDs, as before; Payer IDs' line under its CommBridge box; all with the API as the dental default and an API address, otherwise Open Dental's as before | Yes (U12: one list for one job, Open Dental's window kept for other clearinghouses; U11: the menu item and the button keep their names and places, approved with the design, [consistency-fixes.md](consistency-fixes.md) section 5, owner 2026-12-11; U5: Clearinghouses > Payers stays its shortcut; U8; U9: the Medicaid value kept in the program's electid, edited where the payer is) | - |
| 55 | Edit Carrier's **Tax ID** box and, while the OpenPMS API is the dental clearinghouse, the line under **Send Electronically** with **Payer...**; Edit Payer's carriers' address and tax ID shown read only with **Edit Carrier...**, and the lines under **Carriers** (CH-PAYERCARRIER: a payer's address and tax ID come from its carriers) | Edit Carrier beside Electronic ID and under Send Electronically (otherwise the line is not there, as Open Dental has the window); Edit Payer's address group, Tax ID row and under Carriers | Yes (U12: one place for a carrier's address and tax ID, Edit Carrier; U11: Open Dental's window changed with the design the owner approved, [consistency-fixes.md](consistency-fixes.md) section 2, owner 2026-12-11; U5: Edit Carrier... and Payer... open the other window from the value; U8) | - |
| 56 | **Scheduled Processes**' line on who runs its rows (the OpenPMS API runs Ins Verify Batch at its times; Open PMS does not run Recall Sync or Statements), the API's last run in **Time of Last Run** and **Create Adjustments** and **Change Ins History** greyed with their line; the insurance check's job form in Workflow Setup showing those times read only with **Scheduled Processes...** (INSCHECK-TIME: the insurance check at the practice's times) | Scheduled Processes' top, above the grid (the window 56 px taller), and under its Ins Verify Batch group; the job form under the fields, in place of the schedule editor | Yes (U12: one place for when the check runs, Scheduled Processes, linked from the job; U11: Open Dental's window changed with the design the owner approved, [consistency-fixes.md](consistency-fixes.md) section 3, owner 2026-12-11; U5: Scheduled Processes... opens the window holding the value; U8: shown from local facts, the line says what the API does not serve or could not be read) | - |
| 57 | **Scheduled Processes**' second line on Recall Sync (the OpenPMS API runs it at the Recall Sync times, or that no time is set or the job is off) with the job's last run in the Recall Sync rows' **Time of Last Run**; the `RecallSync` job's form in Workflow Setup showing those times read only with **Scheduled Processes...**; **Recall Types**' line under the grid following the API's run after **Sync** (SP-RECALL: the recalls area through the OpenPMS API); Procedure Code Tools' **Recall Types** reset removed | Scheduled Processes' top line, under #56's (no new control); the job form as #56; Recall Types' existing line beside Sync (as wide as the grid now) | Yes (U12: one place for when Recall Sync runs, Scheduled Processes, as #56; one Sync, the API's job, in the window that had it; U11: Open Dental's windows changed with the design the owner approved, [scheduled-processes-api.md](scheduled-processes-api.md) sections 3 and 6, owner 2026-12-12; U8: the line says when the API cannot be used) | - |
| 58 | **Patients Not E-mailed** (OS-EMAIL: the patients the OpenPMS API skips for a recall, reactivation or confirmation e-mail, with the reason and the list; Copy, Close) | Opens from the Recall List's and the Confirmation List's e-mail sending, before it sends (the others are then asked about) and after, for a patient refused while sending; in place of the plain copy-paste box | Yes (U10: opens on its own for an event that needs the user now, in that flow; U12: part of the lists' sending, not a separate place) | - |
| 59 | The **Claim Snapshot** group of Preferences always shown, with **Claim Snapshot Enabled** in it (editable) and a line on who takes the snapshots; HIE Setup's line on the API's export; the claim snapshot and HIE export jobs' forms in Workflow Setup showing their times read only with **Preferences...** or **HIE Setup...** (OS-DATA: claim snapshots and the HIE export run by the OpenPMS API) | Preferences > Family - General, the group (60 px taller; the Enterprise page's group is gone since [SETTINGS-PLACES](settings-places.md): one place); HIE Setup under Export CCD Time of Day (the window 48 px taller); the job forms under the fields, in place of the schedule editor | Yes (U12: one place for each time, Preferences and HIE Setup, linked from the job; U11: Open Dental's windows changed with the design the owner approved, [od-service-jobs-api.md](od-service-jobs-api.md) section 4, owner 2026-12-12; U5: the buttons open the window holding the value; U8: the line says what the API does not serve or could not be read) | - |
| 60 | The program link setups' credential lines (**Set** with its date or **Not set**, beside the API token, client ID and secret and SFTP password boxes, which stay empty), Transworld Setup's **Test connection**, Podium's **Integration name** and CareCredit's **Partner code (required)**, the lines that the OpenPMS API does the work (in place of Podium's **Use service** and computer name and CareCredit's job computer and **Run on this computer**), and HL7 Defs' **Sending application** with **Save** (OS-VENDOR) | Podium, CareCredit and Transworld Setup (Setup > Program Links), beside each box, Transworld's under the password; HL7 Defs' top row (Setup > Advanced Setup > HL7), right of History | Yes (U2: configuration in its setup window; U12: each link's credentials, test and jobs in its one setup window, HL7's name with the HL7 definitions; U11: Open Dental's windows changed with the design the owner approved, [od-service-jobs-api.md](od-service-jobs-api.md) section 5, owner 2026-12-12; U8: the states come from the API, "Unknown" when it cannot be read) | - |
| 61 | The Billing List's **Print Batches** (SP-STMT: the mail and in-person statements of the OpenPMS API's statement runs, printed from a preview and marked printed), its **E-mail From** fixed (the API sends from the statement address), and Preferences > Account - General without **Clear aging lock** | The Billing List (Manage > Billing), above Defaults; always shown, the statements area needs the API | Yes (U12: the batches where the statements are sent, not a window of their own; U11: Open Dental's buttons keep their places, the aging lock retired with the design, [scheduled-processes-api.md](scheduled-processes-api.md) section 4) | - |
| 62 | Claims to Send's **Retry...**, **Retry by Mail...** and **Retry by Fax...** (CH-RETRY: a failed delivery sent again through the OpenPMS API, after a question that warns when the payer may already have the claim) | Claims to Send, Show Failed: in the send buttons' place at the bottom left (Failed shows them instead of the send buttons, disabled there before); Retry by Fax shown only when the selected claim's payer takes claims by fax | Yes (U12: the failed claims are retried where they are listed, not in a second window; U8: Claim Send checked on the click, the question says why when the API refuses; U3: the daily part, claims waiting on staff; [clearinghouse-followups.md](clearinghouse-followups.md) section 10, owner 2026-12-12) | - |
| 63 | **Help > Update** redesigned (UPDATE-CHECK: this computer's release, the published one, the update server, and the one action the startup rules allow, **Update** or **Publish This Build**; Open Dental's download controls gone), the Alerts window's row from **This computer** ("A new version is available", Open opens Help > Update) and Update Setup's **Check for a new version every** _n_ **minutes**; UPDATE-SVC: Help > Update's **Updates here** row and **Trust Release Key**, the Published row's signature, and Update Setup's **Update server** (read-only) and **Release key** rows with **Create Release Key**; Help > Update's **Sign and Publish** on the key-holding update server for its published build not signed with the key ([update-service.md](update-service.md) 5.6) | Help > Update (Open Dental's item, its window consolidated); Alerts (n) and the Alerts window, the first row; Update Setup, under Recopy, then the update server and the release key under the check interval | Yes (U12: one window for updating, Open Dental's and the program's in one; the notice joins the one alert list of ALERTS-ONE; U3: the setting with the other update settings; [update-check.md](update-check.md) sections 4 and 5, owner 2026-12-12) | - |
| 65 | Edit Clearinghouse's **Comm Bridge** list with **OpenPMS API** first (CH-API follow-up: the others in their stored order; choosing it sets the receiver, ISA15, the format and the practice as sender) | Edit Clearinghouse (Open Dental's window), its Comm Bridge box | Yes (U11: Open Dental's list in its place, the program's connection first, as the owner asked, 2026-12-14, after setting it up by hand; [clearinghouse-openpms-api.md](clearinghouse-openpms-api.md) section 6) | - |
| 64 | Update Setup consolidated (UPDATE-SETUP: Open Dental's **Server Address for Updates**, **Website Path for Updates**, **Web Proxy** group, **Show buttons for msi** and **Simultaneously update other databases** gone, which nothing read, and the band they left closed; Notification Time, Recopy and the check interval stay; the update server's name stays **Update Server** in Preferences > Main Window - General > Miscellaneous) | Update Setup (Open Dental's window, consolidated) | Yes (U12: one window for the update settings, without settings that do nothing; U11: the owner's approval, 2026-12-13, "Consolidate"; [update-setup.md](update-setup.md)) | - |
| 66 | Edit Clearinghouse for the **OpenPMS API** connection shows its own fields only, and Clearinghouses' line under **Automatic Report Settings** (CH-AUTO-1: ISA02, ISA04, the delimiters, Modem Port, Payors and the ERA list hidden for it; the receiver, GS03, ISA15 and the format read-only; a clinic's edit read-only; the line says the report settings are for the other clearinghouses when the API imports its own reports) | Edit Clearinghouse and Clearinghouses (Open Dental's windows), in place | Yes (U11: Open Dental's windows, only what the connection uses, no new place; U12: one window for the connection's setup; [clearinghouse-automation-program.md](clearinghouse-automation-program.md) parts A and B) | - |
| 67 | The Alerts window as the one work list: its **For** column (the provider's abbreviation or the user's name an entry waits for; blank when anyone may act) and the **Mine** check box (only the entries for the signed-in user or the user's provider), and **Open** going where the entry's action says (Claims to Send on the delivery or the mailing, Edit Claim, the ERA, the task, Attachments for the Claim) (CH-AUTO-2) | The Alerts window (Open Dental's window, grown by ALERTS-ONE, #7): For between From and Description; Mine in the button column under Resolve, shown with an OpenPMS API address | Yes (U12: the work list *is* the Alerts window, no third list beside it and Claims to Send, owner 2026-12-16 "Grow Alerts (Recommended)"; U11: in place; [clearinghouse-automation-program.md](clearinghouse-automation-program.md) part C) | - |
| 68 | Clearinghouses' **Claims** group under the list: **Legacy Open Dental claims** and **Make each day's claims at** (CLAIMS-MOVE-1; with the OpenPMS API serving claims, only its connection listed, **Add** and **Automatic Report Settings** hidden) | Clearinghouses (Open Dental's window), under the list, which is shorter for it; the window keeps its size | Yes (U2: the setup of the claim connections, whose list the setting decides; U8: shown with an API address, the list from the sign-in's capabilities; U12: one window for the claim connections' setup; [claims-move-program.md](claims-move-program.md) sections 2 and 5) | - |
| 69 | **Attachments for the Claim** (CH-AUTO-3: a procedure's claim pictures and narrative chosen by its provider; the payers' needs, the patient's pictures with the API's suggestions ticked, the narrative; **Complete**, **Save Draft**, **Later**. PROC-ATTACH-UX: one row for the procedures on one tooth done together, **Separately for each procedure** under the list, a preview of the picture beside the pictures, **Refresh** over them, **Quick Paste** beside the narrative) | Opens on its own after the provider completes procedures that need attachments (Chart's Set Complete, Edit Procedure, an appointment set complete), only for the procedure's provider and only with an OpenPMS API address; and from the work list's entry for the procedure (the Alerts window's **Open**, #67) | Yes (U10: an ordinary window that opens for an event that needs the user now, in that flow; U12: one window for the job, the same from the prompt and the work list, Attach Images' picture list reused; owner 2026-12-16 "Provider only"; [clearinghouse-automation-program.md](clearinghouse-automation-program.md) part D) | - |
| 70 | The Alerts window's tabs (ALERT-OPEN: **All**, **Claims**, **Patients and appointments**, **Setup**, **Jobs and system**, each with its count of open alerts; an alert on the tab of the window its **Open** opens), and **Open** on an alert going to a setup window, an appointment or a patient's Account | The Alerts window (#7, #67), over its list; Mine stays in the button column and filters every tab; Open is the button it was | Yes (U12: one work list, sorted by what to do, no window beside it; U11: in place; owner, 2026-12-19, "By what to do"; [alert-open-targets.md](alert-open-targets.md)) | - |
| 71 | Edit Claim's **Primary EOB** button and Attach Images' **Primary EOB** folders (PRIMARY-EOB: one folder for each insurance payment of a secondary claim's primary claims with EOB scans, its pages as tiles, a bulk check's note on the header's second line, a scan that cannot be sent a tile that cannot be picked; the picked pages attached as one file the OpenPMS API takes as the claim's EOB) | Edit Claim, Attachments, NEA/Manual: the Attached Images group, on the row of Add, Perio and Export, to their left; only for a secondary claim with the OpenPMS API as its clearinghouse. Attach Images (Open Dental's window): the EOB folders above the patient's picture folders, from the button and from Add | Yes (U12: the EOB pages are one more folder in the window that picks a claim's pictures, no new window; U11: in place; owner, 2026-12-19; [primary-eob-attach.md](primary-eob-attach.md)) | - |
| 72 | **Camera button opens** and **Photo mount layout** (IMG-CAMBUTTON: what a plain Camera click starts, Quick photos by default, the last session used or a particular photo mount layout) | Setup > Preferences > Imaging - General, the Imports group, under Camera photo category | Yes (U2: practice-wide setup of the Camera button (#29) beside its other practice-wide setting; U11: added to Open Dental's page, nothing moved; owner, 2026-12-20; [imaging-camera-button.md](imaging-camera-button.md)) | - |
| 73 | Edit Claim's strip for a prosthetic claim waiting for its seat (SEAT-DATE-2: two lines, **Keep Waiting**, **Send on Prep Date** and **Date on Seat...**; the Claim Status list locked at Unsent with its tooltip; once released, one line naming how it was dated) and Claims to Send's **Waiting for Seat** view with **Open**, **Keep Waiting** and **Send on Prep Date** | Edit Claim, above the procedures grid, as wide as it (the grid gives the strip its height); Claims to Send's Show box, fourth, its buttons in the send buttons' place at the bottom left; both shown only when the OpenPMS API serves ClaimSeatDate with the claims area | Yes (U12: the claim is released where it is edited and where the claims waiting on staff are listed, no window of its own; U8: shown from the sign-in's capabilities, ClaimEdit checked by the API; U3: the daily part; [seat-date-claims.md](seat-date-claims.md) sections 2 and 3, owner 2026-12-19) | - |
| 74 | Edit Appointment's **Read Payer History** and its status line (PAYER-FREQ: when the payer's history was read and what the patient owes, waiting, not read; disabled with a tooltip without Insurance Verification or on an unsaved or unscheduled appointment), and the Alerts window's **Open** for `OpenTreatPlan` and `PreferencesTreatPlan` | Edit Appointment, the empty column under Quick Add, the button aligned with InsPlan 1 and the line under it; the Alerts window's line under Open as #70's; shown only when the OpenPMS API serves PayerHistory | Yes (U12: read again where the visit is edited, beside the plans it reads; U8: shown from the sign-in's capabilities, InsuranceVerification checked by the API; [payer-history-frequencies.md](payer-history-frequencies.md) sections 1.1 to 1.3, owner 2026-12-20) | - |
| 75 | Why a Treatment Plan row's insurance is $0 (PAYER-FREQ 1.5: " - Frequency Limitation" or the OpenPMS API's note in short on the description, each plan's whole note in its tooltip) and the Appointments module's **$** and **?** marks with the bubble's payer history line (1.6; a double-click on **$** opens the Treatment Plan module) | The row's own description, as the discount plan's reason (Open Dental's place for it); the appointment's upper right corner after the view's corner marks, and the bubble's last line; the marks only when the OpenPMS API serves PayerHistory and the user has TPModule and AppointmentsModule | Yes (U12: the reason where the estimate is shown, no column or window of its own; U11: added to Open Dental's row and corner, nothing moved; owner 2026-12-20, "In the description", "Always, in the corner"; [payer-history-frequencies.md](payer-history-frequencies.md) sections 1.5 and 1.6) | - |
| 76 | **Setup > Chart > Dictation** (SCRIBE-1d: this computer's microphone, shortcut key and tones and the user's press or hold, and (SCRIBE-3) what they see first; the microphones and buttons the providers wear; dictation's settings the OpenPMS API keeps and who may review for whom; the transcription computer's state) | Setup flat list, between Dental Schools and Display Fields; shown with an API address | Yes (U2: configuration in the flat list, beside no module of its own; U8: by the address alone, what the practice shares read only without Security Admin; U9: settings the API keeps in the feature's setup home; U12: one window for all of dictation's setup; [scribe-1-dictation.md](scribe-1-dictation.md) section 8, owner 2026-12-21) | - |
| 77 | **Dictate** (SCRIBE-1: a note spoken; the Dictation window records, waits and shows the text to check, [scribe-1-dictation.md](scribe-1-dictation.md); SCRIBE-3: its **Show** list with As Dictated, Summary and Filled Template while the practice has drafts on, U12: the draft where the dictation is checked, no window of its own; **Choose Template** picks in Open Dental's Auto Notes window, [scribe-structured-entry.md](scribe-structured-entry.md) section 5) | Beside Auto Note above the note, in Group Note and Append Note; on the right-click menu of a group note typed in Progress Notes, before Insert Auto Note...; in Edit Procedure under Search, where it opens the visit's group note while that note is read-only (FB-3a). There while dictation is on for the practice and the user may dictate, greyed with the reason while it cannot be used | Yes (U5: an action on a value, with the value; U11: added, nothing moved) | - |
| 78 | **Dictations (n)** (SCRIBE-1: the dictations waiting to be reviewed, and the recordings never sent) | Main toolbar, after Inbox; opens the Dictations window, its one home | Yes (U4: a queue staff work through, the program's second count; U8: read once after the sign-in, since it is the practice's switch, and kept for it) | - |
| 79 | **Start Voice Charting** (SCRIBE-5b: the perio exam charted by voice, live, with its panel: the tooth and side, what was heard, Undo, Back, Repeat, Next Tooth, Pause; [scribe-structured-entry.md](scribe-structured-entry.md) section 3) | In the Perio Chart, beside the number pad in place of the microphone button (Listen), which stays while dictation is off for the practice; the panel at the lower left of the same window while it is used. The worn microphone's Perio opens it | Yes (U1 and U12: one place for charting perio, in its own window; U8: from what was read at the sign-in; U11: Listen kept as the second way, owner 2026-12-21) | - |
| 80 | **Procedure codes** (AUTONOTE-ARRIVE: the codes and ranges an auto note goes with; the visit's group note gets it when the patient arrives, [autonote-on-arrival.md](autonote-on-arrival.md)) | Auto Note Edit (Setup > Chart > Auto Notes), under Name, "added on arrival" beside it | Yes (U2: the auto note's setup, in its own window under Setup; U11: added to Open Dental's window on the owner's request, nothing moved but Text one row down; U12: the list written and read as Code Groups' lists) | - |
| 81 | **Write Narrative...** (SCRIBE-7: a claim narrative drafted from the chart in the Claim Narrative window, put into the claim's note within what its format takes, or attached; [scribe-orders-documents-visits.md](scribe-orders-documents-visits.md) section 2) | Edit Claim, tab General, under the claim's note. There while drafts are on for the practice and the user may dictate, as read at the sign-in; off where the claim cannot be saved | Yes (U5: an action on a value, with the value; U8; U11: added in free space, nothing moved; U12: the claim's own note and its own attachments, no second place for either) | - |
| 82 | **Visit Summary...** (SCRIBE-7: the page the patient takes home, printed, e-mailed or filed from its window; its aftercare with a tick of its own, and the practice's own text for next time) | The Chart's toolbar, the menu of **Print** (a menu only while documents are there), and Edit Appointment's column of buttons, under Delete; shown as #81, and greyed with the reason beside it while the OpenPMS API is too old to write one | Yes (U3: a patient's record work in its module's toolbar, with what else is printed there; U5: the one shortcut, on the appointment; U8; U11: Print still prints with one click) | - |
| 83 | **Write Letter...** (SCRIBE-7: a letter to the practice referred to, drafted from the chart, opened in the practice's own letter) | Referrals for Patient, beside Referral Slip; shown as #81, not while a referral is being picked | Yes (U12: the letter is the program's own referral letter, saved, printed and e-mailed by its window; U8; U11: added beside the slip) | - |
| 84 | **Dictation** (SCRIBE-2b: the exam called out, live or in one recording, as lines to check beside the tooth chart; SCRIBE-4b and SCRIBE-6: treatment, next steps, lab cases and medical history in the same list: **Voice Charting**, **Dictate** (a menu: Treatment, Exam, Next Steps, Lab Case, Medical History), **More**, **Open**, **Add to Chart**, **Throw Away**; [scribe-structured-entry.md](scribe-structured-entry.md) sections 4 and 6, [scribe-orders-documents-visits.md](scribe-orders-documents-visits.md) section 1) | A tab of the Chart's lower tabs, after Missing/Primary, higher than the others while it is selected. There while dictation is on for the practice and the user may dictate, as read at the sign-in. What waits is drawn at half strength on the module's own tooth chart. The worn microphone's Observations and Treatment open it. Dictate is one button with a menu, not one for each kind; Open is in the place of the buttons that correct a line | Yes (U12: one place for what is spoken onto the chart, where the same work is entered by hand; its lines are corrected with the program's own pickers; U8; U11: one tab added, nothing moved) | - |
| 85 | **Words** (SCRIBE-2b: the practice's procedure code for each kind of work said at an exam) | Setup > Chart > Dictation (#76), a tab before Transcription Computer; read only without the Setup permission | Yes (U2 and U12: dictation's setup in its one window) | - |
| 86 | **Record Visit** (SCRIBE-8: a consultation recorded with consent in the Record Visit window, its note reviewed section by section in a window of its own; [scribe-orders-documents-visits.md](scribe-orders-documents-visits.md) section 3) | Edit Appointment's column of buttons, under Visit Summary; the Chart's toolbar, on the menu of **Print**, looked up as it opens. There for today's scheduled appointment at a type the practice records, while it records visits and the user may dictate. Its note waits in **Dictations** (#78) | Yes (U3; U5: the one shortcut, in the Chart; U8: from what was read at the sign-in, the appointment as the window has it; U11: added in free space; U12: one list of what waits to be reviewed) | - |
| 87 | **The red bar** (SCRIBE-8: "Recording this visit: Jane Sample, 12:41", Pause, Stop) | Above every window of the program on the computer, only while a visit is recorded or paused; not part of any window ([port note](../port-notes/SCRIBE-8.md)) | Yes (U10: an event everyone at the computer needs to see; U11: no window's own layout changes, one with no room above it stands lower meanwhile) | - |
| 88 | The patient's answer on recording visits, and **Record a New Answer** (SCRIBE-8) | Medical, at the foot beside Save, on every tab; there while the practice records visits and the user may dictate | Yes (U5: an action on a value, with the value; U8; U11: added in free space, nothing moved) | - |
| 89 | **Dictate** in **Edit Lab Case** and **Medical** (SCRIBE-6: the lab case's instructions and due date spoken; what was said of allergies, medications and problems shown beside their lists, never entered) | Edit Lab Case, under the label Instructions, beside the box it fills; Medical, at the left of the bottom row, since it is of all its tabs, before #88. There while dictation is on for the practice and the user may dictate | Yes (U12: the window each kind fills, no window of its own; U8; U11: added, nothing moved; Medical's list gives room to the dictated words only while there are some) | - |
| 90 | Sorting by a column header in **Select Patient** (PATSELECT-SORT: PatNum, LastName, First Name, Age, Status and the three phone columns, the whole matching list asked again in the clicked order, [patient-select-sort.md](patient-select-sort.md)) | Select Patient's list, its headers; the arrow on the sorted one | Yes (U11: on the owner's request, in Open Dental's window where the list is; nothing added or moved, the grid's own arrow shown) | - |
| 91 | The lingual Class V button **L5**, and V labelled **B5** (LINGUAL-V, [lingual-class-v.md](lingual-class-v.md)) | The Chart's Enter Treatment surface buttons and Edit Procedure's, L5 right of L, B5 where V was; the tooth chart's band at the lingual gum line | Yes (U11: on the owner's request, in Open Dental's surface buttons where surfaces are chosen; one button added beside L, V relabelled) | - |
| 92 | **Save readings every** ... seconds while charting (BUGS-CHART: the Perio Chart's readings also saved every minute, [api-chart-clinical.md](api-chart-clinical.md) 3.6) | Perio Setup, opened from the Perio Chart's Setup menu, under the option for the term Recession | Yes (U11: on the owner's request, with the chart's other settings; one box added, the window one row taller) | - |
| 93 | **Show** beside **Password** in **Edit Supplier** (owner, 2026-12-24: the password is hidden until someone with the permission looks, and each look is in the Audit Trail); the Password column of the suppliers' list is gone ([port note](../port-notes/MA-ROUTE-ACCT.md#a-suppliers-website-password)) | Edit Supplier, right of the box it shows, of the box's height | Yes (U11: on the owner's decision, in Open Dental's window where the password is; one small button added, nothing moved) | - |
| 94 | **Card Transactions** (MA-ROUTE-LEDGER: every card that was run, at the desk, in the patient portal or by a recurring charge, and what somebody has to settle, [card-transactions-window.md](card-transactions-window.md)) | Tools > Card Transactions, by the alphabet; it takes the place of Open Dental's Patient Portal Transactions once the ledger is saved through the OpenPMS API, there while a card company or online payments are set up | Yes (U12: "what became of this card?" is one job; U11: owner, 2026-12-24, "Yes, one window"; U5: a card refused because the same amount is still open offers it; an alert opens it on its row) | - |
| 95 | A claim that the program is sending, or that may have gone, with **It Went Out** and **It Did Not Go Out** (LEGACY-LS6, [legacy-claims-sending.md](legacy-claims-sending.md) 8.3; only while the OpenPMS API keeps the claims and the program sends them) | Insurance Claims: the state in Missing Info, the two items in the list's right-click menu. Edit Claim: the state in the Delivery row, the two buttons in place of the delivery's own | Yes (U12: "did this claim go?" is answered where the claim waits and where its delivery shows; no new window or toolbar button) | - |
| 96 | The line **What you see is as of ..., Changes made on other computers since then may not show by themselves** with **Refresh** (READS L5, [READS-G](../port-notes/READS-G.md#l5-the-start-first-half), and [READS-ASOF](../port-notes/READS-ASOF.md); shown while the connection for live updates is lost for more than 5 seconds, or a module cannot be read again) | The main window, across it under the menu bar; what is below moves down by its height and back. Alerts (n?) and the line in its window stay | Yes (owner, 2026-12-27: "Somewhere more visible" than the Alerts window; U8: there only while it is true; U12: the only line of its kind, for whatever the whole window must say) | - |
| 97 | **Windows Accounts** (SIGNIN-1: every user with the Windows account they are linked to, whether it is active and was used, and the linking of all of them, [windows-accounts-window.md](windows-accounts-window.md)) | Security's menu, beside Global Security Settings; Edit User keeps the account of one user | Yes (U12: "who has which Windows account?" is one job over all users; Security's list of users has no room for it and is the Central Manager's too) | - |
| 98 | **View** for a masked birth date or Social Security number (PII-MASK, [private-fields-on-screens.md](private-fields-on-screens.md)) | Inside the box it shows, at its right end: Insurance Verification List, MedLab Edit, Infobutton, Edit Screening, Add Clone; beside the box in Edit Referral. In a list: View DOB, View SS# in the row's right-click menu | Yes (owner, 2026-12-27: "Yes, every screen", with View as Edit Patient does; U8: only while the value is masked and the user may see it; nothing moved) | - |
| 99 | **Schedule Copy** (the day's schedule while the OpenPMS API is away, [schedule-copy.md](schedule-copy.md)): the button **Show the Copy of** with its time, the window with the list, and the group **Copy of the Schedule** in Preferences | The button under the text that says that the schedule has no answer, and in the log-on window under OK while nobody can sign in; the group on Preferences' page Appointments > General | Yes (owner, 2026-12-27: "Schedule copy"; U8: the button is there only while the API is away and the copy can be opened; U11: added, nothing moved; U12: the settings with those of the schedule, no window of their own) | - |
| 100 | **...** beside **Procedure codes** in Auto Note Edit, and the line **Chosen (n)** with **Clear** under the Procedure Codes list (CODES-SEVERAL, [choose-several-codes.md](choose-several-codes.md)) | The button at the end of the box it fills; the line under the list, only where a window takes several codes | Yes (U5: an action on a value, with the value; U11: on a staff request, in Open Dental's windows, the box 30 and the list 40 pixels smaller and nothing else moved; U12: the same list for one code and for several) | - |
| 101 | **Tongue Side** and **Normal View** over the tooth chart and in its menu, which a click of the right button opens there; the words at the chart's foot while it is turned; the line under Movements' boxes (VIEW-DRAG, [tooth-chart-view.md](tooth-chart-view.md)) | On the chart, in the Chart module and the Big Tooth Chart, only while the view is changed, or where nothing of the chart can ever be; the menu of the toolbar's **Tooth Chart**, after Save to Images | Yes (U5: with the chart it acts on; U8: shown only while there is something to go back from; U11: on a staff request, nothing of Open Dental's moved; U12: the chart's one menu, no second one) | - |
| 102 | **Deleted ERAs** (ERA-AGAIN: the ERAs of the last 90 days that were deleted, and **Import Again**, [deleted-era-again.md](deleted-era-again.md)) | The ERAs window's bottom row, after Auto Processed Report | Yes (U5: with the list they were deleted from; U8: always there, and the window says when the server can't do it; U11: nothing of Open Dental's moved; U12: one list for both of the server's sources) | - |
| 103 | **Mark as Finished** in the ERA's window, and **Finalized, with money on no claim** in the ERAs window with **Open ERA** and **Right as It Is** (ERA-TYPED-BEFORE, [era-typed-before.md](era-typed-before.md)) | The button beside Delete, with the line above the claims that says why; the choice under the filter by status, its two buttons in the bottom row after Deleted ERAs | Yes (U5: with the ERA and the list they act on; U8: only with a server that keeps it, the button only while money is on no claim, the two only with the choice; U11: the list begins 11 pixels lower, nothing else moved; U12: the same list of ERAs, no window of its own) | - |

(The API's area switches under Setup > OpenPMS API (#3) were built as Areas by MAINT-API-1 and removed
by MAINT-API-2: an area routes with its release, owner, 2026-12-05.)

### 4.9 UI-ORG-1, the follow-up package

**Built** ([port note](../port-notes/UI-ORG-1.md)): every "Proposed" of #3, #4, #6 to #10, #13, #20, #21, #23 and #31 as the rows say. Two
points the rows left open were settled in the build: Supply Usage is an entry of Reports > Standard's **Lists** made in code (Open Dental's
reports are rows of its `displayreport` table, which the program never adds to), in its alphabetical place; and with the Communication
section moved, **Setup > OpenPMS API > Practice settings** holds no section until API-SET adds the first (forms, online scheduling,
patient self-service); the owner then chose to hide it until API-SET adds one (question 8), and Setup > OpenPMS API with it, its only item.

After the owner's answers, one package brings #3, #4, #6 to #10, #13, #20, #21, #23 and #31 into line (not #12: question 5): a before/after gallery at 100%
and 150% (the Manage module's Daily group gains a button, so it is checked on the layout grid again), the
how-to guides ([Workflow](../how-to/use-the-workflow-window.md), [CRM](../how-to/use-the-crm.md), [inventory](../how-to/track-inventory.md),
[camera](../how-to/set-up-the-intraoral-camera.md), [front desk devices](../how-to/manage-front-desk-devices.md)), [crm.md](crm.md) 11.1
and 11.2 and [API mode](openpms-api-mode.md) 3.7.1, 3.8 and 3.10 updated in the same commits, and a line in the release notes for staff who
used 0.2.

## 5. Questions for the owner

**Answered (owner, 2026-12-02, as cards):** (1) Workflow split: "Split (Recommended)". (2) The toolbar's counts: "Yes, at most three
(Recommended)". (3) The Communication settings move to Setup > CRM: "Move to Setup > CRM (Recommended)", which narrows the decision of
2026-11-29. (4) Visibility: "Hide only if unusable (Recommended)". (5) The Communication button: "Keep both", on the Family and the Chart
modules, an exception to U5. (6) Phone in the menu bar was not asked; it stays as it is (the recommendation). (7) The move staff of 0.2
would notice (Workflow's daily tabs to the Manage module): "Yes, with a notes line (Recommended)"; and then: "staff haven't really used
2.0 yet. no backwards compatibities needed" (0.2): the program's own elements move freely to fit the rules, with no transition kept for
0.2's places. (8, asked after UI-ORG-1 was built) Setup > OpenPMS API > Practice settings with no section left: "Hide until API-SET
(Recommended)": hidden until API-SET adds its first section, and Setup > OpenPMS API with it while that is its only item.

The questions as asked:

1. **Workflow's two parts.** Daily (Alerts, Runs, History) in a **Workflow** button in the Manage module's Daily group; setup (Jobs,
   Templates, Settings) in **Setup > Manage > Workflow**, where it is now; the toolbar count opens the Manage module's Workflow on Alerts.
   *Recommended:* yes, one window class showing each part's tabs, as Open Dental's Tasks and Setup > Manage > Tasks.
2. **The main toolbar's counts.** May it hold the CRM's **Inbox (n)** and **Workflow alerts (n)**, and later My dictations, with three
   program buttons at most? *Recommended:* yes, counts only, three at most; a fourth means folding one into the Alerts menu.
3. **The API's practice settings.** Move the CRM's Communication settings from Setup > OpenPMS API > Practice settings to Setup > CRM, and
   keep Setup > OpenPMS API for the settings of what the API serves to its other front ends (forms, online scheduling, patient
   self-service, the area switches)? This narrows the decision of 2026-11-29 that put all the API's settings in Practice settings.
   *Recommended:* yes: staff look for a feature's setup by the feature's name.
4. **Shown, not hidden, until the API answers.** Show the CRM module, Inbox, Communication and Setup > CRM whenever this computer has an
   API address, saying why when the API is not answering or does not offer the CRM, and let a missing permission refuse with a message
   rather than hide (U8; the same for Workflow, Front Desk Devices and Practice settings)? *Recommended:* yes: the module bar and menus
   then never change during a sign-in.
5. **The Communication button.** Keep it on the Family module's toolbar only, and remove it from the Chart module's? *Recommended:* yes; the
   patient's contact details are in the Family module. Staff who used 0.2 from the Chart would go to Family, or use Text.
6. **Phone in the menu bar.** Keep **Phone** beside Alerts as the menu bar's second live status item? *Recommended:* yes: it shows the
   softphone's state, and staff who use the softphone in 0.2 know it there.
7. **Moves staff of 0.2 would notice:** the Workflow window's daily tabs moving to the Manage module (#6) and the Chart module's
   Communication button going (#12). The other changes only add a place or show what was hidden. *Recommended:* make them in UI-ORG-1 with
   a release-notes line.
8. **Practice settings with no section** (after the build): with the Communication section in Setup > CRM, the window has nothing to edit
   until API-SET. *Recommended:* hide it (and Setup > OpenPMS API, its only item) until API-SET adds its first section.

## 6. How it is enforced

### 6.1 In every feature's design

Every new feature's design (CLAUDE.md, "Design before code") has a section **"Where it lives"** that answers, with the rule behind each
answer:

- [ ] the daily part's home, and the Open Dental element it sits beside (U1, U3);
- [ ] the setup part's home in the Setup menu, and which submenu (U2, U9);
- [ ] an attention count, if any, and the main toolbar's count of program buttons after it (U4);
- [ ] the one in-context shortcut, if any, and what it opens (U5); actions on a value and their audit file;
- [ ] a new module: why it is a whole work area, and the owner's approval (U6);
- [ ] names and the place in its list (U7);
- [ ] when it is hidden (local facts only) and what it says when it cannot work (U8);
- [ ] any window that opens on its own, and the event (U10);
- [ ] that no Open Dental element moves (U11).

The design's review checks this section; an exception to a rule needs the owner's answer, recorded in
[owner-questions.md](../decisions/owner-questions.md).

### 6.2 A test (built in UI-ORG-1)

**Built** as `UiEntryPointTests` with its lists in `tests/UiRefreshTests/UiEntryPoints/` (beside the source readers it shares with the
toolbar tests, rather than under WindowChecksTests as first proposed): `entry-points.tsv` (feature, part, kind, path, what it opens, its
visibility, the design, the source, and an exception the owner made) and `od-elements.tsv`, Open Dental's own elements of the main menu,
the main toolbar, the module bar and the Manage module's Daily group, frozen in their order. Read from the source as the code lays them
out, with no window and no database, it fails on an unlisted program element, an Open Dental element moved, renamed, reordered or gone,
two daily or setup homes or two shortcuts of a feature (but the owner's exception, the Chart module's Communication), more than three
program counts or counts not together after the program links' buttons, a visibility that is not a local fact, and a right-click item,
module toolbar button or window button whose text is not in its source file. Not built: calling each visibility condition with the API
unreachable (the conditions are tested where they are made, `WorkflowEntryTests` and `CrmEntryTests`).

As proposed: a list of the program's entry points, as `phone-places.tsv` is for click to call, one row per element: feature, part (daily,
setup, count, shortcut, value action), kind (menu item, module, module button, toolbar button, right-click item, window), path ("Setup >
Manage > Workflow"), what it opens (window and tab), its visibility condition, and the design that names it. A test would:

- build the main window's menu tree, main toolbar, module bar and the Manage module's buttons headless (as the window checks already build
  windows), and compare them with the list and with a frozen list of Open Dental's own elements: an unlisted program element fails, and so
  does an Open Dental element that moved, was renamed or is gone (U11);
- fail on a feature with two daily or two setup homes, two shortcuts to one part, or more than three program buttons on the main toolbar
  (U1, U4, U5);
- for each visibility condition, call it with an API address set and the API unreachable, and fail if the element is hidden (U8);
- for right-click items, scan the source for items added to a context menu, as the click-to-call audit scans for phone numbers.

The test would come with UI-ORG-1, once the list holds section 4's answers.
