# Port note: SETTINGS-PLACES (a setting is in one place)

The list and the rule: [settings-places.md](../specs/settings-places.md), approved by the owner on 2026-12-26. Of its 58 settings 57 have moved; one stays, with its reason below. Stored values, their names, their
meaning and the way each window saves are as they were; the database is not touched.

## On two pages of Preferences: the module's page keeps it (17)

- **Removed** from `UserControlEnterpriseGeneral`, `UserControlEnterpriseAccount`, `UserControlEnterpriseAppts` and `UserControlEnterpriseFamily`: the
  boxes with their handlers, their checks before a save and their fill. The rows below move up, so the pages have no gaps.
- **The synced list** (`FormPreferences._listPrefValSyncs`) keeps the 17: they are still saved last, in the same order and with the same words when
  another computer changed them too. Only the page they are on is one now.
- **Help texts** (`PrefInfos.xml`): where only the Enterprise page had the text (clinic of payments, prompt for the payment type, refresh while typing,
  Claim Snapshot), the module's page has it now, so the search of Preferences finds the same words.
- **Limits.** The Enterprise page asked for 1 minute or more in "Disable signal interval after this many minutes"; Main Window - Miscellaneous takes 0
  too, which means never, as blank does.

## In Preferences and in the subject's own window: the window keeps it (20)

- **A line and a button** take the settings' place: a label that names them and a button named after the window. `SettingsWindowL` opens each window as its entry
  in the menu does, with that entry's permission and its line in the Audit Trail: Global Security Settings (Security Admin), Allocations (none to look,
  Setup to save), Clearinghouses (Setup), Billing's Defaults (Billing), Report Setup on its Report Server tab (Setup), Show Features (Show Features).
- **The help text of the line** holds the way through the menu and the old help texts, so the search of Preferences still finds the page by the old words.
- **Enterprise - General** keeps the group Global Lock: its Change button already opens the window with "Lock includes administrators", so only the box is gone.
- **Enterprise - Reports** is the line alone.
- **Saved at once.** The window opened from the line has its own Save; Cancel in Preferences does not take it back. What other pages show by it (the group
  Super Families on Family - General, "Audit Trail uses Reporting Server" on Main Window - Miscellaneous) follows when the window closes.
- **The synced list** has 17 settings now: the two features and the reporting server's name and address left it.
- **Clearinghouses** had two faults the page did not have: it wrote the receive time anew on every day it was saved, because the date is stored too, and
  it told the other computers of "Receive Reports by Service" only when it was turned on. Both are fixed.
- **Clearinghouses with the claims area served by the OpenPMS API** does not show the report settings: the program receives no reports then.

## Only in Preferences before: moved into the subject's own window (20 of 21)

- **Time Cards** (`FormTimeCardSetup`): the four boxes save at the click, as the window's others do. The note on paid breaks is on the window; its whole help text is
  the box's tool tip.
- **Tasks** (`FormTaskPreferences`): the task list starts anew when the window closes, as it does after every save there. After Preferences, `FormOpenDental` does it
  when the window was saved from there (`FormPreferences.IsTasksSaved`).
- **Allocations** (`FormAllocationsSetup`): two new groups, Unearned Income and Income Transfers. The three buttons on the left set what they set before, and their text
  says so. The limit of income transfers keeps its line in the Audit Trail.
- **Recall** (`FormRecallSetup`): two boxes at the bottom.
- **Show Features** (`FormShowFeatures`): Fee Schedule Groups under Enterprise, Google Maps under Family Module. Enterprise - Family is the line alone now.
- **Data Paths** (`FormPath`): three folders, each with Browse. Opened from Preferences, the custom reports are looked for again afterwards, as after the menu's. When the program finds no A to Z folder at its start, somebody without Setup cannot change them, as the
  other practice-wide folders there.
- **Accounting's Setup** (`FormAccountingSetup`): Deposit Software at the top, invoice attachments at the bottom, saved before the accounts and through the same calls as
  before (`PrefsL.TrySave`).
- **A line and a button** are on each page a setting left, as for the 20 above: Manage - General (Time Cards; Accounting Setup), Enterprise - Manage (Tasks),
  Account - Payments and Claim - Receive (Allocations), Appointment - General (Recall), Family - General (Show Features), Claim - Send and Imaging - General (Data
  Paths). Enterprise - Family had its line; it names Fee Schedule Groups too.
- **The replication delay stays** on Server Connections - General (the 58th). It is about the read-only server, which is set up on that page: for so long after a
  save, reads meant for the read-only server go to the main server. It is one group, saved as one, with the write delay for signals, which the list does not name;
  and the Replication window (random primary keys, ranges of keys, syncing) asks another permission. Moving it would part two settings that are read together.

## The search of Preferences

It finds each of the 58 by the words its box or label had, on whichever page it was; the help texts of the lines and of the module's pages hold the words that are not
on the page itself ("Aging Service Time Due", "Patient Payments Use" and others of the Enterprise pages). `TheSearch_FindsItByItsOldWords` tests all of them.

## For the OpenPMS API

Its list of preferences ([api-preferences.tsv](../specs/api-preferences.tsv)) asks another permission than the window for these seven:

| Preference | Window | The window asks | The API's list asks |
|---|---|---|---|
| `BillingShowTransSinceBalZero` | Billing, Defaults | Billing | Setup |
| `ShowFeatureSuperfamilies` | Show Features | ShowFeatures | Setup |
| `ShowFeaturePatientClone` | Show Features | ShowFeatures | Setup |
| `ShowFeeSchedGroups` | Show Features | ShowFeatures | Setup |
| `ShowFeatureGoogleMaps` | Show Features | ShowFeatures | Setup |
| `AccountingSoftware` | Accounting, Setup | AccountingEdit | Setup |
| `AccountingInvoiceAttachmentsSaveInDatabase` | Accounting, Setup | AccountingEdit | Setup |

Somebody with the window's permission and without Setup is refused by the API when they change one, and nothing of that save is stored. For the first three it was so
before. The list should take the windows' permissions. The other 50 agree.

## Tests

`SettingsPlacesTests` (ODOPTSTests): each setting is shown from its stored value on its page, changed there and stored by Save; no Enterprise page names it. For the
settings with a window of their own: Preferences neither fills nor saves them, each button opens its window with and without the permission, the other pages follow
it, and the search finds each of the 58 by its old words. For those that moved: each is shown, changed and stored in its window, the other computers are
told once, a save of nothing changes nothing, and Preferences does not have them. `AccessSettingsTests`, `PreferencesWindowTests` and
`PreferencesRoutedWindowTests` save them in their windows now.

`SettingsPlacesGallery` (ODOPTSTests, only when asked: `OPMS_SETTINGS_PLACES_GALLERY` names a folder, `OPMS_SETTINGS_PLACES_STAGE` is before or after)
draws the pages and windows at 100% and 150%. The owner approved the pictures on 2026-12-26 (gallery G-SETTINGS); the 42 after pictures are rows of
`tests/WindowChecksTests/UiApproved/approved.tsv`.
