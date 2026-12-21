# Port note: CH-SENDNOW, Send Later and Send Now on a failed claim

Design: [consistency-fixes.md, CH-SENDNOW](../specs/consistency-fixes.md#ch-sendnow-send-later-and-send-now-2026-12-21). The owner,
2026-12-21: "Can you rename the button to what it actually does, and add another buttons to trigger immediate send" (decision record:
[owner-questions.md](../decisions/owner-questions.md#ch-sendnow-send-later-and-send-now-2026-12-21)).

## What changed

- **Send Later** (`FormClaimEdit.designer.cs`, `butSendAgain`): Send Again renamed; it still sets Claim Status to Waiting to Send for Save.
  Its question (`OpenPmsApiClaimDelivery.QuestionSendAgain`) now says nothing is sent now and that the claim, as saved, goes with the next
  claims sent from Insurance Claims.
- **Send Now** (`butSendNow`, `FormClaimEdit.Delivery.cs` `butSendNow_Click`): shown and enabled as Send Later; asks
  (`GetSendNowQuestion`, `QuestionSendNow`), then `Delivery_SetWaitingToSend` and `SendClaim`, the Send button's path: checked, saved
  (`UpdateClaim`), sent from the saved claim, window closed.
- **The log line** (`Delivery_LogOnSave`): written after `SendClaim`'s save too, and once only (`_deliveryNumSendAgain` cleared).
- **Claims to Send**, Failed (`OpenPmsApiClaimsToSend.MessageFailedInfo`): Retry sends the claim "again as it was sent"; a claim changed
  since goes with Send Now or Send Later.
- `MessageNeedsClaimSend` names both buttons.

Nothing in the database changes; no fork step; no API change.

## Tests

`tests/OpenPmsApiTests/ClaimDeliveryApiTests.cs`: `SendLaterAndSendNow_QuoteTheReason_SayWhenItGoes` (new); the Failed line's test names
Send Now, Send Later and "as it was sent". `tests/UiRefreshTests/ClaimDeliveryGallery.cs` draws Send Now's question too.

## Gallery

G-CH-SENDNOW: Edit Claim's Delivery row on a failed claim (`FormClaimEdit#delivery-failed`), Claims to Send's Failed
(`FormClaimsHeld#delivery-failed`) and the two questions (`OPMS_CHDELIVERY_QUESTIONS`), before (main at the commit before this one) and
after, at 100% and 150%. The how-to's picture is the after picture at 100%, cropped to the status column as before. Approved by the owner on
2026-12-21 (`approved.tsv`, after at 170504dd8).
