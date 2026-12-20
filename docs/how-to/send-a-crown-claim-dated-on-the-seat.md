# A crown claim waiting for the seat

Some payers pay a crown, bridge, denture, veneer or cast post on the day it is delivered, not on the day it was prepared. You bill
the procedure on the preparation day and chart a no-fee seat code (N4118 to N4127, for example) on the delivery day. With the
OpenPMS API serving claims, the claim for the preparation waits in Open PMS until the seat code is completed; then the OpenPMS API
dates it on the seat and sends it by itself. Nothing is sent early, and nothing waits on you unless the patient does not come back.

![Edit Claim on a bridge's claim waiting for its seat: the strip above the procedures, its three buttons, Claim Status locked](../screenshots/howto-claim-seat-waiting.png)

## Make the claim

1. In the Account, select the procedures and click **New Claim** (or the claim type) as usual.
2. When the preparation goes on a claim of its own, Edit Claim opens on each claim in turn: first the other procedures' claim, then
   the claim waiting for the seat. **OK** saves a claim, **Cancel** cancels only that one; the next one still opens.

## While it waits

Edit Claim shows a strip above the procedures: what it waits for, the preparation date and whether a seat appointment is booked.
**Claim Status** keeps the status the claim has (**Unsent**, or **Hold Until Prior Received** for a secondary claim behind the
primary) and cannot be changed. Usually you do nothing: complete the seat code in the Chart on the delivery day and the claim goes by
itself.

- **Keep Waiting:** the patient will come later; the "no seat booked" alert closes and comes back only if still no seat is booked.
- **Send on Prep Date:** send it now, dated on the preparation day (for a patient who will not return). The payer may deny it until
  the work is delivered, so Open PMS asks first.
- **Date on Seat...:** the seat was charted in a way the OpenPMS API did not match (another tooth, an abutment under a bridge):
  choose the completed seat procedure from the list and the claim is dated on it.

Each button saves your changes in Edit Claim first. Once the claim is released the strip becomes one line, such as "Dated on the
seat 12/22/2026 (prepared 12/1/2026)."

## See every claim waiting

In **Manage** > **Send Claims** > **Claims to Send**, choose **Waiting for Seat** in **Show**: each claim with its patient, the
preparation date, the seat appointment, the days it has waited and its alert. **Open**, **Keep Waiting** and **Send on Prep Date**
work on the selected claim as in Edit Claim.

![Claims to Send's Waiting for Seat with three fictional claims: no seat booked, a seat booked and a seat appointment missed](../screenshots/howto-claims-to-send-waiting-for-seat.png)

These parts show only when the OpenPMS API offers claims dated on the seat and serves the claims area (Legacy Open Dental claims off).
Which payers follow the rule and which codes are a preparation and a seat are settings in the Workflow window.

See [the design](../specs/seat-date-claims.md) and [the port note](../port-notes/SEAT-DATE.md).
