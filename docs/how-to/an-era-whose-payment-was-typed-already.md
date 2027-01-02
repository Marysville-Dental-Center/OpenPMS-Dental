# An ERA whose payment was typed already

Staff typed a payment from the payer's paper, and the same payment comes as an ERA later. Open PMS asks which it is, enters only what is missing, and keeps the ERA open while money of it is on no claim. You need
**Insurance Payment Create** and a server of version 1.1. With an older server, see [Enter an insurance payment in Edit Claim](enter-a-claim-payment.md#when-the-era-of-a-typed-payment-is-still-unprocessed).

## Enter the ERA's payment

1. In the Manage module, open **ERAs**, and the ERA with a double-click.
2. Double-click the claim. When a payment stands on it already, Open PMS says how much, and asks:
   - **Same payment: add what is missing.** What was typed stays, and the payment window proposes the rest. It can be empty: then Save only says that the typed payment is this ERA's.
   - **Another payment: add all of it.** The payer has paid twice, for example after an appeal.
   - **Cancel.** Nothing is entered. Look at the claim first when you aren't sure.
3. Click **Finalize Payment** as before.

### Split a procedure off

**Split Claim** is refused in this window when something on the claim is received already that isn't from this ERA, with a payment or with 0.00: the ERA's money for the procedure split off would stand on no claim. Open PMS says so
and closes the window without saving. Open the claim again, and enter the ERA's payment on the whole claim. Then compare the write-off with the ERA, and enter it in **Edit Claim** if it is missing: on a claim that was received before, the ERA's write-off isn't entered.

Was a procedure split off this way with an earlier version?

- After **Same payment**: open the ERA's claim again, choose **Same payment** once more, and save. Enter nothing by hand on the split-off claim.
- After **Another payment**, or when the claim was received with 0.00: enter the procedure's amount from the ERA by hand on the split-off claim. When the payment that was typed on the first claim was this ERA's, set that amount to 0.00 there.

Was more typed for a procedure than the ERA pays? Then the first answer isn't there. Open PMS names the procedure; correct it in the claim.

## Money of the ERA that is on no claim

The ERA's window says it above the claims, and the list of ERAs in the column **On No Claim**. The ERA stays open until the rest is entered. When nothing more is to be entered, click **Mark as Finished**. The window then
says who did it, when and with how much; **Not Finished** takes it back.

![An ERA with money on no claim, and the button Mark as Finished](../screenshots/howto-era-money-on-no-claim.png)

"open the ERA" in the column means that the amount isn't worked out yet: it is there when you open the ERA.

## Finalized ERAs of before

ERAs that were finalized earlier can have money on no claim too.

1. In the list of ERAs, check **Finalized, with money on no claim**. The dates change to the last 24 months; choose an earlier day to see more.
2. Each row is a claim: what its ERAs pay, what stands on the claim, and what is missing. The line above the list has the sums.
3. Double-click a row to open the claim. **Open ERA** shows what the payer wrote.
4. Enter what is missing with **Supplemental**. Or, when the claim is right with less, click **Right as It Is**. It stays in the list with your name and the date, and isn't counted any more. **Count Again** takes it back.

![Finalized ERAs with money on no claim](../screenshots/howto-eras-finalized-with-money.png)

Look at the claim before you enter anything: money that the payer took back on paper, or that was taken back by an adjustment, stands in no ERA, so such a claim is in the list although nothing is missing.

More: [how it works](../specs/era-typed-before.md).
