# See how a payment plan stands

What is paid, due and left of a payment plan is the same everywhere: in the Account, where you choose a plan, in the plan's window and on
paper. All money on a plan pays the oldest installment first, and what is over goes on to the next. Which installment a payment was entered
for makes no difference.

The OpenPMS API works it out. With an older server the lists and the papers stay as they were. To put a payment on a plan, and to read the plan's own window, see [Take a payment on a payment plan](take-a-payment-on-a-payment-plan.md).

## In the Account

Under a plan in **Payment Plans** stands what needs attention, and nothing when all is well:

![Three payment plans in the Account: one overdue, one paid ahead, one in order](../screenshots/howto-payment-plan-stands.png)

- **Overdue since** the day of the oldest installment that isn't paid in full. A practice that hides the amount due of its plans doesn't
  see this line.
- **Paid ahead**: money beyond all that is due. Open the plan to see which installments it covers.
- Money that **was entered for others than it belongs to**: another provider or clinic has it. The patient owes nothing more for it. Open
  the plan to move it.

**Select Payment Plan**, where a payment is put on a plan, says under each plan what is paid ahead. Its **Due Now** and **Balance** are the same as in the Account.

## On a statement

A statement and a receipt have **Amount Remaining**, **Paid Ahead** and **Payment Plan Amount Due** from the same reckoning, above the plan's charges and payments. Invoices and limited statements show no payment plans.

## On the printed plan

The printed plan has two columns, **Paid** and **Left**, with their sums. A day with several charges has its figures on the last line of that day.

A sheet that your practice made itself doesn't change. To add the columns to it:

1. Open **Setup > Forms and Notes > Sheets**, double-click your payment plan sheet, and double-click its grid **PayPlanMain**.
2. Tick **Columns Paid and Left**. The grid is then a little wider: 729 in place of 720.
3. Click **Save**, and print a plan to see that it fits beside your other fields.

Clear the box to take the columns away again. A sheet copied from the new built-in one has them from the start.
