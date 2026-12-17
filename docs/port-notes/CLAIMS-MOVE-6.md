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

## Follow-up: the match, Batch and Auto Process (G16, G17, G19, OpenPMS-Dental-API 158811d)

- **The match** (G16): `attachEraClaim` keeps the ERA links of the claim procedures entered from that ERA claim and fills an empty
  `OrigRefNum` from its payer claim number, as the program's `CreateForClaim` does. A claim picked by hand (`ClaimSelectionHelper`) sends the
  ERA claim's tracking number (not empty or `0`) as `ClaimIdentifier` with its match (`CreateForClaim`'s `claimIdentifierPicked`, from both
  places the window picks a claim); `Claims.UpdateClaimIdentifier` writes nothing with the switch true.
- **Batch** (G17): after the program's own row check, `finalizeEraPayment` with `Partial` (its question `detach_era_preauths` asked as the
  program asks it, a No making nothing; its refusals shown in the API's words in the copy-paste box the program uses), then the program's
  payment windows on the payment it made (`FormFinalizePaymentHelper`: their saves and Cancel are the claim payment operations of
  CLAIMS-MOVE-7), then `finalizeClaimPaymentDates` for the date finalized (`ClaimProcs.DateInsFinalizedHelper`, also Edit Claim's insurance
  check's once G22 is built).
- **Auto Process** (G19): after the program's permission checks, the window's note is saved first when it was edited (`updateEtransNote`),
  then `autoProcessEra`; the window reads the ERA again, shows the note the API wrote, and shows the program's result message made from the
  answer (`Status`, the claims posted, the payment, `PaymentFinalizationError`, each claim left with its reason), closing when the ERA is
  finalized, as the program does. *Deviations:* the message lists the claims the API could not match among the claims it could not post
  (the program lists their names apart), and leaves out the automatic splits' lines, which are in the ERA's note.
- The question loop's choice values keep their capitals (`Yes`, `No`, `WaitingToSend`; CLAIMS-MOVE-5 follow-up).
- The switch adds `finalizeClaimPaymentDates` to the operations it requires (43).
- **Tests:** `ClaimsEraApiTests` (+7, one changed: the identifier with the match, none when not picked by hand; Auto Process with the note
  first and its answer as the program's result, a refusal in the program's words; Batch's question and partial payment read back, a No
  making nothing, a refusal in the API's words; `finalizeClaimPaymentDates` with and without one claim); `ClaimsAreaSwitchTests` (43).

## Not done here (next track)

- **The ERA claim payment window** (G18, answered in 158811d): `previewEraClaim` for the rows before the window (`RowKey`; a No is `409`
  `cancelled`), the window's save through `receiveEraClaim` (`InsPayPlanNum`, `IncludeWriteOffPercCoPay`, rows by `RowKey`), and Split Procs
  through `splitEraClaim` (the overpaid check's Continue is the question `overpaid_procedures`). Until it is built the window is refused with
  the switch true (`EtransL.ImportEraClaimData`, with the gap's number), so the program never writes the API's claims; before this follow-up
  it ran the program's own code.
