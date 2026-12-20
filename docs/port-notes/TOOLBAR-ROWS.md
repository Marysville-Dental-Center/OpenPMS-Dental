# TOOLBAR-ROWS: no button alone on a toolbar row (built)

Design: [toolbar-rows.md](../specs/toolbar-rows.md), from the owner's request of 2026-12-20 ("Redo tool bars to avoid having a single button
taking a whole row"; the CRM's Refresh). The layout rules: [UI-12](UI-12.md), section 1.

## Done

- **The rule** (`tests\UiRefreshTests\ToolbarRows\ToolbarRowRule.cs`, finding `lone-toolbar-button`): on in the WinForms sweep
  (`FinalSweepTests.CheckToolbarRows`), in a new WPF sweep of about 170 windows and user controls (`ToolbarRowsWpfSweepTests`) and in the
  API galleries' audits (`WpfGalleryKit.LoneToolbarButtons`, linked into OpenPmsApiTests), with a self-test of rows made by hand.
- **The CRM module** (`CtrlCrm`): Refresh at the right end of the tab strip (the headers wrap before it); the banner row only while it says
  something; Refresh under the message while the CRM is not there; Open on the contact tabs' last filter row before Add a number. The CRM
  gallery's audit knows a control on a tab strip: an overlap only when a tab header runs under it. Test
  `ToolbarRows_ModuleAtEveryWidth_RefreshOnTheTabStrip_ClearOfTheHeaders`.
- **The CRM contact window** (`FrmCrmContact`): Add to Open PMS... at the right end of the Assigned to / Follow up row where it fits; Save
  note and Put in inbox beside the note box also without the call bar.
- **eForm Defs** (`FrmEFormDefs`): Setup at the right of the description's first line.
- **Setup Wizard, Printer and scanner** (`UserControlSetupWizPrinter`): Set Default Scanner on the Show Select Scanner Window row; the
  layout snapshot written again. The snapshot also takes Etrans Edit's claim number box (331 wide), changed by f2d26a7b8 without it.
- **Known rows** in `Data\sweep-known.tsv`: Security's Add User (a column beside the list), the developer test window `FrmTestCombos`
  and Select Patient's Keyboard (beside the Search by group's title; Open Dental's window; the owner, 2026-12-20: "Leave it").
- **Docs:** [crm.md](../specs/crm.md) (12.4, 12.5.1, 12.5.2, 12.7), [use-the-crm.md](../how-to/use-the-crm.md) and its pictures; the eForms
  how-to's Due when picture.

## Gallery

G-TOOLBAR-ROWS: the CRM gallery's 78 states, the eForms gallery's states, eForm Defs as built and the Printer setup page, before and after,
at 100% and 150%: 194 pictures, 128 changed. Approved by the owner on 2026-12-20, with the rule's limits kept (a button that ends or heads
a group is not a toolbar row; the filtered contact tab's third filter row is acceptable); its 128 after pictures are rows of approved.tsv.
