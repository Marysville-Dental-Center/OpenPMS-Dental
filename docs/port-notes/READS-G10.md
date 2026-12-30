# READS-G10: one read, both ways, compared

Piece G10 of the groundwork for [reading through the OpenPMS API](../specs/api-reads.md#151-groundwork-rd-0). A read that the API can answer is run twice for the same user and the same data, by the program's own way and through the API, and the two results are compared field by field. Nothing in the program changes.

It is part of the API trial ([design](../specs/api-trial.md)) and uses the trial's comparison, users, kit settings, scratch databases and allowed lists. How to run it and how to add a read is in [the harness's README](../../tests/ApiTrialTests/README.md#reads).

**Run twice over:** against a stand-in, which answers from the same scratch database and shows that the trial finds what it must, and against the service (build 5b0aa0ed): **1,670 cases of 153 reads by the four users, no difference that nothing explains.** Four lines are left of one fault of that build ([`KnownFaults/Reads`](../../tests/ApiTrialTests/KnownFaults/Reads/5b0aa0ed.tsv)), so the report stays red until the build that corrects it. The first run had 447: most by the harness itself, corrected since; three by the program, corrected (the list of provider and clinic, read anew each time; the order of [rows that are sorted alike](#rows-that-are-sorted-alike) in Task Search and the Audit Trail); and those that stay are [below](#d-differences-that-stay). 39 of the reads had no row for any user in the trial's data, so only their columns were compared.

## How a read runs

| | |
|---|---|
| Where | in one process and on one database, B, the one that the service is on. Nothing but the way differs. Nothing has to be reset, because a read changes nothing. Without the service, five scratch databases with the same rows share the reads and users out among them, each with a process of its own: each case is still asked both ways in one process and on one database |
| With what | arguments taken from the data: the fullest days, a day without anything, today, a week, the user's clinics and views, the patients with the most vaccines and one without any. A read whose data have nothing to ask for is a problem, not a pass |
| As whom | the administrator, the front desk, somebody without any permission, somebody with one clinic |
| The lists in memory | emptied before each way and for each user, so neither way answers from what the other, or the user before, had read |
| The time | both ways take the same second for "now" |

## What is compared

Tables, columns, types, rows, their order, and each value: every column of a `DataTable`, every field of an object, every list inside one. An empty text is not null, an unknown amount is not 0, and one cent is a difference. A text that the program takes for a number is compared as a number only where the read says so.

**What is right although it differs:**

1. **Permission.** The permissions are those of the window, which are the operation's in the specification (a test holds the two together). The API must refuse a user without them, and nobody else. Both faults are found: somebody refused who may see it, and somebody answered who may not.
2. **What the window hides.** The direct result is first brought to what the window shows this user: a masked birth date, the waiting room and hours of one's own clinics. The program's read gives everything and its screen filters; the API leaves it out ([READS-S2, B](READS-S2.md#b-decided-2026-12-27)). So a masked value is compared with what is shown, never with the stored one.
3. **What a list in memory brings this user.** The program reads the permissions of all groups and every user's own settings into each computer; the API gives the caller's own, and all permissions only with Security Admin. The translations stay away while the practice's language is English, and the key of a distributor comes as yes or no.
4. **What the specification leaves out of a list,** a column or a preference: counted and named in the result. One that it does not name is a difference, and so is a value that should have been withheld.
5. **What a row of a list says of itself.** A program's property that is masked or high-security comes without its value, and must say so. One that says neither is a difference.
6. **What the contract itself changes** ([api-reads.md](../specs/api-reads.md), 3.2): an enum's number without a name is answered as the member of number 0. The old rows of the trial have both kinds: a procedure without a status (7001913) and a code with a paint type that does not exist (7001901).
7. **The order of rows that are sorted alike.** A list that neither side sorts (the preferences) has no order to compare. Where the program's question sorts by columns that several rows have in common, the database gives those rows in any order. Only the order of the sorted values is compared, and the report names the table ([below](#rows-that-are-sorted-alike)).
8. **Anything else** only by a row in `Allowed/Reads`, with the port note and its section that decide it. A row whose difference no longer happens is a problem.

**A known fault of one build of the service** is a row in `KnownFaults/Reads/(build).tsv`. The report names it as known, and the read still counts as different: it allows nothing. For the next build the file is copied to that build's name before the first run: a fault that is corrected turns the run red until its row is gone. `KnownFaults/Reads/stand-in.tsv` has what the specification itself lacks, which the stand-in shows too. Today that is nothing.

**A read may write** only the lines of the Audit Trail that it names (`Writes`): opening a patient or a report leaves one line within 30 minutes. After every read the checksums of all tables say whether it wrote anything. Only in a run direct against direct, where nobody but the process itself writes, are they asked for only after a statement that may have written (`StatementWatch`); before and after each read's cases they are always asked for, and a change that no statement explains stops the read. Such a read is asked twice through the API. The line is compared with the program's own; a second one within the 30 minutes, a missing one, another one, or any other row that changed is a fault. Showing a masked number or birth date leaves one line each time (`IsLineEachTime`); a second line for the same showing is a fault. Opening a patient in Family leaves one line for each opening, as the program's own way does, and none when the client marks the reading as a reread (`Openpms-Background: reread`). So its second reading is marked, and must have no line (`IsReread`); one case opens the same patient twice without the mark, and must have two.

## Times

For each read, as the administrator, the case with the most rows: 11 pairs in changing order, the first pair left out, the median and the slowest of both ways, the questions to the database, the calls to the API, and by the service's header Server-Timing its own part of the time; what is left is the network's and the program's. A call of the same way comes before each measured one, so both find the database and their lists alike. The harness's recorder, which reads every answer, takes 10 to 35 ms itself: it counts the calls and sizes in the first pair, and in the others notes only the headers.

The report also has the times with 0.3, 3 and 10 ms for each round trip. These are **worked out**, one wait for each question and each call, not measured. "Slower than the direct read" is a remark in the report and never fails a run. Each line also has the size of the answers and the service's own time (its header `Server-Timing`), and the header of its slowest call.

The lists in memory are measured empty (`IsMeasuredCold`). The program fetches them all in one call at its start, and after an event only those that the event concerns, also in one call (`ListsInMemoryTests.TheStart_IsOneCall…`, `ReferenceDataFollowerTests.AnEvent_AsksForItsListsOnly…`, `SeveralLists_AreOneCall`). Four lines are for these: the start with nothing held, the start with every version held, an event of the definitions, and one of the preferences.

**Where the time goes** is a run of its own, `-Areas Reads -Action parts`: three reads (the smallest question, a patient in Family, a day of the schedule) and the service's health, 30 times each on up to six ways: the program's read with and without the harness's recorder, the same with the answer from memory (the program's side alone), the request alone over the program's connection and over one as .NET makes it, and with curl inside the service's machine. Each way keeps one connection, and the report counts the TLS handshakes where they can be seen. Each read has a process of its own, so its first line of time is that of a program that has just started; beside it stand the service's part and the time in which .NET compiled code, on all threads together.

### Measured on 2026-12-28

Made-up data; the service's build 5b0aa0ed as a release build, the program as a debug build, both and the databases on one computer, with nothing else running. In ms, as the administrator; each read is one call.

| Read | Whole, median | The slowest of ten | The service (finding the caller, database) | Network and program | Directly from the database |
|---|---|---|---|---|---|
| Schedule, the day | 18 | 20 | 14 (4, 22) | 5 | 12 |
| Appointments of a week | 18 | 22 | 13 (5, 16) | 5 | 10 |
| Waiting room | 7 | 8 | 6 (4, 4) | 2 | 1 |
| Family | 21 | 24 | 15 (5, 21) | 6 | 15 |
| Select Patient, Get All | 77 *, about 37 | 98 * | 21 (4, 10) | 57 * | 15 |
| Audit Trail, the newest 500 | 64 *, about 24 | 93 * | 11 (5, 6) | 53 * | 7 |
| The audit button of a record, seven kinds | 6 to 8 | 14 | 5 to 7 (4, 4) | 2 | 1 to 2 |
| Tasks, a tab or a list | 15 | 17 | 13 (4, 14) | 2 | 4 |
| Task Search | 11 | 26 | 8 (5, 6) | 3 | 2 |
| Alerts | 6 | 7 | 5 (4, 4) | 1 | 1 |
| Email Inbox, a box | 10 | 11 | 8 (4, 7) | 2 | 2 |
| Account, the call and its JSON only | 15 | 20 | 13 (4, 32) | 2 | 11 |
| All 116 lists at the start, nothing held | 156 *, about 115 | 189 * | 109 (4, 58) | 47 * | 83 |
| The same, all held and unchanged | 98 | 107 | 95 (5, 58) | 3 | 79 |
| The lists of one event | 15 to 16 | 20 | 12 to 14 (5 to 7, 8 to 10) | 2 | 3 |

\* **These figures have a wait of about 40 ms that no practice has.** The trial's service is reached through a forwarding program that held back the last piece of an answer over some 10 KB until the piece before it was acknowledged. Measured without the service, the forwarding alone took 41 ms for 28 KB, and 0.1 ms once it was told not to wait. The second figure is the first without that wait, worked out. Measured without it (later, as debug builds and beside other work, so not in the table), the column "network and program" was 21 to 25 for Get All and 11 to 14 for the Audit Trail. The database's time can be more than the service's, as its questions run side by side.

**The first Family of a program that has just started** took 490 ms, and 437 with the program's own libraries as release builds. Of that, 141 and 108 ms were .NET compiling code, on all threads together, and 23 the service. About 235 ms come again after a new sign-in with nothing left to compile: a new connection, and lists that are not in memory yet. Decided on these figures: **no first reading in the background after the sign-in, and no libraries compiled beforehand (ReadyToRun) for now.** The largest part comes from the empty lists, which the program already asks for in one call after the sign-in; compiling beforehand would save a tenth of a second at most.

**Found with it:** with clinics on, a day of the schedule took 2 calls and not the 1 of its budget. `Providers.GetProvsForClinicList` read the list `ProviderClinicLinks` anew each time it was asked, as Open Dental has it. When the lists in memory come from the API it no longer does:
a change comes by its event. From the database it still does. `ThroughTheStandIn_EveryReadAndUser_NoDifference_AndTimes` holds the 1.

Looked through for the same: no other list is read anew on each read of a screen that goes through the API. These still do it, each when somebody does one certain thing: `Medications.IsInUseAsGeneric` (before a medication is deleted), `RequiredField.RefreshConditions` and
`AutoCodeEdit.GetItems` (setup), `SheetFiller.FillFieldsForStatement` (statements in Australia), `ChartModules.GetPtInfoForApi`. The others refresh only when a record is not in the list, or after they made one.

## The reads so far

| Reads | Which |
|---|---|
| The schedule ([READS-S2](READS-S2.md)) | the whole day as the module shows it, in one call; and each of the 8 methods with a line for the API |
| The lists in memory ([READS-L1](READS-L1.md)) | each of them, and all at once |
| The EHR's plain rows ([READS-EHR](READS-EHR.md#part-8-the-plain-rows)) | 36 methods that read one table by its patient, appointment or order, or one row by its number, vaccines and their observations among them: the owners with the most rows, and one that has none |
| Select Patient ([READS-S1](READS-S1.md)) | the list for each box that somebody can type in, each order, two pages, Get All, the user's clinics |
| The Audit Trail ([READS-AUDIT](READS-AUDIT.md)) | the window by each filter, with its own line in the log, and the audit button of each of the 7 kinds of record. Only lines up to yesterday, as the trial writes some today |
| Tasks and the inbox ([READS-TASKS](READS-TASKS.md)) | a tab or an open list with its notes, attachments and figures; Search; the tasks of an appointment; every list; the tasks that the user follows; the alerts; the unfinalized payments; a box of the e-mail inbox. A user limited to clinics sees only the tasks of these and of no clinic, as the owner decided for the API (T1); the direct answer is cut to that before it is compared |
| The windows of appointments ([READS-APPT](READS-APPT.md#z-what-the-windows-ask-and-the-trial)) | Edit Appointment by each status and for a new one; the Unscheduled List, the Planned Appointment Tracker and the ASAP List with its recalls; the Confirmation List; Lab Cases; the calendar of Schedule and a day |
| Select Insurance Plan ([READS-INS](READS-INS.md)) | the families with the most subscriptions, a patient with several coverages, with one and with none, one covered by somebody of another family or by somebody who is gone, and one whose plan is gone |
| The standard reports ([READS-REPORTS](READS-REPORTS.md)) | the 17 of groups 1 and 2. By their page: Production and Income (monthly by each date of the write-offs, daily, by provider, a year, with and without unearned money), Adjustments (all, by clinic, by type), Payments, Aging of A/R, Provider Payroll, Net Production Detail, Monthly Production Goal, Write-offs, Production by Procedure and Hidden PaySplits; and Referred Procedure Tracking, which has an operation of its own, with and without what is completed. By the list in their window: Unfinalized Insurance Payments, Outstanding Insurance Claims, Procedures, Procedures Overpaid, Incomplete Procedure Notes and Patient Portion Uncollected. Routing Slips by which appointments of the day get one. Each for the months or days with the most rows and for one without any, and in a practice with and without clinics (`-WithoutClinics`). Opened from the Reports menu, chosen in the report's own window; compared are the titles, the columns, the rows in their order and the sums, and the lines of the Audit Trail: one within an hour |
| The reports of groups 3 to 5 ([READS-REPORTS](READS-REPORTS.md)) | 57 reads (`ReportReadsLists.cs`, `ReportReadsRaw.cs`). By their page: Capitation, Finance Charges, PPO Write-offs, Insurance Overpaid, Payment Plans, Receivables Breakdown, Unearned Income in its four forms, Insurance Aging, Presented Treatment Production, Treatment Presentation Statistics, Active Patients, Appointments, Birthdays, Broken Appointments, Insurance Plans, New Patients, Prescriptions, Discount Plans, Procedure Codes, Referral Analysis, Dental Sealant Measure, UDS+ and the three of accounting. By the list in their window: Claims Not Sent, Procedures Not Billed, Payment Plans Overcharged, Pending Supplementals, Custom Aging, Insurance Payment Plans Past Due, Treatment Finder and Supply Usage. The raw reports by the rows of the query window, as shown and raw, sorted, as their queries have no order; the eligibility and the encounter file by their lines and their log; Laser Labels by the addresses, the patients who share an e-mail address by their list; the ten graphs by their points. Their made-up rows: `ReportReadsRows.cs` |
| Images ([READS-IMAGES](READS-IMAGES.md)) | a patient's list as the module shows it, an image and a mount with what is shown with it, and the lists to choose from for an e-mail and for the medications. The files themselves are compared in `tests/OpenPmsApiTests` (`ImageFilesTests`) |
| The claim windows ([READS-RD6](READS-RD6.md#13-edit-claim-as-built)) | what Edit Claim shows of a claim, for claims of each type and status, with the most rows, attachments, history and payments, with a row by total, a lab procedure, a coverage that the patient has no more; and every text of the same claims' forms, page by page. The two lists of Insurance Claims: every member of a claim that waits; the history of a week and of a year with all that Show Older brings. What Edit Claim asks for while it is open: the payment plans that a payment may go to, the claim of the banding, the dental claims for a medical EOB, the scanned EOBs, the ERAs and the clearinghouse; and whether a claim's plan is gone. Edit Claim Procedure for rows of each status, on a claim and on none, and for one that a payment window has not saved, and its estimate, as it is stored and with a percentage and a deductible typed. Not compared: the completed seats that a claim waits for, and the state of a delivery and of a send, which the API alone keeps; the files of the attachments |
| The windows of an ERA ([READS-DEPOSITS](READS-DEPOSITS.md), part 2) | the payer's message as the server reads it against what the program reads, value by value, also with the sums of the report; the claim that each of its claims is matched with, and how far it is entered; an old message with several payments; Find Claim Match; the claims to match one with; the ERAs of a claim; Raw Message as the user is shown it; the ERAs that were posted automatically (`EraWindowReads.cs`). Its paper is not compared, as each print writes a line |
| Insurance Plans, Carriers and the change logs ([READS-INS](READS-INS.md)) | Insurance Plans by each box and both orders, the plans with a procedure code's overrides, Check Insurance Plan Fees for each type of fee schedule, Carriers by each box, the changes of the plans and coverages with the most, how many plans are unused, and the plans and benefits that are compared before a merge |
| Insurance payments and deposits ([READS-INSPAY](READS-INSPAY.md)) | the lists by days, clinic and group; a payment with its claims, its deposit and the claims to a further insurance; the outstanding claims; a deposit, and what a new one could hold |
| The Account's payment windows ([READS-PAYMENTS](READS-PAYMENTS.md)) | so far Edit Adjustment (on a procedure, with payments, on a payment plan, of a discount plan, alone; new; with another procedure chosen), the Recurring Charges History by days and clinic, older payment plans of patients and insurances, a new one, the credits of a plan with everything counted and with only what is attached, dynamic plans with the schedule that the program works out of the answer, and what can be put on them; the five reports of X-Charge Reconcile, and Select Adjustment without what a payment or a plan is on already |
| Edit Patient and its referral windows ([READS-EDITPAT](READS-EDITPAT.md)) | everything Edit Patient opens with, as this user is shown it; the next chart number; a patient's referrals; a referral source with its clinics, its entries and who uses it (each name once: two patients of one name are two lines then) |
| The ortho windows ([READS-ORTHO](READS-ORTHO.md)) | Automatic Ortho Claims of all clinics and of each, in several pages; Edit Ortho Case for each case and for one that is gone; the Ortho Chart of the patients with the most rows, of one that somebody holds and of one without a row, with and without the figures of the treatment. What an earlier try left of a claim is tried in `tests/OpenPmsApiTests` |
| The Insurance Verification List ([READS-INS](READS-INS.md)) | each of the window's lists over the days with the most appointments, past due, and by each filter: user, status, carriers, clinics, region; with what stands beside each line |
| The messages to the collection agency ([READS-RECALLS](READS-RECALLS.md)) | the window's list by each filter: days, kinds, states of the account, clinics, a family; and a message of each kind |
| Account ([READS-RD6](READS-RD6.md)) | the patients with the most procedures, claims, payment plans, adjustments, payments, statements, repeating charges, log entries and fields, each alone; the largest families together, with what was paid on each procedure; and from a day in the middle on, with a balance forward: the entries with their words and balances, the plans, the communication log, the aging, unearned money, the coverages, and the service date view, which its own window asks for too (`AccountReads.cs`) |
| The lists of patients and statements ([READS-RECALLS](READS-RECALLS.md)) | the Billing List, what is chosen in it, Edit Statement; the Recall List with its reminders and reactivations, by each order, alone and by family; the A/R Manager; the Patient Status Setter, the receivers of postcards, the patients to export (`PatientListReads.cs`) |
| Openings, Other Appointments, Edit Lab Case ([READS-APPT](READS-APPT.md), part 7) | the search of the module and Advanced Search, for appointments of several lengths: in a clinic and in a view, with the own provider and two others, before and after an hour, in blockouts; a patient's appointments with the family and its recalls; a lab case with what stands beside it (`OpeningReads.cs`). The rules of the search themselves are held against 233 made-up cases (`tests/P262ApptTests/OpeningCases.json`) |
| Windows that open with one answer | Edit Clinic, Edit Provider, the maintenance board, appointments by their numbers ([READS-SETUP](READS-SETUP.md)); the banding of Ortho Setup ([READS-ORTHO](READS-ORTHO.md)) (`WindowReads.cs`) |
| The Chart ([READS-CHART](READS-CHART.md)) | a patient as the module shows them: every row of the progress notes with every column, for a few also in audit mode, the planned appointments, the tooth chart's marks, the patient information, the coverage, the plans, the pictures' list, the pop-ups, the quick buttons, and what the menus ask of each procedure. Edit Procedure of procedures of each status, with estimates, payments, adjustments, referrals, notes, labs and materials; Group Note with its signatures; the Perio Chart with all exams. The Scheduling column is not compared: the program always asks the service for it. Nor is a patient whose subscription has no plan, as in Family |
| The small clinical windows ([READS-CLINICAL](READS-CLINICAL.md)) | of the patients with the most: allergies, problems, medications, prescriptions, interventions, encounters and family health, by each question that the program asks; the pop-ups of a family, with and without the deleted ones; the radiology orders of the user |
| The Family module ([READS-S3](READS-S3.md)) | a patient as the module shows them, and showing a masked number or birth date. The pop-ups are not compared: the program reads them apart from the module's data. Nor is a patient whose subscription has no plan: the program repairs it while it reads, the API only names it |

A method that gets a line `ApiRouting.IsReadRouted` and no read here fails `tests/ProjectFileTests` (`ReadTrialTests`), which needs no database. So does a window with its own switch (`ApiRouting.IsReadInThisBuild`) that has no line in `Reads/WindowSwitches.cs`: the read that compares it, or why none does. What is still to be compared is marked "Open:" there.

## Rows that are sorted alike

The program sorts some reads by columns that several rows can have in common. The database then gives those rows in any order, today as through the API. A person sees a line jump between two readings only where one screen shows such rows together:

| Screen | Sorted by | Rows alike | What it needs |
|---|---|---|---|
| **A patient's vaccines** (`FormEhrVaccines`) (also the vaccines of a CCD) | `DateTimeStart` | vaccines without a date (not administered), and two at the same time | `VaccinePatNum` as the second key, when the read is routed ([api-reads.md](../specs/api-reads.md), 3.2) |
| **Vaccine Edit,** the observations | `VaccineObsNumGroup` | those of one group | `VaccineObsNum` as the second key |
| **Task Search** and an appointment's tasks | the time a task was made | tasks made in the same second | `TaskNum`, the highest first: **done** in `Tasks.GetDataSet`, as the API answers them. Before, nothing said how they stand among themselves |
| **The Audit Trail** and the audit button of a record | `LogDateTime` | lines written in the same second: common, as one save writes several | `SecurityLogNum`: **done** in `SecurityLogs.Refresh`, so they stand as they were written, as the API answers them. Before, the last one mostly stood first |
| **Setup Insurance Categories,** the spans of a category | `FromCode` | two spans of one category that begin with the same code | `CovSpanNum` as the second key. A code's categories do not depend on the order |

In these lists rows are alike too, but no screen shows them together:

- `ApptViewItems` (`ElementOrder`): each corner of each view counts its own places.
- `ProcButtonItems` (`ItemOrder`): each button counts its own; its codes and its auto codes are two lists.
- `AutoCodeConds` (`Cond`): the window only ticks the conditions of one item.

A list whose places are doubled in the database itself (`ItemOrder` of two definitions of one category) can jump on its screen as well. The report names each such table.

## The lists while the event stream runs

A comparison of two results can't show this, so `ListsFollowed` runs the program's own classes (`ListsInMemory`, `ReferenceDataFollower`, `ApiEventStream`) with the service. A second session adds a definition and deletes it.

| Step | A fault |
|---|---|
| The lists held are asked for again | rows sent although the version still holds; a list that changes |
| Somebody else adds, then deletes | it does not reach the list within 15 seconds; lists are asked for that the event does not concern; the answer says that it is older than the event |
| The stream is opened with another series | no `reset`; a second one; a list held that is not asked for again, or more than once |
| In every answer | a list left out; an answer older than the one before. Neither may take rows away |

Run it alone with `-Areas Reads -Action stream`. It ran against the service without a fault on 2026-12-29.

## Rows that point at something gone

A report with money keeps a row whose type, plan, provider, clinic or patient is no longer in the database, with the name empty or "Unassigned", so that nothing is missing from its totals (decided 2026-12-29).

Incomplete Procedure Notes has no money: it lists notes that staff still have to write. A procedure whose patient is gone is left out. One whose code alone is gone is listed, with the code and its description empty: its note can still be written.

## Tests

- `ReadComparerTests`: each kind of difference by itself, the lines written, medians, and the reads' permissions against the specification. No database.
- `ApiTrialReadsTests`, `ApiTrialReportsTests` and `ApiTrialReportListsTests`, on the base `ReadsTests`: every read and user, direct against direct and through the stand-in, on a scratch database; then one fault of each kind in the stand-in's answers, which must be found. The same for the lists while the event stream runs.
- `ReadsRoutedTests`: the run against the service's kit. Not run without one.

## Open

- **All reports in one run** agree with the service (2026-12-30): 319 cases of 76 reads, with clinics, as an administrator, in 54 minutes. Four had no rows, so only their columns are compared: Treatment Finder, Encounter File, Referred Procedure Tracking, and Patients sharing an e-mail, whose table allows no shared address. As a user with one clinic and without clinics, the reports agreed one by one, or in parts, with earlier builds of the service (2026-12-29 and 2026-12-30); as one run they are open.
- **Every other read in one run** (2026-12-30): 705 reads, 5,666 cases as an administrator and 5,186 as a user with one clinic. 649 reads agreed for the administrator. The reads that differed ran once more against the next build: 927 cases, 45 differences. They wait for corrections of the service (the clinics and sums of an ERA, a procedure that a treatment plan has twice, a tooth chart with hardware of no kind, a link to an ortho case that is gone) or are corrected here since (the plans of Edit Claim, a number that was masked twice, two reads of the comparison); section D has what stays.
- **The complete run against the service's next build,** the reports with the others.
- The stand-in's appointments have no procedures, insurance or laboratory cases, so its run does not show their columns filled; `FB2Tests/AppointmentPeriodCompareTests` does, and the kit's data have them.

## D. Differences that stay

Found by ReadTrial, each allowed there by a line that names this section.

| What | Today | Through the API |
|---|---|---|
| An appointment whose patient is gone: how to reach them (`contactMethods`) | "None" three times | empty: nobody is there to have a wish |
| The same appointment's guarantor (`GuarNum`) | no value | 0; both open nobody |
| A clinic of -1 in an old row (`ClinicNum`, `guarClinicNum`), of an appointment, a patient or a guarantor | -1 | 0, no clinic; there is no clinic -1 |
| General Ledger, an account whose only entry has no date | its opening row, and one without a day | the opening row alone: it has the entry |
| Such a row in "Unassigned" of the reports Active Patients, Appointments and Payment Plans | before the rows without a clinic | among them, in the report's order |
| HouseCalls, an appointment with the status 4 of old versions (ASAP), which a conversion turned into Scheduled long ago | in the file | not in it |
| The ERAs of a claim, one that is tied to a message which is no ERA | listed, without a date | left out |
| Chart, a log entry without a source (`CommSource`) | no value | 0, the first kind, as everywhere in the program |
| Chart, a referral whose referral source is no longer in the database | a row without a name | left out |
| An amount with more than two decimals in an old row | as it is stored | rounded to the cent, and so may what is left of a procedure be a cent less (Select Procedure, `AmountLeft` and `InsPaid`). The comparison tells the first, and counts it as no difference |
| A choice that no version has, in an old row (`TxtMsgOk`, `ShortCodeOptIn`, `GradeLevel`, `Position`) | the number | the choice without a value: Unknown, or Single |
| A birth date before 1880 in an old row (`Birthdate`) | as it is stored | none: the program shows none before 1880 either |
| The list of clearinghouses, a `LocationID` that is a key to sign in with (ClaimConnect) | in the list | only that there is one |
| Edit Rx, a prescription with a clinic of -1 | -1 | 0, no clinic |
| Perio Chart, a tooth marked as skipped by two rows (`Teeth`) | skipped twice | skipped once |
| EHR Measure Events without a first day, an event without a date (seen, and no longer compared) | left out | listed |
| Edit Treatment Plan, a procedure that an old row ties to a saved plan (`Plans`) | that plan is among its plans | the active and inactive ones alone; saving a plan copies its procedures |
| Supply Orders, an order whose date was stored as zeros (`DatePlaced`) | an order without a date, before all others | not placed yet, after them |
| Dispensed Supplies, a supply that is no longer there (`Descript`) | no description | an empty one; the list shows neither |
| Account, a payment's row whose payment is no longer in the database (`ProcCode`) | "Pay" | "Txfr", as for every payment without a type |
| Billing List, a statement without a date; one whose patient is no longer in the database | the first is never listed; the second under "All" clinics only, without the day of the last statement | listed; the second also as one without a clinic, and with that day |
| Edit Statement, a statement whose document is no longer there (`DocNum`) | its number, though it can't be opened | none |
| Recall List, a patient to reactivate whose guarantor is no longer in the database | left out | listed: they are to be contacted all the same |
| A/R Manager without a clinic: a guarantor with a clinic of -1 | left out | listed; there is no clinic -1 |
| EHR Patient List, the age of somebody whose birth date lies in the future | counted by the years alone, -2 | -1; neither has a meaning |
| Select Patient, the `age` of somebody whose birth date lies in the future | staff see -2 | staff see 0; the birth date itself is the same in both |
| The practice's own "Location ID" of XDR in the list of program link settings, for a user limited to clinics | in the list | not in it: such a user neither sees nor changes the practice's (decided 2026-12-22) |
| Treatment Plan, a saved plan whose decline was stored without its day and without the plan chosen instead (`IsDeclined`) | declined | not declined: the answer tells a decline by these two. Only the API stores declines, and always with the day |
| A new sheet, filled: the labels of a field for a tablet (`UiLabelMobile`, `UiLabelMobileRadioButton`) of a built-in layout | NULL | empty; no window tells them apart |
| Images, an image or a mount: the hash of a chart letter (`ChartLetterHash`) | as it is stored | left out: the list of a patient's letters has it, for the one place that compares it |
| Images, a drawing that no analysis service made: the columns for a finding (`BetterDiagLayer`, `Details`, `ImageAnnotVendor`, `PearlLayer`) | nothing in them | not told; a finding comes as one (`Finding`) |
| Images, a mount without any places | not listed | listed, so that staff can open and delete it |
| A payment's name in a list, after the row's title (`Subject`) | "the payment of ..." | without these words, as every other record's |
| A carrier that is no longer there, by its number | "a carrier with no name" | "a deleted carrier", which it is |
| The name of a statement, a payment plan, a sheet, an eForm, an image, a mount or an insurance payment of another clinic, for a user limited to clinics | told | withheld, as other records' |
