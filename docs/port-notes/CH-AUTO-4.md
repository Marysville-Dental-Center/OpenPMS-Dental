# CH-AUTO-4: a printed mailing is marked mailed (program part, built)

The design: [clearinghouse-automation-program.md](../specs/clearinghouse-automation-program.md), part F; the API's C5 (OpenPMS-Dental-API-Service
`docs/clearinghouse-automation.md`): marking mailed follows staff's answer that every packet printed, dated that day. No specification
change: `markClearinghouseMailingPrinted` and `markClearinghouseMailingMailed` are CH-MAIL's ([port note](CH-MAIL.md)). No schema change; the
generated client is unchanged.

## Done

- **`OpenPmsApiClaimsToSend.MarkPrintedAndMailed`** (logic without a window): each packet recorded printed, then those the API took recorded
  mailed on the day given with no tracking number, and each mailed claim recorded printed in its history (`RecordClaimPrintedInDb`, as Mark
  Mailed). A refused print (a cancelled mailing) is not mailed; the first refusal is shown in the API's words. `GetMailingRows` gives the
  printed packets' rows in the print's order.
- **Claims to Send, To mail, Print**: Yes to "Did every packet print?" calls it with today ("Recording the packets as printed and
  mailed..."). No records nothing. Mark Mailed is unchanged, for a packet left Printed or waiting, with another date or a tracking number.
- **No visual change:** the buttons and the line under them are as before, so no gallery.

## Tests

- `MailingsApiTests`: printed then mailed that day with no tracking number, the claims recorded, in the print's order; a cancelled one
  neither mailed nor recorded, the others mailed.
- A targeted run: `OpenPmsApiTests`, `UiRefreshTests`, `NoHqTests`.
