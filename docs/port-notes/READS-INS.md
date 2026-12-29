# READS-INS: insurance plans, read through the API

The windows that choose, show and change an insurance plan, for package RD-6 of [reading through the OpenPMS API](../specs/api-reads.md). How they save is in [MA-ROUTE-INS](MA-ROUTE-INS.md).

**Switched off:** `ApiRouting.IsReadRouted(ApiArea.InsuranceSetup)` answers no in this build, and everything below is then read from the database.

| Piece | What | State |
|---|---|---|
| 1 | Select Insurance Plan, for the six places that open it | built |
| 2 | Edit Insurance Plan | built |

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

## 2. Edit Insurance Plan

`InsPlanEditData` (`Api/InsuranceSetup/InsPlanEditData.cs`) has all that the window shows: the plan, the subscription, the coverage, the benefits, the names, the adjustments, the other subscribers and the three dates. That is one call, `getInsPlanEdit`, or the questions
that the window asked the database before. `FormInsPlan.Read.cs` is the window's part. A subscription opened without a coverage (Plans for Family) is named by its own number (`InsSubNum`), when it is read and when it is saved.

| When | What is read |
|---|---|
| The window opens | everything, once |
| A plan is picked from the list | everything of that plan, once |
| Save, Drop, Delete, Request | how the plan, the subscription and the coverage are now, once for all the checks that follow |
| An adjustment is added, changed or deleted; a benefits request is sent | the same answer again, for that part |
| Other Subscribers, another subscriber's note, Change (subscriber), a change for all subscribers | only that |

**Different when it is read through the API:**

| What | From the database | Through the API | Why |
|---|---|---|---|
| The rows the window was opened on | as the caller had them | as they are stored when it opens, for the caller too | an old row would be refused at the save |
| The button Other Subscribers instead of the list | above 10,000 others | above 500 | the answer has at most 500 names; the button's list has all |
| "Received claims exist" when a carrier is changed; claims that stop Drop; what stops Delete | looked for by the window first | the API looks, and asks or refuses in its own words | the check is the save's own, so it is made once |
| Whether the carrier or the employer typed is there already | asked of the database | looked up in the lists in memory, compared as the database compares | those lists are kept current by the API's events |

**Corrected on the way,** both ways: a plan picked from the list that was never verified kept showing the "last verified" date of the plan before it. The older DentalXChange request for benefits (below) named the family's guarantor as the subscriber, had the relationship 34, "other", for everybody, and had the first and last name of the provider who receives the answer in each other's place.

The older DentalXChange request for benefits is still sent by the program on the practice's own connection. What it says of the patient, the subscriber and the providers comes from `DciEligibilityValues`, which has the same text from the database and from the rows. A value that is
masked for the user is never sent: a request that needs it is refused with the reason.

**Compared** by the trial's reads ([READS-G10](READS-G10.md)): `tests/ApiTrialTests/Reads/InsPlanEditReads.cs` has each of these questions, for plans, subscriptions and coverages of every kind.
