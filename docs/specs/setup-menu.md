# SETUP-MENU: no experimental settings, and the Setup menu in groups

Owner, 2026-12-26: "Move all features out of OD experimental. We don't have this concept anymore. Reorganize the set up drop down as well".

**Status:** parts 1 and 2 are built; the owner approved the menu and the rule of section 3 on 2026-12-26 (rule U11 of
[ui-organization.md](ui-organization.md)). The settings that broke the rule have moved, as the owner approved
on the same day ([settings-places.md](settings-places.md)).
Port note: [SETUP-MENU](../port-notes/SETUP-MENU.md).

## 1. No experimental settings

**Setup > Preferences > Experimental** held one setting, "Transactions attached to a procedure offset each other before aging"
(`AgingProcLifo`), and a text about how settings leave the page. Nothing else in the program is offered as experimental or beta.

- The setting is on the page **Account - General**, group Functionality, above the automated aging run time.
- It is an ordinary box with two states. Not set (0) counts as on, so it shows as checked. The box writes only when somebody changes it: 1 for
  checked, 2 for not checked. How aging works does not change, for the program and for the OpenPMS API.
- The page, its entry in the list of pages and the category of its help text are gone. A new setting goes to the page of its subject from the
  start, and no page or menu holds what is "experimental".

## 2. The Setup menu

### 2.1 Before

40 entries under one another: Preferences, six submenus for the modules, Advanced Setup, a list of 31 practice-wide entries in the order of the
alphabet, and Obsolete. What belongs together is far apart (Auto Codes and Procedure Buttons, Sheets and eForms and Letters, Security and
Front Desk Devices), and at 150% the list is longer than many screens are high.

### 2.2 The new menu

15 entries in three groups. No window is taken away, renamed or changed, and no permission changes; an entry is at most one step deeper. In
the lists, **bold** is what comes from another place.

| Entry | Holds |
|---|---|
| **Everywhere** | |
| Preferences | opens the window |
| Definitions | opens the window |
| Display Fields | opens the window |
| Practice | opens the window |
| **One per module** | |
| Appointments | Appointment Field Defs, Appointment Rules, Appointment Types, Online Scheduling, Appointment Views, Confirmations, Operatories, Recall, Recall Types, Reactivation, **Schedules** |
| Family / Insurance | Claim Forms, Clearinghouses, Insurance Blue Book, Insurance Categories, Insurance Filing Codes, **Insurance Verification** (from Appointments), Patient Field Defs, Payer IDs, Predeterminations, **Required Fields** |
| Account | Allocations, Default CC Procedures, **Fee Schedules**, **Fee Schedule Groups**, Pay Plan Templates |
| Chart | **Auto Codes**, **Auto Notes**, **Code Groups**, **Dictation**, EHR, **Laboratories**, Procedure Buttons |
| Imaging | Camera, Devices, Mounts, Scanning |
| Manage | **Automation**, E-mail, Inventory, Messaging, Messaging Buttons, **Reports**, **Softphone**, **Tasks**, Time Cards, Workflow |
| CRM | opens the window |
| **The practice's tools** | |
| Forms and Notes (new) | **eForms**, **Letters** (from Obsolete), **Questionnaire** (from Obsolete), **Quick Paste Notes**, **Sheets**, **Spell Check** |
| Users and Security (new) | **Alert Categories**, **Front Desk Devices**, **Security**, **Security Add User**, **Security Badges** |
| Program Links | opens the window |
| Advanced Setup | Computers, **Data Paths**, **Dental Schools**, HIE, HL7, Replication, **Requirements Needed**, Show Features, Scheduled Processes, **SSH Host Keys** |

- **Obsolete** goes, for the reason Experimental does: Letters and Questionnaire work, and are with the forms.
- What is hidden stays hidden by the same rule, for example Dental Schools without that feature or Fee Schedule Groups while that feature is off.
- Shortcuts to a setup window from a daily window (rule U5) stay as they are.

### 2.3 What changes with it

- Every text that names a path in the menu, in the program's messages, the how-to guides, the administrator's pages, the site and the
  designs, in the same commit. Port notes, the notes of released versions and the decision record keep the paths of their time.
- `ui-organization.md`, 2.1 and 2.8 and rule U2: "the flat alphabetical list" is gone; a new entry goes to the submenu of its module or of its
  group, and a new top entry needs the owner.
- `od-elements.tsv` and `entry-points.tsv`, the lists of the menu's elements.
- A picture of the old and the new menu, and a table "where is it now", in the release notes, as staff know the old places.

### 2.4 Where it lives

No new window, count, shortcut or module. Open Dental's entries move by the owner's request (U11), to consolidate (U12).

## 3. Preferences or a setup window

The owner asked what divides the two; nothing had been written down. The rule, approved on 2026-12-26 (U2):

1. A subject that has its own setup window keeps **all** its settings there.
2. A single choice (a box, a number, a time) without such a window is in Preferences, on the page of its module.
3. Lists are never in Preferences.
4. A setting is in one place only; where staff may look for it elsewhere, that place links to it.

Settings that broke the rule (setup windows that are mostly single choices, subjects split over both, settings shown on two pages of
Preferences) are on a list with the place each moved to: [settings-places.md](settings-places.md). The owner approved the list and the new places on 2026-12-26; how it is built is in the
[port note SETTINGS-PLACES](../port-notes/SETTINGS-PLACES.md).

## 4. Tests

- The setting: not set shows as checked and an unchanged Save writes nothing; changed, it writes 2 and then 1; no page is named Experimental
  (`PreferencesWindowTests`).
- The menu: its entries in their order (`UiEntryPointTests`), at most 15 at the first level, and the paths named in the how-to guides and in
  the program's own texts exist (`DocsMenuPathTests`). The texts that were already wrong before (Setup > Miscellaneous, Setup > Providers,
  Setup > Email and others) are corrected.
- Pictures of the menu at 100% and 150%.
