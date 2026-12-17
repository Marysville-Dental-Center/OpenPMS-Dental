# CH-AUTO-5: a failure's kind and what it waits for, in Claims to Send (program part, built)

The design: [clearinghouse-automation-program.md](../specs/clearinghouse-automation-program.md), part G; the API's C2 (OpenPMS-Dental-API-Service
`docs/clearinghouse-automation.md`, "Retrying by the failure's class"). The specification's fields came in OpenPMS-Dental-API `f3cf0ed`
(`ClearinghouseDeliveryPart.FailureClass`, `WaitingFor`); the pin (`bffdbba`) carries them. No schema change; the generated client is
unchanged.

## Done

- **`OpenPmsApiClaimsToSend.FailureClass.cs`** (logic without a window): the program's words for each known class and wait, the part a row
  speaks of (`GetReasonPart`: the first failed part, else a held one waiting for its attachments) and the Reason shown (`GetReasonText`):
  the class, the wait, then the API's reason. Unknown values, `Person` and missing fields add nothing.
- **`HeldClaimRow` and `ClaimRetry`** carry the part's `FailureClass` and `WaitingFor`; Claims to Send's Reason column and Retry's "Why it
  failed" use `GetReasonText`, the program's words through `Lan.g`.
- **Gallery G-CH-AUTO-5** (`ClaimRetryGallery`, `OPMS_CHRETRY_CLASS=1`; without it the pictures are CH-RETRY's): Claims to Send's Failed at
  100% and 150% (a refused claim, one that may be with the payer, one whose site is down) and the two Retry questions. The rows' extra
  height at 150% is the gallery's, as in CH-RETRY's approved pictures. The how-to's `howto-claims-retry.png` is the after picture at 100%.

## Tests

- `FailureClassTests`: every class and wait has words; the class, the wait and the API's reason in that order, only the program's words
  translated; unknown values left out, compared exactly; the rows' part (failed, held for attachments, held for a person); Retry's question.
- A targeted run: `OpenPmsApiTests`, `UiRefreshTests`, `NoHqTests`.
