# CLAIMS-MOVE-3: the claims area's batch writers through the OpenPMS API (program part, built)

The design: [claims-move-program.md](../specs/claims-move-program.md), sections 4.3, 4.5, 4.6 and 4.7. The operations are generated in
the client.

## Done

With the claims switch true, each writer sends one operation for the whole selection, and the window shows what it showed before:

- **Outstanding Insurance:** Zero Out (`RpOutstandingIns.ZeroClaims`) calls `zeroOutClaims`; assigning a user (`ClaimTrackings.Assign`)
  calls `assignClaimTrackings`, then reads the claims' `ClaimUser` entries back as `Assign` returns them; custom tracking for new entries
  (`FormClaimCustomTrackingUpdate`, also from Edit Claim) calls `updateClaimsCustomTracking`, sets the claims' status in memory and reads
  each claim's newest status entry back (`ClaimsAreaRouted`).
- **Ins Pay Fix** calls `fixInsurancePayments` and shows how many payments it made; the future-dated claims it leaves are still named,
  read as before.
- **The automatically processed ERAs' Acknowledge** calls `acknowledgeEras` for the selected summaries not yet approved.
- An error from the API is shown in its words, logged with its code, and nothing is written by the program.
- With the switch false the program's code runs, unchanged.
- **Tests:** `OpenPmsApiTests.ClaimsBatchApiTests` (9: each operation's body; the preauth refusal as `ApiException`; the entries read
  back; Ins Pay Fix's count and its future-dated text; Acknowledge sends only the unapproved, nothing when all are; not served never calls
  the API).

## Not done here

- **Editing an existing tracking entry** with the switch true: built in [CLAIMS-MOVE-7](CLAIMS-MOVE-7.md) (gap C4 answered); one that
  changes the claim's status waits for gap G24.
