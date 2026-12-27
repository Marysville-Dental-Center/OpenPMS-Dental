# LEGACY-LS6: what the windows show, and a person's word

The design: [legacy-claims-sending.md](../specs/legacy-claims-sending.md), slice LS-6 of its section 15 (sections 6.5, 8.3 and 9). It builds on [LEGACY-LS4](LEGACY-LS4.md), and like it does nothing at any practice until
`forksetting` has the second row (slice LS-8) and the API lists `ClaimsLegacySending`: no window asks, shows or moves anything more. The guide for staff:
[send claims through your own clearinghouse connection](../how-to/send-claims-through-your-own-clearinghouse.md).

## What was there already

- The texts of a send and of its refusals (`LegacySender`), what a person reads after a stop (`LegacySendRecovery`), the calls `settleLegacyClaimSend` and `listLegacyClaimSends` (LS-4), Get Reports' refused reports (LS-5).
- The history's Note ("Being sent", "May have been sent"): the API writes it, and the window shows it as any other.
- Save, Delete, Send and Resend in Edit Claim say the API's reason (`claim_being_sent`).
- The alert opens Edit Claim: it comes from the API with the claim, and the program opens every such alert so.

## What was built

| Part | Where |
|---|---|
| The claims still open (being sent, or not known), their texts, and what stops a send or a print | `Eclaims/LegacyOpenSends.cs` |
| It Went Out and It Did Not Go Out: the questions, the other claims of the file, the next insurance's claims, the API's refusals | `LegacySettler`, in the same file |
| The boxes and the waiting, the same for every window | `OpenPmsDental/Logic/LegacySendL.cs` |
| Insurance Claims: Missing Info, the two menu items | `FormClaimsSend.LegacySends.cs` |
| Edit Claim: the Delivery row with the two buttons | `FormClaimEdit.LegacySend.cs` |
| Clearinghouses: the setting's line; Get Reports first when it is switched off | `FormClearinghouses.cs`, `ClaimsLegacySetting` |

**Read beside the window.** Insurance Claims and Edit Claim ask for the open claims off the window's thread, with each reading of the list and on the API's events `claim.updated` and `claim.sent`. Without an answer they keep what
they show. An answer that comes while a message is open waits until the window is active again, so no list changes under a send.

**Before anything goes.** `ClaimL.ConfirmMayBeWithPayer`, which every way to send or print passes, first asks the API for the open claims and stops with the reason. For a send the API would refuse at
`beginLegacyClaimSend` too; a print would put the paper out before the API hears of it. The API away: nothing is sent or printed. With nothing selected, Insurance Claims leaves open claims out of what it selects.

**Typed text stays.** Edit Claim reads the claim again after a person's word only when the claim was changed by it (It Went Out). After It Did Not Go Out the claim waits as before, and what was typed is still there.

## Different from the design, which is updated

- **The question before It Did Not Go Out** asks "Did the payer or the clearinghouse say that they do not have it?", with No as the default, and says that a claim that is not listed may still have arrived
  ([decision](../decisions/owner-questions.md#card-transactions-claims-that-may-be-with-the-payer-and-the-way-back-in-for-an-administrator-2026-12-24)): the same words as before any second send.
- **The other claims of the same file** are named, and one answer can settle them all. So the alert of a batch opens Edit Claim on its first claim like any other, and not Insurance Claims.
- **The API found the batch at its own clearinghouse:** its own words are shown, then "So it counts as sent, and there is nothing more to do."
- **While a claim is being sent**, only the same user on the same computer may settle it; anybody else is told to wait before the API is asked.

## Tests

- `BCLAIMTests/LegacyOpenSendsTests`: each text and state, each question and answer, the refusals, the alert, the setting's line, Get Reports first.
- `BCLAIMTests/LegacySendWindowTests`: what the windows select by themselves, and that every send and print asks first.
- `ODOPTSTests/LegacyOpenSendsWindowTests`: the three windows opened on a scratch database, with the setting on and off.
- `OpenPmsApiTests/LegacySendApiTests`: the request for the sends of the last days.
- `UiRefreshTests/LegacySendGallery` draws the windows and the boxes before and after, at 100% and 150%.
