# Port note: BUGS-REPORTS, bugs found while the reports were compared with the OpenPMS API

2026-12-27. Found while the reports of [READS-REPORTS](READS-REPORTS.md) were written down for the OpenPMS API. All are Open Dental's own. No schema change, no layout change.

| Bug | What changed | Files | Test |
|---|---|---|---|
| 1 A search text with an apostrophe ended a report with an error | The typed text goes through `POut.String` in every report window that puts it into its query; % and _ stay wildcards | `FormSearchPatNotes`, `FormRpPatients`, `FormRpReferrals`, `FormRpLaserLabels`, `RpInsAging`, `EhrPatListElements` | `PatientNotes_...`, `RawReports_...`, `InsuranceAging_...`, `PatientLists_...`, `LaserLabels_...` |
| 2 Laser labels for a range of insurance companies: the end was compared with the text of the label control itself, and the carrier's city was added on one side only | From the first name with its address to the last one, both included | `FormRpLaserLabels.GetQueryCarriers` | `LaserLabels_...` |
| 3 Incomplete Procedure Notes, D9986 and D9987: a prompt with a space in its name was not recognised | The same pattern as for all other codes, and as in the Chart | `RpProcNote` | `IncompleteNotes_...` |
| 4 Treatment Presentation Statistics, net: the write-off of a completed capitation procedure was taken off twice | It is out of the gross production already, as in Presented Treatment Production | `RpTreatPlanPresentationStatistics` | `PresentationStatistics_...` |
| 5 Treatment Finder: the family's amounts counted only the patients in the list | Everybody with the subscriber's insurance | `RpTreatmentFinder.GetFamInfo` | `TreatmentFinder_TheFamilysAmounts_...` |
| 6 Presented Treatment Production, "All" users: hidden users and plans without a user were left out | "All" is no limit, as in Treatment Presentation Statistics; plans without a user show as "None" | `RpPresentedTreatmentProduction`, its window | `PresentedTreatmentProduction_AllUsers_...` |
| 7 An end date before the start date: Treatment Finder left the end out, Procedures Not Billed showed an empty list with the dates of year 1 and year 9999 | Both say "End date cannot be before start date." The list stays as it was. Procedures Not Billed asks for a date that is missing; Treatment Finder still takes a missing date as no limit | `FormRpTreatmentFinder`, `FormRpProcNotBilledIns` | `TreatmentFinder_AnEndBeforeTheStart_...`, `ProceduresNotBilled_...` |
| 8 Prescriptions: one whose provider is not in the database was left out | It is shown, with no provider | `RpPrescriptions` | `Prescriptions_...` |
| 9 Procedure Codes, by category: sorted by the number of the category | In the order of the categories in Definitions, as in Production by Procedure | `RpProcCodes` | `ProcedureCodes_ByCategory_...` |
| 10 Procedure Codes: the list of clinics had every clinic for a user who is limited to clinics | The clinics of the user, and "Default" for the fees of no clinic | `FormRpProcCodes` | `ClinicsOfAllTests.ProcedureCodesReport_...` |
| 11 Presented Treatment Production and Treatment Presentation Statistics, a procedure on two treatment plans of the same date: the first had no rule, the second took the same plan for First and Last | First is the plan with the lowest number, Last the one with the highest, in both | `RpPresentedTreatmentProduction`, `RpTreatPlanPresentationStatistics` | `TwoPlansOfOneDate_...` |
| 12 Production and Income, daily and by provider: an adjustment without a provider, and anything but a patient's payment whose provider is not in the database, was left out. The monthly and the annual report counted both | They count, with no name in the daily report and under "No Provider" in the one by provider; "No Provider" can be chosen alone, as in the monthly one | `RpProdInc.GetDailyProdIncDataSet` | `ProductionAndIncome_TheDayIsAsInTheMonth_...` |

The tests are in `tests/BPROCTests/ReportBugsDbTests`, where no other file is named.

What can differ for an office: the family amounts in Treatment Finder grow, so with "Amount remaining over" the list can get shorter; the totals of the two reports of presented treatment go up where there were capitation procedures, hidden
users or plans without a user; the daily Production and Income and the one by provider go up or down by the adjustments without a provider, and are now as the month.
