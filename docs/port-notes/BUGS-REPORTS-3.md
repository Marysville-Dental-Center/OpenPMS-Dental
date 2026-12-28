# Port note: BUGS-REPORTS-3, write-offs, payment plans, the ledger and lists

2026-12-27. Bugs of Open Dental's own reports, found while the reports were compared with the OpenPMS API, which answers the same way. No schema change, no layout change.

| Bug | What changed | Files | Test |
|---|---|---|---|
| 1 Write-offs by claim date: an estimate of exactly midnight after the last day counted too; the estimates of a day were one row for each second; the changes were grouped by the date of service but showed one date of payment | From the first day to the end of the last one. A row for each day, provider, clinic and patient; the change is of the day of its payment | `RpWriteoffSheet` | `Writeoffs_ByClaimDate_...` |
| 2 Write-offs and PPO Write-offs by claim date: a claim line with two snapshots counted twice | Only the first snapshot of a line counts, for the estimate and for its change (`ClaimSnapshots.GetSqlIsFirst`) | `RpWriteoffSheet`, `RpPPOwriteoff` | `Writeoffs_..._OfTwoSnapshotsOfAClaimLine_TheFirstCounts` |
| 3 A row that stands for several values showed any one of them | Named, each once: the carriers of a row in Write-offs; the providers in PPO Write-offs and Payment Plans; the procedure codes in Claims Not Sent, one for each procedure. One, by a rule: the date in PPO Write-offs is the first of the period; the clinic in Payment Plans is that of the plan's first charge (by date, then by number) that the chosen clinics and providers allow, or of its first procedure or adjustment before there are charges. Unfinalized Insurance Payments says of how many patients the one shown is | `RpWriteoffSheet`, `RpPPOwriteoff`, `RpPayPlan`, `RpClaimNotSent`, `FormRpUnfinalizedInsPay` | `Writeoffs_ARowOfTwoCarriers_...`, `PpoWriteoffs_AClaimOfTwoProviders...`, `PaymentPlans_...`, `ClaimsNotSent_...`, `UnfinalizedInsurancePayments_...` |
| 4 PPO Write-offs, individual claims: a claim line without a provider was left out; by carrier it counted | It is in both | `RpPPOwriteoff` | `PpoWriteoffs_AClaimLineWithoutAProvider_IsInBothViews` |
| 5 PPO Write-offs by carrier: "Carrier like" stood twice in the heading | Once | `FormRpPPOwriteoffs` | `PpoWriteoffs_ByCarrier_...` |
| 6 Insurance Payment Plans Past Due: payments of capitation claims were left out, so a paid plan was past due | They count, as in Payment Plans | `FormRpInsPayPlansPastDue` | `InsurancePaymentPlansPastDue_...` |
| 7 Payment Plans, family balance: the total of a clinic did not take the insurance estimates off, its rows did | The total is the sum of the rows | `RpPayPlan` | `PaymentPlans_TheClinicsTotal...` |
| 8 Adjustments: a comma before the middle initial | A space | `RpAdjSheet` | `Adjustments_...` |
| 9 Active Patients, "All" billing types: patients of a hidden billing type were left out | "All" is no limit | `RpActivePatients` | `ActivePatients_...` |
| 10 Balance Sheet: a retained earnings account without an entry of its own was left out, and with it the result of all earlier years, so the sheet did not balance | It is there | `Accounts.GetAccountTotalByType` | `BalanceSheet_...` |
| 11 General Ledger: the opening balance had the date December 31 of the year before, though it counts everything up to the first day; two accounts of the same name were one group | The day before the first day; the second account of a name is "Checking (2)" | `Accounts.GetGeneralLedger` | `GeneralLedger_...` |
| 12 New Patients: a patient with two "referred from" of the same order came twice | Once, with the one that was entered first | `RpNewPatients` | `NewPatients_...` |
| 13 Birthdays and the birthday labels: whoever was born on February 29 was in no list in a year without that day | On February 28 then | `RpBirthday.GetSqlHasBirthday`, `FormRpLaserLabels` | `Birthdays_...` |

The tests are in `tests/BPROCTests`, `MoneyReportsDbTests` and `ListReportsDbTests`.

**What can differ for an office:** Write-offs by claim date has fewer rows, and an estimate of midnight is in one period only. A clinic's family balance in Payment Plans goes down by the insurance estimates. Active Patients with "All" can get longer. A report
that names several carriers or providers can cut them off where its column ends; with "Wrap Text" on in the report's window they are on several lines.

**Not changed:** what "All providers" means for rows without a provider, in the reports that are not named here.
