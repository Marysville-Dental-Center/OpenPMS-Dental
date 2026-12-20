# SEAT-DATE: prosthetic claims dated on the seat, the program's part (SEAT-DATE-1 and 2 built, with their follow-up)

Design: [seat-date-claims.md](../specs/seat-date-claims.md), sections 2 to 5, 7 and 9. The owner's decisions:
[owner-questions.md](../decisions/owner-questions.md#prosthetic-claims-dated-on-the-seat-seat-date-2026-12-19). The claims area is
the OpenPMS API's; with Legacy Open Dental claims on, none of this shows. No schema change. SEAT-DATE-3 (the `ProcedureCodeGroups`
editor) is its own package ([SEAT-DATE-3](SEAT-DATE-3.md)).

## Done (SEAT-DATE-1)

- **The specification pin** moved to OpenPMS-Dental-API 3a34a92 (`tools/api-client/spec-pin.txt`): the feature `ClaimSeatDate` on
  `/claims`, `Claim.SeatHold`, `ClaimCreateResult.SeatHeldClaimNums`, `409` `claim_seat_held`. `listClaimSeatHolds`,
  `releaseClaimSeatHold` and `waitClaimSeatHold` added to `operations.txt`; the client regenerated (`generate_api_client.py --check`).
- **The calls** (`OpenPmsDentalBusiness/Api/ApiClaims.SeatDate.cs`): `IsSeatDateServed` (the feature, its operations, a supported
  version) and `IsSeatDateServedKept` (with the claims area the API's here, from the kept capabilities: section 7);
  `GetClaimRead` (getClaim with its `SeatHold`), `ListClaimSeatHolds` (State, PatNum, ClinicNum), `ReleaseClaimSeatHold` (On `Seat` with
  the seat procedure chosen, or `PrepDate`) and `WaitClaimSeatHold`, each write with the claim's ETag in If-Match. The codes
  `claim_seat_held`, `seat_not_completed`, `claim_not_held`, `claim_in_edit`.
- **Save, then call with the save's ETag** (section 9): `ApiClaims.SaveClaimEditAnswered` and a `ClaimsEditRouted.SaveClaim` overload
  give the ETag `saveClaimEdit` answered; the old signatures stay.
- **New Claim with several lead claims** (section 4): `ClaimsRoutedCreate.ListSeatHeldClaimNums` from the answer's
  `SeatHeldClaimNums`; `ClaimsSeatDate.EditInTurn` opens Edit Claim on each claim in the answer's order, each as new (Cancel cancels that
  one only) and returns the first saved. `ClaimL.CreateClaimFromWrapperRouted` allocates the unearned payment to it and makes Step Others
  with it as `LeadClaimNum` (none saved: no Others call); the Account's Primary, Secondary, Medical and Other open the further claims of
  `ClaimL.CreateClaimRouted`'s answer in turn through `ClaimL.EditNewClaims` (kept in `CreateClaimDataWrapper.ListClaimsMoreRouted`).
  `ReadBackCreated` counts every claim made, the held ones too, as before.
- **The `409` `claim_seat_held` texts** (section 5): `sendClaims`, `resendClaim`, `markClaimsPrinted` and `markClaimSent` already show a
  refusal in the API's words with the claims by name (`ClaimsSendRouted.GetRefusalText`, `ClaimsAreaRouted.GetUserText`); the seat calls'
  refusals go through `ClaimsSeatDate.GetRefusalText` (the same, with `412` as every claims write: "This claim was changed on another
  computer...").

## Done (SEAT-DATE-2)

- **The logic** (`OpenPmsDentalBusiness/Logic/ClaimsSeatDate.cs`, no window code): the strip's two lines (the group, the seat codes, at
  most four named, the teeth as the claim's grid shows them, a bridge's range as "4-6", "all teeth" for a procedure with none, the
  preparation date, the seat booked or not) and the released line ("Dated on the seat ..." or "Sent on the preparation date ...,
  released by ..."), shown only for a claim with a held procedure or a release naming it; Date on Seat's list (the patient's completed
  procedures with a seat code, newest first); Keep Waiting, Send on Prep Date and Date on Seat; Claims to Send's rows (the days waiting
  from `WaitFrom`, else the preparation).
- **Edit Claim** (`OpenPmsDental/Forms/FormClaimEdit.SeatDate.cs`): the hold read off the UI thread after Load (`ApiEventRefresh`); the
  strip above the procedures grid, as wide as it, in `UiTheme.WarningSubtle` and `UiTheme.Text`, the grid moved down and shortened by the
  strip's height (its designer minimum height too) through the layout manager; **Keep Waiting**, **Send on Prep Date** (asks first) and
  **Date on Seat...** (`FormGridSelection` of the seat procedures) on its right, enabled with Claim Edit in a window that is not read
  only. Each saves the window's changes first (as OK; a new claim saved as new and no longer cancelled by Cancel,
  `IsSavedNewBySeat`), calls with the ETag the save answered, shows a refusal in the API's words, then reads the claim, its procedures
  and its hold again. **Claim Status** is disabled while waiting, with the tooltip (as the follow-up below has it). Once released: one
  line, no buttons.
- **Claims to Send** (`FormClaimsHeld`): **Waiting for Seat** fourth in Show (`ClaimsToSendView.WaitingForSeat`), with `panelSeat`'s
  **Open**, **Keep Waiting** and **Send on Prep Date** in the send buttons' place; the list from `listClaimSeatHolds` (Waiting, the
  window's clinic) in a progress window; the selected row's call reads the claim's ETag first; the list read again after a call and
  after Edit Claim closes. Not read again on the delivery and mailing events.
- [ui-organization.md](../specs/ui-organization.md) row 73, `entry-points.tsv`, the layout snapshot (`layout-snapshot/6.tsv`) and the
  element inventory; the how-to [A crown claim waiting for the seat](../how-to/send-a-crown-claim-dated-on-the-seat.md) with its two
  screenshots; the release notes.

## Done (the follow-up to the specification's 909310e)

- **The specification pin** moved to OpenPMS-Dental-API a99cdec (909310e: `ClaimSeatHoldListItem.References`; `saveClaimEdit` keeps a
  waiting claim's stored status; the claims of plans made before the hold and not held do not follow it; a99cdec and the commits
  between change only other areas' descriptions and operations the program does not list). No operation added; the client regenerated
  (`ClaimSeatHoldListItem.References`), `generate_api_client.py --check` clean.
- **The status lock keeps the stored status** (design sections 1, 2 and 9): Edit Claim's lock shows the claim's status as `getClaim`
  answered it with the hold (`SeatHoldRead.ClaimStatus`, checked as one of the program's letters by `ClaimsSeatDate.GetStatusStored`;
  else the window's own read), Unsent for the primary and Hold Until Prior Received for a secondary behind it, and every save while it
  waits sends that status (`UpdateClaim` calls `Seat_KeepStoredStatus`, `ClaimsSeatDate.GetStatusToSave`): OK, Keep Waiting, Send on
  Prep Date and Date on Seat alike. Before, the lock selected Unsent, so a held secondary's save went as `U`, which the API refuses
  (`409` `claim_seat_held`). After a call the claim read again gives the stored status until the hold read after it locks or unlocks the
  list. New Claim's claims opened in turn (`EditInTurn`) open each claim as it was made, so a held secondary opens as H. The tooltip:
  "Waiting for the seat: the status stays as it is until the claim is released. Use Send on Prep Date to send it now."
- **Waiting for Seat names the patient from the References** (design section 3): `ClaimsSeatDate.GetPatientNameFromApi` reads the item's
  `References` as every API reference (`RecordNameText.FromApi`: untrusted input, the name refused whole when too long or with a control
  character) and names it as an alert's reference (`RecordNames.GetFromApi`): the API's `Name`, or "the patient" when the API withheld
  it, the program then reading no name of its own. `GetRows` reads the practice database (`funcPatientNames`) only for the items whose
  `References` neither name nor withhold the patient (an older API). The names are shown only, never logged or stored.

## Gaps and deviations

- **Patient names** (closed by the follow-up): at 3a34a92 the list carried no `References` and Waiting for Seat named every patient from
  the practice database; now only an older API's items are.
- **The held secondary's status** (closed by the follow-up): 3a34a92 said the status stays `U` while the hold waits, and the program
  locked and saved Unsent; 909310e says the stored status, whatever it is, and the program keeps it.
- **Alert titles:** the list gives the alert as `NotBooked` or `SeatMissed`, not its title; the column shows the program's words ("No seat
  booked", "Seat appointment missed").
- **No count in the Show box:** the design says "the view's count is in its tab as the others'", but Claims to Send has a Show box, not
  tabs, and none of its views shows a count; none is added.
- **A new claim saved by a seat button** counts as saved for New Claim even when its window is then cancelled (it exists and is held
  or released); the design did not say.

## Tests

- `OpenPmsApiTests` (`SeatDateApiTests`, 23 on the fake API): the feature check; the calls' paths, query, bodies and ETags; the save's
  ETag used by the call after it; the held claims of a creation; the claims opened in turn; the strip, released line, Date on Seat's
  list and the view's rows; the refusals (`claim_not_held`, `412`, `claim_seat_held` with the claim by the API's name). The follow-up's
  five: the stored status (the API's read first, an unknown letter refused); `ReadHold`'s status; a held secondary (H) saved through each
  of the three buttons as H, with the fake answering `saveClaimEdit` as the API does (`FakeClaimsApi.AnswerSaveClaimEditWaiting`: any
  other status `409` `claim_seat_held`), so the refusal never comes; that refusal shown when another status is sent, and the primary
  kept at U; Waiting for Seat's patient named by the API, withheld ("the patient", not read), missing or unnamed (read from the
  practice database), and a name with a line break refused.
- `UiRefreshTests` (layout snapshot, element inventory, entry points), `WindowChecksTests`, `NoHqTests`.

## Gallery

G-SEAT-DATE (`SeatDateGallery`; FitGallery states `FormClaimEdit#seat-waiting`, `#seat-released`, `#seat-prepdate` and
`FormClaimsHeld#seat`; `OPMS_SEATDATE_BEFORE=1` for the windows as main shows them): Edit Claim waiting, dated on the seat and sent on
the preparation date, and Claims to Send's Waiting for Seat, at 100% and 150%. Approved by the owner (2026-12-20): its eight after
pictures are rows of approved.tsv. In the two pictures dated on the seat, the gallery's sample claim keeps its date of service on the
preparation day, where the API dates it on the seat (design section 1); the program shows what the API answers.
The follow-up (the stored status, the References) changes none of them: the gallery's claim is a primary shown through `Seat_Apply`
(its status Unsent, the lock's tooltip not drawn) and its Waiting for Seat items carry no `References` (the program's names); the eight
after pictures drawn again on 2026-12-20 have the approved masked hashes, all eight.
