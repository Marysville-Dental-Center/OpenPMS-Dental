# SETTINGS-PLACES: settings that are not where the rule puts them

The rule (owner, 2026-12-26; [setup-menu.md](setup-menu.md), section 3): a subject with its own setup window keeps all its settings there; a
single choice without such a window is in Preferences, on its module's page; lists are never in Preferences; a setting is in one place, and
other places link to it.

**Status:** built. The owner approved the list ("Yes, all 58") and the new places as in the pictures before and after ("Approve (Recommended)"), both on 2026-12-26
([port note SETTINGS-PLACES](../port-notes/SETTINGS-PLACES.md)); the last column of a table says which rows are done. 57 have moved; the replication delay stays (section 3).

Read from [api-preferences.md](api-preferences.md), sections 2 and 3, and the windows' code: 58 settings break the rule. Recall, Reactivation,
Insurance Verification, Practice, Show Features, Allocations and Tasks follow it already: they are windows with all or most of their
subject's settings.

## 1. In Preferences and in the subject's own window: take out of Preferences (20)

The same setting could be changed in two windows. The page in Preferences keeps a line that says where the settings are, with a button
that opens the window.

| Settings | Page in Preferences then | Stay in | Done |
|---|---|---|---|
| Strong passwords (3), log off after minutes, typing the user name to sign in, the global lock includes administrators | Enterprise - General | Users and Security > Security, Global Security Settings | Yes |
| How strictly payments and adjustments are tied to procedures (2), hide paysplits by default | Enterprise - Account | Account > Allocations | Yes |
| When clearinghouse reports are received (3) | Enterprise - Account | Family / Insurance > Clearinghouses | Yes |
| Show all transactions since zero balance | Enterprise - Account | Billing, Defaults | Yes |
| The reporting server (5) | Enterprise - Reports | Manage > Reports | Yes |
| Super Families, Patient Clone | Enterprise - Family, Ortho | Advanced Setup > Show Features | Yes |

## 2. On two pages of Preferences: keep the module's page (17)

| Settings | Keep on | Take off | Done |
|---|---|---|---|
| Signal interval, signal inactive minutes | Main Window - Miscellaneous | Enterprise - General | Yes |
| Hide patients of restricted clinics, refresh while typing | Main Window - General | Enterprise - General | Yes |
| Separate table of phone numbers | Family - General | Enterprise - General | Yes |
| Claim Snapshot (3), clones use a super family | Family - General | Enterprise - Family | Yes |
| Automatic aging's time | Account - General | Enterprise - Account | Yes |
| Clinic of payments, prompt for the payment type, payment plan version | Account - Payments | Enterprise - Account | Yes |
| Claim ID prefix | Account - Claim - Send | Enterprise - Account | Yes |
| Largest batch of electronic statements | Manage - Billing Statements | Enterprise - Account | Yes |
| Appointments require procedures | Appointment - General | Enterprise - Appts | Yes |
| The operatory's hygiene provider as secondary provider | Appointment - Appearance | Enterprise - Appts | Yes |

What stays on the Enterprise pages is only there: patient search limits, enterprise lists, ERA window settings and the like.

## 3. Only in Preferences, though the subject has its own window: move (21)

The page a setting leaves keeps a line with a button that opens the window, as in section 1, and the search of Preferences finds it by its old words.

| Settings | From | To | Done |
|---|---|---|---|
| First day of the overtime week, employee names in the ADP export, paid 30 minute breaks, local time | Manage - General | Manage > Time Cards | Yes |
| Main and Reminders tabs need a manual refresh | Enterprise - Manage | Manage > Tasks | Yes |
| Income transfers (2), type of unearned payments, unearned income for providers, prompt to allocate unearned income, the provider income transfer window after an insurance payment | Account - Payments, Claim - Receive | Account > Allocations | Yes |
| Make Recall searches for openings, no recall appointments on the Unscheduled List | Appointment - General | Appointments > Recall | Yes |
| Show Fee Schedule Groups, Google Maps in Edit Patient | Enterprise - Family, Family - General | Advanced Setup > Show Features | Yes |
| Delay between writing and reading with replication | Server Connections - General | Advanced Setup > Replication | No, see below |
| Folders for claim attachments, image import and automatic import | Account - Claim - Send, Imaging - General | Advanced Setup > Data Paths | Yes |
| Accounting software, invoice attachments in the database | Manage - General | Accounting, Setup | Yes |

**The delay with replication stays** on Server Connections - General. It is about the read-only server, which is set up on that page: for so long after a save,
reads meant for the read-only server go to the main server. It is one group, saved as one, with the write delay for signals, which this list did not name, and the
Replication window (random primary keys, ranges of keys, syncing) asks another permission. Moving one half of the group would part two settings that are read together.

## 4. Exceptions to keep

- **The camera's practice-wide settings** (photo category, what the Camera button opens, photo mount layout) stay on Imaging - General: the
  Camera window needs a camera and is about one computer.
- **Statement settings** stay on Manage - Billing Statements: the Billing window's Defaults are the starting values of one run.
- **Lists of codes typed in a box** (discount plan frequencies, ortho codes, ERA reason codes) stay until their pages are changed for another
  reason. Code groups may be the better home then, as for Insurance History.

## 5. Found on the way

- **The adjustment type for "Refund (work not performed)"** in the Account has a hidden box on Account - General, Adjustments: Open Dental
  never finished it. The menu entry asks staff to set a type they cannot see. Either the box is shown or the entry goes; to be decided with
  the ledger's design.

## 6. How it is built

One change per window, each with pictures before and after at 100% and 150%. The stored values, their names and who may change them stay as they
are. Moving a setting to a window that asks for another permission (Security) needs that permission from
then on, which section 1 already has for the window that stays.
