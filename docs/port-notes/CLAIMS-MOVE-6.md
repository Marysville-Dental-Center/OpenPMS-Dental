# CLAIMS-MOVE-6: the ERA windows through the OpenPMS API (program part, first half built)

The design: [claims-move-program.md](../specs/claims-move-program.md), section 4.6. The operations: `attachEraClaim`, `detachEraClaim`,
`updateEtransNote`, `deleteEra`, `addMissingEraSummaries` and `getEtrans` of the specification (OpenPMS-Dental-API), generated in the client.

## Done

With the claims switch true, each writer is routed where the program's own code writes:

- **A claim of an ERA matched** (`Etrans835Attaches.CreateForClaim`: the ERA window's double-click, Add Tracking Status and Find Claim Match;
  the program's automatic posting) calls `attachEraClaim`; the ERA claim (and, where the caller asks for it, the list of matches, read back)
  is left as the program leaves it. Nothing is sent when the claim is already matched and no new match is asked for, as before.
- **Unmatched** (`Etrans835Attaches.DetachEraClaim`: Detach, Add Tracking Status with an error code, the skipped preauthorizations at
  Batch) calls `detachEraClaim`; the ERA claim counts as matched to claim 0, as the program's row says.
- **The ERA window's close** calls `updateEtransNote` with `EraWindowClosed` and the transaction's ETag from `getEtrans`: the note, and what
  the close writes (the acknowledgement code, the ERA's summary, the security log). The window sets the acknowledgement code in memory as before.
- **Edit Transaction's Save and Print** call `updateEtransNote` for the transaction, and Save for its acknowledgement's note too; a refusal
  is shown in the API's words and the window stays open.
- **Delete an ERA** (`EtransL.TryDeleteEra`), after the program's status check and question, calls `deleteEra` with the ETag; a refusal
  (`409` `era_has_received_claims`) is shown in the API's words.
- **The ERAs' missing summaries** (`EtransL.AddMissingEtrans835s`, before the ERAs window and the automatically processed ERAs report list
  them) call `addMissingEraSummaries` for the range; a refusal is logged and the list shows what is there.
- **The claim picked by hand** (`Claims.UpdateClaimIdentifier`) writes nothing with the switch true until gap G16 is answered.
- The switch adds `getEtrans`, `updateEtransNote`, `deleteEra` and `addMissingEraSummaries` to the operations it requires (33).
- **Tests:** `OpenPmsApiTests.ClaimsEraApiTests` (8: a match's body and the ERA claim in memory; no call for a claim already matched; an
  unmatch; the identifier written nowhere; the close's and a note's `updateEtransNote` with the ETag; not served, no call; `deleteEra` with the
  ETag and its refusal; the summaries' date range and a refusal only logged).

## Not done here (next track)

- **Auto Process** (`autoProcessEra`, gap G19), **Batch** (`finalizeEraPayment`, gap G17) and **the ERA claim payment window**
  (`receiveEraClaim`, gap G18) still run the program's own code; each needs its gap answered first (section 8 of the design gives the
  suggested shapes).
- Gap G16: the match's other writes (the claimprocs' ERA link, the payer claim number) and the claim identifier picked by hand.
