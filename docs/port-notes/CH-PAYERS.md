# CH-PAYERS: the payers' settings, and payers the practice adds (built)

Design: [clearinghouse-followups.md](../specs/clearinghouse-followups.md), section 5 (the owner's answers of 2026-12-10, section 11:
payers the practice adds are allowed, with Carrier Edit). The API's operations are in the specification the program is pinned to
(OpenPMS-Dental-API `a42e536`, `openapi/clearinghouse.yaml`); the pin does not move. It follows [HELD-CLAIMS](HELD-CLAIMS.md) (the payers'
Send Claims Automatically) and [CH-MAIL](CH-MAIL.md). How-to: [Send claims and check eligibility through the OpenPMS API](../how-to/send-claims-through-the-openpms-api.md),
"Payers".

## Done

- **The client** (`Api/Clearinghouse/ClearinghouseApiClient`): `UpdatePayer(num,eTag,changes,nullFields)` (`updateClearinghousePayer`
  with `If-Match`; the fields cleared are written as `null`, which the generated client checks against the schema's nullable fields:
  `FaxNumber`, `Address`, `TaxId`, `Notes`) replaces `UpdatePayerElectronicClaims` (the grid's check column sends
  `{"ElectronicClaims":...}` through it); `CreatePayer(create,key)` (`createClearinghousePayer`, its own set in `/capabilities`,
  `OperationIdsPayerCreate`: an API without it says so on Add, and Edit works). `operations.txt` lists the operation; `ApiModels.g.cs`
  regenerated (additions only: `ClearinghousePayerCreate`, the operation).
- **The logic** (`Eclaims/OpenPmsApiPayers`): the payer as Edit Payer edits it (`PayerEdit`, from the API's payer and the first carrier's
  address), checked whole before anything is sent (`Validate`: the schema's lengths; the fax number as ten digits, in any common form or
  with a leading 1, sent as E.164 `+1...`; payer IDs letters and digits, at most 20, none twice; a tax ID of nine digits; a state of two
  letters and a ZIP of 5 or 9 digits; no control characters); the update with only the changed fields (`MakeUpdate`; a cleared fax
  number, tax ID or notes, or the carrier's address chosen again, as `null`; the order the offered channels as staff ordered them, then the
  rest of the payer's order unchanged); the create (`MakeCreate`; empty fields left out); `Load`, `Save` (`412`: "Someone changed this payer
  meanwhile. It was reloaded; make your changes again." and the window reads the payer again) and `Create` (one key per window,
  `opms-payer-{guid}`, so Save pressed again after a dropped connection replays). `409` and `422` in the API's words. The log gets payer
  numbers only.
- **Clearinghouse Payers** (`FormClearinghousePayers`): **Add** and **Edit** at the bottom left, a double-click edits; Refresh moved
  beside Close. Carrier Edit is checked before Edit Payer opens and again before Save.
- **Edit Payer** (`FormClearinghousePayerEdit`, new; Add Payer for a new one): the fields of the design's table. A payer the API made keeps
  its name and payer IDs read only; carriers through the program's carrier picker (several); **Use the carrier's address** shows the first
  carrier's complete address from Edit Carrier, or the typed one is sent; **Channel order** with Up and Down (disabled until a payer has
  two ways to reach it); **Channels** read only, each as the API wrote it. Save asks before turning **Send claims automatically** on, as
  the grid does. The API's calls run in a progress window.
- The layout snapshot, the grid's window list (`grid-windows/6.tsv`), the element inventory (`UI-13-inventory.tsv`) and
  [ui-organization.md](../specs/ui-organization.md) #39 have the change.

## Choices where the design left one

- **Add Payer leaves Send claims automatically off** (disabled): the create has no `ElectronicClaims`; Edit sets it once the payer exists.
- **A new payer needs a way to route its claims**: a fax number or an address, and payer IDs or carriers; refused whole before the call.
- **Save with nothing changed closes** without a call.
- **The window reads the carriers' names and the first complete carrier address from the practice database** (the program's carrier
  cache), as the API does from the carriers; the gallery replaces both lookups (no database).

## Tests

- `OpenPmsApiTests`: `PayersApiTests` (11) against `FakeClearinghouseApi`, which applies a payer update as the API does (an absent field
  unchanged, `null` clears; a payer the API made refuses payer IDs with `422`; a payer ID or carrier of another payer is `409`; the fax and
  mail channels follow the fax number and the address) and adds payers (`FakeClearinghouseApi.Payers.cs`): the payer to and from the schema
  (fax forms, the address choice, the order, read-only IDs); validation refused whole; only the changed fields sent with `If-Match`, the
  cleared ones as `null`; `412` reloads; `422` for payer IDs of a payer the API made (never sent by the window); `409` in the API's words;
  create with the window's key, replayed; a taken payer ID's `409`, not served, `403` and not answering on create; `404` on load.
  `HeldClaimsApiTests` (13) and `MailingsApiTests` (15) pass with the new `UpdatePayer`.
- Gallery G-CH-PAYERS, 100% and 150%: Clearinghouse Payers (before and after: Add and Edit), Edit Payer as Add Payer
  (`FormClearinghousePayerEdit`), for a payer the API made (`-ApiPayer`, electronic with the carrier's address) and for a payer the
  practice added (`-AddedPayer`, fax and mail). Edit Payer is new: no before picture. The gallery now paints `UI.ListBox` at the scale's
  dpi, as a screen of that scale does (`DesignSheetWindows.IsPaintedAtDpi`); before, its items stayed at 96 dpi in 150% pictures.
  Approved by the owner on 2026-12-10 (`approved.tsv`, after at 18a929af5).

## Not in this package

`clearinghouse.payer.updated` refreshes Clearinghouse Payers with API-EVENTS ([the design](../specs/clearinghouse-followups.md),
section 7); until then, Refresh.
