# Port note: THREE-SETTINGS, the program's part of three settings made to work

Design: [settings-made-to-work.md](../specs/settings-made-to-work.md), whose four choices the owner answered on 2026-12-24, each as recommended. They are bug 14 of [api-preferences.md](../specs/api-preferences.md#6-bugs-found).

| Setting | Now |
|---|---|
| Show Site (Main Window - General) | The box counts. The site is in the main window's title with the box on, Public Health on, and a site that has a description |
| The text that confirms an opt-out (Family - General) | New words. Greyed until the patients area is the OpenPMS API's, which sends the text. After a save staff are told when it did not go |
| Signed payment plans as PDF (Account - Payments) | Not shown until patients can sign a payment plan on a tablet or in the portal. The stored value stays |

## Show Site

- **One function**, `PatientL.GetTitleSite`, for both titles (`GetMainTitle`, and `GetMainTitleSamePat` of the update countdown). A site that was deleted, or has no description, leaves no lone " - ".
- **The title is made anew** when the preferences are read again: after a save on this computer (`RefreshLocalDataPostCleanup`) and after another computer's signal (`ProcessSignalODs`), without choosing the patient again. The same goes for the
  other settings of the title.
- **Fork step 2026122410** (`db/migrations/2026122410_title_bar_show_site.sql`) ticks the box once where Public Health is on and a patient who is not deleted has a site with a description, so nobody loses the sites they see today. It looks whether
  its level is recorded: run again by hand, it does not give the tick back to a practice that took it away. A new database has no patients: nothing changes there. No table or column changes.
- A practice with Public Health off no longer sees a site in the title: sites are hidden in Edit Patient as well.
- **Adoption:** the row check allows this one change of `TitleBarShowSite` and names it (`AdoptionRowCheck`; [runbook](../admin/adoption-runbook.md)).

## The text that confirms an opt-out

- The program sends nothing and asks nothing. The answers of `savePatientEdit` and `createCommOptOut` have `OptOutText` (`State`, `Reason`, `TextNum`; the client at specification `ecfd239`). `OptOutTexts.GetMessage` has the words of the design;
  `OptOutTextL` shows them after Save in Edit Patient and after "Asked not to be texted?" in Calls and Texts. `NotDue`, `Sent` and an answer without the field say nothing. A reason the program does not know gives the sentence without a reason,
  and a state it does not know reads as `Unknown`, which says not to send another.
- No window of the program turns Text OK from Yes to No through `updatePatient`: the third save has no message here.
- **The box** is greyed unless the API saves Edit Patient (the patients area) and lists the feature `OptOutText` on `/comm/optouts`. Greyed, it has the tip "Needs the OpenPMS API.", which the group around it shows, since a greyed box gets no mouse. Its
  stored value stays.
- **The service sends the text** at `9cc367a98` (`crates/api/src/routes/comm/opt_out_text.rs`; read on 2026-12-25, not run): each row of the design's table and its eight conditions hold, the words are those of the answer to a STOP, and every
  reason it gives has its words in `OptOutTexts`. The other two settings are saved by it and do nothing there, as designed.
- **Waiting:** the service lists the feature with the release of the program that is ready for it, and the patients area is not switched on, so the box is greyed everywhere.

## Signed payment plans as PDF

The box is hidden in the designer, and the rows below it move up, with the Unearned Income group. The line of an old charge logic and the box Hide "Due Now", of which only one ever shows, now share a row: the empty row there was before is gone too. Nothing
else changes: a plan signed at the desk is filed as a PDF as before, box or no box. The box comes back, with the words of the design's
section 3, when the signing is built.

## Tests

- `tests/ODOPTSTests/ThreeSettingsTests.cs`: the design's table for the title, both titles alike, the title made anew, the greyed box and its tip, the hidden box and its value.
- `tests/OpenPmsApiTests/OptOutTextsTests.cs`: the message for each state and reason, and the two saves whose text failed, which are saved.
- `tests/ForkMigrationTests/TitleBarShowSiteStepTests.cs`: the step with and without public health and sites, a deleted patient, a second run, a new database.
- The pictures: `tests/ODOPTSTests/ThreeSettingsGallery.cs` (`OPMS_THREE_SETTINGS_GALLERY`), G-THREE-SETTINGS: Setup > Preferences opened on a scratch database, and the main window's title bar as the program paints it, at 100% and 150%. The before
  pictures are made by the same file with the code before the change.

## Tests run

Gate of 2026-12-24, a full build with analyzers and 13 suites; one new test failed on its own made-up patient, was corrected, and its suite was run again. In all 4,309 tests, 4,185 passed, 124 skipped, none failed: `OpenPmsApiTests` 2,413, 24 skipped of
2,437, `UiRefreshTests` 507, 93 skipped of 600, `ODOPTSTests` 282, `BPAYTests` 229, `ForkMigrationTests` 173, 2 skipped of 175, `ProjectFileTests` 171, 1 skipped of 172, `NoHqTests` 147, `BSHELLTests` 91, `SignatureTests` 55, `M2PAYWTests` 33,
`P262SchemaTests` 30, 4 skipped of 34, `FORKSETTests` 27, `InitSqlTests` 27.

Not tried: a real save whose text did or did not go (the service does not send it yet), the title in the running program, and the adoption rehearsal with the new step (`tools/AdoptionValidation` was built, not run).

**The shared row and the pictures of the windows as they run**: a full build and 5 suites on 2026-12-24: 1,236 tests, 1,140 passed, 96 skipped, none failed: `ODOPTSTests` 283, 2 skipped (the pictures, made on request) of 285, `UiRefreshTests` 506, 93
skipped of 599, `ProjectFileTests` 171, 1 skipped of 172, `NoHqTests` 147, `M2PAYWTests` 33.
