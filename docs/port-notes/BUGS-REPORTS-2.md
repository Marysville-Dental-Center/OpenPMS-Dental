# Port note: BUGS-REPORTS-2, Lists, Public Health and Arizona Primary Care

Bugs in the report windows, found while the reports were described for the OpenPMS API, each with a test in `tests/BPROCTests/ReportBugs2DbTests.cs` that fails without the fix. Most are in Open
Dental's own code. No schema change.

## Rights

| Where | Asks for now |
|---|---|
| Reports, Eligibility File and Encounter File | The report's permission. They were shown with "[Locked]" and opened all the same |
| Schedule, Print, Print Routing Slips, All for day | The permission of the report Routing Slips |
| The two files, and Export of UDS+ Dental Services | Patient Birthdate View, before anything is written: each holds birth dates |

Report Setup did not list the reports of Arizona Primary Care, so nobody could have given their permission alone. It lists them last, in both tabs, for a practice that uses them (the patient fields that
the reports need exist): `ReportSetupLayout.GetEntries`. Current View in the same group of the print window, and Routing Slip of one appointment, print what the user is looking at and ask for nothing, as
before.

## Dates, providers and amounts

- **Appointments** by the date of the visit took `BETWEEN` the first day and 12:00 AM of the day after the last. Both dates of the report are read with `DbHelper.BetweenDates` now.
- **Raw Population Data** and **Raw Screening Data**: the queries are in `RpPublicHealthRaw`. The first took the date and the provider of any procedure of the patient when a broken appointment had listed
  them, and the race from the column that stopped being filled (`patientrace.Race`). The second doubled a screening when two sites, or two counties, had its name; a screening group stores only the name,
  so the one that was entered first is shown.
- **Dental Sealant Measure** had one row for each last name; it has one for each provider, and the first name is shown where a last name is not enough. A child whose four molars were all sealed on
  January 1 was left out as sealed before the year. The other limits stay: a tooth that is restored or lost counts up to December 31, one that is not developed only within the year.

## Eligibility File and Encounter File

- The visits of the last day count: the range ended at 12:00 AM of that day.
- The copay (the latest) and the amount paid (all) are the patient's parts of payments of the type NOAH. They were looked for among the adjustments, under the number of the payment type, and were always
  0. The copay is in whole dollars, as the file's other amounts.
- The date of eligibility is the effective date of the subscriber of the NOAH plan, not of any of the patient's plans.
- The provider's licence is the one for the clinic of the visit, else the default: the rule of the claims.
- Text is written as it is; an apostrophe had a backslash before it. An income without any digit counts as 0; it ended the whole file.

Kept: each visit names one procedure and the diagnosis V72.2, and the amount paid is everything ever paid.

## Custom Aging and aged write-offs

Numbers 105 to 108 of [section 9](../specs/api-ledger.md#9-bugs-found): the credits of plans that are not dynamic on the plan's patient, a write-off once, the first snapshot (`ClaimSnapshots.GetSqlIsFirst`),
and with any balance only the total decides whether an account is listed.
The two reports that age write-offs (Aging of A/R by choice, Insurance Aging) read the first snapshot too; the stored balances never read one.

## A payment plan that is gone

`payplanlink` can name a plan whose `payplan` row no longer exists (damaged data). Such a plan charges nothing, and takes nothing off an account ([number 96g](../specs/api-ledger.md#9-bugs-found)).

- **Patient Portion Uncollected** counted the procedure as on a payment plan. Its links are joined with `payplan` now. It looks up the payments of an adjustment by `paysplit.AdjNum>0`, which lets the server
  use the index; so do the queries of `PayPlanProductionEntry` and `RpDPPOvercharged`, without naming the index.
- **Database Maintenance has a check for it, `PayPlanLinkWithInvalidPayPlanNum`** (new). It is needed where the link alone is read: such a procedure or adjustment can't be deleted (`Procedures.ValidateDelete`,
  Edit Adjustment), isn't offered for another plan (`FormProcSelect`, `FormAdjustmentPicker`), is hidden where only charges without a plan are asked for, and Undo of finance, billing and late charges passes
  such an adjustment over. Those places are as they were; after the Fix they work again.

The rule of the check, for the program and for the maintenance operation of the API of the same name:

| | |
|---|---|
| Finds | every `payplanlink` row of `LinkType` Adjustment or Procedure, for whose `PayPlanNum` there is no `payplan` row (0 too) |
| Check | the number of them; nothing is changed |
| Fix | deletes these rows. One `dbmlog` row for each: `FKeyType` PayPlan, `FKey` the number of the plan that is gone, `ActionType` Delete, `MethodName` the check's name, `LogText` "Deleted payplanlink 12 of Procedure 345: payment plan 67 no longer exists." (or "of Adjustment 345") |
| Afterwards | no aging: no balance changes. A second Fix finds nothing |

Tests: `PatPortionUncollectedDbTests.PayPlan_APlanThatIsGoneDoesNotCount`, `LedgerMaintenanceDbTests.LinksOfAPlanThatIsGone_AreDeleted_AndTheirProcedureCanBe`.

## Native Hawaiian or Other Pacific Islander

Edit Patient stores the code 2076-8. `PatientRaces.GetPatientRaceOldFromPatientRaces` made "Aboriginal" of it, which none of its users knows, and the right name only of the finer codes. It gives
`HawaiiOrPacIsland` for both now. That corrects the Eligibility File (P), HL7 (`FieldConstructor`, `EcwDFT`, `EhrORU`: "Other Race" before) and the race on exam sheets. The DrCeph bridge has no such
choice and matches the name with the practice's own list, as before.
