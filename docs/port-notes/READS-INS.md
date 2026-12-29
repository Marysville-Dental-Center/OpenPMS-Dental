# READS-INS: insurance plans, read through the API

The windows that choose, show and change an insurance plan, for package RD-6 of [reading through the OpenPMS API](../specs/api-reads.md). How they save is in [MA-ROUTE-INS](MA-ROUTE-INS.md).

**Switched off:** `ApiRouting.IsReadRouted(ApiArea.InsuranceSetup)` answers no in this build, and everything below is then read from the database.

| Piece | What | State |
|---|---|---|
| 1 | Select Insurance Plan, for the six places that open it | built |
| 2 | Edit Insurance Plan | open |

## 1. Select Insurance Plan

`InsPlanChoices.Read(patNum)` (`Api/InsuranceSetup/InsPlanChoices.cs`) gives the rows in one call, `getInsPlansToChoose`, or from the database. The window (`FormInsPlanSelectFam`) and what it hands back are the same both ways.

| Opened from | Takes from the choice |
|---|---|
| Edit Appointment, Insurance 1 and 2 | the plan |
| Edit Claim, Other Coverage | the plan and the subscription |
| Payment Plan, Change | the plan and the subscription |
| Edit Procedure, Add Estimate | the plan and the subscription; without asking when the patient has exactly one coverage |
| Treatment Plan, PreAuthorization | the same, with the plan's claim form, whether it is medical, and the relationship |

- **The choice is an `InsPlanChoice`, not the rows of the plan and the subscription.** The answer has only what these windows use, and a column that is not there must not look empty. Edit Procedure and the Treatment Plan work out an estimate from the whole plan when they save it
  themselves, and take it then from the plans that they have loaded.
- **The question is asked before the window is there** and waits for the answer, because two of the places show no window when there is nothing to choose. It was four questions to the database and one more for each row.
- **No answer** is said when the window is shown, which then closes as with Cancel. Nothing is chosen, so every place shows it.

**Corrected on the way,** both ways: a subscription whose plan is gone made the window fail. It has a row without a carrier now, and choosing it says why it can't be.
