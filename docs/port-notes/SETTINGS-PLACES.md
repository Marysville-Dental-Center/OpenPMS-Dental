# Port note: SETTINGS-PLACES (a setting is in one place)

The list and the rule: [settings-places.md](../specs/settings-places.md), approved by the owner on 2026-12-26. Stored values, their names, their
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
- **For the OpenPMS API's list of preferences:** `BillingShowTransSinceBalZero` is there with Setup, `ShowFeatureSuperfamilies` and `ShowFeaturePatientClone`
  too, while their windows ask Billing and Show Features. This was so before; the list should take the windows' permissions.

## Tests

`SettingsPlacesTests` (ODOPTSTests): each setting is shown from its stored value on its page, changed there and stored by Save; no Enterprise page names it. For the
settings with a window of their own: Preferences neither fills nor saves them, each button opens its window with and without the permission, the other pages follow
it, and the search finds the page by the old words. `AccessSettingsTests`, `PreferencesWindowTests` and `PreferencesRoutedWindowTests` save them in their windows now.
`SettingsPlacesGallery` (ODOPTSTests, only when asked: `OPMS_SETTINGS_PLACES_GALLERY` names a folder, `OPMS_SETTINGS_PLACES_STAGE` is before or after)
draws the pages and windows at 100% and 150%.
