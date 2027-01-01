# Held claims: each sent by a person until the payer's automation is trusted (HELD-CLAIMS)

Status (2026-12-06): built ([port note HELD-CLAIMS](../port-notes/HELD-CLAIMS.md)), package HELD-CLAIMS, the program's side of the OpenPMS API's held deliveries (specification
OpenPMS-Dental-API `51454e3`, `openapi/clearinghouse.yaml`; service `1a5fa53`), asked for by the API's clearinghouse work. It follows
[CH-API](clearinghouse-openpms-api.md), the clearinghouse connection to the API. Changed since by the follow-ups
([clearinghouse-followups.md](clearinghouse-followups.md)): CH-MAIL renamed Held Claims to **Claims to Send** and added To mail, CH-PAYERS
added Edit Payer for the payer's other fields, and API-EVENTS reads the windows again as the API's events come.

## Why

The owner (2026-12-06, relayed by the clearinghouse work): "Staff will manually trigger claims until there's enough confidence in the
automation. The workflow will be enabled when it's proven working."

When the API is the practice's clearinghouse, a claim to a payer the API reaches by entering it on the payer's website is not sent on its
own: its delivery waits, `Held`, until a person sends it. Each payer has a setting, `ElectronicClaims` (`Held` or `Automatic`, `Held` by
default), that the practice changes to `Automatic` once it trusts how the API reaches that payer. The program needs:

1. a list of the held claims, each with **Send** (and **Send by Mail**), and of the deliveries that failed, with their reason;
2. the payer setting.

The end-of-day claims check already lists held claims as not sent; nothing changes there.

## 1. Where they go ([ui-organization.md](ui-organization.md))

- **Held Claims** (daily part, U1 and U3): a new window, opened from a **Held Claims** button in the toolbar of **Insurance Claims** (the
  Manage module's **Send Claims**), at the end of its electronic-claims group (after **Get Reports**, U7). Held claims are the claims
  Send E-Claims handed to the API, so their home is beside it (U11 allows a fork button in Open Dental's window). The button is shown when
  this computer has an OpenPMS API address (U8); when the API does not offer deliveries, the window says so.
- **Clearinghouse Payers** (setup part, U2 and U9): a new window, opened from a **Payers** button in **Setup > Family / Insurance >
  Clearinghouses**, shown when this computer has an OpenPMS API address. The setting is kept by the API (its owner); the window is only
  where staff change it.
- No main-toolbar count (U4 allows three, and a queue of held claims is checked when claims are sent, from Send Claims).
- Both are added to section 4 of [ui-organization.md](ui-organization.md).

## 2. Held Claims

An ordinary standalone window (U10). At the top, **Show**: **Held** (default) or **Failed**. Under it a grid, newest first:

| Column | From |
|---|---|
| Date | The delivery's `DateTimeCreated` |
| Patient | `PatNum`, the patient's name from the practice database (the program shows names; nothing about the patient is sent to the API) |
| Carrier | The claim's carrier, from the practice database by `ClaimNum` |
| Claim | `ClaimIdentifier` |
| How | The parts' channels (Electronic, Mail) |
| State | The delivery's `State` |
| Reason | **Failed:** the first failed part's `FailReason`, as the API wrote it; **Held:** empty |

- **Held**: `listClearinghouseDeliveries?State=Held`; **Failed**: `?State=Failed` (each matches the delivery's overall state, so a
  delivery with a failed part and a held part lists under Failed, read only until CH-RETRY added Retry), page by page. The API sends numbers only (`ClaimNum`,
  `PatNum`, `PayerNum`); the program finds the names (the review: no names in the API's listings).
- **Send** (the selected claim) and **Send by Mail**: `sendClearinghouseDelivery` with an empty body, or `{"Channel":"Mail"}`. One claim
  at a time, as the API's setting describes. The program checks `ClaimSend` first (the click says which permission is missing); the API
  checks it again. The `Idempotency-Key` is `opms-dlv{DeliveryNum}-{Electronic|Mail}` (the clearinghouse work's review: a delivery leaves
  Held only once, so a retry after a dropped connection replays the first answer and any later send gets `409 not_held`). Send on the
  delivery's own channel goes as the body `{}`, which the API takes as no body. Send by Mail releases the held parts to the day's mailings
  (the API's mailings to print, a later package).
- Answers: `200` refreshes the row (now `Pending`); `409 not_held` says "This claim was already sent." and refreshes; `409
  attachments_incomplete` says that the claim waits for its providers' attachments and for which procedures; `422
  channel_unavailable` says the payer cannot take it that way, in the API's words. Other failures show the API's message, as elsewhere.
- **Failed** is shown, never resent from here: a part that stopped part way may have reached the payer's site, so the row's reason (the API's
  words) and the window say to look on the payer's site before sending the claim another way (a printed claim from Insurance Claims). The
  API's `retryClearinghouseDelivery` is not used in this package.
- Fax: **Send by Fax**, added by HELD-FAX (section 7).
- **Refresh**, and on opening. Since API-EVENTS the window also reads its rows again on the API's `clearinghouse.delivery.*` events
  (and `clearinghouse.mailing.*` for To mail, since CH-MAIL); Refresh stays for when the stream is down. A failure also raises the API's DeliveryFailed workflow alert,
  which the Workflow window shows already.
- Double-click opens the claim (Edit Claim), as Insurance Claims does.
- With clinics, every view of the window (To mail and Waiting for Seat too) shows the claims of the clinics that Insurance Claims offers the
  user: for a user limited to certain clinics, only those of these clinics, without the hidden ones and without claims that have no clinic.
  Opened by an alert on another clinic's claim, the window says that the claim isn't in any of the clinics the user works in
  (`ClaimsToSendClinics`).

## 3. Clearinghouse Payers

An ordinary window listing `listClearinghousePayers` (page by page): **Payer**, **Payer IDs**, **Carriers** (names of `CarrierNums`
from the practice database), **Channels** (each with its state), and a check column **Send claims automatically**. Checked is
`Automatic`; unchecked, each claim waits for staff to send it from Held Claims. A line above the grid says so: "Send claims automatically:
otherwise each claim to the payer waits in Claims to Send until someone sends it." (Held Claims before CH-MAIL.)

The setting matters only for a payer whose Electronic channel lists `Claims837` (claims entered on its website); for other payers the
column is empty and a click says the setting changes nothing for them. Turning it on asks first.

Changing a check: `getClearinghousePayer` (for its `ETag`), then `updateClearinghousePayer` with `If-Match` and
`{"ElectronicClaims":"Held"|"Automatic"}`. The program checks `CarrierEdit` first, as for the API's other payer fields. A `412` (someone
changed the payer meanwhile) reloads the row and says so; nothing else of the payer is edited here (its other fields are in Edit Payer, since CH-PAYERS).

## 4. The client

`ClearinghouseApiClient` gains `ListDeliveries(state)`, `SendDelivery(deliveryNum,channel,key)`, `ListPayers()`, `GetPayer(payerNum)`
(with its ETag) and `UpdatePayerElectronicClaims(payerNum,eTag,isAutomatic)`. Each window checks that the API serves its operations
(`/capabilities`): Held Claims `listClearinghouseDeliveries` and `sendClearinghouseDelivery`; Clearinghouse Payers the three payer
operations. The logic (rows, keys, answers to messages) is in a business class, `OpenPmsApiHeldClaims` (renamed `OpenPmsApiClaimsToSend`
by CH-MAIL, which also renamed the window Claims to Send), testable without a window. The
specification pin moves to `51454e3` and the operations are added to `tools/api-client/operations.txt`.

## 5. Tests

- `OpenPmsApiTests`: `FakeClearinghouseApi` gains deliveries and payers; tests for both lists page by page, Send and Send by Mail with
  their keys and bodies, `409` and `422` as messages, a replayed send, the payer setting with `If-Match` and a `412`, and an API that does
  not serve the operations.
- The windows: a before/after gallery at 100% and 150% (Insurance Claims' toolbar, Clearinghouses, and the two new windows with fictional
  deliveries and payers) for the owner.

## 6. Documents

The how-to [Send claims and check eligibility through the OpenPMS API](../how-to/send-claims-through-the-openpms-api.md) gains "Held
claims" and the payer setting, with screenshots, and loses its line routing some payers' claims to another clearinghouse (CH-API's
design, section 7, changes with it); a port note; the release notes; [ui-organization.md](ui-organization.md) section 4.

## 7. Send by Fax (HELD-FAX, 2026-12-07)

Status: built ([port note HELD-FAX](../port-notes/HELD-FAX.md)), reviewed by the clearinghouse work (2026-12-07: a delivery moved to fax
leaves Held in the same request, so any later send is `409 not_held`; a payer has at most one `Fax` channel, and none without a claims fax
number).

The API faxes claims since OpenPMS-Dental-API-Service `c9dae57` (faxes `537f128`), with no change to the specification (`FaxNum` and the
`Fax` channel were in it). As the clearinghouse work described it:

- A payer's `Channels` list `Fax` when the payer has a claims fax number: `Disabled` until the practice sends faxes (its `StateDetail` says
  so), then `Ok` with `Transactions` `Claims837` and `Attachments`.
- A fax part is never held. It goes `Pending`, then `Sent` (its `FaxNum` the fax record), then `Confirmed` when the payer's machine took it,
  or `Failed` with a `FailReason` such as "the fax failed: the payer's fax line was busy; it is not faxed again by itself: send it again or
  another way". A DeliveryFailed alert is raised either way.
- `sendClearinghouseDelivery` with `{"Channel":"Fax"}` moves a held delivery's electronic parts to fax and faxes them at once; `422
  channel_unavailable` unless the payer's fax channel is `Ok` with `Claims837`.

The program:

- **Held Claims** gains **Send by Fax** after Send by Mail (key `opms-dlv{DeliveryNum}-Fax`, ClaimSend, one claim at a time). It is enabled
  for a held claim whose payer has a `Fax` channel; the window reads the payers once on each refresh (`listClearinghousePayers`) for this,
  and when the API does not serve the payers, or the payer has no fax channel, the button stays disabled. A click sends only when the channel
  is `Ok` with `Claims837` (the API's own test; never `/capabilities`); otherwise it shows the channel's `StateDetail` as the API wrote it
  (for example that faxing is not turned on at the practice) and sends nothing. After a fax is sent the window says "The claim is being
  faxed to the payer." and refreshes. A `422` shows the API's words, as for mail.
- **Failed** shows a failed fax's reason as the API wrote it, as for every part; the window's line already says to look before sending
  again (a fax the service never confirmed may have arrived).
- **Clearinghouse Payers** is unchanged: it already lists the fax channel with its state ("Fax (Disabled)"). Turning faxing on is the
  API's setting (`API_FAX=send`), not the program's; the how-to says so.
- Tests against the fake API (a payer with fax `Ok`, one `Disabled` with its detail shown and nothing sent, one without fax, the send's
  body and key, the `422`); the gallery's Held Claims at
  100% and 150% again (the new button) for the owner; the how-to's "Held claims" gains Send by Fax.

## Not in this package

Retrying a failed delivery (`retryClearinghouseDelivery`), the payer's other settings (fax number, address, channel order, radiographs
by fax, tax ID), payers the practice adds, the mailings to print, interventions, and the API's events. Their design:
[clearinghouse-followups.md](clearinghouse-followups.md).
