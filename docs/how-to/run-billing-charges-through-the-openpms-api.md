# Run billing charges through the OpenPMS API

The OpenPMS API runs the practice's billing jobs: repeating charges, dynamic payment plan charges, recurring card charges and the Family
Balancer, on schedule in that order before aging and statements, and when staff run them from their windows. The windows look as before;
they ask the API and show how its run goes.

## Before you start

- The API runs the job. If it does not, the window says so and runs nothing.
- The API checks the user's permissions: Repeating Charge Tool, Payment Create for recurring charges, Security Admin for the Family
  Balancer.
- For recurring charges, each card processor is set up in its setup window (Setup > Program Links). **Save** gives the logins
  that you changed to the server, which charges the cards. They are not shown again. The window's test (PayConnect, Global Payments, PaySimple) asks the server to try them.

## Repeating charges

Open **Tools** > **Repeating Charges**, choose whether to **Run aging on accounts after posting charges**, and click **OK**. The line above the buttons shows the API's
progress; when it ends, a message says how many procedures and claims were added. You may close the window: the run goes on.

## Recurring charges

![Recurring Charges with a card in doubt and one whose processor is not set up in the OpenPMS API](../screenshots/howto-recurring-charges-openpms-api.png)

1. Open **Tools** > **CC Recurring Charges** (it needs the permission Payment Create). The list comes from the API.
2. A **highlighted** card is **in doubt** (its **Note**, the last column, says so): an earlier charge may have reached the processor, and
   the API never charges it again by itself. A card whose Note says "Not set up in the OpenPMS API" is not sent; set up its processor
   first. The line beside **Send** counts both.
3. Select the cards and click **Send**. For each card in doubt you are asked whether it was charged: check the processor's site, then
   **Yes** (type the processor's transaction number), **No** (it is charged now with the others) or **Cancel** (left in doubt).
4. **Send** becomes **Stop** while the API charges the cards; the line beside it shows how far it is. When it ends, a message gives the
   cards charged, failed and in doubt, and the failure e-mails sent. **Leave the window open until then:** closing it stops the run after the card that is being charged.

A charge in doubt is also in **Card Transactions**, under **To settle**, where you can [settle it](settle-a-card-transaction.md) without sending the others.

## Family Balancer

![The Family Balancer running a rigorous income transfer in the OpenPMS API](../screenshots/howto-family-balancer-openpms-api.png)

Open **Tools** > **Database Maintenance**, the **Tools** tab, and run **Balance Families** (or **Balance Family** for the selected
patient's family). Set the tool's options and click its **Start** button (**Start Rigorous**, for example). The progress bar, the payments made and
the output come from the API; the same button, now **Stop Rigorous**, stops the run. Closing the window during a run asks whether to stop it.

**Delete All Transfers** deletes the family's income transfers first. Before anything is deleted, a question says how many, and how many
payments without a payment type stay. An income transfer has no amount, and its splits add up to 0. A payment without a type that has an
amount is money: open it in the account and select its type. The check **PaymentIncomeTransferIssues** of Database Maintenance lists them.

Version 1.0.0 of the OpenPMS API does not look at the amounts and would delete such payments too. With it, the window does not run with
**Delete All Transfers**, and the settings of the automatic run don't take it. If it was turned on there before, open **Configure Automation** and uncheck it.

## Finance, billing and late charges that are not finished

When a run of **Billing/Finance Charges** or **Late Charges** was stopped, or a family could not be charged, **Charges Not Finished** opens; later, **Open** on its alert in the **Alerts** window opens it. It lists the
patients who were not charged and why.

![Charges Not Finished: 118 charges made, two patients who could not be charged and why, with Go On and Undo; fictional patients](../screenshots/howto-charges-not-finished.png)

1. Look at the patients: **Go to Account** opens the selected one's account, and the window stays open. An **X** means that the charge was saved only in part: **Open Unfinished Save** finishes or settles it.
2. Click **Go On**. It makes the charges that are missing, with the settings the run was started with. No family is charged twice. Each amount is the one worked out when the run was started, also for a family that has paid a part since;
   one that owes nothing any more is not charged and is listed with that reason.

To start over instead, click **Undo**: it deletes all these charges of that date, **also those that somebody entered by hand**. If an undo was stopped, click **Undo Again**; until then no new ones can be made with that date.

## Dynamic payment plans

Opening a dynamic payment plan asks the API to add the charges due up to today, so the plan shows them. The API also adds them every
day at the **Pay Plan run time (OpenPMS API)** (Setup > Preferences > Account - General > Payments).

A saved plan's charges to come are the API's schedule, the dates and amounts its runs will charge. When the API cannot give them (it is not
answering, for example), the plan lists the charges already made with a note below the Note box, Total Cost of Loan is blank, and Add Charge,
Print and Sign & Print wait until the plan is reopened with the API back. While you change a plan's terms, the rows show a preview of the
new terms until you save them. If the plan is being charged at that moment, the window says so: reopen it shortly.

In Recurring Charges, settling a charge in doubt can be refused while no payment type is defined or while a run holds the card; the
window shows the API's reason and the charge stays in doubt until the next Send. When its card was moved to another clinic or deleted meanwhile, the
window says that the charge isn't in your clinics any more and reads the list again; if it isn't there, somebody who sees all clinics settles it.

See the [design](../specs/od-service-jobs-api.md#7-billing-jobs-repeating-payment-plan-and-recurring-charges-the-family-balancer-automatic-era-posting)
for what the API does in each run.
