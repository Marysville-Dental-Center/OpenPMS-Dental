# Port note: REPORTS-ALL, what "All" counts in the reports and who sees what

2026-12-27, by the owner's answers of that day ([owner-questions.md](../decisions/owner-questions.md#looks-reports-the-audit-trail-and-prescribing-keys-2026-12-27-third-round)). No schema change, no layout change.
The bugs found with it are in [BUGS-REPORTS](BUGS-REPORTS.md); what the OpenPMS API does for the reports is in [READS-REPORTS](READS-REPORTS.md).

## "All providers" and "All clinics" count everything

"All" was what the list of the window shows. Rows without a provider or a clinic, and those of a provider who is hidden in reports, deleted or not in the database, were in no report that a user could choose. Now:

| | What "All" is |
|---|---|
| Providers | No limit. The query gets an empty list |
| Clinics, a user who is not limited | No limit |
| Clinics, a user who is limited to clinics | Their clinics, hidden ones too, and what has no clinic (`Clinics.GetClinicNumsOfAll`). Without a clinic of their own: only what has none |

- **"Unassigned"** stands where a row has no provider, or one that is not in the database, and no clinic. Hidden and deleted providers and hidden clinics have their names. `ReportsComplex.SetUnassigned` puts the word into the columns of the finished table, so the query
  sorts and groups as before.
- **Providers, 12 reports changed:** Adjustments, Write-offs, Appointments, Broken Appointments, Hidden Payment Splits, Outstanding Insurance Claims, Payment Plans Overcharged, Procedures Overpaid, Incomplete Procedure Notes, Treatment Finder, Insurance Payment Plans Past Due
  and Referral Analysis. Procedures left out only a provider who is not in the database. The others counted everything already.
- **Clinics:** the windows with a list of their own take the user's clinics (`Clinics.GetClinicsOfAll` where the report needs each clinic by name, as Production and Income, Net Production Detail and Monthly Production Goal do). Windows with the clinic box had it: "All" of the box
  has hidden clinics and what has no clinic. For a user who may choose nothing it is what has no clinic.
- **A choice of some** is as before: only those. The rows without a provider can be had with "All" alone.
- **A user without the permission for all providers** still has only their own provider, and is asked for one when they have none.
- Treatment Finder, "All" billing types: a patient whose billing type is hidden or gone is in it too, as in Active Patients.

Tests: `BPROCTests.ReportsOfAllDbTests` opens each window as a user who is not limited, one with two clinics and one without any, with four patients (own clinic, hidden clinic and hidden provider, neither, other clinic and deleted provider), and reads the rows of the report.
`ProjectFileTests.ClinicBoxAllTests` holds the windows to it.

## Net Production Detail

- **One row for a procedure.** On the claims of two insurances it was two rows, each with the whole fee, so the production was too high. Now its fee counts once, with the write-off estimates of all its claims added up (`RpProdInc.GetNetProductionDetailDataSet`), from claim
  snapshots and, for today without them, from the estimates of the first insurance. A row for each claim line that was received stays, as each is a change of its own.
- **Providers:** without "Production and Income - View All Providers" the window offers the user's own provider and those of the same name, as Provider Payroll does. A user without a provider is told so in the Reports menu.

Tests: `ReportBugsDbTests.NetProductionDetail_...`, `ReportsWithProviders_...`.

## Two reports in Insurance Claims

**Outstanding Claims** and **Procs Not Billed** ask for the permission of the same reports in the Reports menu (Outstanding Insurance Claims, Procedures Not Billed to Insurance; `FormReportsMore.IsAuthorizedForReport`). A report that the practice hides from the menu still opens
here for who has its permission.

Test: `ReportsMenuDbTests.InsuranceClaims_...`.
