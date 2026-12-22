# Prosthetic claims dated on the seat, the program's part (SEAT-DATE)

Some payers (Delta Dental's companies) pay a crown, bridge, denture, veneer or cast post on the day it is delivered, not
on the day it was prepared. The office bills the CDT code on the preparation day and charts a no-fee seat code on the
delivery day; the claim for the CDT code must carry the seat date. The OpenPMS API keeps such a claim waiting until the
seat code is completed, dates it on the seat and sends it. This is the design of the program's part: what staff see and
do in Edit Claim, Claims to Send, New Claim and Setup.

## Status: designed 2026-12-19; settled with the API's session 2026-12-20 (section 9); SEAT-DATE-1 and 2 built 2026-12-20 ([port note](../port-notes/SEAT-DATE.md)), their follow-up to the specification's 909310e (section 9, item 5), SEAT-DATE-3 built ([port note](../port-notes/SEAT-DATE-3.md))

- **The API's part** is designed in OpenPMS-Dental-API-Service `docs/seat-date-claims.md` (section 14 is this
  document's brief); the specification is OpenPMS-Dental-API 003f1f2, the owner's answers 29d54a2: feature
  `ClaimSeatDate` on `/claims` (`Claim.SeatHold`, `ClaimCreateResult.SeatHeldClaimNums`, `listClaimSeatHolds`,
  `releaseClaimSeatHold`, `waitClaimSeatHold`, `409` `claim_seat_held`, the settings `Workflow.SeatDate.*` with the
  setting type `ProcedureCodeGroups`, the alerts `claim_seat_not_booked.<HoldNum>` and `claim_seat_missed.<HoldNum>`).
  The API builds it in packages SD-1 to SD-6, after the current joint release.
- **The build** is coordinated with the API's session (the owner, 2026-12-19: "Design and coordinate with the
  clearinghouse session for building"): the program's packages below are built against the specification and the fake
  API, and ship together with SD-6, when `/capabilities` lists `ClaimSeatDate` (section 7).
- It extends the claims area, which the OpenPMS API owns ([claims-move-program.md](claims-move-program.md)): with Legacy
  Open Dental claims on, the program's own New Claim, Edit Claim and sending are unchanged and none of this shows.
- The owner's decisions: [owner-questions.md](../decisions/owner-questions.md#prosthetic-claims-dated-on-the-seat-seat-date-2026-12-19).

## 1. The rule, as the API applies it

1. **Making a claim** (every path): when the claim's coverage follows the rule (setting `Workflow.SeatDate.Payers`:
   `Recognised`, the payers the API recognises plus those listed; `Listed`; `Off`), the procedures whose codes are a
   group's preparation codes go on a claim of their own, one per patient, coverage and preparation date; the rest go on
   the claim made today. The prosthetic claim starts Unsent (`U`) and waits (a secondary or tertiary keeps its Hold `H` or
   Unsent and follows the same hold). A seat already completed dates it at once. The claims of a plan whose claim of the
   procedures was made before the hold and not held (another carrier's primary before a held secondary) do not follow it:
   they keep the preparation date, go as any claim and carry no `SeatHold`, so Edit Claim shows them no strip.
2. **Waiting:** the claim is never sent; its status stays as it is, Unsent for the primary, Hold Until Prior Received
   (`H`) for a claim behind it (the API refuses any other `ClaimStatus` than the stored one, `409` `claim_seat_held`).
3. **The seat:** once a seat code of the group is completed for the patient on overlapping teeth, on or after the
   preparation, the API's claim submission pass dates every row and the claim's date of service on the seat, sets it
   Waiting to Send (a secondary Hold), recomputes its estimates for the seat's benefit year, and sends it. The chart and
   the ledger keep the preparation date.
4. **Never seated:** an alert when no seat appointment is booked 14 days after the preparation (setting
   `NotBookedDays`), or when the booked seat's day passes without the seat code completed. Each opens Edit Claim and
   closes by itself.

## 2. Edit Claim (`FormClaimEdit`)

**When `Claim.SeatHold.State` is `Waiting`**, a strip above the procedures grid, as wide as the grid, in the theme's
notice colours (`UiTheme`), two lines:

- "Waiting for the seat: {group}, {seat codes} on {teeth}, prepared {preparation date}; {seat booked {date} | no seat
  booked}." (teeth from the held procedures, read as the claim's grid shows them; "all teeth" for a procedure with none)
- "It is sent by itself once the seat code is completed."

and on the strip's right, three buttons, enabled with the permission Send Claims (ClaimSend; ClaimEdit until 2026-12-22, which is only for the audit trail and which no group can be given):

| Button | What it does |
|---|---|
| **Keep Waiting** | `waitClaimSeatHold` with the claim's ETag. The alert closes; it comes back only after `NotBookedDays` more days with no seat booked. |
| **Send on Prep Date** | Asks "Send this claim dated on the preparation day? The payer may deny it until the work is delivered." (Yes/No), then `releaseClaimSeatHold` `On` `PrepDate`. The claim becomes Waiting to Send, dated as made; the API's next pass sends it. |
| **Date on Seat...** | A list of the patient's completed procedures with one of the hold's seat codes (date, code, teeth, provider), newest first, from the practice database (the chart's procedures are the program's area); the chosen one goes as `releaseClaimSeatHold` `On` `Seat` with `SeatProcNum`. For a seat the API did not match: charted on another tooth, or an implant abutment under a bridge seated with the bridge's code. With none completed it says "No seat procedure of {codes} is completed for this patient. Complete the seat code in the Chart first." |

- **The window's own changes first:** each button saves what the window changed (`saveClaimEdit`, as OK does, with
  the claim's stored status), then makes its call with the ETag that save answered; a refused save stops there with its message.
  This is what Edit Claim's Send already does before it sends.
- **After each call** the window reads the claim, its procedures and its hold again and redraws, as after Split; the
  window stays open. The API's refusals are shown in its words (`seat_not_completed`, `claim_not_held`, `claim_in_edit`,
  `412` as every claims write: "This claim was changed on another computer...").
- **The status list** shows the claim's stored status (Unsent, or Hold Until Prior Received for a claim behind the
  primary; as `getClaim` answers it with the hold) and is disabled while waiting, its tooltip "Waiting for the seat: the
  status stays as it is until the claim is released. Use Send on Prep Date to send it now." (the owner, question 5:
  "Refuse; use Send on Prep Date"). Every save of the window while the claim waits, OK and the buttons alike, sends that
  status, so the API's `409` `claim_seat_held` for another status never comes from the window.
- **Released:** when the hold's `Released` names the claim, one line in the same place, no buttons: "Dated on the seat
  {seat date} (prepared {preparation date})." or, for a release on the preparation date, "Sent on the preparation date
  {date}, released by {user}." The line stays as long as the hold is kept (the claim's history; no strip once neither
  applies).
- **Send in Edit Claim** on a waiting claim: refused by the API (`409` `claim_seat_held`), shown in its words; the
  button is not hidden (the API decides).

## 3. Claims to Send (`FormClaimsHeld`, `OpenPmsApiClaimsToSend`)

A fourth view, **Waiting for Seat**, beside Held, To mail and Failed (`ClaimsToSendView.WaitingForSeat`), filled from
`listClaimSeatHolds` (`State` `Waiting`, the clinic the window shows):

| Column | From |
|---|---|
| Patient | the item's `References` (`patient <PatNum>`, record-names.md section 8): the name the API gives; a name it withheld as the record's kind alone ("the patient"), the program reading none; from an API that neither names nor withholds it (no `References`), the program's name from the practice database |
| Prepared | `PrepDate` |
| What | the group and teeth ("Bridges, 4-6") |
| Seat booked | `SeatBooked`'s date, else "not booked" |
| Days waiting | today minus `WaitFrom` |
| Alert | the open alert's title, else blank |

Buttons: **Open** (Edit Claim on the hold's claim; double-click does the same), **Keep Waiting** and **Send on Prep
Date** (the same calls and question as Edit Claim's, for the selected row, then the list read again). The view's count
is in its tab as the others'. The `claim_seat_not_booked.*` and `claim_seat_missed.*` alerts already open Edit Claim
through their `OpenClaim` action (ALERT-OPEN); nothing new there.

## 4. New Claim when the answer has two lead claims

`createClaimsFromProcedures` `Step` `Lead` may answer more than one claim: the other procedures' claim first, then each
held prosthetic claim, the held ones named in `SeatHeldClaimNums` (the owner, question 6: "Open both claims").

- **The Account's New Claim** (`ClaimL.CreateClaimFromWrapperRouted`, verbose): Edit Claim opens on each claim in turn,
  in the answer's order, each as new (`IsNew`: OK writes "New claim created" through `saveClaimEdit`; Cancel calls
  `cancelNewClaim` for that claim only and the next one still opens). The held one opens with its strip. The unearned
  payment's allocation (`AllocateUnearnedPayment`) goes to the first claim saved, as it goes to the lead claim today.
  Then `Step` `Others` with `LeadClaimNum` the first claim saved, as now; none saved, nothing more.
- **The Primary and Secondary menu items** (`ClaimL.CreateClaimRouted`): the same, each claim made opened in turn.
- **Procedures Not Billed** (not verbose): no window; `ReadBackCreated` counts every claim the answer made (the count
  shown afterwards includes the held ones).

## 5. Send Claims

`sendClaims`, `resendClaim`, `markClaimsPrinted` and `markClaimSent` refuse a waiting claim with `409`
`claim_seat_held`, naming the claims: shown in the API's words with the claims by name (`ClaimsSendRouted.GetRefusalText`,
`References`). A held claim is Unsent or Hold Until Prior Received, never Waiting to Send, so the Send Claims list does
not show it in the first place; the refusal covers a claim sent from Edit Claim or a list read before it was held.

## 6. Setup: "Claims dated on the seat"

The five entries come in the Workflow window's Settings from the API's catalog, under their group; three need nothing new:
`Payers` (a `Choice`), `RecognisedCarriers` (`Derived`, shown read only with where it comes from), `NotBookedDays` (an
`Integer`, 1 to 365).

`Carriers` (a `ReferenceList` of `Carrier`, a kind the program knows) needed one thing in Workflow Setup: its form drew a
`ReferenceList` read only, as JSON, though the other Setup settings windows edit one in Edit Setting. Workflow Setup now
shows the records' names with **Edit...**, which opens Edit Setting on the entry, as those windows do; Edit Setting's list
of records has a filter box above it, for a list as long as the carriers. A `Derived` `ReferenceList` of a known kind
(`RecognisedCarriers`) is shown by its names, read only; one of a kind this build does not know stays read only as before.

New: an editor for the setting type **`ProcedureCodeGroups`**. Its Edit opens a window with a grid of the groups (Name,
Preparation codes, Seat codes; a code list written as the API takes it, codes and ranges such as "D2700-D2794, D6058"),
Add, Delete, and a code picker beside each code column (Procedure Codes in selection mode, the chosen codes added to the
cell). The program checks what it can before sending (a range's two ends of one length, a name given, a code in one
group only) and shows the API's field errors under their group otherwise (`422` `invalid_setting_value`; the specification,
OpenPMS-Dental-API `24eb89d`, names a group's member `<key>[i].Name`, `.PrepCodes` or `.SeatCodes`, `i` from 0, a code in
two groups under the later group, and the key alone for the value as a whole). A program
without this editor shows the entry read only, as the catalog does for any type a build does not know.

## 7. Only with the feature

Everything above shows only when `/capabilities` lists `ClaimSeatDate` on `/claims` (`ApiRouting`'s feature check,
SREL-3) and the claims area is the API's. Before SD-6, and with Legacy Open Dental claims on, Edit Claim, Claims to Send,
New Claim and Setup are as now. A claim read from an API that sends no `SeatHold` has no strip.

## 8. Packages and tests

| Package | What | Tests (`OpenPmsApiTests` on the fake API, `WindowChecksTests`) |
|---|---|---|
| SEAT-DATE-1 | The pin moved to the specification with `ClaimSeatDate`; the client regenerated (`listClaimSeatHolds`, `releaseClaimSeatHold`, `waitClaimSeatHold` in `operations.txt`); `ApiClaims` calls; New Claim with several lead claims; the `409` texts | the calls' bodies, ETags and refusals; two lead claims opened in order, one cancelled; `Others` with the first saved; the count |
| SEAT-DATE-2 | Edit Claim's strip, buttons, status lock, released line; Claims to Send's view | the strip's texts from a hold; each button's call; save first; the reload; the view's rows and buttons; nothing without the feature |
| SEAT-DATE-3 | The `ProcedureCodeGroups` editor | the grid's round trip of the API's value; the checks; field errors by group |

Each package has its port note and its gallery at 100% and 150% (Edit Claim waiting and released, Claims to Send's
view, the code groups window), audited before the owner sees it; a how-to guide, "A crown claim waiting for the seat",
with screenshots, linked from the how-to index.

## 9. Settled with the API's session (2026-12-20)

1. **Edit Claim's own lock:** `releaseClaimSeatHold` never refuses the caller's own open Edit Claim (the window that
   calls it, after saving its changes with `saveClaimEdit`); only another user's open Edit Claim is `409`
   `claim_in_edit`. `waitClaimSeatHold` does not check the lock. The order: save with the claim's stored status (`U`
   for the primary, `H` for a claim behind it; OpenPMS-Dental-API 909310e, which corrected 3a34a92's "stays `U`"), then
   the call with the ETag the save answered.
2. **The seat procedures for Date on Seat** are read from the practice database here; the API checks the one chosen
   (`409` `seat_not_completed`: not completed, or dated before the preparation).
3. **The released line:** `Claim.SeatHold` stays on a released claim's read with `State` `Released`; each `Released[]`
   entry has `ProcNums`, `On` (`Seat`, `PrepDate`, `ClaimGone`), `SeatProcNum`, `SeatDate`, `ClaimNums`,
   `DateTimeReleased` and `UserNum` (the person, for `PrepDate`), so section 2's "released by {user}" names `UserNum`.
4. **The pin:** OpenPMS-Dental-API 3a34a92 or later, where SD-2's operations are final (it also quotes the key `On`,
   which YAML had read as the boolean `true`). SEAT-DATE-1 and 2 were built on it; their follow-up moved the pin to
   a99cdec (item 5); the joint release is the API's SD-6 with the program's release.
5. **As built in the API** (OpenPMS-Dental-API 909310e, the API's SD-2 and SD-3): `listClaimSeatHolds`' items carry
   `References`, the hold's patient (`patient <PatNum>`) and claim (`claim <ClaimNum>`), named for the caller as
   alerts' references are (section 3's Patient column); `saveClaimEdit` refuses a `ClaimStatus` other than the stored
   one on a waiting claim, whatever it is (section 2's status list); the claims of plans made before the hold and not
   held do not follow it (section 1).
