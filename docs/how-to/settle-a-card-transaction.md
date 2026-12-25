# Settle a card transaction that nobody knows

Sometimes a card company's answer gets lost: the terminal or the network stops, and nobody knows whether the card was charged. **Card Transactions** lists every card that was run, also the declined ones, and
under **To settle** what somebody has to look at. The same amount can't be run again for that patient until it is settled.

![Card Transactions on To settle, with fictional patients: one that nobody knows, one that was approved and is not on the account, a void that left an adjustment, and a recurring charge that nobody
knows](../screenshots/howto-card-transactions.png)

## Find it

Open **Tools > Card Transactions**, or **Open** on its alert in the **Alerts** window. The window opens on **To settle** when there is something; a yellow status means that somebody has to act. Select a row: the box
under the list says what happened, where to look and for what.

If the box names another computer that is on, open Card Transactions there first. That computer may still have the answer and sends it by itself.

## Say what the card company shows

1. Look the transaction up at the card company, by the amount, the time, the terminal or the order number in the box.
2. Click **Settle**. It needs the permission **Payment Create**, and the audit trail has who settled it.
3. Choose the answer:
   - **It was charged.** Type the card company's transaction number, and the amount. The payment goes on the account now. If the account has a payment of that amount already, the program asks whether it is this one.
   - **It was not charged.** Nothing goes on the account, and the card can be run again. The program asks once more.

![Settle Card Transaction: Was this card charged? with the two answers, neither chosen](../screenshots/howto-card-transaction-settle.png)

If the card company's answer arrives after all, it counts, and an alert says so.

## The others under To settle

| Status | What to do |
|---|---|
| **Approved, not on account** | Settle asks whether the payment is on the account already. Choose the payment, or let the program put it there |
| **Approved, to check** | The box says what to look at, for example an accounting transaction to make by hand. Do it, then Settle and **Yes, it is done** |
| **Approved, recorded in part** | Somebody changed the account meanwhile. Put it right by hand, then Settle |
| **Approved, refused by the server** | Only on the computer that has the answer. Send it again, or enter it by hand and take it off this computer |

The box can also say that a part of a payment is a prepayment now, because what it was for was deleted before the payment was recorded. Open the payment and give that part its place, if it has one.

A yellow line at the top says that this computer still has an answer to send. It does so by itself; **Send Now** does it at once. Do not run that card again.

## See the cards of a day

Choose **All** for every card that was run between two days, with the payments of the patient portal. **Open Payment** and **Go to Account** open what the row is about; **Void** and **Return** are for a payment of the
patient portal. One that was run at the desk is voided from its payment.

More: [the design](../specs/card-transactions-window.md).
