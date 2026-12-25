# A claim's delivery in the Account (ACCT-DELIVERY)

Status (2026-12-22): built; pictures approved (G-ACCT-DELIVERY). Asked for by staff, and approved by the owner, the same day: to see that a claim arrived without opening Edit Claim.
Port note: [ACCT-DELIVERY](../port-notes/ACCT-DELIVERY.md).

## 1. What staff see

The Account's list writes a claim's status on its second line. For a claim sent through the OpenPMS API that line says where the claim is, in the words of Edit Claim's Delivery row
(`OpenPmsApiClaimDelivery.GetText`, [consistency-fixes.md](consistency-fixes.md), section 1), so both places always agree:

| Claim's status | Newest delivery | The line |
|---|---|---|
| Sent | Delivered | Delivered, with the payer's claim number |
| Sent | Failed | Failed (the reason stays in Edit Claim, which has the room and the buttons) |
| Sent | Failed, and the API tries it again by itself | Failed: tried again automatically |
| Sent | Failed, and the payer may already hold the claim (or it is not known) | Failed: check with the payer before resending |
| Sent | Failed, may be with the payer, and it is being looked for on the payer's site | May be with the payer: don't send it again |
| Waiting to Send | the same | Waiting to Send (may be with the payer: don't send it) |
| Waiting to Send | Failed, and the payer may already hold the claim (or it is not known) | Waiting to Send (check with the payer first) |
| Waiting to Send | Failed otherwise | Waiting to Send (last try failed) |
| any | anything else, or not sent through the API | as today |

- **Waiting to Send after a failure:** the API puts a claim that needs a person back to Waiting to Send, on hold, where it would look like a new claim. The newest delivery stays Failed until the claim goes
  again, also when somebody corrected it since, so the line says that the last try failed, not that the claim is stuck. When the API tries the delivery again itself, the line stays as today.
- **A claim that may be with the payer** (2026-12-24, [MAY-BE-WITH-PAYER](../port-notes/MAY-BE-WITH-PAYER.md)) is not tried again by software, and that a look on the payer's site did not find it proves
  nothing: a site can take a day or more to list a claim. No line says that it did not arrive.
- **Sending is not shown:** it lasts about a minute.
- **Received** stays as it is: the answer has come, the delivery no longer matters.

## 2. How

- **The Account does not wait.** It fills as today; then the deliveries of the shown claims that are Sent or Waiting to Send and went through the API (`GetClaimNumsSentThroughApi`) are read off the UI thread,
  one read for each claim, at most `MaxClaimReads`, the last rows first; the first one not answered ends the read. The rows that differ are changed in place: selection and scroll position stay.
- **What was read is kept for the patient shown,** so a refresh of the module does not show "Sent" for a moment first. It is dropped when the patient changes.
- **By itself:** while the Account is shown, `clearinghouse.delivery.*` reads the shown claims again (`ApiEventRefresh`, as Edit Claim's row).
- **An answer for another patient is dropped** (the patient was changed while it was read).
- **No API address, no answer, or neither Claim Send nor Claim View:** the line stays as today, with no message.
- **Screen only.** The words go into the grid's cell as it is filled (`ControlAccount`), never into `AccountModules`' data: statements, receipts and everything else printed or sent to a patient are made from that
  data and keep "Sent".
- **One place for the rule:** a method without a window takes the row's text, the claim's status and the delivery, and returns the row's text.

## 3. Tests

- The rule: each line of the table in section 1; the other lines of the cell (carrier, amount, claim number) unchanged; the text Edit Claim shows.
- The account's data, and a statement made from it, do not have the payer's number.
- An answer for another patient changes nothing; a failed read changes nothing.
- A before and after gallery at 100% and 150%, with a long payer reference; a how-to guide with its screenshot.
