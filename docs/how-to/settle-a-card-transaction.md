# Settle a card transaction that nobody knows

Sometimes a card company's answer gets lost: the terminal or the network stops, and nobody knows whether the card was charged. **Card Transactions** lists every card that was run, also the declined ones, and
under **To settle** what somebody has to look at, also [a payment, an adjustment or a payment plan that was saved only in part](#finish-what-was-saved-only-in-part). The same amount can't be run again for that patient until it is settled.

![Card Transactions on To settle, with fictional patients: one that nobody knows, one that was approved and is not on the account, a void that left an adjustment, and a recurring charge that nobody
knows](../screenshots/howto-card-transactions.png)

## Find it

Open **Tools > Card Transactions**, or **Open** on its alert in the **Alerts** window. The window opens on **To settle** when there is something; a yellow status means that somebody has to act. Select a row: the box
under the list says what happened, where to look and for what.

If the box names another computer that is on, open Card Transactions there first. That computer may still have the answer and sends it by itself.

## Say what the card company shows

1. Look the transaction up at the card company, by the amount, the time, the terminal or the order number in the box.
2. Click **Settle**. It needs the permission **Payment Create**, and the audit trail has who settled it.
3. Choose the answer, and click **Save**:
   - **It was charged.** Type the card company's transaction number, and the amount. The payment goes on the account now. If the account has a payment of that amount already, the program asks whether it is this one.
   - **It was not charged.** Nothing goes on the account, and the card can be run again. The program asks once more.

Not sure yet? Close the window: the row stays in the list. For a refund, a void or an amount that is only held, the question and the two answers say so. A **recurring charge** has its amount already; when it was not charged, the
program says when the card is due again.

![Settle Card Transaction: Was this card charged? with the two answers, neither chosen](../screenshots/howto-card-transaction-settle.png)

If the card company's answer arrives after all, it counts, and an alert says so.

## The others under To settle

| Status | What to do |
|---|---|
| **Approved, not on account** | Settle asks whether the payment is on the account already. Choose the payment, or let the program put it there |
| **Approved, to check** | The box says what to look at, for example an accounting transaction to make by hand. Do it, then Settle and **Yes, it is done** |
| **Approved, recorded in part** | Somebody changed the account meanwhile. Put it right by hand, then Settle |
| **Approved, refused by the server** | Only on the computer that has the answer. Send it again, or enter it by hand (**Copy** has everything you need) and take it off this computer |
| **Not known**, for a card that was to be saved | The card is not saved with the patient. If it is wanted, add it again in Credit Card Manage. Then Settle and **Done** |

The box can also say that a part of a payment is a prepayment now, because what it was for was deleted before the payment was recorded. Open the payment and give that part its place, if it has one.

A yellow line at the top says that this computer still has an answer to send. It does so by itself; **Send Now** does it at once. Do not run that card again.

## An alert says that a computer keeps a card company's answer

The server was away when the card was run, so the answer waits on that computer, and the payment is not on the account yet.

1. Sign in to Windows on the computer that the alert names, **with the Windows account that it names**, and then in Open PMS. The answer goes to the server by itself within some minutes, and the alert closes.
2. Was it refused? Then it is under **To settle** in Card Transactions on that computer: see **Approved, refused by the server** above.
3. Does the alert stay, and Card Transactions on that computer shows no such answer? Then Windows cannot read it any more, which can happen after the Windows account's password was reset. **Look the payment up at the card company,** by the
   day and the time in the alert. Settle it in Card Transactions if it is listed there, else enter the payment by hand when it was charged. Then click **Resolve** on the alert in the **Alerts** window. It comes back only when there are more.

## Leave a card that is still at the terminal

You can click **Stop waiting**, or close the card company's page, at any time. The transaction goes on without the window. Choose before you stop what happens **if it is still approved**:

- **Enter the payment, and tell us with an alert.** The server puts the payment on the account, for what was on the screen when you started the card.
- **Void it, and tell us with an alert.**

If there is no answer yet, the payment window closes too, without saving a payment. **Don't enter the payment by hand, and don't run the card again:** the same amount waits until this one has ended. **Card Transactions**, on **All**, says what became of it.
For an insurance company's card, and for an amount that is only held, nothing is entered by itself: an alert tells you that it was approved.

## Finish what was saved only in part

When the connection or the server stops while a payment, an adjustment, a payment plan, a deposit or a saved card is being saved, press **Save** again in the same window: it is finished, and nothing is saved twice. When that window is
gone, the save is a row under **To settle**, and an alert opens it. It can take a minute until it is listed; the window reads the list again by itself.

1. Select the row. The box says what is on the account and what is missing.
2. Click **Settle** and choose:

| Status | The question | The answers |
|---|---|---|
| **Saved in part**, **Not finished** | Finish it? | **Finish it**: the server does what is missing. **Leave the account as it is**: somebody has put it right by hand |
| **Not finished, entered since** | Is it the same payment, or are there two? **Open** shows the one that was entered since | **It is the same payment: keep one**, or **These are two payments: record this one too** |

![Settle Unfinished Save: a payment that was saved only in part, what is on the account and what is missing, with the two answers](../screenshots/howto-unfinished-save-settle.png)

If the program says that only the window that saved it has what is missing, and that window is closed, put the account right by hand. Then choose **Leave the account as it is**.

## See the cards of a day

Choose **All** for every card that was run between two days, with the payments of the patient portal. **Open Payment** and **Go to Account** open what the row is about; **Void** and **Return** are for a payment of the
patient portal. One that was run at the desk is voided from its payment.

More: [the design](../specs/card-transactions-window.md), [the saves that stopped](../specs/unfinished-ledger-saves.md).
