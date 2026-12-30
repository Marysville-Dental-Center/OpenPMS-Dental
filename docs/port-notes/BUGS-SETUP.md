# BUGS-SETUP: the setup lists' bugs, fixed in the program or left to the API's own code

The owner, 2026-12-22: "fix all bugs as you find them", then "avoid fixing bugs twice, but they do need to be fixed in the end". The bugs are those of section 9 of
[api-setup-lists-1.md](../specs/api-setup-lists-1.md) (P1) and [api-setup-lists-2.md](../specs/api-setup-lists-2.md) (P2); each entry there says exactly what the program does now, or what
the API must do. P1 14 and P2 3 are one bug. P1 23 is the insurance track's.

## Fixed in the program

| Bug | What changed | Files | Test (`tests/ODOPTSTests` unless named) |
|---|---|---|---|
| P1 1, 27 | an auto note's sheet fields are found by its whole number; Sheets signal; a deleted note no longer stops a sheet or its field from opening | AutoNotes, SheetFieldDefs, FormAutoNoteEdit, FormSheetDefEdit, FormSheetFillEdit, FormSheetFieldInput | `AutoNoteDelete_FindsTheFieldsOfThatNoteOnly`, `AutoNoteNumberOfAFieldValue_...` |
| P1 2 (window) | a refused delete of a definition keeps the window and the row | FormDefEdit | none: the path ends in a message box |
| P1 3 | DefEdit asked for the Setup Wizard's Definitions page and for New... in Capture settings | FormSetupWizard, CaptureSettingsModel | `ImagingCaptureTests.DisplaySettingsTests.CaptureSettings_New_...`; the wizard: none, a message box |
| P1 4, 5 (window) | blockout types and image categories follow the hide rules; the task attachment preference is cleared only with the save | FormDefEditBlockout, FormDefEditImages | the rules' own code (`DefL.CanHideDef`) is unchanged; the call: none, a message box |
| P1 8, 25 | a county's case can be corrected, a blank name refused; renaming an unnamed county leaves the patients without one alone; a refused name no longer reaches Delete | Counties, FrmCountyEdit | `CountyName_...`, `CountyWithoutANameRenamed_...` |
| P1 9 | a custom word needs a letter or digit | DictCustoms, FormSpellCheck | `CustomWord_OnlyPunctuationIsNoWord` |
| P1 12, 22, 26 | Import and moving an auto note ask the permission; a category goes under one whose name starts with its own; a move writes the category alone | FormAutoNotes, AutoNotes | `AutoNoteMovedToACategory_...`, `AutoNoteCategory_...`; the permission: none, a message box |
| P1 13, 28 | an automation and its conditions are saved together | Automations, FormAutomation, FormAutomationEdit, FormAutomationConditionEdit | `AutomationWithItsConditions_...`, `AutomationConditionWindow_...` |
| P1 14 = P2 3 | a renamed patient field's super family column follows | DisplayFields, FormPatFieldDefEdit | `PatientFieldRenamed_...`, `PatientFieldWindow_Rename_...` |
| P1 15, 16 | Quick Paste writes at Save only, in one save, in the order shown | QuickPasteCats, FrmQuickPaste | `QuickPasteSaved_...` |
| P1 17 | a condition's second value is checked before the stored rows go | RequiredFieldConditions, FormReqFieldCondEdit | `RequiredFieldConditions_...` (2) |
| P1 18 | a merged image category: everything that files images in it follows | Defs, ClaimAttachImageCats, FormImageCatMerge | `ImageCategoriesMerged_...`, `FoldersShownForClaims_...` |
| P1 19 | a claim tracking status in a claim's history, and an ERA payment type, cannot be deleted | Defs | `ClaimTrackingStatusInTheHistoryOfAClaim_...`, `InsurancePaymentTypeOfTheEraPreferences_...` |
| P1 20 | a remote-desktop client's printers are copied whole | Computers | `RemoteDesktopClient_...` |
| P1 21 | Delete on an unsaved piece of equipment closes | FormEquipmentEdit | `EquipmentWindow_...` |
| P1 24 | Hide moves the treatment plan prepayment type as Edit does | Defs, DefL, FormDefEdit | `UnearnedTypeForTreatmentPlansHidden_...` |
| P2 1 | a program property keeps its high security; an encrypted value stays encrypted whatever its name | FormProgramProperty, FormProgramLinkEdit, ProgramProperties | `HighSecurityProperty_...`, `EncryptedPropertyNotNamedAPassword_...` |
| P2 2 | only the last CareCredit field of its type is kept from deletion | PatFieldDefs, FormPatFieldDefEdit | `CareCreditField_...` |
| P2 4 (name), 20 | a blank or taken patient field name is refused, also for a new field; a refused save changes nothing in the list | PatFieldDefs, FormPatFieldDefEdit | `PatientFieldName_...` |
| P2 5, 19 | closing Appointment Fields writes the order alone; a refused name changes nothing | ApptFieldDefs, FormApptFieldDefs, FrmApptFieldDefEdit | `AppointmentFieldsClosed_...`, `AppointmentFieldOrder_...` |
| P2 6 (override) | a new link's path override is kept | FormProgramLinkEdit | `NewProgramLink_...` |
| P2 7 | Rename and Revert of a wiki list ask WikiListSetup | FormWikiListEdit, FormWikiListHistory | none: a message box |
| P2 8, 18 | wiki pages: the date after an archive, a colleague's edit kept by a rename and by a new linked page, links back to the saved page, a page under a title used meanwhile | WikiPages, FormWiki, FormWikiEdit | `WikiBugTests`, five under Pages |
| P2 9, 16 (failure), 21 | wiki lists: pick lists and hidden columns in the history, the rename's comparison, `_` in names, columns added elsewhere, a revision that cannot be read | WikiLists, WikiListHists, FormWikiListHeaders, FormWikiListHistory | `WikiBugTests`, six under Lists |
| P2 10, 11 | the default lists' codes 33132, 79602, D2161 and Canada's Amalgam button; no existing row is changed | AutoCodes, ProcButtons, ProcButtonQuicks | `DefaultLists_...` |
| P2 12 | X-Charge's Auth Key is stored `osd1$`; a plain one is still read | ProgramProperties, FormXchargeSetup | `XChargeAuthKey_...` |
| P2 13 | XDR setup opens on the user's clinic, and without a toolbar button | FormXDRSetup | `XdrSetup_...` |
| P2 14 | HL7: a message without segments and a new header segment no longer crash, nor does their Delete | HL7DefMessages, HL7DefSegments, FormHL7DefMessageEdit, FormHL7DefSegmentEdit | `Hl7MessageAndSegment_...` |
| P2 22 | two Middle Tier calls return | PatFieldPickItems | none: dead code |

## Afterwards: who uses it

2026-12-27, found while the setup windows' reads were compared. No schema change, no layout change, no new text.

| Fault | Now | Files | Test (`SetupUseCountsTests`) |
|---|---|---|---|
| Hiding a fee schedule asks when insurance plans use it, but counted only plans that have it as their own or as their copay schedule | also as out of network or manual blue book schedule; each plan once | InsPlans | `FeeSchedHidden_...` |
| Merge Referrals said to how many patients the referral is attached, and counted the attachments | each patient once | Referrals | `ReferralsMerged_...` |
| Edit Medication named a patient once for each entry of the medication, or of the allergy that belongs to it, in no order | each patient once, by name | Medications, Allergies | `MedicationPatients_...`, `AllergyPatients_...` |

2026-12-29, found while the cases for the automations' conditions were written (`Automations.IsMet`, `tests/ODOPTSTests/AutomationCases.json`; `Corrected` in a case says what it did before). Test: `AutomationCasesTests`.

| Fault | Now |
|---|---|
| Insurance Not Effective was met by primary coverage without a last day, which is most of it | such coverage goes on |
| "Equals" told capitals apart for a sheet, a problem, a medication, an allergy and a lab result | capitals play no part, as for the other fields, nor do blanks around the text |
| "Contains" with an empty value was met by every text (only in old rows: the window asks for a value) | an empty value is never met |
| A patient without a birth date counted as 0 years old, so "Age less than" was met | without a birth date no age is met |
| A code after a comma and a blank was never found (only in old rows: the window refuses blanks) | blanks around a code play no part |
| An unknown field, and for Needs Sheet an unknown comparison or an empty value, counted as met (only in rows of another version) | never met |

Two cases have an open question (`OpenQuestion`): a medication that was stopped counts, and one with only a description doesn't. They are as they were.

The counts of the first table stay in the program until the setup windows read through the OpenPMS API, which then follows the same rules.

## Fixed in the API, not in the program

Minor, and only in saving code the API's operation replaces; the entry in section 9 says what the operation does.

| Bug | The API |
|---|---|
| P1 2 (log) | `deleteDefinition` writes "Definition deleted: ..." |
| P1 5 (signal), 6, 7 | Prefs with a definition save that changes a preference; Defs for the bridge's category; Letters, Languages, AutoNotes for letters, translations and prompts |
| P1 10, 11 | a letter merge's fields and a pharmacy's clinic links go with it |
| P2 4, 6 (rows) | a patient field's pick list items and a program link's properties go with it; a cancelled new field writes none |
| P2 15, 16 (signal) | Views after a procedure colour; Wiki after any change of a list's columns, name or existence |
| P2 17 | one colon after the log text's prefix |

## Not a bug

None: every entry was found in the code as described.

## Left, and why

- A device's category for 16-bit originals (`RawCategory`) is not moved by the image category merge: it is under the capture settings' check, so it is changed in Capture settings.
- The pick list of a patient field is still saved as its items are edited (question 1 of P2, section 10).
- An existing office's default auto codes and buttons are not changed; a reset gives the right ones.

## Tests

- **New:** 43 tests in `tests/ODOPTSTests` (`SetupListBugTests`, `SetupListBug2Tests`, `WikiBugTests`), on its scratch database, which the run drops; one more check in
  `ImagingCaptureTests.DisplaySettingsTests`.
- **Failing first:** with the fixes taken out of the code once, 30 of the 43 failed. The other 13 pass either way or test only a method that is new: `PatientFieldName_...`, `AppointmentFieldOrder_...`,
  `AutoNoteNumberOfAFieldValue_...`, `AutoNoteMovedToACategory_...`, `AutoNoteCategory_...`, `FoldersShownForClaims_...`, `CustomWord_...`, `AutomationWithItsConditions_...`,
  `RequiredFieldConditions_...` (2), `EquipmentWindow_...`, `MissingPagesMade_...`, `ListRenamed_...`.
- **Gate** (2026-12-22): the full build with analyzers, then 39 suites: 7,130 tests, 6,922 passed, 207 skipped, 1 failed. The failure is
  `ProjectFileTests.DirectWrites_AreExactlyThoseOfTheList_WhichOnlyGetsShorter`: the direct writes added and removed here are not in `tests/ProjectFileTests/DirectWriters.tsv` yet, which is written anew once
  for all the bug tracks.
- **Not tested by a run:** the paths that end in a message box (the permissions asked in windows, the hide rules in the two definition windows, the refused delete). `WindowChecksTests` ran 31 of 79 and
  `UiRefreshTests` 476 of 590; the rest are skipped in this mode.

## For the release notes

- Deleting an auto note no longer deletes the form fields of other auto notes.
- Cancel in Edit Automation and in Quick Paste Notes now really cancels; new quick paste notes stay where you put them.
- A renamed patient field keeps its column in the super family list.
- Closing Appointment Fields no longer undoes what another computer just added or changed.
- A required field's condition is kept when the second date or age is refused.
- Merging two image categories: letters, mounts and forms now save to the category that stays.
- A claim tracking status that is in a claim's history can no longer be deleted.
- A county's name can be corrected in upper and lower case, and must not be blank.
- Wiki: renaming a page keeps a colleague's latest edit; reverting a list brings back its pick lists and hidden columns, and needs the wiki list setup permission, as renaming does.
- A program link's protected settings stay protected after they are edited, a new link keeps this computer's path, and X-Charge's Auth Key is stored encrypted.
- XDR setup opens on your own clinic.
- The default procedure buttons and auto codes had three wrong codes and, in Canada, no Amalgam button; a reset now gives the right ones.
