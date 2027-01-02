# OS-BILLING: the billing runs move to the OpenPMS API

Package OS-BILLING of [od-service-jobs-api.md](../specs/od-service-jobs-api.md), section 7 ("As specified") and its build plan
(section 9). The owner, 2026-12-12: each billing job moves whole to the API now ("Move each now (Recommended)"); desk card charges stay in
the program and card data never reaches the API; a recurring charge whose outcome is unknown waits for a person ("Wait for a person
(Recommended)"); [owner-questions.md](../decisions/owner-questions.md).

## Across the three repositories

- **Specification** (OpenPMS-Dental-API `40d8829`, `e676d48`, `ec467f3`; `c782875` withdrawn): `runRepeatingCharges`, `listDueRecurringCharges`,
  `runRecurringCharges`, `resolveRecurringChargeInDoubt`, `runFamilyBalancer`, `getBillingChargeRun`, `issueDynamicPayPlanCharges`,
  `setSystemProgramLinkCredentials`, `testSystemProgramLink`, and `cancelWorkflowRun` for a billing run; the jobs `RepeatingCharges`,
  `PayPlanCharges`, `RecurringCharges`, `FamilyBalancer`, `EraPosting` and `EdgeExpressReconcile`, listed as features on `/workflow/jobs`.
- **The API's build plan** (OpenPMS-Dental-API-Service `9b44673`, `docs/billing-charges.md`, section 11 is this package's table). The API's
  own session builds it.
- **The program** (this package): below.

## The client

`tools/api-client/operations.txt` gained the nine operations above (`cancelWorkflowRun` was already there); `spec-pin.txt` moved to
`e676d48`, then `ec467f3` (the row's `CanChargeWhenNoBal`, and a billing run stopped by the permission that started it); the generated client was regenerated (`generate_api_client.py --check` passes).

## What changed

Every run is refused with a message when the API does not list its feature, or the computer has no API address: nothing is sent and the
program does not run it itself (it never did: Open Dental's service ran these jobs). There is no setting and no fallback.

- **The business layer** (`OpenPmsDentalBusiness/Api/Workflow/`): `BillingCharges.cs` (`BillingChargesClient`: each operation, the
  feature check before any request, the messages for 409 `run_in_progress` and `not_open_dynamic`, 403 and an API that does not answer,
  one idempotency key per click; `BillingChargeRuns`: the progress and done texts, the counts, the Family Balancer's new output lines),
  `BillingChargeViews.cs` (the Recurring Charges list's rows, notes, filters, what a Send sends and asks; the Family Balancer's requests and
  checks) and `BillingCredentials.cs` (which card processor credentials the API keeps, what changed since the window opened, send and
  test). No window code: `OpenPmsApiTests` checks them without a window or a database.
- **The program** (`OpenPmsDental/Logic/BillingChargesL.cs`): the wait window and messages around a request, and `BillingRunWatcher`,
  which reads a run every 1.5 seconds on a timer without blocking the window until it ends.
- **Repeating Charges** (`FormRepeatChargesUpdate`): OK asks the API (`runRepeatingCharges`, Run Aging as the box says) and shows its
  progress in a new line above the buttons; the done message has the procedures and claims added and the API's message. The lock and
  date checks, the security log entries and the AvaTax ping moved to the API. Closing the window leaves the run going on in the API.
- **Dynamic payment plans** (`FormPayPlanDynamic`): opening a saved plan asks the API to issue its charges due (`issueDynamicPayPlanCharges`);
  a plan that is not an open dynamic plan is not an error; other failures are shown and the plan opens with the charges it has. Its
  charges to come are the API's schedule since [PAYPLAN-PROJ](PAYPLAN-PROJ.md) (`listProjectedPayPlanCharges`; `409` `plan_busy` worded there).
- **Recurring Charges** (`FormCreditRecurringCharges`): the list comes from `listDueRecurringCharges` (the user's clinics, inactive cards
  too, every page: the program follows the API's `Next` link until it is null, so a long list is never cut short; the window filters as
  before). Bold is as in Open Dental (the owner, 2026-12-12, "As Open Dental: no bold"): the rule for the amounts that differ is ported,
  fed by the row's family balance, payment plan due, repeating amount and `CanChargeWhenNoBal` (`RecurringChargeList.GetBold`), and Load
  ticks and hides the Hide Bold box, so it never shows. A card in doubt is never bold; it is marked apart: its row in the theme's `WarningSubtle` colour, the note "In doubt:
  settle it at Send", and the line beside Send ("1 in doubt (highlighted): ..."). A card whose processor the API cannot use has the note
  "Not set up in the OpenPMS API". The **Note** column (shown when a row has one, at the right end of the list) is readable without
  scrolling: the window is 160 pixels wider on the layout grid (the grid takes the width), at 100% and 150%. The old "Updated=" count
  shows "In doubt=" (the run's counts). The progress lines of Repeating Charges, Recurring Charges and the Family Balancer are blank at
  rest (no designer sample text). The API lets a run be stopped by the permission that started it (`PaymentCreate` here, `SecurityAdmin`
  for the Family Balancer, `RepeatChargeTool` for Repeating Charges) or `WorkflowSetup`; the windows check no permission for Stop or
  closing themselves. **Send** asks once per card in doubt: Yes, it was charged (the processor's transaction number is asked); No, it was not
  (charged now with the others); Cancel (the default), left in doubt. The cards then go to `runRecurringCharges` (saved card numbers only,
  Force Duplicates as the box says); Send becomes **Stop** (`cancelWorkflowRun`) while the run goes on, with its progress in a new line.
  The X-Charge program path check is gone (the API charges, not this computer). Closing the window or the program stops the run.
- **Family Balancer** (`FormFamilyBalancer`): each of the four tools asks `runFamilyBalancer` and shows the API's progress, payments made
  and output lines; its button stops the run; closing the window during a run asks whether to stop it. The Verbose box is hidden (the API
  writes its own output) and the note under the tools says the API runs them, for Security Admin. The business `FamilyBalancer` class
  stays, with its tests.
- **Database Maintenance's Family Balance**: the fixed password `ConversionsDepartment` is removed (security by obscurity; the roadmap's
  "Remove security by obscurity", row 12). Security Admin stays the check, as in the API. The other fixed passwords there (Special
  Character Fix, Redundant Indexes and the replication-unsafe fixes, Insurance Plan Type Change) are listed in the same row, not changed.
- **Card processor setup** (PayConnect, EdgeExpress, X-Charge, Global Payments V2): Save keeps the program's own encrypted copy as before,
  then sends each changed credential to the API (`setSystemProgramLinkCredentials`, a blank one as cleared); unchanged ones are not sent,
  and a value the program cannot read is never sent: when the window's Save emptied such a one, or it can no longer be read, the window
  names it and says that the API keeps its own, until a new one is typed. If the API cannot be reached, Save still saves and says to save again later. Test
  (PayConnect, Global Payments V2) also runs the API's test (`testSystemProgramLink`) and shows its answer. PaySimple's setup is
  OS-VENDOR's.
- **Preferences**: Setup > Account > Recurring and Repeating Charges shows "Runs in the OpenPMS API." beside each run time the API
  runs; Payments' dynamic payment plan run time reads "Pay Plan run time (OpenPMS API)". The Family Balancer's automation window
  (`FrmFamilyBalancerSetup`) is unchanged; the Family Balancer window's note says the automatic run is the API's too.
- **Delete All Transfers** (2027-01-01): an income transfer is a payment without a type, of 0, whose splits add up to 0 (`Payments.IsIncomeTransfer`, `GetPayNumsForTransfers`). Open Dental's code, and version 1.0.0 of the API after it, asked
  for the missing type alone and deleted money. The window asks the API first what it would delete (`PreviewOnly`) and shows both numbers. Without the feature `TransfersChecked` on `/workflow/billingcharges/FamilyBalancer` a run with Delete All
  Transfers is refused, and the automation window does not take the setting. That server passes over `PreviewOnly` and starts the run, so it is never sent there. The client has no type for the
  answer with the numbers, as its answer is the run, so they are read by name.
- **ERA posting**: `OpenPmsApiClearinghouse.RetrieveReports` leaves the `Remittance835` reports to the API once it lists `EraPosting` (the
  API imports, posts and acknowledges them); the other report types are picked up as before.
- **EdgeExpress reconcile**: the vendor job host's `EdgeExpressReconcileJob` is removed; the API's `EdgeExpressReconcile` job settles the
  pay page sessions. `EdgeExpress.CNP.ReconcilePending` stays (the desk payment window still uses it). The vendor job host was not
  retired here: its CareCredit and PaySimple jobs were OS-VENDOR's. CATCHUP-PROG removed the empty host
  ([port note](CATCHUP-PROG.md)).
- **Desk** one-time charges, refunds, voids, saved cards and terminals are unchanged, for every processor.

## Tests

- `tests/OpenPmsApiTests/BillingChargesTests.cs` against `FakeBillingChargesApi` (served by `FakeApiServer.Billing`): refusal without
  the feature (nothing sent), each run started, read, stopped and ended, 409s, a repeated idempotency key, cards in doubt settled, the
  Recurring Charges list's rows and sends, its pages followed to the end (a Next link elsewhere refused), Open Dental's bold rule, the Family Balancer's requests and output, dynamic payment plans, credentials sent only when
  changed and tested by the API, the ERAs left to `EraPosting`, and no EdgeExpress reconcile job in the program.
- Adjusted: `M2RECURTests` (the fail e-mail counts come from the API's run), `VGPTests` (the in-doubt question settles the charge; the
  window no longer retries one), `VendorDirectTests` (the EdgeExpress job check). The repeat charge, payment plan, recurring charge and
  Family Balancer logic tests are kept as they are: the logic still lives in the program, the API's build follows it.

## Gallery

G-OS-BILLING: Recurring Charges (the list with a card in doubt and one not usable, and a run going on), Repeating Charges and the Family
Balancer running, and the two preference pages with the API's notes, at 100% and 150% (`OsBillingGallery`, FitGallery states `osbill-*`). Approved by the owner (2026-12-12, "Approve"; the after pictures, taken at 3e222c5c1, are rows of
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv)).
How-to: [run billing charges through the OpenPMS API](../how-to/run-billing-charges-through-the-openpms-api.md).
