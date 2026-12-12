# Choose Initial or Replacement for a crown, bridge or denture on a claim

A claim for a crown, bridge or denture tells the payer whether it is the first one at that place (Initial) or replaces an earlier one
(Replacement, with the date the earlier one was placed). Open PMS keeps this choice on each procedure, so the paper claim and the
electronic claim always say the same.

![Edit Claim's Crown, Bridge, or Denture box with Initial chosen; No is not offered, since the claim holds a crown](../screenshots/howto-claim-prosthesis.png)

## Choose it on the claim

1. Open the claim (**Edit Claim**). The **Crown, Bridge, or Denture** box shows what the claim's procedures say.
2. Click **Initial** or **Replacement**. For a replacement, type the **Prior Date of Placement**.
3. Click **OK**. Every crown, bridge and denture on the claim takes the choice.

- **No** is offered only for a claim without a crown, bridge or denture; **Initial** and **Replacement** only for one with.
- When nothing is checked, a crown, bridge or denture on the claim has no choice yet: choose one before sending.
- When the claim mixes them (an initial crown and a replacement bridge), the box shows **Replacement** with the earliest prior date, as
  the paper form prints it; each procedure keeps its own choice on the electronic claim. Change one procedure's choice in **Edit
  Procedure**, **Prosthesis Replacement**, rather than on the claim, which would set them all.

## Or choose it on the procedure

In **Edit Procedure**, set **Prosthesis Replacement** (and its **Original** date for a replacement). The claim shows the change the next
time it is opened.

If a claim will not send, the message names the procedure code and both places to choose it.

See [the design](../specs/claim-prosthesis-choice.md).
