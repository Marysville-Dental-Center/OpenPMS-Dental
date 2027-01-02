# Payment plans: one reckoning (PLAN-RECKON)

What is paid, due and left of a payment plan comes from one rule, which the OpenPMS API works out. Every window, list and paper shows the same figures. Status: **pieces 1 to 7 of section 6 are built; the others follow with the
API's feature `PayPlanReckoning` on `/payplans`,** in one release. With a server that doesn't list it, everything stays as it was.

## 1. Why

A payment names one installment, and the places that say "paid" read that name in five ways. Three payments of $100 that all name October can show October paid three times while November and December look open. Money that was paid ahead counted in
some figures and not in others, so a plan with $300 due and $150 paid ahead was $300 in the account and $150 where a payment is made.

## 2. The rule

- **An installment** is all that a plan charges on one day; a down payment comes before the others of its day. What was charged below 0 lowers it: an offset its own procedure's charges, an older plan's adjustment its own day. What is over pays the days after.
- **What the patient owes:** all money on the plan pays the oldest installment first, in each the interest before the principal, and the rest goes on to the next. Which installment a payment names makes no difference. What is over when all is paid is **paid ahead**.
- **Whose money it is:** a payment belongs to the procedure it names, else to its provider and clinic. Where it was entered for another one, the installment counts as paid all the same, no late charge is made, and staff are told so that they can move it.
- A plan's money stays on the plan and pays no other charge of the account.
- Insurance money that is entered on a patient's plan counts as paid. Where more was given back than paid, more is due than the open installments together; nothing is paid ahead then.

The rule is in the API's specification (`getPayPlanEdit`); the program has no copy of it. `tests/PayPlanTests/Data/plan-reckoning-cases.json` has made-up plans with their answers, the same file that the server is held to.

## 3. Where staff see it

| Place | What | From |
|---|---|---|
| Payment Plan (both kinds), the charges | **Paid** and **Left** of each installment. A day with several charges shows them on its last line. Under the last one that is due: overdue since, and paid ahead with what it covers | `Standing` of `getPayPlanEdit` |
| The same, money for another provider or clinic | A line that says so, and a button that moves it, with a preview. Payment Create; held by the lock date | `createIncomeTransfer`, `Logic` `PayPlan` |
| Payment | What is left of each installment with the splits on the screen. The window asks when a split is done, not at each key. Meanwhile the old figures stand greyed; an answer for an earlier state is thrown away. If none comes, they stay greyed with a line that says so, and the payment can be saved: the server decides there anyway | `savePayment`, `PreviewOnly` |
| Edit Payment Split | No installment any more: the plan, the procedure and the provider say whose money it is. A stored split keeps its number as it was read, so an old payment that is opened and saved is unchanged | |
| Statement | The lines stay, each charge and each payment with a running balance. The heading ("Amount Remaining", "Paid Ahead") and the amount due are the server's. The server draws every statement and receipt, so the program has nothing of this | its PDF |
| Printed plans | Every charge of the plan, and its balance; **Paid** and **Left** of each installment with their sums | section 5 |
| Income Transfer Manager | A plan's money is no entry any more, and no transfer takes it off the plan or moves it within one. Other money of the family may pay what is open on the plan. The window lists the server's answer and has nothing of its own to change | `getAccountCharges`, `Transfer` |
| Account, Select Payment Plan | The same figures. Under a plan, only when there is something to say: overdue since, paid ahead, money for another one; in Select Payment Plan only paid ahead, as its answer has no more. Nothing is called overdue where the practice hides the amount due (`PayPlanHideDueNow`) | `getAccountModule`, `listPayPlanFigures` |
| The report Payment Plans | The same figures; nothing added | its answer |

By [ui-organization.md](ui-organization.md): the figures stand with the installment they are about and the button with the plan (U5), nothing of Open Dental's moves (U11), and one question takes the place of an older one (U12).

## 4. Questions and words

| When | Words |
|---|---|
| Paid ahead | "Paid ahead: $150.00. Covers 02/01/2027 and $50.00 of 03/01/2027." Always dates, as plans go by weeks too. More than two: "Covers the installments until 04/01/2027 and $50.00 of 05/01/2027." |
| Overdue | "Overdue since 11/01/2026" |
| Money for another one | "$80.00 was entered for Dr. A and belongs to Dr. B." with **Move to Dr. B**; with another clinic the clinics' names; with several "belongs to others" and **Move It** |
| A payment puts more on a dynamic plan than it has charged | "The patient pays $50.00 more than this plan has charged until now. What should happen with it?" **Keep it for the next payments**, **Pay down the plan now**, **Back to the payment**. In place of "Payment Plan Overpayment Detected", each time, with or without interest. About what this payment itself adds; several plans in one question, each with its amount and its answer |
| A split on a plan is for somebody else than its payer | "The plan is paid by Alex Rivera. This payment would count on Sam Rivera's account, and on the plan." **Enter it for Alex Rivera**, **Keep Sam Rivera**. The payer is entered when a split is put on a plan. With version 4 of the plans' setting a split keeps its patient, and nothing is asked |
| An installment is deleted or changed | Paid in full: refused. In part: "$50.00 of this installment is paid. That money goes on to the next one. Delete it?", one question with the sum for several. Open: nothing is asked. Of a day with several charges each by itself |

## 5. The printed plans

Both papers are drawn from the plan's own lines, and left some out. Corrected with every server:

- **An older plan** left out each charge whose note has "recalculated based on" or "expected", also when staff had typed the word. The payment for it was there, so the balance was too low. Money given back was numbered like a charge.
- **A dynamic plan** left out a day that takes back what was charged too much, so its balance was too high.

**Paid and Left** are two more columns of the grid `PayPlanMain`. The built-in sheet has them; a practice's own sheet gets them with **Columns Paid and Left** in Edit Sheet Grid, which writes `PaidLeft` into the grid's `FieldValue`, empty for every grid
otherwise. So the grid's name stays, and what doesn't know the word draws the sheet as before. Without the feature the columns are left out and the others have their old widths.

**The program's own linking** (`PaymentEdit.AllocatePatientPayPlanDebitsToCredits`, where the program works out an older plan's charges itself) follows the server: what is charged below 0 comes off its own charge's interest first, or, as an adjustment, off the charges of its day, the principal before the interest. What is left of the principal alone then fills the plan's procedures in their order. Before, the interest counted into that sum, so a plan with an adjustment asked for too much, and a charge with a principal below 0 beside its interest made the next payments ask for more than they were.

## 6. Pieces

| | Piece | Released |
|---|---|---|
| 1 | The printed plans' missing lines (section 5) | by itself |
| 2 | Code that nothing calls: `PayPlans.PlanIsPaidOff`, `PayPlans.HasOutstandingPayPlansNoIns` | by itself |
| 3 | This document, the words (`PayPlanStandingWords`), the cases | by itself |
| 4 | Plan windows: Paid, Left, overdue, paid ahead, the line for another provider | 4 to 9 together |
| 5 | Delete and change of an installment | |
| 6 | The button that moves money | |
| 7 | Payment by preview, Edit Payment Split without an installment, the question about paying ahead, the payer | |
| 8 | Statement; Paid and Left on the printed plans, as columns that a practice's own sheet may leave out | |
| 9 | Account, Select Payment Plan, the report | |

## 7. What goes once 1.1 is the oldest server

Until then the program works with a server that hasn't the feature, and needs these:

- `PaySplitPayPlanAttach.GetPayPlanChargeNum` and the two for a change of the type, `PaySplitEditFacts.GetChargesDue`, `FormPaySplitEdit.GetChargesDue`: the choice of an installment.
- `PayPlans.GetAccumDue`, `GetPrincPaid`; `GetDueNow`, `GetBalance`, `GetTotalCost`, `GetAmtPaid` after their last uses.
- `PaymentEdit.GetFauxEntriesForPayPlans` for the payment window, and the linking of a plan's splits on the screen.
- `PayPlanEdit.AreAnyPayPlansOverpaid`, `GetRecalculationDataForDynamicPaymentPlans`, `CreateTransferForDynamicPaymentPlans` and the balancing behind them.
- `PayPlanEdit.IssueChargesDueForDynamicPaymentPlans`, `ApplyPrepaymentsToCharges`: nothing in the program calls them, but the tests make their charges with them. They go when the tests have another way.
- `PayPlanEdit.ApplyPrepaymentToDynamicPaymentPlan`, `CloseOutDynamicPaymentPlan`, `PayPlans.AutoClose`, with the old way of closing.
- `FormLateCharges.CreateLateCharges`, `FamilyProdBalances`; `FormRpInsPayPlansPastDue.PayPlanExtended`, `RpPayPlan.GetPayPlanTable`; `AccountModules.GetPayPlans`.
