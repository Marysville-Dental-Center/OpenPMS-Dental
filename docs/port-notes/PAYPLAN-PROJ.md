# PAYPLAN-PROJ: a dynamic payment plan's charges to come from the OpenPMS API (built)

Design: [payplan-projection.md](../specs/payplan-projection.md). The owner fixed two rules of the API's payment plan charges on 2026-12-13
(missed periods charged at the next run; plans on the nth weekday charged on every period, "Charge them; bug fix";
[owner-questions.md](../decisions/owner-questions.md#payplan-proj-a-dynamic-plans-missed-periods-and-nth-weekday-plans-2026-12-13)), so the
dynamic payment plan window now shows the API's schedule instead of the program's own count. Follows [OS-BILLING](OS-BILLING.md). No schema
change.

## Across the repositories

- **Specification** (OpenPMS-Dental-API `77a8e5c`, then `34d34bb`, which only describes the operation: the period count is the run's own
  rule, and a period's split between principal and interest can differ by cents from what the run charges, while the dates and the total
  agree): `listProjectedPayPlanCharges` (`GET /payplancharges/Projected?PayPlanNum=`), `issueDynamicPayPlanCharges` `409` `plan_busy`,
  `resolveRecurringChargeInDoubt` `409` `no_payment_type` and `card_busy`.
- **The API's service** builds and serves the operation; the program checks that it is listed before asking.

## The client

`tools/api-client/spec-pin.txt` moved to `355f7d0` (after `34d34bb`, only the clearinghouse delivery retry's descriptions); `operations.txt` gained `listProjectedPayPlanCharges`; `generate_api_client.py` names the
schema's `PayPlanCharge` `ApiPayPlanCharge` (the program has its own `PayPlanCharge`); the client was regenerated
(`generate_api_client.py --check` passes).

## Done

- **The business layer** (`OpenPmsDentalBusiness/Api/Workflow/`):
  - `BillingCharges.cs`: `BillingChargesClient.ListProjectedPayPlanCharges` (the version and the operation checked first; not listed:
    `BillingChargesNotServedException`, nothing sent); `GetFailureMessage` words `plan_busy`, `no_payment_type` and `card_busy`
    (`GetInDoubtTitle`: the API's title, or the program's own words when it has none).
  - `PayPlanProjection.cs` (new): `PayPlanProjections.Read` (the call, its failures as a state and a note, the log line with the plan's
    number and the status only), `ToPayPlanCharges` (the answer checked whole: a `Next` link, more than 2000 charges, a charge without a
    date or before 1880, an amount missing or beyond 100 million, not `Debit`, an unknown `LinkType`, a down payment, another plan's charge
    each refuse it as an invalid answer), `Combine` (the database's charges and the charges to come; one to come on the date of a charge
    made is left out, as before), `AreTermsSaved` (whether the window shows the saved terms), and the notes of section 4.
- **The program**: `BillingChargesL.ReadPayPlanProjection` (off the UI thread behind a progress window). `FormPayPlanDynamic`: the rows to
  come of a saved plan with saved terms are the API's (`GetScheduleCharges`, read once each time the plan is read from the database and
  after the terms are saved); unsaved terms keep the program's preview; when the schedule cannot be read, the new `labelScheduleNote`
  below the Note box shows the note, Total Cost is blank, and Add Charge, Print and Sign & Print refuse with a message. The plan's sheet
  gets the window's charges to come (`SheetDataTableUtil.ParamPayPlanChargesToCome`; without it, as before).
- `plan_busy` as the window opens: shown with "The plan opens with the charges it has.", as every other refusal of that call. The
  Recurring Charges window's question about a charge in doubt already shows `GetFailureMessage`, so its new codes need no window change.

## Not routed (the program's calculation stays)

`PayPlanEdit.CalcPeriodsForFrequency` and `GetListExpectedCharges` stay. Nothing else uses them to show a saved dynamic plan in this window.
They still serve: the Account module's payment plan grid (interest and Total Cost), `PayPlans.GetTotalCost` (Select Payment Plan, Edit Credit
Card's plan list), `PayPlans.PayPlanToSheet` (a plan's sheet saved to the patient's images), Edit Charge opened on its own,
`PayPlans.AutoClose` (Close Payment Plans), the preview of unsaved terms, a new plan's first charges, the down payment, the close-out, and
the old service's code and its tests. These read many plans at once; they follow when the API's plan list carries a plan's interest to come
(the question below).

**Question for the specification:** the interest to come of each dynamic plan in the API's plan list, so those places can show the API's
totals without a call per plan.

## Tests

- `tests/OpenPmsApiTests/PayPlanProjectionTests.cs` (11) against the fake API (`FakeBillingChargesApi` answers `listProjectedPayPlanCharges`,
  `plan_busy` and the in-doubt conflicts): the charges read and mapped, nth-weekday dates as given; not listed (nothing asked), not
  answering, `404`, no address, a paged answer and every bad charge give the note and no charges; `Combine` and the window's totals;
  `AreTermsSaved`; `plan_busy`, `no_payment_type` and `card_busy` in staff words.
- `tests/BPAYTests/PayPlanProjectionWiringTests.cs` (4, source checks): the window's rows through `GetScheduleCharges`, the preview only
  for unsaved terms, the note, Total Cost, Add Charge and both printouts, the sheet's parameter, `plan_busy` at opening.

## Gallery

G-PAYPLAN-PROJ: the dynamic payment plan window at 100% and 150%, as before (unchanged pictures) and with the note (FitGallery state
`ppproj-unavailable`, `tests/UiRefreshTests/PayPlanProjGallery.cs`, a fictional address). Approved by the owner (2026-12-13, "Approve"; the changed after pictures are rows of
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv)).
