# Enter an insurance payment in Edit Claim

Type what the insurance paid for each procedure straight into the claim's procedure list, instead of a separate window.

![Edit Claim with a payment being typed: the rows shaded and Claim Status reading Received in italic](../screenshots/howto-claim-payment.png)

## Steps

1. Open the claim (**Edit Claim**), for example from the patient's account.
2. Click a cell of a procedure and type: **Deduct**, **Allowed**, **Ins Pay**, **Write-off**, **Remarks** or **Pay Tracking**. The first
   entry fills in By Procedure's starting values for every row not received yet (Ins Pay = the estimate, status Recd).
3. The typed rows are shaded and **Claim Status** reads *Received* in italic until the payment is saved. The totals and Pat Resp follow
   each entry. A cell that cannot be typed in says why when you click it.
4. **Deductible** and **Write Off Unpaid** do what they do in By Procedure. **Undo** drops everything typed since the last save.
5. Click **Save Payment**. Then finalize it as before: **Batch** or **This Claim** under Finalize Payment.

**Save** saves typed payments too; closing the claim with a payment not saved asks whether to save it. **As Total**, **By Procedure** and
**Supplemental** are still there.

## When the ERA of a typed payment is still Unprocessed

With a server of version 1.1, Open PMS can enter only what is missing, and says what of an ERA is on no claim: [An ERA whose payment was typed already](an-era-whose-payment-was-typed-already.md).

An ERA counts as entered when what stands on the claim comes to what it pays, or has its check number and is no less. How it is divided among the procedures, and the write-offs, don't matter. A payment on a check with another number doesn't
count, also with the same amount: two checks are two payments. Nor does one on a claim that another ERA may have paid.

Open the ERA: under the claim's line it says how much is not on the claim, or what was entered there already. The empty **Recd** cell has a tool tip. To enter only what is missing, type it in the claim with **Supplemental**. The ERA's
payment window proposes all of its payment, and says first what the claim has and what it would have then.

If the payment is missing in the claim, double-click the claim in the ERA window and enter it. If it is there, use the first of these that fits:

1. Open the insurance payment (check) and enter the ERA's **Check# or Reference#** as its **Check #**. The list of ERAs shows the new status when it is refreshed.
2. Correct the amounts in the claim, so that they are those of the ERA. Then open the ERA and close it, for its status in the list.
3. In the ERA window, select the claim and click **Detach Claim**. The payment stays in the claim.

## When an ERA finds no claim after a split

"This ERA names a claim that has another total now, for example because it was split. Please match it yourself." Double-click the line in the ERA window and choose the claim.

## More

The full design: [fb2-chart-notes-and-claims.md](../specs/fb2-chart-notes-and-claims.md), section 4.
