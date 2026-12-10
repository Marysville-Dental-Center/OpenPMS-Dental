# HELD-FAX: Send by Fax in Held Claims (built)

Design: [held-claims.md](../specs/held-claims.md), section 7, the program's side of the OpenPMS API's claim faxing (OpenPMS-Dental-API-Service
`c9dae57`, faxes `537f128`; no change to the specification, pinned at `51454e3`), reviewed by the API's clearinghouse work on 2026-12-07.
It follows [HELD-CLAIMS](HELD-CLAIMS.md). How-to: [Send claims and check eligibility through the OpenPMS API](../how-to/send-claims-through-the-openpms-api.md),
"Held claims".

## Done

- **The logic** (`Eclaims/OpenPmsApiHeldClaims`, renamed `OpenPmsApiClaimsToSend` by [CH-MAIL](CH-MAIL.md)): each held row keeps its delivery's `PayerNum`; `SetFax` marks it from the payer's `Fax`
  channel (a payer has at most one): `HasFax`, and `IsFaxOk` when the channel is `Ok` with `Claims837` (the API's own test). `GetFaxRefusal`
  gives what a click says instead of sending: the channel's `StateDetail` as the API wrote it (for example that faxing is not turned on at
  the practice), a general line when it wrote none, or that the payer has no fax channel. The send is `Send` with `ChannelFax`: the body
  `{"Channel":"Fax"}`, the key `opms-dlv{DeliveryNum}-Fax`.
- **Held Claims** (`FormClaimsHeld`): **Send by Fax** after Send by Mail (Refresh moves right). Showing Held, the window reads the payers
  once per refresh (`listClearinghousePayers`; when they cannot be read, the log says so and no claim offers fax). The button is enabled
  for a selected held claim whose payer has a fax channel; a click checks ClaimSend, then sends or shows the reason. After a fax the window
  says "The claim is being faxed to the payer." and refreshes; the claim has left Held (the API moves its held parts to fax in the same
  request, so a second send of any kind is "already sent"). The line over the grid names Send by Fax.
- **Failed** shows a failed fax's reason as the API wrote it, as for every channel. **Clearinghouse Payers** is unchanged: it lists the fax
  channel with its state already.
- The layout snapshot and the element inventory (`UI-13-inventory.tsv`) have the new button.

## Tests

- `OpenPmsApiTests`: three tests in `HeldClaimsApiTests` against `FakeClearinghouseApi`, whose Send now takes Fax only when the delivery's
  payer has a Fax channel `Ok` with `Claims837`, as the API: the rows from the payers' fax channels (`Ok`, `Disabled` with and without a
  detail, none, a payer not listed, payers not read); Send by Fax's body, key and the claim leaving Held, then Send by Mail "already sent";
  the API's `422` in its words with nothing sent. 290 tests, 284 pass, 6 skipped as before.
- Gallery G-HELD-FAX: Held Claims before (the approved G-HELD-CLAIMS picture) and after, at 100% and 150%, the first claim's payer taking
  faxes and selected so the button shows enabled; audited (the line over the grid wraps to two lines and fits at both sizes) before the
  owner sees it. The owner approved it on 2026-12-07 ("Gallery approve"): its two after pictures, drawn at 420b80e1e, are in
  `tests/WindowChecksTests/UiApproved/approved.tsv` as G-HELD-FAX.

## Not in this package

A fax part's progress (Pending, Sent, Confirmed) and its fax record: Held Claims lists Held and Failed deliveries only; the API's events.
