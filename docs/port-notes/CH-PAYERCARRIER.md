# CH-PAYERCARRIER: a payer's address and tax ID come from its carriers (built)

Design: [consistency-fixes.md](../specs/consistency-fixes.md), section 2 (F2), decided with the owner's answers of 2026-12-11 (section 7,
"all recommended"; the API's answer A2: claims follow the electronic ID on each claim, not the carrier). The API part is the specification
change in OpenPMS-Dental-API `0f4313d` (with F6 and `Latest`), and for F2b `9b81d96` (the values in use); the program side is built here. No schema change: `carrier.TIN` exists and is
Open Dental's column. How-to: [Send claims and check eligibility through the OpenPMS API](../how-to/send-claims-through-the-openpms-api.md#payers).

## Done

- **The logic** (`OpenPmsDentalBusiness/Eclaims/OpenPmsApiPayers.cs`): the address and tax ID in use as the API gives them (F2b, below;
  the program's own copy of the rule, `GetCarrierValues`, is gone); `PayerEdit.HasCarriers()` (**Use the carrier's address** and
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

Since F2b the program reads `ClearinghousePayer`'s `AddressInUse`, `AddressCarrierNum`, `TaxIdInUse`, `TaxIdCarrierNum`, `AddressesDiffer`,
`TaxIdsDiffer`, and the feature `CarrierValuesInUse` (which decides whether they are shown, below). Not read: `AddressFrom`, `TaxIdFrom` and
the feature `CarrierValues`. `listClearinghouseDeliveries`' `Latest` and `WorkflowJob.TriggerFrom` belong to
other packages (F1's follow-up, F6).

## Tests

- `OpenPmsApiTests`, `PayerCarrierTests` (12, the fake API): the values in use as the API gives them (F2b, below); a payer with carriers
  shown with no typed values; typed values refused; `Address` and `TaxId` sent
  as null when carriers are added, never a value; the API clearing the own values on gaining carriers, a payer with no carrier keeping its
  typed ones; `422 from_carrier` shown in the API's words; the lines under Carriers; Edit Carrier's payer by `CarrierNum`. `FakeClearinghouseApi`
  filters by `CarrierNum` and answers as the service of `0f4313d` does: `422 from_carrier` for a value sent for a payer with carriers,
  the own values cleared when it gains carriers (with the `payer_values_from_carrier.<PayerNum>` alert when they differed), the Mail
  channel Down when no carrier has a complete address, `AddressFrom`, `TaxIdFrom` and `TaxIdInUse` filled, and the feature
  `CarrierValues` listed. `PayersApiTests` follows the new model.
- `M2CARRIERTests`, `CarrierTaxIdTests` (3) and `CarrierTaxIdDbTests` (1, the scratch database): nine digits parsed, refused otherwise;
  shown `00-0000000`, compared on digits; the log line; saved, found by name and tax ID as an 834 import finds it, logged.

## Gallery

G-CH-PAYERCARRIER, 100% and 150% (FitGallery with `OPMS_UI_HELD_GALLERY_STATE` and `OPMS_UI_PAYERCARRIER_GALLERY_STATE`,
`HeldClaimsGallery`, `PayerCarrierGallery`): Edit Payer (before and after: a payer the API made with one carrier; the payer the practice
added, now with no carrier; new: three carriers, one printed in the office, one with another electronic ID, two tax IDs) and Edit Carrier
(before and after: Tax ID and the line with Payer...; new: no payer yet, and without the API as the dental clearinghouse).

## F2b: the address and tax ID in use from the OpenPMS API (built)

Edit Payer showed a payer's address and tax ID in use as the program worked them out from the carriers (`GetCarrierValues`), a copy of the
service's rule. The specification `9b81d96` (OpenPMS-Dental-API, decision of 2026-12-12) gives them on `ClearinghousePayer`, computed by the
function the service's mail routing uses (`Payers::in_use`, OpenPMS-Dental-API-Service `503604e`), so Edit Payer now shows exactly what the
service uses and the program keeps no copy of the rule.

- **The pin** moves from `0f4313d` to `9b81d96` (`tools/api-client/spec-pin.txt`; `ApiModels.g.cs` regenerated, `--check` passes). Between
  them, both compatible:
  - `01b8bb0` (analytics: metrics 102 to 104, the groupings `BookingChannel` and `PatientKind`, the settings part `Analytics` and
    `GraphicalReportSetup` among `updateSettingValues`' permissions). The program reads no analytics; its settings windows show only the parts
    it has screens for (`ApiSettingsParts`), so `Analytics` is not shown; the new permission only adds a name to a 403's text. In the client:
    the permission string of `updateSettingValues`.
  - `9b81d96` (`AddressInUse`, `AddressCarrierNum`, `TaxIdCarrierNum`, `AddressesDiffer`, `TaxIdsDiffer`, read only; feature
    `CarrierValuesInUse`). Additive.
- **The logic** (`OpenPmsApiPayers`): `PayerInUse` holds the API's values as read, nothing worked out (`GetInUse`, given whether the
  capabilities list the feature `CarrierValuesInUse` for `/clearinghouse/payers`: `ClearinghouseApiClient.IsCarrierValuesInUseServed`,
  `OpenPmsApiPayers.IsInUseServed`, read with the payer); `GetInUseShown` gives
  them only while the window's carriers are the ones the API saved; `GetCarrierToEdit`; `IsUnchanged`. `GetCarrierValues`,
  `PayerCarrierValues`, `IsCarrierAddressComplete` and the program's address comparison are gone; `FromPayer` takes the API's payer only.
  `GetAddressText` and `GetTaxIdText` only word the API's values: "From" the carrier `AddressCarrierNum` / `TaxIdCarrierNum` names (its name
  from the practice database), with the differing wording when `AddressesDiffer` / `TaxIdsDiffer` is true (unchanged).
- **Edit Payer**, a payer with carriers: the address boxes show `AddressInUse`, read only, empty with "No carrier of this payer has a complete
  address: set it in Edit Carrier." when it is null; the tax ID box `TaxIdInUse`. **Edit Carrier...** opens the carrier `AddressCarrierNum`
  or `TaxIdCarrierNum` names. A payer with no carriers is unchanged; so are the lines under Carriers (they come from the carrier rows: the
  electronic ID and Send Electronically, not the rule in use).

Choices (none asked; each the one closest to "show what the service uses, never recompute"):

- **Carriers chosen, not saved yet** (Carriers... in Edit Payer, or Add Payer with carriers): the API's values describe the saved carriers,
  so the boxes are empty, **Edit Carrier...** is hidden, and the lines say "The address in use with these carriers is shown after Save." and
  "The tax ID in use with these carriers is shown after Save." Choosing the saved carriers again shows the API's values again.
- **After Edit Carrier... closes with OK** the payer is read again (`getClearinghousePayer`) and its values in use shown, the window's edits
  kept. The new ETag is taken only when nothing the window edits changed meanwhile (`IsUnchanged`: no update would be sent); otherwise the old
  one stays and Save says someone changed the payer. If the read fails, the API's words are shown and the values stay as they were.
- **The API names no carrier** (none has a complete address, none has a tax ID, or an older service): **Edit Carrier...** opens the
  payer's first carrier as the window lists them (the API's `CarrierNums` order), a way in to set it, not a value worked out.
- **A service older than `9b81d96`** (its capabilities do not list `CarrierValuesInUse`, as service `cf674f6`; the feature decides, not
  null fields; capabilities that cannot be read count as not listing it): for a payer with carriers the address boxes stay empty and the line
  says "The address in use is shown once the OpenPMS API is updated."; the tax ID box shows `TaxIdInUse` (there since `0f4313d`) with "Its
  carrier is shown once the OpenPMS API is updated.", or, without it, "The tax ID in use is shown once the OpenPMS API
  is updated." Nothing is worked out in their place.

Tests: `PayerCarrierTests` (12): the values in use as the fake API gives them, the carriers differing and not, none (Edit Carrier... on the
first carrier); the service's rule (a nine-digit ZIP complete, addresses compared without case or spacing and without the name, tax IDs
without hyphens, no difference for a payer with no carriers); carriers not saved shown after Save; an API without `CarrierValuesInUse` said
so whatever its fields hold (and one before `0f4313d`); the read after Edit Carrier taking the ETag only when nothing the window edits
changed. The fake (`FakeClearinghouseApi`) has the carriers of the practice database (`ListCarriers`) and fills the fields as service
`503604e`'s `Payers::in_use` does: `AddressInUse` the first carrier by `CarrierNum` with a complete address (a name, a street line, a city, a
two-letter state, a ZIP of 5 or 9 digits), null when none is, the payer's own for one with no carriers; `TaxIdInUse` the first nine-digit
tax ID; `AddressCarrierNum` and `TaxIdCarrierNum` null when the value is the payer's own or there is none; `AddressesDiffer` over the complete
addresses' street lines, city, state and ZIP (whitespace collapsed, case ignored); `TaxIdsDiffer` over the non-empty tax IDs without hyphens
and spaces (one not nine digits counts); both false with no carriers. It lists the feature `CarrierValuesInUse`;
`IsCarrierValuesInUseServed` false answers as service `cf674f6` (spec `0f4313d`).

Gallery G-CH-PAYERCARRIER-2 (100% and 150%, `HeldClaimsGallery`'s payer states, the fictional payers now carrying the API's values in use):
`payer-edit-api`, `payer-edit-carriers` and `payer-edit-added` as before; new `payer-edit-unsaved` (a carrier chosen, not saved) and
`payer-edit-older-api` (a service without `CarrierValuesInUse`).
