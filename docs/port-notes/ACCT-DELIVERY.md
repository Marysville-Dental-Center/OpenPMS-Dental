# Port note: ACCT-DELIVERY, a claim's delivery in the Account

Design: [account-claim-delivery.md](../specs/account-claim-delivery.md). Asked for by staff and approved by the owner on 2026-12-22; the wording for a claim the payer may already hold came from the API's session.

## What changed

- `AccountClaimDelivery` (new, `OpenPmsDentalBusiness/Eclaims`): which rows of the account table are asked for, what a row says for a delivery, and the read, without a window.
- `ControlAccount.ClaimDelivery.cs` (new): the read off the UI thread at the end of `FillMain`, again on `clearinghouse.delivery.*` while the module is shown, and the rows changed in place. A list at its end stays at
  its end when a row gets longer. A new sign-in's event stream is subscribed to when the module next fills.
- `ControlAccount.FillMain`: the Description cell of a claim takes its words from it. `AccountModules` is unchanged, so statements are too.
- `ClaimDeliveryState.IsMayBeWithPayer`: Claims to Send's rule (`OpenPmsApiClaimsToSend.IsMayBeWithPayer`), read with the delivery.

## Tests

- `OpenPmsApiTests.AccountClaimDeliveryTests` (6): each line of the design's table, the lines left as today, the claims asked for, the read against the fake API, an API that does not answer.
- `FB2Tests.AccountClaimDeliveryDbTests`: the module on the scratch database: the rows' words, the selection and the scroll position kept, the account's data without the words, an answer for another patient dropped, a
  refresh that shows them at once.
- `UiRefreshTests.AccountClaimDeliveryGallery` (opt-in): the pictures.
