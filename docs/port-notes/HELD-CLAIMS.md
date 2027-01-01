# HELD-CLAIMS: held claims, each sent by a person (built)

Design: [held-claims.md](../specs/held-claims.md), the program's side of the OpenPMS API's held deliveries (specification `51454e3`), asked
for by the API's clearinghouse work on the owner's behalf (2026-12-06) and reviewed by it. It follows [CH-API](CH-API.md). How-to:
[Send claims and check eligibility through the OpenPMS API](../how-to/send-claims-through-the-openpms-api.md), "Held claims".

## Done

- **The specification pin** moves to `51454e3`; `listClearinghouseDeliveries`, `sendClearinghouseDelivery`, `listClearinghousePayers`,
  `getClearinghousePayer` and `updateClearinghousePayer` are generated (`tools/api-client/operations.txt`).
- **The client** (`Api/Clearinghouse/ClearinghouseApiClient`): `ListDeliveries(state)` and `ListPayers()` page by page (at most 2000),
  `SendDelivery`, `GetPayer` (with its ETag) and `UpdatePayerElectronicClaims` (If-Match, the one field). Each window's operations are
  checked in `/capabilities` on its own (`CheckServed(set,message)`), so an API without them says so and nothing is sent.
- **The logic** (`Eclaims/OpenPmsApiHeldClaims`, renamed `OpenPmsApiClaimsToSend` by [CH-MAIL](CH-MAIL.md); no window needed): the rows (patient and carrier names from the practice database; the
  API sends numbers only), the send key `opms-dlv{DeliveryNum}-{Electronic|Mail}` (a delivery leaves Held once: a retry replays, a later
  send gets `409 not_held`, shown as "This claim was already sent."), the API's words for `422 channel_unavailable` and for every other
  `409` (with `attachments_incomplete` also which procedures the claim waits for), and the payer setting
  read-then-update with a `412` reloading the row. Send on the delivery's own channel goes as the body `{}` (the transport sends a typed
  body; the API takes `{}` as no body, confirmed by its clearinghouse work).
- **Held Claims** (`FormClaimsHeld`): from a **Held Claims** button in Insurance Claims' toolbar after Get Reports, shown with an API
  address. Show Held or Failed; Send and Send by Mail (ClaimSend), one claim at a time; Failed is read only (until [CH-RETRY](CH-RETRY.md)), with the API's reason as
  written and the line to look on the payer's site first; double-click opens the claim; Refresh and on opening (the program reads no
  API events yet).
- **Clearinghouse Payers** (`FormClearinghousePayers`): from a **Payers** button in Setup > Family/Insurance > Clearinghouses, shown with
  an API address. A click in **Send Claims Automatically** changes the payer's `ElectronicClaims` (CarrierEdit; turning it on asks
  first). The column is empty for payers whose claims the API does not enter on their website, where the setting changes nothing.
- [ui-organization.md](../specs/ui-organization.md) #39; the entry points (`entry-points.tsv`), the grid list and the layout snapshot.

## Tests

- `OpenPmsApiTests`: `HeldClaimsApiTests` (10) against `FakeApiServer` with `FakeClearinghouseApi`'s deliveries and payers
  (`FakeClearinghouseApi.Held.cs`): both lists page by page, Send and Send by Mail with their keys and bodies, a replayed send and a later
  one refused, `422` in the API's words, the operations not served, the rows, the payer setting with If-Match and a `412`. 287 tests, 281
  pass, 6 skipped as before.
- Gallery G-HELD-CLAIMS: Insurance Claims and Clearinghouses before and after, and the two new windows with fictional rows
  (`OPMS_UI_HELD_GALLERY_STATE`, `HeldClaimsGallery`), at 100% and 150%, audited (the texts FitGallery's sample content replaces, the Show
  box's text at the 150% font) before the owner sees it. The owner approved it on 2026-12-07 ("approve gallery"): its eight after
  pictures, drawn at 37006649e, are in `tests/WindowChecksTests/UiApproved/approved.tsv` as G-HELD-CLAIMS.

## Not in this package

Send by Fax, built after it as [HELD-FAX](HELD-FAX.md). Retrying a failed delivery, the payer's other settings, payers the practice adds, the mailings to print, interventions, and the API's
events (design, "Not in this package").
