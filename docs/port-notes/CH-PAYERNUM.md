# CH-PAYERNUM: the payer's claim number saved on the claim (built)

Design: [payer-claim-number.md](../specs/payer-claim-number.md). A gap in the 277 import found with the clearinghouse connection to the OpenPMS
API ([CH-API](CH-API.md)); it applies to every clearinghouse. No visual change, so no gallery; no schema change; the API client is not touched.

## Done

- **`PayerClaimNumbers`** (`OpenPmsDentalBusiness/X12/PayerClaimNumbers.cs`, new): which numbers are taken (`GetToSave`: not for a rejected
  277 status; trimmed; at most 50 characters of letters, digits, space, `-`, `.` and `/`), and `SaveIfEmpty`, which fills an empty
  `claim.OrigRefNum` through a query parameter and logs the ClaimNum when the claim already has a different number (Middle Tier: runs on the
  server).
- **The 277 import** (`Etranss.ProcessIncomingReport`): each matched claim status's `REF*1K` goes to `PayerClaimNumbers.Take`.
- **The ERA attach** (`Etrans835Attaches.CreateForClaim`, used at import and in Manage): the ERA claim's `CLP07` goes to
  `PayerClaimNumbers.Take`.
- **The 277 import's names** are stored the right way round (last name from `NM103`, first name from `NM104`), so a 277 whose `TRN02` is not
  the claim's identifier matches by patient and member number.

## Tests

`M2ERATests`, `PayerClaimNumber277Tests`: 9 tests (4 without a database, 5 on the scratch database).
