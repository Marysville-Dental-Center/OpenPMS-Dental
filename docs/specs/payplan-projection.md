# A dynamic payment plan's future charges from the OpenPMS API (PAYPLAN-PROJ)

The dynamic payment plan window shows a plan's charges: the down payment and the charges already made, read from the database, and the
charges still to come, which the program has worked out itself (`PayPlanEdit.GetListExpectedCharges`, with the period count of
`PayPlanEdit.CalcPeriodsForFrequency`). Since [OS-BILLING](../port-notes/OS-BILLING.md) the OpenPMS API issues the charges (the
`PayPlanCharges` job each day, and `issueDynamicPayPlanCharges` when the window opens), and on 2026-12-13 the owner fixed two of its rules
that the program's own calculation does not follow. This package makes the window show the API's schedule, so one rule, the API's, says
both what is charged and what the patient is shown. Package **PAYPLAN-PROJ**. Status: **built** ([port note PAYPLAN-PROJ](../port-notes/PAYPLAN-PROJ.md)).

## Contents

1. [The owner's decisions](#1-the-owners-decisions)
2. [What the API gives](#2-what-the-api-gives)
3. [The window](#3-the-window)
4. [When the schedule cannot be read](#4-when-the-schedule-cannot-be-read)
5. [The answers the program checks](#5-the-answers-the-program-checks)
6. [New answer codes of calls the program already makes](#6-new-answer-codes-of-calls-the-program-already-makes)
7. [What does not change](#7-what-does-not-change)
8. [Tests and gallery](#8-tests-and-gallery)
9. [Documents and build plan](#9-documents-and-build-plan)

## 1. The owner's decisions

From the service's build of the payment plan charges (owner, 2026-12-13; specification `77a8e5c`, its `decisions.md`, and `34d34bb`;
[owner-questions.md](../decisions/owner-questions.md#payplan-proj-a-dynamic-plans-missed-periods-and-nth-weekday-plans-2026-12-13)):

- **Missed periods** are charged at the next run, each on its own date, never more than the plan's total.
- **Plans on the nth weekday of the month** (the 2nd Tuesday, for example) are charged on every period, on the nth-weekday dates of their
  schedule (owner: "Charge them; bug fix"). The program's period count walked first weekdays, so such a plan was never charged after its
  first period, and the window showed its future charges on the wrong dates.

The program's calculation starts at the first period on or after today and walks first weekdays; the API's does neither of those wrongs.
One rule in one place: the window takes the API's.

## 2. What the API gives

`listProjectedPayPlanCharges` (`GET /payplancharges/Projected?PayPlanNum=`, permission `AccountModule`): the charges the plan's schedule
will issue over the rest of its life, from its first period on or after today, computed and not stored (no `PayPlanChargeNum`, no stamps),
each on the plan's own period date, `Principal` and `Interest` rounded to cents as stored, never more than the plan's total, all in one
answer (no paging). Past periods not yet charged are not listed: the next `PayPlanCharges` run charges them. `404` for no such plan and for
a plan that is not dynamic; `400` for a missing or invalid `PayPlanNum`. The period count is the run's own rule; the split of a period
between principal and interest can differ by cents from what the run charges on the day, while the dates and the total agree (`34d34bb`).

The program asks for it over the sign-in's API session, as OS-BILLING's issue call does (`BillingChargesClient`), when the operation is
listed in the API's capabilities.

## 3. The window

The rows of the Charges tab are:

- **the down payment and the charges already made**, from the database, as now (with the charges `issueDynamicPayPlanCharges` made as
  the window opened);
- **the payments**, from the database, as now;
- **the charges to come**, from `listProjectedPayPlanCharges`. A projected charge on the date of a charge already made (not the down
  payment) is left out, as the program's calculation did. The API leaves out a period whose charge staff deleted or moved ([number 75](api-ledger.md#9-bugs-found)).

Every column and total stays: Date, Description, Principal, Interest, Due, Payment, Balance, the sums of what has come due, Total Cost (the
production plus all interest), Accumulated Due and Principal Paid. The Production tab's attached principal and interest, the next charge
Add Charge offers, Print and Sign & Print (the printed schedule and its totals; a sheet gets the API's charges as a parameter of its own)
read the same rows.

The schedule is read once each time the window reads the plan from the database (as it opens, after a charge is added, edited or
deleted, after a payment changes, after the terms are saved), off the UI thread behind a progress window, and not again for a box that
only changes how the rows are shown.

**Terms that are not saved yet.** The API projects the plan as the database holds it. While the window shows terms that differ from the
saved ones (a new plan, or terms or production changed after Unlock and not saved), the rows to come are the program's preview of those
terms, as before; once the terms are saved, the window reads the API's schedule. A new plan's first charges, made when it is saved with a
first payment on or before today, are unchanged.

## 4. When the schedule cannot be read

The area moved to the API with OS-BILLING's release; there is no direct mode. When the schedule cannot be read, the window shows the
down payment, the charges already made and the payments from the database, and a note in place of the rows to come, in OS-BILLING's style:

- no OpenPMS API address: "The charges to come cannot be shown: this computer has no OpenPMS API address. Only the charges already made
  are listed."
- the API not answering: "The charges to come cannot be shown right now: the OpenPMS API at <address> is not answering. Only the charges
  already made are listed; reopen the plan when it is back."
- the operation not listed: "The charges to come cannot be shown: the OpenPMS API at <address> does not show payment plan schedules yet.
  Only the charges already made are listed."
- `404`: "The charges to come cannot be shown: the OpenPMS API has no schedule for this plan. Only the charges already made are listed."
- anything else (a refusal, an answer the program does not take): "The charges to come cannot be shown right now: <the API's title or the
  reason>. Only the charges already made are listed."

No message box: the issue call as the window opens already says when the API is not answering. Total Cost is left blank (the interest
to come is not known). Add Charge says the next charge cannot be read now; Print and Sign & Print say the schedule cannot be printed until
it can be read, since a printed plan without it would understate the loan's cost. The log gets the operation, the plan's number and the
status, never patient data.

## 5. The answers the program checks

The answer is untrusted. It is refused as a whole, as an invalid answer (the note's last case), when:

- it has a `Next` link (the operation is not paged), or more than 2000 charges (the program's own ceiling for one plan);
- a charge has no date, a date before 1880 or after 9999, `Principal` or `Interest` that is not a number within plus or minus 100 million,
  a `ChargeType` other than `Debit`, a `LinkType` the program does not know, `IsDownPayment` true, or a `PayPlanNum` other than the plan's.

Each charge becomes a `PayPlanCharge` of the plan: its patient and guarantor the plan's, its provider, clinic,
`FKey` and `LinkType` as given, an empty note, no `PayPlanChargeNum`.

## 6. New answer codes of calls the program already makes

- `issueDynamicPayPlanCharges` `409` `plan_busy` (the plan held by another writer, the nightly run for example): "This payment plan is being
  charged in the OpenPMS API right now, so its charges due were not issued now. Reopen the plan shortly to see them." The window opens with
  the charges it has, as for every other refusal of that call.
- `resolveRecurringChargeInDoubt` `409` `no_payment_type` and `409` `card_busy` (the Recurring Charges window's question about a charge in
  doubt): the problem's title is shown to staff ("The charge in doubt was not settled: <title>"), with the program's own words when the
  title is empty. The charge stays in doubt and is asked about again at the next Send.

## 7. What does not change

- **Patient and insurance payment plans** keep the program's calculation; nothing of theirs is asked of the API.
- **Other places that add up a dynamic plan's interest to come** keep the program's calculation for now: the Account module's payment
  plan grid (its interest and Total Cost), the Total Cost column of Select Payment Plan and Edit Credit Card's plan list
  (`PayPlans.GetTotalCost`), the plan's sheet when it is saved to the patient's images (`PayPlans.PayPlanToSheet`), Edit Charge opened on
  its own, and Close Payment Plans' check of what is left to pay. They are business code that reads many plans at once (some of it in
  the Middle Tier server); one API call per plan there is not the answer. They follow when the API answers with a plan's interest to come
  in its plan list (a question for the specification, section 9).
- `PayPlanEdit.CalcPeriodsForFrequency` and `GetListExpectedCharges` stay, for those places, the preview of unsaved terms, a new plan's
  first charges, the down payment, the close-out, and the tests of the old service's code.

## 8. Tests and gallery

`tests/OpenPmsApiTests/PayPlanProjectionTests.cs` against the fake API (`FakeBillingChargesApi`, which answers
`listProjectedPayPlanCharges` for the plans a test gives it): the projected rows mapped and combined with the charges already made; the
operation not listed, the API down, `404`, a paged or bad answer each give the note and only the database's charges; the totals of the
combined rows; whether the window's terms are the saved ones; `plan_busy`, `no_payment_type` and `card_busy` in staff words. The window's
wiring is checked from its source (`tests/BPAYTests/PayPlanProjectionWiringTests.cs`).

Gallery G-PAYPLAN-PROJ: the dynamic payment plan window with the note, at 100% and 150% (FitGallery state `ppproj-unavailable`).

## 9. Documents and build plan

| Step | What |
|---|---|
| 1 | This design, listed in [docs/README.md](../README.md). |
| 2 | The specification pin to `77a8e5c`, then `34d34bb` (finally `355f7d0`, with only the clearinghouse retry's descriptions after it), and the client regenerated (`listProjectedPayPlanCharges`, its `ApiPayPlanCharge`). |
| 3 | `BillingChargesClient.ListProjectedPayPlanCharges`, `PayPlanProjections` (the checks, the mapping, the rows, the notes), the window. |
| 4 | Tests, gallery, the port note, the release notes, OS-BILLING's port note pointing here. |

**Question for the specification** (sent with this package's report): the interest to come of each dynamic plan in the API's plan list,
so the Account module and the plan lists can show the API's totals without a call per plan.
