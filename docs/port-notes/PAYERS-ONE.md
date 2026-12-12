# PAYERS-ONE: one payer list, Clearinghouse Payers (built)

Design: [consistency-fixes.md](../specs/consistency-fixes.md), section 5 (F10), decided with the owner's answers of 2026-12-11 (section 7,
"all recommended"). Uses only the API operations the program already calls (`listClearinghousePayers` with its `Q` and `PayerId` filters,
`getClearinghousePayer`, `updateClearinghousePayer`, `createClearinghousePayer`); the specification pin does not move and the generated client
is not regenerated. No schema change: the Medicaid value is written to Open Dental's `electid` table, its existing columns, and only by
staff's edit. How-to: [Send claims and check eligibility through the OpenPMS API](../how-to/send-claims-through-the-openpms-api.md#payers).

## Done

- **The logic** (`OpenPmsDentalBusiness/Eclaims/OpenPmsApiPayerList.cs`, new): `IsApiDentalClearinghouse` (the API is the default dental
  clearinghouse and this computer has an API address, U8); `GetPayerListWindow` (which window Setup's Payer IDs opens and Search IDs picks
  from); `IsOtherClearinghouseUsed` and `IsPayerIdsButtonShown`; `GetSearch` (the search sent as `Q`, trimmed, at most 100 characters);
  the Medicaid value as the 837 reads it (`IsMedicaid`: a payer ID whose first `electid` row is Medicaid, as `ElectIDs.IsMedicaid` reads
  the cache; `SetMedicaid` for the grid's rows); `GetMedicaidChanges` and `SaveMedicaid` (every `electid` row of the payer's IDs set; a row
  added for an ID with none only to mark it Medicaid, with the payer ID, the payer's name and the OpenPMS API's connection; the other
  computers signalled; a Carrier Edit security log entry with the payer number and IDs); `ValidateMedicaid`, `IsMedicaidSaveNeeded`;
  `GetPickIds` (the picker's IDs); `GetPayerNames` and `ReadPayerNames` (the names beside an electronic ID: the API's payers holding it,
  none for an ID the API does not know yet, `electid`'s when the API does not answer or the ID is not one the API takes).
- **The client** (`ClearinghouseApiClient.ListPayers(q,payerId)`): the list's `Q` and `PayerId` filters (the old `ListPayers()` reads every
  payer); `OpenPmsApiClearinghouseEvents.ReadPayerRows` reads again with the window's search. `ClearinghousePayerRow` carries the payer
  IDs one by one and `IsMedicaid`.
- **Setup > Family/Insurance > Payer IDs** (`FormOpenDental.menuItemPayerIDs_Click`): opens Clearinghouse Payers while the API is the
  dental clearinghouse (Setup permission and its log entry as before); otherwise Open Dental's Payer IDs, as before.
- **Clearinghouse Payers** (`FormClearinghousePayers`): a **Medicaid** column after Payer IDs; a **Search** box (Enter or **Refresh**, which
  moved beside it, reads with `Q`); **Other clearinghouses' payer IDs...** at the bottom left, shown when a medical or eligibility default
  clearinghouse is not the API; the window 70 px wider for the column. As Insurance Plan's picker (`IsSelectMode`): **OK** and **Cancel**,
  a double-click picks, a payer with several IDs asks which, one with none says so; **Use the Payer IDs list** replaces the Payer IDs
  button when the API's payers could not be read (its pick is the picker's); Add and Edit stay.
- **Edit Payer** (`FormClearinghousePayerEdit`): **Medicaid payer** under Send claims automatically, read from `electid` with the payer and
  saved there after the API saved the payer (only when the box changed, or a Medicaid payer's IDs changed); refused with no payer ID.
  Nothing else of the window changed (CH-PAYERCARRIER changes it next).
- **Insurance Plan** (`FormInsPlan`): **Search IDs** opens the picker; the payer names beside the electronic ID come from the API's
  payers, read off the UI thread (a read finished after the ID changed again is dropped), from `electid` when the API does not answer;
  "Electronic ID not found. Continue anyway?" is not asked while the API is the dental clearinghouse (a new ID is fine).
- **Payer IDs** (`FormElectIDs`): while the API is the dental clearinghouse, the line "Claims go through the OpenPMS API: carriers pick
  their payer from Clearinghouse Payers. This list is for other clearinghouses." under the CommBridge box, with **Clearinghouse Payers**;
  otherwise neither, and the grid takes their place as in Open Dental.
- [ui-organization.md](../specs/ui-organization.md) #39 and the new #54; the layout snapshot, the element inventory
  (`UI-13-inventory.tsv`); the how-to's Payers section with its pictures; the release notes.

## Choices where the code differed from the design

- **Payer IDs' Clearinghouse Payers goes back.** With the menu routed and Search IDs picking from Clearinghouse Payers, every way to the
  Payer IDs window while the API is the dental clearinghouse is through Clearinghouse Payers ("Other clearinghouses' payer IDs..." or "Use
  the Payer IDs list"). The line therefore shows whenever the API is the dental clearinghouse (not only "opened another way"), and its
  **Clearinghouse Payers** button closes Payer IDs back to it when opened from it (and opens it otherwise).
- **"Set up" for another clearinghouse** is read as a default: the medical or the eligibility default clearinghouse is not the API.
- **The picker only picks:** a click on Send Claims Automatically changes nothing there; the list changes it.
- **A payer with mixed IDs** (one Medicaid, one not) shows as Medicaid, as its claims to the Medicaid ID are; the box saves all of its IDs
  only when changed.
- **Insurance Plan's window itself does not change**; its gallery picture is the picker.

## Tests

- `OpenPmsApiTests`, `PayersOneTests` (10, the fake API): which window the menu opens (the API as the dental default or not, no
  address); the Payer IDs button in the list and the picker; the search sent as `Q` and kept by the events' read; Medicaid read as the
  837 reads it; the `electid` changes (every row of an ID, a row added only to mark Medicaid, the name bounded); the Medicaid checks; the
  picker's IDs; the payer names by `PayerId` (two payers sharing an ID, an ID the API does not know, an ID it does not take: `electid`
  without a call) and from `electid` when the API does not answer or refuses (403). `FakeClearinghouseApi` filters the payer list by `Q`
  and `PayerId` as the specification does. `PayersApiTests`, `HeldClaimsApiTests` and `ClearinghouseEventsTests` pass unchanged.
- `M2CARRIERTests`, `PayerMedicaidDbTests` (2, the scratch database): a row added for a new ID, read by `ElectIDs.IsMedicaid`, cleared in
  its row, the other computers signalled; every row of an ID changed and only `IsMedicaid`, no row added to clear.

## Gallery

G-PAYERS-ONE, 100% and 150% (FitGallery with `OPMS_UI_HELD_GALLERY_STATE` and `OPMS_UI_PAYERSONE_GALLERY_STATE`, `PayersOneGallery`):
Clearinghouse Payers (before and after: the Medicaid column, Search, Other clearinghouses' payer IDs...), the picker and the picker with the
API not answering (new), Edit Payer (before and after: Medicaid payer), Payer IDs (before and after: its line and button; and without the API
as the dental clearinghouse, as Open Dental has it). The before pictures are from a build of `main` at 77e347774.
