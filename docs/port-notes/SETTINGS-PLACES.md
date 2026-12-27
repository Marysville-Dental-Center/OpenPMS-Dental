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

## Tests

`SettingsPlacesTests` (ODOPTSTests): each setting is shown from its stored value on its page, changed there and stored by Save; no Enterprise page names it.
`SettingsPlacesGallery` (ODOPTSTests, only when asked: `OPMS_SETTINGS_PLACES_GALLERY` names a folder, `OPMS_SETTINGS_PLACES_STAGE` is before or after)
draws the pages and windows at 100% and 150%.
