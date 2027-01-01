# READS-REPORTS: one form for the standard reports

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Before piece RD-8 of [reading through the OpenPMS API](../specs/api-reads.md#154-the-measure) is built: what the program's reports read, what they have in common, and one operation that answers all of them in the place of about 50.
Nothing is switched on by this note, and no code of a report came with it.

**Compared:** the program at `2b3ad74c4` with OpenPMS-Dental-API's specification at `4a54c43`. By reading only: the service's code was not read, and nothing was run or measured. That User Query and report files end is decided ([api-reads.md, 9.1](../specs/api-reads.md#91-user-query-and-report-files-end)) and not repeated here.

FRM is `Forms/FormReportsMore.cs`, FR `Forms Reports/`, RP `OpenPmsDentalBusiness/Reports/`, RC `ReportingComplex/`.

**In short.** The specification has one report (`getAgingReport`, with fewer choices than the window) and the report of the ERAs. The program has 62 in its menu, 3 in accounting and 10 sources of graphs. They look different, and yet each is the same thing: **a few choices, one to four tables with typed columns, a table cut into groups by one column, and sums.** The program's own printing already knows only this form (RC).
So one operation, **`runReport`**, is enough, with a catalogue that says for each report its choices, its tables and their columns. A new report is then an entry in the catalogue, not an operation. The program keeps layout, printing and export.

## The reports after the first three: definitions, and the order

Every report of the menu has its definition in the specification now, or an operation of its own. None is missing.
A definition's columns are held against its window when the window is built; that is done for all of them but the ERAs. "Built" is switched off, as everything here.

| Group | Reports | Definition | What differs from the window | State |
|---|---|---|---|---|
| 1. Production | Production and Income (daily, monthly, annual, by provider; Today, Yesterday, This Month, Last Month, This Year), Provider Payroll (summary, detailed), Net Production Detail, Monthly Production Goal | there | nothing ([group 1](#built-group-1-production-and-income-payroll-net-production)) | built |
| 2. Daily | Adjustments, Procedures, Production by Procedure, Write-offs, Incomplete Procedure Notes, Routing Slips, Unfinalized Insurance Payments, Patient Portion Uncollected, Hidden PaySplits, Procedures Overpaid | there | names ([group 2](#built-group-2-the-daily-reports)) | built |
| | ERAs Automatically Processed | own operation | when built | |
| 3. Monthly | Claims Not Sent, Capitation, Finance Charges, Procedures Not Billed, PPO Write-offs, Payment Plans, Payment Plans Overcharged, Receivables Breakdown, Unearned Income, Insurance Overpaid, Presented Treatment Production, Treatment Presentation Statistics, Insurance Payment Plans Past Due, Insurance Aging, Custom Aging, Insurance Pending Supplementals; in accounting General Ledger, Balance Sheet, Profit and Loss | there | names, and small things ([group 3](#built-group-3-monthly-lists-and-accounting)) | built |
| 3. Lists | Active Patients, Appointments, Birthdays, Broken Appointments, Insurance Plans, New Patients, Prescriptions, Procedure Codes, Referral Analysis, Treatment Finder, Discount Plans | there | names, and small things ([group 3](#built-group-3-monthly-lists-and-accounting)) | built |
| | Referred Procedure Tracking, Laser Labels, Supply Usage | own operations | names, and small things ([group 3](#built-group-3-monthly-lists-and-accounting)) | built |
| | Patients who share an e-mail address | there | the menu entry asks what the report asks | built |
| 4. Public health, raw | Raw Screening Data, Raw Population Data, Dental Sealant Measure, UDS+, Eligibility File, Encounter File; Patient Notes; Patients, Referrals, Recalls and Confirmations - Raw | there | the order, conditions of the raw ones ([group 4](#built-group-4-public-health-and-the-raw-reports)) | built |
| | EHR Patient List, which no menu entry opens | there | the order, what is said ([READS-EHR](READS-EHR.md#part-7-what-the-api-doesnt-have)) | built |
| 5. Graphs | the ten sources of the graphic reports | there | a short period says so ([group 5](#built-group-5-the-graphic-reports)) | built |

**The order** is that of the groups: first what a practice looks at every day, and what the first group has in common helps the next ones.

## Published since

The parts below say what was needed when both were compared. This is what the specification says since (main at `8161ee64`, 2026-12-27), compared with them; where the two differ, this section holds.

**The form is there:** `listReportDefinitions`, `runReport`, `getReportRun`, `listReportRunRows` and `cancelReportRun`, first with three definitions: Payments, Aging of A/R and Outstanding Insurance Claims. Their choices, columns, orders and sums were held against the three windows and agree. The other reports of sections 8 to 12 come as entries in batches, and each is compared when it is written.

| | In the specification | What the program takes from it, or does |
|---|---|---|
| Section 4, a run | `/reportruns/{RunId}`: a text by chance, not a number. A run that nobody asks about for two minutes is ended | asks again while its window is open |
| Section 4, what is kept | 30 minutes after it was last asked for, at most two hours; those not asked for the longest go first when there is too much | `run_gone`: runs the report again |
| Section 4, many at once | `Queued`; `429` `too_many_runs`, never below 12 for one user | a page of graphs may start ten |
| Section 3, sums over several tables | `Totals`, with their kind | adds up nothing itself |
| Section 3, a hidden birth date | `IsMasked` at the column | shows the column as masked |
| Section 5, who may run it | all of the definition's `Permissions`. `Reports` only where the definition names it, and then for one of its `Entries` in the menu | the same rule in the menu |
| Section 5, one window with several entries | an entry's `Only` says what may be chosen with it alone | below |
| Section 5, the Audit Trail | `IsLogged`: one line for the opening. Within an hour of it the same user's next runs of the report write none, whatever is chosen; a report with conditions of the user's own choice has a line for each run | writes no line itself for a report by the form |
| Kinds, choices and cuts that are new | a client must accept what it does not know | leaves such an option out |

**The first twelve reports as entries:** Incomplete Procedure Notes, Patient Portion Uncollected, Patient Notes, Prescriptions, Presented Treatment Production, Treatment Presentation Statistics, Procedures Overpaid, Procedure Codes, Procedures, Procedures Not Billed to Insurance, Production by Procedure and Treatment Finder.
Held against the code of the windows; not run against the service. What was settled with them ([BUGS-REPORTS](BUGS-REPORTS.md) has the program's part):

| Report | Rule |
|---|---|
| Patient Notes, Prescriptions, Procedures, Production by Procedure | % and _ in `Text` stand for any text and any character, as in the program |
| Presented Treatment Production, Treatment Presentation Statistics | two plans of the same date: First is the lowest `TreatPlanNum`, Last the highest. The program does the same now |
| Prescriptions | one whose provider is not in the database is shown, `ProvNum` null. The program shows it too now |
| Procedure Codes, by category | in the order of Definitions (`CategoryOrder`), as Production by Procedure. The program too now |
| Procedure Codes, `FeeClinicNum` | a clinic that is not the user's is 403 `clinic_restricted`; 0, the fees of no clinic, is open to all. The window offers just these |
| Procedures Not Billed to Insurance | no Canadian lab codes in a Canadian practice. The service goes by the preference `LanguageAndRegion`, the program by the region of Windows, and warns at the start when the two differ |
| Treatment Finder, "Amount remaining over" | the maximum less what is used; what is pending is not taken off. So Open Dental's manual describes it |

**Nine more, on appointments and public health:** Appointments, Broken Appointments, Dental Sealant Measure, Eligibility File, Encounter File, Raw Population Data, Raw Screening Data, Routing Slips and UDS+. Held against the code of the windows in the same way.

For the build of the windows:

- **Raw Screening Data** leaves out the six columns about teeth (`HasCaries` to `MissingAllTeeth`) in a medical clinic. The service always sends them, so the window leaves them out.
- **Incomplete Procedure Notes and Patient Portion Uncollected** show the patient's name without the middle initial today; the service's name has it.
- **Patient Notes, Patients - Raw and Referrals - Raw** open in the query window, with their SQL in it. Patient Notes needs a list of its own then, for the raw ones see section 10.

**The entries of Production and Income,** as the window has them (FRM `OpenReportHelper`, FR `FormRpProdInc`). Five of them run at once and close; only More Options lets the user choose:

| Entry | `View` | Days |
|---|---|---|
| `ODToday` | daily | today |
| `ODYesterday` | daily | the day before; **on a Monday the Friday before** |
| `ODThisMonth` | monthly | the whole month, to its last day |
| `ODLastMonth` | monthly | the whole month before |
| `ODThisYear` | annual | January 1 to December 31 |

The defaults of the window that go with them:

- **Providers:** all; for a user without `ReportProdIncAllProviders` their own and those of the same name, without those that are hidden in reports.
- **Clinics are no fixed choice:** the clinic that the program is on, or "All" when it is on none. So with such an entry alone one clinic of the user's is allowed as well as all of them.
- **From preferences:** write-offs by (`ReportsPPOwriteoffDefaultToProcDate`), the clinic of each row (`ReportPandIhasClinicInfo`, daily only) and the breakdown by clinic (`ReportPandIhasClinicBreakdown`; daily only together with the clinic of each row).
- **Unearned money** is included.

**The lines of the Audit Trail.** Today each report that is opened from the menu writes one, when its window closes; a report that is opened from another window writes none (Outstanding Insurance Claims and Procedures Not Billed from Insurance Claims, Unfinalized Payments in the menu bar). The raw ones write a line of `UserQuery` with each run, also from the recall and confirmation lists, but without a word of what was asked. For the graphs none is written. A work list is read again with each filter and each Refresh, so one line for each run would be many in place of one.
Referred Procedure Tracking and ERAs Automatically Processed have an operation of their own: their first question says that the window was opened (`Opened`), and the API enters one line, when it has the feature `OpenedReports`
(`ReportOpenings`). Without it the program writes its line, and without a database there is none.

## Built: the common part

Switched off, as every read: `ApiArea.Reports` is not in `ApiRouting.AreasReadInThisBuild`. Which reports are read this way when it is on stands in `ReportRuns.ReportsInThisBuild`; each comes with its window.

| | |
|---|---|
| `Api/ReportsArea/ReportRuns.cs` | the run of section 4: asks, waits, fetches the pages, ends the run on Cancel |
| `Api/ReportsArea/ReportAnswer.cs` | the answer as typed tables, checked when it is read |
| `OpenPmsDental/Logic/ReportRunL.cs` | the progress window with Cancel, what is said when it fails, and the line of the Audit Trail |
| `QueryObject`, `ReportComplex.AddQuery` | a page filled from a table of the answer: `AddColumn` with a key, or with the words that the program writes for a row |

What the note left open, and how it was settled:

- **Not by `ApiScreen`.** That one keeps a screen new and needs `Openpms-As-Of`, which a run has not. A report's own way is `ReportRuns`; the session, the errors and the progress window are the common ones.
- **The wait is short:** each question holds two seconds at most, so that the first answer brings the number of the run and Cancel can end it. Cancel sends `cancelReportRun` in the background; when that fails the service ends the run by itself after two minutes.
- **`run_gone`, also between two pages, and a run that another window cancelled:** a new run with all its rows from there, three runs at most. Rows of two runs are never put together.
- **`too_many_runs`:** waits as long as `Retry-After` says (1 to 30 seconds) and asks again until the user cancels.
- **An answer that does not hold together is not shown:** a row or a value that does not fit its columns, fewer rows than counted, groups that are not those of the rows, a sum that is missing. What it says quotes no value.
- **Nothing is added up.** The sum under a column, of a group and over several tables is the answer's, also in the exported file. A column of numbers without a sum is an error.
- **`AsOf`** stands in the title bar of the page, with a note when a copy of the database was read. Paper and file are as before.
- **The titles stay the window's**, from what was chosen, in its order and words. They say what is asked, so they agree with `Used`.
- **The Audit Trail:** the program writes no line for a report by the form. So there is none when a window was only opened, and there is one when Outstanding Insurance Claims is opened from Insurance Claims, where the program wrote none.

**Birth dates** (owner, 2026-12-28): Birthdays, Appointments, Outstanding Insurance Claims (also on the screen), Capitation Utilization, Patient Notes, Raw Population Data and Raw Screening Data keep them for everyone who may run them; no mask is built there. A column that the service marks `IsMasked` is shown as
masked all the same. The raw reports with fields to choose keep [their rule](../specs/private-fields-on-screens.md#3a-fields-that-staff-choose).

**Rows that point at something gone** (a patient, a plan, a procedure code, a clinic or an adjustment type that is no longer in the database): the row stays in the report with its money, without the name, and goes by its own clinic. The program left such rows out;
that was a bug, corrected in its own queries too, so both ways agree. The exceptions are Capitation Utilization and PPO Write-offs, which are made by plan: a claim whose plan is gone is not in them. A report for one carrier leaves
out what has no carrier, and Finance Charges for chosen providers or billing types what has no patient. Appointments that were broken, and the lists without amounts, still leave out a row whose patient is gone.
Incomplete Procedure Notes keeps a procedure whose code is gone, though it has no amount, as its note is still missing: `ProcCode` and `Descript` are blank texts then, and null only for a row of several procedures.
Aging of A/R, Insurance Aging and Unearned Income (Net Unearned, Unearned Allocation) have no line for a balance without a patient; a patient whose clinic is gone is in both agings, with all clinics.
New Claims of Procedures Not Billed makes none for a procedure whose patient is gone, and says so.
Production and Income and Monthly Production Goal have a table "Unassigned" for each clinic that is gone (`ReportsComplex.AddClinicsGone`); the title of such a table is the same from an answer (`ReportAnswerL.GetClinicNames`).
Tests: `ReportGoneRowsDbTests`.

**Sums that end in half a cent** (old amounts can have half cents): the database adds binary numbers, so such a sum could come just below the half and be a cent less than the service's, which adds decimals. The production reports take that away before they
add (`ReportsComplex.RoundSums`). **Net Production Detail** has its column of clinics only in a practice with clinics, as the answer has.

**Tests:** `OpenPmsApiTests/ReportRunsTests.cs`, against the stand-in; `tests/Shared/ReportStandIn.cs` makes an answer from rows, `tests/Shared/ReportPages.cs` gives what a page prints and exports.

## Built: the first three reports

Payments, Aging of A/R and Outstanding Insurance Claims, each with the same window. For each a test prints the page and writes the file twice over the same rows, from the database and from the answer, and compares them (`BPROCTests/ReportsByApiDbTests.cs`).

**The same but for this:**

- A name without a middle initial has no blank after it, in the file too.
- Aging of A/R: Generate Query is not there, as the window has no query then; and leaving out income transfers is not refused for an old database server, which is the service's to know.
- Outstanding Insurance Claims:
  - The service leaves out what a tracking status hides (`IncludeSuppressed`), and filters by user, status and error.
  - **After a save** (Edit Claim, assign, zero out) only the claims of its patients are read again, up to 50 patients: a row keeps its place, one that is received goes. When a filter was changed since the list was read, all of it is read again. The total is that of the list.
  - When a run is cancelled or fails, the list stays as it was. It was emptied.
  - The Delivery field, the claim that a double-click opens and the claims' trackings for Assign are read as before; they move with the claims.

**Birth dates in Outstanding Insurance Claims** are whole on the screen, on paper and in the file for whoever may run the report (owner, 2026-12-28). `FormRpOutstandingIns.GetBirthdateText` shows a mask only where the answer didn't tell the date.

**Fixed on the way, in the old way of reading too:** Payments with online payments in a table of their own sorted them by number, so that a type of payment could stand in it several times, each with a part of its sum; Outstanding Insurance Claims with no last day showed no claim; and there a date that is missing, such as that of a tracking status, was 1/1/0001 and is blank.

## Built: group 1, Production and Income, payroll, net production

Production and Income with its entries in the menu, Provider Payroll, Net Production Detail and Monthly Production Goal, in the four windows they have. `ReportAnswerL` has what several windows do in the same way: the names of
the clinics and providers, and a column or a sum from the database or from the answer. An entry of the menu that opens a report of another name is named in `ReportRuns`.

- **What is asked.** "All" sends no list, so the service takes everybody the user may see. Today, Yesterday, This Month, Last Month and This Year send the view, the days and one clinic or none, and nothing else.
- **A clash of schedules** in Monthly Production Goal comes with the answer and is told in the same words.
- **What differs from today:** nothing is left. Daily had its clinics in the order of their numbers as text, 10 before 2. That was an error: both ways have them in the order of the numbers now, what has no clinic first.

**Tests:** `ReportsByApiProdIncDbTests`, through the windows, for an administrator, for a user with their own provider only and for one limited to clinics: the page and the exported file are the same both ways. The answers are made
from the program's own queries, so they prove what the windows ask and print, not what the service adds up.

## Built: group 2, the daily reports

Adjustments, Procedures, Production by Procedure, Write-offs, Incomplete Procedure Notes, Routing Slips, Unfinalized Insurance Payments, Patient Portion Uncollected, Hidden PaySplits and Procedures Overpaid, all switched off.
Those that show a list in their window make the same table from the answer that their query gives, so the list, its page and its file are made as before. When the user cancels, or the report fails, the list stays as it was.

What the user would see differently:

| Report | Today | Through the API |
|---|---|---|
| Incomplete Procedure Notes, Patient Portion Uncollected | the name without the middle initial | with it, as in the other reports |
| All with a name | a name without a middle initial has a blank after it in the file | no blank |
| All with a name, among equal rows | in the order in which the database gives them | by last name, then first name |
| Routing Slips, Unfinalized Insurance Payments, opened from another window | no line in the Audit Trail | a line, as from the menu |
| All | a line in the Audit Trail each time the window is opened from the menu | one within an hour for the same user and report |

The tests print each report, and make its file, both ways over the same rows, for an administrator, for a user who sees their own provider only and for one who is limited to clinics (`ReportsByApiDailyDbTests`; for group 1 `ReportsByApiProdIncDbTests`).
The API's answers are made there from the program's own queries: this proves what the windows ask and what they make of the answer, not what the service adds up. That is for the trial.

## Built: group 3, monthly, lists and accounting

The other reports of the menu, in the windows they have, all switched off. The work lists among them (Claims Not Sent, Procedures Not Billed, Unearned Income, Insurance Aging and others) make the table of their list from the answer, so
the list, its page and its file are made as before. Referred Procedure Tracking, Supply Usage and Laser Labels read their own operations (`ReportLists`).

What the user would see differently:

| Report | Today | Through the API |
|---|---|---|
| All with a name | as in [group 2](#built-group-2-the-daily-reports) | as there |
| Broken Appointments | the name without the middle initial | with it |
| Referral Analysis, equal numbers | in the order in which the database gives them | by name |
| Patients who share an e-mail address | a hidden birth date can be shown with View | it stays hidden |

Procedures Not Billed: the list is read once, but New Claims still reads each procedure as it makes the claim. That moves with the claims.

**Tests:** `ReportsByApiMonthlyDbTests` and `ReportsByApiListsDbTests`, in the same way and with the same limit as in group 2.

## Built: group 4, public health and the raw reports

Raw Screening Data, Raw Population Data, Dental Sealant Measure, UDS+, the Eligibility and the Encounter File, Patient Notes, and Patients, Referrals, Recalls and Confirmations - Raw, all switched off.

- **The raw ones** open in the query windows as before, readable or raw, with print, export and copy. There is no query, so its box and its buttons are not there, and no line of `UserQuery` is written: the service writes the report's.
- **Patients - Raw and Referrals - Raw** send the fields and the conditions that were chosen (`RawReportWhere`). The box that showed the query shows the columns and the conditions.
- **Recalls and Confirmations - Raw** ask for 1,000 rows of the list at a time.
- **The two files** ask once for the whole file; the program asked several times for each patient.

What the user would see differently:

| Report | Today | Through the API |
|---|---|---|
| All that open in a query window | in the order in which the database gives them | by last name, then first name |
| Patients - Raw, Referrals - Raw | any comparison with any field | a number or a date has no LIKE but for a date as a whole, and what is chosen from a list has only = and <>: the user is told to choose another comparison |
| Referrals - Raw | a social security number for everyone | masked for a user who may not edit referrals |
| Eligibility and Encounter File | the codes that the program pays for are in the code | a setting of the server |

**Fixed on the way, in the old way of reading too:** in the query windows a patient without insurance had the relationship "Self" in the readable form; it is empty.

**Tests:** `ReportsByApiRawDbTests`: what the query windows show, readable and raw, both ways, for every field and every kind of condition; the pages of Dental Sealant Measure and UDS+; and the two files, letter by letter.

## Built: group 5, the graphic reports

The ten sources of the graphs, switched off. The caches of the graphs (`DashboardCacheWithQuery`, `DashboardCacheAR`) take their rows from the answer (`DashboardCacheReport`); grouping and drawing are untouched.

- **What is asked:** the days, or everything when a graph is edited, as today; the provider when the user sees only their own. The clinics are the user's.
- **When a report fails,** the graph says why above it, and shows what was read before. When nothing was, the reason stands alone in the cell, under the graph's title. The other graphs are not touched.
- **A/R:** a month before the practice's first entry is not in the answer and is shown as 0, as it is now. Opening the graph writes nothing any more. "Refresh A/R" in Setup still empties `dashboardar` in the database; that is a save, and moves with them.
- **The tabs of the window** and what stands in each cell come with one call, `getDashboardGroup`, with the setup lists' switch (`ApiSetupWholeLists.GetDashboardGroup`; `SetupReadsTests`).

**Tests:** `ReportsByApiGraphsDbTests`: the points of each of the ten are the same both ways, with and without a period, for the three users.

## What the reports' windows still ask the database

Beside the saves, which move with their areas:

| Window | Question | Moves with |
|---|---|---|
| Outstanding Insurance Claims, Claims Not Sent, Insurance Pending Supplementals, Procedures Not Billed, Procedures, Incomplete Procedure Notes | the patient of a row, to go to the Account or Chart | the plain read of a patient (`getPatient`), the same for all windows that go to a patient |
| Unfinalized Insurance Payments | Create Check reads the claim's payments once more, and stores the check itself while the claims are saved in the database | the claims |
| Treatment Finder | the letters, filled from the patient's data | the forms |
| Routing Slips | the slips themselves | the forms |
| User Query and report files | their own SQL | nothing: they end ([api-reads.md, 9.1](../specs/api-reads.md)). Once the reports are read through the API nothing opens them (`FormUserQuery.AreQueriesOffered`): not in the menu are User Query, User Query Favorites, Custom Reports and Query Monitor, not in the Reports window its button, not in the patient list for mailings the box User Query. Their code goes with the program's direct way |

The name of the patient chosen in Procedures Overpaid, Payment Plans Overcharged and Laser Labels comes through `NamesOfPatients`. Outstanding Insurance Claims no longer reads who works on which claim beside its report.

**Beside the reports, not built yet.** None needs an operation of its own:

| Part | What it reads | What it waits for |
|---|---|---|
| Patient Dashboard | the patient's texts, picture, insurance, appointments and tooth chart, each with questions of its own | one read of a dashboard for a patient. The two insurance boxes take their coverages from the same answer, not each by itself |
| Dictation, where a dictation is stored | the patient's name, who speaks, today's visit and its group notes, and which of them the user may change | `listProcedureGroupNotes`, with a filter for the day and, for each note, whether the user may change it; the patient and the day's visits by the plain reads of their tables |

**Manage module, messages and lights** (`SigMessages`: the messages since a day, the lit buttons, and the messages that a signal names) are read, switched off, by the plain list `listSigMessages`. When it does not answer, what is shown
stays. Tests: `SetupReadsTests`. Where an employee stands with the time clock is in [READS-ACCT](READS-ACCT.md).

**One insurance payment** (`ClaimPayments.GetOne`) and **how claims were sent** (`OpenPmsApiClaimDelivery.GetHistoryForClaims`) are read, switched off with the claims, by the plain reads `getClaimPayment` and `listEtrans`. A payment that is
gone is nothing, as from the database; anything else without an answer is an error, and never a shorter list, as staff are told by it whether a claim may already be with the payer. Unfinalized Insurance Payments says why it cannot read a row,
and does nothing then; Outstanding Insurance Claims lists the claims all the same, with "Unknown" for how they were sent. Tests: `SetupReadsTests`.

**New Claims in Procedures Not Billed** reads nothing when the report and the claims are the API's: the report's answer says of each procedure its clinic, place of service, diagnoses, coverages and the claims made, and `ProcsNotBilledGroups`
puts together from it, by the rules of the window, what goes on one claim. Each group is one `createClaimsFromProcedures` (`Source` `ProcNotBilled`), and the list is read once afterwards. Differences:

| # | Today | Through the API | Verdict |
|---|---|---|---|
| NC1 | Each procedure and its claims are read again at the click | What the list shows counts. What somebody else billed meanwhile is refused by the service, with the reason | accepted: nothing is billed twice either way |
| NC2 | Every group was made by the claims that the last group had, so one with its primary claim did not get its secondary one | By its own | BUG, corrected in both ways (`ReportBugsDbTests`) |
| NC3 | The first error of the list's last patient stood without a name | Each patient's first error has the name | BUG, corrected in both ways |

Tests: `ProcsNotBilledGroupsTests`, `ProcsNotBilledWindowTests`.

**Insurance Payment (EOB), Attach** asked four questions for each claim. With the payment read through the API it is one `attachClaimsToClaimPayment` for all that are selected, one read of the payment and one `setClaimPaymentRowOrder`, and a
refusal is shown with its reason, where the window said that a claim had no valid received payments. A stored payment's note goes to the API as it was typed: the service takes card numbers out and knows which numbers are the payment's own.
Tests: `ClaimsEditApiTests`. Edit Insurance Payment, Enter Estimates for PreAuth, Claims to Send and the choice of an ERA's claim ask nothing else of their own.

**Service Date View window** (`FormRpServiceDateView`, beside the Account module) is read, switched off with the account's area, by `getAccountModule` without its entries and with the part `ServiceDateView`: the family and the rows in one
call, in the background, since the window follows the module's patient. The call is marked as a reread, as the module has opened the account: no second line in the Audit Trail. What changes is drawn by itself; other columns or details need
no call. Print and Save PDF wait until the rows are there. Tests: `ServiceDateViewWindowTests`; the rows themselves in `AccountModulePartsTests`.

**Dictation, the practice's own terms** (`SpeechPrompt.ReadTerms`: the abbreviations of the codes completed most often) are read, switched off, by `getSpeechTranscriber` with `PracticeTerms=true`: once for each sign-in, and only where
`/speech/transcriber` lists the feature `PracticeTerms`. Elsewhere, or when it does not answer, the prompt has no terms, and the database is not asked. Tests: `DictationRulesTests`, `DictationHostTests`.

# Part 1. What all of them have in common

## 1. What a report is today

1. **A window with choices.** The same ones come again and again: from and to, clinics and providers (each in about 30 of some 55 windows), a way to group, a text for carrier, code or description, billing types, users or kinds of adjustment. Beside these most have a few ticks of their own.
2. **One to ten statements**, in RP. Most are sent to the report server when the practice has one. A few are not (R9).
3. **Work in memory** in many of them: names for numbers, sums by day or provider, rows of several statements put together by date.
4. **Tables.** FR hands them to RC `ReportComplex.AddQuery` with a title and, for each column, a heading, a width and a kind: text, date, number, whole number, yes or no, age. 43 windows work so, some of them only to print what their grid shows; the others fill a grid, or write a file or slips.
5. **Groups.** One column by whose value the table is cut: payment type, clinic, date. The rows must come in its order.
6. **Sums** under each column of kind number, for each group and for the table, and sums over several tables ("Total All Payments"). They are the sum of the values as they were read, not of the rounded ones that are printed.
7. **Print, preview, export** as text or for Excel, from the tables in memory. Nothing is read again.

## 2. The question: `runReport`

`POST /reports/{Report}/Run`, marked as a read (`x-reads-only`). It is a POST because of the length of lists and because a carrier's or a patient's name does not belong into an address.

`Report` is the name that the menu's table has (`displayreport.InternalName`), without `OD`: `AgingAR`, `Payments`, `ProcsNotBilled`. Where one name opens a window with several reports (Production and Income: daily, monthly, annual, by provider), the choice `View` says which.

**The body:**

| Field | |
|---|---|
| `DateFrom`, `DateTo`, `AsOf` | days of the practice; both ends count whole. A report says which it takes; another is 400 |
| `ClinicNums` | 0 for "no clinic". Left out: "All" (section 5) |
| `ProvNums` | left out: all |
| `Text` | the carrier, code or description that is typed; "contains", as today |
| `Options` | the report's own choices, by name: `{"Age90":true,"WriteoffBy":"ProcDate","BillingTypes":[3,7]}`. The catalogue lists names, kinds and values. An unknown one is 400, never left aside: a report without its filter looks right and is wrong |
| `Wait` | how many seconds the caller waits for the answer, 0 to 25; left out 10 |

**Why not a typed schema for each report:** 65 schemas, a new client with every new tick, and the program would turn each back into the same table. What a schema gives, the catalogue gives: the service checks against it, and the program's tests do too.

## 3. The answer

```json
{
  "RunNum": 412, "State": "Succeeded", "AsOf": "2027-01-04T09:12:00-08:00",
  "Used": { "DateFrom": "2026-12-01", "DateTo": "2026-12-31", "ClinicNums": [0, 2, 5], "IsAllClinics": true },
  "Tables": [ {
    "Key": "PatientPayments",
    "Columns": [ { "Key": "Date", "Kind": "Date" }, { "Key": "PatNum", "Kind": "Patient" }, { "Key": "Patient", "Kind": "Text" },
      { "Key": "ProvNum", "Kind": "Provider" }, { "Key": "Amount", "Kind": "Money", "IsSum": true } ],
    "Rows": [ ["2026-12-01", 912, "Sampleton, Alex", 3, 120.00], ["2026-12-01", 914, "Exampleson, Sam", 3, 35.50] ],
    "Count": 2, "Sums": { "Amount": 155.50 },
    "GroupBy": "PayType", "Groups": [ { "Value": 71, "Count": 2, "Sums": { "Amount": 155.50 } } ],
    "RowsNext": null } ],
  "Notes": [ "ProceduresWithoutProvider" ]
}
```

**Columns** come with each answer, since they depend on the choices (with clinics off there is no clinic). `Kind`: `Text`, `Date`, `DateTime`, `Time`, `Money`, `Number`, `Count`, `Percent`, `YesNo`, `Age`, and one for each kind of number that points to something: `Patient`, `Provider`, `Clinic`, `Definition`, `Code`, `Carrier`, `User`, `Claim`, `Procedure`, `Appointment`, `PayPlan`, `ClaimPayment`.

**Rows are lists of values** in the columns' order, not objects: a report of 20,000 rows with 12 columns would repeat each name 20,000 times. An empty value is null, never `0001-01-01`, 0 or "".

**Facts, not words,** as in every answer. A number that stands in a list in memory (provider, clinic, code, definition) is that number, and the program writes its word. Names of patients, guarantors, carriers and referrals come as text beside their number: they are not in memory. With "show patient numbers in reports" the program puts the number before the name, from the column that is there anyway. A state is its code. Headings, "Unassigned", "Undefined", a day's name, the formula under a sum are the program's.

**Every row says what it is about.** A dozen windows open a patient, a claim or a payment from a row; in the others staff read the name and search. With `PatNum` and the record's own number in each row, every report can do it.

**Sums** are the service's, over all rows, whatever is sent of them, and by the rule of today: values are added as they are stored and rounded once, at the end. The program adds up only what is a sum of sums. Nobody else computes a figure of a report. Where rows are printed with two decimals, their sum by hand can differ by a cent from the sum shown; that is so today.

**Order.** The catalogue says it for each report, ending with a key, so that two runs over the same data are the same to the row. Today a few reports have no order at all, and most have none among equal dates (R6). Rows of one group stand together. A reader's own order (a click on a heading) is the program's, over all rows.

**How many.** At most 5,000 rows of a table in one answer, all tables together at most 20,000 values. `RowsNext` brings the rest: `GET /reports/runs/{RunNum}/Rows` with `Table` and `After`. The program fetches them all before it prints; a preview shows the first ones at once. A report has no upper limit, but a run of more than 200,000 rows fails as `too_large` with the count: that is an export, not something that is read.

**One moment.** All rows and sums of an answer are made from the same reading, so they always agree with each other. With portions (section 4) a change can fall between two of them; it can then be in the one and not in the other, but never make a sum that is not that of the rows.

## 4. Long reports: a run

Every report is a run, and most are done before anybody sees that:

- Finished within `Wait`: the answer is there with the first call.
- Else `State` is `Running` with `Done` and `Total` (portions), or `Queued` when all connections for reports are busy, with how many are before it. `GET /reports/runs/{RunNum}` with `Wait` asks again; `POST /reports/runs/{RunNum}/Cancel` ends it, in the database too.
- The states are those of the other runs (`WorkflowRunState`): at the end `Succeeded`, `Cancelled` or `Failed`, this with a `Code`: `timed_out` (with the proposal to take a shorter period), `too_large`, `report_failed`. A reason never quotes the database.

**What is kept.** The result stays 30 minutes at the service for its caller alone, for the other pages, a second print and an export. It is not written into the database. After that, or when the service was started again, 404 `run_gone`; the program runs the report again without asking. The same user's same question while a run goes on joins it.

**Portions** ([5.4 of api-reads.md](../specs/api-reads.md#54-one-long-read-must-not-stop-the-office)). The catalogue says how a report is cut:

| Cut by | For | |
|---|---|---|
| `Family` | aging, insurance aging, custom aging, unearned income, payment plans, overpaid, uncollected | a range of guarantors; never within a family |
| `Day` | production and income, payments, procedures, write-offs, adjustments, appointments | a range of days; a sum by month is added up afterwards |
| `None` | lists from setup, small tables | one statement, with the time limit |

Where the practice has a copy of the database, all reports read there; the service's setting. The answer says so (`Used.IsCopy`) with the copy's delay, as a payment of a minute ago may be missing.

## 5. Who sees what

Three rules, those of today's windows. The service checks them for each run:

- **The report:** `Reports` for this very entry of the menu (`GroupPermissions` with the entry's number). `ReportProdInc` is out of use and asked nowhere. The raw ones ask for `UserQuery` in the menu; the name stays for them.
- **Providers:** without `ReportDailyAllProviders` (Adjustments, Payments, Procedures, Production by Procedure, Write-offs) or `ReportProdIncAllProviders` (production and income, payroll, goal) only the user's own provider; for production and income also those of the same name. `ProvNums` left out means these, another one is 403, and a user without a provider has no such report.
  For everybody else it means every provider, also those that are hidden in reports, though the window's list does not show them. The program does so too in every report since the owner's answer of 2026-12-27 (R1); production and income has "Unearned" as a provider of its own.
- **Clinics:** `ClinicNums` left out is "All". For a user who is limited to clinics that is their clinics, hidden ones too, and what has no clinic (owner, 2026-12-27), in every report by one function. `Used.ClinicNums` says what was taken, for the title. The program does so too in every report (R1), also in those without a choice of clinics and in the graphs: [by which clinic](REPORTS-ALL.md#reports-without-a-clinic-box-and-the-graphs). Dental Sealant Measure and the A/R graph are refused to such a user; the A/R graph also asks for `ReportProdIncAllProviders`. Raw Screening Data has no clinic, so it is everybody's.

**Social Security numbers** stand in one standard report (Capitation Utilization) and among the fields of the raw ones. They follow the rule of all other answers: masked unless the user may see them.

**The Audit Trail** has a line for each report. Today it is written when the window is closed, whether the report was run or not, once for five runs, and with the choices of none. The service writes it with the run: the words of today, and the period (R3).

## 6. The catalogue: `listReportDefinitions`

`GET /reports`: for each report its name, permission, the common fields that it takes with today's defaults, its options (name, kind, values, default), its tables with all columns that can come, its groups, its order, how it is cut. The same for every practice and user.

The program does not read it when it runs. It is **for the tests**: every window's choices and headings are compared with it, so a heading without a column, or a choice that nobody takes, fails there and not at a practice. And it is what the 65 reports are written down in, one entry each, instead of 65 descriptions.

**What is offered in the menu** stays with `listDisplayReports`.

## 7. What the program does with it

One piece reads all: `ReportRun` asks, shows progress with Cancel, fetches the pages and gives typed tables.

- `ReportComplex.AddQuery` gets a table of the answer in place of a `DataTable`; `AddColumn` names the column's key beside heading and width; groups and sums are taken from the answer. Titles come from `Used`, so what is printed is what was asked.
- The windows with a grid fill it from the same table; their menus use the numbers in the row.
- Export writes the same headings and the same number formats as today. A test compares the file before and after for each report.
- Refresh runs it again. **No report makes itself new:** it shows its `AsOf`. There are no `x-changed-by` and no events for the form; the window of work lists says after its own save what has changed (section 9).

# Part 2. The reports

"Form" is `runReport` as above. The tables are those of today; so are the names of the options where a window has them.

## 8. Reports that are read and printed

| Report | Its own choices | Tables, groups | Cut |
|---|---|---|---|
| Production and Income: daily, monthly, annual, by provider | `View`, write-offs by (`WriteoffBy`), unearned money, clinic of each row, breakdown by clinic | rows; totals by clinic; group clinic. Daily rows are single records and get their numbers | Day |
| Provider Payroll, summary and detailed | `IsDetailed` | one | Day |
| Net Production Detail | snapshot for today | one | Day |
| Monthly Production Goal | write-offs by | rows, totals; group clinic | Day |
| Adjustments | types | one | Day |
| Payments | types of insurance and of patients' payments, claim payment groups, by patient, by provider, unearned, hidden unearned, merchant fees | insurance, patients, online; group payment type | Day |
| Procedures; Production by Procedure | code | one; one by code | Day |
| Write-offs | write-offs by | one | Day |
| Aging of A/R | by family or patient, age, negative and zero balances, write-offs, billing types, bad address, no billing address, as of a day | one | Family |
| Insurance Aging | the same, carrier, group | one | Family |
| Capitation Utilization; Finance Charges; PPO Write-offs | carrier; billing types; single or by carrier | one each | Day |
| Payment Plans | kind, without finished ones, family balance | plans, totals; group clinic | Family |
| Receivables Breakdown | write-offs by | one row for each day | Day |
| Unearned Income | `View`: allocation, net, line items, accounts; types; zero ones | one | Family |
| Insurance Overpaid | by procedure | one | Family |
| Presented Treatment Production; Treatment Presentation Statistics | users, first or last presenter, gross or net, detailed | one | Day |
| Insurance Payment Plans Past Due | days past due, provider | one | None |
| Active Patients; New Patients; Referral Analysis | billing types, states; without production, address | one; group clinic | Day |
| Appointments; Broken Appointments | kinds, states, confirmation, by date of visit or of entry; by procedure, adjustment or state | one; group clinic | Day |
| Birthdays; Insurance Plans; Discount Plans; Prescriptions; Procedure Codes; Hidden Payment Splits; Patient Notes | text; fee schedule, by category, blanks | one each | None |
| Dental Sealant Measure; UDS+ | year; codes | measure and totals; visits | Day |
| Balance Sheet, General Ledger, Profit and Loss | | by kind of account; group account | None |

`getAgingReport` stays for its present callers. It has neither the choices nor the columns of the window, so the program does not use it.

**Receivables Breakdown** asks ten times today, each time for one part of the same days. **Birthdays** is read twice, for the count and for the report. As one run each is one question.

## 9. Work lists

These are windows in which staff work row by row. They use the same form for their rows. What is done from them is other operations, and most are there:

| Window | What a row needs beyond its columns | What is done |
|---|---|---|
| Outstanding Insurance Claims | `ClaimNum`; the tracking state, its error, who works on it; how long a state hides the claim | `getClaimEdit`; `updateClaimsCustomTracking`, `assignClaimTrackings` |
| Claims Not Sent; Insurance Pending Supplementals | `ClaimNum` | `getClaimEdit` |
| Unfinalized Insurance Payments | `ClaimNum` or `ClaimPaymentNum`, how many patients | `getClaimPaymentEdit`, finalize, delete |
| Procedures Not Billed to Insurance | `ProcNum`, provider, place of service, plan, whether a primary or secondary claim is there, visits of several days | claims are made for the chosen rows (`createClaimsFromProcedures`) |
| Incomplete Procedure Notes; Procedures; Procedures Overpaid; Patient Portion Uncollected; Payment Plans Overcharged | `ProcNum` or `PayPlanNum` | go to Chart or Account |
| Treatment Finder | insurance maximum, used, pending, left; address, e-mail and whether contact is wanted | letters, labels, file, go to |
| Custom Aging | the balances, and what the chosen kinds of entry make of them | go to Account |
| Referred Procedure Tracking | `RefAttachNum` | the referral's window |

**After a save** the program runs the report again for the patient of the row alone: `PatNums` beside the other choices, which only these take. A list with 800 rows is not read again because one claim was sent. The rows that are gone or changed are put in their place; the sums come with a Refresh.

## 10. The raw ones

Patients - Raw, Referrals - Raw, the buttons "Report" of the recall and the confirmation list, and the raw data of public health. Staff choose fields and conditions, and the window writes SQL from them. In the form:

- `Options.Fields`: names from the catalogue's list, which is the window's list of today. The columns come in the order chosen.
- `Options.Where`: up to 20 conditions, each a field, one of the comparisons that the catalogue has for its kind, and a value. All must hold, as today.
- Recall and confirmation: the numbers of the rows on the screen (`RecallNums`, `AptNums`, up to 1,000).

No text of anybody becomes part of a statement. The window that shows them (`FormQuery` without its box for SQL) takes the table of the form.

## 11. Not in the form

| | Why |
|---|---|
| ERAs Automatically Processed | there: `getEraAutoProcessedReport` |
| Service Date View | there: `getAccountServiceDateView` |
| Supply usage | there: `getSupplyUsageReport` |
| Shared e-mail addresses | a rule's list, with its own reading |
| Routing Slips | the report is only the list of appointments of a day (the form, `AptNum` in the rows, or the schedule in memory); each slip is a sheet with its own reading |
| Labels, birthday cards | the rows of Birthdays, or a list of patients by name, billing type and carrier: `Labels` in the form; the program prints |
| Eligibility File, Encounter File (public health of one state) | the form gives the rows, the program writes the file with its fixed lengths |
| The daily sheet that is printed or saved by itself | the rows of the schedule; READS-APPT |

## 12. Graphic reports

Ten sources, each a statement with sums by day, provider and clinic (completed procedures, write-offs, adjustments, payments of patients and of insurance, broken appointments by three ways, new patients, A/R by month). The program draws and groups them by itself, so a change of the picture asks nothing.

**In the form,** as `Graph.CompletedProcs` and so on, with days, provider, clinic and sums. The analytics part has metrics of nearly the same names, but by its own definitions (net production, net of transfers and refunds), and the picture would change its figures. Recommended: the form now; whether the graphs should go to the metrics is for the owner, with both figures side by side (R2).

**What each counts,** by day, for the provider and the clinic of the row itself:

| Graph | Source | Counts | Day |
|---|---|---|---|
| Production | completed procedures | the fee of all units, and the number of procedures; less the write-offs of finished capitation procedures, by the day of the procedure | `ProcDate` |
| | adjustments | all types | `AdjDate` |
| | write-offs | `WriteOff` of received, supplemental and not received lines, as it is now. No snapshots, and not by `ReportsPPOwriteoffDefaultToProcDate` | `ProcDate` |
| Income | payments of patients | the splits, prepayments too, but for a type that is hidden from the account; no discounts | `DatePay` |
| | payments of insurance | as in Production and Income: received, supplemental and capitation lines on a check | `DateCP` |
| Broken Appointments | by procedure | completed `D9986`, `D9987` or both; the fee of one unit, as in the report | `ProcDate` |
| | by appointment | the status Broken; only the dentist's `ProvNum`, not the hygienist | `AptDateTime` |
| | by adjustment | one additive type | `AdjDate` |
| New Patients | the first completed procedure, but for `D9986` and `D9987` | 1, for that procedure's provider and clinic. For one provider: whose first procedure of all is with that provider, so the providers together are the practice | `ProcDate` |
| A/R | aging | the balance of all families at the end of a month, the insurance estimate not taken off; no provider and no clinic | the month's last day |

Three things stay as they are:

- By appointment, a broken appointment counts for its dentist, also when the Broken Appointments report finds it by its hygienist.
- "Last 7 days", "Last 30 days" and "Last 365 days" have today and that many days before it.
- The fee of a broken procedure is that of one unit.

**A/R by month** is worked out month by month and kept in `dashboardar`; opening the graph writes the missing months. The service makes them at night, as it does the snapshots, and the graph only reads.

**Who sees them:** `GraphicalReports`; the clinics and providers of section 5. A/R is one sum for the practice: only for all providers and all clinics.

# Part 3. For the service

The verdicts: **BUG** the program is wrong; **OWNER** a choice for the owner, with our recommendation; **CLOSE (API)** the service adds it; **CLOSE (program)** the program adapts.

| | What | Verdict |
|---|---|---|
| R1, decided | **"All" clinics** (owner, 2026-12-27): the user's clinics, hidden ones too, and what has no clinic, in every report. "Unassigned" stands for no clinic. Done in the program ([REPORTS-ALL](REPORTS-ALL.md)) | [decided](../decisions/owner-questions.md#looks-reports-the-audit-trail-and-prescribing-keys-2026-12-27-third-round) |
| | **"All" providers** (the same day): everybody, also who is hidden in reports or deleted, by name, and "Unassigned" for a row without a provider or with one that is not in the database. Done in the program | decided |
| R2 | **Graphic reports:** their own sums, as today, or the metrics of the analytics part. Recommended: as today for the move, then compared | OWNER |
| R3 | **The line in the Audit Trail** with each run and its period, not when the window closes | CLOSE (API) |
| R4 | **`runReport`** with run, pages, cancel (sections 2 to 4), and **`listReportDefinitions`** (section 6). the states as in the other runs | CLOSE (API) |
| R5 | **Rights by one function** for all runs (section 5): the entry of the menu, own provider, clinics, masks | CLOSE (API) |
| R6 | **An order for every report,** ending with a key. Without any today: Capitation, Dental Sealant Measure, Unfinalized Insurance Payments | CLOSE (API) |
| R7 | **`PatNums`** for the work lists, for one row after a save | CLOSE (API) |
| R8 | **`ReportRun`, `ReportComplex` with typed columns,** the grids from the same table, a test that compares the export of each report before and after | CLOSE (program) |
| R9 | **All reports on the copy of the database,** where there is one. Not there today: Outstanding Insurance Claims, Procedures Not Billed, Treatment Finder, Custom Aging, Hidden Payment Splits, and parts of Birthdays and Procedures Overpaid | CLOSE (API) |
| R10 | **The raw reports** by fields and conditions from fixed lists (section 10) | CLOSE (API) |
| R11 | **`dashboardar`** made at night, not by opening a graph | CLOSE (API) |

**"All" providers (R1).** The lists of the windows (`Providers.GetListReports`) leave out who is hidden in reports and who is deleted. "All" counts them, and what has no provider, in every report. Production and Income by provider keeps "No Provider" for what has none; the others say "Unassigned".

**One day, one month, one year of Production and Income are the same money.** Each amount is read from its own table by its own date, clinic and provider: procedures by the date of the procedure, adjustments by theirs, patients' payments by the date of the split, insurance payments by the date of the check. Of a check's lines those count that are received, supplemental or a capitation claim (1, 4, 5), as in the window of the check. With write-offs by "both", every line of a claim that has a snapshot counts, also one "by total". Only the month has scheduled production and the discounts of scheduled procedures (in its adjustments), both under the clinic and provider of the procedure. By provider, with all providers, whoever has an amount is there: the providers of the list, then deleted ones by name, and "No Provider".

**Provider Payroll and Net Production Detail** go by other dates: the day a procedure was completed, an adjustment or payment was entered, a claim line was received. Bad-debt adjustments are not in them. The write-off estimate of a line is taken back on the day the line is received, so estimate and change together are the real write-off; a write-off "by total" counts whole on that day.

- Capitation is not in these two reports, as Open Dental's manual describes them: the production is without capitation write-offs taken off, and the insurance income of Provider Payroll has only lines that are received or supplemental, no payments of capitation claims.
- Net Production Detail has one row for a procedure, also when it is on several claims: the fee once, the write-off estimates of all of them added up (owner, 2026-12-27). Open Dental's manual describes a row for each claim.

**One snapshot for a line of a claim.** Every report that reads write-off estimates counts only the first snapshot of a claim line: the earliest `DateTEntry` and, of the same time, the lowest `ClaimSnapshotNum` (`ClaimSnapshots.GetSqlIsFirst`). The later change is reckoned from the same one. A month that was reported does not change when a later snapshot is written.

**Rules of single reports that the window's text does not say,** as the program has them:

- Capitation Utilization: fee and co-pay are of all units of the procedure, `ProcFee*(UnitQty+BaseUnits)`.
- Unearned Allocation with providers: a row for each guarantor and provider, in that order, with what remains of the procedures since that provider's first prepayment; a provider with none since has no row. Below a family its procedures stand once, since the family's first prepayment.
- Insurance Overpaid, by day: the day's insurance payments of the patient count whole, also those by total and those of procedures that are not completed.
- Unfinalized Insurance Payments: a claim is one row with one clinic, and the choice of clinics goes by that clinic.
- Treatment Finder: annual maximum, used and pending are those of the Treatment Plan. The maximum is the limitation for a year on no category or on one that is General or has none of the standard kinds, for the individual or the family; of several the lowest without a category, else the lowest. A limitation for a code, a code group or another category, for a year or for life, takes its procedures out of "used" and "pending". A patient's own benefits count as the plan's do.
- Monthly Production Goal: each hour that one of a provider's schedules covers counts once in a clinic. A schedule without an operatory counts in every clinic where the provider is the default of an operatory; the total of the practice counts each hour of a provider once a day, over all clinics, so it can be lower than the sum of the clinics. Two clinics conflict when they have a time in common, not when one ends as the other starts.
- Net Production Detail: without snapshots for today, today is a report of its own; every longer period that has today in it is refused.
- Provider Payroll in detail: the rows of a patient who is not in the database stay, so that both forms have the same total.
- Discount Plans: a plan stays in the report when its fee schedule or adjustment type is gone.

**In what order.** First the form with three reports that have everything: Payments (three tables, groups, sums over tables), Aging of A/R (many rows, cut by family) and Outstanding Insurance Claims (a work list). When these hold, the others are entries in the catalogue. Then production and income, whose rules are the longest (RP `RpProdInc`, 2,700 lines) and by which practices close their months. The raw ones and the graphs last.

**The proof** is that of the plan (10 in api-reads.md): both ways over the same data, every value and every sum, to the cent, with clinics on and off, for a user who is limited and one who is not. For each report the exported file is the same, but for the order among equal rows.

**To measure** on the trial's data: Aging of A/R for all families; Production and Income for a year; Payments for a year; each with 30 clients that read and save beside it. The goals: no save waits for longer than one portion, and a day's or a month's report is there with the first call.

# Part 4. Not read

The service's code; the statements of the reports one by one, their rules for write-offs, and the figures of the graphs: each is compared when its entry is written. The daily summary and other mails of the service; letter merge, whose reading is specified (`getLetterMergeData`); plug-ins' reports; the central management tool's own calls of these reports.
