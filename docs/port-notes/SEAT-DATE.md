# SEAT-DATE: prosthetic claims dated on the seat, the program's part (SEAT-DATE-1 and 2 built)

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
  only. Each saves the window's changes first (as OK, the status Unsent; a new claim saved as new and no longer cancelled by Cancel,
  `IsSavedNewBySeat`), calls with the ETag the save answered, shows a refusal in the API's words, then reads the claim, its procedures
  and its hold again. **Claim Status** shows Unsent and is disabled while waiting, with the tooltip. Once released: one line, no buttons.
- **Claims to Send** (`FormClaimsHeld`): **Waiting for Seat** fourth in Show (`ClaimsToSendView.WaitingForSeat`), with `panelSeat`'s
  **Open**, **Keep Waiting** and **Send on Prep Date** in the send buttons' place; the list from `listClaimSeatHolds` (Waiting, the
  window's clinic) in a progress window; the selected row's call reads the claim's ETag first; the list read again after a call and
  after Edit Claim closes. Not read again on the delivery and mailing events.
- [ui-organization.md](../specs/ui-organization.md) row 73, `entry-points.tsv`, the layout snapshot (`layout-snapshot/6.tsv`) and the
  element inventory; the how-to [A crown claim waiting for the seat](../how-to/send-a-crown-claim-dated-on-the-seat.md) with its two
  screenshots; the release notes.

## Gaps and deviations

- **Patient names:** `ClaimSeatHoldListItem` carries no `References` at 3a34a92, so Waiting for Seat names the patient from the practice
  database (the program's name, the design's fallback).
- **Alert titles:** the list gives the alert as `NotBooked` or `SeatMissed`, not its title; the column shows the program's words ("No seat
  booked", "Seat appointment missed").
- **No count in the Show box:** the design says "the view's count is in its tab as the others'", but Claims to Send has a Show box, not
  tabs, and none of its views shows a count; none is added.
- **A new claim saved by a seat button** counts as saved for New Claim even when its window is then cancelled (it exists and is held
  or released); the design did not say.

## Tests

- `OpenPmsApiTests` (`SeatDateApiTests`, 18 on the fake API): the feature check; the calls' paths, query, bodies and ETags; the save's
  ETag used by the call after it; the held claims of a creation; the claims opened in turn; the strip, released line, Date on Seat's
  list and the view's rows; the refusals (`claim_not_held`, `412`, `claim_seat_held` with the claim by the API's name).
- `UiRefreshTests` (layout snapshot, element inventory, entry points), `WindowChecksTests`, `NoHqTests`.

## Gallery

G-SEAT-DATE (`SeatDateGallery`; FitGallery states `FormClaimEdit#seat-waiting`, `#seat-released`, `#seat-prepdate` and
`FormClaimsHeld#seat`; `OPMS_SEATDATE_BEFORE=1` for the windows as main shows them): Edit Claim waiting, dated on the seat and sent on
the preparation date, and Claims to Send's Waiting for Seat, at 100% and 150%. Approved by the owner (2026-12-20): its eight after
pictures are rows of approved.tsv. In the two pictures dated on the seat, the gallery's sample claim keeps its date of service on the
preparation day, where the API dates it on the seat (design section 1); the program shows what the API answers.
