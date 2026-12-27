# Port note: SETUP-MENU (no Experimental page, and the Setup menu in groups)

Why and design: [setup-menu.md](../specs/setup-menu.md) (owner, 2026-12-26). The settings that broke its rule are in
[settings-places.md](../specs/settings-places.md); they moved afterwards ([SETTINGS-PLACES](SETTINGS-PLACES.md)).

- **Experimental page.** `UserControlExperimentalPrefs` and the category `Experimental` are removed. Its one setting, `AgingProcLifo`, is the box
  `checkAgingProcLifo` in `UserControlAccountGeneral`. It has two states: a stored 0 (not set) counts as on and shows as checked, and only a changed
  box is stored (1 or 2). `PrefC.GetYNCheckState` had no other caller and is gone.
- **Menu.** `FormOpenDentalMenus.cs`, `LayoutMenuSetup`: every entry keeps its own event handler, so permissions, log lines and the rules for
  hiding an entry are as before. Obsolete is gone; Letters and Questionnaire are in Forms and Notes.
- **Texts that name a path.** Messages, how-to guides, administrator's pages and designs name the new paths. Some named places that did not
  exist before either (Setup > Miscellaneous, Setup > Providers), and are right now. Older port notes keep the paths of their time.
- **Tests.** `DocsMenuPathTests` reads the menu from the code and fails for a path in a document or a message that is not in it, and for more
  than 15 entries. `PreferencesWindowTests`: the aging box in its three stored states, and no page that names an experiment.
  `MenuBarGallery.Gallery_SetupMenu` draws the menu and its submenus at 100% and 150%.
