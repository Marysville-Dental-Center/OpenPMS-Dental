# CH-PAYERCARRIER: a payer's address and tax ID come from its carriers (built)

Design: [consistency-fixes.md](../specs/consistency-fixes.md), section 2 (F2), decided with the owner's answers of 2026-12-11 (section 7,
"all recommended"; the API's answer A2: claims follow the electronic ID on each claim, not the carrier). The API part is the specification
change in OpenPMS-Dental-API `0f4313d` (with F6 and `Latest`); the program side is built here. No schema change: `carrier.TIN` exists and is
Open Dental's column. How-to: [Send claims and check eligibility through the OpenPMS API](../how-to/send-claims-through-the-openpms-api.md#payers).

## Done

- **The logic** (`OpenPmsDentalBusiness/Eclaims/OpenPmsApiPayers.cs`): `PayerCarrierValues` and `GetCarrierValues(listCarriers)` (the
  address used: the first carrier by `CarrierNum` with a complete address, as the API mails; the tax ID used: the first with a nine-digit
  `TIN`; whether the carriers' tax IDs differ); `PayerEdit.CarrierValues` and `HasCarriers()` (**Use the carrier's address** and
  `IsCarrierAddress` are gone); `FromPayer` shows the payer's own address and tax ID only for a payer with no carrier; `Validate` refuses a
  typed address or tax ID for a payer with carriers ("A payer with carriers takes its claims address and tax ID from its carriers: change
  them in Edit Carrier.") and checks a typed address only when one is typed; `MakeUpdate` and `MakeCreate` send `Address` and `TaxId` as
  null for a payer with carriers, never a value; `GetAddressText`, `GetAddressNote`, `GetTaxIdText`, `FormatTaxId`; `GetCarrierNotes` (the
  lines under Carriers: claims follow the electronic ID, the carriers whose claims or secondary claims are printed in the office, Edit
  Carrier's **Send Electronically**; `GetNotSentElectronically`); `GetCarriersAddedQuestion` and `ClearTypedValues`.
- **Edit Payer** (`FormClearinghousePayerEdit`): a read-only box of lines under **Carriers**; the claims mailing address group says "A claim is
  mailed to its own carrier's address." with **Edit Carrier...**, a line naming the carrier the address comes from (and that the carriers'
  addresses differ, when they do; or that none is complete, the boxes then empty, as the API shows Mail Down), and the address boxes filled
  read only with the carriers' address in use (the first complete one by `CarrierNum`); **Tax ID** shows the carriers' read only with **Edit Carrier...** and a line naming the
  carrier it comes from (and that the carriers differ, when they do). **Edit Carrier...** opens Edit Carrier for the carrier the value comes
  from and shows the values again when it closes. Choosing carriers for a payer with a typed address or tax ID asks first (OK clears them,
  Cancel keeps the old carriers). A payer with no carrier types both, as before. The window is 156 px taller.
- **Edit Carrier** (`FormCarrierEdit`, Open Dental's window, U11): a **Tax ID** box beside Electronic ID (`carrier.TIN`, shown `00-0000000`,
  nine digits; `Carriers.TryParseTin`, `FormatTin`, `IsSameTin`, compared on digits as `Carriers.GetByNameAndTin` finds the carrier for an
  834 import); logged like the carrier's other fields (`Carriers.GetTinLogLine`). Under **Send Electronically**, while the API is the dental
  clearinghouse and this computer has an API address, the line "Claims sent electronically go to the OpenPMS API, which sends each one
  electronically, by fax or by mail as the payer's channel order says." with **Payer...** (Edit Payer for the payer that serves the carrier),
  or "No payer serves this carrier yet: ..." (`OpenPmsApiCarrierPayer`, `FormCarrierEdit.Payer.cs`). Otherwise the line is not there and
  the rows under it move up, as Open Dental has the window. **Send Electronically** itself is unchanged (linked, not merged).
- **The client** (`ClearinghouseApiClient.ListPayersForCarrier`): `listClearinghousePayers` with `CarrierNum` (in the specification since
  CH-PAYERS).
- [ui-organization.md](../specs/ui-organization.md) #55; the layout snapshot, the element inventory (`UI-13-inventory.tsv`), Edit Carrier's
  hand layout; the how-to's Payers section and its picture; the release notes.

## Choices where the code differed from the design

- **Tax ID's source on its own line.** The design's `00-0000000 (from Sample Dental Plan)` is the box and a line under it ("From Sample
  Dental Plan."), so the box keeps its width and the differing-tax-ID sentence fits.
- **The lines under Carriers are always there:** with carriers they begin "Claims follow the electronic ID on each claim." (A2), then one line
  per carrier whose electronic ID no payer ID of this payer holds, and one per carrier printed in the office; with none, "No carriers: the
  claims address and tax ID are typed here."
- **The address and tax ID lines are always shown:** with carriers, "A claim is mailed to its own carrier's address." and the carrier the
  address comes from; without, "This payer has no carriers: type its claims address below.", "A payer with carriers takes its address from
  them." and, under Tax ID, "A payer with carriers takes its tax ID from them."
- **The address boxes show the carriers' address read only,** as the tax ID box does (gallery audit, 2026-12-12): the design's single line
  with the address read as missing data beside empty boxes.
- **Edit Carrier's line is read off the UI thread after Load** (the CH-DELIVERY pattern); **Payer...** shows only when a payer serves the
  carrier. A new carrier shows the no-payer text without a call. Opened from Edit Payer, **Payer...** is hidden (that payer's window is
  under it), and Edit Payer opened from Edit Carrier hides its **Edit Carrier...** buttons.
- **A tax ID Edit Carrier did not change is kept as stored,** even when it is not nine digits (an older 834 import's); a changed one must be
  nine digits.
- **No capability check.** Nothing new is gated on the feature `CarrierValues`: the program sends nothing a service before the
  specification's `0f4313d` would take differently (a null address is the carriers', a null tax ID falls back to theirs), and the area
  switches with its release (CLAUDE.md). An older service keeps a payer's own values it already has until the service of `0f4313d`
  (OpenPMS-Dental-API-Service `cf674f6`) clears them at its start.
- **An own value the API still holds for a payer with carriers** (before the service clears them) is neither shown nor sent; the API's
  `payer_values_from_carrier` workflow alert lists it.

## The specification's fields not used

`ClearinghousePayer.AddressFrom`, `TaxIdFrom` and `TaxIdInUse` and the feature `CarrierValues` are not read: the program computes the same
from the practice database, as the design says. `listClearinghouseDeliveries`' `Latest` and `WorkflowJob.TriggerFrom` belong to other
packages (F1's follow-up, F6). The client is regenerated at the pin `0f4313d` with them.

## Tests

- `OpenPmsApiTests`, `PayerCarrierTests` (8, the fake API): the carrier values (the first complete address and nine-digit tax ID by
  `CarrierNum`, the carriers differing); a payer with carriers shown with no typed values; typed values refused; `Address` and `TaxId` sent
  as null when carriers are added, never a value; the API clearing the own values on gaining carriers, a payer with no carrier keeping its
  typed ones; `422 from_carrier` shown in the API's words; the lines under Carriers; Edit Carrier's payer by `CarrierNum`. `FakeClearinghouseApi`
  filters by `CarrierNum` and answers as the service of `0f4313d` does: `422 from_carrier` for a value sent for a payer with carriers,
  the own values cleared when it gains carriers (with the `payer_values_from_carrier.<PayerNum>` alert when they differed), the Mail
  channel Down when no carrier has a complete address, `AddressFrom`, `TaxIdFrom` and `TaxIdInUse` filled, and the feature
  `CarrierValues` listed. `PayersApiTests` follows the
  new model.
- `M2CARRIERTests`, `CarrierTaxIdTests` (3) and `CarrierTaxIdDbTests` (1, the scratch database): nine digits parsed, refused otherwise;
  shown `00-0000000`, compared on digits; the log line; saved, found by name and tax ID as an 834 import finds it, logged.

## Gallery

G-CH-PAYERCARRIER, 100% and 150% (FitGallery with `OPMS_UI_HELD_GALLERY_STATE` and `OPMS_UI_PAYERCARRIER_GALLERY_STATE`,
`HeldClaimsGallery`, `PayerCarrierGallery`): Edit Payer (before and after: a payer the API made with one carrier; the payer the practice
added, now with no carrier; new: three carriers, one printed in the office, one with another electronic ID, two tax IDs) and Edit Carrier
(before and after: Tax ID and the line with Payer...; new: no payer yet, and without the API as the dental clearinghouse).
